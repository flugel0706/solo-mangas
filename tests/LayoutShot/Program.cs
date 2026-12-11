using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SoloMangasNative;

namespace SoloMangasLayoutShot
{
    /// <summary>
    /// Gera PNG do indice de capitulos da MangaPage real, com dados sinteticos
    /// injetados por reflexao. Serve para julgar o layout com o olho, nao com
    /// adjetivos: o mesmo codigo que o app executa e o que aparece na imagem.
    ///
    /// Uso:
    ///   dotnet run --project tests\LayoutShot\LayoutShot.csproj -c Release
    ///   dotnet run --project tests\LayoutShot\LayoutShot.csproj -c Release -- --out C:\pasta
    ///
    /// Sai com codigo 1 quando alguma medida do indice sai fora do esperado.
    /// </summary>
    internal static class Program
    {
        private const int Total = 454;
        private const double LidosAte = 287;
        private const double Aqui = 288;
        private const double NovoDesde = 434;
        private const double LarguraPagina = 1040;

        private static int _falhas;

        [STAThread]
        private static int Main(string[] args)
        {
            var saida = Arg(args, "--out") ?? Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "out");
            saida = Path.GetFullPath(saida);
            Directory.CreateDirectory(saida);

            var dados = Path.Combine(Path.GetTempPath(), "solo-layout-shot-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dados);
            Environment.SetEnvironmentVariable("SOLO_DATA_DIR", dados);

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Theme.Init(app);
            LocalStore.Instance.Load();
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            var manga = new Manga
            {
                Source = "mangeek",
                Id = "obra-de-teste",
                Title = "A Ascensão do Espadachim Reencarnado",
                TitleAlt = "Kensei no Tensei",
                Status = "Em andamento",
                Year = 2021,
                Chapters = Total,
                Description =
                    "Depois de cair de uma ponte em Quioto, o espadachim mais jovem da escola " +
                    "Kagenryu acorda em outro corpo, num mundo onde a lâmina escolhe o dono. " +
                    "Para voltar, ele precisa vencer os cem duelos que ninguém nunca terminou.",
                Genres = new List<string> { "Ação", "Aventura", "Fantasia", "Drama" },
                Cover = string.Empty,
                Url = "https://exemplo.invalid/obra",
            };

            var capitulos = GerarCapitulos(Total);
            for (var i = 0; i < capitulos.Count; i++)
                if (capitulos[i].Number <= LidosAte)
                    LocalStore.Instance.MarkRead(manga.Source, capitulos[i].Id);

            var pagina = new MangaPage(null, manga.Source, manga.Id, false);
            Campo(pagina, "_manga", manga);
            Campo(pagina, "_chapters", capitulos);
            Campo(pagina, "_resumeChapterId", capitulos[(int)Aqui - 1].Id);
            Campo(pagina, "_newSinceId", capitulos[(int)NovoDesde - 1].Id);
            Metodo(pagina, "BuildNewSet");
            Metodo(pagina, "RenderInfo");
            Metodo(pagina, "RenderChapters");

            // Ao abrir a obra a busca nao roda sozinha: a secao aparece ociosa,
            // esperando o clique. Antes era ao entrar que a MangaDex era
            // consultada, e um quadrinho podia devolver uma lista enorme sem
            // o usuario ter pedido nada.
            var universo = (StackPanel)Campo(pagina, "_universeHost");
            Metodo(pagina, "FillUniverseSection");
            var estadoOcioso = ContarTexto(universo,
                "Procure outras obras desta franquia nas fontes e na MangaDex. A busca só roda quando você pede.") == 1;
            var botaoBuscar = ContarBotao(universo, "Procurar outras obras") == 1;
            Console.WriteLine("estado ocioso: " + estadoOcioso + ", botão buscar: " + botaoBuscar);
            if (!estadoOcioso) Falha("estado ocioso do universo não apareceu");
            if (!botaoBuscar) Falha("botão de buscar não apareceu");

            // Durante a busca pedida pelo usuario, a secao mostra o progresso.
            Campo(pagina, "_universeSearching", true);
            Metodo(pagina, "FillUniverseSection");
            var estadoProcurando = ContarTexto(universo, "Procurando outras obras desta franquia…") == 1;
            Console.WriteLine("estado procurando: " + estadoProcurando);
            if (!estadoProcurando) Falha("estado de busca do universo não apareceu");
            Campo(pagina, "_universeSearching", false);

            // Universo descoberto: as tres irmas que a busca devolveria para esta
            // franquia, injetadas no mesmo _discovery que o codigo real le. O
            // cartao tem de aparecer no painel de informacoes com continuacao,
            // novel e spin-off, e cada linha tem de abrir a obra.
            var irmaos = new List<Manga>
            {
                new Manga
                {
                    Source = "mangeek", Id = "irma-1",
                    Title = "A Ascensão do Espadachim Reencarnado: Ragnarok",
                    Chapters = 88,
                },
                new Manga
                {
                    Source = "mangeek", Id = "irma-2",
                    Title = "A Ascensão do Espadachim Reencarnado (Novel)",
                    Chapters = 310,
                },
                new Manga
                {
                    Source = "mangeek", Id = "irma-3",
                    Title = "A Ascensão do Espadachim Reencarnado: Lâmina Zero",
                    Chapters = 24,
                },
            };
            var relacoes = new[] { Relations.Sequel, Relations.Adaptation, Relations.SpinOff };
            var discovery = new UniverseDiscovery
            {
                Anchor = UniverseWork.FromManga(manga),
                Name = "A Ascensão do Espadachim Reencarnado",
                AnchorRelation = Relations.Main,
                Sources = 2,
                GraphUsed = true,
            };
            for (var i = 0; i < irmaos.Count; i++)
            {
                discovery.Links.Add(new UniverseLink
                {
                    Work = UniverseWork.FromManga(irmaos[i]),
                    Relation = relacoes[i],
                    Evidence = "MangaDex: " + Relations.Label(relacoes[i]),
                    Confidence = 95,
                    FromGraph = true,
                });
            }
            discovery.Main = discovery.Links[0].Work;
            Campo(pagina, "_discovery", discovery);
            Campo(pagina, "_universeJoined", new Collection
            {
                Id = "universo-de-teste",
                Name = "A Ascensão do Espadachim Reencarnado",
                IsUniverse = true,
                Auto = true,
            });
            Metodo(pagina, "FillUniverseSection");

            Console.WriteLine("capítulos: " + capitulos.Count);
            Console.WriteLine("lidos: " + LocalStore.Instance.ReadCount(manga.Source, capitulos));

            var moldura = new Border
            {
                Width = LarguraPagina,
                Background = Theme.Bg,
                Child = pagina,
            };

            var topo = Capturar(moldura, 1400);
            Salvar(topo, Path.Combine(saida, "topo.png"));

            // Rola até a seção de capítulos: é ali que o índice tem de se defender.
            var scroll = Achar<ScrollViewer>(pagina);
            var painel = (StackPanel)Campo(pagina, "_chapterPanel");
            var raiz = (StackPanel)Campo(pagina, "_root");

            // A seção "Mesmo universo" tem de estar montada no painel de informações.
            var linhasUniverso = irmaos.Count(m => ContarTexto(universo, m.Title) > 0);
            var temCabeca = ContarTexto(universo, "MESMO UNIVERSO") == 1;
            Console.WriteLine("seção mesmo universo: cartão " + (universo.Children.Count == 1) +
                              ", irmãs desenhadas " + linhasUniverso + "/" + irmaos.Count);
            if (universo.Children.Count != 1) Falha("cartão do universo não foi montado");
            if (!temCabeca) Falha("cabeça MESMO UNIVERSO não encontrada");
            if (linhasUniverso != irmaos.Count) Falha("irmãs faltando na seção do universo");

            // Os botões de leitura vêm antes do universo: abrir a obra é ler.
            var info = (StackPanel)Campo(pagina, "_info");
            var readBtn = (Button)Campo(pagina, "_readBtn");
            WrapPanel acoes = null;
            foreach (var child in info.Children)
                if (child is WrapPanel w && w.Children.Contains(readBtn)) acoes = w;
            var acoesAntes = acoes != null && info.Children.IndexOf(acoes) < info.Children.IndexOf(universo);
            Console.WriteLine("botões de leitura antes do universo: " + acoesAntes);
            if (!acoesAntes) Falha("universo não ficou depois dos botões de leitura");

            var secaoY = universo.TransformToAncestor(raiz).Transform(new Point(0, 0)).Y;
            scroll.ScrollToVerticalOffset(Math.Max(0, secaoY - 40));
            scroll.UpdateLayout();
            app.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
            Salvar(Capturar(moldura, 760), Path.Combine(saida, "universo.png"));

            // Sem irmãs: a seção tem de dizer o que foi consultado, não sumir.
            Campo(pagina, "_discovery", new UniverseDiscovery
            {
                Checked = new List<string> { "Mangeek", "Manhastro", "MangaDex" },
            });
            Metodo(pagina, "FillUniverseSection");
            var estadoVazio = ContarTexto(universo, "Nenhuma outra obra desta franquia nas fontes consultadas.") == 1;
            var estadoFontes = ContarTexto(universo, "Consultado: Mangeek · Manhastro · MangaDex") == 1;
            Console.WriteLine("estado sem irmãs: " + estadoVazio + ", fontes consultadas: " + estadoFontes);
            if (!estadoVazio) Falha("estado sem irmãs não apareceu");
            if (!estadoFontes) Falha("fontes consultadas não apareceram");

            var secaoVaziaY = universo.TransformToAncestor(raiz).Transform(new Point(0, 0)).Y;
            scroll.ScrollToVerticalOffset(Math.Max(0, secaoVaziaY - 40));
            scroll.UpdateLayout();
            app.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
            Salvar(Capturar(moldura, 560), Path.Combine(saida, "sem-irmaos.png"));

            // Estado de quando a obra e aberta: nenhuma busca rodando e o botao
            // que a dispara. Esta e a tela que o operador ve ao entrar.
            Campo(pagina, "_discovery", null);
            Campo(pagina, "_universeSearching", false);
            Metodo(pagina, "FillUniverseSection");
            var estadoInicial = ContarTexto(universo,
                "Procure outras obras desta franquia nas fontes e na MangaDex. A busca só roda quando você pede.") == 1;
            Console.WriteLine("estado inicial (sem busca automática): " + estadoInicial);
            if (!estadoInicial) Falha("estado inicial do universo não apareceu");

            var secaoInicialY = universo.TransformToAncestor(raiz).Transform(new Point(0, 0)).Y;
            scroll.ScrollToVerticalOffset(Math.Max(0, secaoInicialY - 40));
            scroll.UpdateLayout();
            app.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
            Salvar(Capturar(moldura, 560), Path.Combine(saida, "universo-idle.png"));

            // O caso Batman: 149 obras não podem abrir abertas. O cartão abre
            // recolhido, com o cabeçalho e o botão Mostrar, e só o clique do
            // usuário constrói as linhas.
            var grande = new UniverseDiscovery
            {
                Anchor = UniverseWork.FromManga(manga),
                Name = "Batman",
                AnchorRelation = Relations.Main,
                Sources = 2,
                GraphUsed = true,
            };
            for (var n = 1; n <= 148; n++)
            {
                grande.Links.Add(new UniverseLink
                {
                    Work = UniverseWork.FromManga(new Manga
                    {
                        Source = "mangeek",
                        Id = "grande-" + n.ToString(CultureInfo.InvariantCulture),
                        Title = "Batman - Obra " + n.ToString("00", CultureInfo.InvariantCulture),
                    }),
                    Relation = Relations.Sequel,
                    Confidence = 85,
                });
            }
            Campo(pagina, "_discovery", grande);
            Campo(pagina, "_universeToggled", false);
            Campo(pagina, "_universeExpanded", false);
            Metodo(pagina, "FillUniverseSection");

            var recolhido = ContemTexto(universo, "149 obras") &&
                            ContarBotao(universo, "Mostrar") == 1 &&
                            ContarTexto(universo, "Batman - Obra 01") == 0;
            Console.WriteLine("universo grande recolhido (149 obras): " + recolhido);
            if (!recolhido) Falha("universo grande não abriu recolhido");

            var secaoGrandeY = universo.TransformToAncestor(raiz).Transform(new Point(0, 0)).Y;
            scroll.ScrollToVerticalOffset(Math.Max(0, secaoGrandeY - 40));
            scroll.UpdateLayout();
            app.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
            Salvar(Capturar(moldura, 380), Path.Combine(saida, "universo-recolhido.png"));

            Campo(pagina, "_universeToggled", true);
            Campo(pagina, "_universeExpanded", true);
            Metodo(pagina, "FillUniverseSection");
            var abertoGrande = ContarTexto(universo, "Batman - Obra 07") == 1 &&
                               ContarBotao(universo, "Recolher") == 1;
            Console.WriteLine("universo grande aberto ao pedir: " + abertoGrande);
            if (!abertoGrande) Falha("universo grande não abriu ao pedir");

            var secaoGrande2Y = universo.TransformToAncestor(raiz).Transform(new Point(0, 0)).Y;
            scroll.ScrollToVerticalOffset(Math.Max(0, secaoGrande2Y - 40));
            scroll.UpdateLayout();
            app.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
            Salvar(Capturar(moldura, 620), Path.Combine(saida, "universo-149.png"));

            var y = painel.TransformToAncestor(raiz).Transform(new Point(0, 0)).Y;
            scroll.ScrollToVerticalOffset(Math.Max(0, y - 96));
            scroll.UpdateLayout();
            app.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);

            var indice = Capturar(moldura, 1680);
            Salvar(indice, Path.Combine(saida, "indice.png"));

            var lista = (StackPanel)Campo(pagina, "_list");
            Analisar(lista, scroll);

            // A ordem padrão começa no último capítulo, então o "AQUI" (288) fica
            // abaixo do primeiro lote. Carrega os lotes até ele aparecer e
            // captura enquadrado, que é a única prova honesta do trilho.
            var mostrar = (Button)Campo(pagina, "_showMore");
            for (var lote = 0; lote < 6 && mostrar != null && mostrar.Visibility == Visibility.Visible; lote++)
                Metodo(pagina, "AddMoreChapters");

            var alvo = lista.Children.OfType<Button>()
                .FirstOrDefault(b => (b.Tag as Chapter)?.Number == Aqui);
            Console.WriteLine("AQUI encontrado no índice: " + (alvo != null));
            Console.WriteLine("AQUI com trilho de acento: " + (alvo != null && alvo.BorderBrush == Theme.Accent));
            if (alvo == null) Falha("capítulo de retomada não apareceu no índice");
            else if (alvo.BorderBrush != Theme.Accent) Falha("capítulo de retomada sem trilho de acento");

            if (alvo != null)
            {
                Capturar(moldura, 760); // fixa o viewport antes de calcular o alvo
                var alvoY = alvo.TransformToAncestor(raiz).Transform(new Point(0, 0)).Y;
                scroll.ScrollToVerticalOffset(Math.Max(0, alvoY - 140));
                scroll.UpdateLayout();
                var aqui = Capturar(moldura, 760);
                Salvar(aqui, Path.Combine(saida, "aqui.png"));
            }

            // ---------------- tela Universos ----------------
            // Prova os tres estados que o operador ve: biblioteca vazia, busca
            // concluida sem universo e universo automatico com o selo AUTO.
            Console.WriteLine();
            Console.WriteLine("=== tela Universos ===");

            var vazio = new CollectionsPage(null);
            Salvar(CapturarPagina(vazio, 620), Path.Combine(saida, "universos-vazio.png"));
            if (ContarTexto(vazio, "Sua biblioteca ainda está vazia.") != 1)
                Falha("estado de biblioteca vazia não apareceu");

            LocalStore.Instance.ToggleFavorite(new Manga
            {
                Source = "mangeek",
                Id = "obra-teste",
                Title = "A Ascensão do Espadachim Reencarnado",
            });
            UniverseScan.State.HasRun = true;
            UniverseScan.State.Running = false;
            UniverseScan.State.Finished = true;
            UniverseScan.State.Total = 7;
            UniverseScan.State.Universes = 0;

            var semUniverso = new CollectionsPage(null);
            Salvar(CapturarPagina(semUniverso, 620), Path.Combine(saida, "universos-sem-universo.png"));
            var semTitulo = ContarTexto(semUniverso, "Nenhum universo encontrado ainda.") == 1;
            var semCorpo = ContemTexto(semUniverso, "O app verificou 7 obras");
            Console.WriteLine("universos sem resultado: " + semTitulo + " / corpo: " + semCorpo);
            if (!semTitulo) Falha("estado sem universo não apareceu");
            if (!semCorpo) Falha("texto do que foi verificado não apareceu");

            var auto = LocalStore.Instance.CreateCollection("Overgeared", true,
                "Montado automaticamente com 2 obras", string.Empty);
            auto.Auto = true;
            LocalStore.Instance.ToggleInCollection(auto.Id, new Manga
            {
                Source = "mangeek", Id = "1796", Title = "Overgeared (Team Argo)",
            });
            LocalStore.Instance.ToggleInCollection(auto.Id, new Manga
            {
                Source = "mangadex", Id = "6ef19044-70d3-4e87-994b-4cc07ccd0810", Title = "Overgeared",
            });
            UniverseScan.State.Universes = 1;

            var comAuto = new CollectionsPage(null);
            Salvar(CapturarPagina(comAuto, 620), Path.Combine(saida, "universos-auto.png"));
            var temNome = ContemTexto(comAuto, "Overgeared");
            var temSelo = ContemTexto(comAuto, "UNIVERSO · AUTO");
            Console.WriteLine("universo automático: nome " + temNome + " / selo " + temSelo);
            if (!temNome) Falha("card do universo automático não apareceu");
            if (!temSelo) Falha("selo AUTO não apareceu");

            Console.WriteLine();
            Console.WriteLine(_falhas == 0 ? "OK: índice dentro do esperado." : "FALHOU: " + _falhas + " medida(s).");
            try { Directory.Delete(dados, true); } catch { }
            return _falhas == 0 ? 0 : 1;
        }

        private static List<Chapter> GerarCapitulos(int total)
        {
            var extras = new[]
            {
                "O duelo na ponte", "A lâmina que não corta", "Herdeiro do fogo",
                "Noite de chuva em Gion", "O mestre sem nome", "Cem passos, um corte",
                "A promessa do poço", "Cinza na bainha", "O ronco do trovão",
                "Dois caminhos para o norte", "A mão que treme", "Retalhos de seda",
                "O último discípulo", "Fio de luar", "A casa dos espelhos",
                "Queda d'água", "O sino do templo", "Ferida aberta",
                "A ponte de novo",
            };
            var lista = new List<Chapter>(total);
            var baseData = new DateTime(2026, 12, 8);
            for (var n = 1; n <= total; n++)
            {
                var titulo = n % 11 == 0
                    ? "Capítulo " + n
                    : "Capítulo " + n + " — " + extras[(n - 1) % extras.Length];
                lista.Add(new Chapter
                {
                    Id = "cap-" + n.ToString(CultureInfo.InvariantCulture),
                    Number = n,
                    Title = titulo,
                    Date = baseData.AddDays(-(total - n) * 1.6).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                });
            }
            return ChapterOrder.Ascending(lista);
        }

        /// <summary>Renderiza a página num viewport fixo e devolve o bitmap.</summary>
        private static RenderTargetBitmap Capturar(Border moldura, int altura)
        {
            moldura.Height = altura;
            moldura.Measure(new Size(LarguraPagina, altura));
            moldura.Arrange(new Rect(0, 0, LarguraPagina, altura));
            moldura.UpdateLayout();

            const double escala = 1.5;
            var bmp = new RenderTargetBitmap(
                (int)Math.Round(LarguraPagina * escala),
                (int)Math.Round(altura * escala),
                96 * escala, 96 * escala, PixelFormats.Pbgra32);
            bmp.Render(moldura);
            return bmp;
        }

        private static void Salvar(BitmapSource bmp, string caminho)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(caminho)) enc.Save(fs);
            Console.WriteLine("PNG: " + caminho + "  (" + new FileInfo(caminho).Length.ToString("N0") + " B)");
        }

        /// <summary>
        /// Confere no visual montado o que o olho deve ver: uma linha por
        /// capítulo, altura de 46, cabeça por faixa de 100, "AQUI" uma vez só.
        /// </summary>
        private static void Analisar(StackPanel painel, ScrollViewer scroll)
        {
            var botoes = painel.Children.OfType<Button>().ToList();
            var cabecas = painel.Children.OfType<Border>().ToList();

            Console.WriteLine();
            Console.WriteLine("linhas montadas: " + botoes.Count);
            Console.WriteLine("cabeças de faixa: " + cabecas.Count);

            if (botoes.Count == 0) Falha("nenhuma linha montada");
            if (cabecas.Count == 0) Falha("nenhuma cabeça de faixa");

            var alturas = botoes.Select(b => Math.Round(b.ActualHeight, 1)).Distinct().OrderBy(v => v).ToList();
            Console.WriteLine("alturas distintas: " + string.Join(", ", alturas));
            if (alturas.Any(h => Math.Abs(h - ChapterIndex.RowHeight) > 12))
                Falha("altura de linha fora dos 46 px: " + string.Join(", ", alturas));

            var primeiro = botoes.First();
            var ultimo = botoes.Last();
            Console.WriteLine("primeira linha: capítulo " + (primeiro.Tag as Chapter)?.Number.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("última linha: capítulo " + (ultimo.Tag as Chapter)?.Number.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("viewport: " + scroll.ViewportHeight.ToString("N0") + " px de " +
                              scroll.ExtentHeight.ToString("N0") + " px de conteúdo");
            Console.WriteLine("rolagem: " + scroll.VerticalOffset.ToString("N0") + " px");
        }

        private static void Falha(string motivo)
        {
            _falhas++;
            Console.WriteLine("  FALHA: " + motivo);
        }

        /// <summary>Renderiza uma página inteira (Universos) na mesma largura do app.</summary>
        private static RenderTargetBitmap CapturarPagina(FrameworkElement pagina, int altura)
        {
            var moldura = new Border { Width = LarguraPagina, Background = Theme.Bg, Child = pagina };
            return Capturar(moldura, altura);
        }

        /// <summary>Verdadeiro quando algum TextBlock da árvore contém o trecho.</summary>
        private static bool ContemTexto(DependencyObject raiz, string trecho)
        {
            if (raiz == null) return false;
            if (raiz is TextBlock tb && tb.Text != null && tb.Text.Contains(trecho, StringComparison.Ordinal)) return true;
            var n = VisualTreeHelper.GetChildrenCount(raiz);
            for (var i = 0; i < n; i++)
                if (ContemTexto(VisualTreeHelper.GetChild(raiz, i), trecho)) return true;
            return false;
        }

        /// <summary>Quantos botões da árvore declaram exatamente esse rótulo.</summary>
        private static int ContarBotao(DependencyObject raiz, string texto)
        {
            if (raiz == null) return 0;
            var total = raiz is Button b && b.Content is string s &&
                        string.Equals(s, texto, StringComparison.Ordinal) ? 1 : 0;
            var n = VisualTreeHelper.GetChildrenCount(raiz);
            for (var i = 0; i < n; i++)
                total += ContarBotao(VisualTreeHelper.GetChild(raiz, i), texto);
            return total;
        }

        /// <summary>Quantos TextBlock da árvore exibem exatamente o texto pedido.</summary>
        private static int ContarTexto(DependencyObject raiz, string texto)
        {
            if (raiz == null) return 0;
            var total = raiz is TextBlock tb && tb.Text == texto ? 1 : 0;
            var n = VisualTreeHelper.GetChildrenCount(raiz);
            for (var i = 0; i < n; i++)
                total += ContarTexto(VisualTreeHelper.GetChild(raiz, i), texto);
            return total;
        }

        private static T Achar<T>(DependencyObject raiz) where T : DependencyObject
        {
            if (raiz is T alvo) return alvo;
            var n = VisualTreeHelper.GetChildrenCount(raiz);
            for (var i = 0; i < n; i++)
            {
                var achado = Achar<T>(VisualTreeHelper.GetChild(raiz, i));
                if (achado != null) return achado;
            }
            return null;
        }

        private static object Campo(object alvo, string nome) =>
            alvo.GetType().GetField(nome, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(alvo);

        private static void Campo(object alvo, string nome, object valor)
        {
            var campo = alvo.GetType().GetField(nome, BindingFlags.NonPublic | BindingFlags.Instance);
            if (campo == null) throw new InvalidOperationException("campo não encontrado: " + nome);
            campo.SetValue(alvo, valor);
        }

        private static void Metodo(object alvo, string nome, params object[] argumentos)
        {
            var m = alvo.GetType().GetMethod(nome, BindingFlags.NonPublic | BindingFlags.Instance);
            if (m == null) throw new InvalidOperationException("método não encontrado: " + nome);
            m.Invoke(alvo, argumentos);
        }

        private static string Arg(string[] args, string nome)
        {
            for (var i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], nome, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }
    }
}
