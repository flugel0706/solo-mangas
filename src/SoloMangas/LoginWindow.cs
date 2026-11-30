using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using SoloMangas.Shared;

namespace SoloMangasNative
{
    public sealed class LoginWindowResult
    {
        /// <summary>URL de retorno (mangeek:// ou callback com code).</summary>
        public string Raw { get; set; }
        /// <summary>Mensagem para o usuario quando o login falhou.</summary>
        public string Error { get; set; }
        /// <summary>Runtime do WebView2 ausente: use o navegador do sistema.</summary>
        public bool Unavailable { get; set; }
    }

    /// <summary>
    /// Janela do login do Google.
    ///
    /// O consentimento aponta o retorno para
    /// https://geekstations.com.br/api/v1/oauth/google/callback, mas esse host
    /// nao responde na porta 443. Por isso a navegacao e cancelada antes de sair
    /// para a rede: o `code` e lido da propria URL e trocado pelo JWT dentro do
    /// app, sem depender do TLS do servidor.
    /// </summary>
    public sealed class LoginWindow : Window
    {
        private const string CallbackHost = "geekstations.com.br";
        private const string CallbackPath = "/api/v1/oauth/google/callback";

        private readonly WebView2 _web;
        private readonly TextBlock _status;
        private readonly LoginWindowResult _result = new LoginWindowResult();
        private bool _initialized;

        private LoginWindow(string consentUrl)
        {
            Title = "Entrar com Google — Solo Mangás " + UpdateService.CurrentLabel;
            Width = 560;
            Height = 760;
            MinWidth = 420;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Theme.Bg;
            Foreground = Theme.Text;
            FontFamily = new FontFamily("Segoe UI");

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var bar = new Border
            {
                Background = Theme.Panel,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(14, 10, 10, 10),
            };

            var barGrid = new Grid();
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var hint = new TextBlock
            {
                Text = "Escolha a conta do Google. A janela fecha sozinha ao concluir.",
                Foreground = Theme.Muted,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
            };
            Grid.SetColumn(hint, 0);
            barGrid.Children.Add(hint);

            var close = Theme.Btn("Fechar", "GhostButton");
            close.Click += (_, _) => Close();
            Grid.SetColumn(close, 1);
            barGrid.Children.Add(close);

            bar.Child = barGrid;
            Grid.SetRow(bar, 0);
            grid.Children.Add(bar);

            _web = new WebView2 { DefaultBackgroundColor = ToDrawing(Theme.Bg) };
            Grid.SetRow(_web, 1);
            grid.Children.Add(_web);

            _status = new TextBlock
            {
                Text = "Abrindo o navegador interno…",
                Foreground = Theme.Muted,
                FontSize = 12,
                Padding = new Thickness(14, 8, 14, 8),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Grid.SetRow(_status, 2);
            grid.Children.Add(_status);

            Content = grid;

            Loaded += async (_, _) =>
            {
                if (_initialized) return;
                _initialized = true;
                await InitAsync(consentUrl);
            };
        }

        /// <summary>Abre a janela e devolve o que o Google retornou.</summary>
        public static LoginWindowResult Prompt(Window owner, string consentUrl)
        {
            var window = new LoginWindow(consentUrl);
            if (owner != null && owner.IsVisible) window.Owner = owner;
            window.ShowDialog();
            return window._result;
        }

        private async Task InitAsync(string consentUrl)
        {
            try
            {
                AppPaths.EnsureDataDir();

                var env = await CoreWebView2Environment.CreateAsync(null, AppPaths.WebViewLoginData);
                await _web.EnsureCoreWebView2Async(env);

                var core = _web.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.IsSwipeNavigationEnabled = false;

                // O WebView2 se anuncia como Edge; o Google trata alguns navegadores
                // embutidos como inseguros. Um UA de Chrome evita o bloqueio.
                core.Settings.UserAgent = HttpUtil.ChromeUa;

                core.NavigationStarting += OnNavigationStarting;

                // Popups do Google (trocar de conta, termos) ficam na mesma janela.
                core.NewWindowRequested += (_, e) =>
                {
                    e.Handled = true;
                    if (!string.IsNullOrWhiteSpace(e.Uri)) core.Navigate(e.Uri);
                };

                _status.Text = "Carregando o Google…";
                core.Navigate(consentUrl);
            }
            catch (Exception ex)
            {
                Log.Write("login: webview " + ex.GetType().Name + " " + ex.Message);

                if (ex is WebView2RuntimeNotFoundException || IsRuntimeMissing(ex))
                {
                    _result.Unavailable = true;
                    Close();
                    return;
                }

                _result.Error = "Não foi possível abrir a janela de login: " + ex.Message;
                Close();
            }
        }

        private static bool IsRuntimeMissing(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (e.GetType().Name.IndexOf("WebView2RuntimeNotFound", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private void OnNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            var uri = e.Uri ?? string.Empty;

            if (uri.StartsWith("mangeek://", StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
                Complete(uri);
                return;
            }

            if (!IsCallback(uri, out var denied)) return;

            e.Cancel = true;

            if (denied)
            {
                _result.Error = "O login foi cancelado no Google.";
                Close();
                return;
            }

            Complete(uri);
        }

        /// <summary>
        /// Reconhece o retorno do backend. A URL nunca e requisitada: o cancelamento
        /// em NavigationStarting evita a conexao TLS que o servidor nao atende.
        /// </summary>
        private static bool IsCallback(string uri, out bool denied)
        {
            denied = false;

            if (!Uri.TryCreate(uri, UriKind.Absolute, out var u)) return false;
            if (u.Scheme != Uri.UriSchemeHttps && u.Scheme != Uri.UriSchemeHttp) return false;

            if (!u.Host.Equals(CallbackHost, StringComparison.OrdinalIgnoreCase) &&
                !u.Host.Equals("www." + CallbackHost, StringComparison.OrdinalIgnoreCase))
                return false;

            if (!u.AbsolutePath.StartsWith(CallbackPath, StringComparison.OrdinalIgnoreCase))
                return false;

            var query = u.Query ?? string.Empty;

            if (query.IndexOf("code=", StringComparison.Ordinal) >= 0) return true;

            if (query.IndexOf("error=", StringComparison.Ordinal) >= 0)
            {
                denied = true;
                return true;
            }

            return false;
        }

        private void Complete(string raw)
        {
            _result.Raw = raw;
            _status.Text = "Login recebido. Concluindo…";
            Close();
        }

        private static System.Drawing.Color ToDrawing(SolidColorBrush brush)
        {
            var c = brush?.Color ?? Colors.Black;
            return System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);
        }
    }
}
