using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace SoloMangasNative
{
    /// <summary>
    /// Monta as telas sem abrir janela, para provar que nenhuma quebra na
    /// construcao. Chamado com "--selftest" pelo script de verificacao; o
    /// resultado vai para um arquivo porque o app e WinExe e nao tem console.
    /// </summary>
    internal static class SelfTest
    {
        public static int Run()
        {
            var report = new StringBuilder();
            var failures = 0;

            // O teste cria favorito e colecao para exercitar as linhas das telas.
            // Sem SOLO_DATA_DIR isso cairia no store real do usuario.
            var defaultDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SoloMangas");
            if (string.Equals(
                    Path.GetFullPath(LocalStore.Instance.DataDir).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetFullPath(defaultDir).TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase))
            {
                report.AppendLine("RECUSADO: --selftest escreve dados de teste.");
                report.AppendLine("Aponte SOLO_DATA_DIR para uma pasta temporaria antes de rodar:");
                report.AppendLine("  $env:SOLO_DATA_DIR = \"$env:TEMP\\solo-selftest-data\"");
                return Finish(report, 1, "TESTE NAO EXECUTADO");
            }

            void Check(string name, Action build)
            {
                try
                {
                    build();
                    report.AppendLine("PASS  " + name);
                }
                catch (Exception ex)
                {
                    failures++;
                    report.AppendLine("FALHA " + name + " - " + ex.GetType().Name + ": " + ex.Message);
                    report.AppendLine("      " + (ex.StackTrace ?? string.Empty).Split('\n')[0].Trim());
                }
            }

            void Layout(FrameworkElement element)
            {
                element.Measure(new Size(1280, 900));
                element.Arrange(new Rect(0, 0, 1280, 900));
                element.UpdateLayout();
            }

            // Dados minimos: sem isso as telas caem no estado vazio e a montagem
            // das linhas (que e onde estao as mudancas) nunca roda.
            string createdUniverseId = null;
            try
            {
                if (LocalStore.Instance.Favorites.Count == 0)
                {
                    LocalStore.Instance.ToggleFavorite(new Manga
                    {
                        Source = "mangalivre",
                        Id = "blue-lock",
                        Title = "Blue Lock",
                    });
                }
                if (LocalStore.Instance.Collections.Count == 0)
                {
                    var created = LocalStore.Instance.CreateCollection("Teste");
                    LocalStore.Instance.ToggleInCollection(created.Id, new Manga
                    {
                        Source = "mangalivre",
                        Id = "blue-lock",
                        Title = "Blue Lock",
                    });
                }

                // Universo de teste: exercita relacoes, obra principal e as quatro
                // ordens. Some no fim do teste, para nao sujar a pasta de dados.
                if (!LocalStore.Instance.Collections.Any(c => c.IsUniverse))
                {
                    var universe = LocalStore.Instance.CreateCollection(
                        "Universo de teste", true, "Criado pelo autoteste.", string.Empty);

                    var main = new Manga { Source = "mangalivre", Id = "blue-lock", Title = "Blue Lock" };
                    var side = new Manga
                    {
                        Source = "mangalivre",
                        Id = "blue-lock-episode-nagi",
                        Title = "Blue Lock: Episode Nagi",
                    };
                    LocalStore.Instance.ToggleInCollection(universe.Id, main);
                    LocalStore.Instance.ToggleInCollection(universe.Id, side);
                    LocalStore.Instance.SetItemRelation(universe.Id, main.Source, main.Id, Relations.Main);
                    LocalStore.Instance.SetItemRelation(universe.Id, side.Source, side.Id, Relations.SpinOff);
                    LocalStore.Instance.SetCollectionOrder(universe.Id, UniverseOrder.Chrono);
                    createdUniverseId = universe.Id;
                }
            }
            catch (Exception ex)
            {
                failures++;
                report.AppendLine("FALHA preparar dados - " + ex.Message);
            }

            MainWindow host = null;
            Check("MainWindow", () => { host = new MainWindow(); });

            if (host == null)
            {
                report.AppendLine("sem host: as telas nao podem ser testadas");
                return Finish(report, failures + 1);
            }

            Check("HomePage", () => Layout(new HomePage(host)));

            // Relogio de espera: tres instantes fixos, sem rede e sem esperar.
            // Le os mesmos campos que a interface pinta, nao uma copia da regra.
            Check("HomePage relogio de espera", () =>
            {
                var page = new HomePage(host);
                Layout(page);

                page.SimularEspera(TimeSpan.FromMilliseconds(500));
                if (page.EsperaVisivel)
                    throw new Exception("cronometro apareceu antes de 0,8 s: " + page.EsperaTexto);

                page.SimularEspera(TimeSpan.FromMilliseconds(1500));
                if (!page.EsperaVisivel) throw new Exception("cronometro nao apareceu em 1,5 s");
                if (page.EsperaOfereceSaida) throw new Exception("ofereceu troca antes de 4 s");
                var umEmeio = (1.5).ToString("0.0") + " s";
                if (page.EsperaTexto != umEmeio)
                    throw new Exception("texto em 1,5 s: '" + page.EsperaTexto + "' (esperado '" + umEmeio + "')");

                page.SimularEspera(TimeSpan.FromMilliseconds(4600));
                if (!page.EsperaOfereceSaida) throw new Exception("sem botao de troca em 4,6 s");
                if (!page.EsperaTexto.StartsWith((4.6).ToString("0.0"), StringComparison.Ordinal))
                    throw new Exception("texto em 4,6 s: '" + page.EsperaTexto + "'");
            });
            Check("CatalogPage", () => Layout(new CatalogPage(host, null, null)));
            Check("FavoritesPage", () => Layout(new FavoritesPage(host)));
            Check("HistoryPage", () => Layout(new HistoryPage(host)));
            Check("CollectionsPage", () => Layout(new CollectionsPage(host)));
            Check("CollectionPage", () =>
            {
                var id = LocalStore.Instance.Collections.Count > 0
                    ? LocalStore.Instance.Collections[0].Id
                    : "inexistente";
                Layout(new CollectionPage(host, id));
            });
            Check("CollectionPage universo", () =>
            {
                var id = LocalStore.Instance.Collections.FirstOrDefault(c => c.IsUniverse)?.Id ?? "nao-existe";
                Layout(new CollectionPage(host, id));
            });
            Check("CollectionPage inexistente", () => Layout(new CollectionPage(host, "nao-existe")));
            Check("SettingsPage", () => Layout(new SettingsPage(host)));
            Check("MangaPage", () => Layout(new MangaPage(host, "mangalivre", "blue-lock", false)));

            if (createdUniverseId != null)
            {
                try { LocalStore.Instance.DeleteCollection(createdUniverseId); }
                catch { }
            }

            return Finish(report, failures);
        }

        private static int Finish(StringBuilder report, int failures, string footer = null)
        {
            report.AppendLine();
            report.AppendLine(footer ?? (failures == 0
                ? "TODAS AS TELAS MONTARAM"
                : failures + " TELA(S) FALHARAM"));

            try
            {
                var path = Path.Combine(Path.GetTempPath(), "solo-selftest.txt");
                File.WriteAllText(path, report.ToString(), new UTF8Encoding(false));
            }
            catch
            {
            }

            return failures == 0 ? 0 : 1;
        }
    }
}
