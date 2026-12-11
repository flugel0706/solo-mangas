using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SoloMangasNative
{
    /// <summary>Seletor de chips de escolha unica, no visual do app.</summary>
    internal sealed class ChipPicker : WrapPanel
    {
        private readonly (string Id, string Label)[] _options;
        private readonly Action<string> _changed;
        private string _value;

        public string Value => _value;

        public ChipPicker((string Id, string Label)[] options, string value, Action<string> changed = null)
        {
            _options = options ?? Array.Empty<(string, string)>();
            _value = value ?? string.Empty;
            _changed = changed;
            Render();
        }

        private void Render()
        {
            Children.Clear();
            foreach (var option in _options)
            {
                var id = option.Id;
                var chip = Ui.Chip(option.Label, () =>
                {
                    if (string.Equals(_value, id, StringComparison.Ordinal)) return;
                    _value = id;
                    Render();
                    _changed?.Invoke(id);
                }, string.Equals(_value, id, StringComparison.OrdinalIgnoreCase));
                chip.Margin = new Thickness(0, 0, 8, 8);
                Children.Add(chip);
            }
        }
    }

    /// <summary>
    /// Criacao e edicao de uma colecao. O mesmo dialogo serve para universo e para
    /// lista: o tipo decide se a pagina ganha relacoes e ordens de leitura.
    /// </summary>
    public sealed class CollectionEditDialog : Window
    {
        public sealed class Data
        {
            public string Name = string.Empty;
            public string Description = string.Empty;
            public string Banner = string.Empty;
            public bool IsUniverse = true;
        }

        private readonly TextBox _name;
        private readonly TextBox _description;
        private readonly TextBox _banner;
        private readonly ChipPicker _kind;
        private readonly TextBlock _kindHint;

        private CollectionEditDialog(string title, Data initial)
        {
            Title = title;
            Width = 580;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Theme.Bg;
            Foreground = Theme.Text;
            FontFamily = Theme.Body;

            var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };

            root.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 19,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.Text,
            });
            root.Children.Add(new TextBlock
            {
                Text = "Um universo conecta obras com relações e ordem de leitura. Uma lista é só um agrupamento.",
                FontSize = 12.5,
                Foreground = Theme.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 16),
            });

            root.Children.Add(FieldLabel("Nome"));
            _name = Input(initial.Name);
            _name.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { Commit(); e.Handled = true; }
                else if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
            };
            root.Children.Add(_name);

            root.Children.Add(FieldLabel("Tipo"));
            _kind = new ChipPicker(new[]
            {
                ("universe", "◈  Universo"),
                ("list", "▦  Lista"),
            }, initial.IsUniverse ? "universe" : "list", _ => UpdateKindHint());
            root.Children.Add(_kind);

            _kindHint = new TextBlock
            {
                FontSize = 11.5,
                Foreground = Theme.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 0, 0, 12),
            };
            root.Children.Add(_kindHint);

            root.Children.Add(FieldLabel("Descrição (opcional)"));
            _description = Input(initial.Description);
            _description.AcceptsReturn = true;
            _description.TextWrapping = TextWrapping.Wrap;
            _description.Height = 86;
            _description.VerticalContentAlignment = VerticalAlignment.Top;
            _description.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            root.Children.Add(_description);

            root.Children.Add(FieldLabel("Banner (opcional)"));
            _banner = Input(initial.Banner);
            _banner.ToolTip = "Endereço de uma imagem. Vazio = usa a capa da obra principal.";
            root.Children.Add(_banner);
            root.Children.Add(new TextBlock
            {
                Text = "Cole o endereço de uma imagem. Em branco, o banner usa a capa da obra principal.",
                FontSize = 11,
                Foreground = Theme.Muted,
                Margin = new Thickness(2, 5, 0, 0),
            });

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0),
            };
            var cancel = Theme.Btn("Cancelar", "GhostButton");
            cancel.Margin = new Thickness(0, 0, 8, 0);
            cancel.Click += (_, _) => DialogResult = false;
            buttons.Children.Add(cancel);

            var save = Theme.Btn("Salvar", "PrimaryButton");
            save.Click += (_, _) => Commit();
            buttons.Children.Add(save);
            root.Children.Add(buttons);

            Content = root;
            UpdateKindHint();

            Loaded += (_, _) =>
            {
                _name.Focus();
                _name.SelectAll();
            };
        }

        private void UpdateKindHint()
        {
            _kindHint.Text = _kind.Value == "universe"
                ? "Ganha relações entre as obras, obra principal e as quatro ordens de leitura."
                : "Apenas agrupa obras, como na versão anterior. Pode virar universo depois.";
        }

        private void Commit()
        {
            if ((_name.Text ?? string.Empty).Trim().Length == 0)
            {
                _name.Focus();
                return;
            }
            DialogResult = true;
        }

        private static TextBlock FieldLabel(string text) => new TextBlock
        {
            Text = text.ToUpperInvariant(),
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = Theme.Muted,
            Margin = new Thickness(2, 0, 0, 6),
        };

        private static TextBox Input(string value) => new TextBox
        {
            Text = value ?? string.Empty,
            MinHeight = 40,
            Padding = new Thickness(10, 8, 10, 8),
            FontSize = 14,
            Margin = new Thickness(0, 0, 0, 12),
        };

        public static Data Ask(Window owner, string title, Data initial)
        {
            var dialog = new CollectionEditDialog(title, initial ?? new Data());
            if (owner != null && owner.IsLoaded) dialog.Owner = owner;
            if (dialog.ShowDialog() != true) return null;

            return new Data
            {
                Name = (dialog._name.Text ?? string.Empty).Trim(),
                Description = (dialog._description.Text ?? string.Empty).Trim(),
                Banner = (dialog._banner.Text ?? string.Empty).Trim(),
                IsUniverse = dialog._kind.Value == "universe",
            };
        }
    }

    /// <summary>Relacao, posicoes nas quatro ordens e anotacao de uma obra no universo.</summary>
    public sealed class ItemEditDialog : Window
    {
        public sealed class Data
        {
            public string Relation = string.Empty;
            public int Release;
            public int Chrono;
            public int Reading;
            public int Custom;
            public string Note = string.Empty;
        }

        private readonly ChipPicker _relation;
        private readonly TextBox _release;
        private readonly TextBox _chrono;
        private readonly TextBox _reading;
        private readonly TextBox _custom;
        private readonly TextBox _note;

        private ItemEditDialog(CollectionItem item, int total)
        {
            Title = "Editar obra no universo";
            Width = 620;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Theme.Bg;
            Foreground = Theme.Text;
            FontFamily = Theme.Body;

            var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };

            root.Children.Add(new TextBlock
            {
                Text = item.Title,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
            });
            root.Children.Add(new TextBlock
            {
                Text = SourceRegistry.Instance.NameOf(item.Source) + "  ·  " + total +
                       (total == 1 ? " obra no universo" : " obras no universo"),
                FontSize = 11.5,
                Foreground = Theme.Muted,
                Margin = new Thickness(0, 4, 0, 16),
            });

            root.Children.Add(FieldLabel("Relação com o universo"));
            _relation = new ChipPicker(
                new[] { ("", "Sem relação") }
                    .Concat(Relations.All.Select(r => (r, Relations.Label(r))))
                    .ToArray(),
                Relations.Normalize(item.Relation),
                id => _hint.Text = Relations.Hint(id));
            root.Children.Add(_relation);

            _hint = new TextBlock
            {
                Text = Relations.Hint(item.Relation),
                FontSize = 11.5,
                Foreground = Theme.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 0, 0, 14),
            };
            root.Children.Add(_hint);

            root.Children.Add(FieldLabel("Posição em cada ordem (1 = primeiro, 0 = fim)"));
            var orders = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            for (var i = 0; i < 4; i++)
                orders.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _release = OrderBox(orders, 0, "Lançamento", item.ReleaseOrder);
            _chrono = OrderBox(orders, 1, "Cronológica", item.ChronoOrder);
            _reading = OrderBox(orders, 2, "Recomendada", item.ReadingOrder);
            _custom = OrderBox(orders, 3, "Personalizada", item.CustomOrder);
            root.Children.Add(orders);

            root.Children.Add(FieldLabel("Anotação (opcional)"));
            _note = new TextBox
            {
                Text = item.Note ?? string.Empty,
                MinHeight = 54,
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 13,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalContentAlignment = VerticalAlignment.Top,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            root.Children.Add(_note);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0),
            };
            var cancel = Theme.Btn("Cancelar", "GhostButton");
            cancel.Margin = new Thickness(0, 0, 8, 0);
            cancel.Click += (_, _) => DialogResult = false;
            buttons.Children.Add(cancel);

            var save = Theme.Btn("Salvar", "PrimaryButton");
            save.Click += (_, _) => DialogResult = true;
            buttons.Children.Add(save);
            root.Children.Add(buttons);

            Content = root;
            Loaded += (_, _) => _release.Focus();
        }

        private TextBlock _hint;

        private static TextBox OrderBox(Grid grid, int column, string label, int value)
        {
            var cell = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            cell.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 10.5,
                Foreground = Theme.Muted,
                Margin = new Thickness(2, 0, 0, 4),
            });
            var box = new TextBox
            {
                Text = value.ToString(),
                MinHeight = 38,
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 14,
            };
            cell.Children.Add(box);
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
            return box;
        }

        private static TextBlock FieldLabel(string text) => new TextBlock
        {
            Text = text.ToUpperInvariant(),
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = Theme.Muted,
            Margin = new Thickness(2, 0, 0, 6),
        };

        private static int Read(TextBox box)
        {
            return int.TryParse((box.Text ?? string.Empty).Trim(), out var value) ? Math.Max(0, value) : 0;
        }

        public static Data Ask(Window owner, CollectionItem item, int total)
        {
            if (item == null) return null;
            var dialog = new ItemEditDialog(item, total);
            if (owner != null && owner.IsLoaded) dialog.Owner = owner;
            if (dialog.ShowDialog() != true) return null;

            return new Data
            {
                Relation = dialog._relation.Value,
                Release = Read(dialog._release),
                Chrono = Read(dialog._chrono),
                Reading = Read(dialog._reading),
                Custom = Read(dialog._custom),
                Note = (dialog._note.Text ?? string.Empty).Trim(),
            };
        }
    }

    /// <summary>
    /// Escolhe obras ja conhecidas (favoritos e historico) para entrar no universo.
    /// Nao cria obra nova: so referencia o que ja existe na biblioteca.
    /// </summary>
    public sealed class AddWorksDialog : Window
    {
        private readonly List<Manga> _all;
        private readonly HashSet<string> _picked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly StackPanel _rows;
        private readonly SearchField _search;
        private readonly TextBlock _count;

        private AddWorksDialog(IEnumerable<Manga> candidates, bool isUniverse)
        {
            _all = candidates.ToList();

            Title = "Adicionar obras";
            Width = 760;
            Height = 620;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Theme.Bg;
            Foreground = Theme.Text;
            FontFamily = Theme.Body;

            var root = new DockPanel { Margin = new Thickness(24, 20, 24, 18) };

            var head = new StackPanel();
            head.Children.Add(new TextBlock
            {
                Text = isUniverse ? "Adicionar obras ao universo" : "Adicionar obras à lista",
                FontSize = 19,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.Text,
            });
            head.Children.Add(new TextBlock
            {
                Text = "As obras continuam sendo as mesmas da biblioteca: capítulos, progresso e favoritos ficam intactos.",
                FontSize = 12.5,
                Foreground = Theme.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 14),
            });

            _search = new SearchField("Buscar por título…") { Width = double.NaN, Margin = new Thickness(0, 0, 0, 12) };
            _search.Box.TextChanged += (_, _) => RenderRows();
            _search.Box.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
            };
            head.Children.Add(_search);
            DockPanel.SetDock(head, Dock.Top);
            root.Children.Add(head);

            var footer = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 12, 0, 0) };
            _count = new TextBlock
            {
                FontSize = 12,
                Foreground = Theme.Muted,
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(_count, Dock.Left);
            footer.Children.Add(_count);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = Theme.Btn("Cancelar", "GhostButton");
            cancel.Margin = new Thickness(0, 0, 8, 0);
            cancel.Click += (_, _) => DialogResult = false;
            buttons.Children.Add(cancel);

            var add = Theme.Btn("Adicionar", "PrimaryButton");
            add.Click += (_, _) =>
            {
                if (_picked.Count == 0) return;
                DialogResult = true;
            };
            buttons.Children.Add(add);
            DockPanel.SetDock(buttons, Dock.Right);
            footer.Children.Add(buttons);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            _rows = new StackPanel();
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _rows,
                Padding = new Thickness(0),
            };
            root.Children.Add(scroll);

            Content = root;
            RenderRows();
            Loaded += (_, _) => _search.Box.Focus();
        }

        private void RenderRows()
        {
            _rows.Children.Clear();
            var query = (_search.Text ?? string.Empty).Trim();

            var shown = 0;
            foreach (var manga in _all)
            {
                if (query.Length > 0 && TitleTools.Score(manga.Title, query) >= 4) continue;
                _rows.Children.Add(BuildRow(manga));
                shown++;
            }

            if (_all.Count == 0)
            {
                _rows.Children.Add(new TextBlock
                {
                    Text = "Nenhuma obra disponível. Favorite ou leia alguma obra primeiro: é de lá que a lista sai.",
                    FontSize = 13,
                    Foreground = Theme.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(2, 18, 0, 0),
                });
            }
            else if (shown == 0)
            {
                _rows.Children.Add(new TextBlock
                {
                    Text = "Nenhuma obra com esse nome.",
                    FontSize = 13,
                    Foreground = Theme.Muted,
                    Margin = new Thickness(2, 18, 0, 0),
                });
            }

            UpdateCount();
        }

        private void UpdateCount()
        {
            _count.Text = _picked.Count == 0
                ? _all.Count + (_all.Count == 1 ? " obra disponível" : " obras disponíveis")
                : _picked.Count + (_picked.Count == 1 ? " selecionada" : " selecionadas");
        }

        private Border BuildRow(Manga manga)
        {
            var row = new Border
            {
                Background = Theme.Panel,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand,
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var check = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = Theme.Line,
                Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = string.Empty,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = Theme.Bg,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            Grid.SetColumn(check, 0);
            grid.Children.Add(check);

            var thumb = CollectionsPage.Thumb(manga.Cover, manga.Source, manga.Title, 40, 54);
            thumb.Margin = new Thickness(0, 0, 10, 0);
            thumb.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(thumb, 1);
            grid.Children.Add(thumb);

            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock
            {
                Text = manga.Title,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
            });
            texts.Children.Add(new TextBlock
            {
                Text = SourceRegistry.Instance.NameOf(manga.Source) + (manga.Adult ? "  ·  +18" : string.Empty),
                FontSize = 11,
                Foreground = Theme.Muted,
                Margin = new Thickness(0, 2, 0, 0),
            });
            Grid.SetColumn(texts, 2);
            grid.Children.Add(texts);

            row.Child = grid;

            void Paint()
            {
                var on = _picked.Contains(manga.Key);
                check.Background = on ? Theme.Accent : Brushes.Transparent;
                check.BorderBrush = on ? Theme.Accent : Theme.Line;
                ((TextBlock)check.Child).Text = on ? "✓" : string.Empty;
                row.BorderBrush = on ? Theme.AccentLine : Theme.Line;
                row.Background = on ? Theme.Panel2 : Theme.Panel;
            }

            row.MouseLeftButtonUp += (_, _) =>
            {
                if (!_picked.Add(manga.Key)) _picked.Remove(manga.Key);
                Paint();
                UpdateCount();
            };
            row.MouseEnter += (_, _) => { if (!_picked.Contains(manga.Key)) row.Background = Theme.Panel2; };
            row.MouseLeave += (_, _) => { if (!_picked.Contains(manga.Key)) row.Background = Theme.Panel; };

            Paint();
            return row;
        }

        public static List<Manga> Ask(Window owner, string collectionId)
        {
            var store = LocalStore.Instance;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var candidates = new List<Manga>();

            void Add(Manga manga)
            {
                if (manga == null || string.IsNullOrWhiteSpace(manga.Source) || string.IsNullOrWhiteSpace(manga.Id)) return;
                if (!seen.Add(manga.Key)) return;
                if (store.IsInCollection(collectionId, manga.Source, manga.Id)) return;
                candidates.Add(manga);
            }

            foreach (var f in store.Favorites)
                Add(new Manga
                {
                    Source = f.Source,
                    Id = f.Id,
                    Title = f.Title,
                    Cover = f.Cover,
                    Adult = f.Adult,
                    Url = f.Url,
                });

            foreach (var h in store.History)
                Add(new Manga
                {
                    Source = h.Source,
                    Id = h.MangaId,
                    Title = h.MangaTitle,
                    Cover = h.Cover,
                    Adult = h.Adult,
                });

            candidates = candidates
                .OrderBy(m => m.Title, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            var dialog = new AddWorksDialog(candidates, LocalStore.Instance.GetCollection(collectionId)?.IsUniverse ?? true);
            if (owner != null && owner.IsLoaded) dialog.Owner = owner;
            if (dialog.ShowDialog() != true) return new List<Manga>();

            return candidates.Where(m => dialog._picked.Contains(m.Key)).ToList();
        }
    }

    /// <summary>Todos os universos e colecoes do usuario, com criacao e manutencao.</summary>
    public sealed class CollectionsPage : UserControl, IRefreshable
    {
        private readonly MainWindow _host;
        private readonly WrapPanel _grid;
        private readonly WrapPanel _filters;
        private readonly TextBlock _subtitle;
        private readonly TextBlock _stats;
        private readonly StackPanel _scanHost = new StackPanel();
        private string _filter = "all";
        private bool _scanHooked;
        private bool _scanWasRunning;

        public CollectionsPage(MainWindow host)
        {
            _host = host;
            var root = new StackPanel { Margin = new Thickness(34, 26, 34, 46) };

            var head = new DockPanel { LastChildFill = false };
            var titles = new StackPanel();
            titles.Children.Add(Theme.H1("Universos e Coleções"));
            _subtitle = new TextBlock
            {
                Text = "Franquias, continuações e listas pessoais",
                FontSize = 13,
                Foreground = Theme.Muted,
                Margin = new Thickness(2, 2, 0, 0),
            };
            titles.Children.Add(_subtitle);
            DockPanel.SetDock(titles, Dock.Left);
            head.Children.Add(titles);

            var create = Theme.Btn("＋  Novo", "PrimaryButton");
            create.VerticalAlignment = VerticalAlignment.Center;
            create.ToolTip = "Criar um universo ou uma lista";
            create.Click += (_, _) => Create();
            DockPanel.SetDock(create, Dock.Right);
            head.Children.Add(create);
            root.Children.Add(head);

            root.Children.Add(new Border
            {
                Height = 1,
                Margin = new Thickness(0, 16, 0, 0),
                Background = new LinearGradientBrush(Theme.AccentColor, Colors.Transparent, new Point(0, 0), new Point(1, 0)),
            });

            _filters = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
            root.Children.Add(_filters);

            _stats = new TextBlock
            {
                FontSize = 12.5,
                Foreground = Theme.Muted,
                Margin = new Thickness(2, 2, 0, 14),
            };
            root.Children.Add(_stats);

            _scanHost.Margin = new Thickness(0, 0, 0, 12);
            root.Children.Add(_scanHost);

            _grid = new WrapPanel();
            root.Children.Add(_grid);

            Content = Ui.Scroll(root);
            Render();

            Loaded += (_, _) =>
            {
                HookScan();
                UpdateScan();
                _scanWasRunning = UniverseScan.State.Running;
                _ = UniverseScan.EnsureAsync(LocalStore.Instance.Settings.Adult, false);
            };
            Unloaded += (_, _) => UnhookScan();
        }

        private void HookScan()
        {
            if (_scanHooked) return;
            UniverseScan.Changed += OnScanChanged;
            _scanHooked = true;
        }

        private void UnhookScan()
        {
            if (!_scanHooked) return;
            UniverseScan.Changed -= OnScanChanged;
            _scanHooked = false;
        }

        private void OnScanChanged()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(OnScanChanged));
                return;
            }

            var state = UniverseScan.State;
            var started = !_scanWasRunning && state.Running;
            var finished = _scanWasRunning && !state.Running && state.Finished;
            _scanWasRunning = state.Running;

            UpdateScan();
            if (started || finished) Render();
        }

        /// <summary>Linha de progresso da varredura automatica, sem tocar na grade.</summary>
        private void UpdateScan()
        {
            _scanHost.Children.Clear();
            var state = UniverseScan.State;
            if (!state.Running && !state.Finished && !state.HasRun) return;

            var card = new Border
            {
                Background = Theme.Panel,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 14),
            };

            var stack = new StackPanel();

            var line = new TextBlock
            {
                FontSize = 12.5,
                Foreground = Theme.Muted,
                TextWrapping = TextWrapping.Wrap,
            };

            if (state.Running)
            {
                line.Text = "Procurando universos…  " + state.Done + " de " + state.Total +
                            (string.IsNullOrWhiteSpace(state.Current) ? string.Empty : "  ·  " + state.Current);
            }
            else if (state.Finished)
            {
                line.Text = state.Total + (state.Total == 1 ? " obra analisada · " : " obras analisadas · ") +
                            state.Universes + (state.Universes == 1 ? " universo encontrado" : " universos encontrados");
            }
            else
            {
                line.Text = "Procurando universos…";
            }

            stack.Children.Add(line);

            if (state.Running)
            {
                stack.Children.Add(new ProgressBar
                {
                    Height = 3,
                    Margin = new Thickness(0, 8, 0, 0),
                    Minimum = 0,
                    Maximum = Math.Max(1, state.Total),
                    Value = state.Done,
                    Foreground = Theme.Accent,
                    Background = Theme.Panel3,
                    BorderThickness = new Thickness(0),
                });
            }

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            var scan = Theme.Btn(state.Running ? "Procurando…" : "Procurar agora", "SoftButton");
            scan.IsEnabled = !state.Running;
            scan.Click += (_, _) =>
            {
                _scanWasRunning = true;
                UpdateScan();
                _ = UniverseScan.EnsureAsync(LocalStore.Instance.Settings.Adult, true);
            };
            actions.Children.Add(scan);

            if (!string.IsNullOrWhiteSpace(state.Error))
            {
                actions.Children.Add(new TextBlock
                {
                    Text = "Uma obra não respondeu: " + state.Error,
                    FontSize = 11.5,
                    Foreground = Theme.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 0, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 420,
                });
            }

            stack.Children.Add(actions);
            card.Child = stack;
            _scanHost.Children.Add(card);
        }

        public void Refresh() => Render();

        private void Create()
        {
            var data = CollectionEditDialog.Ask(Window.GetWindow(this), "Novo universo ou coleção", new CollectionEditDialog.Data());
            if (data == null) return;

            var created = LocalStore.Instance.CreateCollection(data.Name, data.IsUniverse, data.Description, data.Banner);
            _host.Toast((created.IsUniverse ? "Universo \"" : "Lista \"") + created.Name + "\" criado.");
            _host.ShowCollection(created.Id);
        }

        private void Render()
        {
            _grid.Children.Clear();
            var collections = LocalStore.Instance.Collections
                .OrderByDescending(c => c.IsUniverse)
                .ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            var universes = collections.Count(c => c.IsUniverse);
            var lists = collections.Count - universes;
            var works = collections.Sum(c => c.Items.Count);
            var auto = collections.Count(c => c.IsUniverse && c.Auto);

            _subtitle.Text = collections.Count == 0
                ? "O app procura a franquia de cada obra sozinho"
                : "Abra um universo para ver as obras relacionadas e a ordem de leitura.";

            _stats.Text = collections.Count == 0
                ? string.Empty
                : universes + (universes == 1 ? " universo" : " universos") + " · " +
                  lists + (lists == 1 ? " lista" : " listas") + " · " +
                  works + (works == 1 ? " obra guardada" : " obras guardadas") +
                  (auto > 0 ? " · " + auto + (auto == 1 ? " automático" : " automáticos") : "");

            RenderFilters(collections.Count, universes, lists);

            if (collections.Count == 0)
            {
                _grid.Children.Add(BuildEmptyLibrary());
                return;
            }

            var shown = collections.Where(Matches).ToList();
            if (shown.Count == 0)
            {
                _grid.Children.Add(new TextBlock
                {
                    Text = _filter == "universe" ? "Nenhum universo ainda." : "Nenhuma lista ainda.",
                    FontSize = 14,
                    Foreground = Theme.Muted,
                    Margin = new Thickness(2, 12, 0, 0),
                });
                return;
            }

            foreach (var collection in shown)
                _grid.Children.Add(BuildCard(collection));
        }

        /// <summary>
        /// Biblioteca sem universo nenhum: explica que a busca e automatica e
        /// deixa o botao de repetir. O fluxo manual (＋ Novo) continua existindo,
        /// mas deixa de ser o caminho principal.
        /// </summary>
        private FrameworkElement BuildEmptyLibrary()
        {
            var state = UniverseScan.State;
            var hasLibrary = LocalStore.Instance.Favorites.Count > 0 || LocalStore.Instance.History.Count > 0;

            var stack = new StackPanel
            {
                Margin = new Thickness(0, 16, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
            };

            var title = !hasLibrary
                ? "Sua biblioteca ainda está vazia."
                : !state.Finished
                    ? "Procurando universos na sua biblioteca…"
                    : "Nenhum universo encontrado ainda.";

            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
            });

            var body = !hasLibrary
                ? "Favorite ou abra uma obra. O app procura sozinho a franquia dela e mostra aqui quando existir outra obra relacionada."
                : !state.Finished
                    ? "O app está verificando as suas obras nas fontes e na MangaDex. Isso roda uma vez por biblioteca."
                    : "O app verificou " + state.Total + (state.Total == 1 ? " obra" : " obras") +
                      " nas fontes e na MangaDex. Quando uma obra tiver continuação, spin-off ou versão alternativa publicada, o universo aparece aqui sozinho.";

            stack.Children.Add(new TextBlock
            {
                Text = body,
                FontSize = 13,
                Foreground = Theme.Muted,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 640,
                Margin = new Thickness(0, 6, 0, 14),
            });

            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            var scan = Theme.Btn(state.Running ? "Procurando…" : "Procurar agora", "PrimaryButton");
            scan.IsEnabled = !state.Running;
            scan.Click += (_, _) =>
            {
                _scanWasRunning = true;
                UpdateScan();
                Render();
                _ = UniverseScan.EnsureAsync(LocalStore.Instance.Settings.Adult, true);
            };
            actions.Children.Add(scan);

            var create = Theme.Btn("Criar universo", "GhostButton");
            create.Margin = new Thickness(8, 0, 0, 0);
            create.Click += (_, _) => Create();
            actions.Children.Add(create);

            stack.Children.Add(actions);
            return stack;
        }

        private void RenderFilters(int total, int universes, int lists)
        {
            _filters.Children.Clear();
            void Add(string id, string label, int count)
            {
                var chip = Ui.Chip(label + "  " + count, () =>
                {
                    if (_filter == id) return;
                    _filter = id;
                    Render();
                }, _filter == id);
                chip.Margin = new Thickness(0, 0, 8, 8);
                _filters.Children.Add(chip);
            }

            Add("all", "Tudo", total);
            Add("universe", "Universos", universes);
            Add("list", "Listas", lists);
        }

        private bool Matches(Collection collection) =>
            _filter == "all" ||
            (_filter == "universe" && collection.IsUniverse) ||
            (_filter == "list" && !collection.IsUniverse);

        private Border BuildCard(Collection collection)
        {
            var card = new Border
            {
                Width = 300,
                Background = Theme.Panel,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(13),
                Margin = new Thickness(0, 0, 12, 12),
                Cursor = Cursors.Hand,
                ToolTip = "Abrir " + collection.Name,
            };

            var stack = new StackPanel();
            stack.Children.Add(BuildStrip(collection));

            stack.Children.Add(new TextBlock
            {
                Text = collection.Name,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 42,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });

            var meta = collection.IsUniverse
                ? Plural(collection.Items.Count, "obra", "obras") + " · " +
                  Plural(RelationsCount(collection), "relação", "relações")
                : Plural(collection.Items.Count, "obra", "obras");
            stack.Children.Add(new TextBlock
            {
                Text = meta,
                FontSize = 11.5,
                Foreground = Theme.Muted,
                Margin = new Thickness(0, 3, 0, 0),
            });

            if (collection.IsUniverse && collection.Description.Length > 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = collection.Description,
                    FontSize = 11.5,
                    Foreground = Theme.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxHeight = 34,
                    Margin = new Thickness(0, 7, 0, 0),
                });
            }

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 11, 0, 0) };

            var open = Theme.Btn("Abrir", "GhostButton");
            open.Margin = new Thickness(0, 0, 6, 0);
            open.Click += (_, _) => _host.ShowCollection(collection.Id);
            actions.Children.Add(open);

            var edit = Theme.Btn("✏", "IconButton");
            edit.Margin = new Thickness(0, 0, 6, 0);
            edit.ToolTip = "Editar";
            edit.Click += (_, _) => Edit(collection);
            actions.Children.Add(edit);

            var remove = Theme.Btn("✕", "IconButton");
            remove.ToolTip = "Excluir";
            remove.Click += (_, _) => Delete(collection);
            actions.Children.Add(remove);

            stack.Children.Add(actions);
            card.Child = stack;

            card.MouseEnter += (_, _) => { card.Background = Theme.Panel2; card.BorderBrush = Theme.AccentLine; };
            card.MouseLeave += (_, _) => { card.Background = Theme.Panel; card.BorderBrush = Theme.Line; };
            card.MouseLeftButtonUp += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject d && Ui.FindAncestor<Button>(d) != null) return;
                _host.ShowCollection(collection.Id);
            };
            return card;
        }

        private static int RelationsCount(Collection collection) =>
            collection.Items.Count(i =>
                !string.IsNullOrEmpty(Relations.Normalize(i.Relation)) ||
                string.Equals(i.Key, collection.MainKey, StringComparison.OrdinalIgnoreCase));

        /// <summary>"1 obra" / "4 obras" sem parenteses de genero na tela.</summary>
        internal static string Plural(int count, string one, string many) =>
            count + " " + (count == 1 ? one : many);

        private FrameworkElement BuildStrip(Collection collection)
        {
            var frame = new Border
            {
                Height = 104,
                CornerRadius = new CornerRadius(11),
                Background = Theme.Panel2,
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 0, 10),
            };
            Ui.RoundClip(frame, 11);

            var grid = new Grid();
            frame.Child = grid;

            // So um banner de verdade (largo) vira faixa. A capa e vertical e
            // ficaria um recorte sem sentido; nesse caso valem as miniaturas.
            var banner = collection.IsUniverse ? (collection.Banner ?? string.Empty).Trim() : string.Empty;
            if (!string.IsNullOrWhiteSpace(banner))
            {
                var cover = new Image { Stretch = Stretch.UniformToFill, Opacity = 0.92 };
                LoadImage(cover, banner, SourceOf(collection), 620);
                grid.Children.Add(cover);

                grid.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Theme.Shade(0x00), Theme.Shade(0xD8), 90),
                });
            }

            if (collection.Items.Count == 0)
            {
                grid.Children.Add(new TextBlock
                {
                    Text = collection.IsUniverse ? "◈" : "▦",
                    FontSize = 26,
                    Foreground = Theme.Muted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
            else if (string.IsNullOrWhiteSpace(banner))
            {
                var strip = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                };
                foreach (var item in UniverseOrder.Sort(collection, collection.Order).Take(3))
                    strip.Children.Add(Thumb(item.Cover, item.Source, item.Title, 46, 64));
                grid.Children.Add(strip);
            }

            var pill = new Border
            {
                Background = collection.IsUniverse ? Theme.AccentSoft : Theme.Panel3,
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 3, 8, 3),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(10),
                Child = new TextBlock
                {
                    Text = collection.IsUniverse
                        ? (collection.Auto ? "◈  UNIVERSO · AUTO" : "◈  UNIVERSO")
                        : "▦  LISTA",
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = collection.IsUniverse ? Theme.Accent2 : Theme.Muted,
                },
            };
            grid.Children.Add(pill);

            return frame;
        }

        private void Edit(Collection collection)
        {
            var data = CollectionEditDialog.Ask(Window.GetWindow(this), "Editar " + (collection.IsUniverse ? "universo" : "lista"),
                new CollectionEditDialog.Data
                {
                    Name = collection.Name,
                    Description = collection.Description,
                    Banner = collection.Banner,
                    IsUniverse = collection.IsUniverse,
                });
            if (data == null) return;

            LocalStore.Instance.UpdateCollection(collection.Id, data.Name, data.Description, data.IsUniverse, data.Banner);
            _host.Toast("Alterações salvas.");
            Render();
        }

        private void Delete(Collection collection)
        {
            var answer = MessageBox.Show(
                "Excluir \"" + collection.Name + "\"? As obras continuam na biblioteca, nos favoritos e no histórico.",
                "Solo Mangás", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            LocalStore.Instance.DeleteCollection(collection.Id);
            _host.Toast("Excluído.");
            Render();
        }

        // ---------------- utilitarios de imagem ----------------

        /// <summary>Banner do universo: o endereco salvo ou, na falta, a capa da obra principal.</summary>
        internal static string BannerOf(Collection collection)
        {
            if (collection == null) return string.Empty;
            if (!string.IsNullOrWhiteSpace(collection.Banner)) return collection.Banner.Trim();

            var main = collection.Items.FirstOrDefault(i =>
                string.Equals(i.Key, collection.MainKey, StringComparison.OrdinalIgnoreCase));
            if (main != null && !string.IsNullOrWhiteSpace(main.Cover)) return main.Cover;

            var first = UniverseOrder.Sort(collection, collection.Order).FirstOrDefault();
            return first == null ? string.Empty : first.Cover;
        }

        internal static string SourceOf(Collection collection)
        {
            if (collection == null) return string.Empty;
            var main = collection.Items.FirstOrDefault(i =>
                string.Equals(i.Key, collection.MainKey, StringComparison.OrdinalIgnoreCase));
            if (main != null) return main.Source;
            var first = UniverseOrder.Sort(collection, collection.Order).FirstOrDefault();
            return first == null ? string.Empty : first.Source;
        }

        internal static void LoadImage(Image image, string url, string source, int width)
        {
            if (image == null || string.IsNullOrWhiteSpace(url)) return;

            var cached = ImageLoader.GetCached(url, width);
            if (cached != null)
            {
                image.Source = cached;
                return;
            }

            _ = ImageLoader.LoadAsync(url, width, MangaCard.RefererFor(source))
                .ContinueWith(t =>
                {
                    if (t.Status != System.Threading.Tasks.TaskStatus.RanToCompletion || t.Result == null) return;
                    var bitmap = t.Result;
                    image.Dispatcher.BeginInvoke(new Action(() => image.Source = bitmap));
                });
        }

        /// <summary>Miniatura de capa, com a letra do titulo como reserva.</summary>
        internal static Border Thumb(string cover, string source, string title, double width, double height)
        {
            var box = new Border
            {
                Width = width,
                Height = height,
                CornerRadius = new CornerRadius(7),
                Background = Theme.Panel2,
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 6, 0),
            };
            Ui.RoundClip(box, 7);

            var grid = new Grid();
            grid.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(title) ? "?" : title.Trim().Substring(0, 1).ToUpperInvariant(),
                FontSize = Math.Max(14, height * 0.32),
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.AccentSoft,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            });

            var image = new Image { Stretch = Stretch.UniformToFill };
            grid.Children.Add(image);
            box.Child = grid;

            LoadImage(image, cover, source, (int)Math.Ceiling(width * 2));
            return box;
        }
    }

    /// <summary>Pagina de um universo (ou lista): banner, obras e ordem de leitura.</summary>
    public sealed class CollectionPage : UserControl, IRefreshable
    {
        private readonly MainWindow _host;
        private readonly string _id;
        private readonly StackPanel _body;

        public CollectionPage(MainWindow host, string id)
        {
            _host = host;
            _id = id;

            var root = new StackPanel { Margin = new Thickness(34, 26, 34, 46) };

            var back = Theme.Btn("←  Voltar", "GhostButton");
            back.HorizontalAlignment = HorizontalAlignment.Left;
            back.Margin = new Thickness(0, 0, 0, 16);
            back.Click += (_, _) =>
            {
                if (!_host.GoBack()) _host.ShowCollections();
            };
            root.Children.Add(back);

            _body = new StackPanel();
            root.Children.Add(_body);

            Content = Ui.Scroll(root);
            Render();
        }

        public void Refresh() => Render();

        private void Render()
        {
            _body.Children.Clear();
            var collection = LocalStore.Instance.GetCollection(_id);
            if (collection == null)
            {
                _body.Children.Add(new TextBlock
                {
                    Text = "Este universo não existe mais.",
                    FontSize = 18,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.Text,
                });
                var go = Theme.Btn("Ir para Universos e Coleções", "PrimaryButton");
                go.HorizontalAlignment = HorizontalAlignment.Left;
                go.Margin = new Thickness(0, 14, 0, 0);
                go.Click += (_, _) => _host.ShowCollections();
                _body.Children.Add(go);
                return;
            }

            _body.Children.Add(BuildHero(collection));

            if (collection.Description.Length > 0)
            {
                _body.Children.Add(new TextBlock
                {
                    Text = collection.Description,
                    FontSize = 13.5,
                    Foreground = Theme.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 21,
                    MaxWidth = 860,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(2, 0, 0, 16),
                });
            }

            _body.Children.Add(BuildToolbar(collection));

            if (collection.Items.Count == 0)
            {
                _body.Children.Add(BuildEmpty(collection));
                return;
            }

            var items = collection.IsUniverse
                ? UniverseOrder.Sort(collection, collection.Order)
                : collection.Items.OrderByDescending(i => i.Added).ToList();

            for (var i = 0; i < items.Count; i++)
                _body.Children.Add(BuildRow(collection, items[i], i, items.Count));
        }

        private Border BuildHero(Collection collection)
        {
            var hero = new Border
            {
                Height = 210,
                CornerRadius = new CornerRadius(18),
                Background = new LinearGradientBrush(Theme.AccentDeepColor, Theme.BgColor, new Point(0, 0), new Point(1, 1)),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 0, 14),
            };
            Ui.RoundClip(hero, 18);

            var grid = new Grid();
            hero.Child = grid;

            var banner = (collection.Banner ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(banner))
            {
                var image = new Image { Stretch = Stretch.UniformToFill, Opacity = 0.92 };
                CollectionsPage.LoadImage(image, banner, CollectionsPage.SourceOf(collection), 1500);
                grid.Children.Add(image);

                grid.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Theme.Shade(0x00), Theme.Shade(0xEC), 90),
                });
                grid.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Theme.Shade(0x9A), Theme.Shade(0x00), 0),
                });
            }

            // Sem banner largo, a capa da obra principal vira a ancora visual:
            // uma capa vertical esticada na largura toda perderia quase tudo.
            var content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(22, 0, 22, 20),
            };

            if (string.IsNullOrWhiteSpace(banner))
            {
                var cover = CollectionsPage.BannerOf(collection);
                if (!string.IsNullOrWhiteSpace(cover))
                {
                    var thumb = CollectionsPage.Thumb(cover, CollectionsPage.SourceOf(collection), collection.Name, 96, 138);
                    thumb.Margin = new Thickness(0, 0, 18, 0);
                    thumb.VerticalAlignment = VerticalAlignment.Bottom;
                    thumb.BorderBrush = Theme.AccentLine;
                    thumb.BorderThickness = new Thickness(1);
                    content.Children.Add(thumb);
                }
            }

            var texts = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                MaxWidth = 820,
            };

            texts.Children.Add(new TextBlock
            {
                Text = collection.IsUniverse ? "◈  UNIVERSO" : "▦  LISTA",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Accent2,
                Margin = new Thickness(1, 0, 0, 6),
            });
            texts.Children.Add(new TextBlock
            {
                Text = collection.Name,
                FontSize = 32,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 38,
            });

            var relations = collection.Items.Count(i =>
                !string.IsNullOrEmpty(Relations.Normalize(i.Relation)) ||
                string.Equals(i.Key, collection.MainKey, StringComparison.OrdinalIgnoreCase));
            var meta = CollectionsPage.Plural(collection.Items.Count, "obra", "obras");
            if (collection.IsUniverse) meta += " · " + CollectionsPage.Plural(relations, "relação", "relações");
            meta += " · criado em " + collection.Created.ToString("dd/MM/yyyy");
            texts.Children.Add(new TextBlock
            {
                Text = meta,
                FontSize = 12,
                Foreground = Theme.Muted,
                Margin = new Thickness(1, 6, 0, 0),
            });

            content.Children.Add(texts);
            grid.Children.Add(content);
            return hero;
        }

        private FrameworkElement BuildToolbar(Collection collection)
        {
            var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };

            var row = new DockPanel { LastChildFill = false };

            var left = new WrapPanel();
            if (collection.IsUniverse)
            {
                foreach (var order in UniverseOrder.All)
                {
                    var id = order;
                    var chip = Ui.Chip(UniverseOrder.Label(id), () =>
                    {
                        LocalStore.Instance.SetCollectionOrder(_id, id);
                        Render();
                    }, UniverseOrder.Normalize(collection.Order) == id);
                    chip.Margin = new Thickness(0, 0, 8, 8);
                    left.Children.Add(chip);
                }
            }
            else
            {
                left.Children.Add(new TextBlock
                {
                    Text = "Lista simples, sem ordem de leitura.",
                    FontSize = 12,
                    Foreground = Theme.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 0, 0, 8),
                });
            }
            row.Children.Add(left);

            var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };

            var add = Theme.Btn("＋  Adicionar obras", "SoftButton");
            add.Margin = new Thickness(0, 0, 8, 8);
            add.Click += (_, _) => AddWorks();
            actions.Children.Add(add);

            var edit = Theme.Btn("✎  Editar", "GhostButton");
            edit.Margin = new Thickness(0, 0, 8, 8);
            edit.Click += (_, _) => EditCollection();
            actions.Children.Add(edit);

            var remove = Theme.Btn("✕", "IconButton");
            remove.Margin = new Thickness(0, 0, 0, 8);
            remove.ToolTip = "Excluir";
            remove.Click += (_, _) => DeleteCollection();
            actions.Children.Add(remove);

            DockPanel.SetDock(actions, Dock.Right);
            row.Children.Add(actions);
            panel.Children.Add(row);

            if (collection.IsUniverse)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = UniverseOrder.Hint(collection.Order) + "  ·  Use ↑ ↓ para ajustar a posição.",
                    FontSize = 11.5,
                    Foreground = Theme.Muted,
                    Margin = new Thickness(2, 0, 0, 2),
                });
            }

            return panel;
        }

        private FrameworkElement BuildEmpty(Collection collection)
        {
            var empty = new StackPanel { Margin = new Thickness(0, 14, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            empty.Children.Add(new TextBlock
            {
                Text = collection.IsUniverse ? "Universo sem obras." : "Lista vazia.",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
            });
            empty.Children.Add(new TextBlock
            {
                Text = "Adicione obras que já estão nos favoritos ou no histórico. Elas continuam sendo as mesmas da biblioteca.",
                FontSize = 13,
                Foreground = Theme.Muted,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 560,
                Margin = new Thickness(0, 6, 0, 14),
            });

            var buttons = new WrapPanel();
            var add = Theme.Btn("＋  Adicionar obras", "PrimaryButton");
            add.Margin = new Thickness(0, 0, 8, 8);
            add.Click += (_, _) => AddWorks();
            buttons.Children.Add(add);

            var browse = Theme.Btn("Explorar catálogo", "GhostButton");
            browse.Margin = new Thickness(0, 0, 0, 8);
            browse.Click += (_, _) => _host.ShowCatalog();
            buttons.Children.Add(browse);

            empty.Children.Add(buttons);
            return empty;
        }

        private Border BuildRow(Collection collection, CollectionItem item, int index, int total)
        {
            var isMain = string.Equals(item.Key, collection.MainKey, StringComparison.OrdinalIgnoreCase);

            var row = new Border
            {
                Background = Theme.Panel,
                BorderBrush = isMain ? Theme.AccentLine : Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 10),
                Cursor = Cursors.Hand,
                ToolTip = "Abrir " + item.Title,
            };

            var grid = new Grid();
            var column = 0;

            if (collection.IsUniverse)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                var number = new TextBlock
                {
                    Text = (index + 1).ToString(),
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.Muted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(number, 0);
                grid.Children.Add(number);
                column = 1;
            }

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var thumb = CollectionsPage.Thumb(item.Cover, item.Source, item.Title, 64, 90);
            thumb.Margin = new Thickness(0);
            thumb.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(thumb, column);
            grid.Children.Add(thumb);

            var texts = new StackPanel { Margin = new Thickness(13, 2, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock
            {
                Text = item.Title,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 620,
                HorizontalAlignment = HorizontalAlignment.Left,
            });

            var badges = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
            badges.Children.Add(Badge(SourceRegistry.Instance.NameOf(item.Source)));
            if (item.Adult) badges.Children.Add(Badge("+18", Theme.DangerSoft));

            if (collection.IsUniverse)
            {
                if (isMain) badges.Children.Add(Badge("★  Principal", SoftGold()));
                else if (!string.IsNullOrEmpty(Relations.Normalize(item.Relation)))
                    badges.Children.Add(Badge(Relations.Label(item.Relation), Theme.AccentSoft));
                else
                    badges.Children.Add(Badge("Sem relação", Theme.Panel3, Theme.Muted));
            }

            if (!string.IsNullOrWhiteSpace(item.Note))
            {
                badges.Children.Add(new TextBlock
                {
                    Text = item.Note,
                    FontSize = 11.5,
                    FontStyle = FontStyles.Italic,
                    Foreground = Theme.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 420,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 0, 0, 0),
                });
            }

            texts.Children.Add(badges);
            Grid.SetColumn(texts, column + 1);
            grid.Children.Add(texts);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var open = Theme.Btn("Abrir", "GhostButton");
            open.Margin = new Thickness(0, 0, 6, 0);
            open.Click += (_, _) => _host.ShowManga(item.Source, item.Id, item.Adult);
            actions.Children.Add(open);

            if (collection.IsUniverse)
            {
                var up = Theme.Btn("↑", "IconButton");
                up.Width = 30;
                up.Height = 30;
                up.Padding = new Thickness(0);
                up.Margin = new Thickness(0, 0, 4, 0);
                up.ToolTip = "Subir na ordem " + UniverseOrder.Label(collection.Order).ToLowerInvariant();
                up.IsEnabled = index > 0;
                up.Click += (_, _) => Move(item, -1);
                actions.Children.Add(up);

                var down = Theme.Btn("↓", "IconButton");
                down.Width = 30;
                down.Height = 30;
                down.Padding = new Thickness(0);
                down.Margin = new Thickness(0, 0, 4, 0);
                down.ToolTip = "Descer na ordem " + UniverseOrder.Label(collection.Order).ToLowerInvariant();
                down.IsEnabled = index < total - 1;
                down.Click += (_, _) => Move(item, 1);
                actions.Children.Add(down);

                var star = Theme.Btn(isMain ? "★" : "☆", "IconButton");
                star.Width = 30;
                star.Height = 30;
                star.Padding = new Thickness(0);
                star.Margin = new Thickness(0, 0, 4, 0);
                star.ToolTip = isMain ? "Remover o destaque de principal" : "Definir como obra principal";
                star.Foreground = isMain ? Theme.Gold : Theme.Text;
                star.Click += (_, _) =>
                {
                    LocalStore.Instance.SetMainWork(_id, item.Source, item.Id);
                    Render();
                };
                actions.Children.Add(star);

                var edit = Theme.Btn("✎", "IconButton");
                edit.Width = 30;
                edit.Height = 30;
                edit.Padding = new Thickness(0);
                edit.Margin = new Thickness(0, 0, 4, 0);
                edit.ToolTip = "Relação, posição e anotação";
                edit.Click += (_, _) => EditItem(item);
                actions.Children.Add(edit);
            }

            var remove = Theme.Btn("✕", "IconButton");
            remove.Width = 30;
            remove.Height = 30;
            remove.Padding = new Thickness(0);
            remove.ToolTip = "Remover do " + (collection.IsUniverse ? "universo" : "lista");
            remove.Click += (_, _) =>
            {
                LocalStore.Instance.RemoveFromCollection(_id, item.Source, item.Id);
                _host.Toast("Removida.");
                Render();
            };
            actions.Children.Add(remove);

            Grid.SetColumn(actions, column + 2);
            grid.Children.Add(actions);

            row.Child = grid;
            row.MouseEnter += (_, _) => { row.Background = Theme.Panel2; row.BorderBrush = Theme.AccentLine; };
            row.MouseLeave += (_, _) =>
            {
                row.Background = Theme.Panel;
                row.BorderBrush = isMain ? Theme.AccentLine : Theme.Line;
            };
            row.MouseLeftButtonUp += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject d && Ui.FindAncestor<Button>(d) != null) return;
                _host.ShowManga(item.Source, item.Id, item.Adult);
            };
            return row;
        }

        private void Move(CollectionItem item, int delta)
        {
            var collection = LocalStore.Instance.GetCollection(_id);
            if (collection == null) return;
            if (!LocalStore.Instance.MoveItem(_id, item.Source, item.Id, collection.Order, delta)) return;
            Render();
        }

        private void EditItem(CollectionItem item)
        {
            var collection = LocalStore.Instance.GetCollection(_id);
            if (collection == null) return;

            var data = ItemEditDialog.Ask(Window.GetWindow(this), item, collection.Items.Count);
            if (data == null) return;

            LocalStore.Instance.SetItemRelation(_id, item.Source, item.Id, data.Relation);
            LocalStore.Instance.SetItemOrders(_id, item.Source, item.Id,
                data.Release, data.Chrono, data.Reading, data.Custom);
            LocalStore.Instance.SetItemNote(_id, item.Source, item.Id, data.Note);
            _host.Toast("Obra atualizada.");
            Render();
        }

        private void AddWorks()
        {
            var picks = AddWorksDialog.Ask(Window.GetWindow(this), _id);
            if (picks.Count == 0) return;

            var added = 0;
            foreach (var manga in picks)
            {
                if (LocalStore.Instance.IsInCollection(_id, manga.Source, manga.Id)) continue;
                if (LocalStore.Instance.ToggleInCollection(_id, manga)) added++;
            }

            if (added == 0) return;
            _host.Toast(added + (added == 1 ? " obra adicionada." : " obras adicionadas."));
            Render();
        }

        private void EditCollection()
        {
            var collection = LocalStore.Instance.GetCollection(_id);
            if (collection == null) return;

            var data = CollectionEditDialog.Ask(Window.GetWindow(this),
                "Editar " + (collection.IsUniverse ? "universo" : "lista"),
                new CollectionEditDialog.Data
                {
                    Name = collection.Name,
                    Description = collection.Description,
                    Banner = collection.Banner,
                    IsUniverse = collection.IsUniverse,
                });
            if (data == null) return;

            LocalStore.Instance.UpdateCollection(_id, data.Name, data.Description, data.IsUniverse, data.Banner);
            _host.Toast("Alterações salvas.");
            Render();
        }

        private void DeleteCollection()
        {
            var collection = LocalStore.Instance.GetCollection(_id);
            if (collection == null) return;

            var answer = MessageBox.Show(
                "Excluir \"" + collection.Name + "\"? As obras continuam na biblioteca, nos favoritos e no histórico.",
                "Solo Mangás", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            LocalStore.Instance.DeleteCollection(_id);
            _host.Toast("Excluído.");
            _host.ShowCollections();
        }

        private static Brush SoftGold() => new SolidColorBrush(
            Color.FromArgb(0x2E, Theme.GoldColor.R, Theme.GoldColor.G, Theme.GoldColor.B));

        private static Border Badge(string text, Brush background = null, Brush foreground = null) => new Border
        {
            Background = background ?? Theme.AccentSoft,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = foreground ?? Theme.Accent2,
            },
        };
    }
}
