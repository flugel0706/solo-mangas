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
    /// Varre os favoritos atras de capitulos novos. Uma consulta por obra, no maximo
    /// tres em paralelo, porque as fontes sao sites pequenos e nao gostam de rajada.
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
                var targets = store.Favorites
                    .Where(f => SourceRegistry.Instance.Has(f.Source))
                    .Where(f => adult || !f.Adult)
                    .ToList();

                var result = new LibraryScanResult { Total = targets.Count };
                var state = new LibraryScanProgress { Total = targets.Count };
                progress?.Report(state);

                if (targets.Count == 0)
                {
                    store.Settings.LastLibraryScan = DateTime.Now;
                    store.SaveSoon();
                    result.Summary = "Nenhum favorito para verificar.";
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

                await Parallel.ForEachAsync(targets, options, async (fav, token) =>
                {
                    List<Chapter> chapters = null;
                    string error = null;

                    try
                    {
                        var source = SourceRegistry.Instance.Get(fav.Source);
                        chapters = await source.ChaptersAsync(fav.Id).ConfigureAwait(false);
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
                        Log.Write("library: " + fav.Source + ":" + fav.Id + " — " + ex.Message);
                    }

                    store.SetFavoriteScan(fav.Source, fav.Id, chapters, error);

                    var finished = Interlocked.Increment(ref done);
                    if (error != null)
                    {
                        Interlocked.Increment(ref failed);
                    }
                    else
                    {
                        var updated = store.GetFavorite(fav.Source, fav.Id);
                        var news = updated?.NewChapters ?? 0;
                        if (news > 0)
                        {
                            Interlocked.Increment(ref withNews);
                            Interlocked.Add(ref newChapters, news);
                        }
                    }

                    progress?.Report(new LibraryScanProgress
                    {
                        Total = targets.Count,
                        Done = finished,
                        WithNews = Volatile.Read(ref withNews),
                        NewChapters = Volatile.Read(ref newChapters),
                        Failed = Volatile.Read(ref failed),
                        Current = fav.Title,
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
            if (result.Checked == 0) return "Nenhum favorito verificado.";

            var text = result.WithNews == 0
                ? "Nada novo em " + result.Checked + " obra(s)."
                : result.NewChapters + " capítulo(s) novo(s) em " + result.WithNews +
                  " de " + result.Checked + " obra(s).";

            if (result.Failed > 0)
                text += " " + result.Failed + " não respondeu(ram).";
            return text;
        }
    }
}
