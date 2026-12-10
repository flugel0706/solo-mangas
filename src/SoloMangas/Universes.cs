using System;
using System.Collections.Generic;
using System.Linq;

namespace SoloMangasNative
{
    /// <summary>
    /// Relacoes possiveis entre as obras de um universo. O app infere a relacao
    /// quando tem prova (subtitulo com marcador, ou aresta tipada do grafo da
    /// MangaDex) e grava a prova junto; o usuario pode corrigir depois, e a
    /// correcao dele vence a inferencia.
    /// </summary>
    public static class Relations
    {
        public const string Main = "principal";
        public const string Sequel = "sequencia";
        public const string Prequel = "prequel";
        public const string SpinOff = "spinoff";
        public const string Parallel = "paralela";
        public const string Alternative = "alternativa";
        public const string Adaptation = "adaptacao";
        public const string Extra = "extra";

        /// <summary>Ordem em que as relacoes aparecem nos menus e na legenda.</summary>
        public static readonly string[] All =
        {
            Main, Sequel, Prequel, SpinOff, Parallel, Alternative, Adaptation, Extra,
        };

        // ------------------------------------------------------------------
        // Inferencia: tipo de aresta do grafo da MangaDex -> relacao do app.
        // ------------------------------------------------------------------

        /// <summary>
        /// Traduz o tipo de aresta do grafo da MangaDex. Vazio = a obra nao
        /// entra no universo (doujinshi e fan work ficam de fora de proposito).
        /// </summary>
        public static string FromMangaDex(string related)
        {
            switch ((related ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "prequel": return Prequel;
                case "sequel": return Sequel;
                case "spin_off": return SpinOff;
                case "side_story": return Parallel;
                case "same_franchise": return Parallel;
                case "shared_universe": return Parallel;
                case "alternate_version":
                case "alternative":
                case "alternate_story": return Alternative;
                case "adaptation":
                case "adapted_from": return Adaptation;
                case "main_story": return Main;
                case "colored":
                case "monochrome":
                case "serialization": return Adaptation;
                case "preserialization": return Extra;
                default: return string.Empty;
            }
        }

        /// <summary>
        /// Quanto uma aresta do grafo vale como prova. Continuidade direta vale
        /// mais que "mesma franquia", que so agrupa sem afirmar ordem.
        /// </summary>
        public static int MangaDexConfidence(string related)
        {
            switch ((related ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "sequel":
                case "prequel":
                case "spin_off":
                case "side_story":
                case "alternate_version":
                case "alternative":
                case "alternate_story":
                case "adaptation":
                case "adapted_from":
                case "main_story":
                    return 95;
                case "colored":
                case "monochrome":
                case "serialization":
                case "preserialization":
                    return 65;
                case "same_franchise":
                case "shared_universe":
                    return 55;
                default:
                    return 0;
            }
        }

        /// <summary>Rotulo do tipo bruto, para a linha de prova exibida na tela.</summary>
        public static string MangaDexLabel(string related)
        {
            switch ((related ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "prequel": return "prequel";
                case "sequel": return "sequ\u00eancia";
                case "spin_off": return "spin-off";
                case "side_story": return "hist\u00f3ria paralela";
                case "same_franchise": return "mesma franquia";
                case "shared_universe": return "universo compartilhado";
                case "alternate_version": return "vers\u00e3o alternativa";
                case "alternative": return "vers\u00e3o alternativa";
                case "alternate_story": return "hist\u00f3ria alternativa";
                case "adaptation": return "adapta\u00e7\u00e3o";
                case "adapted_from": return "adaptada de";
                case "main_story": return "obra principal";
                case "colored": return "edi\u00e7\u00e3o colorida";
                case "monochrome": return "edi\u00e7\u00e3o monocrom\u00e1tica";
                case "serialization": return "vers\u00e3o serializada";
                case "preserialization": return "pr\u00e9-serializa\u00e7\u00e3o";
                default: return related ?? string.Empty;
            }
        }

        public static bool IsValid(string id) =>
            !string.IsNullOrWhiteSpace(id) &&
            Array.IndexOf(All, id.Trim().ToLowerInvariant()) >= 0;

        /// <summary>Devolve a relacao canonica, ou vazio quando nao e uma relacao conhecida.</summary>
        public static string Normalize(string id) =>
            IsValid(id) ? id.Trim().ToLowerInvariant() : string.Empty;

        public static string Label(string id)
        {
            switch (Normalize(id))
            {
                case Main: return "Principal";
                case Sequel: return "Sequência";
                case Prequel: return "Prequel";
                case SpinOff: return "Spin-off";
                case Parallel: return "História paralela";
                case Alternative: return "História alternativa";
                case Adaptation: return "Adaptação";
                case Extra: return "Extra";
                default: return "Sem relação";
            }
        }

        /// <summary>Explicacao curta, usada como tooltip e no dialogo de edicao.</summary>
        public static string Hint(string id)
        {
            switch (Normalize(id))
            {
                case Main: return "A obra de entrada do universo.";
                case Sequel: return "Continua os acontecimentos da obra anterior.";
                case Prequel: return "Acontece antes da obra principal.";
                case SpinOff: return "Deriva de outra obra, com outro foco.";
                case Parallel: return "Corre em paralelo, no mesmo tempo de outra obra.";
                case Alternative: return "Reconta a mesma história por outro caminho.";
                case Adaptation: return "Versão em outro formato, ou adaptada de outra obra.";
                case Extra: return "Volume extra, oneshot ou brinde.";
                default: return "Sem relação definida com as outras obras.";
            }
        }
    }

    /// <summary>
    /// As quatro ordens de leitura de um universo. Cada obra guarda uma posicao em
    /// cada ordem; a ordem ativa so escolhe qual coluna mandar na lista. Isso permite
    /// que a ordem cronologica e a de lancamento sejam diferentes sem duplicar obra.
    /// </summary>
    public static class UniverseOrder
    {
        public const string Release = "release";
        public const string Chrono = "chrono";
        public const string Reading = "reading";
        public const string Custom = "custom";

        public static readonly string[] All = { Release, Chrono, Reading, Custom };

        public static bool IsValid(string id) =>
            !string.IsNullOrWhiteSpace(id) &&
            Array.IndexOf(All, id.Trim().ToLowerInvariant()) >= 0;

        public static string Normalize(string id) =>
            IsValid(id) ? id.Trim().ToLowerInvariant() : Release;

        public static string Label(string id)
        {
            switch (Normalize(id))
            {
                case Chrono: return "Cronológica";
                case Reading: return "Recomendada";
                case Custom: return "Personalizada";
                default: return "Lançamento";
            }
        }

        public static string Hint(string id)
        {
            switch (Normalize(id))
            {
                case Chrono: return "A ordem dos acontecimentos dentro da história.";
                case Reading: return "A ordem que você recomenda para quem vai começar.";
                case Custom: return "A ordem que você montou do seu jeito.";
                default: return "A ordem em que as obras foram publicadas.";
            }
        }

        public static int ValueOf(CollectionItem item, string order)
        {
            if (item == null) return 0;
            switch (Normalize(order))
            {
                case Chrono: return item.ChronoOrder;
                case Reading: return item.ReadingOrder;
                case Custom: return item.CustomOrder;
                default: return item.ReleaseOrder;
            }
        }

        public static void SetValue(CollectionItem item, string order, int value)
        {
            if (item == null) return;
            if (value < 0) value = 0;
            switch (Normalize(order))
            {
                case Chrono: item.ChronoOrder = value; break;
                case Reading: item.ReadingOrder = value; break;
                case Custom: item.CustomOrder = value; break;
                default: item.ReleaseOrder = value; break;
            }
        }

        /// <summary>
        /// Preenche com 1..n, na ordem de insercao, qualquer ordem que ainda esteja
        /// toda em zero. Store antigo, colecao importada e colecao criada antes desta
        /// versao caem aqui e passam a ter uma sequencia utilizavel.
        /// </summary>
        public static void Ensure(Collection collection)
        {
            if (collection?.Items == null || collection.Items.Count == 0) return;

            foreach (var order in All)
            {
                if (collection.Items.Any(i => i != null && ValueOf(i, order) > 0)) continue;

                var byDate = collection.Items
                    .Where(i => i != null)
                    .OrderBy(i => i.Added)
                    .ThenBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();

                for (var n = 0; n < byDate.Count; n++)
                    SetValue(byDate[n], order, n + 1);
            }
        }

        /// <summary>
        /// Obras na ordem pedida. Posicao zero (nao definida) vai para o fim, sem
        /// embaralhar quem ja tem numero; empate cai para a data de insercao.
        /// </summary>
        public static List<CollectionItem> Sort(Collection collection, string order)
        {
            var items = collection?.Items == null
                ? new List<CollectionItem>()
                : collection.Items.Where(i => i != null).ToList();

            var key = Normalize(order);
            items.Sort((a, b) =>
            {
                var va = ValueOf(a, key);
                var vb = ValueOf(b, key);
                if (va == 0 && vb != 0) return 1;
                if (vb == 0 && va != 0) return -1;
                if (va != vb) return va.CompareTo(vb);

                var byDate = a.Added.CompareTo(b.Added);
                if (byDate != 0) return byDate;
                return string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);
            });
            return items;
        }
    }
}
