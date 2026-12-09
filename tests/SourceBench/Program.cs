using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using SoloMangasNative;
using SoloMangas.Shared;

/// <summary>
/// Mede cada fonte com o adaptador real: catálogo, ficha, capítulos e páginas.
/// O objetivo é decidir com número onde o app perde tempo.
///
/// Uso:
///   dotnet run --project tests\SourceBench\SourceBench.csproj -c Release
///   dotnet run --project tests\SourceBench\SourceBench.csproj -c Release -- --completo
///
/// Sem argumentos mede só o primeiro passo (o que a home paga). Com --completo
/// segue até as páginas do primeiro capítulo.
/// </summary>
internal static class Program
{
    private const int LimitePorPasso = 40000;

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var completo = args != null && args.Contains("--completo", StringComparer.OrdinalIgnoreCase);

        // A variante +18 do MangaDex nao entra na bateria padrao porque e o
        // mesmo adaptador (e apareceria duplicada na media). Com --adulto ela
        // entra, para medir o escopo adulto sem medir a mesma coisa duas vezes.
        var adulto = args != null && args.Contains("--adulto", StringComparer.OrdinalIgnoreCase);
        var filtro = args?.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));

        var fontes = new List<ISource>
        {
            new MangeekSource(new MangeekApi(SessionStore.Instance)),
            new BetterMangaSource(),
            new ManhastroSource(new ManhastroApi()),
            new MangaDexSource(),
            new MangaFlixSource(),
            new MangaLivreSource(),
            new GoMangasSource(),
            new RebMangaSource(),
            new HanamiSource(),
            new HQBrasaSource(),
            new MelhorHentaiSource(),
            new TiaManhwaSource(),
            new HQDesejoSource(),
        };

        if (adulto) fontes.Add(new MangaDexSource("mangadex18", "MangaDex +18", true));

        Console.WriteLine("passos medidos: catálogo" + (completo ? " -> ficha -> capítulos -> páginas" : ""));
        Console.WriteLine("limite por passo: " + (LimitePorPasso / 1000) + " s");
        if (adulto) Console.WriteLine("inclui: variante +18 do MangaDex");
        if (!string.IsNullOrWhiteSpace(filtro)) Console.WriteLine("filtro: " + filtro);
        Console.WriteLine();
        Console.WriteLine("  fonte          catálogo   ficha   caps   páginas   resultado");
        Console.WriteLine("  ---------------------------------------------------------------------------------");

        var linhas = new List<(string Nome, long Catalogo, long Ficha, long Caps, long Paginas, string Nota)>();

        foreach (var fonte in fontes)
        {
            if (!string.IsNullOrWhiteSpace(filtro) &&
                fonte.Name.IndexOf(filtro, StringComparison.OrdinalIgnoreCase) < 0 &&
                fonte.Key.IndexOf(filtro, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            long tCat = 0, tFicha = 0, tCaps = 0, tPag = 0;
            var nota = string.Empty;

            var (ok, ms, detalhe) = await Medir(() => fonte.CatalogAsync(new SourceQuery
            {
                Page = 1,
                Limit = 28,
                // Fonte exclusivamente +18 só devolve algo com Adult ligado: sem
                // isso o adaptador busca a lista adulta e descarta tudo na saída.
                Adult = fonte.AdultOnly,
            }));
            tCat = ms;
            if (!ok)
            {
                nota = "catálogo falhou: " + Resumo(detalhe);
                linhas.Add((fonte.Name, tCat, 0, 0, 0, nota));
                Imprimir(fonte.Name, tCat, 0, 0, 0, nota);
                continue;
            }

            var catalogo = (CatalogResult)detalhe;
            nota = catalogo.Items.Count + " obras";

            if (completo && catalogo.Items.Count > 0)
            {
                var obra = catalogo.Items[0];
                var (okF, msF, detF) = await Medir(() => fonte.MangaAsync(obra.Id, obra.Adult));
                tFicha = msF;
                if (!okF) nota += " | ficha falhou";

                var (okC, msC, detC) = await Medir(() => fonte.ChaptersAsync(obra.Id));
                tCaps = msC;
                if (!okC)
                {
                    nota += " | capítulos falharam: " + Resumo(detC);
                }
                else
                {
                    var caps = (List<Chapter>)detC;
                    nota += " | " + caps.Count + " caps";
                    if (caps.Count > 0)
                    {
                        var (okP, msP, detP) = await Medir(() => fonte.PagesAsync(caps[0].Id, obra.Adult));
                        tPag = msP;
                        if (okP)
                        {
                            var set = (PageSet)detP;
                            nota += " | " + (set.Images.Count > 0 ? set.Images.Count + " páginas" : "texto");
                        }
                        else
                        {
                            nota += " | páginas falharam: " + Resumo(detP);
                        }
                    }
                }
            }

            linhas.Add((fonte.Name, tCat, tFicha, tCaps, tPag, nota));
            Imprimir(fonte.Name, tCat, tFicha, tCaps, tPag, nota);
        }

        Console.WriteLine();
        Console.WriteLine("  ordem do catálogo (mais lento primeiro):");
        foreach (var l in linhas.OrderByDescending(x => x.Catalogo))
            Console.WriteLine("    " + l.Nome.PadRight(16) + l.Catalogo.ToString().PadLeft(6) + " ms");

        var tempos = linhas.Where(l => l.Catalogo > 0).Select(l => l.Catalogo).OrderBy(x => x).ToList();
        if (tempos.Count > 0)
        {
            var mediana = tempos[tempos.Count / 2];
            var media = (long)tempos.Average();
            Console.WriteLine();
            Console.WriteLine("  catálogo: mediana " + mediana + " ms | média " + media + " ms | " +
                              "acima de 3 s: " + tempos.Count(t => t > 3000) + " de " + tempos.Count);
        }

        return 0;
    }

    private static void Imprimir(string nome, long cat, long ficha, long caps, long pag, string nota)
    {
        string C(long v) => v <= 0 ? "   -" : v.ToString(CultureInfo.InvariantCulture).PadLeft(5);
        Console.WriteLine("  " + nome.PadRight(14) + C(cat) + " ms" + C(ficha) + "   " + C(caps) + "   " + C(pag) + "      " + nota);
    }

    private static string Resumo(object erro)
    {
        var texto = erro == null ? "?" : Convert.ToString(erro, CultureInfo.InvariantCulture);
        texto = (texto ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
        return texto.Length <= 60 ? texto : texto.Substring(0, 57) + "...";
    }

    /// <summary>Roda uma chamada com limite de tempo. Devolve (ok, ms, resultado ou exceção).</summary>
    private static async Task<(bool Ok, long Ms, object Detalhe)> Medir<T>(Func<Task<T>> acao)
    {
        var relogio = Stopwatch.StartNew();
        var tarefa = acao();
        var vencedora = await Task.WhenAny(tarefa, Task.Delay(LimitePorPasso));
        relogio.Stop();

        if (vencedora != tarefa)
            return (false, relogio.ElapsedMilliseconds, "passou de " + (LimitePorPasso / 1000) + " s");

        try
        {
            var valor = await tarefa;
            return (true, relogio.ElapsedMilliseconds, valor);
        }
        catch (Exception e)
        {
            return (false, relogio.ElapsedMilliseconds, e.GetType().Name + ": " + e.Message);
        }
    }
}
