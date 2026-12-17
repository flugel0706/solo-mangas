using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SoloMangasNative
{
    /// <summary>Favoritos salvos no computador, com filtros, novidades e retomada de leitura.</summary>
    public sealed class FavoritesPage : UserControl, IRefreshable
    {
        private readonly MainWindow _host;
        private readonly StackPanel _list;
        private readonly WrapPanel _chips;
        private readonly TextBlock _subtitle;
        private readonly TextBlock _stats;
        private readonly Button _sortBtn;
        private Button _verifyBtn;

        /// <summary>Filtro atual: all, news, reading, unread.</summary>
        private string _filter = "all";
        /// <summary>Ordenacao: 0 recentes, 1 A-Z, 2 novidades.</summary>
        private int _sort;

        public FavoritesPage(MainWindow host)
        {
            _host = host;
            var root = new StackPanel { Margin = new Thickness(34, 26, 34, 46) };

            var head = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 4) };
            var titles = new StackPanel();
            titles.Children.Add(Theme.H1("Favoritos"));
            _subtitle = new TextBlock
            {
                Text = "Suas obras salvas, de todas as fontes",
                FontSize = 13,
                Foreground = Theme.Muted,
                Margin = new Thickness(2, 2, 0, 0),
            };
            titles.Children.Add(_subtitle);
            DockPanel.SetDock(titles, Dock.Left);
            head.Children.Add(titles);

            var tools = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
            };

            _verifyBtn = Theme.Btn("↻  Verificar novidades", "GhostButton");
            _verifyBtn.Margin = new Thickness(0, 0, 8, 0);
            _verifyBtn.ToolTip = "Consulta todas as fontes agora e conta o que saiu depois da sua última visita";
            _verifyBtn.Click += (_, _) => VerifyNews();
            tools.Children.Add(_verifyBtn);

            _sortBtn = Theme.Btn("Ordem: recentes", "GhostButton");
            _sortBtn.ToolTip = "Alternar entre favoritados recentes, ordem alfabética e mais novidades";
            _sortBtn.Click += (_, _) =>
            {
                _sort = (_sort + 1) % 3;
                _sortBtn.Content = SortLabel();
                Render();
            };
            tools.Children.Add(_sortBtn);

            DockPanel.SetDock(tools, Dock.Right);
            head.Children.Add(tools);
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
                Margin = new Thickness(2, 16, 0, 0),
            };
            root.Children.Add(_stats);

            _chips = new WrapPanel { Margin = new Thickness(0, 10, 0, 12) };
            root.Children.Add(_chips);

            _list = new StackPanel();
            root.Children.Add(_list);

            Content = Ui.Scroll(root);
            Render();
        }

        public void Refresh() => Render();

        private string SortLabel()
        {
            switch (_sort)
            {
                case 1: return "Ordem: A–Z";
                case 2: return "Ordem: novidades";
                default: return "Ordem: recentes";
            }
        }

        private void VerifyNews()
        {
            if (LibraryScanner.IsRunning)
            {
                _host.Toast("A verificação já está em andamento.");
                return;
            }
            _ = RunScanAsync();
        }

        private async System.Threading.Tasks.Task RunScanAsync()
        {
            _verifyBtn.IsEnabled = false;
            _verifyBtn.Content = "Verificando…";
            try
            {
                var progress = new Progress<LibraryScanProgress>(p =>
                {
                    _subtitle.Text = p.Total == 0
                        ? "Verificando…"
                        : "Verificando " + p.Done + "/" + p.Total + " · " + p.Current;
                });

                var result = await LibraryScanner.ScanAsync(progress, CancellationToken.None);
                _host.UpdateLibraryBadges();
                _host.Toast(result.Summary, result.Failed > 0 && result.NewChapters == 0);
                if (result.NewChapters > 0)
                    Notify.NewChapters(result.NewChapters, result.Summary);
            }
            catch (Exception ex)
            {
                _host.Toast(ex.Message, true);
            }
            finally
            {
                _verifyBtn.IsEnabled = true;
                _verifyBtn.Content = "↻  Verificar novidades";
                Render();
            }
        }

        private void BuildChips(int newsCount, int readingCount, int unreadCount, int total)
        {
            _chips.Children.Clear();
            AddChip("Todos  ·  " + total, "all");
            AddChip("Com novidade  ·  " + newsCount, "news");
            AddChip("Em andamento  ·  " + readingCount, "reading");
            AddChip("Não lidas  ·  " + unreadCount, "unread");
        }

        private void AddChip(string text, string key)
        {
            var active = _filter == key;
            var chip = Ui.Chip(text, () =>
            {
                _filter = key;
                Render();
            }, active);
            chip.Margin = new Thickness(0, 0, 8, 8);
            _chips.Children.Add(chip);
        }

        private void Render()
        {
            _list.Children.Clear();

            var all = LocalStore.Instance.Favorites
                .Where(f => SourceRegistry.Instance.Has(f.Source))
                .ToList();

            var newsCount = all.Count(f => f.NewChapters > 0);
            var readingCount = all.Count(f => LocalStore.Instance.GetHistory(f.Source, f.Id) != null);
            var unreadCount = all.Count - readingCount;
            BuildChips(newsCount, readingCount, unreadCount, all.Count);

            var favs = all;
            switch (_filter)
            {
                case "news":
                    favs = all.Where(f => f.NewChapters > 0).ToList();
                    break;
                case "reading":
                    favs = all.Where(f => LocalStore.Instance.GetHistory(f.Source, f.Id) != null).ToList();
                    break;
                case "unread":
                    favs = all.Where(f => LocalStore.Instance.GetHistory(f.Source, f.Id) == null).ToList();
                    break;
            }

            if (_sort == 1)
                favs = favs.OrderBy(f => f.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
            else if (_sort == 2)
                favs = favs.OrderByDescending(f => f.NewChapters).ThenByDescending(f => f.LastScan).ToList();

            var sources = favs.Select(f => f.Source).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            _stats.Text = (favs.Count == all.Count ? all.Count + " obra(s)" : favs.Count + " de " + all.Count + " obra(s)") +
                          " · " + newsCount + " com novidade · " + readingCount + " em andamento · " +
                          sources + " fonte(s)";

            _subtitle.Text = all.Count == 0
                ? "Suas obras salvas, de todas as fontes"
                : "Toque em uma obra para abrir; use Continuar para retomar de onde parou.";

            if (all.Count == 0)
            {
                _list.Children.Add(EmptyState());
                return;
            }

            if (favs.Count == 0)
            {
                _list.Children.Add(Ui.Empty("Nenhuma obra neste filtro."));
                return;
            }

            foreach (var f in favs)
            {
                var entry = f;
                _list.Children.Add(BuildRow(entry));
            }
        }

        private FrameworkElement EmptyState()
        {
            var box = new StackPanel { Margin = new Thickness(0, 30, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            box.Children.Add(new TextBlock
            {
                Text = "Nenhuma obra favoritada ainda.",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
            });
            box.Children.Add(new TextBlock
            {
                Text = "Abra uma obra e toque em ♡ Favoritar para guardá-la aqui.",
                FontSize = 13,
                Foreground = Theme.Muted,
                Margin = new Thickness(0, 6, 0, 14),
            });
            var browse = Theme.Btn("Explorar catálogo", "PrimaryButton");
            browse.HorizontalAlignment = HorizontalAlignment.Left;
            browse.Click += (_, _) => _host.ShowCatalog();
            box.Children.Add(browse);
            return box;
        }

        private Border BuildRow(FavEntry entry)
        {
            var hist = LocalStore.Instance.GetHistory(entry.Source, entry.Id);
            var row = new Border
            {
                Background = Theme.Panel,
                BorderBrush = entry.NewChapters > 0 ? Theme.AccentLine : Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 10),
                Cursor = Cursors.Hand,
                ToolTip = string.IsNullOrEmpty(entry.ScanError)
                    ? "Abrir " + entry.Title
                    : "Abrir " + entry.Title + "\nÚltima verificação falhou: " + entry.ScanError,
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var coverBox = new Border
            {
                Width = 58,
                Height = 82,
                CornerRadius = new CornerRadius(8),
                Background = Theme.Panel2,
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Ui.RoundClip(coverBox, 8);
            var coverGrid = new Grid();
            coverGrid.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(entry.Title) ? "?" : entry.Title.Trim().Substring(0, 1).ToUpperInvariant(),
                FontSize = 26,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.AccentSoft,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            });
            var img = new Image { Stretch = Stretch.UniformToFill };
            coverGrid.Children.Add(img);
            if (entry.NewChapters > 0)
            {
                var label = entry.NewChapters == 1 ? "NOVO" : "+" + entry.NewChapters;
                var tip = entry.NewChapters == 1 ? "1 cap\u00EDtulo novo" : entry.NewChapters + " cap\u00EDtulos novos";
                if (!string.IsNullOrWhiteSpace(entry.NewestChapterTitle)) tip += "\n\u00DAltimo: " + entry.NewestChapterTitle;
                coverGrid.Children.Add(new Border
                {
                    Background = Theme.Grad,
                    CornerRadius = new CornerRadius(0, 0, 8, 0),
                    Padding = new Thickness(6, 3, 7, 3),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    IsHitTestVisible = false,
                    ToolTip = tip,
                    Child = new TextBlock
                    {
                        Text = label,
                        FontSize = 8.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White,
                    },
                });
            }
            coverBox.Child = coverGrid;
            if (!string.IsNullOrEmpty(entry.Cover))
            {
                var cached = ImageLoader.GetCached(entry.Cover, 160);
                if (cached != null) img.Source = cached;
                else
                {
                    _ = ImageLoader.LoadAsync(entry.Cover, 160, MangaCard.RefererFor(entry.Source))
                        .ContinueWith(t =>
                        {
                            if (t.Status != System.Threading.Tasks.TaskStatus.RanToCompletion || t.Result == null) return;
                            var bitmap = t.Result;
                            Dispatcher.BeginInvoke(new Action(() => img.Source = bitmap));
                        });
                }
            }
            Grid.SetColumn(coverBox, 0);
            grid.Children.Add(coverBox);

            var texts = new StackPanel { Margin = new Thickness(13, 2, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock
            {
                Text = entry.Title,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 640,
                HorizontalAlignment = HorizontalAlignment.Left,
            });

            var badges = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
            badges.Children.Add(Badge(SourceRegistry.Instance.NameOf(entry.Source), Theme.Accent2, Theme.AccentSoft));
            if (entry.Adult) badges.Children.Add(Badge("+18", Theme.Accent2, Theme.DangerSoft));
            if (entry.NewChapters > 0)
                badges.Children.Add(Badge(
                    entry.NewChapters == 1 ? "1 cap\u00EDtulo novo" : entry.NewChapters + " cap\u00EDtulos novos",
                    Theme.Accent2, Theme.AccentSoft));
            badges.Children.Add(new TextBlock
            {
                Text = "favoritado em " + entry.Added.ToString("dd/MM/yyyy"),
                FontSize = 11,
                Foreground = Theme.Muted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 0),
            });
            texts.Children.Add(badges);

            if (hist != null && !string.IsNullOrWhiteSpace(hist.ChapterId))
            {
                var pct = (int)Math.Round(Math.Max(0, Math.Min(1, hist.Position)) * 100);
                var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                line.Children.Add(new TextBlock
                {
                    Text = hist.ChapterTitle,
                    FontSize = 12,
                    Foreground = Theme.Text,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 340,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                line.Children.Add(new TextBlock
                {
                    Text = "  ·  " + pct + "%  ·  " + hist.Updated.ToString("dd/MM HH:mm"),
                    FontSize = 11,
                    Foreground = Theme.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                texts.Children.Add(line);

                var track = new Border
                {
                    Height = 4,
                    Width = 240,
                    CornerRadius = new CornerRadius(2),
                    Background = Theme.Panel2,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 6, 0, 0),
                };
                var fillGrid = new Grid();
                fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, Math.Min(1, hist.Position)), GridUnitType.Star) });
                fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, 1 - Math.Min(1, hist.Position)), GridUnitType.Star) });
                var fill = new Border { Background = Theme.Grad, CornerRadius = new CornerRadius(2) };
                Grid.SetColumn(fill, 0);
                fillGrid.Children.Add(fill);
                track.Child = fillGrid;
                texts.Children.Add(track);
            }
            else
            {
                texts.Children.Add(new TextBlock
                {
                    Text = "Ainda não lida",
                    FontSize = 11.5,
                    Foreground = Theme.Muted,
                    Margin = new Thickness(0, 7, 0, 0),
                });
            }

            Grid.SetColumn(texts, 1);
            grid.Children.Add(texts);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (hist != null && !string.IsNullOrEmpty(hist.ChapterId))
            {
                var cont = Theme.Btn("Continuar", "PrimaryButton");
                cont.Margin = new Thickness(0, 0, 8, 0);
                cont.ToolTip = hist.ChapterTitle;
                cont.Click += (_, _) => _host.ShowManga(entry.Source, entry.Id, entry.Adult, hist.ChapterId);
                actions.Children.Add(cont);
            }
            var open = Theme.Btn(hist != null ? "Do início" : "Abrir", "GhostButton");
            open.Margin = new Thickness(0, 0, 8, 0);
            open.Click += (_, _) => _host.ShowManga(entry.Source, entry.Id, entry.Adult);
            actions.Children.Add(open);

            var collect = Theme.Btn("▦", "IconButton");
            collect.Margin = new Thickness(0, 0, 8, 0);
            collect.ToolTip = "Guardar em uma coleção";
            collect.Click += (_, _) => ShowCollectionMenu(collect, entry);
            actions.Children.Add(collect);

            var remove = Theme.Btn("✕", "IconButton");
            remove.ToolTip = "Remover dos favoritos";
            remove.Click += (_, _) =>
            {
                LocalStore.Instance.RemoveFavorite(entry.Source, entry.Id);
                _host.Toast("Removido dos favoritos.");
                _host.UpdateLibraryBadges();
                Render();
            };
            actions.Children.Add(remove);
            Grid.SetColumn(actions, 2);
            grid.Children.Add(actions);

            row.Child = grid;
            row.MouseEnter += (_, _) => { row.Background = Theme.Panel2; row.BorderBrush = Theme.AccentLine; };
            row.MouseLeave += (_, _) =>
            {
                row.Background = Theme.Panel;
                row.BorderBrush = entry.NewChapters > 0 ? Theme.AccentLine : Theme.Line;
            };
            row.MouseLeftButtonUp += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject d && Ui.FindAncestor<Button>(d) != null) return;
                _host.ShowManga(entry.Source, entry.Id, entry.Adult);
            };
            return row;
        }

        /// <summary>Menu de colecoes para uma obra do favorito.</summary>
        private void ShowCollectionMenu(Button anchor, FavEntry entry)
        {
            var menu = new ContextMenu();
            var collections = LocalStore.Instance.Collections;

            if (collections.Count == 0)
                menu.Items.Add(new MenuItem { Header = "Nenhuma coleção ainda", IsEnabled = false });
            else
            {
                foreach (var c in collections)
                {
                    var collection = c;
                    var item = new MenuItem
                    {
                        Header = collection.Name,
                        IsCheckable = true,
                        IsChecked = LocalStore.Instance.IsInCollection(collection.Id, entry.Source, entry.Id),
                    };
                    item.Click += (_, _) =>
                    {
                        var manga = new Manga
                        {
                            Source = entry.Source,
                            Id = entry.Id,
                            Title = entry.Title,
                            Cover = entry.Cover,
                            Url = entry.Url,
                            Adult = entry.Adult,
                        };
                        var added = LocalStore.Instance.ToggleInCollection(collection.Id, manga);
                        _host.Toast(added
                            ? "Guardada em \"" + collection.Name + "\"."
                            : "Removida de \"" + collection.Name + "\".");
                    };
                    menu.Items.Add(item);
                }
            }

            menu.Items.Add(new Separator());
            var create = new MenuItem { Header = "Nova coleção ou universo…" };
            create.Click += (_, _) =>
            {
                var data = CollectionEditDialog.Ask(Window.GetWindow(this), "Novo universo ou coleção", new CollectionEditDialog.Data());
                if (data == null) return;
                var created = LocalStore.Instance.CreateCollection(data.Name, data.IsUniverse, data.Description, data.Banner);
                LocalStore.Instance.ToggleInCollection(created.Id, new Manga
                {
                    Source = entry.Source,
                    Id = entry.Id,
                    Title = entry.Title,
                    Cover = entry.Cover,
                    Url = entry.Url,
                    Adult = entry.Adult,
                });
                _host.Toast("Guardada em \"" + created.Name + "\".");
            };
            menu.Items.Add(create);

            menu.PlacementTarget = anchor;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private static Border Badge(string text, Brush fg, Brush bg) => new Border
        {
            Background = bg,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg,
            },
        };
    }
}
