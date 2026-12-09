using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using SoloMangas.Shared;

namespace SoloMangasNative
{
    /// <summary>
    /// Retorno automatico do login do Google.
    ///
    /// O backend responde o callback com "302 Location: mangeek://oauth/google/&lt;jwt&gt;".
    /// Sem um handler registrado, o navegador mostra erro e o usuario precisa copiar
    /// o link. Aqui o esquema mangeek:// e registrado em HKCU (sem admin), o Windows
    /// abre este executavel com a URL e a instancia que ja esta aberta recebe o link
    /// por named pipe, valida no /me e grava a sessao.
    /// </summary>
    public static class OAuthReturn
    {
        public const string Scheme = "mangeek";
        public const string ActivateMessage = "activate";

        private const string MutexName = "SoloMangas.SingleInstance";
        private const string PipeName = "SoloMangas.OAuth";

        private static Mutex _mutex;
        private static Action<string> _handler;

        // ------------------------------------------------------------------
        // Argumentos
        // ------------------------------------------------------------------
        /// <summary>
        /// Devolve a URL de retorno vinda por linha de comando, se houver.
        /// Aceita "--oauth-callback &lt;url&gt;", "mangeek://..." e o callback https.
        /// </summary>
        public static string FindCallback(string[] args)
        {
            if (args == null) return null;

            for (var i = 0; i < args.Length; i++)
            {
                var value = (args[i] ?? string.Empty).Trim().Trim('"');
                if (value.Length == 0) continue;

                if (string.Equals(value, "--oauth-callback", StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length) return (args[i + 1] ?? string.Empty).Trim().Trim('"');
                    continue;
                }

                if (value.StartsWith(Scheme + "://", StringComparison.OrdinalIgnoreCase))
                    return value;

                if (value.IndexOf("/oauth/google/callback", StringComparison.OrdinalIgnoreCase) >= 0)
                    return value;
            }

            return null;
        }

        // ------------------------------------------------------------------
        // Registro do esquema mangeek:// (por usuario, sem elevacao)
        // ------------------------------------------------------------------
        public static void RegisterProtocol()
        {
            try
            {
                var exe = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exe)) return;

                var command = "\"" + exe + "\" --oauth-callback \"%1\"";

                using var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + Scheme);
                if (key == null) return;

                key.SetValue(string.Empty, "URL:Solo Mangas OAuth");
                key.SetValue("URL Protocol", string.Empty);

                using (var icon = key.CreateSubKey("DefaultIcon"))
                    icon?.SetValue(string.Empty, "\"" + exe + "\",0");

                using (var open = key.CreateSubKey(@"shell\open\command"))
                    open?.SetValue(string.Empty, command);
            }
            catch
            {
                // sem acesso ao registro: o login por colagem continua funcionando
            }
        }

        // ------------------------------------------------------------------
        // Instancia unica
        // ------------------------------------------------------------------
        /// <summary>
        /// Tenta ser a instancia principal. Devolve false quando ja existe outra.
        /// </summary>
        public static bool ClaimInstance()
        {
            try
            {
                // O autoteste roda ao lado do app aberto: SOLO_MUTEX troca o nome
                // da instancia para nao esbarrar na janela do usuario.
                var nome = Environment.GetEnvironmentVariable("SOLO_MUTEX");
                if (string.IsNullOrWhiteSpace(nome)) nome = MutexName;

                _mutex = new Mutex(true, nome, out var created);

                if (created) return true;

                // Mutex abandonado (a instancia anterior morreu sem liberar):
                // assume a posse em vez de ficar sem app nenhum.
                try
                {
                    if (_mutex.WaitOne(0)) return true;
                }
                catch (AbandonedMutexException)
                {
                    return true;
                }

                _mutex.Dispose();
                _mutex = null;
                return false;
            }
            catch
            {
                return true;
            }
        }

        /// <summary>Entrega uma mensagem para a instancia que ja esta aberta.</summary>
        public static bool SendToRunning(string message, int timeoutMs = 2500)
        {
            if (string.IsNullOrWhiteSpace(message)) return false;

            var deadline = Environment.TickCount64 + timeoutMs;

            while (Environment.TickCount64 < deadline)
            {
                try
                {
                    using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
                    client.Connect(500);

                    using var writer = new StreamWriter(client, new UTF8Encoding(false)) { AutoFlush = true };
                    writer.WriteLine(message);
                    return true;
                }
                catch
                {
                    Thread.Sleep(150);
                }
            }

            return false;
        }

        /// <summary>Fica escutando o pipe e entrega cada mensagem no thread de UI.</summary>
        public static void StartListener(Action<string> onMessage)
        {
            if (onMessage == null) return;
            _handler = onMessage;

            var thread = new Thread(ListenLoop)
            {
                IsBackground = true,
                Name = "solo-oauth-return",
            };
            thread.Start();
        }

        private static void ListenLoop()
        {
            while (true)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.None);

                    server.WaitForConnection();

                    using var reader = new StreamReader(server, new UTF8Encoding(false));
                    var line = reader.ReadLine();

                    if (!string.IsNullOrWhiteSpace(line))
                        _handler?.Invoke(line.Trim());
                }
                catch
                {
                    Thread.Sleep(250);
                }
            }
        }

        // ------------------------------------------------------------------
        // Conclusao do login
        // ------------------------------------------------------------------
        /// <summary>
        /// Troca a URL de retorno (JWT direto ou code do Google) pela sessao,
        /// validando no servidor antes de gravar. Devolve o nome do usuario.
        /// </summary>
        public static async Task<string> CompleteAsync(string raw)
        {
            var text = (raw ?? string.Empty).Trim().Trim('"');
            if (text.Length == 0)
                throw new Exception("Link de retorno vazio.");

            var api = SourceRegistry.Instance.Mangeek;

            var jwt = MangeekApi.ExtractJwt(text);

            if (string.IsNullOrEmpty(jwt))
            {
                var code = ExtractCode(text);
                if (string.IsNullOrEmpty(code))
                    throw new Exception("O link de retorno nao tem a sessao nem o codigo do Google.");

                jwt = await api.ExchangeCodeAsync(code).ConfigureAwait(false);
            }

            if (string.IsNullOrEmpty(jwt))
                throw new Exception("O servidor nao devolveu uma sessao valida.");

            var result = await api.LoginWithTokenAsync(jwt).ConfigureAwait(false);
            return UserName(result);
        }

        private static string ExtractCode(string text)
        {
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)) return null;

            var query = uri.Query.TrimStart('?');
            if (query.Length == 0) return null;

            foreach (var pair in query.Split('&'))
            {
                var idx = pair.IndexOf('=');
                if (idx <= 0) continue;

                if (!string.Equals(Uri.UnescapeDataString(pair.Substring(0, idx)), "code", StringComparison.Ordinal))
                    continue;

                return Uri.UnescapeDataString(pair.Substring(idx + 1));
            }

            return null;
        }

        private static string UserName(System.Collections.Generic.Dictionary<string, object> result)
        {
            if (result == null || !result.TryGetValue("user", out var user)) return null;

            if (user is JsonElement el && el.ValueKind == JsonValueKind.Object &&
                el.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String)
                return name.GetString();

            return null;
        }
    }
}
