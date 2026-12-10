using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SoloMangasNative
{
    /// <summary>
    /// Leitura de titulo: raiz da franquia + subtitulo, e a classificacao do
    /// subtitulo numa relacao de universo.
    ///
    /// A regra e conservadora de proposito. "Berserk of Gluttony" nao vira irma
    /// de "Berserk" porque o sufixo sem separador nao e marcador conhecido;
    /// "Solo Leveling Ragnarok", tambem sem separador, so entra quando o grafo
    /// da MangaDex prova a relacao. Nome parecido e autor igual nunca bastam.
    /// </summary>
    public sealed class TitleParts
    {
        public string Original = string.Empty;

        /// <summary>Franquia, com a caixa original: "Solo Leveling".</summary>
        public string Root = string.Empty;

        /// <summary>Raiz dobrada para comparacao: "solo leveling".</summary>
        public string RootKey = string.Empty;

        /// <summary>O que sobra depois da raiz: "Ragnarok", "Novel", "Season 2".</summary>
        public string Segment = string.Empty;
        public string SegmentKey = string.Empty;

        /// <summary>Palavras dobradas do subtitulo.</summary>
        public List<string> Tokens = new List<string>();

        /// <summary>Primeiro numero do subtitulo (romano convertido). Zero quando nao ha.</summary>
        public int Number;

        /// <summary>Formato declarado no titulo: novel, webtoon, colorido...</summary>
        public string Medium = string.Empty;

        /// <summary>Verdadeiro quando o subtitulo veio depois de dois-pontos ou travessao.</summary>
        public bool Separated;

        /// <summary>Conteudo dos parenteses finais: "Novel", "Oficial", "PT-BR".</summary>
        public string Tag = string.Empty;

        /// <summary>Relacao que o titulo sozinho prova. Vazio = nao prova nada.</summary>
        public string Relation = string.Empty;

        public string RelationEvidence = string.Empty;
        public int RelationConfidence;

        /// <summary>Raiz longa o bastante para identificar uma franquia.</summary>
        public bool Usable => RootKey.Length >= 3;
    }

    /// <summary>Regras puras de titulo. Sem rede, sem store: da para provar tudo em teste.</summary>
    public static class UniverseText
    {
        private static readonly string[] Separators = { " :: ", " | ", " ~ ", " \u2014 ", " \u2013 ", " - ", ":" };

        // Marcadores de continuidade. Lista fechada e curta: palavra fora dela
        // nao autoriza associacao, quem decide e o grafo da MangaDex.
        private static readonly string[] PrequelWords =
        {
            "prequel", "prequela", "origin", "origins", "origem", "origens", "before", "antes",
            "zero", "begins", "comeco", "inicio", "flashback", "passado", "year one", "primeiro",
        };

        private static readonly string[] SequelWords =
        {
            "sequel", "sequencia", "continuacao", "continuation", "after", "depois", "next",
            "proximo", "proxima", "returns", "generations", "geracoes", "geracao", "aftermath",
            "shippuden", "zoku", "final", "conclusao", "epilogo",
        };

        private static readonly string[] SpinOffWords =
        {
            "spinoff", "spin off", "gaiden", "side story", "side stories", "lado b",
            "historia secundaria", "historias secundarias",
        };

        private static readonly string[] ParallelWords =
        {
            "parallel", "paralelo", "paralela", "paralelas", "historia paralela",
            "historias paralelas", "mesmo tempo", "same time", "durante",
        };

        private static readonly string[] AlternativeWords =
        {
            "alternative", "alternate", "alternativo", "alternativa", "another", "outra historia",
            "remake", "reboot", "retelling", "releitura", "reimaginada", "versao alternativa",
        };

        private static readonly string[] MediumWords =
        {
            "novel", "novela", "novelas", "webtoon", "webtoons", "manhwa", "manhwas", "manhua",
            "manhuas", "manga", "mangas", "comic", "comics", "anime", "adaptation", "adaptacao",
            "color", "colored", "colour", "colorido", "colorida", "digital", "official", "oficial",
        };

        private static readonly string[] ExtraWords =
        {
            "extra", "extras", "oneshot", "one shot", "special", "especial", "bonus", "omake",
            "anthology", "antologia", "artbook", "guidebook", "guia", "fanbook", "ilustracoes",
            "doujinshi", "preserialization", "prototype", "piloto", "pilot", "prologo",
        };

        private static readonly string[] NumberedWords =
        {
            "season", "temporada", "part", "parte", "partes", "volume", "vol", "book", "livro",
        };

        /// <summary>Le o titulo uma vez e devolve raiz, subtitulo e a relacao que ele prova.</summary>
        public static TitleParts Parse(string title)
        {
            var p = new TitleParts { Original = (title ?? string.Empty).Trim() };
            if (p.Original.Length == 0) return p;

            var text = p.Original;
            var tags = new List<string>();
            while (text.EndsWith(")", StringComparison.Ordinal))
            {
                var open = text.LastIndexOf('(');
                if (open <= 0) break;
                tags.Add(text.Substring(open + 1, text.Length - open - 2).Trim());
                text = text.Substring(0, open).Trim();
            }
            p.Tag = string.Join(" ", tags);

            var cut = -1;
            var cutLength = 0;
            foreach (var separator in Separators)
            {
                var at = text.IndexOf(separator, StringComparison.Ordinal);
                if (at <= 0) continue;
                if (cut < 0 || at < cut) { cut = at; cutLength = separator.Length; }
            }

            if (cut > 0)
            {
                p.Root = text.Substring(0, cut).Trim();
                p.Segment = text.Substring(cut + cutLength).Trim();
                p.Separated = true;
            }
            else
            {
                p.Root = text.Trim();
                p.Segment = string.Empty;

                // Sufixo sem separador: so sai da raiz quando e formato ou
                // continuacao numerada. "Ragnarok" sozinho nao sai.
                var suffix = TrailingSuffix(p.Root);
                if (suffix.Length > 0)
                {
                    var trimmed = p.Root.Substring(0, p.Root.Length - suffix.Length).Trim();
                    if (Fold(trimmed).Length >= 3)
                    {
                        p.Segment = suffix.Trim();
                        p.Root = trimmed;
                    }
                }
            }

            p.RootKey = Fold(p.Root);
            if (p.RootKey.Length < 3)
            {
                // Titulo curto ou com dois-pontos no meio ("Re:Zero"): o titulo
                // inteiro passa a ser a raiz, sem subtitulo.
                p.Root = p.Original;
                p.RootKey = Fold(p.Root);
                p.Segment = string.Empty;
                p.Separated = false;
            }

            p.SegmentKey = Fold(p.Segment);
            p.Tokens = p.SegmentKey.Length == 0
                ? new List<string>()
                : p.SegmentKey.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();

            p.Medium = DetectMedium(p.Tokens, p.Tag);
            p.Number = DetectNumber(p.SegmentKey);

            var relation = Classify(p);
            p.Relation = relation.Item1;
            p.RelationEvidence = relation.Item2;
            p.RelationConfidence = relation.Item3;
            return p;
        }

        private static string TrailingSuffix(string root)
        {
            var words = root.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2) return string.Empty;

            // Formato no fim: "Tales of Demons and Gods Novel".
            var last = Fold(words[words.Length - 1]);
            if (MediumWords.Contains(last) || last == "ptbr" || last == "br")
                return words[words.Length - 1];

            // "Light Novel" tem duas palavras.
            if (words.Length >= 3 && Fold(words[words.Length - 2] + " " + words[words.Length - 1]) == "light novel")
                return words[words.Length - 2] + " " + words[words.Length - 1];

            // Continuacao numerada no fim: "Season 2", "Parte 2", "Vol. 3".
            if (words.Length >= 2)
            {
                var number = NormalizeNumber(words[words.Length - 1]);
                if (number > 0 || IsRoman(words[words.Length - 1]))
                {
                    var before = Fold(words[words.Length - 2]);
                    if (NumberedWords.Contains(before) || before == "vol")
                        return words[words.Length - 2] + " " + words[words.Length - 1];
                }
            }

            // Numero solto no fim: "Solo Leveling 2" -> raiz "Solo Leveling".
            if (words.Length >= 2)
            {
                var lastWord = words[words.Length - 1];
                if (NormalizeNumber(lastWord) >= 2 || IsRoman(Fold(lastWord)))
                    return lastWord;
            }
            return string.Empty;
        }

        private static (string, string, int) Classify(TitleParts p)
        {
            if (p.Tokens.Count == 0)
            {
                if (MediumIn(p.Tag).Length > 0)
                    return (Relations.Adaptation, "mesma historia em outro formato (" + MediumIn(p.Tag) + ")", 60);
                return (Relations.Main, "titulo raiz, sem subtitulo", 100);
            }

            var tokens = p.Tokens;
            var phrase = p.SegmentKey;

            if (HasPhrase(phrase, tokens, PrequelWords))
                return (Relations.Prequel, "subtitulo de prequel: " + p.Segment, 80);

            if (HasPhrase(phrase, tokens, SequelWords))
                return (Relations.Sequel, "subtitulo de continuacao: " + p.Segment, 80);

            var numbered = NumberedWord(tokens);
            if (numbered.Length > 0)
            {
                if (p.Number >= 2)
                    return (Relations.Sequel, numbered + " " + p.Number + " da mesma serie", 80);
                if (p.Number == 1)
                    return (Relations.Main, numbered + " 1 e a propria obra", 70);
                return (Relations.Sequel, "continuacao (" + numbered + ")", 60);
            }

            if (tokens.Count == 1 && (IsRoman(tokens[0]) || IsNumberWord(tokens[0]) ||
                                      Regex.IsMatch(tokens[0], "^\\d{1,3}$")))
            {
                if (p.Number >= 2) return (Relations.Sequel, "numero " + p.Number + " no titulo", 70);
                if (p.Number == 1) return (Relations.Main, "numero 1 no titulo", 60);
                if (p.Number == 0) return (Relations.Prequel, "numero 0 no titulo", 70);
            }

            if (HasPhrase(phrase, tokens, SpinOffWords))
                return (Relations.SpinOff, "subtitulo de spin-off: " + p.Segment, 80);

            if (HasPhrase(phrase, tokens, ParallelWords))
                return (Relations.Parallel, "subtitulo de historia paralela: " + p.Segment, 75);

            if (HasPhrase(phrase, tokens, AlternativeWords))
                return (Relations.Alternative, "subtitulo de versao alternativa: " + p.Segment, 75);

            if (MediumIn(p.Tag).Length > 0)
                return (Relations.Adaptation, "formato declarado no titulo: " + MediumIn(p.Tag), 65);

            if (p.Medium.Length > 0 && TokensAreOnlyMedium(tokens))
                return (Relations.Adaptation, "formato declarado no titulo: " + p.Medium, 70);

            if (HasPhrase(phrase, tokens, ExtraWords))
                return (Relations.Extra, "subtitulo de extra: " + p.Segment, 70);

            if (p.Separated)
                return (Relations.Extra, "subtitulo explicito depois da raiz; relacao a confirmar", 55);

            // Sufixo sem separador e sem marcador conhecido: o titulo nao prova
            // nada. E o caso "Berserk" x "Berserk of Gluttony".
            return (string.Empty, string.Empty, 0);
        }

        private static string NumberedWord(List<string> tokens)
        {
            foreach (var token in tokens)
                if (NumberedWords.Contains(token)) return token;
            return string.Empty;
        }

        private static string DetectMedium(List<string> tokens, string tag)
        {
            var fromTag = MediumIn(tag);
            if (fromTag.Length > 0) return fromTag;
            foreach (var token in tokens)
                if (MediumWords.Contains(token)) return token;
            return string.Empty;
        }

        private static string MediumIn(string tag)
        {
            var key = Fold(tag);
            if (key.Length == 0) return string.Empty;
            foreach (var word in MediumWords)
                if (key.Contains(word)) return word;
            return string.Empty;
        }

        private static bool TokensAreOnlyMedium(List<string> tokens)
        {
            if (tokens.Count == 0) return false;
            foreach (var token in tokens)
                if (!MediumWords.Contains(token) && token != "pt" && token != "br" && token != "ptbr" &&
                    token != "en" && token != "ingles" && token != "espanhol")
                    return false;
            return true;
        }

        private static bool HasPhrase(string phrase, List<string> tokens, string[] words)
        {
            foreach (var word in words)
            {
                if (word.IndexOf(' ') >= 0)
                {
                    if (phrase.Contains(word, StringComparison.Ordinal)) return true;
                }
                else if (tokens.Contains(word))
                {
                    return true;
                }
            }
            return false;
        }

        private static int DetectNumber(string segmentKey)
        {
            if (segmentKey.Length == 0) return 0;
            var match = Regex.Match(segmentKey, "\\d{1,3}");
            if (match.Success && int.TryParse(match.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                return number;

            var tokens = segmentKey.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 1 && IsRoman(tokens[0])) return RomanValue(tokens[0]);
            return 0;
        }

        private static int NormalizeNumber(string word)
        {
            var key = Fold(word);
            if (key.Length == 0) return 0;
            if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                return number;
            return IsRoman(key) ? RomanValue(key) : 0;
        }

        private static bool IsNumberWord(string key) =>
            key == "um" || key == "uma" || key == "one" || key == "dois" || key == "two" ||
            key == "tres" || key == "three" || key == "quatro" || key == "four";

        private static bool IsRoman(string key) =>
            key == "ii" || key == "iii" || key == "iv" || key == "vi" || key == "vii" || key == "viii" ||
            key == "ix" || key == "x";

        private static int RomanValue(string key)
        {
            switch (key)
            {
                case "ii": return 2;
                case "iii": return 3;
                case "iv": return 4;
                case "vi": return 6;
                case "vii": return 7;
                case "viii": return 8;
                case "ix": return 9;
                case "x": return 10;
                default: return 0;
            }
        }

        /// <summary>Minusculas, sem acento e sem pontuacao. Mesma regra do resto do app.</summary>
        public static string Fold(string text) => TitleTools.Fold(text);

        /// <summary>Titulo raiz de uma obra: "Solo Leveling: Ragnarok (Novel)" -> "Solo Leveling".</summary>
        public static string RootOf(string title) => Parse(title).Root;

        /// <summary>Relacao que o titulo prova, ou vazio.</summary>
        public static string RelationOf(string title) => Parse(title).Relation;

        /// <summary>
        /// Verdadeiro quando o titulo (ou o alternativo) pertence a raiz dada e
        /// o subtitulo prova alguma relacao. Prefixo sem marcador nao basta.
        /// </summary>
        public static bool Belongs(string title, string titleAlt, string rootTitle)
        {
            var rootKey = Fold(RootOf(rootTitle));
            if (rootKey.Length < 3) return false;
            return Matches(title, rootKey) || Matches(titleAlt, rootKey);
        }

        private static bool Matches(string title, string rootKey)
        {
            if (string.IsNullOrWhiteSpace(title)) return false;
            var parts = Parse(title);
            if (parts.RootKey != rootKey) return false;
            if (parts.SegmentKey.Length == 0) return true;
            return parts.Relation.Length > 0;
        }

        /// <summary>Aliases dobrados de um par titulo/alternativo.</summary>
        public static List<string> Aliases(string title, string titleAlt)
        {
            var list = new List<string>();
            AddAlias(list, title);
            AddAlias(list, titleAlt);
            return list;
        }

        public static void AddAlias(List<string> list, string title)
        {
            var key = Fold(title);
            if (key.Length > 0 && !list.Contains(key)) list.Add(key);
        }
    }
}
