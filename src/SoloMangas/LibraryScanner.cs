using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SoloMangasNative
{
    /// <summary>Andamento da varredura, para a tela mostrar o que esta acontecendo.</summary>
    public sealed class LibraryScanProgress
    {
        public int Total { get; set; }
        public int Done { get; set; }
        public int WithNews { get; set; }
        public int NewChapters { get; set; }
        public int Failed { get; set; }
        public string Current { get; set; } = string.Empty;
    }

    public sealed class LibraryScanResult
    {
        public int Total { get; set; }
        public int Checked { get; set; }
        public int WithNews { get; set; }
        public int NewChapters { get; set; }
        public int Failed { get; set; }
        public bool Canceled { get; set; }
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>
    /// Varre favoritos e as obras em "Continuar lendo" atras de capitulos novos.
    /// Uma consulta por obra, no maximo tres em paralelo, porque as fontes sao
    /// sites pequenos e nao gostam de rajada.
    /// </summary>
    public static class LibraryScanner
    {
        private static int _running;

        public static bool IsRunning => Volatile.Read(ref _running) == 1;

        /// <summary>Disparado quando uma varredura termina, na thread de quem chamou.</summary>
        public static event Action<LibraryScanResult> Completed;

        /// <summary>Verdadeiro quando ja passou o intervalo configurado desde a ultima varredura.</summary>
        public static bool IsDue()
        {
            var settings = LocalStore.Instance.Settings;
            if (!settings.CheckLibraryOnStartup) return false;
            if (settings.LastLibraryScan == default) return true;
            var hours = Math.Max(1, settings.LibraryScanHours);
            return DateTime.Now - settings.LastLibraryScan >= TimeSpan.FromHours(hours);
        }

        public static async Task<LibraryScanResult> ScanAsync(
            IProgress<LibraryScanProgress> progress, CancellationToken ct)
        {
            if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
                return new LibraryScanResult { Summary = "A varredura já está em andamento." };

            try
            {
                var store = LocalStore.Instance;
                var adult = store.Settings.Adult;

                // Favoritos de fontes removidas ou escondidas pelo modo +18 nao entram:
                // consultar uma fonte que o usuario desligou so gera erro.
                var favTargets = store.Favorites
                    .Where(f => SourceRegistry.Instance.Has(f.Source))
                    .Where(f => adult || !f.Adult)
                    .Select(f => new ScanTarget
                    {
                        Source = f.Source,
                        Id = f.Id,
                        Title = f.Title,
                        Favorite = true,
                    })
                    .ToList();

                // Obras em "Continuar lendo" que nao sao favoritas tambem ganham selo
                // de novidade. O alvo e limitado para nao martelar as fontes.
                var histTargets = store.HistoryOnlyScanTargets(adult)
                    .Where(h => SourceRegistry.Instance.Has(h.Source))
                    .Select(h => new ScanTarget
                    {
                        Source = h.Source,
                        Id = h.MangaId,
                        Title = h.MangaTitle,
                        Favorite = false,
                    });

                var seen = new HashSet<string>(favTargets.Select(t => t.Source + ":" + t.Id), StringComparer.OrdinalIgnoreCase);
                var targets = favTargets.ToList();
                foreach (var t in histTargets)
                {
                    var key = t.Source + ":" + t.Id;
                    if (seen.Add(key)) targets.Add(t);
                }

                var result = new LibraryScanResult { Total = targets.Count };
                var state = new LibraryScanProgress { Total = targets.Count };
                progress?.Report(state);

                if (targets.Count == 0)
                {
                    store.Settings.LastLibraryScan = DateTime.Now;
                    store.SaveSoon();
                    result.Summary = "Nenhuma obra para verificar.";
                    Completed?.Invoke(result);
                    return result;
                }

                var done = 0;
                var withNews = 0;
                var newChapters = 0;
                var failed = 0;

                var options = new ParallelOptions
                {
                    MaxDegreeOfParallelism = 3,
                    CancellationToken = ct,
                };

                await Parallel.ForEachAsync(targets, options, async (target, token) =>
                {
                    List<Chapter> chapters = null;
                    string error = null;

                    try
                    {
                        var source = SourceRegistry.Instance.Get(target.Source);
                        chapters = await source.ChaptersAsync(target.Id).ConfigureAwait(false);
                        if (chapters == null || chapters.Count == 0)
                            error = "A fonte não devolveu capítulos.";
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        // Cancelamento pedido por nos: aborta o lote inteiro.
                        throw;
                    }
                    catch (Exception ex)
                    {
                        // Timeout interno de uma fonte tambem chega aqui como
                        // OperationCanceledException. Vira erro daquela obra, nao
                        // do lote inteiro.
                        error = ex.Message;
                        Log.Write("library: " + target.Source + ":" + target.Id + " - " + ex.Message);
                    }

                    if (target.Favorite)
                        store.SetFavoriteScan(target.Source, target.Id, chapters, error);
                    else
                        store.SetHistoryScan(target.Source, target.Id, chapters, error);

                    var finished = Interlocked.Increment(ref done);
                    if (error != null)
                    {
                        Interlocked.Increment(ref failed);
                    }
                    else
                    {
                        var updated = target.Favorite
                            ? store.GetFavorite(target.Source, target.Id)?.NewChapters ?? 0
                            : store.GetSeenState(target.Source, target.Id)?.NewChapters ?? 0;
                        if (updated > 0)
                        {
                            Interlocked.Increment(ref withNews);
                            Interlocked.Add(ref newChapters, updated);
                        }
                    }

                    progress?.Report(new LibraryScanProgress
                    {
                        Total = targets.Count,
                        Done = finished,
                        WithNews = Volatile.Read(ref withNews),
                        NewChapters = Volatile.Read(ref newChapters),
                        Failed = Volatile.Read(ref failed),
                        Current = target.Title,
                    });
                }).ConfigureAwait(false);

                // Se nenhuma fonte respondeu, a varredura nao conta como feita:
                // senao abrir o app sem internet empurraria a proxima tentativa
                // por horas, mesmo com a rede de volta.
                if (failed < targets.Count)
                    store.Settings.LastLibraryScan = DateTime.Now;
                else
                    Log.Write("library: nenhuma fonte respondeu; a proxima abertura tenta de novo");

                store.Save();

                result.Checked = done;
                result.WithNews = withNews;
                result.NewChapters = newChapters;
                result.Failed = failed;
                result.Summary = BuildSummary(result);

                Log.Write("library: " + result.Summary);
                Completed?.Invoke(result);
                return result;
            }
            catch (OperationCanceledException)
            {
                // O que ja foi verificado fica gravado; cancelar nao joga o
                // trabalho fora nem deixa o contador de novidades so na memoria.
                try { LocalStore.Instance.Save(); } catch { }

                var canceled = new LibraryScanResult { Canceled = true, Summary = "Verificação cancelada." };
                Completed?.Invoke(canceled);
                return canceled;
            }
            finally
            {
                Volatile.Write(ref _running, 0);
            }
        }

        private static string BuildSummary(LibraryScanResult result)
        {
            if (result.Checked == 0) return "Nenhuma obra verificada.";

            var text = result.WithNews == 0
                ? "Nada novo em " + result.Checked + " obra(s)."
                : result.NewChapters + " capítulo(s) novo(s) em " + result.WithNews +
                  " de " + result.Checked + " obra(s).";

            if (result.Failed > 0)
                text += " " + result.Failed + " não respondeu(ram).";
            return text;
        }

        private sealed class ScanTarget
        {
            public string Source = string.Empty;
            public string Id = string.Empty;
            public string Title = string.Empty;
            public bool Favorite;
        }
    }
}
