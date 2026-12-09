using System;

namespace SoloMangasNative
{
    /// <summary>
    /// Stub do Log do app para o banco de provas. O MangeekSource chama
    /// Log.Write em seis pontos e, no app, Log mora ao lado do UpdateService —
    /// que puxa WPF e não tem lugar numa medição de console. Aqui a mensagem
    /// só sai com SOLO_LOG=1, para não poluir a tabela de tempos.
    /// </summary>
    internal static class Log
    {
        private static readonly bool Ativo =
            Environment.GetEnvironmentVariable("SOLO_LOG") == "1";

        public static void Write(string message)
        {
            if (Ativo) Console.Error.WriteLine(message);
        }

        public static void Crash(string context, Exception error)
        {
            if (Ativo) Console.Error.WriteLine(context + ": " + error);
        }
    }
}
