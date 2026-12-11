using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SoloMangasNative
{
    /// <summary>
    /// Varre a biblioteca do usuario (favoritos + historico) e monta sozinho os
    /// universos que existem de fato. Nada de o usuario adicionar obra por obra:
    /// ele abre a tela Universos e o app ja mostra o que encontrou.
    ///
    /// Roda na thread de UI de proposito: as chamadas de rede sao assincronas e
    /// o LocalStore nao tem trava para escrita concorrente.
    /// </summary>
    public static class UniverseScan
    {
        public sealed class Progress
        {
            public bool Running;
            public bool Finished;
            public bool HasRun;
            public int Done;
            public int Total;
            public int Universes;
            public int WorksWithLinks;
            public string Current = string.Empty;
            public string Error = string.Empty;
        }

        private sealed class Meta
        {
            public string Signature { get; set; } = string.Empty;
            public DateTime LastRun { get; set; }
            public int Works { get; set; }
        }

        private sealed class Entry
        {
            public string Source = string.Empty;
            public string Id = string.Empty;
            public string Title = string.Empty;
        }

        /// <summary>Uma varredura por biblioteca a cada 6h; o botao "Procurar agora" forca.</summary>
        private static readonly TimeSpan Fresh = TimeSpan.FromHours(6);

        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        private static bool _loaded;
        private static string _lastSignature = string.Empty;
        private static DateTime _lastRun = DateTime.MinValue;

        public static Progress State { get; } = new Progress();

        /// <summary>Disparado a cada passo. A tela assina para atualizar o progresso.</summary>
        public static event Action Changed;

        public static string StateFile => Path.Combine(LocalStore.Instance.DataDir, "universe-scan.json");

        /// <summary>
        /// Garante uma varredura. Devolve true quando realmente varreu; false
        /// quando o resultado ainda vale ou quando ja existe uma rodando.
        /// </summary>
        public static async Task<bool> EnsureAsync(bool adult, bool force)
        {
            if (!force && IsFresh(adult)) return false;

            if (!await Gate.WaitAsync(0).ConfigureAwait(true)) return false;
            try
            {
                if (!force && IsFresh(adult)) return false;

                var signature = Signature(adult);
                State.Running = true;
                State.Finished = false;
                State.HasRun = true;
                State.Error = string.Empty;
                State.Done = 0;
                State.WorksWithLinks = 0;
                State.Current = string.Empty;
                State.Total = 0;
                Notify();

                var works = LibraryWorks(adult);
                State.Total = works.Count;
                State.Universes = AutoUniverses();
                Notify();

                foreach (var entry in works)
                {
                    State.Current = entry.Title;
                    Notify();

                    try
                    {
                        await ScanOneAsync(entry, adult).ConfigureAwait(true);
                    }
                    catch (Exception ex)
                    {
                        State.Error = ex.Message;
                    }

                    State.Done++;
                    State.Universes = AutoUniverses();
                    Notify();
                }

                _lastSignature = signature;
                _lastRun = DateTime.UtcNow;
                State.Current = string.Empty;
                State.Finished = true;
                SaveMeta();
                return true;
            }
            finally
            {
                State.Running = false;
                Notify();
                Gate.Release();
            }
        }

        private static async Task ScanOneAsync(Entry entry, bool adult)
        {
            if (!SourceRegistry.Instance.Has(entry.Source)) return;

            var source = SourceRegistry.Instance.Get(entry.Source);
            var manga = await source.MangaAsync(entry.Id, adult).ConfigureAwait(true);
            if (manga == null) return;

            manga.Source = entry.Source;
            manga.Id = entry.Id;
            if (string.IsNullOrWhiteSpace(manga.Title)) manga.Title = entry.Title;

            var discovery = await UniverseFinder.DiscoverAsync(source, manga, adult).ConfigureAwait(true);
            if (discovery == null || !discovery.Any) return;

            if (UniverseFinder.Join(manga, discovery) != null)
                State.WorksWithLinks++;
        }

        private static int AutoUniverses() =>
            LocalStore.Instance.Collections.Count(c => c.IsUniverse && c.Auto);

        private static bool IsFresh(bool adult)
        {
            LoadMeta();
            return State.HasRun &&
                   string.Equals(_lastSignature, Signature(adult), StringComparison.Ordinal) &&
                   DateTime.UtcNow - _lastRun < Fresh;
        }

        private static string Signature(bool adult)
        {
            var store = LocalStore.Instance;
            var keys = store.Favorites.Select(f => f.Key)
                .Concat(store.History.Select(h => h.Key))
                .Where(k => !string.IsNullOrWhiteSpace(k))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(k => k, StringComparer.OrdinalIgnoreCase);

            var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0";
            return version + "|" + (adult ? "18" : "sf") + "|" + string.Join(";", keys);
        }

        private static List<Entry> LibraryWorks(bool adult)
        {
            var store = LocalStore.Instance;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<Entry>();

            void Add(string source, string id, string title, bool isAdult)
            {
                if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(id)) return;
                if (isAdult && !adult) return;
                if (!SourceRegistry.Instance.Has(source)) return;
                if (!seen.Add(source + ":" + id)) return;
                list.Add(new Entry { Source = source, Id = id, Title = title ?? string.Empty });
            }

            foreach (var favorite in store.Favorites)
                Add(favorite.Source, favorite.Id, favorite.Title, favorite.Adult);
            foreach (var history in store.History)
                Add(history.Source, history.MangaId, history.MangaTitle, history.Adult);

            return list;
        }

        private static void LoadMeta()
        {
            if (_loaded) return;
            _loaded = true;

            try
            {
                var file = StateFile;
                if (!File.Exists(file)) return;

                var meta = JsonSerializer.Deserialize<Meta>(File.ReadAllText(file));
                if (meta == null) return;

                _lastSignature = meta.Signature ?? string.Empty;
                _lastRun = meta.LastRun;
                State.HasRun = true;
                State.Finished = meta.LastRun > DateTime.MinValue;
                State.Total = meta.Works;
                State.Universes = AutoUniverses();
            }
            catch
            {
                // Metadado corrompido so custa uma nova varredura.
            }
        }

        private static void SaveMeta()
        {
            try
            {
                var meta = new Meta
                {
                    Signature = _lastSignature,
                    LastRun = _lastRun,
                    Works = State.Total,
                };
                Directory.CreateDirectory(LocalStore.Instance.DataDir);
                File.WriteAllText(StateFile, JsonSerializer.Serialize(meta));
            }
            catch
            {
            }
        }

        private static void Notify()
        {
            var handler = Changed;
            if (handler == null) return;
            try { handler(); } catch { }
        }
    }
}
