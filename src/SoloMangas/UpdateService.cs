using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace SoloMangasNative
{
    /// <summary>Manifesto de atualizacao ja resolvido (versao, arquivo, hash e notas).</summary>
    public sealed class UpdateInfo
    {
        public string Version { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Sha256 { get; set; } = string.Empty;
        public long Size { get; set; }
        public string Notes { get; set; } = string.Empty;
        public string Manifest { get; set; } = string.Empty;
        public Version Parsed { get; set; } = new Version(0, 0, 0);
    }

    /// <summary>
    /// Atualizacao portatil: le um update.json (URL, pasta local ou arquivo ao
    /// lado do exe), baixa o novo executavel, confere o SHA-256 e troca o exe
    /// em uso por meio de uma segunda instancia do proprio app (--apply-update).
    /// </summary>
    public static class UpdateService
    {
        private const string ManifestName = "update.json";

        /// <summary>
        /// Manifesto oficial da release mais recente. Serve de origem quando nao ha
        /// nada configurado nem update.json ao lado do executavel.
        /// </summary>
        public const string OfficialManifestUrl =
            "https://github.com/flugel0706/solo-mangas/releases/latest/download/update.json";

        private static readonly HttpClient Http = CreateHttp();

        // Chave publica RSA-2048 que assina o manifesto. A privada fica fora do
        // repositorio (%APPDATA%\SoloMangas\update-signing-key.dpapi) e e usada
        // por scripts/sign-update.ps1. Sem assinatura valida, o app recusa.
        private const string UpdatePublicKeyXml =
            "<RSAKeyValue><Modulus>ue9d9lh0VpstukUFxIZbXJ8YMBCn2bfRG6WDlY2nkcateO2mmrZ4Bad6m0rjhY07P+/0COoLBNBqcbK9J0NqSuKRnsCYBReScHR9KvgzGHxlTVj7UAU74LuaiQzJoOB4vA57xxP4zHFrcG42pNxhpekUHhTrq8mzp+w7LsJPFrXh/7rfpq0kksZSR4RuFV0V7xCp5yeEK4p+Wwdr9/qlxvukcOotocjSnBqu7YPGbGWlPhOmK8mmM0YiYG5hOyIMpdBP3VznTSy2/bu9pgaYBhlm/Be+9CuODDqFmy95EFwdCegdk6qRuhs3w6X45KjR+a1LxLvhtz10un4Qs6lZLQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        // ------------------------------------------------------------------
        // Versao / caminhos
        // ------------------------------------------------------------------

        public static Version CurrentVersion
        {
            get
            {
                var v = typeof(UpdateService).Assembly.GetName().Version ?? new Version(2, 6, 0, 0);
                return Normalize(v);
            }
        }

        public static string CurrentLabel =>
            CurrentVersion.Major + "." + CurrentVersion.Minor + "." + CurrentVersion.Build;

        public static string TargetExe =>
            Environment.ProcessPath ??
            Process.GetCurrentProcess().MainModule?.FileName ??
            string.Empty;

        public static string UpdateDir =>
            Path.Combine(Path.GetTempPath(), "SoloMangas-update");

        // ------------------------------------------------------------------
        // Verificacao
        // ------------------------------------------------------------------

        /// <summary>
        /// Busca e valida o manifesto. O parametro <paramref name="source"/> aceita
        /// uma URL http(s), uma pasta local/rede, o caminho de um .json ou vazio
        /// para usar o update.json que fica ao lado do executavel.
        /// </summary>
        public static async Task<UpdateInfo> CheckAsync(string source, CancellationToken ct)
        {
            var manifest = ResolveManifest(source);

            if (IsHttp(manifest) && !IsHttps(manifest))
                throw new Exception("Atualizações por HTTP não são permitidas. Use uma URL HTTPS.");

            string json;

            if (IsHttp(manifest))
            {
                using var resp = await Http.GetAsync(AddCacheBuster(manifest), HttpCompletionOption.ResponseContentRead, ct)
                    .ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                    throw new Exception("O servidor respondeu HTTP " + (int)resp.StatusCode +
                        " ao buscar o manifesto de atualizacao.\n\nConfira a URL em Configuracoes > Atualizacoes.");
                json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            }
            else
            {
                if (!File.Exists(manifest))
                    throw new Exception("Manifesto de atualizacao nao encontrado em:\n" + manifest +
                        "\n\nColoque o update.json ao lado do executavel ou informe a URL do manifesto em Configuracoes > Atualizacoes.");
                json = await File.ReadAllTextAsync(manifest, ct).ConfigureAwait(false);
            }

            var signature = await ReadSignatureAsync(manifest, ct).ConfigureAwait(false);
            if (!VerifyManifestSignature(json, signature))
                throw new Exception("A assinatura do manifesto de atualizacao nao confere. " +
                    "A atualizacao foi recusada.\n\nO update.json precisa ser publicado junto do update.json.sig.");

            var info = ParseManifest(json, manifest);

            if (string.IsNullOrWhiteSpace(info.Url))
                throw new Exception("O manifesto nao informa o arquivo da nova versao (campo \"url\").");

            info.Url = ResolveUrl(info.Url, manifest);
            return info;
        }

        private static async Task<string> ReadSignatureAsync(string manifest, CancellationToken ct)
        {
            var signaturePath = manifest + ".sig";

            if (IsHttp(signaturePath))
            {
                using var resp = await Http.GetAsync(AddCacheBuster(signaturePath), HttpCompletionOption.ResponseContentRead, ct)
                    .ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                    throw new Exception("Assinatura do manifesto nao encontrada (HTTP " + (int)resp.StatusCode + ").\n\n" +
                        "Publique o update.json.sig junto do update.json.");
                return (await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false)).Trim();
            }

            if (!File.Exists(signaturePath))
                throw new Exception("Assinatura do manifesto nao encontrada em:\n" + signaturePath);

            return (await File.ReadAllTextAsync(signaturePath, ct).ConfigureAwait(false)).Trim();
        }

        private static bool VerifyManifestSignature(string json, string signatureBase64)
        {
            if (string.IsNullOrWhiteSpace(json) || string.IsNullOrWhiteSpace(signatureBase64))
                return false;

            try
            {
                var doc = XDocument.Parse(UpdatePublicKeyXml);
                var modulus = Convert.FromBase64String(doc.Root.Element("Modulus").Value);
                var exponent = Convert.FromBase64String(doc.Root.Element("Exponent").Value);

                using var rsa = RSA.Create();
                rsa.ImportParameters(new RSAParameters { Modulus = modulus, Exponent = exponent });

                var signature = Convert.FromBase64String(signatureBase64);
                return rsa.VerifyData(
                    Encoding.UTF8.GetBytes(json),
                    signature,
                    HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1);
            }
            catch
            {
                return false;
            }
        }

        private static UpdateInfo ParseManifest(string json, string manifest)
        {
            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(json, new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip,
                });
            }
            catch (JsonException)
            {
                throw new Exception("O manifesto de atualizacao esta em formato JSON invalido.");
            }

            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    throw new Exception("O manifesto de atualizacao precisa ser um objeto JSON.");

                var map = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in root.EnumerateObject()) map[p.Name] = p.Value;

                string Text(string name)
                {
                    if (!map.TryGetValue(name, out var el)) return string.Empty;
                    return el.ValueKind switch
                    {
                        JsonValueKind.String => el.GetString() ?? string.Empty,
                        JsonValueKind.Number => el.GetRawText(),
                        _ => string.Empty,
                    };
                }

                long Number(string name)
                {
                    if (!map.TryGetValue(name, out var el)) return 0;
                    if (el.ValueKind == JsonValueKind.Number && el.TryGetInt64(out var n)) return n;
                    if (el.ValueKind == JsonValueKind.String && long.TryParse(el.GetString(), out var s)) return s;
                    return 0;
                }

                var versionText = Text("version").Trim();
                var parsed = ParseVersion(versionText, out var valid);
                if (!valid)
                    throw new Exception("O manifesto nao informa uma versao valida (campo \"version\", ex.: \"2.5.0\").");

                var sha256 = Text("sha256").Trim().Replace(" ", string.Empty);
                if (sha256.Length != 64)
                    throw new Exception("O manifesto nao informa um SHA-256 valido (campo \"sha256\").");

                return new UpdateInfo
                {
                    Version = versionText,
                    Url = Text("url").Trim(),
                    Sha256 = sha256,
                    Size = Number("size"),
                    Notes = Text("notes").Trim(),
                    Manifest = manifest,
                    Parsed = parsed,
                };
            }
        }

        // ------------------------------------------------------------------
        // Download + verificacao de hash
        // ------------------------------------------------------------------

        /// <summary>
        /// Baixa (ou copia) o executavel da nova versao para a pasta temporaria,
        /// confere o SHA-256 do manifesto e devolve o caminho pronto para aplicar.
        /// </summary>
        public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<double> progress, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(info.Sha256) || info.Sha256.Length != 64)
                throw new Exception("Atualizacao sem SHA-256 valido. O download foi recusado.");

            if (IsHttp(info.Url) && !IsHttps(info.Url))
                throw new Exception("O download da atualizacao precisa usar HTTPS.");

            var dir = UpdateDir;
            Directory.CreateDirectory(dir);
            CleanupOldFiles(dir);

            var name = "Solo-Mangas-" + info.Parsed.ToString(3) + ".exe";
            var dest = Path.Combine(dir, name);
            var tmp = dest + ".part";

            if (File.Exists(dest) && HashMatches(dest, info.Sha256))
            {
                progress?.Report(1);
                return dest;
            }

            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            try { if (File.Exists(dest)) File.Delete(dest); } catch { }

            if (IsHttp(info.Url))
            {
                using var resp = await Http.GetAsync(info.Url, HttpCompletionOption.ResponseHeadersRead, ct)
                    .ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                    throw new Exception("O download da versao " + info.Version + " falhou (HTTP " +
                        (int)resp.StatusCode + ").");

                var total = resp.Content.Headers.ContentLength ?? info.Size;
                await using var input = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    done += read;
                    if (total > 0) progress?.Report(Math.Min(1.0, (double)done / total));
                }
            }
            else
            {
                if (!File.Exists(info.Url))
                    throw new Exception("O arquivo da versao " + info.Version + " nao foi encontrado em:\n" + info.Url);
                progress?.Report(0.05);
                await using var input = File.OpenRead(info.Url);
                await using var output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
                await input.CopyToAsync(output, 81920, ct).ConfigureAwait(false);
                progress?.Report(1);
            }

            var hash = Sha256File(tmp);
            if (!hash.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(tmp); } catch { }
                throw new Exception("O arquivo baixado nao confere com o SHA-256 do manifesto.\n\n" +
                    "Esperado: " + info.Sha256 + "\nObtido: " + hash +
                    "\n\nA atualizacao foi cancelada.");
            }

            File.Move(tmp, dest);
            progress?.Report(1);
            return dest;
        }

        // ------------------------------------------------------------------
        // Troca do executavel em uso
        // ------------------------------------------------------------------

        /// <summary>
        /// Abre uma segunda instancia do novo exe com "--apply-update &lt;alvo&gt; &lt;pid&gt;".
        /// Ela espera o app atual fechar, substitui o arquivo e reabre o programa.
        /// </summary>
        public static bool LaunchApplier(string newExe, out string error)
        {
            error = null;
            var target = TargetExe;
            if (string.IsNullOrEmpty(target) || !File.Exists(target))
            {
                error = "Nao foi possivel localizar o executavel atual do Solo Mangas.";
                return false;
            }

            if (!CanWriteToFolder(Path.GetDirectoryName(target)))
            {
                error = "A pasta do executavel nao permite escrita:\n" + Path.GetDirectoryName(target) +
                    "\n\nMova o Solo Mangas para Documentos, Area de Trabalho ou outra pasta sua e tente de novo.";
                return false;
            }

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = newExe,
                    Arguments = "--apply-update \"" + target + "\" " + Environment.ProcessId,
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(newExe) ?? UpdateDir,
                };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                error = "Nao foi possivel iniciar o aplicador da atualizacao: " + ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Modo aplicador (roda na nova versao, a partir da pasta temporaria):
        /// espera o processo antigo sair, copia a si mesmo sobre o alvo e reabre.
        /// </summary>
        public static void ApplyUpdateAndExit(string target, int parentPid)
        {
            // So substitui um executavel do proprio Solo Mangas que ja existe.
            // Sem isso, "--apply-update" copiaria o exe sobre qualquer arquivo.
            if (!LooksLikeSoloMangas(target))
            {
                try
                {
                    Directory.CreateDirectory(UpdateDir);
                    File.WriteAllText(Path.Combine(UpdateDir, "alvo-recusado.txt"),
                        DateTime.Now.ToString("s") + " - alvo recusado: " + target,
                        new UTF8Encoding(false));
                }
                catch { }
                return;
            }

            try
            {
                var self = TargetExe;

                if (!string.IsNullOrEmpty(self) &&
                    !string.Equals(self, target, StringComparison.OrdinalIgnoreCase))
                {
                    if (parentPid > 0 && parentPid != Environment.ProcessId)
                    {
                        var deadline = DateTime.UtcNow.AddSeconds(90);
                        while (DateTime.UtcNow < deadline && IsAlive(parentPid))
                            Thread.Sleep(300);
                    }

                    Exception last = null;
                    var copied = false;
                    for (var i = 0; i < 120 && !copied; i++)
                    {
                        try
                        {
                            File.Copy(self, target, true);
                            copied = true;
                        }
                        catch (Exception ex)
                        {
                            last = ex;
                            Thread.Sleep(400);
                        }
                    }

                    if (!copied)
                    {
                        Directory.CreateDirectory(UpdateDir);
                        File.WriteAllText(Path.Combine(UpdateDir, "falha-ao-aplicar.txt"),
                            DateTime.Now.ToString("s") + " - nao foi possivel substituir " + target +
                            ": " + last?.Message, new UTF8Encoding(false));
                        return;
                    }
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = target,
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(target),
                });
            }
            catch
            {
                // O aplicador roda sem interface: falhas ficam registradas ou sao silenciosas.
            }
            finally
            {
                Environment.Exit(0);
            }
        }

        // ------------------------------------------------------------------
        // Utilitarios
        // ------------------------------------------------------------------

        private static HttpClient CreateHttp()
        {
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "SoloMangas-Updater/2.6");
            return http;
        }

        private static Version Normalize(Version v) =>
            new Version(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build), Math.Max(0, v.Revision));

        private static Version ParseVersion(string text, out bool ok)
        {
            ok = false;
            if (string.IsNullOrWhiteSpace(text)) return new Version(0, 0, 0);
            var clean = text.Trim();
            if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase)) clean = clean.Substring(1);
            if (clean.IndexOf('.') < 0) return new Version(0, 0, 0);
            if (!Version.TryParse(clean, out var v)) return new Version(0, 0, 0);
            ok = true;
            return Normalize(v);
        }

        private static bool IsHttp(string s) =>
            s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            s.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        private static bool IsHttps(string s) =>
            s.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        private static string AddCacheBuster(string url) =>
            url + (url.Contains("?") ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks;

        private static string ResolveManifest(string source)
        {
            source = (source ?? string.Empty).Trim();

            if (source.Length == 0)
            {
                var exeDir = Path.GetDirectoryName(TargetExe);
                if (string.IsNullOrEmpty(exeDir)) exeDir = AppContext.BaseDirectory;
                var local = Path.Combine(exeDir, ManifestName);

                // Pasta portatil com update.json proprio continua tendo prioridade;
                // sem ele, cai na release oficial. Quem baixa o .exe solto nunca
                // teria como saber que existe versao nova.
                return File.Exists(local) ? local : OfficialManifestUrl;
            }

            if (IsHttp(source))
            {
                if (source.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return source;
                return source.TrimEnd('/') + "/" + ManifestName;
            }

            if (source.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                return Path.GetFullPath(source);
            return Path.Combine(Path.GetFullPath(source), ManifestName);
        }

        private static string ResolveUrl(string url, string manifest)
        {
            url = (url ?? string.Empty).Trim();
            if (url.Length == 0) return string.Empty;

            if (IsHttp(url))
            {
                if (!IsHttps(url))
                    throw new Exception("O arquivo da atualizacao precisa usar HTTPS.");
                return url;
            }

            if (IsHttp(manifest))
            {
                if (Uri.TryCreate(new Uri(manifest, UriKind.Absolute), url, out var abs))
                {
                    if (abs.Scheme != Uri.UriSchemeHttps)
                        throw new Exception("O arquivo da atualizacao precisa usar HTTPS.");
                    return abs.ToString();
                }
                return url;
            }

            if (Path.IsPathRooted(url)) return url;

            var dir = Path.GetDirectoryName(manifest) ?? ".";
            return Path.GetFullPath(Path.Combine(dir, url));
        }

        private static bool HashMatches(string file, string expected)
        {
            if (string.IsNullOrEmpty(expected)) return false;
            try { return Sha256File(file).Equals(expected, StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        private static string Sha256File(string path)
        {
            using var sha = SHA256.Create();
            using var fs = File.OpenRead(path);
            return Convert.ToHexString(sha.ComputeHash(fs));
        }

        private static bool CanWriteToFolder(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir)) return false;
                var probe = Path.Combine(dir, ".solo-update-test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool LooksLikeSoloMangas(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
                if (!string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase)) return false;

                var info = FileVersionInfo.GetVersionInfo(path);
                return string.Equals(info.ProductName, "Solo Mangás", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(info.OriginalFilename, "SoloMangas.exe", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsAlive(int pid)
        {
            try
            {
                var p = Process.GetProcessById(pid);
                return !p.HasExited;
            }
            catch
            {
                return false;
            }
        }

        private static void CleanupOldFiles(string dir)
        {
            try
            {
                foreach (var f in Directory.GetFiles(dir, "Solo-Mangas-*.exe"))
                    if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-7))
                        File.Delete(f);
            }
            catch
            {
            }
        }
    }
}
