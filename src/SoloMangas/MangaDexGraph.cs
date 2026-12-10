using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SoloMangasNative
{
    /// <summary>
    /// Le o grafo de relacoes da MangaDex: cada obra declara suas arestas
    /// tipadas (prequel, sequel, spin_off, side_story, alternate_version,
    /// adaptation...). E a unica fonte do app que diz o TIPO da relacao, entao
    /// e ela que confirma o que o titulo sozinho nao prova.
    ///
    /// Tres requisicoes por universo: a semente, um lote com as obras ligadas e
    /// um segundo lote com as obras ligadas a elas. Nada de uma chamada por obra.
    /// </summary>
    public static class MangaDexGraph
    {
        private const string Api = "https://api.mangadex.org";
        private const string Uploads = "https://uploads.mangadex.org";

        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        private static DateTime _lastCall = DateTime.MinValue;
        private const int MinIntervalMs = 250;

        private sealed class Node
        {
            public string Id = string.Empty;
            public string Title = string.Empty;
            public string TitleAlt = string.Empty;
            public string Description = string.Empty;
            public string Status = string.Empty;
            public string Cover = string.Empty;
            public bool Adult;
            public int Year;
            public List<string> Aliases = new List<string>();
            public List<string> Authors = new List<string>();
            public List<Edge> Edges = new List<Edge>();
        }

        private sealed class Edge
        {
            public string Id = string.Empty;
            public string Type = string.Empty;
        }

        private sealed class CacheEntry
        {
            public DateTime At;
            public List<Node> Nodes;
        }

        private static readonly object CacheGate = new object();
        private static readonly Dictionary<string, CacheEntry> Cache = new Dictionary<string, CacheEntry>(StringComparer.Ordinal);
        private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

        private static async Task SpaceAsync()
        {
            await Gate.WaitAsync().ConfigureAwait(false);
            try
            {
                var since = (DateTime.UtcNow - _lastCall).TotalMilliseconds;
                var wait = MinIntervalMs - since;
                if (wait > 1) await Task.Delay((int)Math.Min(MinIntervalMs, wait)).ConfigureAwait(false);
                _lastCall = DateTime.UtcNow;
            }
            finally
            {
                Gate.Release();
            }
        }

        private static async Task<JsonElement?> GetAsync(string path)
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                await SpaceAsync().ConfigureAwait(false);

                MdResponse res = null;
                try
                {
                    res = await MangaDexHttp.GetAsync(Api + path, "application/json", 20000).ConfigureAwait(false);
                }
                catch
                {
                    if (attempt < 2) { await Task.Delay(600 * (attempt + 1)).ConfigureAwait(false); continue; }
                    return null;
                }

                if (res == null) return null;

                if (res.Status >= 200 && res.Status < 300)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(res.Text) ? "{}" : res.Text);
                        return doc.RootElement.Clone();
                    }
                    catch
                    {
                        return null;
                    }
                }

                if (res.Status == 429)
                {
                    var wait = 1200 * (attempt + 1);
                    if (res.Headers.TryGetValue("retry-after", out var raw) &&
                        double.TryParse((raw ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
                        wait = (int)Math.Min(15000, Math.Max(0, seconds * 1000));
                    if (attempt < 2) { await Task.Delay(wait).ConfigureAwait(false); continue; }
                    return null;
                }

                if (res.Status == 404) return null;
                if (attempt < 2) await Task.Delay(600 * (attempt + 1)).ConfigureAwait(false);
            }
            return null;
        }

        // ------------------------------------------------------------------
        // Leitura
        // ------------------------------------------------------------------

        private static string PickTitle(JsonElement map, params string[] order)
        {
            if (map.ValueKind != JsonValueKind.Object) return string.Empty;
            foreach (var key in order)
            {
                if (map.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    var text = value.GetString();
                    if (!string.IsNullOrWhiteSpace(text)) return text.Trim();
                }
            }
            foreach (var property in map.EnumerateObject())
                if (property.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.Value.GetString()))
                    return property.Value.GetString().Trim();
            return string.Empty;
        }

        private static Node ParseNode(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object) return null;
            if (!element.TryGetProperty("id", out var idValue) || idValue.ValueKind != JsonValueKind.String) return null;
            var id = idValue.GetString();
            if (string.IsNullOrWhiteSpace(id)) return null;

            if (!element.TryGetProperty("attributes", out var attributes) || attributes.ValueKind != JsonValueKind.Object)
                return null;

            var node = new Node { Id = id };

            var titleMap = attributes.TryGetProperty("title", out var tm) ? tm : default;
            node.Title = PickTitle(titleMap, "pt-br", "pt", "en", "ja-ro", "ko-ro", "zh-ro", "ja", "ko");
            var english = PickTitle(titleMap, "en");
            if (string.IsNullOrWhiteSpace(node.Title)) node.Title = english;

            var aliases = new List<string>();
            UniverseText.AddAlias(aliases, node.Title);
            UniverseText.AddAlias(aliases, english);

            if (titleMap.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in titleMap.EnumerateObject())
                    if (property.Value.ValueKind == JsonValueKind.String)
                        UniverseText.AddAlias(aliases, property.Value.GetString());
            }

            if (attributes.TryGetProperty("altTitles", out var altTitles) && altTitles.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in altTitles.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Object) continue;
                    foreach (var property in entry.EnumerateObject())
                        if (property.Value.ValueKind == JsonValueKind.String)
                            UniverseText.AddAlias(aliases, property.Value.GetString());
                }
            }

            node.TitleAlt = !string.IsNullOrWhiteSpace(english) &&
                            !string.Equals(english, node.Title, StringComparison.OrdinalIgnoreCase)
                ? english
                : string.Empty;

            if (attributes.TryGetProperty("description", out var description))
            {
                var text = PickTitle(description, "pt-br", "pt", "en");
                if (text.Length > 600) text = text.Substring(0, 600);
                node.Description = text;
            }

            var year = 0;
            if (attributes.TryGetProperty("year", out var yearValue) && yearValue.ValueKind == JsonValueKind.Number)
                yearValue.TryGetInt32(out year);
            node.Year = year;

            var status = attributes.TryGetProperty("status", out var statusValue) && statusValue.ValueKind == JsonValueKind.String
                ? statusValue.GetString()
                : string.Empty;
            node.Status = status switch
            {
                "ongoing" => "Em andamento",
                "completed" => "Completo",
                "hiatus" => "Em hiato",
                "cancelled" => "Cancelado",
                _ => status ?? string.Empty,
            };

            var rating = attributes.TryGetProperty("contentRating", out var ratingValue) && ratingValue.ValueKind == JsonValueKind.String
                ? ratingValue.GetString()
                : string.Empty;
            node.Adult = rating == "erotica" || rating == "pornographic";

            if (element.TryGetProperty("relationships", out var relationships) && relationships.ValueKind == JsonValueKind.Array)
            {
                foreach (var relation in relationships.EnumerateArray())
                {
                    if (relation.ValueKind != JsonValueKind.Object) continue;
                    if (!relation.TryGetProperty("type", out var typeValue) || typeValue.ValueKind != JsonValueKind.String)
                        continue;
                    var type = typeValue.GetString() ?? string.Empty;
                    if (!relation.TryGetProperty("id", out var relatedId) || relatedId.ValueKind != JsonValueKind.String)
                        continue;
                    var related = relatedId.GetString();
                    if (string.IsNullOrWhiteSpace(related)) continue;

                    if (type == "cover_art")
                    {
                        if (string.IsNullOrEmpty(node.Cover) &&
                            relation.TryGetProperty("attributes", out var coverAttributes) &&
                            coverAttributes.TryGetProperty("fileName", out var fileName) &&
                            fileName.ValueKind == JsonValueKind.String)
                        {
                            node.Cover = Uploads + "/covers/" + id + "/" + fileName.GetString() + ".256.jpg";
                        }
                        continue;
                    }

                    if (type == "author")
                    {
                        if (!node.Authors.Contains(related)) node.Authors.Add(related);
                        continue;
                    }

                    if (type == "manga" &&
                        relation.TryGetProperty("related", out var relatedType) && relatedType.ValueKind == JsonValueKind.String)
                    {
                        node.Edges.Add(new Edge { Id = related, Type = relatedType.GetString() ?? string.Empty });
                    }
                }
            }

            node.Aliases = aliases;
            return node;
        }

        private static List<Node> ParseList(JsonElement root)
        {
            var nodes = new List<Node>();
            if (root.ValueKind != JsonValueKind.Object) return nodes;
            if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return nodes;
            foreach (var element in data.EnumerateArray())
            {
                var node = ParseNode(element);
                if (node != null) nodes.Add(node);
            }
            return nodes;
        }

        private static string RatingFilter(bool adult)
        {
            var query = "&contentRating%5B%5D=safe&contentRating%5B%5D=suggestive";
            if (adult) query += "&contentRating%5B%5D=erotica&contentRating%5B%5D=pornographic";
            return query;
        }

        // ------------------------------------------------------------------
        // API publica
        // ------------------------------------------------------------------

        /// <summary>
        /// Acha a obra na MangaDex pelo titulo raiz. Devolve null quando nenhuma
        /// obra tem o titulo exato ou o titulo raiz como prefixo: errar aqui
        /// contaminaria o universo inteiro.
        /// </summary>
        public static async Task<UniverseWork> FindSeedAsync(string title, bool adult)
        {
            var rootKey = UniverseText.Fold(UniverseText.RootOf(title));
            if (rootKey.Length < 3) return null;

            var cacheKey = "q|" + rootKey + "|" + (adult ? "1" : "0");
            List<Node> nodes;
            lock (CacheGate)
            {
                if (Cache.TryGetValue(cacheKey, out var hit) && DateTime.UtcNow - hit.At < CacheTtl)
                    nodes = hit.Nodes;
                else
                    nodes = null;
            }

            if (nodes == null)
            {
                var path = "/manga?limit=20&includes%5B%5D=cover_art&includes%5B%5D=author" +
                           RatingFilter(adult) + "&title=" + Uri.EscapeDataString(rootKey);
                var json = await GetAsync(path).ConfigureAwait(false);
                if (json == null) return null;
                nodes = ParseList(json.Value);
                lock (CacheGate) Cache[cacheKey] = new CacheEntry { At = DateTime.UtcNow, Nodes = nodes };
            }

            Node best = null;
            var bestScore = int.MaxValue;
            foreach (var node in nodes)
            {
                var score = 9;
                foreach (var alias in node.Aliases)
                {
                    if (alias == rootKey) { score = 0; break; }
                    if (alias.StartsWith(rootKey + " ", StringComparison.Ordinal) && score > 1) score = 1;
                }
                if (score > 1) continue;

                // Empate: prefere quem declara mais arestas de continuidade e e mais antiga.
                var edges = node.Edges.Count(e => Relations.MangaDexConfidence(e.Type) >= 90);
                var candidate = (score * 1000 - edges * 10 + (node.Year == 0 ? 99 : Math.Min(99, node.Year - 1900)));
                if (candidate < bestScore)
                {
                    bestScore = candidate;
                    best = node;
                }
            }
            return best == null ? null : ToWork(best, string.Empty);
        }

        /// <summary>Busca a obra pelo id (usada quando a obra ja veio da MangaDex).</summary>
        private static async Task<Node> FetchAsync(string id, bool adult)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            lock (CacheGate)
            {
                if (Cache.TryGetValue("id|" + id, out var hit) && DateTime.UtcNow - hit.At < CacheTtl)
                    return hit.Nodes.FirstOrDefault();
            }

            var json = await GetAsync("/manga/" + Uri.EscapeDataString(id) +
                                      "?includes%5B%5D=cover_art&includes%5B%5D=author").ConfigureAwait(false);
            if (json == null) return null;
            var node = ParseNode(json.Value.ValueKind == JsonValueKind.Object &&
                                 json.Value.TryGetProperty("data", out var data) ? data : default);
            if (node == null) return null;
            if (node.Adult && !adult) return null;
            lock (CacheGate) Cache["id|" + id] = new CacheEntry { At = DateTime.UtcNow, Nodes = new List<Node> { node } };
            return node;
        }

        private static async Task<List<Node>> FetchManyAsync(IEnumerable<string> ids, bool adult)
        {
            var list = ids.Where(i => !string.IsNullOrWhiteSpace(i)).Distinct(StringComparer.Ordinal).ToList();
            var nodes = new List<Node>();
            for (var offset = 0; offset < list.Count; offset += 100)
            {
                var chunk = list.Skip(offset).Take(100).ToList();
                var path = "/manga?limit=100&includes%5B%5D=cover_art&includes%5B%5D=author" + RatingFilter(adult);
                foreach (var id in chunk) path += "&ids%5B%5D=" + Uri.EscapeDataString(id);

                var json = await GetAsync(path).ConfigureAwait(false);
                if (json == null) continue;
                var batch = ParseList(json.Value);
                foreach (var node in batch)
                {
                    nodes.Add(node);
                    lock (CacheGate) Cache["id|" + node.Id] = new CacheEntry { At = DateTime.UtcNow, Nodes = new List<Node> { node } };
                }
            }
            return nodes;
        }

        private static bool Expandable(string type) =>
            Relations.MangaDexConfidence(type) >= 90 && Relations.FromMangaDex(type).Length > 0;

        /// <summary>
        /// Explora o grafo a partir da semente e devolve as obras ligadas, ja
        /// com o tipo da aresta que as trouxe. Duas camadas bastam para uma
        /// franquia: a semente, as obras ligadas a ela e as ligadas a essas.
        /// </summary>
        public static async Task<List<UniverseWork>> ExploreAsync(string seedId, bool adult, int maxWorks, string rootKey)
        {
            var result = new List<UniverseWork>();
            if (string.IsNullOrWhiteSpace(seedId)) return result;

            var seed = await FetchAsync(seedId, adult).ConfigureAwait(false);
            if (seed == null) return result;

            var relation = new Dictionary<string, string>(StringComparer.Ordinal);
            var rank = new Dictionary<string, int>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal) { seed.Id };

            var level1 = new List<string>();
            foreach (var edge in seed.Edges)
            {
                if (!Expandable(edge.Type)) continue;
                if (!seen.Add(edge.Id)) continue;
                relation[edge.Id] = edge.Type;
                rank[edge.Id] = Relations.MangaDexConfidence(edge.Type);
                level1.Add(edge.Id);
                if (level1.Count >= maxWorks) break;
            }

            var nodes1 = await FetchManyAsync(level1, adult).ConfigureAwait(false);
            var indexed = new Dictionary<string, Node>(StringComparer.Ordinal);
            foreach (var node in nodes1) indexed[node.Id] = node;

            var level2 = new List<string>();
            foreach (var node in nodes1)
            {
                foreach (var edge in node.Edges)
                {
                    if (!Expandable(edge.Type)) continue;
                    var confidence = Relations.MangaDexConfidence(edge.Type);
                    if (seen.Contains(edge.Id))
                    {
                        // Ja conhecida por uma aresta mais fraca: promove a mais forte.
                        if (rank.TryGetValue(edge.Id, out var existing) && confidence > existing)
                        {
                            relation[edge.Id] = edge.Type;
                            rank[edge.Id] = confidence;
                        }
                        continue;
                    }
                    seen.Add(edge.Id);
                    relation[edge.Id] = edge.Type;
                    rank[edge.Id] = confidence;
                    level2.Add(edge.Id);
                    if (level2.Count + level1.Count >= maxWorks) break;
                }
                if (level2.Count + level1.Count >= maxWorks) break;
            }

            var nodes2 = level2.Count > 0
                ? await FetchManyAsync(level2, adult).ConfigureAwait(false)
                : new List<Node>();
            foreach (var node in nodes2) indexed[node.Id] = node;

            foreach (var node in indexed.Values)
            {
                if (node.Id == seed.Id) continue;
                if (!relation.TryGetValue(node.Id, out var type)) continue;
                var work = ToWork(node, type);
                if (work == null) continue;
                result.Add(work);
            }

            // A obra que tem o titulo raiz entra como principal, mesmo que a
            // aresta diga "same_franchise": o titulo e a prova mais direta.
            return result;
        }

        private static UniverseWork ToWork(Node node, string graphRelation)
        {
            if (node == null || string.IsNullOrWhiteSpace(node.Title)) return null;
            var work = new UniverseWork
            {
                Source = "mangadex",
                Id = node.Id,
                Title = node.Title,
                TitleAlt = node.TitleAlt,
                Cover = node.Cover,
                Url = "https://mangadex.org/title/" + node.Id,
                Description = node.Description,
                Status = node.Status,
                Adult = node.Adult,
                Year = node.Year,
                MDId = node.Id,
                Origin = "mangadex",
                GraphRelation = graphRelation,
                GraphFrom = string.Empty,
            };
            work.Aliases.AddRange(node.Aliases);
            work.Authors.AddRange(node.Authors);
            return work;
        }
    }
}
