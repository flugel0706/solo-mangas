using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SoloMangasNative;

/// <summary>
/// Exercita o estado local: colecoes, contagem de capitulos novos, recalibragem
/// quando a fonte troca os ids, persistencia e importacao de backup.
/// Sai com codigo 1 quando algum teste falha.
/// </summary>
internal static class Program
{
    private static int _failures;

    private static int Main()
    {
        var dir = Path.Combine(Path.GetTempPath(), "solo-store-tests-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("SOLO_DATA_DIR", dir);

        try
        {
            Console.WriteLine("store: " + LocalStore.Instance.DataDir);
            Console.WriteLine();

            TestCollections();
            TestNovelty();
            TestRecalibration();
            TestPersistence();
            TestBackupImport();
            TestUniverses();
        }
        catch (Exception ex)
        {
            Console.WriteLine("EXCECAO: " + ex);
            _failures++;
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }

        Console.WriteLine();
        Console.WriteLine(_failures == 0
            ? "TODOS OS TESTES PASSARAM"
            : _failures + " TESTE(S) FALHARAM");
        return _failures == 0 ? 0 : 1;
    }

    private static void TestCollections()
    {
        Console.WriteLine("== colecoes ==");
        var store = LocalStore.Instance;

        var created = store.CreateCollection("  Favoritas   do   ano  ");
        Check("nome com espacos e normalizado", created.Name == "Favoritas do ano", created.Name);
        Check("colecao aparece na lista", store.Collections.Count == 1);

        var manga = new Manga { Source = "teste", Id = "obra1", Title = "Obra 1", Cover = "https://x/y.jpg" };
        Check("adicionar a colecao", store.ToggleInCollection(created.Id, manga));
        Check("obra marcada na colecao", store.IsInCollection(created.Id, "teste", "obra1"));
        Check("CollectionsOf encontra a colecao", store.CollectionsOf("teste", "obra1").Count == 1);

        Check("segundo toque remove", store.ToggleInCollection(created.Id, manga) == false);
        Check("obra fora da colecao", store.IsInCollection(created.Id, "teste", "obra1") == false);

        // Deixa uma obra dentro para os testes seguintes.
        store.ToggleInCollection(created.Id, manga);
        store.RenameCollection(created.Id, "Lidas em 2026");
        Check("renomear", store.GetCollection(created.Id).Name == "Lidas em 2026");
        Console.WriteLine();
    }

    private static void TestNovelty()
    {
        Console.WriteLine("== capitulos novos ==");
        var store = LocalStore.Instance;

        var manga = new Manga { Source = "teste", Id = "obra1", Title = "Obra 1" };
        store.ToggleFavorite(manga);
        Check("favorito criado", store.GetFavorite("teste", "obra1") != null);

        var chapters = new List<Chapter>
        {
            new Chapter { Id = "c1", Number = 1, Title = "Capitulo 1" },
            new Chapter { Id = "c2", Number = 2, Title = "Capitulo 2" },
        };

        store.SetFavoriteScan("teste", "obra1", chapters, null);
        var fav = store.GetFavorite("teste", "obra1");
        Check("primeira varredura nao alarma", fav.NewChapters == 0, "novos=" + fav.NewChapters);
        Check("linha de base no capitulo mais novo", fav.KnownChapterId == "c2", fav.KnownChapterId);

        chapters.Add(new Chapter { Id = "c3", Number = 3, Title = "Capitulo 3" });
        store.SetFavoriteScan("teste", "obra1", chapters, null);
        fav = store.GetFavorite("teste", "obra1");
        Check("um capitulo novo contado", fav.NewChapters == 1, "novos=" + fav.NewChapters);
        Check("UnseenCount acompanha", store.UnseenCount == 1, "total=" + store.UnseenCount);

        store.MarkFavoriteSeen("teste", "obra1", chapters);
        fav = store.GetFavorite("teste", "obra1");
        Check("abrir a obra zera a novidade", fav.NewChapters == 0);
        Check("UnseenCount volta a zero", store.UnseenCount == 0);

        // A fonte devolve a lista do mais novo para o mais antigo.
        var reversed = new List<Chapter>(chapters);
        reversed.Reverse();
        store.SetFavoriteScan("teste", "obra1", reversed, null);
        Check("ordem invertida nao cria falso positivo",
            store.GetFavorite("teste", "obra1").NewChapters == 0);

        store.SetFavoriteScan("teste", "obra1", null, "tempo esgotado");
        Check("falha de rede guarda o motivo",
            store.GetFavorite("teste", "obra1").ScanError == "tempo esgotado");
        Console.WriteLine();
    }

    private static void TestRecalibration()
    {
        Console.WriteLine("== recalibragem ==");
        var store = LocalStore.Instance;

        var renamed = new List<Chapter>
        {
            new Chapter { Id = "x1", Number = 1, Title = "Capitulo 1" },
            new Chapter { Id = "x2", Number = 2, Title = "Capitulo 2" },
        };
        store.SetFavoriteScan("teste", "obra1", renamed, null);
        var fav = store.GetFavorite("teste", "obra1");
        Check("ids desconhecidos nao viram 99 novidades", fav.NewChapters == 0, "novos=" + fav.NewChapters);
        Check("nova linha de base gravada", fav.KnownChapterId == "x2", fav.KnownChapterId);
        Console.WriteLine();
    }

    private static void TestPersistence()
    {
        Console.WriteLine("== persistencia ==");
        var store = LocalStore.Instance;
        store.Save();
        store.Load();

        Check("colecao sobreviveu", store.Collections.Count == 1, "total=" + store.Collections.Count);
        var collection = store.Collections.FirstOrDefault();
        Check("item da colecao sobreviveu", collection != null && collection.Items.Count == 1,
            "itens=" + (collection?.Items.Count ?? -1));
        Check("favorito sobreviveu", store.GetFavorite("teste", "obra1") != null);
        Check("linha de base sobreviveu",
            store.GetFavorite("teste", "obra1").KnownChapterId == "x2");
        Console.WriteLine();
    }

    private static void TestBackupImport()
    {
        Console.WriteLine("== importacao de backup ==");
        var store = LocalStore.Instance;
        var backup = Path.Combine(store.DataDir, "backup.json");

        const string json = @"{
  ""Collections"": [
    {
      ""Name"": ""Lidas em 2026"",
      ""Items"": [
        { ""Source"": ""teste"", ""Id"": ""obra1"", ""Title"": ""Obra 1"" },
        { ""Source"": ""teste"", ""Id"": ""obra2"", ""Title"": ""Obra 2"" }
      ]
    },
    {
      ""Name"": ""Quero ler"",
      ""Items"": [
        { ""Source"": ""teste"", ""Id"": ""obra3"", ""Title"": ""Obra 3"" }
      ]
    }
  ]
}";
        File.WriteAllText(backup, json);

        var first = store.ImportBackup(backup);
        Check("dois itens importados", first.Collections == 2, "itens=" + first.Collections);
        Check("colecao nova criada", store.Collections.Count == 2, "total=" + store.Collections.Count);
        Check("mescla por nome nao duplica a existente",
            store.Collections.Count(c => c.Name == "Lidas em 2026") == 1);
        Check("obra entrou na colecao existente",
            store.Collections.First(c => c.Name == "Lidas em 2026").Items.Count == 2);

        var second = store.ImportBackup(backup);
        Check("segunda importacao nao duplica nada", second.Collections == 0, "itens=" + second.Collections);
        Check("total de colecoes continua 2", store.Collections.Count == 2);
        Console.WriteLine();
    }

    private static void TestUniverses()
    {
        Console.WriteLine("== universos ==");
        var store = LocalStore.Instance;

        var universe = store.CreateCollection(
            "  Franquia X  ", true, "  Uma franquia de teste.  ", "https://exemplo/banner.jpg");
        Check("nome do universo normalizado", universe.Name == "Franquia X", universe.Name);
        Check("descricao gravada", universe.Description == "Uma franquia de teste.", universe.Description);
        Check("banner gravado", universe.Banner == "https://exemplo/banner.jpg");
        Check("tipo universo", universe.IsUniverse);

        var a = new Manga { Source = "teste", Id = "a", Title = "Obra A" };
        var b = new Manga { Source = "teste", Id = "b", Title = "Obra B" };
        var c = new Manga { Source = "teste", Id = "c", Title = "Obra C" };
        store.ToggleInCollection(universe.Id, a);
        store.ToggleInCollection(universe.Id, b);
        store.ToggleInCollection(universe.Id, c);

        var items = store.GetCollection(universe.Id).Items;
        Check("tres obras no universo", items.Count == 3, "itens=" + items.Count);
        Check("obras entram no fim das quatro ordens",
            items.All(i => i.ReleaseOrder > 0 && i.ChronoOrder > 0 && i.ReadingOrder > 0 && i.CustomOrder > 0));
        Check("posicoes 1..3 sem repetir",
            items.Select(i => i.ReleaseOrder).OrderBy(n => n).SequenceEqual(new[] { 1, 2, 3 }));

        store.SetItemRelation(universe.Id, "teste", "a", Relations.Main);
        Check("relacao principal define a obra principal",
            store.GetCollection(universe.Id).MainKey == "teste:a",
            store.GetCollection(universe.Id).MainKey);

        store.SetItemRelation(universe.Id, "teste", "b", Relations.Sequel);
        store.SetItemRelation(universe.Id, "teste", "c", Relations.Prequel);
        Check("relacoes gravadas",
            store.GetCollection(universe.Id).Items.Count(i => i.Relation.Length > 0) == 3);

        store.SetItemRelation(universe.Id, "teste", "a", Relations.Sequel);
        Check("trocar a relacao limpa a principal", store.GetCollection(universe.Id).MainKey.Length == 0);

        store.SetMainWork(universe.Id, "teste", "a");
        Check("SetMainWork define", store.GetCollection(universe.Id).MainKey == "teste:a");
        store.SetMainWork(universe.Id, "teste", "a");
        Check("SetMainWork alterna", store.GetCollection(universe.Id).MainKey.Length == 0);
        store.SetMainWork(universe.Id, "teste", "a");

        // Lancamento e cronologica em ordens diferentes de proposito.
        store.SetItemOrders(universe.Id, "teste", "a", 3, 1, 2, 3);
        store.SetItemOrders(universe.Id, "teste", "b", 1, 3, 1, 1);
        store.SetItemOrders(universe.Id, "teste", "c", 2, 2, 3, 2);

        string Order(string order) => string.Join(",",
            UniverseOrder.Sort(store.GetCollection(universe.Id), order).Select(i => i.Id));

        Check("ordem de lancamento", Order(UniverseOrder.Release) == "b,c,a", Order(UniverseOrder.Release));
        Check("ordem cronologica difere da de lancamento",
            Order(UniverseOrder.Chrono) == "a,c,b", Order(UniverseOrder.Chrono));
        Check("ordem recomendada", Order(UniverseOrder.Reading) == "b,a,c", Order(UniverseOrder.Reading));
        Check("ordem personalizada", Order(UniverseOrder.Custom) == "b,c,a", Order(UniverseOrder.Custom));

        Check("mover para cima na cronologica",
            store.MoveItem(universe.Id, "teste", "b", UniverseOrder.Chrono, -1));
        Check("cronologica renumerada",
            Order(UniverseOrder.Chrono) == "a,b,c", Order(UniverseOrder.Chrono));
        Check("lancamento nao mudou ao mover a cronologica",
            Order(UniverseOrder.Release) == "b,c,a", Order(UniverseOrder.Release));
        Check("mover alem do topo nao faz nada",
            store.MoveItem(universe.Id, "teste", "a", UniverseOrder.Chrono, -1) == false);

        store.SetCollectionOrder(universe.Id, UniverseOrder.Chrono);
        Check("ordem ativa gravada", store.GetCollection(universe.Id).Order == UniverseOrder.Chrono);

        store.Save();
        store.Load();
        var reloaded = store.Collections.FirstOrDefault(x => x.Name == "Franquia X");
        Check("universo sobreviveu ao reload", reloaded != null && reloaded.IsUniverse);
        Check("descricao sobreviveu", reloaded != null && reloaded.Description == "Uma franquia de teste.");
        Check("ordem ativa sobreviveu", reloaded != null && reloaded.Order == UniverseOrder.Chrono);
        Check("principal sobreviveu", reloaded != null && reloaded.MainKey == "teste:a", reloaded?.MainKey);
        Check("relacoes sobreviveram",
            reloaded != null && reloaded.Items.Count(i => i.Relation.Length > 0) == 3);

        // -------- backup com campos de universo --------
        var backup = Path.Combine(store.DataDir, "universo.json");
        File.WriteAllText(backup, @"{
  ""Collections"": [
    {
      ""Name"": ""Importado"",
      ""IsUniverse"": true,
      ""Description"": ""Veio do backup"",
      ""Banner"": ""https://exemplo/importado.jpg"",
      ""Order"": ""chrono"",
      ""MainKey"": ""teste:x1"",
      ""Items"": [
        {
          ""Source"": ""teste"", ""Id"": ""x1"", ""Title"": ""X1"",
          ""Relation"": ""principal"",
          ""ReleaseOrder"": 2, ""ChronoOrder"": 1, ""ReadingOrder"": 1, ""CustomOrder"": 1,
          ""Note"": ""ler por ultimo""
        }
      ]
    }
  ]
}");
        store.ImportBackup(backup);
        var imported = store.Collections.FirstOrDefault(x => x.Name == "Importado");
        Check("universo importado", imported != null && imported.IsUniverse);
        Check("descricao importada", imported != null && imported.Description == "Veio do backup");
        Check("ordem importada", imported != null && imported.Order == UniverseOrder.Chrono);
        Check("principal importada", imported != null && imported.MainKey == "teste:x1", imported?.MainKey);
        Check("relacao importada", imported != null && imported.Items[0].Relation == Relations.Main);
        Check("posicoes importadas", imported != null && imported.Items[0].ChronoOrder == 1);
        Check("nota importada", imported != null && imported.Items[0].Note == "ler por ultimo");

        // -------- store antigo, sem os campos novos --------
        File.WriteAllText(Path.Combine(store.DataDir, "store.json"), @"{
  ""Settings"": { ""Theme"": ""marinho"" },
  ""Collections"": [
    { ""Name"": ""Antiga"", ""Items"": [ { ""Source"": ""teste"", ""Id"": ""obra1"", ""Title"": ""Obra 1"" } ] }
  ],
  ""Favorites"": [], ""History"": [], ""Searches"": [], ""Read"": [], ""Positions"": {}
}");
        store.Load();
        var old = store.Collections.FirstOrDefault(x => x.Name == "Antiga");
        Check("store antigo carrega", old != null);
        Check("lista antiga nao vira universo", old != null && old.IsUniverse == false);
        Check("ordem padrao no store antigo", old != null && old.Order == UniverseOrder.Release);
        Check("relacao vazia no store antigo", old != null && old.Items[0].Relation.Length == 0);
        Console.WriteLine();
    }

    private static void Check(string name, bool ok, string detail = null)
    {
        Console.WriteLine((ok ? "PASS  " : "FALHA ") + name +
                          (string.IsNullOrEmpty(detail) ? string.Empty : "  (" + detail + ")"));
        if (!ok) _failures++;
    }
}
