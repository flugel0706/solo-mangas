using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace SoloMangasNative
{
    /// <summary>
    /// Índice de capítulos em linhas, não em pílulas. Cada linha carrega o
    /// número em corpo grande (alinhado à direita, dígitos tabulares para a
    /// coluna não tremular), o título em corpo secundário, a data e um selo de
    /// estado. O trilho de acento à esquerda marca onde a leitura parou.
    ///
    /// A cabeça de grupo a cada 100 capítulos existe porque ninguém procura
    /// "capítulo 452" rolando 454 itens iguais: procura a faixa e desce.
    /// </summary>
    public static class ChapterIndex
    {
        public const double RowHeight = 46;

        /// <summary>Faixa de 100 a que o capítulo pertence (401 -> 4, 400 -> 3).</summary>
        public static int Bucket(double number) =>
            number <= 0 ? -1 : (int)Math.Floor((number - 1) / 100.0);

        public static string BucketLabel(int bucket) =>
            (bucket * 100 + 1).ToString(CultureInfo.InvariantCulture) + " — " +
            ((bucket + 1) * 100).ToString(CultureInfo.InvariantCulture);

        public static string NumberText(Chapter chapter)
        {
            if (chapter == null || chapter.Number <= 0) return "•";
            return chapter.Number.ToString("0.###", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Uma linha do índice. `resume` vence `isNew`: o capítulo onde a pessoa
        /// parou é a informação mais útil da tela.
        /// </summary>
        public static Button Row(Chapter chapter, bool read, bool isNew, bool resume, Action<Chapter> open)
        {
            var b = new Button { Style = (Style)Application.Current.Resources["ChapterRowButton"] };
            b.Tag = chapter;

            var grid = new Grid { Margin = new Thickness(15, 0, 12, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });

            // Cor carrega o estado: novo em acento, lido apagado, o resto no texto.
            // Um selo por linha só para "NOVO" viraria uma parede de caixinhas
            // quando 40 capítulos chegam de uma vez — a cabeça da faixa já conta.
            var number = new TextBlock
            {
                Text = NumberText(chapter),
                FontSize = chapter.Number > 0 ? 17.5 : 15,
                FontWeight = isNew || resume ? FontWeights.SemiBold : FontWeights.Normal,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 22, 0),
                Foreground = isNew || resume ? Theme.Accent2 : (read ? Theme.Muted : Theme.Text),
            };
            Typography.SetNumeralAlignment(number, FontNumeralAlignment.Tabular);
            Grid.SetColumn(number, 0);
            grid.Children.Add(number);

            var title = new TextBlock
            {
                Text = TitleText(chapter),
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = resume ? Theme.Text : (read ? Theme.Muted : Theme.Text),
            };
            Grid.SetColumn(title, 1);
            grid.Children.Add(title);

            var date = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(chapter.Date) ? "—" : chapter.Date,
                FontSize = 11,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 8, 0),
                Foreground = Theme.Muted,
            };
            Typography.SetNumeralAlignment(date, FontNumeralAlignment.Tabular);
            Grid.SetColumn(date, 2);
            grid.Children.Add(date);

            var mark = BuildMark(read, isNew, resume);
            Grid.SetColumn(mark, 3);
            grid.Children.Add(mark);
            b.Content = grid;

            if (resume)
            {
                b.Background = Theme.AccentSoft;
                b.BorderBrush = Theme.Accent;
            }

            b.ToolTip = BuildTooltip(chapter, read, isNew, resume);
            if (open != null) b.Click += (_, _) => open(chapter);
            return b;
        }

        /// <summary>
        /// Cabeça de faixa: "401 — 500" e o estado daquela centena. É aqui que a
        /// contagem de novos vive; repetir um selo em cada linha só faria ruído.
        /// </summary>
        public static FrameworkElement GroupHeader(int bucket, int unread, int news, bool first)
        {
            var grid = new Grid
            {
                Height = 34,
                Margin = new Thickness(15, 0, 15, 0),
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new TextBlock
            {
                Text = bucket < 0 ? "Sem numeração" : BucketLabel(bucket),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 12, 0),
            };
            Typography.SetNumeralAlignment(label, FontNumeralAlignment.Tabular);
            Grid.SetColumn(label, 0);
            grid.Children.Add(label);

            var rule = new Border
            {
                Height = 1,
                Background = Theme.Line,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0),
            };
            Grid.SetColumn(rule, 1);
            grid.Children.Add(rule);

            // "12 novos" em acento, "55 não lidos" em cinza: dois pesos, duas
            // informações. Uma frase só, toda colorida, não separa as duas.
            var status = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
            };
            if (news > 0)
            {
                status.Children.Add(Seg(news.ToString(CultureInfo.InvariantCulture) +
                                        (news == 1 ? " novo" : " novos"), Theme.Accent2));
                if (unread > 0) status.Children.Add(Seg(" · ", Theme.Muted));
            }
            if (unread > 0)
                status.Children.Add(Seg(unread.ToString(CultureInfo.InvariantCulture) +
                                        (unread == 1 ? " não lido" : " não lidos"), Theme.Muted));
            else
                status.Children.Add(Seg("tudo lido", Theme.Muted));

            Grid.SetColumn(status, 2);
            grid.Children.Add(status);

            // A faixa é uma barra de seção dentro do cartão: fundo Panel3 separa a
            // centena sem precisar de linha desenhada.
            return new Border
            {
                Background = Theme.Panel3,
                Margin = new Thickness(0, first ? 0 : 10, 0, 0),
                Child = grid,
            };
        }

        private static TextBlock Seg(string text, Brush brush) => new TextBlock
        {
            Text = text,
            FontSize = 10.5,
            Foreground = brush,
            VerticalAlignment = VerticalAlignment.Center,
        };

        /// <summary>Título sem o "Capítulo N" redundante, já que o número está em corpo grande.</summary>
        public static string TitleText(Chapter chapter)
        {
            var raw = (chapter?.Title ?? string.Empty).Trim();
            if (raw.Length == 0) return string.Empty;
            if (chapter.Number <= 0) return raw;

            var number = chapter.Number.ToString("0.###", CultureInfo.InvariantCulture);
            var candidates = new[]
            {
                "Capítulo " + number, "Capitulo " + number, "Cap. " + number,
                "Chapter " + number, "Ch. " + number, "Capítulo" + number, "Cap" + number,
            };
            foreach (var prefix in candidates)
            {
                if (!raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                var rest = raw.Substring(prefix.Length).TrimStart(' ', '—', '-', '–', ':', '·', '|', '.');
                return rest.Trim();
            }
            return raw;
        }

        private static FrameworkElement BuildMark(bool read, bool isNew, bool resume)
        {
            if (resume) return Chip("AQUI", Theme.Accent2, Theme.AccentLine, Theme.AccentSoft);
            return new Border { Width = 1 };
        }

        private static FrameworkElement Chip(string text, Brush fore, Brush border, Brush fill)
        {
            var label = new TextBlock
            {
                Text = text,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = fore,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            return new Border
            {
                Child = label,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                Background = fill ?? Brushes.Transparent,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 2, 6, 2),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        private static string BuildTooltip(Chapter chapter, bool read, bool isNew, bool resume)
        {
            var parts = new System.Collections.Generic.List<string>();
            var label = chapter.Number > 0
                ? "Capítulo " + NumberText(chapter)
                : (string.IsNullOrWhiteSpace(chapter.Title) ? "Capítulo" : chapter.Title.Trim());
            parts.Add(label);
            if (!string.IsNullOrWhiteSpace(chapter.Date)) parts.Add("lançado em " + chapter.Date);
            if (resume) parts.Add("você parou aqui");
            else if (isNew) parts.Add("novo desde a sua última visita");
            else if (read) parts.Add("já lido");
            parts.Add("clique para ler");
            return string.Join(" · ", parts);
        }
    }
}
