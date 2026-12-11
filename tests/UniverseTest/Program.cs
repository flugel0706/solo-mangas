using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using SoloMangasNative;

/// <summary>
/// Prova o universo automatico em tres niveis:
///   1. regras de titulo, sem rede - raiz, relacao, falso positivo;
///   2. resolver - fonte + grafo, principal, relacao inferida e descarte;
///   3. store e grafo vivo - o universo criado de verdade e a MangaDex real.
///
/// Sai com codigo 1 quando uma verificacao falha.
/// </summary>
internal static class Program
{
    private static int _pass;
    private static int _fail;

    private static async Task<int> Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        var dados = Path.Combine(Path.GetTempPath(), "solo-universe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dados);
        Environment.SetEnvironmentVariable("SOLO_DATA_DIR", dados);
        LocalStore.Instance.Load();

        Rules();
        Resolver();
        Store();
        await Live().ConfigureAwait(false);

        Console.WriteLine();
        Console.WriteLine(_fail == 0
            ? "OK: " + _pass + " verificacoes passaram."
            : "FALHOU: " + _fail + " de " + (_pass + _fail) + " verificacoes.");
        try { Directory.Delete(dados, true); } catch { }
        return _fail == 0 ? 0 : 1;
    }

    // ----------------------------------------------------------------------
    // 1. Regras de titulo
    // ----------------------------------------------------------------------
    private static void Rules()
    {
        Console.WriteLine("=== regras de titulo (sem rede) ===");

        Check("raiz com dois-pontos e parenteses",
            "Solo Leveling", UniverseFinder.RootTitle("Solo Leveling: Ragnarok (Novel)"));
        Check("raiz com hifen",
            "The Beginning After The End", UniverseFinder.RootTitle("The Beginning After The End - Novel"));
        Check("raiz sem separador, com Novel no fim",
            "Solo Leveling", UniverseFinder.RootTitle("Solo Leveling Novel"));
        Check("titulo sem sufixo mantem o nome inteiro",
            "Berserk of Gluttony", UniverseFinder.RootTitle("Berserk of Gluttony"));
        Check("dois-pontos curto nao quebra o titulo",
            "Re:Zero", UniverseFinder.RootTitle("Re:Zero"));
        Check("fold ignora acento e caixa",
            UniverseFinder.Fold("Caf\u00e9 com Leite"), UniverseFinder.Fold("cafe COM leite"));

        Check("season 2 e sequencia",
            Relations.Sequel, UniverseText.RelationOf("Solo Leveling: Season 2"));
        Check("parte 2 e sequencia",
            Relations.Sequel, UniverseText.RelationOf("Solo Leveling Parte 2"));
        Check("numero solto no fim e sequencia",
            Relations.Sequel, UniverseText.RelationOf("Solo Leveling 2"));
        Check("prequel no subtitulo",
            Relations.Prequel, UniverseText.RelationOf("Solo Leveling: Prequel"));
        Check("gaiden e spin-off",
            Relations.SpinOff, UniverseText.RelationOf("Solo Leveling: Gaiden"));
        Check("novel entre parenteses e adaptacao",
            Relations.Adaptation, UniverseText.RelationOf("Solo Leveling (Novel)"));
        Check("novel no fim do titulo e adaptacao",
            Relations.Adaptation, UniverseText.RelationOf("Tales Of Demons And Gods Novel"));
        Check("subtitulo desconhecido nao vira sequencia",
            Relations.Extra, UniverseText.RelationOf("Solo Leveling: Ragnarok"));
        Check("subtitulo desconhecido tem confianca baixa",
            55, UniverseText.Parse("Solo Leveling: Ragnarok").RelationConfidence);

        Check("irma com dois-pontos pertence",
            true, UniverseFinder.Belongs("Solo Leveling: Ragnarok", "", "Solo Leveling"));
        Check("novel sem dois-pontos pertence",
            true, UniverseFinder.Belongs("Solo Leveling Novel", "", "Solo Leveling"));
        Check("parenteses tambem conta",
            true, UniverseFinder.Belongs("Solo Leveling (Novel)", "", "Solo Leveling"));
        Check("outra franquia nao pertence",
            false, UniverseFinder.Belongs("Berserk of Gluttony", "", "Berserk"));
        Check("nome parecido nao pertence",
            false, UniverseFinder.Belongs("One Punch Man", "", "One Piece"));
        Check("titulo alternativo tambem conta",
            true, UniverseFinder.Belongs("Upando Sozinho: Ragnarok", "Solo Leveling: Ragnarok", "Solo Leveling"));

        Check("grafo: sequel vira sequencia",
            Relations.Sequel, Relations.FromMangaDex("sequel"));
        Check("grafo: side_story vira paralela",
            Relations.Parallel, Relations.FromMangaDex("side_story"));
        Check("grafo: same_franchise vale menos que titulo",
            true, Relations.MangaDexConfidence("same_franchise") < 80);
        Check("grafo: doujinshi nao entra",
            string.Empty, Relations.FromMangaDex("doujinshi"));
    }

    // ----------------------------------------------------------------------
    // 2. Resolver: junta as provas e descarta o que nao prova nada
    // ----------------------------------------------------------------------
    private static void Resolver()
    {
        Console.WriteLine();
        Console.WriteLine("=== resolver (fonte + grafo) ===");

        var anchor = Work("mangeek", "1", "Solo Leveling");
        anchor.Authors.Add("autor-1");

        var candidatos = new List<UniverseWork>
        {
            Work("mangeek", "2", "Solo Leveling: Ragnarok"),
            Work("mangadex", "md-rag", "Solo Leveling: Ragnarok", graph: "sequel"),
            Work("mangadex", "md-arise", "Solo Leveling: Arise", graph: "side_story"),
            Work("mangeek", "3", "Solo Leveling Novel"),
            Work("mangeek", "4", "Berserk of Gluttony"),
            Work("mangeek", "5", "Berserk"),
            Work("mangalivre", "9", "Solo Leveling"),
        };
        candidatos[5].Authors.Add("autor-1"); // mesmo autor, outra obra: nao pode entrar

        var discovery = UniverseResolver.Resolve(anchor, candidatos);
        Check("principal e a obra do usuario", "mangeek:1", discovery.Main?.Key);
        Check("tres obras ligadas", 3, discovery.Links.Count);
        Check("grafo confirma sequencia",
            Relations.Sequel, Link(discovery, "mangeek:2")?.Relation);
        Check("a prova da sequencia vem do grafo",
            true, Link(discovery, "mangeek:2")?.FromGraph);
        Check("side_story vira paralela",
            Relations.Parallel, Link(discovery, "mangadex:md-arise")?.Relation);
        Check("novel vira adaptacao",
            Relations.Adaptation, Link(discovery, "mangeek:3")?.Relation);
        Check("mesmo autor sem titulo nao entra",
            null, Link(discovery, "mangeek:5")?.Relation);
        Check("falso positivo de nome nao entra",
            null, Link(discovery, "mangeek:4")?.Relation);
        Check("copia da mesma obra nao vira relacao",
            null, Link(discovery, "mangalivre:9")?.Relation);
        Check("duas fontes na descoberta", 2, discovery.Sources);
        Check("grafo marcado como usado", true, discovery.GraphUsed);

        var spin = Work("mangadex", "md-arise", "Solo Leveling: Arise", graph: "side_story");
        var raiz = Work("mangadex", "md-root", "Solo Leveling");
        var derivado = UniverseResolver.Resolve(spin, new List<UniverseWork> { raiz });
        Check("principal e a obra raiz quando a atual e derivada",
            "mangadex:md-root", derivado.Main?.Key);
        Check("a obra atual vira paralela", Relations.Parallel, derivado.AnchorRelation);
        Check("a principal aparece na lista", Relations.Main, Link(derivado, "mangadex:md-root")?.Relation);

        var semProva = UniverseResolver.Resolve(Work("mangeek", "1", "Solo Leveling"),
            new List<UniverseWork> { Work("mangeek", "4", "Berserk of Gluttony") });
        Check("sem prova o universo fica vazio", 0, semProva.Links.Count);

        var faGrafo = Work("mangadex", "md-fa", "Solo Leveling: Ragnarok", graph: "doujinshi");
        var faTitulo = Work("mangeek", "6", "Solo Leveling: Doujinshi");
        var semFa = UniverseResolver.Resolve(anchor, new List<UniverseWork> { faGrafo, faTitulo });
        Check("aresta doujinshi fica fora", null, Link(semFa, "mangadex:md-fa")?.Relation);
        Check("titulo de doujinshi fica fora", null, Link(semFa, "mangeek:6")?.Relation);

        // "King Account System (It Starts with a Kingpin Account)" e a mesma obra
        // que "It Starts with a Kingpin Account" no Manhastro: o parenteses entra
        // como alias, entao a copia nao vira uma segunda obra do universo.
        var king = Work("mangeek", "4633", "King Account System (It Starts with a Kingpin Account)");
        Check("parenteses entra nos aliases",
            true, king.AllAliases().Contains("it starts with a kingpin account"));
        var copiaKing = Work("manhastro", "18053", "It Starts with a Kingpin Account");
        var semCopia = UniverseResolver.Resolve(king, new List<UniverseWork> { copiaKing });
        Check("copia pelo titulo entre parenteses nao vira relacao", 0, semCopia.Links.Count);
    }

    // ----------------------------------------------------------------------
    // 3. Store: o universo criado de verdade
    // ----------------------------------------------------------------------
    private static void Store()
    {
        Console.WriteLine();
        Console.WriteLine("=== store (universo automatico) ===");

        var atual = new Manga { Source = "mangeek", Id = "1", Title = "Solo Leveling", Chapters = 200 };
        var links = new List<UniverseWork>
        {
            Work("mangeek", "2", "Solo Leveling: Ragnarok", graph: "sequel"),
            Work("mangadex", "md-arise", "Solo Leveling: Arise", graph: "side_story"),
            Work("mangeek", "3", "Solo Leveling Novel"),
        };
        var discovery = UniverseResolver.Resolve(UniverseWork.FromManga(atual), links);

        var universo = UniverseFinder.Join(atual, discovery);
        Check("universo criado como automatico", true, universo != null && universo.IsUniverse && universo.Auto);
        Check("universo com a obra e as tres irmas", 4, universo?.Items.Count ?? -1);
        Check("obra principal definida", "mangeek:1", universo?.MainKey);
        Check("relacao da sequencia gravada",
            Relations.Sequel, Relacao(universo, "mangeek", "2"));
        Check("relacao da paralela gravada",
            Relations.Parallel, Relacao(universo, "mangadex", "md-arise"));
        Check("relacao da adaptacao gravada",
            Relations.Adaptation, Relacao(universo, "mangeek", "3"));
        Check("ordem de lancamento preenchida",
            true, universo != null && universo.Items.All(i => i.ReleaseOrder > 0));

        var segunda = UniverseFinder.Join(atual, discovery);
        Check("segunda passada nao duplica", 4, segunda?.Items.Count ?? -1);
        Check("segunda passada mantem a principal", "mangeek:1", segunda?.MainKey);

        // O usuario corrige a relacao: a inferencia seguinte nao pode desfazer.
        LocalStore.Instance.SetItemRelation(universo.Id, "mangeek", "2", Relations.SpinOff);
        UniverseFinder.Join(atual, discovery);
        Check("correcao do usuario vence a inferencia",
            Relations.SpinOff, Relacao(universo, "mangeek", "2"));
        LocalStore.Instance.SetInferredRelation(universo.Id, "mangeek", "2", Relations.Sequel);
        Check("inferencia nao sobrescreve rotulo manual",
            Relations.SpinOff, Relacao(universo, "mangeek", "2"));

        var manual = LocalStore.Instance.CreateCollection("Solo Leveling", true, string.Empty, string.Empty);
        var quarta = UniverseFinder.Join(atual, discovery);
        Check("universo automatico tem precedencia sobre o manual", true, quarta != null && quarta.Auto);
        Check("universo manual do usuario fica intocado", 0, manual.Items.Count);
    }

    // ----------------------------------------------------------------------
    // 4. MangaDex viva
    // ----------------------------------------------------------------------
    private static async Task Live()
    {
        Console.WriteLine();
        Console.WriteLine("=== MangaDex viva ===");

        var seed = await WithTimeout(MangaDexGraph.FindSeedAsync("Solo Leveling", false), 60000).ConfigureAwait(false);
        Check("semente de Solo Leveling encontrada", true, seed != null && seed.MDId.Length > 0);
        if (seed == null) return;
        Console.WriteLine("  semente: " + seed.Title + "  [" + seed.MDId + "]");

        var related = await WithTimeout(MangaDexGraph.ExploreAsync(seed.MDId, false, 40, "solo leveling"), 90000)
            .ConfigureAwait(false);
        related ??= new List<UniverseWork>();
        Console.WriteLine("  obras ligadas: " + related.Count);
        foreach (var work in related.Take(12))
            Console.WriteLine("      " + work.GraphRelation.PadRight(16) + work.Title);

        Check("grafo devolve pelo menos tres obras", true, related.Count >= 3);
        Check("grafo tipa continuidade",
            true, related.Any(w => w.GraphRelation == "sequel" || w.GraphRelation == "prequel" || w.GraphRelation == "side_story"));

        var anchor = UniverseWork.FromManga(new Manga { Source = "mangeek", Id = "2160", Title = "Solo Leveling" });
        var discovery = UniverseResolver.Resolve(anchor, related);
        Check("universo vivo com pelo menos tres obras", true, discovery.Links.Count >= 3);
        Check("Ragnarok classificado como sequencia",
            Relations.Sequel, discovery.Links.FirstOrDefault(l =>
                l.Work.Title.IndexOf("Ragnarok", StringComparison.OrdinalIgnoreCase) >= 0)?.Relation);

        // Falso positivo vivo: "Berserk of Gluttony" nao pode arrastar "Berserk".
        var gluttony = await WithTimeout(MangaDexGraph.FindSeedAsync("Berserk of Gluttony", false), 60000)
            .ConfigureAwait(false);
        if (gluttony != null)
        {
            var vizinhos = await WithTimeout(
                MangaDexGraph.ExploreAsync(gluttony.MDId, false, 40, "berserk of gluttony"), 90000)
                .ConfigureAwait(false) ?? new List<UniverseWork>();
            Check("Berserk nao entra no universo de Berserk of Gluttony",
                false, vizinhos.Any(w => UniverseText.Fold(w.Title) == "berserk"));
        }

        var tower = await WithTimeout(MangaDexGraph.FindSeedAsync("Tower of God", false), 60000).ConfigureAwait(false);
        Check("semente de Tower of God encontrada", true, tower != null && tower.MDId.Length > 0);
        if (tower != null)
        {
            var torre = await WithTimeout(
                MangaDexGraph.ExploreAsync(tower.MDId, false, 40, "tower of god"), 90000)
                .ConfigureAwait(false) ?? new List<UniverseWork>();
            Console.WriteLine("  Tower of God: " + torre.Count + " obras ligadas");
            Check("Tower of God tem universo proprio", true, torre.Count >= 2);
        }

        // Descoberta completa pela mesma porta da pagina da obra: a lista de
        // fontes consultadas tem de dizer onde o app olhou.
        var fonte = SourceRegistry.Instance.Get("mangeek");
        var viva = await WithTimeout(UniverseFinder.DiscoverAsync(fonte,
            new Manga { Source = "mangeek", Id = "278", Title = "Solo Leveling" }, false), 120000)
            .ConfigureAwait(false);
        Check("descoberta viva acha o universo de Solo Leveling",
            true, viva != null && viva.Links.Count >= 3);
        Check("descoberta viva consulta a MangaDex",
            true, viva != null && viva.Checked.Contains("MangaDex"));
        Check("descoberta viva consulta a fonte da obra",
            true, viva != null && viva.Checked.Contains("Mangeek"));
    }

    // ----------------------------------------------------------------------
    // Helpers
    // ----------------------------------------------------------------------
    private static UniverseWork Work(string source, string id, string title, string graph = null)
    {
        var work = new UniverseWork
        {
            Source = source,
            Id = id,
            Title = title,
            Origin = source.StartsWith("mangadex", StringComparison.OrdinalIgnoreCase) ? "mangadex" : "fonte",
            GraphRelation = graph ?? string.Empty,
        };
        work.AllAliases();
        return work;
    }

    private static UniverseLink Link(UniverseDiscovery discovery, string key) =>
        discovery.Links.FirstOrDefault(l => string.Equals(l.Work.Key, key, StringComparison.OrdinalIgnoreCase));

    private static string Relacao(Collection collection, string source, string id)
    {
        var item = collection?.Items.FirstOrDefault(i =>
            string.Equals(i.Source, source, StringComparison.OrdinalIgnoreCase) && i.Id == id);
        return item?.Relation ?? string.Empty;
    }

    private static void Check(string label, object expected, object actual)
    {
        var ok = Equals(expected, actual);
        if (ok) _pass++; else _fail++;
        Console.WriteLine((ok ? "  ok    " : "  FALHA ") + label +
                          (ok ? string.Empty : "  (esperado '" + expected + "', veio '" + actual + "')"));
    }

    private static async Task<T> WithTimeout<T>(Task<T> task, int ms) where T : class
    {
        var done = await Task.WhenAny(task, Task.Delay(ms)).ConfigureAwait(false);
        if (done != task) return null;
        return await task.ConfigureAwait(false);
    }
}
