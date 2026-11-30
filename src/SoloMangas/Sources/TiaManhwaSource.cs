using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HtmlAgilityPack;

namespace SoloMangasNative
{
    /// <summary>
    /// Tia Manhwa (PT-BR): manhwas/pornhwas traduzidos, site em WordPress com o
    /// tema Madara. Fonte exclusivamente +18.
    ///
    /// O catálogo vem dos cartões (.item-thumb) da home, da busca e das tags;
    /// a obra vem da página /manhwa/&lt;slug&gt;/ e o leitor das imagens
    /// /WP-manga/data/ do capítulo.
    /// </summary>
    public sealed class TiaManhwaSource : ISource
    {
        private const string Base = "https://tiamanhwa.com";

        private static readonly (string Name, string Slug)[] GenreMap =
        {
            ("Harém", "harem"),
            ("Escolar", "escolar"),
            ("Milf", "milf"),
            ("Professor(a)", "professora"),
            ("Mãe", "mae"),
            ("Tia", "tia"),
            ("Vingança", "vinganca"),
            ("Traição", "traicao"),
            ("Incesto", "incesto"),
            ("Virgem", "virgem"),
            ("Yaoi", "yaoi"),
            ("Yuri", "yuri"),
            ("BDSM", "bdsm"),
            ("Dominação", "dominacao"),
            ("Submissão", "submissao"),
            ("Seios grandes", "peitos-grandes"),
            ("Seios pequenos", "peitos-pequenos"),
            ("Bunda grande", "bunda-grande"),
            ("Cosplay", "cosplay"),
            ("Idol", "idol"),
            ("Isekai", "isekai"),
            ("Magia", "magia"),
            ("Época", "epoca"),
            ("Escritório", "escritorio"),
            ("Empregada", "empregada"),
            ("Elfa", "elfa"),
            ("Gyaru", "gyaru"),
            ("Tentáculos", "tentaculos"),
            ("Monstros", "monstros"),
            ("Ahegao", "ahegao"),
            ("Sem censura", "sem-censura"),
            ("Netorare", "netorare"),
            ("Protagonista feminina", "protagonista-femenina"),
            ("Tomboy", "tomboy"),
            ("Tsundere", "tsundere"),
            ("Gravidez", "gravidez"),
            ("Exibicionismo", "exibicionismo"),
            ("Voyeur", "voyeur"),
            ("Masturbação", "masturbacao"),
            ("Grupo", "grupo"),
            ("Dupla penetração", "dupla-penetracao"),
            ("Creampie", "creampie"),
            ("Anal", "anal"),
            ("Oral", "boquete"),
        };

        public string Key => "tiamanhwa";
        public string Name => "Tia Manhwa";
        public bool SupportsLogin => false;
        public bool AdultOnly => true;

        // ------------------------------------------------------------------
        // Catálogo
        // ------------------------------------------------------------------
        public async Task<CatalogResult> CatalogAsync(SourceQuery query)
        {
            var page = Math.Max(1, query.Page);
            var url = BuildCatalogUrl(query, page);

            var html = await HtmlHttp.GetAsync(url, Base + "/").ConfigureAwait(false);
            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var result = new CatalogResult { Page = page };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Só a listagem principal: o tema repete blocos ("Popular agora",
            // "Atualizações recentes") em toda página, e eles entrariam como
            // obras duplicadas a cada rolagem.
            var cards = doc.DocumentNode.SelectNodes(
                            "//div[contains(@class,'page-content-listing')]//div[contains(@class,'item-thumb')]/a[@href]")
                        ?? doc.DocumentNode.SelectNodes("//div[contains(@class,'item-thumb')]/a[@href]")
                        ?? Enumerable.Empty<HtmlNode>();

            foreach (var a in cards)
            {
                var href = (a.GetAttributeValue("href", string.Empty) ?? string.Empty).Trim();
                var m = Regex.Match(href, @"/manhwa/([^/?#]+)/?", RegexOptions.IgnoreCase);
                if (!m.Success) continue;

                var slug = m.Groups[1].Value;
                if (!seen.Add(slug)) continue;

                var img = a.SelectSingleNode(".//img");
                var title = CleanTitle(a.GetAttributeValue("title", string.Empty));
                if (string.IsNullOrWhiteSpace(title) && img != null)
                    title = CleanTitle(img.GetAttributeValue("alt", string.Empty));

                result.Items.Add(new Manga
                {
                    Source = Key,
                    Id = slug,
                    Title = string.IsNullOrWhiteSpace(title) ? Humanize(slug) : title,
                    Cover = ImageUrl(img),
                    Url = Base + "/manhwa/" + slug + "/",
                    Adult = true,
                });
            }

            result.HasMore = result.Items.Count >= 20 || HasNextPage(doc);
            return result;
        }

        private static string BuildCatalogUrl(SourceQuery query, int page)
        {
            if (!string.IsNullOrWhiteSpace(query.Q))
            {
                var search = Base + "/?s=" + Uri.EscapeDataString(query.Q.Trim()) + "&post_type=wp-manga";
                return page > 1 ? Base + "/page/" + page + "/?s=" + Uri.EscapeDataString(query.Q.Trim()) + "&post_type=wp-manga" : search;
            }

            var genre = GenreSlug(query.Genre);
            if (!string.IsNullOrEmpty(genre))
                return page > 1 ? Base + "/tag-manhwa/" + genre + "/page/" + page + "/" : Base + "/tag-manhwa/" + genre + "/";

            return page > 1 ? Base + "/page/" + page + "/" : Base + "/";
        }

        private static bool HasNextPage(HtmlDocument doc)
        {
            return doc.DocumentNode.SelectSingleNode("//a[contains(@class,'next') and @href]") != null;
        }

        private static string GenreSlug(string name)
        {
            var key = Fold(name);
            if (key.Length == 0) return string.Empty;
            foreach (var (label, slug) in GenreMap)
                if (Fold(label) == key) return slug;
            return string.Empty;
        }

        private static string Fold(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            var s = value.Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (var c in s)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return Regex.Replace(sb.ToString(), "\\s+", " ").Trim();
        }

        private static string Humanize(string slug)
        {
            var text = (slug ?? string.Empty).Replace('-', ' ').Replace('_', ' ').Trim();
            return text.Length == 0 ? "Sem título" : char.ToUpper(text[0]) + text.Substring(1);
        }

        private static string ImageUrl(HtmlNode img)
        {
            if (img == null) return string.Empty;
            var raw = img.GetAttributeValue("data-src", string.Empty);
            if (string.IsNullOrWhiteSpace(raw)) raw = img.GetAttributeValue("src", string.Empty);
            return Absolute(raw);
        }

        private static string Absolute(string url)
        {
            var u = (url ?? string.Empty).Trim();
            if (u.Length == 0) return string.Empty;
            if (u.StartsWith("//", StringComparison.Ordinal)) return "https:" + u;
            if (u.StartsWith("/", StringComparison.Ordinal)) return Base + u;
            return u;
        }

        private static string CleanTitle(string raw)
        {
            var text = WebUtility.HtmlDecode(raw ?? string.Empty).Trim();
            text = Regex.Replace(text, "^Ler\\s+", string.Empty, RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "\\s+em portugu[êe]s\\s*-\\s*Tia Manhwa\\s*$", string.Empty, RegexOptions.IgnoreCase);
            return Regex.Replace(text, "\\s+", " ").Trim();
        }

        // ------------------------------------------------------------------
        // Obra
        // ------------------------------------------------------------------
        public async Task<Manga> MangaAsync(string id, bool adult)
        {
            var slug = SlugOf(id);
            if (slug.Length == 0) throw new Exception("Obra inválida.");

            var url = Base + "/manhwa/" + slug + "/";
            var html = await HtmlHttp.GetAsync(url, Base + "/").ConfigureAwait(false);
            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var title = CleanTitle(Meta(doc, "og:title"));
            if (string.IsNullOrWhiteSpace(title)) title = Text(doc.DocumentNode.SelectSingleNode("//h1"));
            if (string.IsNullOrWhiteSpace(title)) title = Humanize(slug);

            var genres = new List<string>();
            foreach (var a in doc.DocumentNode.SelectNodes("//div[contains(@class,'genres-content')]//a")
                     ?? Enumerable.Empty<HtmlNode>())
            {
                var g = Text(a);
                if (g.Length > 0 && !genres.Contains(g)) genres.Add(g);
            }

            return new Manga
            {
                Source = Key,
                Id = slug,
                Title = title,
                Cover = Absolute(Meta(doc, "og:image")),
                Description = Meta(doc, "og:description"),
                Status = StatusOf(doc),
                Url = url,
                Adult = true,
                Genres = genres,
            };
        }

        private static string StatusOf(HtmlDocument doc)
        {
            foreach (var item in doc.DocumentNode.SelectNodes("//div[contains(@class,'post-content_item')]")
                     ?? Enumerable.Empty<HtmlNode>())
            {
                var heading = Text(item.SelectSingleNode(".//div[contains(@class,'summary-heading')]"));
                if (!heading.Equals("Status", StringComparison.OrdinalIgnoreCase)) continue;
                return Text(item.SelectSingleNode(".//div[contains(@class,'summary-content')]"));
            }
            return string.Empty;
        }

        // ------------------------------------------------------------------
        // Capítulos
        // ------------------------------------------------------------------
        public async Task<List<Chapter>> ChaptersAsync(string id)
        {
            var slug = SlugOf(id);
            if (slug.Length == 0) throw new Exception("Obra inválida.");

            var html = await HtmlHttp.GetAsync(Base + "/manhwa/" + slug + "/", Base + "/").ConfigureAwait(false);
            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var list = new List<Chapter>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var a in doc.DocumentNode.SelectNodes("//li[contains(@class,'wp-manga-chapter')]//a[@href]")
                     ?? Enumerable.Empty<HtmlNode>())
            {
                var href = (a.GetAttributeValue("href", string.Empty) ?? string.Empty).Trim();
                if (href.Length == 0) continue;

                var path = Absolute(href);
                if (path.StartsWith(Base, StringComparison.OrdinalIgnoreCase))
                    path = path.Substring(Base.Length);
                if (!seen.Add(path)) continue;

                var title = Text(a);
                var number = NumberFrom(path);
                if (number <= 0) number = NumberFrom(title);

                list.Add(new Chapter
                {
                    Id = path,
                    Title = string.IsNullOrWhiteSpace(title) ? "Capítulo" : title,
                    Number = number,
                });
            }

            // O Madara lista do mais novo para o mais antigo.
            list.Reverse();
            return list;
        }

        private static double NumberFrom(string text)
        {
            var m = Regex.Match(text ?? string.Empty, @"capitulo-(\d+(?:-\d+)?)", RegexOptions.IgnoreCase);
            if (m.Success)
                return double.TryParse(m.Groups[1].Value.Replace('-', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0;

            m = Regex.Match(text ?? string.Empty, @"(\d+(?:[.,]\d+)?)");
            return m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;
        }

        // ------------------------------------------------------------------
        // Páginas
        // ------------------------------------------------------------------
        public async Task<PageSet> PagesAsync(string token, bool adult)
        {
            var url = token.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? token
                : Base + (token.StartsWith("/", StringComparison.Ordinal) ? token : "/" + token);

            var html = await HtmlHttp.GetAsync(url, Base + "/").ConfigureAwait(false);
            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var set = new PageSet();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var img in doc.DocumentNode.SelectNodes("//div[contains(@class,'reading-content')]//img")
                     ?? Enumerable.Empty<HtmlNode>())
            {
                var raw = img.GetAttributeValue("data-src", string.Empty);
                if (string.IsNullOrWhiteSpace(raw)) raw = img.GetAttributeValue("src", string.Empty);
                var src = Absolute(raw);
                if (src.Length == 0) continue;
                if (src.IndexOf("/WP-manga/data/", StringComparison.OrdinalIgnoreCase) < 0 &&
                    src.IndexOf("wp-manga-chapter-img", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (seen.Add(src)) set.Images.Add(src);
            }

            if (set.Images.Count == 0)
            {
                foreach (var img in doc.DocumentNode.SelectNodes("//img[contains(@class,'wp-manga-chapter-img')]")
                         ?? Enumerable.Empty<HtmlNode>())
                {
                    var src = Absolute(img.GetAttributeValue("data-src", string.Empty));
                    if (src.Length == 0) src = Absolute(img.GetAttributeValue("src", string.Empty));
                    if (src.Length > 0 && seen.Add(src)) set.Images.Add(src);
                }
            }

            return set;
        }

        public Task<List<string>> GenresAsync() => Task.FromResult(GenreMap.Select(g => g.Name).ToList());

        // ------------------------------------------------------------------
        // Auxiliares
        // ------------------------------------------------------------------
        private static string SlugOf(string id)
        {
            var value = (id ?? string.Empty).Trim();
            if (value.Length == 0) return string.Empty;
            var m = Regex.Match(value, @"/manhwa/([^/?#]+)", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value;
            return value.Trim('/');
        }

        private static string Meta(HtmlDocument doc, string property)
        {
            var node = doc.DocumentNode.SelectSingleNode("//meta[@property='" + property + "']");
            return node == null ? string.Empty : WebUtility.HtmlDecode(node.GetAttributeValue("content", string.Empty)).Trim();
        }

        private static string Text(HtmlNode node)
        {
            if (node == null) return string.Empty;
            return Regex.Replace(WebUtility.HtmlDecode(node.InnerText ?? string.Empty), "\\s+", " ").Trim();
        }
    }
}
