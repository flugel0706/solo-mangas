using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SoloMangasNative
{
    /// <summary>Janela pequena para nomear ou renomear uma colecao.</summary>
    public sealed class CollectionNameDialog : Window
    {
        private readonly TextBox _box;

        public string Value => (_box.Text ?? string.Empty).Trim();

        private CollectionNameDialog(string title, string initial)
        {
            Title = title;
            Width = 460;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Theme.Bg;
            Foreground = Theme.Text;
            FontFamily = Theme.Body;

            var root = new StackPanel { Margin = new Thickness(22, 18, 22, 18) };

            root.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.Text,
            });
            root.Children.Add(new TextBlock
            {
                Text = "Escolha um nome curto. Dá para renomear depois.",
                FontSize = 12.5,
                Foreground = Theme.Muted,
                Margin = new Thickness(0, 4, 0, 14),
            });

            _box = new TextBox
            {
                Text = initial ?? string.Empty,
                MinHeight = 40,
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 14,
            };
            _box.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { Commit(); e.Handled = true; }
                else if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
            };
            root.Children.Add(_box);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0),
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

            Loaded += (_, _) =>
            {
                _box.Focus();
                _box.SelectAll();
            };
        }

        private void Commit()
        {
            if (Value.Length == 0)
            {
                _box.Focus();
                return;
            }
            DialogResult = true;
        }

        /// <summary>Devolve o nome digitado, ou null quando o usuario cancelou.</summary>
        public static string Ask(Window owner, string title, string initial)
        {
            var dialog = new CollectionNameDialog(title, initial);
            if (owner != null && owner.IsLoaded) dialog.Owner = owner;
            return dialog.ShowDialog() == true ? dialog.Value : null;
        }
    }

    /// <summary>Todas as colecoes do usuario, com criacao e manutencao.</summary>
    public sealed class CollectionsPage : UserControl, IRefreshable
    {
        private readonly MainWindow _host;
        private readonly WrapPanel _grid;
        private readonly TextBlock _subtitle;
        private readonly TextBlock _stats;

        public CollectionsPage(MainWindow host)
        {
            _host = host;
            var root = new StackPanel { Margin = new Thickness(34, 26, 34, 46) };

            var head = new DockPanel { LastChildFill = false };
            var titles = new StackPanel();
            titles.Children.Add(Theme.H1("Coleções"));
            _subtitle = new TextBlock
            {
                Text = "Listas pessoais, independentes dos favoritos",
                FontSize = 13,
                Foreground = Theme.Muted,
                Margin = new Thickness(2, 2, 0, 0),
            };
            titles.Children.Add(_subtitle);
            DockPanel.SetDock(titles, Dock.Left);
            head.Children.Add(titles);

            var create = Theme.Btn("＋  Nova coleção", "PrimaryButton");
            create.VerticalAlignment = VerticalAlignment.Center;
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

            _stats = new TextBlock
            {
                FontSize = 12.5,
                Foreground = Theme.Muted,
                Margin = new Thickness(2, 16, 0, 12),
            };
            root.Children.Add(_stats);

            _grid = new WrapPanel();
            root.Children.Add(_grid);

            Content = Ui.Scroll(root);
            Render();
        }

        public void Refresh() => Render();

        private void Create()
        {
            var name = CollectionNameDialog.Ask(Window.GetWindow(this), "Nova coleção", string.Empty);
            if (name == null) return;
            var created = LocalStore.Instance.CreateCollection(name);
            _host.Toast("Coleção \"" + created.Name + "\" criada.");
            _host.ShowCollection(created.Id);
        }

        private void Render()
        {
            _grid.Children.Clear();
            var collections = LocalStore.Instance.Collections;

            var total = collections.Sum(c => c.Items.Count);
            _stats.Text = collections.Count + " coleção(ões) · " + total + " obra(s) guardada(s)";
            _subtitle.Text = collections.Count == 0
                ? "Listas pessoais, independentes dos favoritos"
                : "Agrupe obras por tema, idioma ou o que fizer sentido para você.";

            if (collections.Count == 0)
            {
                var empty = new StackPanel { Margin = new Thickness(0, 20, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
                empty.Children.Add(new TextBlock
                {
                    Text = "Nenhuma coleção ainda.",
                    FontSize = 16,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.Text,
                });
                empty.Children.Add(new TextBlock
                {
                    Text = "Crie uma lista e adicione obras pelo botão ＋ Coleção na página da obra.",
                    FontSize = 13,
                    Foreground = Theme.Muted,
                    Margin = new Thickness(0, 6, 0, 0),
                });
                _grid.Children.Add(empty);
                return;
            }

            foreach (var collection in collections)
            {
                var current = collection;
                _grid.Children.Add(BuildCard(current));
            }
        }

        private Border BuildCard(Collection collection)
        {
            var card = new Border
            {
                Width = 252,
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

            var strip = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Height = 58,
                Margin = new Thickness(0, 0, 0, 10),
            };
            if (collection.Items.Count == 0)
            {
                strip.Children.Add(new Border
                {
                    Width = 42,
                    Height = 58,
                    CornerRadius = new CornerRadius(7),
                    Background = Theme.Panel2,
                    Child = new TextBlock
                    {
                        Text = "▦",
                        FontSize = 18,
                        Foreground = Theme.Muted,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                });
            }
            else
            {
                foreach (var item in collection.Items.OrderByDescending(i => i.Added).Take(3))
                    strip.Children.Add(Thumb(item.Cover, item.Source, item.Title, 42, 58));
            }
            stack.Children.Add(strip);

            stack.Children.Add(new TextBlock
            {
                Text = collection.Name,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            stack.Children.Add(new TextBlock
            {
                Text = collection.Items.Count == 1 ? "1 obra" : collection.Items.Count + " obras",
                FontSize = 11.5,
                Foreground = Theme.Muted,
                Margin = new Thickness(0, 3, 0, 0),
            });

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 11, 0, 0) };

            var open = Theme.Btn("Abrir", "GhostButton");
            open.Margin = new Thickness(0, 0, 6, 0);
            open.Click += (_, _) => _host.ShowCollection(collection.Id);
            actions.Children.Add(open);

            var rename = Theme.Btn("✏", "IconButton");
            rename.Margin = new Thickness(0, 0, 6, 0);
            rename.ToolTip = "Renomear";
            rename.Click += (_, _) =>
            {
                var name = CollectionNameDialog.Ask(Window.GetWindow(this), "Renomear coleção", collection.Name);
                if (name == null) return;
                LocalStore.Instance.RenameCollection(collection.Id, name);
                Render();
            };
            actions.Children.Add(rename);

            var remove = Theme.Btn("✕", "IconButton");
            remove.ToolTip = "Excluir coleção";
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

        private void Delete(Collection collection)
        {
            var answer = MessageBox.Show(
                "Excluir a coleção \"" + collection.Name + "\"? As obras continuam nos favoritos.",
                "Solo Mangás", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            LocalStore.Instance.DeleteCollection(collection.Id);
            _host.Toast("Coleção excluída.");
            Render();
        }

        /// <summary>Miniatura quadrada de capa, com a letra do titulo como reserva.</summary>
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

            if (string.IsNullOrEmpty(cover)) return box;

            var cached = ImageLoader.GetCached(cover, (int)Math.Ceiling(width * 2));
            if (cached != null)
            {
                image.Source = cached;
                return box;
            }

            _ = ImageLoader.LoadAsync(cover, (int)Math.Ceiling(width * 2), MangaCard.RefererFor(source))
                .ContinueWith(t =>
                {
                    if (t.Status != System.Threading.Tasks.TaskStatus.RanToCompletion || t.Result == null) return;
                    var bitmap = t.Result;
                    box.Dispatcher.BeginInvoke(new Action(() => image.Source = bitmap));
                });
            return box;
        }
    }

    /// <summary>Obras dentro de uma colecao.</summary>
    public sealed class CollectionPage : UserControl, IRefreshable
    {
        private readonly MainWindow _host;
        private readonly string _id;
        private readonly StackPanel _list;
        private readonly TextBlock _title;
        private readonly TextBlock _subtitle;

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

            var head = new DockPanel { LastChildFill = false };
            var titles = new StackPanel();
            _title = Theme.H1("Coleção");
            titles.Children.Add(_title);
            _subtitle = new TextBlock
            {
                Text = string.Empty,
                FontSize = 13,
                Foreground = Theme.Muted,
                Margin = new Thickness(2, 2, 0, 0),
            };
            titles.Children.Add(_subtitle);
            DockPanel.SetDock(titles, Dock.Left);
            head.Children.Add(titles);

            var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var rename = Theme.Btn("✏  Renomear", "GhostButton");
            rename.Margin = new Thickness(0, 0, 8, 0);
            rename.Click += (_, _) => Rename();
            tools.Children.Add(rename);

            var remove = Theme.Btn("Excluir", "DangerButton");
            remove.Click += (_, _) => Delete();
            tools.Children.Add(remove);

            DockPanel.SetDock(tools, Dock.Right);
            head.Children.Add(tools);
            root.Children.Add(head);

            root.Children.Add(new Border
            {
                Height = 1,
                Margin = new Thickness(0, 16, 0, 16),
                Background = new LinearGradientBrush(Theme.AccentColor, Colors.Transparent, new Point(0, 0), new Point(1, 0)),
            });

            _list = new StackPanel();
            root.Children.Add(_list);

            Content = Ui.Scroll(root);
            Render();
        }

        public void Refresh() => Render();

        private void Rename()
        {
            var collection = LocalStore.Instance.GetCollection(_id);
            if (collection == null) return;
            var name = CollectionNameDialog.Ask(Window.GetWindow(this), "Renomear coleção", collection.Name);
            if (name == null) return;
            LocalStore.Instance.RenameCollection(_id, name);
            Render();
        }

        private void Delete()
        {
            var collection = LocalStore.Instance.GetCollection(_id);
            if (collection == null) return;
            var answer = MessageBox.Show(
                "Excluir a coleção \"" + collection.Name + "\"? As obras continuam nos favoritos.",
                "Solo Mangás", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            LocalStore.Instance.DeleteCollection(_id);
            _host.Toast("Coleção excluída.");
            _host.ShowCollections();
        }

        private void Render()
        {
            _list.Children.Clear();
            var collection = LocalStore.Instance.GetCollection(_id);
            if (collection == null)
            {
                _title.Text = "Coleção";
                _subtitle.Text = "Esta coleção não existe mais.";
                return;
            }

            _title.Text = collection.Name;
            _subtitle.Text = (collection.Items.Count == 1 ? "1 obra" : collection.Items.Count + " obras") +
                             " · criada em " + collection.Created.ToString("dd/MM/yyyy");

            if (collection.Items.Count == 0)
            {
                var empty = new StackPanel { Margin = new Thickness(0, 20, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
                empty.Children.Add(new TextBlock
                {
                    Text = "Coleção vazia.",
                    FontSize = 16,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.Text,
                });
                empty.Children.Add(new TextBlock
                {
                    Text = "Abra uma obra e use ＋ Coleção para guardá-la aqui.",
                    FontSize = 13,
                    Foreground = Theme.Muted,
                    Margin = new Thickness(0, 6, 0, 14),
                });
                var browse = Theme.Btn("Explorar catálogo", "PrimaryButton");
                browse.HorizontalAlignment = HorizontalAlignment.Left;
                browse.Click += (_, _) => _host.ShowCatalog();
                empty.Children.Add(browse);
                _list.Children.Add(empty);
                return;
            }

            foreach (var item in collection.Items.OrderByDescending(i => i.Added))
            {
                var current = item;
                _list.Children.Add(BuildRow(current));
            }
        }

        private Border BuildRow(CollectionItem item)
        {
            var row = new Border
            {
                Background = Theme.Panel,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 10),
                Cursor = Cursors.Hand,
                ToolTip = "Abrir " + item.Title,
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var thumb = CollectionsPage.Thumb(item.Cover, item.Source, item.Title, 58, 82);
            thumb.Margin = new Thickness(0);
            thumb.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(thumb, 0);
            grid.Children.Add(thumb);

            var texts = new StackPanel { Margin = new Thickness(13, 2, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock
            {
                Text = item.Title,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 640,
                HorizontalAlignment = HorizontalAlignment.Left,
            });

            var badges = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
            badges.Children.Add(Badge(SourceRegistry.Instance.NameOf(item.Source)));
            if (item.Adult) badges.Children.Add(Badge("+18", Theme.DangerSoft));
            badges.Children.Add(new TextBlock
            {
                Text = "adicionada em " + item.Added.ToString("dd/MM/yyyy"),
                FontSize = 11,
                Foreground = Theme.Muted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 0),
            });
            texts.Children.Add(badges);
            Grid.SetColumn(texts, 1);
            grid.Children.Add(texts);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var open = Theme.Btn("Abrir", "GhostButton");
            open.Margin = new Thickness(0, 0, 8, 0);
            open.Click += (_, _) => _host.ShowManga(item.Source, item.Id, item.Adult);
            actions.Children.Add(open);

            var remove = Theme.Btn("✕", "IconButton");
            remove.ToolTip = "Remover da coleção";
            remove.Click += (_, _) =>
            {
                LocalStore.Instance.RemoveFromCollection(_id, item.Source, item.Id);
                _host.Toast("Removida da coleção.");
                Render();
            };
            actions.Children.Add(remove);

            Grid.SetColumn(actions, 2);
            grid.Children.Add(actions);

            row.Child = grid;
            row.MouseEnter += (_, _) => { row.Background = Theme.Panel2; row.BorderBrush = Theme.AccentLine; };
            row.MouseLeave += (_, _) => { row.Background = Theme.Panel; row.BorderBrush = Theme.Line; };
            row.MouseLeftButtonUp += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject d && Ui.FindAncestor<Button>(d) != null) return;
                _host.ShowManga(item.Source, item.Id, item.Adult);
            };
            return row;
        }

        private static Border Badge(string text, Brush background = null) => new Border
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
                Foreground = Theme.Accent2,
            },
        };
    }
}
