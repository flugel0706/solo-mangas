using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SoloMangasNative
{
    /// <summary>
    /// Descobre, na propria fonte da obra, as outras obras da mesma franquia.
    ///
    /// Nenhuma das fontes do app expoe autor de forma uniforme (a ficha do
    /// Mangeek nem tem o campo; as demais variam entre autor, artista e staff),
    /// entao o denominador comum e o titulo. Todas as fontes aceitam texto em
    /// <see cref="ISource.CatalogAsync"/> com SourceQuery.Q, e a busca de cada
    /// uma ja devolve a franquia inteira — "solo leveling" volta com Ragnarok e
    /// as novelas. O que este localizador faz e separar o que e da franquia do
    /// que so apareceu na busca, sem depender de nenhuma fonte especifica.
    /// </summary>
    public static class UniverseFinder
    {
        /// <summary>
        /// Palavras que, logo depois da raiz, ainda pertencem a mesma franquia
        /// quando o titulo nao usa dois-pontos: "Solo Leveling Ragnarok",
        /// "Tales of Demons and Gods Novel". Fora desta lista, prefixo nao basta:
        /// "Berserk" nao pode engolir "Berserk of Gluttony".
        /// </summary>
        private static readonly string[] SequelMarkers =
        {
            "novel", "novela", "light", "ragnarok", "season", "part", "parte",
            "side", "gaiden", "prequel", "sequel", "origins", "origin", "reboot",
            "remake", "chronicles", "aftermath", "generations", "academy",
            "spinoff", "anthology", "official", "oficial", "color", "colour",
        };

        private static readonly string[] TitleSeparators =
        {
            ":", " - ", " \u2014 ", " \u2013 ", " ~ ", " | ",
        };

        /// <summary>
        /// Titulo da franquia sem o subtitulo: "Solo Leveling: Ragnarok (Novel)"
        /// vira "Solo Leveling". Preserva a caixa original para servir de nome
        /// do universo; para comparar, use <see cref="Fold"/>.
        /// </summary>
        public static string RootTitle(string title)
        {
            var text = (title ?? string.Empty).Trim();
            if (text.Length == 0) return string.Empty;

            var cut = text.Length;
            foreach (var separator in TitleSeparators)
            {
                var at = text.IndexOf(separator, StringComparison.Ordinal);
                if (at > 0 && at < cut) cut = at;
            }
            text = text.Substring(0, cut).Trim();

            // Parenteses finais: "(Novel)", "(Oficial)", "(Webtoon)", "(PT-BR)".
            while (text.EndsWith(")", StringComparison.Ordinal))
            {
                var open = text.LastIndexOf('(');
                if (open <= 0) break;
                text = text.Substring(0, open).Trim();
            }

            // "Solo Leveling Novel" sem parenteses.
            var space = text.LastIndexOf(' ');
            if (space > 0)
            {
                var last = text.Substring(space + 1);
                if (last.Equals("novel", StringComparison.OrdinalIgnoreCase) ||
                    last.Equals("novela", StringComparison.OrdinalIgnoreCase))
                    text = text.Substring(0, space).Trim();
            }

            return text;
        }

        /// <summary>
        /// Chave de comparacao: minusculas, sem acento, so letras e digitos,
        /// espacos colapsados. Mesma regra que o app usa para comparar titulos
        /// entre fontes (<see cref="TitleTools.Fold"/>).
        /// </summary>
        public static string Fold(string text) => TitleTools.Fold(text);

        /// <summary>
        /// Verdadeiro quando o titulo (ou o titulo alternativo) pertence a raiz
        /// informada. Raiz e sempre o <see cref="RootTitle"/> da obra atual.
        /// </summary>
        public static bool Belongs(string title, string titleAlt, string rootTitle)
        {
            var rootKey = Fold(RootTitle(rootTitle));
            if (rootKey.Length < 4) return false;
            return Matches(title, rootKey) || Matches(titleAlt, rootKey);
        }

        private static bool Matches(string title, string rootKey)
        {
            if (string.IsNullOrWhiteSpace(title)) return false;

            // Mesma raiz: "Solo Leveling: Ragnarok" -> "solo leveling".
            if (Fold(RootTitle(title)) == rootKey) return true;

            // Titulo exato.
            var key = Fold(title);
            if (key == rootKey) return true;

            // Prefixo seguido de marcador de continuacao/produto derivado.
            if (!key.StartsWith(rootKey + " ", StringComparison.Ordinal)) return false;
            var rest = key.Substring(rootKey.Length + 1);
            var firstWord = rest.Split(' ')[0];
            return SequelMarkers.Contains(firstWord, StringComparer.Ordinal);
        }

        /// <summary>Novelas/light novels ficam no fim da lista: sao a mesma historia em outro meio.</summary>
        public static bool IsNovel(Manga manga)
        {
            var key = Fold(manga?.Title) + " " + Fold(manga?.TitleAlt);
            return key.Contains("novel") || key.Contains("novela") || key.Contains("light");
        }

        /// <summary>
        /// Busca as obras irmas na fonte da propria obra. Devolve lista vazia
        /// quando a fonte nao responde, nao tem busca ou nao ha franquia — o
        /// chamador simplesmente nao mostra a secao.
        /// </summary>
        public static async Task<List<Manga>> DiscoverAsync(ISource source, Manga manga, bool adult)
        {
            var found = new List<Manga>();
            if (source == null || manga == null) return found;

            var root = RootTitle(manga.Title);
            var rootKey = Fold(root);
            if (rootKey.Length < 4) return found;

            var queries = new List<string> { root };
            var altRoot = RootTitle(manga.TitleAlt);
            if (altRoot.Length > 0 && Fold(altRoot) != rootKey &&
                !queries.Any(q => Fold(q) == Fold(altRoot)))
                queries.Add(altRoot);

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(manga.Id)) seen.Add(manga.Id);

            var byId = new Dictionary<string, Manga>(StringComparer.OrdinalIgnoreCase);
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
                    continue; // fonte fora ou sem busca: nao e erro de tela
                }

                if (page?.Items == null) continue;
                foreach (var item in page.Items)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.Id)) continue;
                    if (!seen.Add(item.Id)) continue;
                    if (string.IsNullOrWhiteSpace(item.Source)) item.Source = source.Key;

                    var sameRoot = Belongs(item.Title, item.TitleAlt, root);
                    var sameAlt = altRoot.Length > 0 && Belongs(item.Title, item.TitleAlt, altRoot);
                    if (!sameRoot && !sameAlt) continue;

                    byId[item.Id] = item;
                }
            }

            // Principal (titulo exato) primeiro, continuacoes depois, novelas no fim.
            found.AddRange(byId.Values
                .OrderBy(m => IsNovel(m) ? 2 : Fold(m.Title) == rootKey ? 0 : 1)
                .ThenBy(m => m.Title, StringComparer.CurrentCultureIgnoreCase));

            return found;
        }

        /// <summary>
        /// Junta a obra atual e as irmas num universo, criando-o na primeira vez.
        /// So mexe sozinho em universo criado por ele mesmo (<see cref="Collection.Auto"/>);
        /// um universo manual de mesmo nome continua sendo do usuario.
        /// </summary>
        public static Collection Join(Manga current, IReadOnlyList<Manga> siblings)
        {
            if (current == null) return null;
            var store = LocalStore.Instance;

            var name = RootTitle(current.Title);
            if (name.Length == 0) name = current.Title;
            var nameKey = Fold(name);

            var target = store.Collections.FirstOrDefault(c => c.IsUniverse && c.Auto && Fold(c.Name) == nameKey)
                         ?? store.Collections.FirstOrDefault(c => c.IsUniverse && Fold(c.Name) == nameKey);

            var created = false;
            if (target == null)
            {
                target = store.CreateCollection(name, true,
                    "Descoberto automaticamente na fonte " + SourceRegistry.Instance.NameOf(current.Source) + ".",
                    string.Empty);
                target.Auto = true;
                created = true;
            }

            // Universo manual com o mesmo nome: so aponta para ele, sem editar a curadoria.
            if (!created && !target.Auto) return target;

            var works = new List<Manga> { current };
            if (siblings != null) works.AddRange(siblings);

            foreach (var work in works)
            {
                if (work == null || string.IsNullOrWhiteSpace(work.Id)) continue;
                if (store.IsInCollection(target.Id, work.Source, work.Id)) continue;
                store.ToggleInCollection(target.Id, work);
            }

            if (string.IsNullOrWhiteSpace(target.MainKey))
            {
                var main = works.FirstOrDefault(m =>
                    m != null && Fold(m.Title) == nameKey && store.IsInCollection(target.Id, m.Source, m.Id));
                main ??= works.FirstOrDefault(m =>
                    m != null && store.IsInCollection(target.Id, m.Source, m.Id));
                if (main != null) store.SetMainWork(target.Id, main.Source, main.Id);
            }

            return target;
        }
    }
}
