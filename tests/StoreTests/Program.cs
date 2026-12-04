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

    private static void Check(string name, bool ok, string detail = null)
    {
        Console.WriteLine((ok ? "PASS  " : "FALHA ") + name +
                          (string.IsNullOrEmpty(detail) ? string.Empty : "  (" + detail + ")"));
        if (!ok) _failures++;
    }
}
