using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SoloMangasNative;

/// <summary>
/// Prova o UniverseFinder em dois niveis:
///   1. as regras de titulo, sem rede — raiz, acento, falso positivo;
///   2. a descoberta em fontes vivas — a mesma busca que a pagina da obra dispara.
///
/// Sai com codigo 1 quando uma regra falha ou quando menos de duas fontes
/// vivas devolvem obras da mesma franquia.
/// </summary>
internal static class Program
{
    private const string Alvo = "Solo Leveling";
    private const string AlvoKey = "solo leveling";

    private static int _pass;
    private static int _fail;

    private static async Task<int> Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        // Store isolado: o teste cria universos de verdade, mas fora da pasta do usuario.
        var dados = Path.Combine(Path.GetTempPath(), "solo-universe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dados);
        Environment.SetEnvironmentVariable("SOLO_DATA_DIR", dados);
        LocalStore.Instance.Load();

        Console.WriteLine("=== regras de titulo (sem rede) ===");
        Check("raiz com dois-pontos e parenteses",
            "Solo Leveling", UniverseFinder.RootTitle("Solo Leveling: Ragnarok (Novel)"));
        Check("raiz com hifen",
            "The Beginning After The End", UniverseFinder.RootTitle("The Beginning After The End - Novel"));
        Check("raiz sem separador, com Novel no fim",
            "Solo Leveling", UniverseFinder.RootTitle("Solo Leveling Novel"));
        Check("raiz preserva o titulo sem subtitulo",
            "Tales Of Demons and Gods", UniverseFinder.RootTitle("Tales Of Demons and Gods"));
        Check("fold ignora acento e caixa",
            UniverseFinder.Fold("Café com Leite"), UniverseFinder.Fold("cafe COM leite"));

        Check("irma com dois-pontos pertence",
            true, UniverseFinder.Belongs("Solo Leveling: Ragnarok", "", Alvo));
        Check("novel sem dois-pontos pertence",
            true, UniverseFinder.Belongs("Solo Leveling Novel", "", Alvo));
        Check("novel com parenteses pertence",
            true, UniverseFinder.Belongs("Solo Leveling (Novel)", "", Alvo));
        Check("outra franquia nao pertence",
            false, UniverseFinder.Belongs("Berserk of Gluttony", "", "Berserk"));
        Check("titulo sem relacao nao pertence",
            false, UniverseFinder.Belongs("One Punch Man", "", "One Piece"));
        Check("titulo alternativo tambem conta",
            true, UniverseFinder.Belongs("Upando Sozinho: Ragnarok", "Solo Leveling: Ragnarok", Alvo));

        Console.WriteLine();
        Console.WriteLine("=== descoberta em fontes vivas ===");

        var fontes = new[] { "mangeek", "bettermanga", "mangalivre", "tiamanhwa", "gomangas", "manhastro", "mangadex" };
        var comIrma = 0;

        foreach (var key in fontes)
        {
            ISource source;
            try { source = SourceRegistry.Instance.Get(key); }
            catch { Console.WriteLine("  " + key.PadRight(12) + " fora do registro"); continue; }

            try
            {
                var busca = await WithTimeout(
                    source.CatalogAsync(new SourceQuery { Q = Alvo, Page = 1, Limit = 12 }), 25000);
                if (busca == null)
                {
                    Console.WriteLine("  " + key.PadRight(12) + " busca expirou");
                    continue;
                }

                var alvo = busca.Items.FirstOrDefault(m =>
                    UniverseFinder.Fold(UniverseFinder.RootTitle(m.Title)) == AlvoKey);
                if (alvo == null)
                {
                    Console.WriteLine("  " + key.PadRight(12) + " busca sem a obra base (" +
                                      busca.Items.Count + " itens)");
                    continue;
                }

                var irmas = await WithTimeout(UniverseFinder.DiscoverAsync(source, alvo, false), 30000);
                if (irmas == null)
                {
                    Console.WriteLine("  " + key.PadRight(12) + " descoberta expirou");
                    continue;
                }

                if (irmas.Count > 0) comIrma++;
                Console.WriteLine("  " + key.PadRight(12) + " base: " + alvo.Title +
                                  "  ->  " + (irmas.Count == 0 ? "nenhuma irma" : irmas.Count + " irma(s)"));
                foreach (var m in irmas)
                    Console.WriteLine("      " + m.Title + "  [" + m.Source + ":" + m.Id + "]");
            }
            catch (Exception ex)
            {
                Console.WriteLine("  " + key.PadRight(12) + " falhou: " + ex.Message);
            }
        }

        Check("pelo menos duas fontes vivas acharam a franquia", true, comIrma >= 2);

        Console.WriteLine();
        Console.WriteLine("=== juntar no universo (store isolado) ===");
        var atual = new Manga { Source = "mangeek", Id = "2160", Title = "Solo Leveling", Chapters = 200 };
        var irmaos = new List<Manga>
        {
            new Manga { Source = "mangeek", Id = "1691782093", Title = "Solo Leveling: Ragnarok", Chapters = 88 },
            new Manga { Source = "mangeek", Id = "1687616792", Title = "Solo Leveling: Ragnarok (Novel)", Chapters = 120 },
        };

        var universo = UniverseFinder.Join(atual, irmaos);
        Check("universo criado como automatico", true, universo != null && universo.IsUniverse && universo.Auto);
        Check("universo com a obra e as duas irmas", 3, universo?.Items.Count ?? -1);
        Check("obra principal definida", "mangeek:2160", universo?.MainKey);

        var segunda = UniverseFinder.Join(atual, irmaos);
        Check("segunda passada nao duplica", 3, segunda?.Items.Count ?? -1);

        var irmaNova = new Manga { Source = "mangeek", Id = "999", Title = "Solo Leveling: Nova", Chapters = 10 };
        var terceira = UniverseFinder.Join(atual, new List<Manga> { irmaos[0], irmaNova });
        Check("irma nova entra sem duplicar as antigas", 4, terceira?.Items.Count ?? -1);

        var manual = LocalStore.Instance.CreateCollection("Solo Leveling", true, string.Empty, string.Empty);
        var quarta = UniverseFinder.Join(atual, irmaos);
        Check("universo automatico tem precedencia sobre o manual", true, quarta != null && quarta.Auto);
        Check("universo manual do usuario fica intocado", 0, manual.Items.Count);

        Console.WriteLine();
        Console.WriteLine(_fail == 0
            ? "OK: " + _pass + " verificacoes passaram."
            : "FALHOU: " + _fail + " de " + (_pass + _fail) + " verificacoes.");
        try { Directory.Delete(dados, true); } catch { }
        return _fail == 0 ? 0 : 1;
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
