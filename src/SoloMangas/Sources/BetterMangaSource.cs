using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SoloMangas.Shared;

namespace SoloMangasNative
{
    /// <summary>
    /// Fonte Better Mangá (https://bettermanga.net). Diferente das outras fontes
    /// de HTML, esta expõe uma API JSON aberta em /api e documenta as próprias
    /// rotas em /api/rotas:
    ///
    ///   GET /api/obras?limite=1..50&amp;pagina=N&amp;busca=termo&amp;formato=Shoujo
    ///   GET /api/obras/{slug}                          ficha + capítulos
    ///   GET /api/obras/{slug}/capitulos/{n}/{nome}     páginas
    ///
    /// Não existe filtro por gênero no servidor: o parâmetro aceito é `formato`
    /// (Shoujo, Yaoi, Comic, Novel, Hentai, Manga, Manhwa, Webtoon, Yuri). Por
    /// isso GenresAsync devolve os formatos — são as categorias que realmente
    /// filtram. Os gêneros por obra (141 distintos) vêm no campo `generos` e
    /// são exibidos na ficha, mas não viram chip de filtro.
    ///
    /// Obras com classificacao >= 18 existem no catálogo, mas o site não
    /// entrega as páginas pela API ("lidas no site, com conta"). Elas ficam
    /// fora da lista enquanto o modo +18 estiver desligado, e abrir uma delas
    /// devolve o aviso do próprio site em vez de uma tela vazia.
    /// </summary>
    public sealed class BetterMangaSource : ISource
    {
        private const string Base = "https://bettermanga.net";
        private const int TimeoutMs = 20000;

        /// <summary>
        /// Formatos do campo `formato`. São os 10 que o servidor aceita e que
        /// realmente têm obra: medido em 09/12/2026, Shounen, Seinen e Josei
        /// devolvem `total: 0` e por isso saíram daqui — viram chip de catálogo
        /// vazio se entrarem.
        /// </summary>
        public static readonly string[] Formatos =
        {
            "Shoujo", "Yaoi", "Yuri", "Manga", "Manhwa", "Manhua",
            "Webtoon", "Comic", "Novel", "Hentai",
        };

        private static readonly HttpClient Client = CreateClient();

        private static HttpClient CreateClient()
        {
            var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.All,
                UseCookies = false,
                ConnectTimeout = TimeSpan.FromSeconds(12),
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                MaxConnectionsPerServer = 6,
            };
            var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", HttpUtil.ChromeUa);
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "pt-BR,pt;q=0.9,en;q=0.7");
            return client;
        }

        // A ficha e a lista de capítulos vêm da mesma resposta. Guardar por
        // 45 s evita a segunda requisição quando a página da obra pede as duas
        // coisas em sequência.
        private readonly Dictionary<string, (DateTime At, Manga Manga, List<Chapter> Chapters)> _ficha =
            new Dictionary<string, (DateTime, Manga, List<Chapter>)>(StringComparer.OrdinalIgnoreCase);
        private readonly object _fichaGate = new object();
        private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(45);

        public string Key => "bettermanga";
        public string Name => "Better Mangá";
        public bool SupportsLogin => false;
        public bool AdultOnly => false;

        // ------------------------------------------------------------------
        // Rede
        // ------------------------------------------------------------------
        private static async Task<JsonDocument> GetAsync(string url)
        {
            Exception last = null;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeoutMs);
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    req.Headers.TryAddWithoutValidation("Accept", "application/json");
                    using var res = await Client
                        .SendAsync(req, HttpCompletionOption.ResponseContentRead, cts.Token)
                        .ConfigureAwait(false);

                    var body = await res.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                    if (res.IsSuccessStatusCode)
                    {
                        try
                        {
                            return JsonDocument.Parse(body);
                        }
                        catch (JsonException)
                        {
                            throw new Exception("O Better Mangá respondeu em formato inesperado.");
                        }
                    }

                    if ((int)res.StatusCode == 404)
                        throw new Exception("Obra ou capítulo não existe mais no Better Mangá.");
                    last = new Exception("Better Mangá respondeu HTTP " + (int)res.StatusCode + ".");
                    if ((int)res.StatusCode < 500) break;
                }
                catch (OperationCanceledException)
                {
                    last = new Exception("O Better Mangá não respondeu em " + (TimeoutMs / 1000) + " s.");
                }
                catch (HttpRequestException e)
                {
                    last = new Exception("Sem conexão com o Better Mangá.", e);
                }

                if (attempt == 0) await Task.Delay(400).ConfigureAwait(false);
            }

            throw last ?? new Exception("Falha ao abrir o Better Mangá.");
        }

        // ------------------------------------------------------------------
        // Normalização
        // ------------------------------------------------------------------
        private static string Str(JsonElement o, string nome)
        {
            if (o.ValueKind != JsonValueKind.Object || !o.TryGetProperty(nome, out var v)) return null;
            switch (v.ValueKind)
            {
                case JsonValueKind.String: return v.GetString();
                case JsonValueKind.Number: return v.ToString();
                default: return null;
            }
        }

        private static int Int(JsonElement o, string nome)
        {
            if (o.ValueKind != JsonValueKind.Object || !o.TryGetProperty(nome, out var v)) return 0;
            if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n)) return n;
            return int.TryParse(v.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var m) ? m : 0;
        }

        private static List<string> Lista(JsonElement o, string nome)
        {
            var saida = new List<string>();
            if (o.ValueKind != JsonValueKind.Object || !o.TryGetProperty(nome, out var v)) return saida;
            if (v.ValueKind != JsonValueKind.Array) return saida;
            foreach (var item in v.EnumerateArray())
                if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                    saida.Add(item.GetString().Trim());
            return saida;
        }

        private static int Classificacao(JsonElement obra) => Int(obra, "classificacao");

        private static Manga ToManga(JsonElement obra)
        {
            var slug = Str(obra, "slug");
            if (string.IsNullOrWhiteSpace(slug)) return null;

            var manga = new Manga
            {
                Source = "bettermanga",
                Id = slug,
                Title = Str(obra, "titulo") is var t && !string.IsNullOrWhiteSpace(t) ? t.Trim() : "Sem titulo",
                TitleAlt = Str(obra, "titulos_alternativos") ?? string.Empty,
                Cover = Str(obra, "capa") ?? string.Empty,
                Description = Str(obra, "sinopse") ?? string.Empty,
                Status = Str(obra, "situacao") ?? string.Empty,
                Url = Base + "/obra/" + slug,
                Latest = Str(obra, "ultimo_capitulo") ?? string.Empty,
                Chapters = Int(obra, "capitulos"),
                Adult = Classificacao(obra) >= 18,
                Genres = Lista(obra, "generos"),
            };

            if (string.IsNullOrEmpty(manga.TitleAlt))
            {
                var autor = Str(obra, "autor");
                if (!string.IsNullOrWhiteSpace(autor)) manga.TitleAlt = autor.Trim();
            }

            return manga;
        }

        private static List<Chapter> ToChapters(JsonElement obra, JsonElement lista)
        {
            var saida = new List<Chapter>();
            if (lista.ValueKind != JsonValueKind.Array) return saida;

            var slug = Str(obra, "slug") ?? string.Empty;
            foreach (var c in lista.EnumerateArray())
            {
                var url = Str(c, "url");
                var numero = Int(c, "numero");
                var titulo = Str(c, "titulo");
                var data = Str(c, "publicado_em");

                var id = url;
                if (string.IsNullOrWhiteSpace(id))
                {
                    // Sem url não dá para pedir as páginas; mas o número ainda
                    // identifica o capítulo na lista.
                    if (numero <= 0) continue;
                    id = "/api/obras/" + slug + "/capitulos/" + numero.ToString("00", CultureInfo.InvariantCulture);
                }
                else if (id.StartsWith(Base, StringComparison.OrdinalIgnoreCase))
                {
                    id = id.Substring(Base.Length);
                }

                saida.Add(new Chapter
                {
                    Id = id,
                    Number = numero,
                    Title = string.IsNullOrWhiteSpace(titulo)
                        ? (numero > 0 ? "Capítulo " + numero.ToString(CultureInfo.InvariantCulture) : "Capítulo")
                        : titulo.Trim(),
                    Date = FormatarData(data),
                });
            }

            return saida;
        }

        private static string FormatarData(string iso)
        {
            if (string.IsNullOrWhiteSpace(iso)) return string.Empty;
            return DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var dto)
                ? dto.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : string.Empty;
        }

        // ------------------------------------------------------------------
        // ISource
        // ------------------------------------------------------------------
        public async Task<CatalogResult> CatalogAsync(SourceQuery query)
        {
            var limite = Math.Clamp(query.Limit <= 0 ? 28 : query.Limit, 1, 50);
            var pagina = Math.Max(1, query.Page);
            var url = Base + "/api/obras?limite=" + limite.ToString(CultureInfo.InvariantCulture) +
                      "&pagina=" + pagina.ToString(CultureInfo.InvariantCulture);

            if (!string.IsNullOrWhiteSpace(query.Q))
                url += "&busca=" + Uri.EscapeDataString(query.Q.Trim());

            var formato = (query.Genre ?? string.Empty).Trim();
            if (formato.Length > 0 && Formatos.Contains(formato, StringComparer.OrdinalIgnoreCase))
            {
                var canonico = Formatos.First(f => string.Equals(f, formato, StringComparison.OrdinalIgnoreCase));
                url += "&formato=" + Uri.EscapeDataString(canonico);
            }

            using var doc = await GetAsync(url).ConfigureAwait(false);
            var raiz = doc.RootElement;

            var resultado = new CatalogResult
            {
                Page = Int(raiz, "pagina") is var p && p > 0 ? p : pagina,
                Total = Int(raiz, "total"),
            };

            var totalPaginas = Int(raiz, "total_paginas");
            resultado.HasMore = totalPaginas > 0 && resultado.Page < totalPaginas;

            if (raiz.TryGetProperty("obras", out var obras) && obras.ValueKind == JsonValueKind.Array)
            {
                foreach (var obra in obras.EnumerateArray())
                {
                    // O servidor não filtra por classificação; o corte é aqui.
                    if (!query.Adult && Classificacao(obra) >= 18) continue;
                    var m = ToManga(obra);
                    if (m != null) resultado.Items.Add(m);
                }
            }

            return resultado;
        }

        private async Task<(Manga Manga, List<Chapter> Chapters)> FichaAsync(string slug)
        {
            slug = (slug ?? string.Empty).Trim().Trim('/');
            if (slug.Length == 0) throw new Exception("Obra inválida.");
            if (slug.StartsWith("api/obras/", StringComparison.OrdinalIgnoreCase))
                slug = slug.Substring("api/obras/".Length);

            lock (_fichaGate)
            {
                if (_ficha.TryGetValue(slug, out var hit) && DateTime.UtcNow - hit.At < Ttl)
                    return (hit.Manga, hit.Chapters);
            }

            using var doc = await GetAsync(Base + "/api/obras/" + Uri.EscapeDataString(slug)).ConfigureAwait(false);
            var raiz = doc.RootElement;

            if (!raiz.TryGetProperty("obra", out var obra) || obra.ValueKind != JsonValueKind.Object)
                throw new Exception("O Better Mangá não devolveu a ficha desta obra.");

            var manga = ToManga(obra) ?? throw new Exception("Ficha inválida no Better Mangá.");

            var capitulos = raiz.TryGetProperty("capitulos", out var lista)
                ? ToChapters(obra, lista)
                : new List<Chapter>();

            lock (_fichaGate)
            {
                _ficha[slug] = (DateTime.UtcNow, manga, capitulos);
                if (_ficha.Count > 40)
                {
                    foreach (var velho in _ficha.Where(kv => DateTime.UtcNow - kv.Value.At > Ttl)
                                                .Select(kv => kv.Key).Take(10).ToList())
                        _ficha.Remove(velho);
                }
            }

            return (manga, capitulos);
        }

        public async Task<Manga> MangaAsync(string id, bool adult)
        {
            var (manga, _) = await FichaAsync(id).ConfigureAwait(false);
            return manga;
        }

        public async Task<List<Chapter>> ChaptersAsync(string id)
        {
            var (_, capitulos) = await FichaAsync(id).ConfigureAwait(false);
            return capitulos;
        }

        public async Task<PageSet> PagesAsync(string token, bool adult)
        {
            var caminho = (token ?? string.Empty).Trim();
            if (caminho.Length == 0) throw new Exception("Capítulo inválido.");
            if (caminho.StartsWith(Base, StringComparison.OrdinalIgnoreCase))
                caminho = caminho.Substring(Base.Length);
            if (!caminho.StartsWith("/", StringComparison.Ordinal))
                caminho = "/api/obras/" + caminho.Trim('/');

            using var doc = await GetAsync(Base + caminho).ConfigureAwait(false);
            var raiz = doc.RootElement;

            if (!raiz.TryGetProperty("capitulo", out var cap) || cap.ValueKind != JsonValueKind.Object)
                throw new Exception("O Better Mangá não devolveu este capítulo.");

            var conjunto = new PageSet();

            if (cap.TryGetProperty("paginas", out var paginas) && paginas.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in paginas.EnumerateArray())
                    if (p.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(p.GetString()))
                        conjunto.Images.Add(p.GetString());
            }

            var texto = Str(cap, "texto");
            if (conjunto.Images.Count == 0 && !string.IsNullOrWhiteSpace(texto))
                conjunto.Text = texto;

            if (conjunto.Images.Count == 0 && string.IsNullOrWhiteSpace(conjunto.Text))
            {
                // O próprio site explica: obra +18 ou sob licença é lida lá, com conta.
                var aviso = Str(cap, "aviso");
                throw new Exception(string.IsNullOrWhiteSpace(aviso)
                    ? "Este capítulo não tem páginas na API do Better Mangá."
                    : aviso.Trim());
            }

            return conjunto;
        }

        public Task<List<string>> GenresAsync()
        {
            // Só o que filtra de verdade: o parâmetro `formato` do servidor.
            // A lista é a mesma de Formatos, para não existir chip que abre
            // catálogo vazio (era o caso de Shounen, Seinen e Josei).
            return Task.FromResult(new List<string>(Formatos));
        }
    }
}
