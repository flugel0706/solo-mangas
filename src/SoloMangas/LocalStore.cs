using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SoloMangasNative
{
    public sealed class FavEntry
    {
        public string Source { get; set; } = string.Empty;
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Cover { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public bool Adult { get; set; }
        public DateTime Added { get; set; } = DateTime.Now;

        /// <summary>Ultimo capitulo que o usuario ja viu na lista. Base da contagem de novidades.</summary>
        public string KnownChapterId { get; set; } = string.Empty;
        public string KnownChapterTitle { get; set; } = string.Empty;
        /// <summary>Capitulo mais novo devolvido pela fonte na ultima varredura.</summary>
        public string NewestChapterId { get; set; } = string.Empty;
        public string NewestChapterTitle { get; set; } = string.Empty;
        /// <summary>Capitulos lancados depois do ultimo que o usuario viu.</summary>
        public int NewChapters { get; set; }
        public DateTime LastScan { get; set; }
        /// <summary>Motivo da ultima varredura nao ter concluido. Vazio quando deu certo.</summary>
        public string ScanError { get; set; } = string.Empty;

        [JsonIgnore] public string Key => Source + ":" + Id;
    }

    public sealed class HistoryEntry
    {
        public string Source { get; set; } = string.Empty;
        public string MangaId { get; set; } = string.Empty;
        public string MangaTitle { get; set; } = string.Empty;
        public string Cover { get; set; } = string.Empty;
        public string ChapterId { get; set; } = string.Empty;
        public string ChapterTitle { get; set; } = string.Empty;
        public bool Adult { get; set; }
        public double Position { get; set; }
        public DateTime Updated { get; set; } = DateTime.Now;

        /// <summary>Ultimo capitulo que o usuario ja tinha visto nesta obra.</summary>
        public string KnownChapterId { get; set; } = string.Empty;
        /// <summary>Capitulo mais recente encontrado na ultima varredura.</summary>
        public string NewestChapterId { get; set; } = string.Empty;
        public string NewestChapterTitle { get; set; } = string.Empty;
        /// <summary>Quantos capitulos sairam depois do ultimo visto.</summary>
        public int NewChapters { get; set; }
        public DateTime LastScan { get; set; }
        public string ScanError { get; set; } = string.Empty;

        [JsonIgnore] public string Key => Source + ":" + MangaId;
    }

    /// <summary>Pesquisa recente de uma fonte (chips abaixo da barra de busca).</summary>
    public sealed class SearchEntry
    {
        public string Source { get; set; } = string.Empty;
        public string Query { get; set; } = string.Empty;
        public DateTime Used { get; set; } = DateTime.Now;

        [JsonIgnore] public string Key => Source + "\u0001" + Query.ToLowerInvariant();
    }

    /// <summary>Obra guardada dentro de uma colecao ou universo.</summary>
    public sealed class CollectionItem
    {
        public string Source { get; set; } = string.Empty;
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Cover { get; set; } = string.Empty;
        public bool Adult { get; set; }
        public DateTime Added { get; set; } = DateTime.Now;

        /// <summary>Relacao com o universo (ver <see cref="Relations"/>). Vazio = sem relacao.</summary>
        public string Relation { get; set; } = string.Empty;

        /// <summary>Verdadeiro quando a relacao foi inferida pelo app (e pode ser refeita).</summary>
        public bool RelationAuto { get; set; }

        // Posicao em cada ordem de leitura. Zero = ainda nao definida: a obra cai
        // para o fim da lista, ordenada pela data em que entrou no conjunto.
        public int ReleaseOrder { get; set; }
        public int ChronoOrder { get; set; }
        public int ReadingOrder { get; set; }
        public int CustomOrder { get; set; }

        /// <summary>Anotacao livre do usuario sobre esta obra dentro do conjunto.</summary>
        public string Note { get; set; } = string.Empty;

        [JsonIgnore] public string Key => Source + ":" + Id;
    }

    /// <summary>
    /// Conjunto de obras do usuario. Com <see cref="IsUniverse"/> falso e uma lista
    /// simples (como na 2.10); com verdadeiro e um universo/franquia, que ganha
    /// relacoes entre as obras e as quatro ordens de leitura.
    /// </summary>
    public sealed class Collection
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Nova colecao";
        public DateTime Created { get; set; } = DateTime.Now;
        public List<CollectionItem> Items { get; set; } = new List<CollectionItem>();

        public bool IsUniverse { get; set; }

        /// <summary>
        /// Universo montado pelo <see cref="UniverseFinder"/> a partir da busca da
        /// fonte. So um universo automatico e editado pelo app; um universo manual
        /// com o mesmo nome continua intocado.
        /// </summary>
        public bool Auto { get; set; }

        /// <summary>Descricao curta do universo, mostrada na pagina da franquia.</summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>Endereco da imagem de banner. Vazio = usa a capa da obra principal.</summary>
        public string Banner { get; set; } = string.Empty;

        /// <summary>Chave "Source:Id" da obra principal. Vazio = nenhuma definida.</summary>
        public string MainKey { get; set; } = string.Empty;

        /// <summary>Ordem de leitura ativa (ver <see cref="UniverseOrder"/>).</summary>
        public string Order { get; set; } = UniverseOrder.Release;

        [JsonIgnore] public string Key => Id;
    }

    public sealed class AppSettings
    {
        public bool Adult { get; set; }
        public string TitlePreference { get; set; } = "pt";
        public string LastSource { get; set; } = "bettermanga";
        public string LastGenre { get; set; } = string.Empty;
        /// <summary>Busca unificada: consulta todas as fontes de uma vez e agrupa títulos repetidos.</summary>
        public bool GlobalSearch { get; set; } = true;
        /// <summary>Leitor continuo: emenda o proximo capitulo no fim do atual.</summary>
        public bool ContinuousRead { get; set; } = true;
        /// <summary>Largura das paginas: 0 automatica, 1 compacta, 2 confortavel, 3 ampla.</summary>
        public int ReaderWidth { get; set; }
        /// <summary>Modo do leitor: "webtoon" (rolagem continua) ou "page" (pagina a pagina).</summary>
        public string ReaderMode { get; set; } = "webtoon";
        /// <summary>Ordem inicial dos capitulos na pagina da obra: true = ultimo primeiro.</summary>
        public bool ChapterOrderDesc { get; set; } = true;
        // Ultima geometria da janela (0 = usar o padrao).
        public double WindowW { get; set; }
        public double WindowH { get; set; }
        public bool WindowMaximized { get; set; }
        /// <summary>
        /// Origem das atualizacoes: URL do update.json, pasta local/rede, caminho
        /// de um .json ou vazio para usar o update.json ao lado do executavel e,
        /// na falta dele, a release oficial.
        /// </summary>
        public string UpdateSource { get; set; } = string.Empty;
        /// <summary>Verifica se ha versao nova ao abrir o app, sem atrapalhar a abertura.</summary>
        public bool CheckUpdatesOnStartup { get; set; } = true;
        /// <summary>Bloqueia o envio do token quando a API nao usa TLS.</summary>
        public bool RequireHttps { get; set; }
        /// <summary>Base da API do Mangeek. Vazio usa o padrao http://geekstations.com.br/api/v2/pt.</summary>
        public string ApiBase { get; set; } = string.Empty;
        /// <summary>Tema visual: "natal" (Natal vermelho, padrão da 2.9.6), "marinho" (Azul marinho) ou "sangue".</summary>
        public string Theme { get; set; } = "natal";
        /// <summary>Neve caindo na janela quando o tema Natal vermelho esta ativo.</summary>
        public bool NatalSnow { get; set; } = true;
        /// <summary>
        /// Animacoes curtas do app: entrada dos cards e troca de pagina. Fica
        /// separado do ajuste do Windows de proposito — este e o unico lugar
        /// onde o efeito e nosso, mede menos de 300 ms e nao atrapalha leitura.
        /// </summary>
        public bool Motion { get; set; } = true;
        /// <summary>Varre os favoritos atras de capitulos novos ao abrir o app.</summary>
        public bool CheckLibraryOnStartup { get; set; } = true;
        /// <summary>Avisa no Windows quando a varredura encontra capitulos novos.</summary>
        public bool NotifyNewChapters { get; set; } = true;
        /// <summary>Intervalo minimo, em horas, entre varreduras automaticas da biblioteca.</summary>
        public int LibraryScanHours { get; set; } = 6;
        /// <summary>Momento da ultima varredura completa da biblioteca.</summary>
        public DateTime LastLibraryScan { get; set; }
    }

    /// <summary>Resumo do que foi importado de um backup.</summary>
    public sealed class ImportResult
    {
        public int Favorites { get; set; }
        public int History { get; set; }
        public int Read { get; set; }
        public int Positions { get; set; }
        public int Searches { get; set; }
        public int Collections { get; set; }
        public int Skipped { get; set; }
        public int Total => Favorites + History + Read + Positions + Searches + Collections;
    }

    /// <summary>Estado local: favoritos, historico, lidos, posicoes e configuracoes.</summary>
    public sealed class LocalStore
    {
        public static LocalStore Instance { get; } = new LocalStore();

        private sealed class State
        {
            public AppSettings Settings { get; set; } = new AppSettings();
            public List<FavEntry> Favorites { get; set; } = new List<FavEntry>();
            public List<HistoryEntry> History { get; set; } = new List<HistoryEntry>();
            public List<SearchEntry> Searches { get; set; } = new List<SearchEntry>();
            public List<Collection> Collections { get; set; } = new List<Collection>();
            public List<string> Read { get; set; } = new List<string>();
            public Dictionary<string, double> Positions { get; set; } = new Dictionary<string, double>();
        }

        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        private readonly object _gate = new object();
        private State _state = new State();
        private HashSet<string> _readSet = new HashSet<string>(StringComparer.Ordinal);
        private int _savePending;

        /// <summary>
        /// Pasta do store.json. SOLO_DATA_DIR permite apontar para outra pasta,
        /// usado pelos testes e por quem quer o app portatil em um pendrive.
        /// </summary>
        public string DataDir { get; } = ResolveDataDir();

        private static string ResolveDataDir()
        {
            var custom = Environment.GetEnvironmentVariable("SOLO_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(custom)) return Path.GetFullPath(custom.Trim());
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SoloMangas");
        }

        public string StoreFile => Path.Combine(DataDir, "store.json");

        public AppSettings Settings => _state.Settings;

        public void Load()
        {
            lock (_gate)
            {
                try
                {
                    if (!File.Exists(StoreFile)) return;
                    var json = File.ReadAllText(StoreFile);
                    var loaded = JsonSerializer.Deserialize<State>(json, JsonOpts);
                    if (loaded != null) _state = loaded;
                    _state.Settings ??= new AppSettings();
                    _state.Favorites ??= new List<FavEntry>();
                    _state.History ??= new List<HistoryEntry>();
                    _state.Searches ??= new List<SearchEntry>();
                    _state.Collections ??= new List<Collection>();
                    _state.Read ??= new List<string>();
                    _state.Positions ??= new Dictionary<string, double>();
                    NormalizeCollections();
                    RepairLegacyText();
                    _readSet = new HashSet<string>(_state.Read, StringComparer.Ordinal);
                }
                catch
                {
                    // estado corrompido: segue com o padrao, sem derrubar o app
                }
            }
        }

        /// <summary>
        /// Conserta colecoes vindas de um store antigo ou editado a mao: id repetido,
        /// nome em branco ou lista nula quebrariam a tela de colecoes. Tambem normaliza
        /// os campos novos (universo, ordem, relacao) para o padrao da 2.11.
        /// </summary>
        private void NormalizeCollections()
        {
            _state.Collections.RemoveAll(c => c == null);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in _state.Collections)
            {
                c.Items ??= new List<CollectionItem>();
                c.Items.RemoveAll(i =>
                    i == null || string.IsNullOrWhiteSpace(i.Source) || string.IsNullOrWhiteSpace(i.Id));
                if (string.IsNullOrWhiteSpace(c.Id) || seen.Contains(c.Id))
                    c.Id = Guid.NewGuid().ToString("N");
                seen.Add(c.Id);
                c.Name = CleanName(c.Name);

                c.Description = CleanText(c.Description, 400);
                c.Banner = CleanText(c.Banner, 600);
                c.Order = UniverseOrder.Normalize(c.Order);

                foreach (var i in c.Items)
                {
                    i.Relation = Relations.Normalize(i.Relation);
                    i.Note = CleanText(i.Note, 300);
                    if (i.ReleaseOrder < 0) i.ReleaseOrder = 0;
                    if (i.ChronoOrder < 0) i.ChronoOrder = 0;
                    if (i.ReadingOrder < 0) i.ReadingOrder = 0;
                    if (i.CustomOrder < 0) i.CustomOrder = 0;
                }

                // A obra principal precisa existir de verdade; senao o selo aponta
                // para o nada e a pagina do universo abre sem destaque.
                if (!string.IsNullOrWhiteSpace(c.MainKey) &&
                    !c.Items.Any(i => SameKey(i.Key, c.MainKey)))
                    c.MainKey = string.Empty;

                // Store editado a mao pode ter varias obras "principal". A chave
                // manda: promove a primeira quando nao ha chave e limpa as extras.
                var mains = c.Items.Where(i => i.Relation == Relations.Main).ToList();
                if (mains.Count > 0)
                {
                    if (string.IsNullOrWhiteSpace(c.MainKey)) c.MainKey = mains[0].Key;
                    foreach (var extra in mains)
                        if (!SameKey(extra.Key, c.MainKey)) extra.Relation = string.Empty;
                }
            }
        }

        private static bool SameKey(string a, string b) =>
            string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Conserta textos que versões antigas gravaram com a codificação trocada
        /// ("CapÃtulo 34", "Capǟ…tulo 500.1"). Roda uma vez na leitura do store e
        /// vale para histórico e favoritos; o texto novo já entra certo.
        /// </summary>
        private void RepairLegacyText()
        {
            // Entradas criadas a partir de banners de anúncio do HQ Desejo não
            // são obras: o título salvo era "Página não encontrada".
            _state.History.RemoveAll(h =>
                (h.MangaId ?? string.Empty).IndexOf("/anuncio/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (h.ChapterId ?? string.Empty).IndexOf("/anuncio/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                string.Equals((h.MangaTitle ?? string.Empty).Trim(), "Página não encontrada", StringComparison.OrdinalIgnoreCase));

            foreach (var h in _state.History)
            {
                h.MangaTitle = FixText(h.MangaTitle);
                h.ChapterTitle = FixText(h.ChapterTitle);
            }

            foreach (var f in _state.Favorites)
            {
                f.Title = FixText(f.Title);
            }

            foreach (var s in _state.Searches)
            {
                s.Query = FixText(s.Query);
            }
        }

        private static string FixText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (text.IndexOf('\uFFFD') < 0 && text.IndexOf('Ã') < 0 &&
                text.IndexOf('Â') < 0 && text.IndexOf('ǟ') < 0) return text;

            // Caminho normal: os bytes UTF-8 foram lidos como Latin-1.
            try
            {
                var bytes = Encoding.Latin1.GetBytes(text);
                var fixedText = Encoding.UTF8.GetString(bytes);
                if (fixedText.IndexOf('\uFFFD') < 0 && fixedText.IndexOf('ǟ') < 0)
                    return fixedText;
            }
            catch
            {
            }

            // Perda irreversível: recupera ao menos "Capítulo N".
            var m = Regex.Match(text, @"tulo\s*(\d+(?:[.,]\d+)?)", RegexOptions.IgnoreCase);
            if (m.Success) return "Capítulo " + m.Groups[1].Value;

            var clean = Regex.Replace(text, "\uFFFD", string.Empty).Trim();
            return clean.Length > 0 ? clean : "Capítulo";
        }

        public void Save()
        {
            lock (_gate)
            {
                try
                {
                    Directory.CreateDirectory(DataDir);
                    var json = JsonSerializer.Serialize(_state, JsonOpts);
                    var tmp = StoreFile + ".tmp";
                    File.WriteAllText(tmp, json);

                    // Troca atômica: se o app morrer no meio, o store.json
                    // anterior continua inteiro. File.Copy por cima deixava o
                    // arquivo truncado quando a escrita era interrompida.
                    if (File.Exists(StoreFile))
                    {
                        var backup = StoreFile + ".bak";
                        try
                        {
                            File.Replace(tmp, StoreFile, backup, true);
                            return;
                        }
                        catch (Exception)
                        {
                            // Volume sem suporte a Replace (raro): cai no move.
                        }
                    }

                    File.Move(tmp, StoreFile, true);
                }
                catch
                {
                }
            }
        }

        /// <summary>
        /// Gravação agendada: junta várias mudanças (posição de leitura, histórico)
        /// em uma única escrita no disco, fora da thread da interface.
        /// </summary>
        public void SaveSoon()
        {
            if (Interlocked.Exchange(ref _savePending, 1) == 1) return;
            _ = Task.Run(async () =>
            {
                await Task.Delay(700).ConfigureAwait(false);
                Interlocked.Exchange(ref _savePending, 0);
                Save();
            });
        }

        /// <summary>Garante a gravação ao fechar o app.</summary>
        public void Flush()
        {
            Interlocked.Exchange(ref _savePending, 0);
            Save();
        }

        // ---------------- Favoritos ----------------
        public IReadOnlyList<FavEntry> Favorites
        {
            get { lock (_gate) return _state.Favorites.OrderByDescending(f => f.Added).ToList(); }
        }

        public bool IsFavorite(string source, string id)
        {
            lock (_gate)
                return _state.Favorites.Any(f =>
                    f.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && f.Id == id);
        }

        public bool ToggleFavorite(Manga m)
        {
            lock (_gate)
            {
                var hit = _state.Favorites.FirstOrDefault(f =>
                    f.Source.Equals(m.Source, StringComparison.OrdinalIgnoreCase) && f.Id == m.Id);
                if (hit != null)
                {
                    _state.Favorites.Remove(hit);
                    SaveSoon();
                    return false;
                }
                _state.Favorites.Add(new FavEntry
                {
                    Source = m.Source,
                    Id = m.Id,
                    Title = m.Title,
                    Cover = m.Cover,
                    Url = m.Url,
                    Adult = m.Adult,
                    Added = DateTime.Now,
                });
                SaveSoon();
                return true;
            }
        }

        public void RemoveFavorite(string source, string id)
        {
            lock (_gate)
            {
                _state.Favorites.RemoveAll(f =>
                    f.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && f.Id == id);
                SaveSoon();
            }
        }

        /// <summary>Total de capitulos novos somando todos os favoritos.</summary>
        public int UnseenCount
        {
            get { lock (_gate) return _state.Favorites.Sum(f => f.NewChapters); }
        }

        public FavEntry GetFavorite(string source, string id)
        {
            lock (_gate)
                return _state.Favorites.FirstOrDefault(f =>
                    f.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && f.Id == id);
        }

        /// <summary>
        /// Resultado de uma varredura numa obra. A primeira varredura apenas grava a
        /// linha de base; a partir dela, novidade e o que saiu depois do capitulo visto.
        /// </summary>
        public void SetFavoriteScan(string source, string id, List<Chapter> chapters, string error)
        {
            lock (_gate)
            {
                var fav = _state.Favorites.FirstOrDefault(f =>
                    f.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && f.Id == id);
                if (fav == null) return;

                fav.LastScan = DateTime.Now;
                fav.ScanError = error ?? string.Empty;
                if (chapters == null || chapters.Count == 0)
                {
                    // Guarda pelo menos a data e o erro: se o app fechar no meio
                    // da varredura, o resultado nao se perde.
                    SaveSoon();
                    return;
                }

                var list = ChapterOrder.Ascending(chapters);
                var newest = list[list.Count - 1];
                fav.NewestChapterId = newest.Id;
                fav.NewestChapterTitle = newest.Title;

                if (string.IsNullOrEmpty(fav.KnownChapterId))
                {
                    fav.KnownChapterId = newest.Id;
                    fav.KnownChapterTitle = newest.Title;
                    fav.NewChapters = 0;
                    SaveSoon();
                    return;
                }

                var index = list.FindIndex(c => string.Equals(c.Id, fav.KnownChapterId, StringComparison.Ordinal));
                if (index < 0)
                {
                    // A fonte renumerou ou trocou os ids: recalibra sem alarme falso.
                    fav.KnownChapterId = newest.Id;
                    fav.KnownChapterTitle = newest.Title;
                    fav.NewChapters = 0;
                    SaveSoon();
                    return;
                }

                fav.NewChapters = Math.Max(0, list.Count - 1 - index);
                SaveSoon();
            }
        }

        /// <summary>
        /// Marca a lista de capitulos como vista: o usuario abriu a obra, entao o que
        /// existe hoje deixa de contar como novidade a partir de agora.
        /// </summary>
        public void MarkFavoriteSeen(string source, string id, IEnumerable<Chapter> chapters)
        {
            lock (_gate)
            {
                var fav = _state.Favorites.FirstOrDefault(f =>
                    f.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && f.Id == id);
                if (fav == null) return;

                var list = ChapterOrder.Ascending(chapters);
                if (list.Count == 0) return;
                var newest = list[list.Count - 1];
                if (fav.KnownChapterId == newest.Id && fav.NewChapters == 0) return;

                fav.KnownChapterId = newest.Id;
                fav.KnownChapterTitle = newest.Title;
                fav.NewestChapterId = newest.Id;
                fav.NewestChapterTitle = newest.Title;
                fav.NewChapters = 0;
                SaveSoon();
            }
        }

        /// <summary>Novidade gravada para uma obra (favorito ou historico).</summary>
        public sealed class SeenState
        {
            public int NewChapters;
            public string NewestChapterId = string.Empty;
            public string NewestChapterTitle = string.Empty;
            public string LastScanText = string.Empty;
        }

        /// <summary>Conta novidades do favorito e, se nao houver, do historico.</summary>
        public SeenState GetSeenState(string source, string id)
        {
            lock (_gate)
            {
                var fav = _state.Favorites.FirstOrDefault(f =>
                    f.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && f.Id == id);
                if (fav != null)
                {
                    if (fav.NewChapters <= 0) return null;
                    return new SeenState
                    {
                        NewChapters = fav.NewChapters,
                        NewestChapterId = fav.NewestChapterId,
                        NewestChapterTitle = fav.NewestChapterTitle,
                        LastScanText = AgoShort(fav.LastScan),
                    };
                }

                var hist = _state.History.FirstOrDefault(h =>
                    h.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && h.MangaId == id);
                if (hist != null && hist.NewChapters > 0)
                {
                    return new SeenState
                    {
                        NewChapters = hist.NewChapters,
                        NewestChapterId = hist.NewestChapterId,
                        NewestChapterTitle = hist.NewestChapterTitle,
                        LastScanText = AgoShort(hist.LastScan),
                    };
                }

                return null;
            }
        }

        private static string AgoShort(DateTime when)
        {
            if (when == default) return string.Empty;
            var span = DateTime.Now - when;
            if (span.TotalMinutes < 1) return "agora";
            if (span.TotalMinutes < 60) return (int)span.TotalMinutes + " min atras";
            if (span.TotalHours < 24) return (int)span.TotalHours + " h atras";
            if (span.TotalDays < 7) return (int)span.TotalDays + " d atras";
            return when.ToString("dd/MM/yyyy");
        }

        /// <summary>Obras em "Continuar lendo" que ainda nao sao favoritas.</summary>
        public IReadOnlyList<HistoryEntry> HistoryOnlyScanTargets(bool adult)
        {
            lock (_gate)
            {
                var favKeys = new HashSet<string>(_state.Favorites.Select(f => f.Key), StringComparer.OrdinalIgnoreCase);
                return _state.History
                    .Where(h => !string.IsNullOrWhiteSpace(h.MangaId))
                    .Where(h => !favKeys.Contains(h.Source + ":" + h.MangaId))
                    .Where(h => adult || !h.Adult)
                    .OrderByDescending(h => h.Updated)
                    .Take(24)
                    .ToList();
            }
        }

        /// <summary>
        /// Registra a varredura de uma obra do historico (nao favorita). A primeira
        /// passada so cria a linha de base.
        /// </summary>
        public void SetHistoryScan(string source, string mangaId, List<Chapter> chapters, string error)
        {
            lock (_gate)
            {
                var hit = _state.History.FirstOrDefault(h =>
                    h.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && h.MangaId == mangaId);
                if (hit == null) return;

                hit.LastScan = DateTime.Now;
                hit.ScanError = error ?? string.Empty;
                if (chapters == null || chapters.Count == 0)
                {
                    SaveSoon();
                    return;
                }

                var list = ChapterOrder.Ascending(chapters);
                var newest = list[list.Count - 1];
                hit.NewestChapterId = newest.Id;
                hit.NewestChapterTitle = newest.Title;

                if (string.IsNullOrEmpty(hit.KnownChapterId))
                {
                    hit.KnownChapterId = newest.Id;
                    hit.NewChapters = 0;
                    SaveSoon();
                    return;
                }

                var index = list.FindIndex(c => string.Equals(c.Id, hit.KnownChapterId, StringComparison.Ordinal));
                if (index < 0)
                {
                    hit.KnownChapterId = newest.Id;
                    hit.NewChapters = 0;
                    SaveSoon();
                    return;
                }

                hit.NewChapters = Math.Max(0, list.Count - 1 - index);
                SaveSoon();
            }
        }

        /// <summary>
        /// Marca a obra do historico como vista e devolve quantas novidades havia.
        /// </summary>
        public int MarkHistorySeen(string source, string mangaId, IEnumerable<Chapter> chapters)
        {
            lock (_gate)
            {
                var hit = _state.History.FirstOrDefault(h =>
                    h.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && h.MangaId == mangaId);
                if (hit == null) return 0;

                var previous = hit.NewChapters;
                var list = ChapterOrder.Ascending(chapters);
                if (list.Count == 0) return previous;
                var newest = list[list.Count - 1];
                if (hit.KnownChapterId == newest.Id && hit.NewChapters == 0) return 0;

                hit.KnownChapterId = newest.Id;
                hit.NewestChapterId = newest.Id;
                hit.NewestChapterTitle = newest.Title;
                hit.NewChapters = 0;
                SaveSoon();
                return previous;
            }
        }

        /// <summary>Total de novidades: favoritos + obras do historico que nao sao favoritas.</summary>
        public int UnseenTotal
        {
            get
            {
                lock (_gate)
                {
                    var favKeys = new HashSet<string>(_state.Favorites.Select(f => f.Key), StringComparer.OrdinalIgnoreCase);
                    var favNews = _state.Favorites.Sum(f => f.NewChapters);
                    var histNews = _state.History
                        .Where(h => !favKeys.Contains(h.Source + ":" + h.MangaId))
                        .Sum(h => h.NewChapters);
                    return favNews + histNews;
                }
            }
        }

        // ---------------- Colecoes ----------------
        public IReadOnlyList<Collection> Collections
        {
            get
            {
                lock (_gate)
                    return _state.Collections
                        .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                        .ToList();
            }
        }

        public Collection GetCollection(string id)
        {
            lock (_gate) return _state.Collections.FirstOrDefault(c => c.Id == id);
        }

        public Collection CreateCollection(string name)
        {
            return CreateCollection(name, false, string.Empty, string.Empty);
        }

        public Collection CreateCollection(string name, bool isUniverse, string description, string banner)
        {
            lock (_gate)
            {
                var created = new Collection
                {
                    Name = CleanName(name),
                    Created = DateTime.Now,
                    IsUniverse = isUniverse,
                    Description = CleanText(description, 400),
                    Banner = CleanText(banner, 600),
                };
                _state.Collections.Add(created);
                SaveSoon();
                return created;
            }
        }

        public void RenameCollection(string id, string name)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == id);
                if (hit == null) return;
                hit.Name = CleanName(name);
                SaveSoon();
            }
        }

        /// <summary>Nome, descricao, tipo e banner de uma vez. Usado pelo dialogo de edicao.</summary>
        public void UpdateCollection(string id, string name, string description, bool isUniverse, string banner)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == id);
                if (hit == null) return;

                hit.Name = CleanName(name);
                hit.Description = CleanText(description, 400);
                hit.Banner = CleanText(banner, 600);

                if (hit.IsUniverse != isUniverse)
                {
                    hit.IsUniverse = isUniverse;
                    // Uma lista simples nao tem obra principal nem relacoes; os
                    // campos ficam limpos para a interface nao mostrar selo solto.
                    if (!isUniverse)
                    {
                        hit.MainKey = string.Empty;
                        foreach (var i in hit.Items) i.Relation = string.Empty;
                    }
                }
                SaveSoon();
            }
        }

        public void SetCollectionOrder(string id, string order)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == id);
                if (hit == null) return;
                hit.Order = UniverseOrder.Normalize(order);
                SaveSoon();
            }
        }

        /// <summary>Define (ou limpa, com chave vazia) a obra principal do universo.</summary>
        public void SetMainWork(string id, string source, string workId)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == id);
                if (hit == null) return;

                var key = (source ?? string.Empty) + ":" + (workId ?? string.Empty);
                if (!hit.Items.Any(i => SameKey(i.Key, key)))
                {
                    hit.MainKey = string.Empty;
                }
                else
                {
                    hit.MainKey = SameKey(hit.MainKey, key) ? string.Empty : key;
                }

                // A relacao "principal" acompanha a chave, senao o selo e a chave
                // contam historias diferentes na mesma tela.
                foreach (var item in hit.Items)
                {
                    if (item.Relation != Relations.Main) continue;
                    if (!SameKey(item.Key, hit.MainKey)) item.Relation = string.Empty;
                }

                SaveSoon();
            }
        }

        /// <summary>
        /// Relacao de uma obra dentro do universo. Marcar "principal" tambem define a
        /// obra principal; trocar para outra relacao limpa o selo se era ela.
        /// </summary>
        public void SetItemRelation(string collectionId, string source, string workId, string relation)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == collectionId);
                if (hit == null) return;

                var item = hit.Items.FirstOrDefault(i =>
                    i.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && i.Id == workId);
                if (item == null) return;

                item.Relation = Relations.Normalize(relation);
                item.RelationAuto = false;
                if (item.Relation == Relations.Main)
                {
                    // So uma obra principal: a anterior perde o rotulo.
                    foreach (var other in hit.Items)
                        if (!ReferenceEquals(other, item) && other.Relation == Relations.Main)
                            other.Relation = string.Empty;
                    hit.MainKey = item.Key;
                }
                else if (SameKey(hit.MainKey, item.Key))
                {
                    hit.MainKey = string.Empty;
                }

                SaveSoon();
            }
        }

        public void SetItemNote(string collectionId, string source, string workId, string note)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == collectionId);
                if (hit == null) return;
                var item = hit.Items.FirstOrDefault(i =>
                    i.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && i.Id == workId);
                if (item == null) return;
                item.Note = CleanText(note, 300);
                SaveSoon();
            }
        }

        /// <summary>Grava uma posicao so (a deteccao automatica usa a de lancamento).</summary>
        public void SetItemOrder(string collectionId, string source, string workId, string order, int value)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == collectionId);
                if (hit == null) return;
                var item = hit.Items.FirstOrDefault(i =>
                    i.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && i.Id == workId);
                if (item == null) return;

                UniverseOrder.SetValue(item, order, value);
                SaveSoon();
            }
        }

        /// <summary>
        /// Relacao inferida pelo app. Nao sobrescreve rotulo escolhido pelo
        /// usuario: so preenche vazio ou substitui outra inferencia.
        /// </summary>
        public void SetInferredRelation(string collectionId, string source, string workId, string relation)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == collectionId);
                if (hit == null) return;
                var item = hit.Items.FirstOrDefault(i =>
                    i.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && i.Id == workId);
                if (item == null) return;

                var normalized = Relations.Normalize(relation);
                if (normalized.Length == 0) return;
                if (!item.RelationAuto && item.Relation.Length > 0) return;
                if (item.Relation == normalized)
                {
                    item.RelationAuto = true;
                    SaveSoon();
                    return;
                }

                item.Relation = normalized;
                item.RelationAuto = true;
                if (normalized == Relations.Main)
                {
                    foreach (var other in hit.Items)
                    {
                        if (ReferenceEquals(other, item) || other.Relation != Relations.Main) continue;
                        other.Relation = string.Empty;
                        other.RelationAuto = false;
                    }
                    hit.MainKey = item.Key;
                }
                SaveSoon();
            }
        }

        /// <summary>Descricao curta de uma colecao (o universo automatico escreve a prova).</summary>
        public void SetCollectionDescription(string id, string description)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == id);
                if (hit == null) return;
                hit.Description = CleanText(description, 400);
                SaveSoon();
            }
        }

        /// <summary>Grava as quatro posicoes de uma obra de uma vez (dialogo de edicao).</summary>
        public void SetItemOrders(string collectionId, string source, string workId,
            int release, int chrono, int reading, int custom)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == collectionId);
                if (hit == null) return;
                var item = hit.Items.FirstOrDefault(i =>
                    i.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && i.Id == workId);
                if (item == null) return;

                item.ReleaseOrder = Math.Max(0, release);
                item.ChronoOrder = Math.Max(0, chrono);
                item.ReadingOrder = Math.Max(0, reading);
                item.CustomOrder = Math.Max(0, custom);
                SaveSoon();
            }
        }

        /// <summary>
        /// Move a obra uma casa para cima (-1) ou para baixo (+1) na ordem ativa,
        /// renumerando 1..n. Mexer na cronologica nao altera a de lancamento.
        /// </summary>
        public bool MoveItem(string collectionId, string source, string workId, string order, int delta)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == collectionId);
                if (hit == null) return false;

                UniverseOrder.Ensure(hit);
                var sorted = UniverseOrder.Sort(hit, order);
                var index = sorted.FindIndex(i =>
                    i.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && i.Id == workId);
                var target = index + delta;
                if (index < 0 || target < 0 || target >= sorted.Count) return false;

                var moved = sorted[index];
                sorted.RemoveAt(index);
                sorted.Insert(target, moved);

                for (var n = 0; n < sorted.Count; n++)
                    UniverseOrder.SetValue(sorted[n], order, n + 1);

                SaveSoon();
                return true;
            }
        }

        public void DeleteCollection(string id)
        {
            lock (_gate)
            {
                _state.Collections.RemoveAll(c => c.Id == id);
                SaveSoon();
            }
        }

        public bool IsInCollection(string collectionId, string source, string id)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == collectionId);
                return hit != null && hit.Items.Any(i =>
                    i.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && i.Id == id);
            }
        }

        /// <summary>Adiciona ou remove a obra da colecao. Devolve true quando adicionou.</summary>
        public bool ToggleInCollection(string collectionId, Manga manga)
        {
            if (manga == null) return false;
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == collectionId);
                if (hit == null) return false;

                var existing = hit.Items.FirstOrDefault(i =>
                    i.Source.Equals(manga.Source, StringComparison.OrdinalIgnoreCase) && i.Id == manga.Id);
                if (existing != null)
                {
                    hit.Items.Remove(existing);
                    if (SameKey(hit.MainKey, existing.Key)) ClearMain(hit);
                    SaveSoon();
                    return false;
                }

                // A obra nova entra no fim de todas as ordens. Assim ela nao rouba
                // a posicao de ninguem e o usuario so precisa mover se quiser.
                UniverseOrder.Ensure(hit);
                hit.Items.Add(new CollectionItem
                {
                    Source = manga.Source,
                    Id = manga.Id,
                    Title = manga.Title,
                    Cover = manga.Cover,
                    Adult = manga.Adult,
                    Added = DateTime.Now,
                    ReleaseOrder = NextOrder(hit, UniverseOrder.Release),
                    ChronoOrder = NextOrder(hit, UniverseOrder.Chrono),
                    ReadingOrder = NextOrder(hit, UniverseOrder.Reading),
                    CustomOrder = NextOrder(hit, UniverseOrder.Custom),
                });
                SaveSoon();
                return true;
            }
        }

        private static int NextOrder(Collection collection, string order) =>
            collection.Items.Count == 0
                ? 1
                : collection.Items.Max(i => UniverseOrder.ValueOf(i, order)) + 1;

        public void RemoveFromCollection(string collectionId, string source, string id)
        {
            lock (_gate)
            {
                var hit = _state.Collections.FirstOrDefault(c => c.Id == collectionId);
                if (hit == null) return;

                var key = (source ?? string.Empty) + ":" + (id ?? string.Empty);
                hit.Items.RemoveAll(i =>
                    i.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && i.Id == id);
                if (SameKey(hit.MainKey, key)) ClearMain(hit);

                SaveSoon();
            }
        }

        /// <summary>Limpa a obra principal e o rotulo "principal" que sobrou nas obras.</summary>
        private static void ClearMain(Collection collection)
        {
            collection.MainKey = string.Empty;
            foreach (var item in collection.Items)
                if (item.Relation == Relations.Main) item.Relation = string.Empty;
        }

        /// <summary>Colecoes em que a obra esta, na ordem do nome.</summary>
        public IReadOnlyList<Collection> CollectionsOf(string source, string id)
        {
            lock (_gate)
                return _state.Collections
                    .Where(c => c.Items.Any(i =>
                        i.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && i.Id == id))
                    .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
        }

        private static string CleanName(string name)
        {
            var text = Regex.Replace((name ?? string.Empty).Trim(), @"\s+", " ");
            if (text.Length == 0) return "Colecao";
            return text.Length <= 60 ? text : text.Substring(0, 60).TrimEnd();
        }

        /// <summary>Texto livre (descricao, anotacao, banner): preserva quebras de linha e corta no limite.</summary>
        private static string CleanText(string text, int max)
        {
            var value = (text ?? string.Empty).Replace("\r\n", "\n").Trim();
            if (value.Length == 0) return string.Empty;
            return value.Length <= max ? value : value.Substring(0, max).TrimEnd();
        }

        // ---------------- Lidos ----------------
        public bool IsRead(string source, string chapterId)
        {
            lock (_gate) return _readSet.Contains(source + ":" + chapterId);
        }

        public void MarkRead(string source, string chapterId)
        {
            lock (_gate)
            {
                var key = source + ":" + chapterId;
                if (_readSet.Contains(key)) return;
                _readSet.Add(key);
                _state.Read.Add(key);
                if (_state.Read.Count > 5000)
                {
                    var drop = _state.Read.Take(1000).ToList();
                    _state.Read.RemoveRange(0, 1000);
                    foreach (var d in drop) _readSet.Remove(d);
                }
                SaveSoon();
            }
        }

        public int ReadCount(string source, IEnumerable<Chapter> chapters)
        {
            lock (_gate)
                return chapters.Count(c => _readSet.Contains(source + ":" + c.Id));
        }

        // ---------------- Historico ----------------
        public IReadOnlyList<HistoryEntry> History
        {
            get { lock (_gate) return _state.History.OrderByDescending(h => h.Updated).ToList(); }
        }

        public HistoryEntry GetHistory(string source, string mangaId)
        {
            lock (_gate)
                return _state.History.FirstOrDefault(h =>
                    h.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && h.MangaId == mangaId);
        }

        public void UpsertHistory(HistoryEntry entry)
        {
            lock (_gate)
            {
                var hit = _state.History.FirstOrDefault(h =>
                    h.Source.Equals(entry.Source, StringComparison.OrdinalIgnoreCase) && h.MangaId == entry.MangaId);
                if (hit == null)
                {
                    _state.History.Add(entry);
                }
                else
                {
                    hit.ChapterId = entry.ChapterId;
                    hit.ChapterTitle = entry.ChapterTitle;
                    hit.Position = entry.Position;
                    hit.Adult = entry.Adult;
                    hit.Updated = DateTime.Now;
                    if (!string.IsNullOrWhiteSpace(entry.MangaTitle)) hit.MangaTitle = entry.MangaTitle;
                    if (!string.IsNullOrWhiteSpace(entry.Cover)) hit.Cover = entry.Cover;
                    // Campos de novidade ficam com o scanner: nao zerar ao ler.
                }
                if (_state.History.Count > 500)
                {
                    var keep = _state.History.OrderByDescending(h => h.Updated).Take(400).ToList();
                    _state.History = keep;
                }
                SaveSoon();
            }
        }

        public void RemoveHistory(string source, string mangaId)
        {
            lock (_gate)
            {
                _state.History.RemoveAll(h =>
                    h.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && h.MangaId == mangaId);
                SaveSoon();
            }
        }

        public void ClearHistory()
        {
            lock (_gate)
            {
                _state.History.Clear();
                SaveSoon();
            }
        }

        // ---------------- Pesquisas recentes ----------------
        public IReadOnlyList<SearchEntry> RecentSearches(string source, int max = 10)
        {
            lock (_gate)
            {
                return _state.Searches
                    .Where(s => s.Source.Equals(source, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(s => s.Used)
                    .Take(max)
                    .ToList();
            }
        }

        public void AddSearch(string source, string query)
        {
            query = (query ?? string.Empty).Trim();
            if (query.Length < 2) return;
            lock (_gate)
            {
                _state.Searches.RemoveAll(s =>
                    s.Source.Equals(source, StringComparison.OrdinalIgnoreCase) &&
                    s.Query.Equals(query, StringComparison.OrdinalIgnoreCase));
                _state.Searches.Add(new SearchEntry
                {
                    Source = source,
                    Query = query,
                    Used = DateTime.Now,
                });
                if (_state.Searches.Count > 200)
                    _state.Searches = _state.Searches.OrderByDescending(s => s.Used).Take(150).ToList();
                SaveSoon();
            }
        }

        public void ClearSearches(string source)
        {
            lock (_gate)
            {
                _state.Searches.RemoveAll(s => s.Source.Equals(source, StringComparison.OrdinalIgnoreCase));
                SaveSoon();
            }
        }

        // ---------------- Backup ----------------
        /// <summary>
        /// Restaura favoritos, historico, lidos, posicoes e pesquisas de um
        /// store.json exportado. Faz mescla: nada do estado atual e apagado e
        /// entradas repetidas sao mantidas uma unica vez.
        /// </summary>
        public ImportResult ImportBackup(string path)
        {
            var info = new FileInfo(path);
            if (!info.Exists)
                throw new Exception("Arquivo de backup nao encontrado.");
            if (info.Length > 20L * 1024 * 1024)
                throw new Exception("Backup maior que 20 MB. Importe um arquivo gerado pelo proprio app.");

            var json = File.ReadAllText(path);
            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(json, new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip,
                });
            }
            catch (JsonException)
            {
                throw new Exception("O arquivo selecionado nao e um JSON valido.");
            }

            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    throw new Exception("O arquivo selecionado nao parece ser um backup do Solo Mangas.");

                LimitArray(root, "Favorites", 5000);
                LimitArray(root, "History", 5000);
                LimitArray(root, "Read", 20000);
                LimitArray(root, "Searches", 2000);
                LimitArray(root, "Collections", 200);
                LimitObject(root, "Positions", 20000);

                var result = new ImportResult();
                lock (_gate)
                {
                    // -------- favoritos --------
                    if (root.TryGetProperty("Favorites", out var favs) && favs.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in favs.EnumerateArray())
                        {
                            var source = Text(el, "Source");
                            var id = Text(el, "Id");
                            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(id))
                            {
                                result.Skipped++;
                                continue;
                            }
                            var exists = _state.Favorites.Any(f =>
                                f.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && f.Id == id);
                            if (exists)
                            {
                                result.Skipped++;
                                continue;
                            }
                            _state.Favorites.Add(new FavEntry
                            {
                                Source = source,
                                Id = id,
                                Title = Text(el, "Title"),
                                Cover = Text(el, "Cover"),
                                Url = Text(el, "Url"),
                                Adult = Bool(el, "Adult"),
                                Added = Date(el, "Added") ?? DateTime.Now,
                            });
                            result.Favorites++;
                        }
                    }

                    // -------- historico --------
                    if (root.TryGetProperty("History", out var hist) && hist.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in hist.EnumerateArray())
                        {
                            var source = Text(el, "Source");
                            var mangaId = Text(el, "MangaId");
                            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(mangaId))
                            {
                                result.Skipped++;
                                continue;
                            }

                            var when = Date(el, "Updated") ?? DateTime.Now;
                            var existing = _state.History.FirstOrDefault(h =>
                                h.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && h.MangaId == mangaId);
                            if (existing == null)
                            {
                                _state.History.Add(new HistoryEntry
                                {
                                    Source = source,
                                    MangaId = mangaId,
                                    MangaTitle = Text(el, "MangaTitle"),
                                    Cover = Text(el, "Cover"),
                                    ChapterId = Text(el, "ChapterId"),
                                    ChapterTitle = Text(el, "ChapterTitle"),
                                    Adult = Bool(el, "Adult"),
                                    Position = Clamp01(Number(el, "Position")),
                                    Updated = when,
                                });
                                result.History++;
                                continue;
                            }

                            // Mantem o capitulo mais recente entre o atual e o backup.
                            if (when <= existing.Updated)
                            {
                                result.Skipped++;
                                continue;
                            }
                            existing.ChapterId = Text(el, "ChapterId");
                            existing.ChapterTitle = Text(el, "ChapterTitle");
                            existing.Position = Clamp01(Number(el, "Position"));
                            existing.Updated = when;
                            if (!string.IsNullOrWhiteSpace(Text(el, "MangaTitle"))) existing.MangaTitle = Text(el, "MangaTitle");
                            if (!string.IsNullOrWhiteSpace(Text(el, "Cover"))) existing.Cover = Text(el, "Cover");
                            result.History++;
                        }
                    }

                    // -------- capitulos lidos --------
                    if (root.TryGetProperty("Read", out var read) && read.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in read.EnumerateArray())
                        {
                            if (el.ValueKind != JsonValueKind.String) continue;
                            var key = el.GetString();
                            if (string.IsNullOrWhiteSpace(key) || !key.Contains(':')) continue;
                            if (!_readSet.Add(key))
                            {
                                result.Skipped++;
                                continue;
                            }
                            _state.Read.Add(key);
                            result.Read++;
                        }
                        if (_state.Read.Count > 5000)
                        {
                            var drop = _state.Read.Take(1000).ToList();
                            _state.Read.RemoveRange(0, 1000);
                            foreach (var d in drop) _readSet.Remove(d);
                        }
                    }

                    // -------- posicoes --------
                    if (root.TryGetProperty("Positions", out var pos) && pos.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var p in pos.EnumerateObject())
                        {
                            if (!p.Value.TryGetDouble(out var v)) continue;
                            _state.Positions[p.Name] = Clamp01(v);
                            result.Positions++;
                        }
                    }

                    // -------- pesquisas recentes --------
                    if (root.TryGetProperty("Searches", out var searches) && searches.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in searches.EnumerateArray())
                        {
                            var source = Text(el, "Source");
                            var query = Text(el, "Query");
                            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(query))
                            {
                                result.Skipped++;
                                continue;
                            }
                            var exists = _state.Searches.Any(s =>
                                s.Source.Equals(source, StringComparison.OrdinalIgnoreCase) &&
                                s.Query.Equals(query, StringComparison.OrdinalIgnoreCase));
                            if (exists)
                            {
                                result.Skipped++;
                                continue;
                            }
                            _state.Searches.Add(new SearchEntry
                            {
                                Source = source,
                                Query = query,
                                Used = Date(el, "Used") ?? DateTime.Now,
                            });
                            result.Searches++;
                        }
                        if (_state.Searches.Count > 200)
                            _state.Searches = _state.Searches.OrderByDescending(s => s.Used).Take(150).ToList();
                    }

                    // -------- colecoes --------
                    if (root.TryGetProperty("Collections", out var cols) && cols.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in cols.EnumerateArray())
                        {
                            if (el.ValueKind != JsonValueKind.Object)
                            {
                                result.Skipped++;
                                continue;
                            }

                            var rawName = Text(el, "Name");
                            if (string.IsNullOrWhiteSpace(rawName))
                            {
                                result.Skipped++;
                                continue;
                            }
                            var name = CleanName(rawName);

                            // Mescla por nome: importar duas vezes nao duplica a colecao.
                            var target = _state.Collections.FirstOrDefault(c =>
                                c.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase));
                            var isNew = target == null;
                            if (isNew)
                            {
                                target = new Collection
                                {
                                    Name = name,
                                    Created = Date(el, "Created") ?? DateTime.Now,
                                };
                                _state.Collections.Add(target);
                            }

                            // Campos de universo: o backup so acrescenta, nunca
                            // rebaixa um universo a lista nem apaga a descricao local.
                            if (Bool(el, "IsUniverse")) target.IsUniverse = true;
                            var importedDesc = CleanText(Text(el, "Description"), 400);
                            if (importedDesc.Length > 0 && target.Description.Length == 0)
                                target.Description = importedDesc;
                            var importedBanner = CleanText(Text(el, "Banner"), 600);
                            if (importedBanner.Length > 0 && target.Banner.Length == 0)
                                target.Banner = importedBanner;

                            // A ordem ativa e preferencia de tela: so entra quando a
                            // colecao e nova, para nao trocar a escolha do usuario.
                            var importedOrder = Text(el, "Order");
                            if (isNew && UniverseOrder.IsValid(importedOrder))
                                target.Order = UniverseOrder.Normalize(importedOrder);
                            var importedMain = Text(el, "MainKey");

                            if (!el.TryGetProperty("Items", out var items) || items.ValueKind != JsonValueKind.Array)
                                continue;

                            foreach (var it in items.EnumerateArray())
                            {
                                var source = Text(it, "Source");
                                var id = Text(it, "Id");
                                if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(id))
                                {
                                    result.Skipped++;
                                    continue;
                                }
                                if (target.Items.Any(i =>
                                    i.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && i.Id == id))
                                {
                                    result.Skipped++;
                                    continue;
                                }
                                target.Items.Add(new CollectionItem
                                {
                                    Source = source,
                                    Id = id,
                                    Title = Text(it, "Title"),
                                    Cover = Text(it, "Cover"),
                                    Adult = Bool(it, "Adult"),
                                    Added = Date(it, "Added") ?? DateTime.Now,
                                    Relation = Relations.Normalize(Text(it, "Relation")),
                                    ReleaseOrder = (int)Number(it, "ReleaseOrder"),
                                    ChronoOrder = (int)Number(it, "ChronoOrder"),
                                    ReadingOrder = (int)Number(it, "ReadingOrder"),
                                    CustomOrder = (int)Number(it, "CustomOrder"),
                                    Note = CleanText(Text(it, "Note"), 300),
                                });
                                result.Collections++;
                            }

                            // A principal so vale se a obra entrou nesta importacao
                            // (ou ja estava na colecao); senao o selo aponta para o nada.
                            if (!string.IsNullOrWhiteSpace(importedMain) &&
                                target.Items.Any(i => SameKey(i.Key, importedMain)))
                                target.MainKey = importedMain;
                        }
                    }

                    Save();
                }
                return result;
            }
        }

        private static void LimitArray(JsonElement root, string name, int max)
        {
            if (root.TryGetProperty(name, out var el) &&
                el.ValueKind == JsonValueKind.Array &&
                el.GetArrayLength() > max)
                throw new Exception("Backup com " + name + " acima do limite de " + max + " itens.");
        }

        private static void LimitObject(JsonElement root, string name, int max)
        {
            if (!root.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Object) return;
            var count = 0;
            foreach (var _ in el.EnumerateObject())
            {
                if (++count > max)
                    throw new Exception("Backup com " + name + " acima do limite de " + max + " itens.");
            }
        }

        private static string Text(JsonElement el, string name) =>
            el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) &&
            v.ValueKind == JsonValueKind.String ? v.GetString() : string.Empty;

        private static bool Bool(JsonElement el, string name) =>
            el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) &&
            (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False) && v.GetBoolean();

        private static double Number(JsonElement el, string name) =>
            el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) &&
            v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : 0;

        private static DateTime? Date(JsonElement el, string name)
        {
            var text = Text(el, name);
            return DateTime.TryParse(text, out var d) ? d : null;
        }

        private static double Clamp01(double value) => Math.Max(0, Math.Min(1, value));

        // ---------------- Posicoes ----------------
        public double GetPosition(string source, string chapterId)
        {
            lock (_gate)
                return _state.Positions.TryGetValue(source + ":" + chapterId, out var v) ? v : 0;
        }

        public void SetPosition(string source, string chapterId, double ratio)
        {
            lock (_gate)
            {
                _state.Positions[source + ":" + chapterId] = Math.Max(0, Math.Min(1, ratio));
            }
            SaveSoon();
        }
    }
}

