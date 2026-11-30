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
    /// HQ Desejo (hqdesexo.com): HQs pornográficas brasileiras publicadas como
    /// história única. Cada obra é uma página .html com todas as pranchas já
    /// embutidas, então a obra tem sempre um capítulo só.
    ///
    /// Catálogo na home (paginada em /2/, /3/...), nas categorias
    /// /categoria/&lt;slug&gt;/ e na busca /pesquisa/?q=. As imagens ficam no
    /// CDN static.hqdesexo.com, que não exige Referer.
    /// </summary>
    public sealed class HQDesejoSource : ISource
    {
        private const string Site = "https://www.hqdesexo.com";

        private static readonly (string Name, string Slug)[] GenreSlugs =
        {
            ("Hentai", "hentai"),
            ("Gibi pornô", "gibi-porno"),
            ("Histórias em quadrinhos", "historias-em-quadrinhos"),
            ("Histórias curtas", "historinhas-curtas"),
            ("HQs preto e branco", "hqs-preto-e-branco"),
            ("Hentai preto e branco", "hentai-preto-e-branco"),
            ("Hentai Brasil", "hentai-brasil"),
            ("Super HQ", "super-hq"),
            ("Super Hentai", "super-hentai"),
            ("Melhores hentais", "melhores-hentais"),
            ("Sem censura", "sem-censura"),
            ("Cartoon pornô", "cartoon-porno"),
            ("Desenho animado pornô", "desenho-animado-porno"),
            ("Disney pornô", "disney-porno"),
            ("Simpsons pornô", "simpsons-porno"),
            ("Flintstoons", "flintstoons"),
            ("Chavitoon", "chavitoon"),
            ("Simptoons", "simptoons"),
            ("Heróis", "herois-porno"),
            ("Dragon Ball", "dragon-ball"),
            ("Naruto pornô", "naruto-porno"),
            ("Boruto Hentai", "boruto-hentai"),
            ("Boku no Hero", "boku-no-hero"),
            ("One Piece", "one-piece"),
            ("Pokemon Hentai", "pokemon-hentai"),
            ("Street Fighter", "street-fighter"),
            ("Lara Croft", "lara-croft-porno"),
            ("Cosplay", "cosplay-porno"),
            ("Furry", "furry"),
            ("Futanari", "futanari"),
            ("Yaoi", "yaoi"),
            ("Hentai gay", "hentai-gay"),
            ("Gay cartoon", "gay-cartoon"),
            ("Hentai 3D", "hentai-3d"),
            ("Hentai de jogos", "hentai-de-jogos"),
            ("Inteligência artificial", "inteligencia-artificial"),
            ("Interracial", "interracial"),
            ("Netotare", "netotare"),
            ("Enfermeira", "enfermeira"),
            ("Família sacana", "familia-sacana"),
            ("Casa da Mãe Joana", "casa-da-mae-joana"),
            ("Melkor Mancin", "melkor-mancin"),
            ("Nerd Comedor", "nerd-comedor"),
            ("Negão Pirocudo", "negao-pirocudo"),
            ("Sexo romântico", "sexo-romantico"),
            ("Terror", "terror"),
        };

        public string Key => "hqdesexo";
        public string Name => "HQ Desejo";
        public bool SupportsLogin => false;
        public bool AdultOnly => true;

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
            var raw = node.InnerText ?? string.Empty;
            raw = Regex.Replace(raw, "<!--[\\s\\S]*?-->", " ");
            return Regex.Replace(WebUtility.HtmlDecode(raw), "\\s+", " ").Trim();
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

        /// <summary>Slug da obra a partir de qualquer URL da história (sempre .html).</summary>
        private static string SlugOf(string value)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length == 0) return string.Empty;

            // O site mistura banners de anúncio na lista (/anuncio/click/?wg=N).
            // Eles não são obras: sem esse filtro o app abre uma "obra" que é o
            // redirecionador e salva "Página não encontrada" no histórico.
            if (text.IndexOf("/anuncio/", StringComparison.OrdinalIgnoreCase) >= 0) return string.Empty;
            if (text.IndexOf('?') >= 0 || text.IndexOf('#') >= 0) return string.Empty;

            // Id puro vindo do catálogo ("porta-dos-fundos").
            if (Regex.IsMatch(text, "^[a-z0-9][a-z0-9\\-]*$", RegexOptions.IgnoreCase)) return text;

            var m = Regex.Match(text, @"(?:^|/)([a-z0-9][a-z0-9\-]*)\.html(?:$|[?#])", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        private static string StoryUrl(string slug) => Site + "/" + slug + ".html";

        private static string Humanize(string slug)
        {
            var text = (slug ?? string.Empty).Replace('-', ' ').Replace('_', ' ').Trim();
            return text.Length == 0 ? "Sem título" : char.ToUpper(text[0], CultureInfo.InvariantCulture) + text.Substring(1);
        }

        private static int MaxPage(string html, string prefix)
        {
            var max = 1;
            foreach (Match m in Regex.Matches(html ?? string.Empty,
                         Regex.Escape(prefix) + @"(\d+)/?"))
            {
                if (int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > max)
                    max = n;
            }
            return max;
        }

        // ------------------------------------------------------------------
        // Catálogo
        // ------------------------------------------------------------------
        public async Task<CatalogResult> CatalogAsync(SourceQuery query)
        {
            var page = Math.Max(1, query.Page);
            var search = !string.IsNullOrWhiteSpace(query.Q);
            var genre = GenreSlug(query.Genre);

            string url;
            string prefix;

            if (search)
            {
                url = Site + "/pesquisa/?q=" + Uri.EscapeDataString(query.Q.Trim());
                prefix = Site + "/pesquisa/";
            }
            else if (genre.Length > 0)
            {
                prefix = Site + "/categoria/" + genre + "/";
                url = prefix + (page > 1 ? page.ToString(CultureInfo.InvariantCulture) + "/" : string.Empty);
            }
            else
            {
                prefix = Site + "/";
                url = page > 1 ? Site + "/" + page.ToString(CultureInfo.InvariantCulture) + "/" : Site + "/";
            }

            var html = await HtmlHttp.GetAsync(url, Site + "/").ConfigureAwait(false);
            var doc = Load(html);

            var result = new CatalogResult { Page = page };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var li in doc.DocumentNode.SelectNodes("//ul[contains(@class,'listamaster')]/li")
                     ?? Enumerable.Empty<HtmlNode>())
            {
                var link = li.SelectSingleNode(".//div[contains(@class,'thumb')]/a[@href]")
                           ?? li.SelectSingleNode(".//a[@href]");
                var href = Attr(link, "href");
                var slug = SlugOf(href);
                if (slug.Length == 0 || !seen.Add(slug)) continue;

                var img = li.SelectSingleNode(".//img");
                var title = Attr(link, "title");
                if (title.Length == 0) title = Attr(img, "alt");
                if (title.Length == 0) title = Humanize(slug);

                result.Items.Add(new Manga
                {
                    Source = Key,
                    Id = slug,
                    Title = title,
                    Cover = Abs(Attr(img, "src") is var src && src.Length > 0 ? src : Attr(img, "data-src")),
                    Adult = true,
                    Url = StoryUrl(slug),
                });
            }

            if (!search)
            {
                var last = MaxPage(html, prefix);
                result.HasMore = page < last;
                if (last > 1) result.Total = last * Math.Max(20, result.Items.Count);
            }

            return result;
        }

        private static string GenreSlug(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;
            var key = Fold(name);
            foreach (var (label, slug) in GenreSlugs)
                if (Fold(label) == key) return slug;
            return string.Empty;
        }

        private static string Fold(string value)
        {
            var s = (value ?? string.Empty).Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (var c in s)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return Regex.Replace(sb.ToString(), "\\s+", " ").Trim();
        }

        // ------------------------------------------------------------------
        // Obra
        // ------------------------------------------------------------------
        public async Task<Manga> MangaAsync(string id, bool adult)
        {
            var slug = SlugOf(id);
            if (slug.Length == 0) throw new Exception("Obra inválida.");

            var url = StoryUrl(slug);
            var html = await HtmlHttp.GetAsync(url, Site + "/").ConfigureAwait(false);
            var doc = Load(html);

            // O site responde 200 com a página de erro; sem esta checagem o app
            // salvava "Página não encontrada" como se fosse o título da obra.
            var pageTitle = Text(doc.DocumentNode.SelectSingleNode("//title"));
            if (pageTitle.IndexOf("não encontrada", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pageTitle.IndexOf("nao encontrada", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pageTitle.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                throw new Exception("Obra fora do ar no HQ Desejo.");
            }

            var title = Text(doc.DocumentNode.SelectSingleNode("//h1[contains(@class,'header-title')]"));
            if (title.Length == 0) title = Text(doc.DocumentNode.SelectSingleNode("//h2"));
            if (title.Length == 0) title = Humanize(slug);

            var desc = string.Empty;
            var md = Regex.Match(html, "name=\"Description\"\\s+content=\"([^\"]*)\"", RegexOptions.IgnoreCase);
            if (md.Success) desc = WebUtility.HtmlDecode(md.Groups[1].Value).Trim();
            if (IsPaywalled(html))
                desc = (desc.Length > 0 ? desc + "\n\n" : string.Empty) +
                       "Prévia paga no site original: só as primeiras páginas ficam abertas, o resto é vendido à parte.";

            var genres = new List<string>();
            foreach (var a in doc.DocumentNode.SelectNodes("//ul[@id='breadcrumbs']//a[contains(@href,'/categoria/')]")
                     ?? Enumerable.Empty<HtmlNode>())
            {
                var g = Text(a).Trim(' ', '/');
                if (g.Length == 0 || g.Length > 40) continue;
                if (!genres.Contains(g, StringComparer.OrdinalIgnoreCase)) genres.Add(g);
            }

            var cover = string.Empty;
            var first = StoryImages(doc, slug).FirstOrDefault();
            if (first != null) cover = ImageOf(first);

            return new Manga
            {
                Source = Key,
                Id = slug,
                Title = title,
                Cover = cover,
                Description = desc,
                Adult = true,
                Genres = genres,
                Chapters = 1,
                Url = url,
            };
        }

        public async Task<List<Chapter>> ChaptersAsync(string id)
        {
            var slug = SlugOf(id);
            var list = new List<Chapter>();

            // Histórias com prévia paga não têm capítulo: o leitor mostraria
            // quatro páginas e pararia no meio, o que é pior que não abrir.
            var html = await HtmlHttp.GetAsync(StoryUrl(slug), Site + "/").ConfigureAwait(false);
            if (IsPaywalled(html)) return list;

            list.Add(new Chapter
            {
                Id = StoryUrl(slug),
                Title = "História completa",
                Number = 1,
            });
            return list;
        }

        private static bool IsPaywalled(string html) =>
            (html ?? string.Empty).IndexOf("paywallAvulso", StringComparison.OrdinalIgnoreCase) >= 0;

        // ------------------------------------------------------------------
        // Leitor
        // ------------------------------------------------------------------
        public async Task<PageSet> PagesAsync(string token, bool adult)
        {
            var raw = (token ?? string.Empty).Trim();
            if (raw.Length == 0) throw new Exception("História inválida.");

            var url = raw.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? raw
                : StoryUrl(SlugOf(raw));

            var html = await HtmlHttp.GetAsync(url, Site + "/").ConfigureAwait(false);
            var doc = Load(html);

            if (IsPaywalled(html))
                throw new Exception("História com prévia paga no site original (só as primeiras páginas são abertas).");

            var set = new PageSet();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var slug = SlugOf(url);

            foreach (var img in StoryImages(doc, slug))
            {
                var src = ImageOf(img);
                if (src.Length == 0) continue;
                if (seen.Add(src)) set.Images.Add(src);
            }

            if (set.Images.Count == 0) throw new Exception("História sem páginas disponíveis.");
            return set;
        }

        /// <summary>
        /// Pranchas da história, na ordem do documento.
        ///
        /// A página mistura as pranchas com miniaturas de "relacionados" (mesmo
        /// CDN), então a seleção é pelo nome do arquivo: toda prancha começa com
        /// o slug da história. Se o site mudar essa convenção, o fallback é o
        /// bloco com mais imagens.
        /// </summary>
        private static IEnumerable<HtmlNode> StoryImages(HtmlDocument doc, string slug)
        {
            var all = doc.DocumentNode.SelectNodes("//img") ?? Enumerable.Empty<HtmlNode>();

            if (!string.IsNullOrWhiteSpace(slug))
            {
                var own = all.Where(i => BelongsTo(ImageOf(i), slug)).ToList();
                if (own.Count > 0) return own;
            }

            var articles = doc.DocumentNode.SelectNodes("//article");
            var best = articles?
                .OrderByDescending(a => a.SelectNodes(".//img")?.Count ?? 0)
                .FirstOrDefault();
            return best?.SelectNodes(".//img") ?? all;
        }

        private static bool BelongsTo(string url, string slug)
        {
            if (url.Length == 0) return false;
            var cut = url.LastIndexOf('/');
            var file = cut >= 0 ? url.Substring(cut + 1) : url;
            return file.StartsWith(slug + "_", StringComparison.OrdinalIgnoreCase);
        }

        private static string ImageOf(HtmlNode img)
        {
            var src = Attr(img, "src");
            if (src.Length == 0 || src.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                src = Attr(img, "data-src");
            if (src.Length == 0 || src.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                return string.Empty;
            src = Abs(src);
            if (src.IndexOf("static.hqdesexo.com/_images/", StringComparison.OrdinalIgnoreCase) < 0)
                return string.Empty;
            // O site publica a mesma prancha em .webp e .jpg; a .jpg é a original.
            if (src.IndexOf("/webp-images/", StringComparison.OrdinalIgnoreCase) >= 0)
                return string.Empty;
            return src;
        }

        public Task<List<string>> GenresAsync() => Task.FromResult(GenreSlugs.Select(g => g.Name).ToList());
    }
}
