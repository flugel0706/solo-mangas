using System;
using System.Collections.Generic;

namespace SoloMangasNative
{
    /// <summary>
    /// Guarda a primeira página do catálogo de cada fonte por alguns minutos.
    /// Trocar de fonte e voltar refazia o download inteiro — com o RebManga
    /// lento isso custa dezenas de segundos para mostrar a mesma tela.
    /// O botão "Atualizar" ignora o cache.
    /// </summary>
    internal static class CatalogCache
    {
        private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);
        private static readonly Dictionary<string, (DateTime At, CatalogResult Result)> Map =
            new Dictionary<string, (DateTime At, CatalogResult Result)>(StringComparer.OrdinalIgnoreCase);
        private static readonly object Gate = new object();

        private static string KeyOf(string source, bool adult) => source + "|" + (adult ? "18" : "sfw");

        public static bool TryGet(string source, bool adult, out CatalogResult result)
        {
            result = null;
            lock (Gate)
            {
                if (!Map.TryGetValue(KeyOf(source, adult), out var hit)) return false;
                if (DateTime.UtcNow - hit.At > Ttl)
                {
                    Map.Remove(KeyOf(source, adult));
                    return false;
                }
                result = hit.Result;
                return result != null && result.Items != null;
            }
        }

        public static void Put(string source, bool adult, CatalogResult result)
        {
            if (result == null || result.Items == null) return;
            lock (Gate)
            {
                // Cache pequeno e descartável: não vale crescer sem limite.
                if (Map.Count > 24) Map.Clear();
                Map[KeyOf(source, adult)] = (DateTime.UtcNow, result);
            }
        }

        public static void Clear()
        {
            lock (Gate) Map.Clear();
        }
    }
}
