using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using SoloMangas.Shared;
using SoloMangasNative;

/// <summary>
/// Exercita o adaptador Better Mangá contra o site real: catálogo, busca,
/// filtro por formato, ficha, capítulos e páginas. Também confere as duas
/// regras que o adaptador promete cumprir —
///
///   1. obra com classificação 18+ não entra na lista com o modo adulto
///      desligado;
///   2. capítulo sem páginas devolve o aviso do site, não uma tela vazia.
///
/// Sai com código 1 quando algum passo falha. Uso:
///   dotnet run --project tests\SourceLive\SourceLive.csproj -c Release
/// </summary>
internal static class Program
{
    private static int _falhas;
    private static int _passos;

    private static async Task<int> Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var fonte = new BetterMangaSource();

        Console.WriteLine("fonte: " + fonte.Key + " / " + fonte.Name);
        Console.WriteLine();

        // 1. catálogo sem busca, sem adulto
        await Passo("catálogo página 1", async () =>
        {
            var r = await fonte.CatalogAsync(new SourceQuery { Page = 1, Limit = 24 });
            Exigir(r.Items.Count > 0, "catálogo veio vazio");
            Exigir(r.Total > 500, "total inesperado: " + r.Total);
            Exigir(r.HasMore, "a página 1 deveria ter próxima");
            Exigir(r.Items.All(m => m.Source == "bettermanga"), "item com fonte errada");
            Exigir(r.Items.All(m => !string.IsNullOrWhiteSpace(m.Title)), "item sem título");
            Exigir(r.Items.All(m => !string.IsNullOrWhiteSpace(m.Cover)), "item sem capa");
            Exigir(r.Items.All(m => !m.Adult), "obra +18 entrou com o modo adulto desligado");
            return r.Items.Count + " itens, total " + r.Total;
        });

        // 2. busca
        await Passo("busca 'solo'", async () =>
        {
            var r = await fonte.CatalogAsync(new SourceQuery { Page = 1, Limit = 20, Q = "solo" });
            Exigir(r.Items.Count > 0, "busca não devolveu nada");
            Exigir(r.Items.Any(m => TitleTools.Fold(m.Title).Contains("solo")),
                "nenhum título contém 'solo': " + string.Join(", ", r.Items.Take(4).Select(m => m.Title)));
            return r.Items.Count + " resultados; primeiro: " + r.Items[0].Title;
        });

        // 3. filtro por formato
        await Passo("filtro formato=Shoujo", async () =>
        {
            var r = await fonte.CatalogAsync(new SourceQuery { Page = 1, Limit = 20, Genre = "Shoujo" });
            Exigir(r.Items.Count > 0, "filtro não devolveu nada");
            return r.Items.Count + " itens, total " + r.Total;
        });

        // 4. ficha + capítulos
        Manga obra = null;
        await Passo("ficha e capítulos", async () =>
        {
            var r = await fonte.CatalogAsync(new SourceQuery { Page = 1, Limit = 1 });
            obra = r.Items[0];
            var ficha = await fonte.MangaAsync(obra.Id, false);
            Exigir(ficha != null && ficha.Id == obra.Id, "ficha com id diferente");
            Exigir(!string.IsNullOrWhiteSpace(ficha.Description), "ficha sem sinopse");
            Exigir(ficha.Url.StartsWith("https://bettermanga.net/obra/", StringComparison.Ordinal),
                "url do site errada: " + ficha.Url);

            var caps = await fonte.ChaptersAsync(obra.Id);
            Exigir(caps.Count > 0, "nenhum capítulo");
            Exigir(caps.All(c => !string.IsNullOrWhiteSpace(c.Id)), "capítulo sem id");
            Exigir(caps.All(c => c.Number > 0), "capítulo sem número");
            Exigir(caps.All(c => c.Date.Length == 10), "data fora de dd/MM/yyyy: " + caps[0].Date);
            return ficha.Title + " | " + caps.Count + " capítulos | " + caps[0].Title + " em " + caps[0].Date;
        });

        // 5. páginas do primeiro capítulo
        await Passo("páginas do capítulo 1", async () =>
        {
            var caps = await fonte.ChaptersAsync(obra.Id);
            var conjunto = await fonte.PagesAsync(caps[0].Id, false);
            Exigir(conjunto.Images.Count > 0 || conjunto.IsText, "capítulo sem páginas e sem texto");
            if (conjunto.Images.Count > 0)
            {
                Exigir(conjunto.Images.All(u => u.StartsWith("http", StringComparison.Ordinal)),
                    "página não é URL absoluta");
                Exigir(conjunto.Images.All(u => u.Contains(".webp") || u.Contains(".jpg") || u.Contains(".png")),
                    "página sem extensão de imagem");
            }
            return conjunto.Images.Count > 0
                ? conjunto.Images.Count + " páginas, primeira: " + conjunto.Images[0].Split('/').Last()
                : "capítulo em texto, " + conjunto.Text.Length + " caracteres";
        });

        // 6. obra +18 fica fora da lista e explica o motivo ao abrir
        await Passo("obra +18 fora da lista e aviso no capítulo", async () =>
        {
            var adulto = await fonte.CatalogAsync(new SourceQuery { Page = 1, Limit = 50, Adult = true });
            var obra18 = adulto.Items.FirstOrDefault(m => m.Adult);
            Exigir(obra18 != null, "nenhuma obra +18 no catálogo adulto");

            var caps = await fonte.ChaptersAsync(obra18.Id);
            Exigir(caps.Count > 0, "obra +18 sem capítulos");

            string aviso = null;
            try
            {
                await fonte.PagesAsync(caps[0].Id, true);
            }
            catch (Exception e)
            {
                aviso = e.Message;
            }

            Exigir(!string.IsNullOrWhiteSpace(aviso),
                "obra +18 devolveu páginas; o site mudou o contrato e o adaptador precisa saber");

            // e a lista sem adulto não pode trazer essa obra
            var seguro = await fonte.CatalogAsync(new SourceQuery { Page = 1, Limit = 50 });
            Exigir(seguro.Items.All(m => m.Id != obra18.Id),
                "obra +18 apareceu na lista segura: " + obra18.Title);

            return obra18.Title + " -> " + Aviso(aviso);
        });

        // 7. os chips de gênero só apontam para formato com obra
        await Passo("chips de gênero com obra", async () =>
        {
            var generos = await fonte.GenresAsync();
            Exigir(generos.Count == BetterMangaSource.Formatos.Length,
                "GenresAsync e Formatos divergem: " + generos.Count + " x " + BetterMangaSource.Formatos.Length);

            var vazios = new List<string>();
            var partes = new List<string>();
            foreach (var formato in generos)
            {
                var r = await fonte.CatalogAsync(new SourceQuery { Page = 1, Limit = 1, Genre = formato });
                partes.Add(formato + "=" + r.Total);
                if (r.Total <= 0) vazios.Add(formato);
            }

            Exigir(vazios.Count == 0, "formato sem obra nos chips: " + string.Join(", ", vazios));
            return string.Join("  ", partes);
        });

        // 8. o Mangeek só responde em rota assinada: se a assinatura parar de
        //    valer, o app inteiro perde a fonte — e foi exatamente esse erro
        //    (testar rota sem nonce) que a tirou do registro na 2.12.0.
        await Passo("Mangeek: catálogo e ficha assinados", async () =>
        {
            var mangeek = new MangeekSource(new MangeekApi(SessionStore.Instance));
            var catalogo = await mangeek.CatalogAsync(new SourceQuery { Page = 1, Limit = 24 });
            Exigir(catalogo.Items.Count > 0, "catálogo veio vazio");

            var obra = catalogo.Items[0];
            Exigir(!string.IsNullOrWhiteSpace(obra.Title), "obra sem título");

            var capitulos = await mangeek.ChaptersAsync(obra.Id);
            Exigir(capitulos.Count > 0, "ficha sem capítulos");

            return catalogo.Items.Count + " obras | " + obra.Title + " | " + capitulos.Count + " capítulos";
        });

        Console.WriteLine();
        Console.WriteLine(_falhas == 0
            ? "OK: " + _passos + " passos, nenhuma falha."
            : "FALHOU: " + _falhas + " de " + _passos + " passos.");
        return _falhas == 0 ? 0 : 1;
    }

    private static string Aviso(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "(vazio)";
        texto = texto.Replace("\r", " ").Replace("\n", " ").Trim();
        return texto.Length <= 70 ? texto : texto.Substring(0, 67) + "...";
    }

    private static async Task Passo(string nome, Func<Task<string>> corpo)
    {
        _passos++;
        var inicio = DateTime.UtcNow;
        try
        {
            var detalhe = await corpo();
            var ms = (DateTime.UtcNow - inicio).TotalMilliseconds;
            Console.WriteLine("  ok   " + nome.PadRight(44) + ms.ToString("0", CultureInfo.InvariantCulture).PadLeft(6) + " ms  " + detalhe);
        }
        catch (Exception e)
        {
            _falhas++;
            var ms = (DateTime.UtcNow - inicio).TotalMilliseconds;
            Console.WriteLine("  FALHA " + nome.PadRight(43) + ms.ToString("0", CultureInfo.InvariantCulture).PadLeft(6) + " ms  " +
                              e.GetType().Name + ": " + Aviso(e.Message));
        }
    }

    private static void Exigir(bool condicao, string mensagem)
    {
        if (!condicao) throw new Exception(mensagem);
    }
}
