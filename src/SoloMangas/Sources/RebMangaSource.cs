using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HtmlAgilityPack;

namespace SoloMangasNative
{
    /// <summary>
    /// RebManga (rebmanga.com): manhwas, mangás e webtoons em português.
    ///
    /// Site WordPress com o tema MangaVerse. O catálogo em /pt/ pagina por
    /// ?page=N e a busca por ?s=; a obra fica em /pt/manga/&lt;slug&gt;.html e
    /// os capítulos em /pt/&lt;slug&gt;/&lt;slug&gt;-capitulo-N.html.
    ///
    /// A página da obra mostra só os 10 capítulos mais recentes; o resto vem do
    /// admin-ajax.php do tema (action=mangaverse_load_more, type=series), que
    /// aceita o nonce público da própria página e não exige cookie.
    /// </summary>
    public sealed class RebMangaSource : ISource
    {
        private const string Site = "https://www.rebmanga.com";
        private const string Lang = "/pt";

        // A home do site tem ~140 KB e é lida só para pegar o nonce do AJAX.
        // Baixá-la a cada página custa caro quando o site engasga (medido:
        // 24 s por requisição); guardar por alguns minutos resolve sem risco,
        // porque o nonce só é usado para pedir mais obras do catálogo.
        private static readonly Dictionary<string, (DateTime At, string Html)> HomeCache =
            new Dictionary<string, (DateTime At, string Html)>(StringComparer.Ordinal);
        private static readonly object HomeGate = new object();
        private static readonly TimeSpan HomeTtl = TimeSpan.FromMinutes(8);

        private static async Task<string> HomeHtmlAsync(string url, bool force)
        {
            if (!force)
            {
                lock (HomeGate)
                {
                    if (HomeCache.TryGetValue(url, out var hit) &&
                        DateTime.UtcNow - hit.At < HomeTtl)
                        return hit.Html;
                }
            }

            var html = await HtmlHttp.GetAsync(url, Site + Lang + "/").ConfigureAwait(false);

            lock (HomeGate)
            {
                if (HomeCache.Count > 8) HomeCache.Clear();
                HomeCache[url] = (DateTime.UtcNow, html);
            }

            return html;
        }

        public string Key => "rebmanga";
        public string Name => "RebManga";
        public bool SupportsLogin => false;
        public bool AdultOnly => false;

        // ------------------------------------------------------------------
        // Auxiliares
        // ------------------------------------------------------------------
        private static HtmlDocument Load(string html)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html ?? string.Empty);
            return doc;
        }

        private static string Text(HtmlNode node)
        {
            if (node == null) return string.Empty;
            return Regex.Replace(WebUtility.HtmlDecode(node.InnerText ?? string.Empty), "\\s+", " ").Trim();
        }

        private static string Attr(HtmlNode node, string name)
        {
            if (node == null) return string.Empty;
            return WebUtility.HtmlDecode(node.GetAttributeValue(name, string.Empty) ?? string.Empty).Trim();
        }

        private static string Abs(string url)
        {
            var u = (url ?? string.Empty).Trim();
            if (u.Length == 0) return string.Empty;
            if (u.StartsWith("//", StringComparison.Ordinal)) return "https:" + u;
            if (u.StartsWith("/", StringComparison.Ordinal)) return Site + u;
            if (u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return u;
            return Site + "/" + u.TrimStart('/');
        }

        private static string SlugOf(string value)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length == 0) return string.Empty;
            var m = Regex.Match(text, @"/manga/([a-z0-9][a-z0-9\-]*)\.html", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value;
            m = Regex.Match(text, @"^([a-z0-9][a-z0-9\-]*)\.html$", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value;
            return text.Trim('/');
        }

        private static string WorkUrl(string slug) => Site + Lang + "/manga/" + slug + ".html";

        /// <summary>O site sufixa todo título com " PT"; o sufixo não é parte do nome.</summary>
        private static string CleanTitle(string raw)
        {
            var text = Regex.Replace((raw ?? string.Empty).Trim(), "\\s+", " ");
            text = Regex.Replace(text, "\\s+PT$", string.Empty, RegexOptions.IgnoreCase);
            return text.Trim();
        }

        private static string CoverOf(HtmlNode card)
        {
            var thumb = card.SelectSingleNode(".//div[contains(@class,'series-card-thumb')]");
            var style = Attr(thumb, "style");
            var m = Regex.Match(style, @"url\(['""]?([^'"")]+)['""]?\)");
            if (m.Success) return Abs(m.Groups[1].Value);

            var img = card.SelectSingleNode(".//img");
            var src = Attr(img, "src");
            if (src.Length == 0) src = Attr(img, "data-src");
            return Abs(src);
        }

        // ------------------------------------------------------------------
        // Catálogo
        // ------------------------------------------------------------------
        public async Task<CatalogResult> CatalogAsync(SourceQuery query)
        {
            var page = Math.Max(1, query.Page);
            var search = !string.IsNullOrWhiteSpace(query.Q);

            var url = search
                ? Site + Lang + "/?s=" + Uri.EscapeDataString(query.Q.Trim())
                : Site + Lang + "/";

            var html = await HomeHtmlAsync(url, false).ConfigureAwait(false);

            // ?page=N devolve sempre a primeira página: o site só avança pelo
            // botão "carregar mais", que chama admin-ajax.php. Da página 2 em
            // diante o conteúdo vem do AJAX, não do HTML da URL.
            string chunk = null;
            if (page > 1)
            {
                var term = search ? query.Q.Trim() : null;
                chunk = await CatalogPageAsync(html, page, term).ConfigureAwait(false);

                // Nonce vencido ou lote recusado: vale uma segunda tentativa com
                // a home recém-baixada, porque o nonce muda a cada sessão.
                if (chunk == null)
                {
                    html = await HomeHtmlAsync(url, true).ConfigureAwait(false);
                    chunk = await CatalogPageAsync(html, page, term).ConfigureAwait(false);
                }

                // Sem lote não há página nova. Devolver a página 1 aqui faria o
                // app pedir página 3, 4, 5… recebendo sempre as mesmas 20 obras.
                if (chunk == null)
                    return new CatalogResult { Page = page, HasMore = false };
            }

            var doc = Load(chunk ?? html);

            var result = new CatalogResult { Page = page };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var card in doc.DocumentNode.SelectNodes("//div[contains(@class,'series-card')]")
                     ?? Enumerable.Empty<HtmlNode>())
            {
                var link = card.SelectSingleNode(".//a[contains(@class,'series-card-link')]")
                           ?? card.SelectSingleNode(".//a[@href]");
                var href = Attr(link, "href");
                var slug = SlugOf(href);
                if (slug.Length == 0 || !seen.Add(slug)) continue;

                var title = CleanTitle(Text(card.SelectSingleNode(".//*[contains(@class,'series-card-title')]")));
                if (title.Length == 0) title = CleanTitle(Attr(link, "title"));
                if (title.Length == 0) title = slug.Replace('-', ' ');

                result.Items.Add(new Manga
                {
                    Source = Key,
                    Id = slug,
                    Title = title,
                    Cover = CoverOf(card),
                    Adult = false,
                    Url = WorkUrl(slug),
                });
            }

            result.HasMore = result.Items.Count >= 20;
            return result;
        }

        /// <summary>
        /// Pede uma página do catálogo ao admin-ajax.php do tema, que é o mesmo
        /// caminho do botão "carregar mais" do site. Devolve o HTML do lote ou
        /// null quando o site recusa.
        /// </summary>
        private static async Task<string> CatalogPageAsync(string html, int page, string searchTerm)
        {
            var nonce = Regex.Match(html, "\"nonce\"\\s*:\\s*\"([a-f0-9]+)\"").Groups[1].Value;
            if (nonce.Length == 0) return null;

            var fields = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("action", "mangaverse_load_more"),
                new KeyValuePair<string, string>("nonce", nonce),
                new KeyValuePair<string, string>("page", page.ToString(CultureInfo.InvariantCulture)),
                new KeyValuePair<string, string>("type", searchTerm != null ? "search" : "series_grid"),
                new KeyValuePair<string, string>("lang", "pt"),
            };
            if (searchTerm != null)
                fields.Add(new KeyValuePair<string, string>("search_query", searchTerm));

            var body = await HtmlHttp.PostFormAsync(
                Site + "/wp-admin/admin-ajax.php", fields, Site + Lang + "/").ConfigureAwait(false);

            try
            {
                using var json = JsonDocument.Parse(body);
                if (!json.RootElement.TryGetProperty("success", out var ok) || !ok.GetBoolean()) return null;
                if (!json.RootElement.TryGetProperty("data", out var data)) return null;
                return data.TryGetProperty("html", out var h) ? h.GetString() : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        // ------------------------------------------------------------------
        // Obra
        // ------------------------------------------------------------------
        public async Task<Manga> MangaAsync(string id, bool adult)
        {
            var slug = SlugOf(id);
            if (slug.Length == 0) throw new Exception("Obra inválida.");

            var url = WorkUrl(slug);
            var html = await HtmlHttp.GetAsync(url, Site + Lang + "/").ConfigureAwait(false);
            var doc = Load(html);

            var title = CleanTitle(Text(doc.DocumentNode.SelectSingleNode("//h1[contains(@class,'series-title')]")));
            if (title.Length == 0) title = CleanTitle(Meta(html, "og:title"));
            if (title.Length == 0) title = slug.Replace('-', ' ');

            var cover = Meta(html, "og:image");

            var desc = Text(doc.DocumentNode.SelectSingleNode("//*[contains(@class,'series-description')]"));
            if (IsFiller(desc))
            {
                // O site não publica sinopse: o bloco é texto de SEO gerado
                // automaticamente, igual para toda obra. Melhor dizer o que se
                // sabe do que apresentar propaganda como resumo da história.
                var chapters = Regex.Match(html, "([\\d.]+)\\s*Cap[ií]tulos?", RegexOptions.IgnoreCase);
                desc = chapters.Success
                    ? "O RebManga não publica a sinopse desta obra. " + chapters.Groups[1].Value +
                      " capítulos disponíveis em português."
                    : "O RebManga não publica a sinopse desta obra.";
            }
            else if (desc.Length > 700)
            {
                var cut = desc.LastIndexOf(' ', 700);
                desc = desc.Substring(0, cut > 400 ? cut : 700).TrimEnd(' ', ',', '.') + "…";
            }

            return new Manga
            {
                Source = Key,
                Id = slug,
                Title = title,
                Cover = cover,
                Description = desc,
                Adult = false,
                Url = url,
            };
        }

        /// <summary>
        /// O RebManga preenche a "sinopse" com texto de SEO gerado por IA, sempre
        /// no mesmo molde ("destaca-se no catálogo…", "Impressão Crítica…"). Não
        /// é resumo da história: tratar como sinopse engana quem abre a obra.
        /// </summary>
        private static bool IsFiller(string desc)
        {
            if (string.IsNullOrWhiteSpace(desc)) return true;
            var text = desc.ToLowerInvariant();
            if (text.Length < 240) return false;

            var signs = new[]
            {
                "destaca-se no catálogo",
                "consolida-se no catálogo",
                "surge no catálogo",
                "no catálogo do rebmanga",
                "no catálogo da rebmanga",
                "impressão crítica",
                "imersão crítica",
                "análise aprofundada",
                "critical impression",
                "formato manhwa digital contemporâneo",
                "narrativas contemporâneas de",
            };

            foreach (var sign in signs)
                if (text.Contains(sign)) return true;

            return false;
        }

        private static string Meta(string html, string property)
        {
            var m = Regex.Match(html ?? string.Empty,
                "property=\"" + Regex.Escape(property) + "\"\\s+content=\"([^\"]*)\"", RegexOptions.IgnoreCase);
            return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value).Trim() : string.Empty;
        }

        // ------------------------------------------------------------------
        // Capítulos
        // ------------------------------------------------------------------
        public async Task<List<Chapter>> ChaptersAsync(string id)
        {
            var slug = SlugOf(id);
            if (slug.Length == 0) throw new Exception("Obra inválida.");

            var html = await HtmlHttp.GetAsync(WorkUrl(slug), Site + Lang + "/").ConfigureAwait(false);
            var doc = Load(html);

            var list = new List<Chapter>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectChapters(doc.DocumentNode, list, seen);

            var category = Attr(doc.DocumentNode.SelectSingleNode("//*[contains(@class,'chapters-list')]"), "data-category");
            var nonce = Regex.Match(html, "\"nonce\":\"([a-f0-9]+)\"").Groups[1].Value;

            if (category.Length > 0 && nonce.Length > 0)
            {
                // 10 capítulos por resposta; em lotes de 4 o custo cai de ~12
                // requisições em fila para 3 rodadas.
                var done = false;
                for (var start = 2; start <= 60 && !done; start += 4)
                {
                    var pages = Enumerable.Range(start, Math.Min(4, 61 - start))
                        .Select(p => ChapterPageAsync(category, nonce, p))
                        .ToArray();
                    var results = await Task.WhenAll(pages).ConfigureAwait(false);

                    foreach (var (chunk, hasMore) in results)
                    {
                        if (chunk == null) { done = true; continue; }
                        CollectChapters(chunk.DocumentNode, list, seen);
                        if (!hasMore) done = true;
                    }
                }
            }

            // A página e o AJAX listam do mais novo para o mais antigo.
            list.Reverse();
            if (list.Count > 1 && list.All(c => c.Number > 0))
                list = list.OrderBy(c => c.Number).ToList();
            return list;
        }

        private static async Task<(HtmlDocument Chunk, bool HasMore)> ChapterPageAsync(string category, string nonce, int page)
        {
            var body = await HtmlHttp.PostFormAsync(
                Site + "/wp-admin/admin-ajax.php",
                new[]
                {
                    new KeyValuePair<string, string>("action", "mangaverse_load_more"),
                    new KeyValuePair<string, string>("nonce", nonce),
                    new KeyValuePair<string, string>("page", page.ToString(CultureInfo.InvariantCulture)),
                    new KeyValuePair<string, string>("type", "series"),
                    new KeyValuePair<string, string>("category_id", category),
                    new KeyValuePair<string, string>("order", "desc"),
                    new KeyValuePair<string, string>("lang", "pt"),
                },
                Site + Lang + "/").ConfigureAwait(false);

            try
            {
                using var doc = JsonDocument.Parse(body);
                if (!doc.RootElement.TryGetProperty("success", out var ok) || !ok.GetBoolean()) return (null, false);

                var data = doc.RootElement.GetProperty("data");
                var chunk = data.TryGetProperty("html", out var h) ? h.GetString() : string.Empty;
                var more = data.TryGetProperty("has_more", out var m) && m.ValueKind == JsonValueKind.True;
                return (Load(chunk), more);
            }
            catch (JsonException)
            {
                return (null, false);
            }
        }

        private static void CollectChapters(HtmlNode scope, List<Chapter> list, HashSet<string> seen)
        {
            foreach (var a in scope.SelectNodes(".//a[contains(@class,'chapter-link')][@href]")
                     ?? Enumerable.Empty<HtmlNode>())
            {
                var href = Attr(a, "href");
                if (href.Length == 0) continue;

                var path = Abs(href);
                if (path.StartsWith(Site, StringComparison.OrdinalIgnoreCase))
                    path = path.Substring(Site.Length);
                if (!seen.Add(path)) continue;

                var title = Text(a.SelectSingleNode(".//*[contains(@class,'chapter-title')]"));
                var number = NumberFrom(path);
                if (number <= 0) number = NumberFrom(title);

                list.Add(new Chapter
                {
                    Id = path,
                    Title = ShortTitle(title),
                    Number = number,
                });
            }
        }

        /// <summary>
        /// O site prefixa cada capítulo com o nome da obra ("Obra PT, Capítulo 12").
        /// Na lista e no leitor o nome da obra já aparece ao lado, então fica só o capítulo.
        /// </summary>
        private static string ShortTitle(string title)
        {
            var text = (title ?? string.Empty).Trim();
            if (text.Length == 0) return "Capítulo";

            var m = Regex.Match(text, @",\s*(Cap[ií]tulo\b.*)$", RegexOptions.IgnoreCase);
            if (m.Success) text = m.Groups[1].Value.Trim();
            return text;
        }

        private static double NumberFrom(string text)
        {
            var m = Regex.Match(text ?? string.Empty, @"capitulo-(\d+(?:-\d+)?)", RegexOptions.IgnoreCase);
            if (!m.Success) m = Regex.Match(text ?? string.Empty, @"capitulo\s+(\d+(?:[.,]\d+)?)", RegexOptions.IgnoreCase);
            if (!m.Success) return 0;
            var raw = m.Groups[1].Value.Replace('-', '.').Replace(',', '.');
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0;
        }

        // ------------------------------------------------------------------
        // Leitor
        // ------------------------------------------------------------------
        public async Task<PageSet> PagesAsync(string token, bool adult)
        {
            var raw = (token ?? string.Empty).Trim();
            if (raw.Length == 0) throw new Exception("Capítulo inválido.");

            var url = raw.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? raw : Abs(raw);
            if (url.IndexOf("rebmanga.com", StringComparison.OrdinalIgnoreCase) < 0)
                throw new Exception("Capítulo inválido.");

            var html = await HtmlHttp.GetAsync(url, Site + Lang + "/").ConfigureAwait(false);
            var doc = Load(html);

            var set = new PageSet();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var img in doc.DocumentNode.SelectNodes("//img") ?? Enumerable.Empty<HtmlNode>())
            {
                var src = Attr(img, "data-src");
                if (src.IndexOf("cdn.rebmanga.com", StringComparison.OrdinalIgnoreCase) < 0)
                    src = Attr(img, "src");
                if (src.IndexOf("cdn.rebmanga.com", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (src.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;

                src = Abs(src);
                if (seen.Add(src)) set.Images.Add(src);
            }

            if (set.Images.Count == 0) throw new Exception("Capítulo sem páginas disponíveis.");
            return set;
        }

        public Task<List<string>> GenresAsync() => Task.FromResult(new List<string>());
    }
}
