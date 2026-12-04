using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace SoloMangasNative
{
    /// <summary>
    /// Aviso de capitulos novos no Windows, pelo balao da bandeja. O icone so
    /// aparece depois do primeiro aviso e some quando o app fecha. Se o sistema
    /// recusar (sessao sem bandeja, politica de notificacao), o app segue sem
    /// avisar em vez de quebrar.
    /// </summary>
    internal static class Notify
    {
        private static NotifyIcon _icon;
        private static bool _unavailable;
        private static bool _shutdown;

        /// <summary>Falso quando o sistema recusou a bandeja nesta sessao.</summary>
        public static bool Available => !_unavailable;

        public static void NewChapters(int count, string summary)
        {
            if (count <= 0 || _shutdown) return;
            if (!LocalStore.Instance.Settings.NotifyNewChapters) return;

            try
            {
                var icon = EnsureIcon();
                if (icon == null) return;

                icon.BalloonTipTitle = count == 1 ? "1 capítulo novo" : count + " capítulos novos";
                icon.BalloonTipText = string.IsNullOrWhiteSpace(summary)
                    ? "Seus favoritos têm novidade."
                    : summary;
                icon.BalloonTipIcon = ToolTipIcon.Info;
                icon.ShowBalloonTip(6000);
            }
            catch (Exception ex)
            {
                _unavailable = true;
                Log.Write("notify: " + ex.Message);
            }
        }

        public static void Shutdown()
        {
            try
            {
                // Uma varredura pode terminar depois do fechamento; sem esta
                // trava ela recriaria o icone na bandeja de um app que ja saiu.
                _shutdown = true;
                if (_icon == null) return;
                _icon.Visible = false;
                _icon.Dispose();
                _icon = null;
            }
            catch
            {
            }
        }

        private static NotifyIcon EnsureIcon()
        {
            if (_unavailable || _shutdown) return null;
            if (_icon != null) return _icon;

            try
            {
                var icon = new NotifyIcon
                {
                    Icon = LoadIcon(),
                    Text = "Solo Mangás",
                    Visible = true,
                };
                icon.Click += (_, _) => BringToFront();
                _icon = icon;
                return _icon;
            }
            catch (Exception ex)
            {
                _unavailable = true;
                Log.Write("notify: bandeja indisponível — " + ex.Message);
                return null;
            }
        }

        private static void BringToFront()
        {
            try
            {
                var window = System.Windows.Application.Current?.MainWindow;
                if (window == null) return;
                if (!window.IsVisible) window.Show();
                if (window.WindowState == System.Windows.WindowState.Minimized)
                    window.WindowState = System.Windows.WindowState.Normal;
                window.Activate();
            }
            catch
            {
            }
        }

        private static Icon LoadIcon()
        {
            try
            {
                var exe = Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrEmpty(exe))
                {
                    var extracted = Icon.ExtractAssociatedIcon(exe);
                    if (extracted != null) return extracted;
                }
            }
            catch
            {
            }
            return SystemIcons.Application;
        }
    }
}
