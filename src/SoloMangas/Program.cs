using System;
using System.Windows;
using System.Windows.Threading;
using SoloMangas.Shared;

namespace SoloMangasNative
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // Modo aplicador: a nova versao e iniciada a partir da pasta temporaria
            // com "--apply-update <alvo> <pid>" e troca o executavel antigo.
            // O alvo e validado em UpdateService antes de qualquer escrita.
            if (args != null && args.Length >= 3 &&
                string.Equals(args[0], "--apply-update", StringComparison.OrdinalIgnoreCase))
            {
                var pid = 0;
                int.TryParse(args[2], out pid);
                UpdateService.ApplyUpdateAndExit(args[1], pid);
                return;
            }

            // Retorno do login do Google: o navegador chama este exe com
            // "mangeek://oauth/google/<jwt>" (handler registrado em HKCU).
            var callback = OAuthReturn.FindCallback(args);

            // O autoteste nao abre janela nem registra protocolo, entao nao
            // disputa a instancia unica. Ficava preso nela: com o app aberto,
            // "--selftest" entregava a mensagem para a instancia viva e saia
            // com codigo 0 sem testar nada - um verde falso.
            var selfTest = args != null && Array.Exists(args,
                a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase));

            if (!selfTest)
            {
                // Instancia unica: o handler do protocolo nao pode abrir uma segunda
                // janela. A URL (ou um pedido de foco) vai para a instancia aberta.
                var primary = OAuthReturn.ClaimInstance();
                if (!primary && OAuthReturn.SendToRunning(callback ?? OAuthReturn.ActivateMessage))
                    return;
            }

            var app = new Application
            {
                ShutdownMode = ShutdownMode.OnMainWindowClose,
            };

            app.DispatcherUnhandledException += (_, e) =>
            {
                Log.Crash("interface", e.Exception);
                MessageBox.Show("Ocorreu um erro inesperado:\n\n" + e.Exception.Message,
                    "Solo Mangás " + UpdateService.CurrentLabel, MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true;
            };

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                Log.Crash("appdomain", e.ExceptionObject as Exception);

            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                Log.Crash("task", e.Exception);
                e.SetObserved();
            };

            // O tema e escolhido nas configuracoes e precisa estar carregado
            // antes de criar pinceis, estilos e a janela principal.
            LocalStore.Instance.Load();

            // Transporte da conta: a base pode ser trocada por https:// quando o
            // servidor oferecer TLS; "Exigir HTTPS" bloqueia o envio do token em claro.
            MangeekApi.AllowInsecureTransport = !LocalStore.Instance.Settings.RequireHttps;
            if (!string.IsNullOrWhiteSpace(LocalStore.Instance.Settings.ApiBase))
            {
                try { MangeekApi.ConfigureBase(LocalStore.Instance.Settings.ApiBase); }
                catch { /* base invalida salva: mantem o padrao */ }
            }

            Theme.Init(app);
            SourceRegistry.Instance.Session.Load();

            // Monta as telas sem abrir janela. Usado pelo script de verificacao
            // para garantir que nenhuma pagina quebra na construcao.
            if (selfTest)
            {
                Environment.ExitCode = SelfTest.Run();
                return;
            }

            var window = new MainWindow();
            app.MainWindow = window;
            window.Show();

            // Registra o esquema mangeek:// e escuta o retorno do navegador.
            OAuthReturn.RegisterProtocol();
            OAuthReturn.StartListener(message =>
                window.Dispatcher.BeginInvoke(new Action(() => window.HandleOAuthUrl(message))));

            if (!string.IsNullOrEmpty(callback))
                window.Dispatcher.BeginInvoke(new Action(() => window.HandleOAuthUrl(callback)));

            app.Run();
        }
    }
}
