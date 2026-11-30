using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SoloMangas.Shared
{
    /// <summary>
    /// token JWT + dados do usuario. Persistido em %APPDATA%\MangeekPC\session.json,
    /// importando a sessao da versao anterior (Electron) quando existir.
    ///
    /// 2.9.3: o arquivo passou a ser criptografado com DPAPI (escopo do usuario).
    /// Arquivos antigos em texto puro continuam sendo lidos e sao regravados
    /// criptografados na primeira abertura.
    /// </summary>
    public sealed class SessionStore
    {
        public static SessionStore Instance { get; } = new SessionStore();

        private const string ProtectedPrefix = "DPAPI1:";
        private readonly object _gate = new object();

        public string Token { get; private set; }
        public JsonElement? User { get; private set; }

        public void Load()
        {
            lock (_gate)
            {
                if (TryLoadFile(AppPaths.SessionFile)) return;
                if (TryLoadFile(AppPaths.LegacySessionFile))
                {
                    Save();
                }
            }
        }

        private bool TryLoadFile(string file)
        {
            try
            {
                if (!File.Exists(file)) return false;
                var raw = File.ReadAllText(file);
                var encrypted = raw.StartsWith(ProtectedPrefix, StringComparison.Ordinal);
                var json = encrypted
                    ? Encoding.UTF8.GetString(Unprotect(Convert.FromBase64String(raw.Substring(ProtectedPrefix.Length))))
                    : raw;

                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) return false;
                if (!root.TryGetProperty("token", out var tok) || tok.ValueKind != JsonValueKind.String) return false;

                Token = tok.GetString();
                if (root.TryGetProperty("user", out var u) && u.ValueKind == JsonValueKind.Object)
                    User = u.Clone();
                else
                    User = null;

                // Sessao legada em texto puro: regrava criptografada agora.
                if (!encrypted && !string.IsNullOrWhiteSpace(Token))
                    Save();

                return !string.IsNullOrWhiteSpace(Token);
            }
            catch
            {
                return false;
            }
        }

        public void Set(string token, JsonElement? user)
        {
            lock (_gate)
            {
                Token = token;
                User = user;
                Save();
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                Token = null;
                User = null;
                Save();
            }
        }

        public void Save()
        {
            try
            {
                AppPaths.EnsureDataDir();
                var payload = new { token = Token, user = User };
                var json = JsonSerializer.Serialize(payload);
                var bytes = Protect(Encoding.UTF8.GetBytes(json));
                var text = ProtectedPrefix + Convert.ToBase64String(bytes);
                var tmp = AppPaths.SessionFile + ".tmp";
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                File.Move(tmp, AppPaths.SessionFile, true);
            }
            catch
            {
                // sem permissao de escrita: a sessao continua apenas em memoria
            }
        }

        // ------------------------------------------------------------------
        // DPAPI (CryptProtectData / CryptUnprotectData)
        // ------------------------------------------------------------------
        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int Size;
            public IntPtr Data;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptProtectData(
            ref DataBlob input,
            string description,
            IntPtr entropy,
            IntPtr reserved,
            IntPtr prompt,
            int flags,
            ref DataBlob output);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptUnprotectData(
            ref DataBlob input,
            IntPtr description,
            IntPtr entropy,
            IntPtr reserved,
            IntPtr prompt,
            int flags,
            ref DataBlob output);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);

        private static byte[] Protect(byte[] plain)
        {
            return Transform(plain, protect: true);
        }

        private static byte[] Unprotect(byte[] encrypted)
        {
            return Transform(encrypted, protect: false);
        }

        private static byte[] Transform(byte[] inputBytes, bool protect)
        {
            var input = new DataBlob();
            var output = new DataBlob();
            try
            {
                input.Size = inputBytes.Length;
                input.Data = Marshal.AllocHGlobal(inputBytes.Length);
                Marshal.Copy(inputBytes, 0, input.Data, inputBytes.Length);

                var ok = protect
                    ? CryptProtectData(ref input, "Solo Mangas session", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref output)
                    : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref output);

                if (!ok)
                    throw new Win32Exception(Marshal.GetLastWin32Error());

                var result = new byte[output.Size];
                Marshal.Copy(output.Data, result, 0, output.Size);
                return result;
            }
            finally
            {
                if (output.Data != IntPtr.Zero) LocalFree(output.Data);
                if (input.Data != IntPtr.Zero) Marshal.FreeHGlobal(input.Data);
            }
        }
    }
}
