using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SoloMangasNative;

namespace SoloMangasMotionTest
{
    /// <summary>
    /// Prova que as animacoes do app acontecem de verdade: a grade entra em
    /// onda e a troca de pagina desliza. Mede a propriedade animada (Opacity e
    /// o TranslateTransform) em instantes reais, com uma janela criada fora da
    /// tela — nada aqui depende de olhar para o monitor.
    ///
    /// Uso:
    ///   dotnet run --project tests\MotionTest\MotionTest.csproj -c Release
    ///
    /// Sai com codigo 1 quando alguma medida sai fora do esperado.
    /// </summary>
    internal static class Program
    {
        private static int _falhas;
        private static int _checks;

        [STAThread]
        private static int Main()
        {
            var dados = Path.Combine(Path.GetTempPath(), "solo-motion-test-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("SOLO_DATA_DIR", dados);

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Theme.Init(app);

            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("movimento no sistema (ClientAreaAnimation): " + SystemParameters.ClientAreaAnimation);
            Console.WriteLine("Theme.Motion: " + Theme.Motion);
            Console.WriteLine();

            if (!Theme.Motion)
            {
                Console.WriteLine("O Windows esta com efeitos de animacao desligados: o app deve");
                Console.WriteLine("respeitar isso, e nao ha animacao para medir. Ligue em");
                Console.WriteLine("Configuracoes > Acessibilidade > Efeitos visuais para repetir.");
                return 2;
            }

            MedirEntrada();
            MedirTrocaDePagina();

            Console.WriteLine();
            Console.WriteLine(_falhas == 0
                ? "OK: " + _checks + " medidas dentro do esperado."
                : "FALHOU: " + _falhas + " de " + _checks + " medidas.");

            try { Directory.Delete(dados, true); } catch { }
            return _falhas == 0 ? 0 : 1;
        }

        // ------------------------------------------------------------------
        // 1. Grade: card aparece e sobe, com atraso por posicao
        // ------------------------------------------------------------------
        private static void MedirEntrada()
        {
            var grade = new MangaGrid { Background = Theme.Bg };
            var obras = new List<Manga>();
            for (var i = 1; i <= 14; i++)
                obras.Add(new Manga { Source = "teste", Id = "id-" + i, Title = "Obra " + i });

            var janela = new Window
            {
                Width = 1000,
                Height = 640,
                WindowStyle = WindowStyle.None,
                ShowInTaskbar = false,
                ShowActivated = false,
                Left = -6000,
                Top = -6000,
                Background = Theme.Bg,
                Content = new ScrollViewer { Content = grade },
            };
            janela.Show();

            grade.SetItems(obras);
            var cards = grade.Children.OfType<MangaCard>().ToList();

            Console.WriteLine("grade: " + cards.Count + " cards");
            if (cards.Count < 12)
            {
                Falha("grade so criou " + cards.Count + " cards");
                janela.Close();
                return;
            }

            var zero = cards[0];
            var decimo = cards[10];

            // Amostragem por quadro: a animacao anda no relogio do render, entao
            // um DispatcherTimer atrasa e mediria outro instante. Aqui cada
            // amostra e um quadro de verdade, com o tempo do Stopwatch.
            var amostras = new List<(double T, double Op0, double Y0, double Op10)>();
            var relogio = Stopwatch.StartNew();
            var quadro = new DispatcherFrame();
            EventHandler aoQuadro = null;
            aoQuadro = (_, _) =>
            {
                amostras.Add((relogio.Elapsed.TotalMilliseconds, zero.Opacity, EntradaY(zero), decimo.Opacity));
                if (relogio.Elapsed.TotalMilliseconds >= 700)
                {
                    CompositionTarget.Rendering -= aoQuadro;
                    quadro.Continue = false;
                }
            };
            CompositionTarget.Rendering += aoQuadro;
            Dispatcher.PushFrame(quadro);

            Console.WriteLine("  amostras: " + amostras.Count + " quadros em " +
                              F(amostras[amostras.Count - 1].T) + " ms");
            foreach (var a in amostras.Where((_, i) => i % Math.Max(1, amostras.Count / 9) == 0))
                Console.WriteLine("    t=" + F(a.T).PadLeft(6) + " ms  card 0: op " + F(a.Op0) +
                                  "  y " + F(a.Y0) + " | card 10: op " + F(a.Op10));

            var primeira = amostras[0];
            var ultima = amostras[amostras.Count - 1];

            Checar("card nasce invisivel", amostras.Min(a => a.Op0) < 0.15,
                "minimo " + F(amostras.Min(a => a.Op0)));
            Checar("card nasce deslocado", primeira.Y0 > 8, "y " + F(primeira.Y0));
            Checar("card termina visivel", ultima.Op0 > 0.99, "opacidade " + F(ultima.Op0));
            Checar("card termina no lugar", Math.Abs(ultima.Y0) < 0.5, "y " + F(ultima.Y0));

            // Onda: quando o card 0 passa da metade, o card 10 ainda espera.
            var meia = amostras.FirstOrDefault(a => a.Op0 >= 0.5);
            Checar("card 0 passa da metade", meia.T > 0, "nao chegou a 0,5");
            if (meia.T > 0)
                Checar("card 10 espera o card 0 aparecer", meia.Op10 < 0.2,
                    "no quadro em que o card 0 esta em 0,5, o card 10 esta em " + F(meia.Op10));

            var primeiroSinalDoDecimo = amostras.FirstOrDefault(a => a.Op10 > 0.02);
            Checar("card 10 comeca depois de 180 ms", primeiroSinalDoDecimo.T >= 180,
                "primeiro sinal em " + F(primeiroSinalDoDecimo.T) + " ms");
            Checar("card 10 termina visivel", ultima.Op10 > 0.99, "opacidade " + F(ultima.Op10));

            janela.Close();
            Console.WriteLine();
        }

        // ------------------------------------------------------------------
        // 2. Troca de pagina: _host desliza 9 px e aparece
        // ------------------------------------------------------------------
        private static void MedirTrocaDePagina()
        {
            MainWindow host;
            try
            {
                host = new MainWindow();
            }
            catch (Exception e)
            {
                Falha("MainWindow nao abriu: " + e.GetType().Name + ": " + e.Message);
                return;
            }

            host.WindowStartupLocation = WindowStartupLocation.Manual;
            host.Left = -6000;
            host.Top = -6000;
            host.Show();

            var alvo = AcharHost(host);
            if (alvo == null)
            {
                Falha("nao achei o ContentControl da pagina na arvore visual");
                host.Close();
                return;
            }

            host.Navigate(new Border { Background = Theme.Bg }, "home", true);

            var deslize = alvo.RenderTransform as TranslateTransform;
            Console.WriteLine("troca de pagina");
            Console.WriteLine("  t=0 ms    opacidade " + F(alvo.Opacity) + "  y " + F(deslize?.Y ?? double.NaN));
            Checar("pagina comeca apagada", alvo.Opacity < 0.2, "opacidade " + F(alvo.Opacity));
            Checar("pagina comeca deslocada", deslize != null && deslize.Y > 5,
                deslize == null ? "sem RenderTransform" : "y " + F(deslize.Y));

            Esperar(60);
            Console.WriteLine("  t=60 ms   opacidade " + F(alvo.Opacity) + "  y " + F(deslize?.Y ?? double.NaN));
            Checar("pagina aparece no meio", alvo.Opacity > 0.2 && alvo.Opacity < 1.0, "opacidade " + F(alvo.Opacity));

            Esperar(450);
            Console.WriteLine("  t=510 ms  opacidade " + F(alvo.Opacity) + "  y " + F(deslize?.Y ?? double.NaN));
            Checar("pagina termina opaca", alvo.Opacity > 0.99, "opacidade " + F(alvo.Opacity));
            Checar("pagina termina no lugar", deslize != null && Math.Abs(deslize.Y) < 0.5,
                deslize == null ? "sem RenderTransform" : "y " + F(deslize.Y));

            host.Close();
        }

        // ------------------------------------------------------------------
        // Auxiliares
        // ------------------------------------------------------------------
        private static ContentControl AcharHost(DependencyObject raiz)
        {
            var filhos = VisualTreeHelper.GetChildrenCount(raiz);
            for (var i = 0; i < filhos; i++)
            {
                var filho = VisualTreeHelper.GetChild(raiz, i);
                if (filho is ContentControl cc && cc.RenderTransform is TranslateTransform)
                    return cc;
                var achado = AcharHost(filho);
                if (achado != null) return achado;
            }
            return null;
        }

        private static double EntradaY(MangaCard card)
        {
            var grupo = card.RenderTransform as TransformGroup;
            if (grupo == null) return double.NaN;
            var deslize = grupo.Children.OfType<TranslateTransform>().LastOrDefault();
            return deslize == null ? double.NaN : deslize.Y;
        }

        /// <summary>Roda o dispatcher por N ms, para as animacoes avancarem.</summary>
        private static void Esperar(int ms)
        {
            var quadro = new DispatcherFrame();
            var relogio = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(ms),
            };
            relogio.Tick += (_, _) =>
            {
                relogio.Stop();
                quadro.Continue = false;
            };
            relogio.Start();
            Dispatcher.PushFrame(quadro);
        }

        private static string F(double valor)
        {
            if (double.IsNaN(valor)) return "?";
            return valor.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static void Checar(string nome, bool condicao, string detalhe)
        {
            _checks++;
            if (condicao)
            {
                Console.WriteLine("  ok    " + nome);
                return;
            }
            _falhas++;
            Console.WriteLine("  FALHA " + nome + " -> " + detalhe);
        }

        private static void Falha(string mensagem)
        {
            _checks++;
            _falhas++;
            Console.WriteLine("  FALHA " + mensagem);
        }
    }
}
