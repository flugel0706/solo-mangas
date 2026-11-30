using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SoloMangas.Shared;

namespace SoloMangasNative
{
    public sealed class LoginPage : UserControl
    {
        private readonly MainWindow _host;
        private readonly StackPanel _root;
        private readonly TextBox _input;
        private readonly Button _loginBtn;
        private readonly TextBlock _feedback;

        public LoginPage(MainWindow host)
        {
            _host = host;
            _root = new StackPanel { Margin = new Thickness(30, 24, 30, 44), MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left };
            _root.Children.Add(Theme.H1("Conta"));
            _root.Children.Add(Theme.Label("A sessão do Mangeek é compartilhada com a versão 1.8.", 13, Theme.Muted));

            _root.Children.Add(Ui.Section("Status"));

            var statusBox = new Border
            {
                Background = Theme.Panel,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18),
            };
            var statusPanel = new StackPanel();
            var session = SourceRegistry.Instance.Session;
            var connected = !string.IsNullOrEmpty(session.Token);
            var name = string.Empty;
            if (connected && session.User.HasValue &&
                session.User.Value.ValueKind == System.Text.Json.JsonValueKind.Object &&
                session.User.Value.TryGetProperty("name", out var n) && n.ValueKind == System.Text.Json.JsonValueKind.String)
                name = n.GetString();

            statusPanel.Children.Add(new TextBlock
            {
                Text = connected ? "Conectado ao Mangeek" : "Não conectado",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = connected ? Theme.Good : Theme.Text,
            });
            statusPanel.Children.Add(new TextBlock
            {
                Text = connected
                    ? (string.IsNullOrWhiteSpace(name) ? "Sessão ativa neste computador." : "Usuário: " + name)
                    : "Entre para acessar favoritos, histórico e progresso sincronizados do Mangeek.",
                FontSize = 12.5,
                Foreground = Theme.Muted,
                Margin = new Thickness(0, 6, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });

            if (connected)
            {
                var logout = Theme.Btn("Sair da conta", "DangerButton");
                logout.HorizontalAlignment = HorizontalAlignment.Left;
                logout.Margin = new Thickness(0, 14, 0, 0);
                logout.Click += (_, _) =>
                {
                    session.Clear();
                    _host.UpdateAccount();
                    _host.Toast("Sessão encerrada.");
                    _host.ShowLogin();
                };
                statusPanel.Children.Add(logout);
            }
            statusBox.Child = statusPanel;
            _root.Children.Add(statusBox);

            if (!MangeekApi.IsSecureTransport)
            {
                var warn = new Border
                {
                    Background = Theme.Panel,
                    BorderBrush = Theme.Accent2,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(14),
                    Margin = new Thickness(0, 12, 0, 0),
                };
                warn.Child = new TextBlock
                {
                    Text = "A conexão com o Mangeek não usa TLS neste servidor. O token pode ser lido em redes " +
                           "compartilhadas. Use uma rede confiável ou ligue \"Exigir HTTPS\" em Configurações " +
                           "quando o servidor oferecer https://.",
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Theme.Accent2,
                    FontSize = 12.5,
                    LineHeight = 19,
                };
                _root.Children.Add(warn);
            }

            _root.Children.Add(Ui.Section("Entrar"));

            var help = new TextBlock
            {
                Text = "Clique em Entrar com Google: a janela do app abre o Google, você escolhe a conta e o login conclui sozinho. " +
                       "Se preferir, o campo abaixo aceita o link mangeek://oauth/google/..., o token JWT ou o código 4/... do Google.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = Theme.Muted,
                FontSize = 12.5,
                LineHeight = 19,
                Margin = new Thickness(0, 0, 0, 12),
            };
            _root.Children.Add(help);

            _input = new TextBox
            {
                Height = 118,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalContentAlignment = VerticalAlignment.Top,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(12, 10, 12, 10),
            };
            _root.Children.Add(_input);

            var actions = new WrapPanel { Margin = new Thickness(0, 12, 0, 10) };

            var google = Theme.Btn("Entrar com Google", "PrimaryButton");
            google.Margin = new Thickness(0, 0, 10, 8);
            System.Windows.Automation.AutomationProperties.SetAutomationId(google, "login-google");
            google.Click += async (_, _) =>
            {
                google.IsEnabled = false;
                google.Content = "Abrindo…";
                try
                {
                    var consent = await SourceRegistry.Instance.Mangeek.ConsentUrlAsync();
                    Log.Write("login: consent ok");

                    var login = LoginWindow.Prompt(_host, consent);
                    Log.Write("login: janela raw=" + (login.Raw != null) + " erro=" + (login.Error ?? "-") +
                              " indisponivel=" + login.Unavailable);

                    if (login.Unavailable)
                    {
                        Process.Start(new ProcessStartInfo(consent) { UseShellExecute = true });
                        _feedback.Foreground = Theme.Accent2;
                        _feedback.Text = "O navegador interno não está disponível neste Windows. " +
                                         "Conclua o login no navegador e cole o link abaixo em Entrar com link.";
                        return;
                    }

                    if (!string.IsNullOrWhiteSpace(login.Error))
                    {
                        _feedback.Foreground = Theme.Accent2;
                        _feedback.Text = login.Error;
                        return;
                    }

                    if (string.IsNullOrWhiteSpace(login.Raw)) return;

                    _feedback.Foreground = Theme.Muted;
                    _feedback.Text = "Concluindo o login…";

                    var name = await OAuthReturn.CompleteAsync(login.Raw);

                    _host.UpdateAccount();
                    _host.Toast(string.IsNullOrWhiteSpace(name) ? "Login concluído." : "Login concluído: " + name);
                    _host.ShowLogin();
                }
                catch (Exception ex)
                {
                    _feedback.Foreground = Theme.Accent2;
                    _feedback.Text = ex.Message;
                    Log.Write("login: falhou " + ex.Message);
                }
                finally
                {
                    google.IsEnabled = true;
                    google.Content = "Entrar com Google";
                }
            };
            actions.Children.Add(google);

            _loginBtn = Theme.Btn("Entrar com link", "GhostButton");
            _loginBtn.Margin = new Thickness(0, 0, 10, 8);
            System.Windows.Automation.AutomationProperties.SetAutomationId(_loginBtn, "login-paste");
            _loginBtn.Click += async (_, _) => await DoLoginAsync();
            actions.Children.Add(_loginBtn);

            _root.Children.Add(actions);

            _feedback = new TextBlock
            {
                Foreground = Theme.Muted,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0),
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(_feedback, "login-feedback");
            _root.Children.Add(_feedback);

            Content = Ui.Scroll(_root);
        }

        private async System.Threading.Tasks.Task DoLoginAsync()
        {
            var text = (_input.Text ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                _host.Toast("Cole o token, o link ou o código do Google.", true);
                return;
            }
            _loginBtn.IsEnabled = false;
            _loginBtn.Content = "Validando…";            _feedback.Text = string.Empty;
            try
            {
                var result = await SourceRegistry.Instance.Mangeek.LoginSmartAsync(text);
                _host.UpdateAccount();
                var warning = result != null && result.TryGetValue("warning", out var w) ? Convert.ToString(w) : null;
                if (!string.IsNullOrWhiteSpace(warning))
                {
                    _feedback.Foreground = Theme.Accent2;
                    _feedback.Text = warning;
                }
                else
                {
                    _feedback.Foreground = Theme.Good;
                    _feedback.Text = "Sessão salva com sucesso.";
                }
                _host.Toast("Login concluído.");
                _host.ShowLogin();
            }
            catch (Exception ex)
            {
                _feedback.Foreground = Theme.Accent2;
                _feedback.Text = ex.Message;
            }
            finally
            {
                _loginBtn.IsEnabled = true;
                _loginBtn.Content = "Entrar com link";
            }
        }
    }
}
