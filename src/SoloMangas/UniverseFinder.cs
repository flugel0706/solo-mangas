using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SoloMangasNative
{
    /// <summary>
    /// Descobre o universo de uma obra sem pedir nada ao usuario.
    ///
    /// Duas provas independentes, em paralelo:
    ///   1. a busca da fonte da propria obra, para as irmas que ela cataloga;
    ///   2. o grafo de relacoes da MangaDex, que diz o TIPO de cada aresta.
    ///
    /// O titulo sozinho so vale quando tem raiz + marcador conhecido; autor
    /// igual ou nome parecido nunca associa nada. Quem decide o que entra e
    /// <see cref="UniverseResolver"/>, e cada obra guarda a prova junto.
    /// </summary>
    public static class UniverseFinder
    {
        /// <summary>Maximo de obras que o grafo traz por universo. Franquia grande nao vira catalogo.</summary>
        private const int MaxGraphWorks = 40;

        /// <summary>
        /// Titulo da franquia sem o subtitulo: "Solo Leveling: Ragnarok (Novel)"
        /// vira "Solo Leveling". Preserva a caixa original para servir de nome
        /// do universo; para comparar, use <see cref="Fold"/>.
        /// </summary>
        public static string RootTitle(string title) => UniverseText.RootOf(title);

        /// <summary>Minusculas, sem acento, so letras e digitos. Mesma regra do resto do app.</summary>
        public static string Fold(string text) => UniverseText.Fold(text);

        /// <summary>
        /// Verdadeiro quando o titulo (ou o titulo alternativo) pertence a raiz
        /// informada E o subtitulo prova uma relacao.
        /// </summary>
        public static bool Belongs(string title, string titleAlt, string rootTitle) =>
            UniverseText.Belongs(title, titleAlt, rootTitle);

        /// <summary>Novelas/light novels ficam no fim da lista: sao a mesma historia em outro meio.</summary>
        public static bool IsNovel(Manga manga)
        {
            var key = Fold(manga?.Title) + " " + Fold(manga?.TitleAlt);
            return key.Contains("novel") || key.Contains("novela") || key.Contains("light");
        }

        /// <summary>
        /// Junta fonte + grafo e devolve o universo resolvido. Nunca lanca para a
        /// tela: fonte fora, MangaDex fora ou obra sem franquia devolvem descoberta
        /// vazia, e a secao simplesmente nao aparece.
        /// </summary>
        public static async Task<UniverseDiscovery> DiscoverAsync(ISource source, Manga manga, bool adult)
        {
            var anchor = UniverseWork.FromManga(manga);
            if (anchor == null) return new UniverseDiscovery();

            var candidates = new ConcurrentBag<UniverseWork>();
            var tasks = new List<Task>();

            if (source != null) tasks.Add(SearchSourceAsync(source, manga, adult, candidates));
            tasks.Add(SearchGraphAsync(anchor, adult, candidates));

            try
            {
                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            catch
            {
                // Cada canal ja falha em silencio; aqui so garante que um erro
                // inesperado nao derrube a pagina da obra.
            }

            var discovery = UniverseResolver.Resolve(anchor, candidates);
            if (source != null && !string.IsNullOrWhiteSpace(source.Name))
                discovery.Checked.Add(source.Name);
            if (!discovery.Checked.Any(n => string.Equals(n, "MangaDex", StringComparison.OrdinalIgnoreCase)))
                discovery.Checked.Add("MangaDex");
            return discovery;
        }

        /// <summary>
        /// Titulos pelos quais vale procurar a obra na MangaDex e no catalogo da
        /// fonte: titulo, conteudo dos parenteses, titulo alternativo e raiz.
        /// "King Account System (It Starts with a Kingpin Account)" e achado
        /// pelo parenteses, nao pela raiz.
        /// </summary>
        private static List<string> TitleCandidates(string title, string titleAlt)
        {
            var list = new List<string>();

            void Add(string text)
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                var value = text.Trim();
                var key = Fold(value);
                if (key.Length < 3) return;
                if (IsGenericTitle(key)) return;
                if (list.Any(existing => Fold(existing) == key)) return;
                list.Add(value);
            }

            Add(title);
            var parts = UniverseText.Parse(title);
            Add(parts.Tag);
            Add(titleAlt);
            Add(parts.Root);

            var open = (title ?? string.Empty).LastIndexOf('(');
            if (open > 0) Add(title.Substring(0, open));
            return list;
        }

        /// <summary>
        /// Formato ou rotulo de edicao nao identifica obra: buscar "novel" na
        /// MangaDex acharia qualquer coisa e contaminaria o universo.
        /// </summary>
        private static bool IsGenericTitle(string key)
        {
            switch (key)
            {
                case "novel":
                case "novela":
                case "light novel":
                case "lightnovel":
                case "web novel":
                case "webnovel":
                case "oficial":
                case "official":
                case "pt-br":
                case "pt br":
                case "colorido":
                case "colored":
                case "colour":
                case "webtoon":
                case "one shot":
                case "oneshot":
                case "manga":
                case "manhwa":
                case "manhua":
                    return true;
                default:
                    return false;
            }
        }

        private static async Task SearchSourceAsync(ISource source, Manga manga, bool adult,
            ConcurrentBag<UniverseWork> candidates)
        {
            var root = RootTitle(manga.Title);
            var rootKey = Fold(root);
            if (rootKey.Length < 3) return;

            var queries = new List<string> { root };
            var altRoot = RootTitle(manga.TitleAlt);
            if (altRoot.Length > 0 && Fold(altRoot) != rootKey && !queries.Any(q => Fold(q) == Fold(altRoot)))
                queries.Add(altRoot);

            // O catalogo da fonte pode guardar a obra pelo titulo entre parenteses
            // ou pelo titulo completo, formas que a raiz nao cobre.
            foreach (var extra in TitleCandidates(manga.Title, manga.TitleAlt))
            {
                var key = Fold(extra);
                if (key.Length < 3) continue;
                if (queries.Any(q => Fold(q) == key)) continue;
                queries.Add(extra);
                if (queries.Count >= 5) break;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(manga.Id)) seen.Add(manga.Id);

            foreach (var query in queries)
            {
                CatalogResult page;
                try
                {
                    page = await source.CatalogAsync(new SourceQuery
                    {
                        Q = query,
                        Page = 1,
                        Limit = 40,
                        Adult = adult,
                    }).ConfigureAwait(false);
                }
                catch
                {
                    continue;
                }

                if (page?.Items == null) continue;
                foreach (var item in page.Items)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.Id)) continue;
                    if (!seen.Add(item.Id)) continue;
                    if (string.IsNullOrWhiteSpace(item.Source)) item.Source = source.Key;

                    if (!SharesRoot(item, rootKey) && !MatchesQuery(item, queries)) continue;
                    candidates.Add(UniverseWork.FromManga(item));
                }
            }
        }

        /// <summary>
        /// Aceita o item quando o titulo ou o alternativo e exatamente um dos
        /// candidatos derivados do titulo da obra. Nome parecido nao entra:
        /// a comparacao e por igualdade dobrada, nunca por prefixo.
        /// </summary>
        private static bool MatchesQuery(Manga item, List<string> queries)
        {
            foreach (var query in queries)
            {
                var key = Fold(query);
                if (key.Length < 3) continue;
                if (Fold(item.Title) == key) return true;
                if (Fold(item.TitleAlt) == key) return true;
                if (UniverseText.Parse(item.Title).RootKey == key) return true;
                if (UniverseText.Parse(item.TitleAlt).RootKey == key) return true;
            }
            return false;
        }

        private static bool SharesRoot(Manga item, string rootKey)
        {
            var parts = UniverseText.Parse(item.Title);
            if (parts.RootKey == rootKey) return true;

            var alt = UniverseText.Parse(item.TitleAlt);
            return alt.RootKey == rootKey;
        }

        private static async Task SearchGraphAsync(UniverseWork anchor, bool adult,
            ConcurrentBag<UniverseWork> candidates)
        {
            try
            {
                string seedId = string.Empty;

                if (string.Equals(anchor.Source, "mangadex", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(anchor.Source, "mangadex18", StringComparison.OrdinalIgnoreCase))
                {
                    seedId = anchor.Id;
                    anchor.MDId = anchor.Id;
                }
                else
                {
                    // Um titulo so nao basta: a MangaDex pode guardar a obra pelo
                    // titulo coreano ou pelo que esta entre parenteses. Tenta os
                    // candidatos e fica com o primeiro seed que tiver arestas.
                    UniverseWork seed = null;
                    List<UniverseWork> exploredLinks = null;

                    foreach (var candidate in TitleCandidates(anchor.Title, anchor.TitleAlt))
                    {
                        var found = await MangaDexGraph.FindSeedAsync(candidate, adult).ConfigureAwait(false);
                        if (found == null) continue;
                        if (seed == null) seed = found;

                        var explored = await MangaDexGraph.ExploreAsync(found.Id, adult, MaxGraphWorks,
                            Fold(candidate)).ConfigureAwait(false);
                        if (explored.Count > 0)
                        {
                            seed = found;
                            exploredLinks = explored;
                            break;
                        }
                    }

                    if (seed == null) return;

                    // A semente e a propria obra do usuario quando os titulos batem:
                    // nesse caso ela so empresta capa, autor e aliases ao universo.
                    var sameWork = seed.AllAliases().Any(a => anchor.AllAliases().Contains(a));
                    if (sameWork)
                    {
                        anchor.MDId = seed.MDId;
                        anchor.Authors.AddRange(seed.Authors.Where(a => !anchor.Authors.Contains(a)));
                        if (string.IsNullOrWhiteSpace(anchor.Cover)) anchor.Cover = seed.Cover;
                        if (anchor.Year == 0) anchor.Year = seed.Year;
                        foreach (var alias in seed.AllAliases())
                            if (!anchor.Aliases.Contains(alias)) anchor.Aliases.Add(alias);
                    }
                    else
                    {
                        candidates.Add(seed);
                    }

                    seedId = seed.MDId;
                    if (exploredLinks == null)
                    {
                        exploredLinks = await MangaDexGraph.ExploreAsync(seedId, adult, MaxGraphWorks, Fold(anchor.Title))
                            .ConfigureAwait(false);
                    }
                    foreach (var work in exploredLinks) candidates.Add(work);
                    return;
                }

                if (string.IsNullOrWhiteSpace(seedId)) return;
                var related = await MangaDexGraph.ExploreAsync(seedId, adult, MaxGraphWorks, Fold(anchor.Title))
                    .ConfigureAwait(false);
                foreach (var work in related) candidates.Add(work);
            }
            catch
            {
                // Grafo indisponivel: sobra a prova do titulo, que ja e suficiente
                // para as irmas que a fonte cataloga.
            }
        }

        /// <summary>
        /// Junta a obra atual e o universo descoberto numa colecao automatica,
        /// gravando a relacao inferida e a ordem de lancamento por ano.
        /// So mexe sozinho em universo criado por ele mesmo (<see cref="Collection.Auto"/>);
        /// um universo manual de mesmo nome continua sendo do usuario.
        /// </summary>
        public static Collection Join(Manga current, UniverseDiscovery discovery)
        {
            if (current == null || discovery == null) return null;
            var store = LocalStore.Instance;

            var name = string.IsNullOrWhiteSpace(discovery.Name) ? RootTitle(current.Title) : discovery.Name;
            if (string.IsNullOrWhiteSpace(name)) name = current.Title;
            var nameKey = Fold(name);

            var target = store.Collections.FirstOrDefault(c => c.IsUniverse && c.Auto && Fold(c.Name) == nameKey)
                         ?? store.Collections.FirstOrDefault(c => c.IsUniverse && Fold(c.Name) == nameKey);

            var created = false;
            if (target == null)
            {
                var source = string.IsNullOrWhiteSpace(current.Source)
                    ? string.Empty
                    : SourceRegistry.Instance.NameOf(current.Source);
                target = store.CreateCollection(name, true,
                    "Descoberto automaticamente" + (source.Length > 0 ? " a partir de " + source : string.Empty) + ".",
                    string.Empty);
                target.Auto = true;
                created = true;
            }

            // Universo manual com o mesmo nome: so aponta para ele, sem editar a curadoria.
            if (!created && !target.Auto) return target;

            var works = new List<UniverseWork> { discovery.Anchor };
            works.AddRange(discovery.Links.Select(l => l.Work).Where(w => w != null));

            foreach (var work in works)
            {
                if (work == null || string.IsNullOrWhiteSpace(work.Source) || string.IsNullOrWhiteSpace(work.Id))
                    continue;
                if (store.IsInCollection(target.Id, work.Source, work.Id)) continue;
                store.ToggleInCollection(target.Id, ToManga(work));
            }

            var main = discovery.Main ?? discovery.Anchor;
            if (main != null && !string.IsNullOrWhiteSpace(main.Id))
            {
                // SetMainWork alterna quando a chave ja e a principal; num Join
                // repetido isso apagaria a obra principal do universo.
                var key = main.Source + ":" + main.Id;
                if (!string.Equals(target.MainKey, key, StringComparison.OrdinalIgnoreCase))
                    store.SetMainWork(target.Id, main.Source, main.Id);
            }

            foreach (var link in discovery.Links)
            {
                if (link?.Work == null) continue;
                store.SetInferredRelation(target.Id, link.Work.Source, link.Work.Id, link.Relation);
            }

            if (!ReferenceEquals(main, discovery.Anchor) && !string.IsNullOrWhiteSpace(discovery.AnchorRelation))
                store.SetInferredRelation(target.Id, discovery.Anchor.Source, discovery.Anchor.Id, discovery.AnchorRelation);

            // Ordem de lancamento: o ano que a fonte ou a MangaDex informou.
            var ordered = works
                .Where(w => w != null && store.IsInCollection(target.Id, w.Source, w.Id))
                .OrderBy(w => w.Year == 0 ? int.MaxValue : w.Year)
                .ThenBy(w => w.Title, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            for (var i = 0; i < ordered.Count; i++)
                store.SetItemOrder(target.Id, ordered[i].Source, ordered[i].Id, UniverseOrder.Release, i + 1);

            UniverseOrder.Ensure(target);
            store.SetCollectionOrder(target.Id, target.Order);

            var graphCount = discovery.Links.Count(l => l.FromGraph);
            var description = "Montado automaticamente com " + works.Count(w => w != null) + " obras";
            if (graphCount > 0) description += ", " + graphCount + " com relacao confirmada pelo grafo da MangaDex";
            description += ". " + (discovery.Links.Count) + " relacoes.";
            store.SetCollectionDescription(target.Id, description);

            return target;
        }

        private static Manga ToManga(UniverseWork work)
        {
            return new Manga
            {
                Source = work.Source,
                Id = work.Id,
                Title = work.Title,
                TitleAlt = work.TitleAlt,
                Cover = work.Cover,
                Description = work.Description,
                Status = work.Status,
                Url = work.Url,
                Adult = work.Adult,
                Year = work.Year,
                Chapters = work.Chapters,
            };
        }
    }
}
