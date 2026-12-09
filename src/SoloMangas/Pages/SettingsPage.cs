using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using SoloMangas.Shared;

namespace SoloMangasNative
{
    public sealed class SettingsPage : UserControl, IAdultAware
    {
        private readonly MainWindow _host;
        private readonly StackPanel _sourcesPanel = new StackPanel();
        private readonly Dictionary<string, Row> _sourceRows = new Dictionary<string, Row>(StringComparer.Ordinal);
        private Button _adultBtn;

        /// <summary>Linha de configuracao com titulo, descricao e area de acoes.</summary>
        private sealed class Row
        {
            public Border Box { get; }
            public TextBlock Subtitle { get; }
            public StackPanel Actions { get; } = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };

            public Row(string title, string subtitle)
            {
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var texts = new StackPanel();
                texts.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text });
                Subtitle = new TextBlock
                {
                    Text = subtitle,
                    FontSize = 11.5,
                    Foreground = Theme.Muted,
                    Margin = new Thickness(0, 3, 14, 0),
                    TextWrapping = TextWrapping.Wrap,
                };
                texts.Children.Add(Subtitle);
                Grid.SetColumn(texts, 0);
                grid.Children.Add(texts);
                Grid.SetColumn(Actions, 1);
                grid.Children.Add(Actions);

                Box = new Border
                {
                    Background = Theme.Panel,
                    BorderBrush = Theme.Line,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(14, 12, 14, 12),
                    Margin = new Thickness(0, 0, 0, 10),
                    Child = grid,
                };
            }
        }

        public SettingsPage(MainWindow host)
        {
            _host = host;
            var root = new StackPanel { Margin = new Thickness(34, 26, 34, 46) };
            root.Children.Add(Theme.H1("Configurações"));
            root.Children.Add(new TextBlock
            {
                Text = "Preferências locais do Solo Mangás " + UpdateService.CurrentLabel,
                FontSize = 13,
                Foreground = Theme.Muted,
                Margin = new Thickness(2, 2, 0, 0),
            });
            root.Children.Add(new Border
            {
                Height = 1,
                Margin = new Thickness(0, 16, 0, 0),
                Background = new LinearGradientBrush(Theme.AccentColor, Colors.Transparent, new Point(0, 0), new Point(1, 0)),
            });

            root.Children.Add(Ui.Section("Aparência"));

            var themeRow = new Row("Tema",
                "Sangue & aço é o visual clássico, preto e vermelho; Azul marinho usa arte noturna de fundo, " +
                "azul profundo e acento azul-claro; Natal vermelho usa uma foto de inverno, vermelho profundo, " +
                "dourado e neve caindo na janela. O tema novo é aplicado ao reiniciar o app.");
            var swatches = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
            };
            foreach (var c in new[] { Theme.AccentColor, Theme.Accent2Color, Theme.Panel2Color })
            {
                swatches.Children.Add(new Border
                {
                    Width = 14,
                    Height = 14,
                    CornerRadius = new CornerRadius(4),
                    Background = new SolidColorBrush(c),
                    BorderBrush = Theme.Line,
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 4, 0),
                });
            }
            themeRow.Actions.Children.Add(swatches);
            var themeBtn = Theme.Btn(Theme.Name, "SoftButton");
            System.Windows.Automation.AutomationProperties.SetAutomationId(themeBtn, "theme-switch");
            themeBtn.Click += (_, _) =>
            {
                var s = LocalStore.Instance.Settings;
                var next = Theme.Next(s.Theme);
                s.Theme = next;
                LocalStore.Instance.Save();
                themeBtn.Content = Theme.LabelOf(next);

                var answer = MessageBox.Show(
                    "Tema alterado para \"" + Theme.LabelOf(next) + "\".\n\n" +
                    "Reiniciar o Solo Mangás agora para aplicar?",
                    "Solo Mangás " + UpdateService.CurrentLabel, MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer == MessageBoxResult.Yes) RestartApp();
            };
            themeRow.Actions.Children.Add(themeBtn);
            root.Children.Add(themeRow.Box);

            var snowRow = new Row("Neve do tema Natal",
                "Flocos caindo na janela enquanto o tema Natal vermelho estiver ativo. " +
                "Desligue para deixar só a imagem de fundo, sem animação. Vale na hora, sem reiniciar.");
            var snowBtn = Theme.Btn(LocalStore.Instance.Settings.NatalSnow ? "Ativada" : "Desativada",
                LocalStore.Instance.Settings.NatalSnow ? "SoftButton" : "GhostButton");
            snowBtn.Click += (_, _) =>
            {
                var on = !LocalStore.Instance.Settings.NatalSnow;
                _host.SetSnowEnabled(on);
                LocalStore.Instance.Save();
                snowBtn.Content = on ? "Ativada" : "Desativada";
                snowBtn.Style = (Style)Application.Current.Resources[on ? "SoftButton" : "GhostButton"];
                if (on && !Theme.IsNatal)
                {
                    _host.Toast("A neve aparece quando o tema Natal vermelho estiver ativo.");
                }
            };
            snowRow.Actions.Children.Add(snowBtn);
            root.Children.Add(snowRow.Box);

            var motionRow = new Row("Movimento",
                "Entrada dos cards em onda e deslize curto ao trocar de página. " +
                "Cada efeito dura menos de 300 ms e vale na hora, sem reiniciar.");
            var motionBtn = Theme.Btn(LocalStore.Instance.Settings.Motion ? "Ligado" : "Desligado",
                LocalStore.Instance.Settings.Motion ? "SoftButton" : "GhostButton");
            motionBtn.Click += (_, _) =>
            {
                var on = !LocalStore.Instance.Settings.Motion;
                LocalStore.Instance.Settings.Motion = on;
                LocalStore.Instance.Save();
                Theme.SetMotion(on);
                motionBtn.Content = on ? "Ligado" : "Desligado";
                motionBtn.Style = (Style)Application.Current.Resources[on ? "SoftButton" : "GhostButton"];
                _host.Toast(on ? "Movimento ligado." : "Movimento desligado: o app fica estático.");
            };
            motionRow.Actions.Children.Add(motionBtn);
            root.Children.Add(motionRow.Box);

            root.Children.Add(Ui.Section("Catálogo"));

            var adultRow = new Row("Conteúdo +18",
                "Mostra obras adultas nas fontes normais e libera as fontes exclusivamente +18. " +
                "O botão ＋18 da barra lateral alterna isso de qualquer tela.");
            _adultBtn = Theme.Btn(LocalStore.Instance.Settings.Adult ? "Ativado" : "Desativado",
                LocalStore.Instance.Settings.Adult ? "SoftButton" : "GhostButton");
            _adultBtn.Click += (_, _) => _host.ToggleAdult();
            adultRow.Actions.Children.Add(_adultBtn);
            root.Children.Add(adultRow.Box);

            var titleRow = new Row("Título preferido", "Português ou original, quando a fonte oferece os dois.");
            var titleBtn = Theme.Btn(LocalStore.Instance.Settings.TitlePreference == "original" ? "Original" : "Português", "GhostButton");
            titleBtn.Click += (_, _) =>
            {
                var s = LocalStore.Instance.Settings;
                s.TitlePreference = s.TitlePreference == "original" ? "pt" : "original";
                LocalStore.Instance.Save();
                titleBtn.Content = s.TitlePreference == "original" ? "Original" : "Português";
            };
            titleRow.Actions.Children.Add(titleBtn);
            root.Children.Add(titleRow.Box);

            var globalRow = new Row("Busca global", "Consulta todas as fontes de uma vez e agrupa obras com o mesmo título.");
            var globalBtn = Theme.Btn(LocalStore.Instance.Settings.GlobalSearch ? "Ativada" : "Desativada",
                LocalStore.Instance.Settings.GlobalSearch ? "SoftButton" : "GhostButton");
            globalBtn.Click += (_, _) =>
            {
                LocalStore.Instance.Settings.GlobalSearch = !LocalStore.Instance.Settings.GlobalSearch;
                LocalStore.Instance.Save();
                var on = LocalStore.Instance.Settings.GlobalSearch;
                globalBtn.Content = on ? "Ativada" : "Desativada";
                globalBtn.Style = (Style)Application.Current.Resources[on ? "SoftButton" : "GhostButton"];
            };
            globalRow.Actions.Children.Add(globalBtn);
            root.Children.Add(globalRow.Box);

            root.Children.Add(Ui.Section("Leitor"));

            var continuousRow = new Row("Leitura contínua", "Emenda o próximo capítulo no fim do atual, sem trocar de tela.");
            var continuousBtn = Theme.Btn(LocalStore.Instance.Settings.ContinuousRead ? "Ativado" : "Desativado",
                LocalStore.Instance.Settings.ContinuousRead ? "SoftButton" : "GhostButton");
            continuousBtn.Click += (_, _) =>
            {
                LocalStore.Instance.Settings.ContinuousRead = !LocalStore.Instance.Settings.ContinuousRead;
                LocalStore.Instance.Save();
                var on = LocalStore.Instance.Settings.ContinuousRead;
                continuousBtn.Content = on ? "Ativado" : "Desativado";
                continuousBtn.Style = (Style)Application.Current.Resources[on ? "SoftButton" : "GhostButton"];
            };
            continuousRow.Actions.Children.Add(continuousBtn);
            root.Children.Add(continuousRow.Box);

            var widthRow = new Row("Largura da página", "Compacta, confortável ou ampla. Automática acompanha o tamanho da janela.");
            var widthBtn = Theme.Btn(WidthLabel(), "GhostButton");
            widthBtn.Click += (_, _) =>
            {
                var s = LocalStore.Instance.Settings;
                s.ReaderWidth = (s.ReaderWidth + 1) % 4;
                LocalStore.Instance.Save();
                widthBtn.Content = WidthLabel();
            };
            widthRow.Actions.Children.Add(widthBtn);
            root.Children.Add(widthRow.Box);

            var modeRow = new Row("Modo de leitura", "Webtoon rola sem parar; página a página avança uma tela por vez.");
            var modeBtn = Theme.Btn(ReaderModeLabel(), "GhostButton");
            modeBtn.Click += (_, _) =>
            {
                var s = LocalStore.Instance.Settings;
                s.ReaderMode = s.ReaderMode == "page" ? "webtoon" : "page";
                LocalStore.Instance.Save();
                modeBtn.Content = ReaderModeLabel();
            };
            modeRow.Actions.Children.Add(modeBtn);
            root.Children.Add(modeRow.Box);

            var chapterOrderRow = new Row("Ordem dos capítulos",
                "Como a lista abre na página da obra. O botão de ordem dentro da obra continua alternando na hora.");
            var chapterOrderBtn = Theme.Btn(ChapterOrderLabel(), "GhostButton");
            System.Windows.Automation.AutomationProperties.SetAutomationId(chapterOrderBtn, "chapter-order");
            chapterOrderBtn.Click += (_, _) =>
            {
                var s = LocalStore.Instance.Settings;
                s.ChapterOrderDesc = !s.ChapterOrderDesc;
                LocalStore.Instance.Save();
                chapterOrderBtn.Content = ChapterOrderLabel();
            };
            chapterOrderRow.Actions.Children.Add(chapterOrderBtn);
            root.Children.Add(chapterOrderRow.Box);

            root.Children.Add(Ui.Section("Biblioteca"));

            var libraryRow = new Row("Verificar novidades ao iniciar",
                "Consulta os favoritos em segundo plano e mostra na barra lateral quantos capítulos saíram.");
            var libraryBtn = Theme.Btn(LocalStore.Instance.Settings.CheckLibraryOnStartup ? "Ativado" : "Desativado",
                LocalStore.Instance.Settings.CheckLibraryOnStartup ? "SoftButton" : "GhostButton");
            libraryBtn.Click += (_, _) =>
            {
                var s = LocalStore.Instance.Settings;
                s.CheckLibraryOnStartup = !s.CheckLibraryOnStartup;
                LocalStore.Instance.Save();
                var on = s.CheckLibraryOnStartup;
                libraryBtn.Content = on ? "Ativado" : "Desativado";
                libraryBtn.Style = (Style)Application.Current.Resources[on ? "SoftButton" : "GhostButton"];
            };
            libraryRow.Actions.Children.Add(libraryBtn);
            root.Children.Add(libraryRow.Box);

            var notifyRow = new Row("Avisar no Windows",
                "Mostra um aviso da bandeja quando a verificação encontra capítulos novos. " +
                "Desligado, a novidade aparece só dentro do app.");
            var notifyBtn = Theme.Btn(LocalStore.Instance.Settings.NotifyNewChapters ? "Ativado" : "Desativado",
                LocalStore.Instance.Settings.NotifyNewChapters ? "SoftButton" : "GhostButton");
            notifyBtn.Click += (_, _) =>
            {
                var s = LocalStore.Instance.Settings;
                s.NotifyNewChapters = !s.NotifyNewChapters;
                LocalStore.Instance.Save();
                var on = s.NotifyNewChapters;
                notifyBtn.Content = on ? "Ativado" : "Desativado";
                notifyBtn.Style = (Style)Application.Current.Resources[on ? "SoftButton" : "GhostButton"];
            };
            notifyRow.Actions.Children.Add(notifyBtn);
            root.Children.Add(notifyRow.Box);

            var scanRow = new Row("Intervalo da verificação",
                "De quanto em quanto tempo o app consulta os favoritos sozinho ao abrir.");
            var scanBtn = Theme.Btn(ScanIntervalLabel(), "GhostButton");
            scanBtn.Click += (_, _) =>
            {
                var s = LocalStore.Instance.Settings;
                s.LibraryScanHours = NextScanInterval(s.LibraryScanHours);
                LocalStore.Instance.Save();
                scanBtn.Content = ScanIntervalLabel();
            };
            scanRow.Actions.Children.Add(scanBtn);
            root.Children.Add(scanRow.Box);

            root.Children.Add(Ui.Section("Dados"));

            var dataRow = new Row("Pasta de dados", LocalStore.Instance.DataDir);
            var openFolder = Theme.Btn("Abrir pasta", "GhostButton");
            openFolder.Click += (_, _) =>
            {
                try
                {
                    Directory.CreateDirectory(LocalStore.Instance.DataDir);
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + LocalStore.Instance.DataDir + "\"") { UseShellExecute = true });
                }
                catch (Exception ex) { _host.Toast(ex.Message, true); }
            };
            dataRow.Actions.Children.Add(openFolder);
            root.Children.Add(dataRow.Box);

            var backupRow = new Row("Backup dos dados", "Exporta favoritos, coleções, histórico, posições e preferências em um arquivo .json.");
            var backup = Theme.Btn("Exportar backup", "GhostButton");
            backup.Click += (_, _) =>
            {
                var dlg = new SaveFileDialog
                {
                    Title = "Salvar backup do Solo Mangás",
                    FileName = "solo-mangas-backup-" + DateTime.Now.ToString("yyyy-MM-dd") + ".json",
                    Filter = "Backup JSON (*.json)|*.json|Todos os arquivos (*.*)|*.*",
                    DefaultExt = ".json",
                    AddExtension = true,
                };
                if (dlg.ShowDialog() != true) return;
                try
                {
                    LocalStore.Instance.Flush();
                    File.Copy(LocalStore.Instance.StoreFile, dlg.FileName, true);
                    _host.Toast("Backup salvo em " + Path.GetFileName(dlg.FileName) + ".");
                }
                catch (Exception ex)
                {
                    _host.Toast("Falha ao exportar: " + ex.Message, true);
                }
            };
            backupRow.Actions.Children.Add(backup);
            root.Children.Add(backupRow.Box);

            var cacheRow = new Row("Cache de imagens", ImageLoader.DiskCacheSize() + " MB em disco — capas e páginas carregam mais rápido.");
            var clearCache = Theme.Btn("Limpar cache", "GhostButton");
            clearCache.Click += (_, _) =>
            {
                var n = ImageLoader.ClearDiskCache();
                cacheRow.Subtitle.Text = ImageLoader.DiskCacheSize() + " MB em disco — capas e páginas carregam mais rápido.";
                _host.Toast("Cache limpo: " + n + " arquivo(s) removido(s).");
            };
            cacheRow.Actions.Children.Add(clearCache);
            root.Children.Add(cacheRow.Box);

            var historyRow = new Row("Histórico de leitura", LocalStore.Instance.History.Count + " obra(s) no histórico.");
            var clearHistory = Theme.Btn("Limpar histórico", "DangerButton");
            clearHistory.Click += (_, _) =>
            {
                var answer = MessageBox.Show("Apagar todo o histórico de leitura?", "Solo Mangás",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
                LocalStore.Instance.ClearHistory();
                _host.Toast("Histórico limpo.");
            };
            historyRow.Actions.Children.Add(clearHistory);
            root.Children.Add(historyRow.Box);

            var favRow = new Row("Favoritos", LocalStore.Instance.Favorites.Count + " obra(s) salva(s).");
            var clearFav = Theme.Btn("Limpar favoritos", "DangerButton");
            clearFav.Click += (_, _) =>
            {
                var answer = MessageBox.Show("Remover todas as obras dos favoritos?", "Solo Mangás",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
                foreach (var f in LocalStore.Instance.Favorites.ToList())
                    LocalStore.Instance.RemoveFavorite(f.Source, f.Id);
                _host.Toast("Favoritos limpos.");
            };
            favRow.Actions.Children.Add(clearFav);
            root.Children.Add(favRow.Box);

            var importRow = new Row("Restaurar backup",
                "Importa favoritos, histórico, capítulos lidos, posições e pesquisas de um " +
                "arquivo exportado. O que já existe é mantido, sem duplicar.");
            var import = Theme.Btn("Importar backup", "GhostButton");
            import.Click += (_, _) =>
            {
                var dlg = new OpenFileDialog
                {
                    Title = "Escolher backup do Solo Mangás",
                    Filter = "Backup JSON (*.json)|*.json|Todos os arquivos (*.*)|*.*",
                    DefaultExt = ".json",
                    CheckFileExists = true,
                };
                if (dlg.ShowDialog() != true) return;
                try
                {
                    var result = LocalStore.Instance.ImportBackup(dlg.FileName);
                    historyRow.Subtitle.Text = LocalStore.Instance.History.Count + " obra(s) no histórico.";
                    favRow.Subtitle.Text = LocalStore.Instance.Favorites.Count + " obra(s) salva(s).";
                    _host.Toast("Backup importado: " + result.Favorites + " favorito(s), " +
                        result.History + " no histórico, " + result.Read + " lido(s), " +
                        result.Positions + " posição(ões), " + result.Collections + " item(ns) em coleções.", false);
                }
                catch (Exception ex)
                {
                    _host.Toast("Falha ao importar: " + ex.Message, true);
                }
            };
            importRow.Actions.Children.Add(import);
            root.Children.Add(importRow.Box);

            root.Children.Add(Ui.Section("Atualizações"));

            var versionRow = new Row("Versão instalada",
                "Solo Mangás " + UpdateService.CurrentLabel + " — verifique se há uma versão mais nova publicada.");
            var checkBtn = Theme.Btn("Verificar atualizações", "SoftButton");
            System.Windows.Automation.AutomationProperties.SetAutomationId(checkBtn, "update-check");
            checkBtn.Click += (_, _) =>
            {
                var w = new UpdateWindow(_host);
                w.ShowDialog();
            };
            versionRow.Actions.Children.Add(checkBtn);
            root.Children.Add(versionRow.Box);

            var startRow = new Row("Verificar ao iniciar",
                "Consulta a origem em segundo plano ao abrir o app e avisa quando houver atualização.");
            var startBtn = Theme.Btn(LocalStore.Instance.Settings.CheckUpdatesOnStartup ? "Ativado" : "Desativado",
                LocalStore.Instance.Settings.CheckUpdatesOnStartup ? "SoftButton" : "GhostButton");
            System.Windows.Automation.AutomationProperties.SetAutomationId(startBtn, "update-startup");
            startBtn.Click += (_, _) =>
            {
                LocalStore.Instance.Settings.CheckUpdatesOnStartup = !LocalStore.Instance.Settings.CheckUpdatesOnStartup;
                LocalStore.Instance.Save();
                var on = LocalStore.Instance.Settings.CheckUpdatesOnStartup;
                startBtn.Content = on ? "Ativado" : "Desativado";
                startBtn.Style = (Style)Application.Current.Resources[on ? "SoftButton" : "GhostButton"];
            };
            startRow.Actions.Children.Add(startBtn);
            root.Children.Add(startRow.Box);

            var sourceRow = new Row("Origem das atualizações",
                "URL do update.json, pasta local ou de rede. Vazio usa o update.json ao lado do executável ou, se ele não existir, a release oficial.");
            var sourceBox = new TextBox
            {
                Text = LocalStore.Instance.Settings.UpdateSource,
                Width = 330,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Ex.: https://seusite.com/solo/update.json ou D:\\SoloMangas",
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(sourceBox, "update-source");
            sourceBox.TextChanged += (_, _) =>
            {
                LocalStore.Instance.Settings.UpdateSource = sourceBox.Text.Trim();
                LocalStore.Instance.SaveSoon();
            };
            sourceRow.Actions.Children.Add(sourceBox);
            root.Children.Add(sourceRow.Box);

            root.Children.Add(Ui.Section("Segurança"));

            var httpsRow = new Row("Exigir HTTPS para a conta",
                "Com o modo ligado, o token nunca é enviado quando a API está em http://. " +
                "O servidor atual do Mangeek não responde em 443; ligue quando houver TLS.");
            var httpsBtn = Theme.Btn(LocalStore.Instance.Settings.RequireHttps ? "Ativado" : "Desativado",
                LocalStore.Instance.Settings.RequireHttps ? "SoftButton" : "GhostButton");
            System.Windows.Automation.AutomationProperties.SetAutomationId(httpsBtn, "security-require-https");
            httpsBtn.Click += (_, _) =>
            {
                var on = !LocalStore.Instance.Settings.RequireHttps;
                LocalStore.Instance.Settings.RequireHttps = on;
                MangeekApi.AllowInsecureTransport = !on;
                LocalStore.Instance.Save();
                httpsBtn.Content = on ? "Ativado" : "Desativado";
                httpsBtn.Style = (Style)Application.Current.Resources[on ? "SoftButton" : "GhostButton"];
            };
            httpsRow.Actions.Children.Add(httpsBtn);
            root.Children.Add(httpsRow.Box);

            var apiRow = new Row("Servidor da API",
                "Base do Mangeek. Vazio usa o padrão. Troque para https:// quando o servidor oferecer TLS.");
            var apiBox = new TextBox
            {
                Text = LocalStore.Instance.Settings.ApiBase,
                Width = 330,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Ex.: https://api.exemplo.com/api/v2/pt",
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(apiBox, "security-api-base");
            apiBox.TextChanged += (_, _) =>
            {
                var value = apiBox.Text.Trim();
                LocalStore.Instance.Settings.ApiBase = value;
                try
                {
                    MangeekApi.ConfigureBase(value);
                }
                catch
                {
                    // texto ainda invalido: mantem a base anterior
                }
                LocalStore.Instance.SaveSoon();
            };
            apiRow.Actions.Children.Add(apiBox);
            root.Children.Add(apiRow.Box);

            root.Children.Add(Ui.Section("Fontes"));
            root.Children.Add(_sourcesPanel);
            BuildSources();

            root.Children.Add(Ui.Section("Sobre"));
            root.Children.Add(new TextBlock
            {
                Text = "Solo Mangás " + UpdateService.CurrentLabel + " — aplicativo nativo em C# / WPF (.NET 8).\n" +
                       "Interface em WPF; o WebView2 do Windows é usado só na janela de login do Google.\n" +
                       "Temas: Sangue & aço (visual clássico, preto e vermelho), Azul marinho (arte noturna de fundo, " +
                       "azul profundo e acento azul-claro) e Natal vermelho (foto de inverno, vermelho profundo e neve), " +
                       "trocáveis em Configurações > Aparência.\n" +
                       "Novidades da 2.11.0: universos e coleções — obras de uma mesma franquia ficam ligadas " +
                       "por relação (principal, sequência, prequel, spin-off, paralela, alternativa, adaptação) " +
                       "e ordenadas por lançamento, cronologia, recomendação ou ordem própria, com página da " +
                       "franquia e banner. As obras continuam as mesmas da biblioteca. " +
                       "Novidades da 2.10.0: o app verifica os favoritos em segundo plano e avisa quando sai capítulo " +
                       "novo — selo na barra lateral, na obra e nos capítulos, com aviso opcional do Windows; " +
                       "coleções pessoais independentes dos favoritos, com backup; filtros e ordenação em Favoritos " +
                       "e Histórico; e o tema Call of Duty deu lugar ao Azul marinho. " +
                       "Novidades da 2.9.9: quem baixa só o executável passou a receber atualização — " +
                       "sem origem configurada e sem update.json ao lado do exe, o app consulta a release " +
                       "oficial, e a assinatura RSA do manifesto agora vai junto da release (antes faltava, " +
                       "e o app recusava a atualização). " +
                       "Novidades da 2.9.8: o catálogo de cada fonte também parou de repetir obra ao carregar " +
                       "mais (era só a tela inicial), o RebManga reaproveita o nonce em vez de baixar a home " +
                       "inteira a cada página, o store.json é gravado de forma atômica (queda no meio não corrompe " +
                       "histórico nem favoritos), falhas inesperadas passam a ser registradas em crash.log, " +
                       "host de imagens que não responde sai de cena por 4 minutos em vez de travar a grade, " +
                       "as capas aparecem inteiras com fundo desfocado, a home ganhou botão \"Tentar de novo\" e " +
                       "voltar a uma fonte já visitada usa cache de 5 minutos. " +
                       "Da 2.9.7: as fontes +18 pararam de repetir obras ao rolar — o RebManga passou a " +
                       "paginar pelo próprio botão \"carregar mais\" (o site ignora ?page=) e a grade descarta obra " +
                       "repetida entre páginas; os banners de anúncio do HQ Desejo não viram mais obra nem " +
                       "\"Página não encontrada\" no histórico; o RebManga, que não publica sinopse, diz isso em vez " +
                       "de exibir o texto de SEO; e capa ou página em WebP que o Windows recusava agora é decodificada " +
                       "pelo ImageMagick. " +
                       "Da 2.9.6: tema Natal vermelho com papel de parede e neve caindo, " +
                       "duas fontes novas em português no modo +18 (Tia Manhwa e HQ Desejo), " +
                       "a Ler Mangá saiu por domínio morto e os capítulos do GoMangas voltaram a abrir. " +
                       "Novidades da 2.9.5: o login do Google abre numa janela do app e conclui sozinho — o retorno " +
                       "é interceptado antes da rede, então não depende do TLS do servidor nem de copiar link. " +
                       "Novidades da 2.9.4: o login com Google volta sozinho para o app — o navegador devolve o " +
                       "callback mangeek:// e a sessão é concluída sem copiar link. " +
                       "Novidades da 2.9.3: correções de segurança — o login só é salvo depois de validado no servidor, " +
                       "a sessão fica criptografada com DPAPI, o backup tem limite de tamanho, o update exige HTTPS " +
                       "e assinatura RSA do manifesto, e links externos só abrem em http(s). " +
                       "Novidades da 2.9.2: duas fontes novas em português, Suki Mangás e GoMangas. " +
                       "O leitor ficou mais rápido: a lista de páginas fica em cache, as primeiras páginas " +
                       "baixam junto com a tela e o próximo capítulo já vem pré-carregado. " +
                       "Da 2.9.1: fontes em inglês removidas — o app trabalha somente com fontes em português. " +
                       "A MangaDex voltou a listar apenas obras e capítulos em pt-br. " +
                       "Da 2.9: teste de saúde de cada fonte em Configurações e busca global que repete a fonte que falhou. " +
                       "A MangaDex espaça as requisições, respeita o Retry-After e repete até três vezes.\n" +
                       "Da 2.8.1: as capas voltam a carregar enquanto a grade rola, sem ficar " +
                       "presas na letra inicial, e continuam sob demanda para poupar memória.\n" +
                       "Da 2.8: tema Call of Duty com papel de parede real, restauração de backup " +
                       "pelo próprio app, capítulos com ordem por tela e ajustes de legibilidade no leitor.\n" +
                       "Fontes: Mangeek, Manhastro, MangaDex, MangaFlix, MangaLivre, " +
                       "Suki Mangás e GoMangas, todas em português. " +
                       "Com o modo +18 ligado entram Hanami Heaven, HQ Brasa, Melhor Hentai, MangaDex +18, " +
                       "Tia Manhwa e HQ Desejo, também em português. A busca global consulta todas as fontes visíveis e agrupa títulos repetidos.\n" +
                       "Da 2.7: capas em cache, carregamento sob demanda, busca global progressiva e tela inicial repaginada.\n" +
                       "Da 2.6: a página inicial da Mangeek carrega o catálogo completo conforme você rola.\n" +
                       "Da 2.5: verificação de atualizações, download com conferência de SHA-256 " +
                       "e troca automática do executável — o app fecha, se atualiza e reabre sozinho.\n\n" +
                       Theme.WallpaperCredit,
                TextWrapping = TextWrapping.Wrap,
                Foreground = Theme.Muted,
                FontSize = 13,
                LineHeight = 21,
                MaxWidth = 760,
            });

            Content = Ui.Scroll(root);
        }

        /// <summary>Reabre o aplicativo para aplicar o tema salvo.</summary>
        private void RestartApp()
        {
            try
            {
                var exe = UpdateService.TargetExe;
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                {
                    _host.Toast("Feche e abra o app para aplicar o tema.");
                    return;
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(exe),
                });
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                _host.Toast("Não foi possível reiniciar: " + ex.Message + ". Abra o app manualmente.", true);
            }
        }

        /// <summary>Modo +18 mudou: atualiza o botão e a lista de fontes visíveis.</summary>
        public void AdultChanged()
        {
            UpdateAdultButton();
            BuildSources();
        }

        private void UpdateAdultButton()
        {
            if (_adultBtn == null) return;
            var on = LocalStore.Instance.Settings.Adult;
            _adultBtn.Content = on ? "Ativado" : "Desativado";
            _adultBtn.Style = (Style)Application.Current.Resources[on ? "SoftButton" : "GhostButton"];
        }

        private void BuildSources()
        {
            _sourcesPanel.Children.Clear();
            _sourceRows.Clear();

            var sources = SourceRegistry.Instance.Enabled(LocalStore.Instance.Settings.Adult).ToList();
            if (sources.Count == 0) return;

            var head = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 8) };
            head.Children.Add(new TextBlock
            {
                Text = sources.Count + " fontes visíveis · o teste consulta o catálogo de cada uma",
                FontSize = 11.5,
                Foreground = Theme.Muted,
                VerticalAlignment = VerticalAlignment.Center,
            });
            var testAll = Theme.Btn("Testar todas", "GhostButton");
            testAll.HorizontalAlignment = HorizontalAlignment.Right;
            testAll.ToolTip = "Consulta todas as fontes agora, em paralelo, e mostra status e tempo";
            testAll.Click += (_, _) => _ = TestAllSourcesAsync(testAll, sources);
            DockPanel.SetDock(testAll, Dock.Right);
            head.Children.Add(testAll);
            _sourcesPanel.Children.Add(head);

            foreach (var src in sources)
            {
                var s = src;
                var title = s.AdultOnly ? s.Name + "  ·  +18" : s.Name;
                var row = new Row(title, s.SupportsLogin ? "Requer login" : s.AdultOnly ? "Somente obras +18" : "Acesso público");

                var test = Theme.Btn("Testar", "GhostButton");
                test.Margin = new Thickness(0, 0, 8, 0);
                test.ToolTip = "Consulta o catálogo agora e mostra status e tempo de resposta";
                test.Click += (_, _) => _ = TestSourceAsync(s, row, test);
                row.Actions.Children.Add(test);

                var open = Theme.Btn("Abrir", "GhostButton");
                open.Click += (_, _) => _host.SetSource(s.Key);
                row.Actions.Children.Add(open);

                _sourceRows[s.Key] = row;
                _sourcesPanel.Children.Add(row.Box);
            }
        }

        /// <summary>
        /// Teste de saúde de uma fonte: mede a resposta do catálogo (15 s de teto)
        /// e escreve o resultado na própria linha, sem pop-up.
        /// </summary>
        private async Task TestSourceAsync(ISource src, Row row, Button button)
        {
            if (button != null) button.IsEnabled = false;
            if (row != null)
            {
                row.Subtitle.Foreground = Theme.Muted;
                row.Subtitle.Text = "Testando…";
            }

            var sw = Stopwatch.StartNew();
            try
            {
                var task = src.CatalogAsync(new SourceQuery
                {
                    Page = 1,
                    Limit = 8,
                    Adult = LocalStore.Instance.Settings.Adult,
                });
                var done = await Task.WhenAny(task, Task.Delay(15000));
                sw.Stop();

                if (done != task)
                {
                    if (row != null)
                    {
                        row.Subtitle.Foreground = Theme.Accent2;
                        row.Subtitle.Text = "Sem resposta em 15 s — a fonte pode estar lenta ou bloqueada.";
                    }
                    return;
                }

                var result = await task;
                var count = result?.Items?.Count ?? 0;
                var total = result?.Total ?? 0;
                if (row != null)
                {
                    row.Subtitle.Foreground = Theme.Muted;
                    row.Subtitle.Text = total > 0
                        ? "OK · " + sw.ElapsedMilliseconds + " ms · " + total + " obras no catálogo"
                        : "OK · " + sw.ElapsedMilliseconds + " ms · " + count + " obra(s) na primeira página";
                }
            }
            catch (Exception ex)
            {
                sw.Stop();
                if (row != null)
                {
                    row.Subtitle.Foreground = Theme.Accent2;
                    row.Subtitle.Text = "Falha em " + sw.ElapsedMilliseconds + " ms: " + ex.Message;
                }
            }
            finally
            {
                if (button != null) button.IsEnabled = true;
            }
        }

        private async Task TestAllSourcesAsync(Button button, List<ISource> sources)
        {
            if (button != null)
            {
                button.IsEnabled = false;
                button.Content = "Testando…";
            }

            try
            {
                var tasks = new List<Task>();
                foreach (var s in sources)
                {
                    _sourceRows.TryGetValue(s.Key, out var row);
                    tasks.Add(TestSourceAsync(s, row, null));
                }
                await Task.WhenAll(tasks);
                _host.Toast("Teste concluído: " + sources.Count + " fontes consultadas.");
            }
            finally
            {
                if (button != null)
                {
                    button.IsEnabled = true;
                    button.Content = "Testar todas";
                }
            }
        }

        private static string WidthLabel()
        {
            switch (LocalStore.Instance.Settings.ReaderWidth)
            {
                case 1: return "Compacta";
                case 2: return "Confortável";
                case 3: return "Ampla";
                default: return "Automática";
            }
        }

        private static string ReaderModeLabel() =>
            LocalStore.Instance.Settings.ReaderMode == "page" ? "Página a página" : "Webtoon";

        private static string ChapterOrderLabel() =>
            LocalStore.Instance.Settings.ChapterOrderDesc ? "Último → 1º" : "1º → último";

        private static readonly int[] ScanIntervals = { 1, 3, 6, 12, 24 };

        private static string ScanIntervalLabel()
        {
            var hours = LocalStore.Instance.Settings.LibraryScanHours;
            if (hours <= 1) return "A cada 1 hora";
            if (hours >= 24) return "Uma vez por dia";
            return "A cada " + hours + " horas";
        }

        private static int NextScanInterval(int current)
        {
            var index = Array.IndexOf(ScanIntervals, current);
            if (index < 0) index = Array.IndexOf(ScanIntervals, 6);
            return ScanIntervals[(index + 1) % ScanIntervals.Length];
        }

    }
}
