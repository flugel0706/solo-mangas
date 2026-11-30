using System;
using System.IO;

namespace SoloMangasNative
{
    /// <summary>Log simples para diagnostico. Ativo apenas com SOLO_DEBUG=1.</summary>
    public static class Log
    {
        private static readonly bool Enabled =
            Environment.GetEnvironmentVariable("SOLO_DEBUG") == "1";

        private static readonly string FilePath = Path.Combine(Path.GetTempPath(), "solo2.log");
        private static readonly object Gate = new object();

        public static void Write(string message)
        {
            if (!Enabled) return;
            try
            {
                lock (Gate)
                    File.AppendAllText(FilePath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
            }
            catch { }
        }

        /// <summary>
        /// Registra uma falha não tratada. Diferente do log de diagnóstico, este
        /// grava sempre: sem isso um erro em produção só aparece num MessageBox
        /// que fecha e não deixa rastro para investigar.
        /// </summary>
        public static void Crash(string context, Exception error)
        {
            try
            {
                var dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SoloMangas");
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, "crash.log");

                // Mantém o arquivo pequeno: uma falha em laço não pode encher o disco.
                var info = new FileInfo(file);
                if (info.Exists && info.Length > 1024 * 1024)
                {
                    var old = Path.Combine(dir, "crash.old.log");
                    try { File.Delete(old); } catch { }
                    try { File.Move(file, old); } catch { }
                }

                var text = "=== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + context + " ===\r\n" +
                           "versao: " + UpdateService.CurrentLabel + "\r\n" +
                           "so: " + Environment.OSVersion.VersionString + "\r\n" +
                           (error == null ? "(sem excecao)" : error.ToString()) + "\r\n\r\n";
                File.AppendAllText(file, text);
            }
            catch { }
        }
    }
}
