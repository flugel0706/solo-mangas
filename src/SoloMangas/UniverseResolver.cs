using System;
using System.Collections.Generic;
using System.Linq;

namespace SoloMangasNative
{
    /// <summary>
    /// Uma obra candidata a entrar num universo. Carrega o que a fonte deu e o
    /// que o grafo da MangaDex acrescentou, sem perder a origem de cada dado.
    /// </summary>
    public sealed class UniverseWork
    {
        public string Source = string.Empty;
        public string Id = string.Empty;
        public string Title = string.Empty;
        public string TitleAlt = string.Empty;
        public string Cover = string.Empty;
        public string Url = string.Empty;
        public string Status = string.Empty;
        public string Description = string.Empty;
        public bool Adult;
        public int Year;
        public int Chapters;

        /// <summary>Id na MangaDex, quando a obra veio de la ou foi casada com la.</summary>
        public string MDId = string.Empty;

        /// <summary>Ids de autor na MangaDex. Servem de confirmacao, nunca de unico sinal.</summary>
        public List<string> Authors = new List<string>();

        /// <summary>Todos os titulos dobrados conhecidos: principal, alternativo e altTitles da MangaDex.</summary>
        public List<string> Aliases = new List<string>();

        /// <summary>Tipo bruto da aresta na MangaDex ("sequel", "spin_off"...).</summary>
        public string GraphRelation = string.Empty;
        public string GraphFrom = string.Empty;

        /// <summary>De onde a obra veio: "fonte" ou "mangadex".</summary>
        public string Origin = "fonte";

        public string Key => Source + ":" + Id;

        public List<string> AllAliases()
        {
            if (Aliases.Count == 0)
            {
                UniverseText.AddAlias(Aliases, Title);
                UniverseText.AddAlias(Aliases, TitleAlt);

                // "(It Starts with a Kingpin Account)" e o mesmo titulo em outra
                // forma, nao uma obra diferente: entra como alias para a copia
                // em outra fonte ser reconhecida e descartada.
                var tag = UniverseText.Parse(Title).Tag;
                if (!string.IsNullOrWhiteSpace(tag))
                {
                    var key = UniverseText.Fold(tag);
                    if (key.Length >= 8 && !key.Contains("novel") && !key.Contains("novela"))
                        UniverseText.AddAlias(Aliases, tag);
                }
            }
            return Aliases;
        }

        public static UniverseWork FromManga(Manga manga)
        {
            if (manga == null) return null;
            var work = new UniverseWork
            {
                Source = manga.Source ?? string.Empty,
                Id = manga.Id ?? string.Empty,
                Title = string.IsNullOrWhiteSpace(manga.Title) ? "Sem titulo" : manga.Title,
                TitleAlt = manga.TitleAlt ?? string.Empty,
                Cover = manga.Cover ?? string.Empty,
                Url = manga.Url ?? string.Empty,
                Status = manga.Status ?? string.Empty,
                Description = manga.Description ?? string.Empty,
                Adult = manga.Adult,
                Year = manga.Year,
                Chapters = manga.Chapters,
                Origin = "fonte",
            };
            work.AllAliases();
            return work;
        }
    }

    /// <summary>Obra ligada ao universo, com a relacao e a prova que a sustentou.</summary>
    public sealed class UniverseLink
    {
        public UniverseWork Work;
        public string Relation = string.Empty;

        /// <summary>Por que o app afirma a relacao: "MangaDex: sequencia", "subtitulo de prequel...".</summary>
        public string Evidence = string.Empty;

        /// <summary>0..100. Abaixo de 60 e palpite estrutural, acima de 90 e grafo.</summary>
        public int Confidence;

        public bool FromGraph;
    }

    /// <summary>Resultado completo da descoberta: nome do universo, principal e as obras.</summary>
    public sealed class UniverseDiscovery
    {
        public UniverseWork Anchor;
        public UniverseWork Main;
        public string AnchorRelation = string.Empty;
        public string Name = string.Empty;
        public List<UniverseLink> Links = new List<UniverseLink>();
        public bool GraphUsed;
        public int Sources;

        /// <summary>Fontes efetivamente consultadas (fonte da obra + MangaDex).</summary>
        public List<string> Checked = new List<string>();

        /// <summary>Verdadeiro quando a verificacao nao pode ser concluida (rede fora).</summary>
        public bool Failed;

        public bool Any => Links.Count > 0;
    }

    /// <summary>
    /// Junta as evidencias e decide o que e universo. Nenhuma obra entra so por
    /// dividir autor ou por ter nome parecido: entra quando o titulo prova
    /// (raiz + marcador) ou quando o grafo da MangaDex tipa a aresta.
    /// </summary>
    public static class UniverseResolver
    {
        public static UniverseDiscovery Resolve(UniverseWork anchor, IEnumerable<UniverseWork> candidates)
        {
            var discovery = new UniverseDiscovery { Anchor = anchor };
            if (anchor == null) return discovery;

            var anchorParts = UniverseText.Parse(anchor.Title);
            discovery.Name = anchorParts.Root.Length > 0 ? anchorParts.Root : anchor.Title;
            if (!anchorParts.Usable) return discovery;

            // 1. Tira copias: a mesma obra em outra fonte e a mesma obra, nao uma relacao.
            var pool = new List<UniverseWork>();
            var byAlias = new Dictionary<string, UniverseWork>(StringComparer.Ordinal);
            foreach (var alias in anchor.AllAliases()) byAlias[alias] = anchor;

            foreach (var candidate in candidates ?? Enumerable.Empty<UniverseWork>())
            {
                if (candidate == null || string.IsNullOrWhiteSpace(candidate.Id)) continue;
                if (string.Equals(candidate.Key, anchor.Key, StringComparison.OrdinalIgnoreCase)) continue;

                UniverseWork same = null;
                foreach (var alias in candidate.AllAliases())
                {
                    if (byAlias.TryGetValue(alias, out var hit)) { same = hit; break; }
                }

                if (same != null)
                {
                    Merge(same, candidate);
                    continue;
                }

                pool.Add(candidate);
                foreach (var alias in candidate.AllAliases()) byAlias[alias] = candidate;
            }

            // 2. Classifica cada candidato. Sem prova, fica de fora.
            var links = new List<UniverseLink>();
            foreach (var work in pool)
            {
                var link = Classify(anchorParts, work);
                if (link != null) links.Add(link);
            }

            // 3. A principal e a obra que tem exatamente o titulo raiz.
            var main = ChooseMain(anchor, anchorParts, pool, links);
            discovery.Main = main;
            discovery.AnchorRelation = ReferenceEquals(main, anchor)
                ? Relations.Main
                : RelationOfAnchor(anchor, anchorParts);

            // 4. Lista final: principal primeiro, sem repetir a propria principal.
            var result = new List<UniverseLink>();
            foreach (var link in links)
            {
                if (ReferenceEquals(link.Work, main)) continue;
                if (link.Relation == Relations.Main) continue;
                result.Add(link);
            }

            if (!ReferenceEquals(main, anchor) && main != null)
            {
                result.Insert(0, new UniverseLink
                {
                    Work = main,
                    Relation = Relations.Main,
                    Evidence = "obra com o titulo raiz da franquia",
                    Confidence = 90,
                    FromGraph = !string.IsNullOrEmpty(main.GraphRelation),
                });
            }

            result.Sort(CompareLinks);

            discovery.Links = result;
            discovery.GraphUsed = result.Any(l => l.FromGraph);
            discovery.Sources = result.Select(l => l.Work.Source).Concat(new[] { anchor.Source })
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            return discovery;
        }

        private static void Merge(UniverseWork kept, UniverseWork other)
        {
            if (!string.IsNullOrEmpty(other.GraphRelation) && string.IsNullOrEmpty(kept.GraphRelation))
            {
                kept.GraphRelation = other.GraphRelation;
                kept.GraphFrom = other.GraphFrom;
                kept.Origin = other.Origin;
            }
            if (kept.Authors.Count == 0) kept.Authors.AddRange(other.Authors);
            if (string.IsNullOrEmpty(kept.MDId)) kept.MDId = other.MDId;
            if (string.IsNullOrEmpty(kept.Cover) && !string.IsNullOrEmpty(other.Cover)) kept.Cover = other.Cover;
            if (kept.Year == 0) kept.Year = other.Year;
            foreach (var alias in other.AllAliases())
                if (!kept.Aliases.Contains(alias)) kept.Aliases.Add(alias);
        }

        private static UniverseLink Classify(TitleParts anchorParts, UniverseWork work)
        {
            var rawGraph = (work.GraphRelation ?? string.Empty).Trim().ToLowerInvariant();
            // A aresta "doujinshi" da MangaDex e trabalho de fa: fica fora mesmo
            // quando o titulo compartilha a raiz da franquia.
            if (rawGraph == "doujinshi") return null;

            var parts = UniverseText.Parse(work.Title);
            var altParts = string.IsNullOrWhiteSpace(work.TitleAlt)
                ? null
                : UniverseText.Parse(work.TitleAlt);

            if (IsFanWork(parts) || IsFanWork(altParts)) return null;

            var graphRelation = Relations.FromMangaDex(work.GraphRelation);
            var graphConfidence = Relations.MangaDexConfidence(work.GraphRelation);

            var titleRelation = string.Empty;
            var titleEvidence = string.Empty;
            var titleConfidence = 0;
            var titleSource = parts;

            if (parts.RootKey == anchorParts.RootKey && parts.SegmentKey.Length > 0)
            {
                titleRelation = parts.Relation;
                titleEvidence = parts.RelationEvidence;
                titleConfidence = parts.RelationConfidence;
            }
            else if (altParts != null && altParts.RootKey == anchorParts.RootKey && altParts.SegmentKey.Length > 0)
            {
                titleRelation = altParts.Relation;
                titleEvidence = altParts.RelationEvidence;
                titleConfidence = Math.Max(0, altParts.RelationConfidence - 5);
                titleSource = altParts;
            }

            if (graphRelation.Length > 0 && graphConfidence >= titleConfidence)
            {
                return new UniverseLink
                {
                    Work = work,
                    Relation = graphRelation,
                    Evidence = "MangaDex: " + Relations.MangaDexLabel(work.GraphRelation),
                    Confidence = graphConfidence,
                    FromGraph = true,
                };
            }

            if (titleRelation.Length == 0) return null;

            return new UniverseLink
            {
                Work = work,
                Relation = titleRelation,
                Evidence = titleEvidence,
                Confidence = titleConfidence,
                FromGraph = false,
            };
        }

        private static bool IsFanWork(TitleParts parts)
        {
            if (parts == null) return false;
            foreach (var token in parts.Tokens)
                if (token == "doujinshi" || token == "doujin" || token == "fanbook") return true;
            var tag = UniverseText.Fold(parts.Tag);
            return tag.Contains("doujinshi") || tag.Contains("doujin") || tag.Contains("fanbook");
        }

        private static UniverseWork ChooseMain(UniverseWork anchor, TitleParts anchorParts,
            List<UniverseWork> pool, List<UniverseLink> links)
        {
            // A obra do proprio usuario tem o titulo exato da raiz: ela e a principal.
            if (anchorParts.SegmentKey.Length == 0) return anchor;

            var exact = pool
                .Where(w =>
                {
                    var p = UniverseText.Parse(w.Title);
                    return p.SegmentKey.Length == 0 && p.RootKey == anchorParts.RootKey;
                })
                .OrderBy(w => w.Year == 0 ? int.MaxValue : w.Year)
                .ThenBy(w => w.Title, StringComparer.CurrentCultureIgnoreCase)
                .FirstOrDefault();
            if (exact != null) return exact;

            var typed = links.FirstOrDefault(l => l.Relation == Relations.Main);
            if (typed != null) return typed.Work;

            return anchor;
        }

        private static string RelationOfAnchor(UniverseWork anchor, TitleParts anchorParts)
        {
            var graph = Relations.FromMangaDex(anchor.GraphRelation);
            if (graph.Length > 0 && graph != Relations.Main) return graph;
            if (anchorParts.RootKey.Length > 0 && anchorParts.SegmentKey.Length > 0 &&
                anchorParts.RootKey == UniverseText.Fold(anchorParts.Root))
                return anchorParts.Relation;
            return string.Empty;
        }

        private static int CompareLinks(UniverseLink a, UniverseLink b)
        {
            var indexA = Array.IndexOf(Relations.All, a.Relation);
            var indexB = Array.IndexOf(Relations.All, b.Relation);
            if (indexA < 0) indexA = Relations.All.Length;
            if (indexB < 0) indexB = Relations.All.Length;
            if (indexA != indexB) return indexA.CompareTo(indexB);

            var yearA = a.Work?.Year ?? 0;
            var yearB = b.Work?.Year ?? 0;
            if (yearA != yearB)
            {
                if (yearA == 0) return 1;
                if (yearB == 0) return -1;
                return yearA.CompareTo(yearB);
            }
            return string.Compare(a.Work?.Title, b.Work?.Title, StringComparison.CurrentCultureIgnoreCase);
        }
    }
}
