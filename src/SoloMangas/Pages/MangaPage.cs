using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SoloMangasNative
{
    public sealed class MangaPage : UserControl, IRefreshable, IPageSource
    {
        private readonly MainWindow _host;
        private readonly ISource _source;
        private readonly string _id;
        private readonly bool _adultHint;
        private readonly string _openChapterId;

        private readonly StackPanel _root;
        private readonly StackPanel _info;
        private readonly Border _coverBox;
        private readonly Image _cover;
        private readonly TextBlock _coverLetter;
        private readonly StackPanel _chapterPanel;
        private readonly TextBlock _status;
        private readonly TextBlock _chapterCount;
        private readonly TextBox _filter;
        private readonly Button _orderBtn;
        private readonly DispatcherTimer _filterTimer;
        private Button _favBtn;
        private Button _readBtn;

        private Manga _manga;
        private List<Chapter> _chapters = new List<Chapter>();
        private bool _descOrder = true;
        private int _renderGen;
        private StackPanel _list;
        private List<Chapter> _renderList = new List<Chapter>();
        private int _renderShown;
        private int _lastBucket = int.MinValue;
        private Dictionary<int, int> _unreadByBucket = new Dictionary<int, int>();
        private Dictionary<int, int> _newByBucket = new Dictionary<int, int>();
        private Button _showMore;
        private string _resumeChapterId = string.Empty;

        // Universo descoberto na propria fonte: as obras irmas e o universo em
        // que elas foram juntadas. A secao e montada em RenderInfo (que roda de
        // novo no Refresh) e preenchida quando a busca termina.
        private readonly StackPanel _universeHost = new StackPanel { Margin = new Thickness(0, 0, 0, 14), MaxWidth = 780 };
        private UniverseDiscovery _discovery;
        private Collection _universeJoined;
        private int _universeGen;
        private bool _adultMode;
        private bool _universeSearching;
        private bool _universeExpanded;
        private bool _universeToggled;

        /// <summary>Ultimo capitulo que o usuario ja tinha visto; base do selo NOVO desta visita.</summary>
        private string _newSinceId = string.Empty;
        private readonly HashSet<string> _newChapters = new HashSet<string>(StringComparer.Ordinal);

        public string PageSource => _source.Key;

        public MangaPage(MainWindow host, string source, string id, bool adult, string openChapterId = null)
        {
            _host = host;
            _source = SourceRegistry.Instance.Get(source);
            _id = id;
            _adultHint = adult;
            _openChapterId = openChapterId;
            _descOrder = LocalStore.Instance.Settings.ChapterOrderDesc;

            _root = new StackPanel { Margin = new Thickness(34, 18, 34, 46) };

            var back = Theme.Btn("←  Voltar", "GhostButton");
            back.HorizontalAlignment = HorizontalAlignment.Left;
            back.Margin = new Thickness(0, 0, 0, 18);
            back.Click += (_, _) =>
            {
                if (!_host.GoBack()) _host.ShowHome();
            };
            _root.Children.Add(back);

            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _coverBox = new Border
            {
                Width = 242,
                Height = 336,
                CornerRadius = new CornerRadius(16),
                Background = Theme.Panel2,
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 26, 20),
            };
            Ui.RoundClip(_coverBox, 16);
            var coverGrid = new Grid();
            coverGrid.Children.Add(new Border
            {
                Background = Theme.GradPanel,
            });
            // Letra grande enquanto a capa não chega (ou quando a fonte está fora).
            _coverLetter = new TextBlock
            {
                Text = string.Empty,
                FontSize = 96,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.AccentSoft,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            };
            coverGrid.Children.Add(_coverLetter);
            _cover = new Image { Stretch = Stretch.UniformToFill, Opacity = 0 };
            coverGrid.Children.Add(_cover);
            coverGrid.Children.Add(new Border
            {
                Height = 1,
                VerticalAlignment = VerticalAlignment.Top,
                Background = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)),
                IsHitTestVisible = false,
            });
            _coverBox.Child = coverGrid;
            Grid.SetColumn(_coverBox, 0);
            head.Children.Add(_coverBox);

            _info = new StackPanel();
            Grid.SetColumn(_info, 1);
            head.Children.Add(_info);

            _root.Children.Add(head);

            _status = new TextBlock { Foreground = Theme.Muted, FontSize = 13, Margin = new Thickness(0, 4, 0, 8), TextWrapping = TextWrapping.Wrap };
            _root.Children.Add(_status);

            // ---------------- capítulos ----------------
            var chapHead = new DockPanel { Margin = new Thickness(0, 14, 0, 12) };
            var chTitles = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            chTitles.Children.Add(Ui.AccentBar(22, 4));
            chTitles.Children.Add(new TextBlock
            {
                Text = "Capítulos",
                FontSize = 19,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.Text,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(9, 0, 0, 0),
            });
            _chapterCount = new TextBlock { Foreground = Theme.Muted, FontSize = 12.5, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            chTitles.Children.Add(_chapterCount);
            DockPanel.SetDock(chTitles, Dock.Left);
            chapHead.Children.Add(chTitles);

            var tools = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            var filterField = new SearchField("Filtrar capítulos…", 230) { Margin = new Thickness(0, 0, 8, 0) };
            _filter = filterField.Box;
            tools.Children.Add(filterField);
            _orderBtn = Theme.Btn("Ordem: último → 1º", "GhostButton");
            _orderBtn.ToolTip = "Alternar a ordem dos capítulos";
            _orderBtn.Click += (_, _) =>
            {
                _descOrder = !_descOrder;
                _orderBtn.Content = _descOrder ? "Ordem: último → 1º" : "Ordem: 1º → último";
                RenderChapters();
            };
            tools.Children.Add(_orderBtn);
            DockPanel.SetDock(tools, Dock.Right);
            chapHead.Children.Add(tools);
            _root.Children.Add(chapHead);

            _chapterPanel = new StackPanel();
            _root.Children.Add(_chapterPanel);

            Content = Ui.Scroll(_root);

            // Filtro com debounce: só redesenha depois da pausa de digitação.
            _filterTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(190) };
            _filterTimer.Tick += (_, _) =>
            {
                _filterTimer.Stop();
                RenderChapters();
            };
            _filter.TextChanged += (_, _) =>
            {
                _filterTimer.Stop();
                _filterTimer.Start();
            };
        }

        public async Task LoadAsync()
        {
            _status.Foreground = Theme.Muted;
            _status.Text = "Carregando obra…";

            var adult = _adultHint || LocalStore.Instance.Settings.Adult;
            Manga manga = null;
            string mangaError = null;
            string chapterError = null;

            // Detalhe e capítulos em paralelo, mas independentes: uma falha na
            // lista de capítulos não impede abrir a obra (e vice-versa).
            var mangaTask = _source.MangaAsync(_id, adult);
            var chaptersTask = _source.ChaptersAsync(_id);

            try { manga = await mangaTask.ConfigureAwait(true); }
            catch (Exception ex) { mangaError = ex.Message; }

            try
            {
                var raw = await chaptersTask.ConfigureAwait(true);
                _chapters = ChapterOrder.Ascending(raw);
            }
            catch (Exception ex)
            {
                _chapters = new List<Chapter>();
                chapterError = ex.Message;
            }

            if (manga == null)
            {
                _status.Foreground = Theme.Accent2;
                _status.Text = "Falha ao abrir a obra: " + (mangaError ?? "não encontrada");
                return;
            }

            _manga = manga;
            _manga.Source = _source.Key;
            if (string.IsNullOrEmpty(_manga.Id)) _manga.Id = _id;
            if (_manga.Chapters < _chapters.Count) _manga.Chapters = _chapters.Count;

            var hist = LocalStore.Instance.GetHistory(_manga.Source, _manga.Id);
            _resumeChapterId = hist != null && _chapters.Any(c => c.Id == hist.ChapterId) ? hist.ChapterId : string.Empty;

            // Guarda o ponto de corte antes de limpar o contador: os capitulos que
            // eram novidade continuam marcados nesta visita, e a proxima ja abre limpa.
            var favorite = LocalStore.Instance.GetFavorite(_manga.Source, _manga.Id);
            var seen = LocalStore.Instance.GetSeenState(_manga.Source, _manga.Id);
            if (seen != null && seen.NewChapters > 0)
            {
                var knownId = favorite != null && favorite.NewChapters > 0
                    ? favorite.KnownChapterId
                    : LocalStore.Instance.GetHistory(_manga.Source, _manga.Id)?.KnownChapterId;
                if (!string.IsNullOrEmpty(knownId))
                {
                    _newSinceId = knownId;
                    BuildNewSet();
                }
            }

            // Universo que a biblioteca ja conhece (varredura da tela Universos
            // ou busca anterior) aparece sem rede. O que nao roda mais sozinho e
            // a busca: abrir a obra nao dispara consulta nenhuma.
            PreloadKnownUniverse();

            RenderInfo();
            RenderChapters();
            _status.Foreground = Theme.Muted;
            _status.Text = chapterError == null ? string.Empty : "Não foi possível carregar os capítulos: " + chapterError;
            if (chapterError != null) _host.Toast("Capítulos indisponíveis nesta fonte agora.", true);

            if (_chapters.Count > 0)
            {
                var clearedFav = false;
                if (favorite != null)
                {
                    LocalStore.Instance.MarkFavoriteSeen(_manga.Source, _manga.Id, _chapters);
                    clearedFav = true;
                }
                var clearedHist = LocalStore.Instance.MarkHistorySeen(_manga.Source, _manga.Id, _chapters);
                if (clearedFav || clearedHist > 0) _host.UpdateLibraryBadges();
            }

            if (!string.IsNullOrEmpty(_openChapterId))
            {
                var target = _chapters.FirstOrDefault(c => c.Id == _openChapterId);
                if (target != null)
                {
                    OpenChapter(target);
                    return;
                }
            }
        }

        /// <summary>Atualiza lidos/capítulo atual quando o usuário volta do leitor.</summary>
        public void Refresh()
        {
            if (_manga == null) return;
            var hist = LocalStore.Instance.GetHistory(_manga.Source, _manga.Id);
            _resumeChapterId = hist != null && _chapters.Any(c => c.Id == hist.ChapterId) ? hist.ChapterId : string.Empty;
            RenderInfo();
            RenderChapters();
        }

        private void RenderInfo()
        {
            _info.Children.Clear();
            if (_coverLetter != null)
                _coverLetter.Text = string.IsNullOrWhiteSpace(_manga.Title)
                    ? "?"
                    : _manga.Title.Trim().Substring(0, 1).ToUpperInvariant();
            _info.Children.Add(new TextBlock
            {
                Text = _manga.Title,
                FontSize = 32,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 38,
            });
            if (!string.IsNullOrWhiteSpace(_manga.TitleAlt))
                _info.Children.Add(new TextBlock
                {
                    Text = _manga.TitleAlt,
                    FontSize = 13.5,
                    Foreground = Theme.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 0),
                });

            var meta = new WrapPanel { Margin = new Thickness(0, 14, 0, 8) };
            void AddMeta(string label, string value)
            {
                var b = new Border
                {
                    Background = Theme.Panel2,
                    BorderBrush = Theme.Line,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(11, 5, 11, 5),
                    Margin = new Thickness(0, 0, 8, 8),
                };
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new TextBlock { Text = label + "  ", FontSize = 11.5, Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center });
                sp.Children.Add(new TextBlock { Text = value, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center });
                b.Child = sp;
                meta.Children.Add(b);
            }

            AddMeta("Capítulos", (_manga.Chapters > 0 ? _manga.Chapters : _chapters.Count).ToString());
            if (!string.IsNullOrWhiteSpace(_manga.Status)) AddMeta("Status", _manga.Status);
            if (_manga.Year > 0) AddMeta("Ano", _manga.Year.ToString());
            AddMeta("Fonte", _source.Name);

            var readCount = LocalStore.Instance.ReadCount(_manga.Source, _chapters);
            AddMeta("Lidos", readCount + "/" + _chapters.Count);
            _info.Children.Add(meta);

            if (_chapters.Count > 0)
                _info.Children.Add(BuildProgress(readCount, _chapters.Count));

            if (_manga.Genres != null && _manga.Genres.Count > 0)
            {
                var chips = new WrapPanel { Margin = new Thickness(0, 2, 0, 12) };
                foreach (var g in _manga.Genres)
                {
                    var genre = g;
                    chips.Children.Add(Ui.Chip(genre, () => _host.ShowCatalog(genre: genre, resetStack: false)));
                }
                _info.Children.Add(chips);
            }

            if (!string.IsNullOrWhiteSpace(_manga.Description))
            {
                _info.Children.Add(new TextBlock
                {
                    Text = _manga.Description,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Theme.Muted,
                    FontSize = 13.5,
                    LineHeight = 21,
                    MaxWidth = 780,
                    Margin = new Thickness(0, 4, 0, 16),
                });
            }

            // Universo: a obra nao sai da biblioteca, mas ganha um atalho para a
            // pagina da franquia, onde estao as relacionadas e a ordem de leitura.
            var universes = LocalStore.Instance.CollectionsOf(_manga.Source, _manga.Id)
                .Where(c => c.IsUniverse && !c.Auto)
                .ToList();
            if (universes.Count > 0)
            {
                var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 16), MaxWidth = 780 };
                foreach (var u in universes)
                {
                    var universe = u;
                    panel.Children.Add(BuildUniversePanel(universe));
                }
                _info.Children.Add(panel);
            }

            var actions = new WrapPanel();
            var history = LocalStore.Instance.GetHistory(_manga.Source, _manga.Id);
            var resume = history == null ? null : _chapters.FirstOrDefault(c => c.Id == history.ChapterId);
            var firstUnread = _chapters.FirstOrDefault(c => !LocalStore.Instance.IsRead(_manga.Source, c.Id));
            var target = resume ?? firstUnread ?? _chapters.FirstOrDefault();

            var label = target == null ? "Sem capítulos"
                : resume != null ? "▶  Continuar  " + ShortTitle(resume.Title)
                : readCount > 0 ? "▶  Continuar leitura"
                : "▶  Ler do início";
            _readBtn = Theme.Btn(label, "PrimaryButton");
            _readBtn.Margin = new Thickness(0, 0, 10, 8);
            _readBtn.MaxWidth = 300;
            _readBtn.IsEnabled = target != null;
            if (target != null) _readBtn.Click += (_, _) => OpenChapter(target);
            actions.Children.Add(_readBtn);

            if (_chapters.Count > 1 && (resume != null || readCount > 0 || firstUnread != null))
            {
                var fromStart = Theme.Btn("↺  Do início", "GhostButton");
                fromStart.Margin = new Thickness(0, 0, 10, 8);
                fromStart.Click += (_, _) => OpenChapter(_chapters[0]);
                actions.Children.Add(fromStart);

                if (_chapters.Count > 2)
                {
                    var latest = Theme.Btn("⏭  Último capítulo", "GhostButton");
                    latest.Margin = new Thickness(0, 0, 10, 8);
                    latest.Click += (_, _) => OpenChapter(_chapters[_chapters.Count - 1]);
                    actions.Children.Add(latest);
                }
            }

            var isFav = LocalStore.Instance.IsFavorite(_manga.Source, _manga.Id);
            _favBtn = Theme.Btn(isFav ? "♥  Nos favoritos" : "♡  Favoritar", "GhostButton");
            _favBtn.Margin = new Thickness(0, 0, 10, 8);
            _favBtn.Click += (_, _) =>
            {
                var nowFav = LocalStore.Instance.ToggleFavorite(_manga);
                _favBtn.Content = nowFav ? "♥  Nos favoritos" : "♡  Favoritar";
                _host.Toast(nowFav ? "Adicionado aos favoritos." : "Removido dos favoritos.");
            };
            actions.Children.Add(_favBtn);

            var inCollections = LocalStore.Instance.CollectionsOf(_manga.Source, _manga.Id);
            var collectionBtn = Theme.Btn(
                inCollections.Count > 0 ? "▦  Em " + inCollections.Count + " coleção" : "▦  Coleção",
                "GhostButton");
            collectionBtn.Margin = new Thickness(0, 0, 10, 8);
            collectionBtn.ToolTip = "Guardar esta obra em uma coleção ou universo";
            collectionBtn.Click += (_, _) => ShowCollectionMenu(collectionBtn);
            actions.Children.Add(collectionBtn);

            if (!string.IsNullOrWhiteSpace(_manga.Url))
            {
                var site = Theme.Btn("Abrir site ↗", "GhostButton");
                site.Margin = new Thickness(0, 0, 10, 8);
                site.Click += (_, _) =>
                {
                    if (!IsSafeWebUrl(_manga.Url, out var uri))
                    {
                        _host.Toast("Link inválido: só http(s) é permitido.", true);
                        return;
                    }
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
                    catch (Exception ex) { _host.Toast(ex.Message, true); }
                };
                actions.Children.Add(site);

                var copy = Theme.Btn("Copiar link", "GhostButton");
                copy.Margin = new Thickness(0, 0, 10, 8);
                copy.Click += (_, _) =>
                {
                    try
                    {
                        Clipboard.SetText(_manga.Url);
                        _host.Toast("Link copiado.");
                    }
                    catch (Exception ex) { _host.Toast(ex.Message, true); }
                };
                actions.Children.Add(copy);
            }

            _info.Children.Add(actions);

            // O universo vem depois dos botoes de leitura: abrir a obra e ler, e
            // uma lista grande nao pode empurrar "Continuar leitura" para fora
            // da tela. Recolhido em universo grande, ele ocupa uma linha.
            _info.Children.Add(_universeHost);
            FillUniverseSection();

            if (!string.IsNullOrEmpty(_manga.Cover)) LoadCover();
        }

        private FrameworkElement BuildProgress(int readCount, int total)
        {
            var pct = total <= 0 ? 0 : Math.Max(0, Math.Min(1, (double)readCount / total));
            var wrap = new StackPanel { Margin = new Thickness(0, 2, 0, 14), HorizontalAlignment = HorizontalAlignment.Left };
            var head = new DockPanel { Width = 360, Margin = new Thickness(0, 0, 0, 5) };
            head.Children.Add(new TextBlock
            {
                Text = "PROGRESSO DE LEITURA",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Muted,
            });
            var pctText = new TextBlock
            {
                Text = (int)Math.Round(pct * 100) + "%",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Accent2,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            DockPanel.SetDock(pctText, Dock.Right);
            head.Children.Add(pctText);
            wrap.Children.Add(head);

            var track = new Border
            {
                Width = 360,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = Theme.Panel2,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            var fillGrid = new Grid();
            fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(pct, GridUnitType.Star) });
            fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - pct, GridUnitType.Star) });
            var fill = new Border { Background = Theme.Grad, CornerRadius = new CornerRadius(3) };
            Grid.SetColumn(fill, 0);
            fillGrid.Children.Add(fill);
            track.Child = fillGrid;
            wrap.Children.Add(track);
            return wrap;
        }

        private static string ShortTitle(string title)
        {
            title = (title ?? string.Empty).Trim();
            if (title.Length <= 24) return title;
            return title.Substring(0, 23).TrimEnd() + "…";
        }

        private void LoadCover()
        {
            var cached = ImageLoader.GetCached(_manga.Cover, 520);
            if (cached != null)
            {
                _cover.Source = cached;
                _cover.Opacity = 1;
                return;
            }
            _ = LoadCoverAsync();
        }

        private async Task LoadCoverAsync()
        {
            var bmp = await ImageLoader.LoadAsync(_manga.Cover, 520, MangaCard.RefererFor(_manga.Source)).ConfigureAwait(true);
            if (bmp == null || _cover == null) return;
            _cover.Source = bmp;
            _cover.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        }

        private void RenderChapters()
        {
            if (_manga == null) return;
            var gen = ++_renderGen;
            _chapterPanel.Children.Clear();
            _list = null;
            _showMore = null;
            _lastBucket = int.MinValue;

            var filtered = _chapters.AsEnumerable();
            var f = (_filter.Text ?? string.Empty).Trim();
            if (f.Length > 0)
                filtered = filtered.Where(c => c.Title.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0);
            var list = filtered.ToList();
            if (_descOrder) list.Reverse();

            _renderList = list;
            _renderShown = 0;

            var lidos = list.Count(c => LocalStore.Instance.IsRead(_manga.Source, c.Id));
            if (f.Length > 0)
                _chapterCount.Text = list.Count + " de " + _chapters.Count + " · " + lidos + " lidos";
            else
                _chapterCount.Text = _chapters.Count + " capítulos · " + lidos + " lidos";

            if (list.Count == 0)
            {
                _chapterPanel.Children.Add(Ui.Empty("Nenhum capítulo encontrado."));
                return;
            }

            // Quantos não lidos e quantos novos por faixa: a cabeça do grupo diz
            // o que falta ali, em vez de repetir um selo em cada linha.
            _unreadByBucket = new Dictionary<int, int>();
            _newByBucket = new Dictionary<int, int>();
            foreach (var c in list)
            {
                var bucket = ChapterIndex.Bucket(c.Number);
                if (!LocalStore.Instance.IsRead(_manga.Source, c.Id))
                {
                    _unreadByBucket.TryGetValue(bucket, out var n);
                    _unreadByBucket[bucket] = n + 1;
                }
                if (_newChapters.Contains(c.Id))
                {
                    _newByBucket.TryGetValue(bucket, out var k);
                    _newByBucket[bucket] = k + 1;
                }
            }

            _list = new StackPanel();

            // O índice vive num cartão: sem superfície, as linhas se dissolviam no
            // fundo da página e a lista parecia não ter começo nem fim.
            var cartao = new Border
            {
                Background = Theme.Panel,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Child = _list,
            };
            Ui.RoundClip(cartao, 14);
            _chapterPanel.Children.Add(cartao);

            _showMore = Theme.Btn("Mostrar mais", "GhostButton");
            _showMore.HorizontalAlignment = HorizontalAlignment.Center;
            _showMore.Margin = new Thickness(0, 14, 0, 0);
            _showMore.Click += (_, _) => AddMoreChapters();
            _chapterPanel.Children.Add(_showMore);

            AddMoreChapters();
            if (gen != _renderGen) return;
        }

        /// <summary>
        /// Renderiza os capítulos em lotes. Obras com 1000+ capítulos abrem na hora:
        /// os primeiros aparecem e o restante fica sob o botão "Mostrar mais".
        /// A cabeça de faixa entra na mesma passagem, então o lote nunca começa
        /// no meio de um grupo sem dizer a que faixa ele pertence.
        /// </summary>
        private void AddMoreChapters()
        {
            if (_list == null || _manga == null) return;
            const int chunk = 120;
            var gen = _renderGen;
            var end = Math.Min(_renderList.Count, _renderShown + chunk);
            for (var i = _renderShown; i < end; i++)
            {
                if (gen != _renderGen) return;
                var chapter = _renderList[i];
                var bucket = ChapterIndex.Bucket(chapter.Number);
                if (bucket != _lastBucket)
                {
                    _unreadByBucket.TryGetValue(bucket, out var unread);
                    _newByBucket.TryGetValue(bucket, out var news);
                    _list.Children.Add(ChapterIndex.GroupHeader(bucket, unread, news, _list.Children.Count == 0));
                    _lastBucket = bucket;
                }
                var read = LocalStore.Instance.IsRead(_manga.Source, chapter.Id);
                var current = !string.IsNullOrEmpty(_resumeChapterId) && chapter.Id == _resumeChapterId;
                var isNew = _newChapters.Contains(chapter.Id);
                _list.Children.Add(ChapterIndex.Row(chapter, read, isNew, current, OpenChapter));
            }
            _renderShown = end;

            if (_showMore == null) return;
            var remaining = _renderList.Count - _renderShown;
            if (remaining <= 0)
            {
                _showMore.Visibility = Visibility.Collapsed;
                return;
            }
            _showMore.Visibility = Visibility.Visible;
            _showMore.Content = "Mostrar mais " + Math.Min(chunk, remaining) + "  (" + remaining + " restantes)";
        }

        /// <summary>Marca quais capitulos vieram depois do ultimo que o usuario viu.</summary>
        private void BuildNewSet()
        {
            _newChapters.Clear();
            if (string.IsNullOrEmpty(_newSinceId)) return;
            var known = _chapters.FindIndex(c => string.Equals(c.Id, _newSinceId, StringComparison.Ordinal));
            if (known < 0) return;
            for (var i = known + 1; i < _chapters.Count; i++) _newChapters.Add(_chapters[i].Id);
        }

        /// <summary>
        /// Busca a franquia na fonte e junta as obras num universo automatico. Roda
        /// em segundo plano: se a fonte nao tiver busca, estiver fora do ar ou nao
        /// houver irma, a secao simplesmente nao aparece.
        /// </summary>
        private async Task DiscoverUniverseAsync(bool adult)
        {
            var gen = ++_universeGen;
            _adultMode = adult;
            _universeSearching = true;
            FillUniverseSection();

            try
            {
                var found = await UniverseFinder.DiscoverAsync(_source, _manga, adult).ConfigureAwait(true);
                if (gen != _universeGen || _manga == null) return;

                _discovery = found;
                _universeJoined = found != null && found.Any ? UniverseFinder.Join(_manga, found) : null;
            }
            catch
            {
                if (gen != _universeGen) return;
                _discovery = new UniverseDiscovery { Failed = true };
            }
            finally
            {
                if (gen == _universeGen)
                {
                    _universeSearching = false;
                    FillUniverseSection();
                }
            }
        }

        /// <summary>
        /// Mostra o universo que a biblioteca ja conhece sem tocar na rede: se a
        /// obra esta numa colecao de universo, os itens dela viram a secao. A
        /// busca continua sendo so quando o usuario pede.
        /// </summary>
        private void PreloadKnownUniverse()
        {
            if (_manga == null || _discovery != null) return;

            foreach (var collection in LocalStore.Instance.Collections)
            {
                if (!collection.IsUniverse) continue;

                var mine = collection.Items.FirstOrDefault(i =>
                    string.Equals(i.Source, _manga.Source, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(i.Id, _manga.Id, StringComparison.OrdinalIgnoreCase));
                if (mine == null) continue;

                var discovery = new UniverseDiscovery
                {
                    Anchor = UniverseWork.FromManga(_manga),
                    Name = collection.Name,
                    AnchorRelation = mine.Relation ?? string.Empty,
                    Sources = collection.Items.Select(i => i.Source)
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count(),
                };

                foreach (var item in collection.Items)
                {
                    if (ReferenceEquals(item, mine)) continue;
                    discovery.Links.Add(new UniverseLink
                    {
                        Work = new UniverseWork
                        {
                            Source = item.Source,
                            Id = item.Id,
                            Title = item.Title,
                            Cover = item.Cover,
                            Adult = item.Adult,
                        },
                        Relation = item.Relation ?? string.Empty,
                        Evidence = "universo " + (collection.Auto ? "automático da biblioteca" : "da sua biblioteca"),
                        Confidence = 90,
                    });
                }

                if (discovery.Links.Count == 0) continue;

                discovery.Main = discovery.Links.FirstOrDefault(l => l.Relation == Relations.Main)?.Work
                                 ?? discovery.Anchor;
                _discovery = discovery;
                _universeJoined = collection;
                return;
            }
        }

        /// <summary>Secao "Mesmo universo": as obras que a fonte devolveu para a franquia.</summary>
        /// <summary>Secao "Mesmo universo": obras confirmadas pelo titulo e pelo grafo da MangaDex.</summary>
        private void FillUniverseSection()
        {
            _universeHost.Children.Clear();
            if (_manga == null) return;

            // Procurando, sem descoberta ainda, com falha ou sem irmas: mostra o
            // estado. Silencio total era lido como funcionalidade quebrada.
            if (_universeSearching || _discovery == null || _discovery.Failed || !_discovery.Any)
            {
                _universeHost.Children.Add(BuildUniverseStatus());
                return;
            }

            var card = new Border
            {
                Background = Theme.Panel,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
            };
            Ui.RoundClip(card, 14);
            var stack = new StackPanel();
            card.Child = stack;

            var head = new Grid { Margin = new Thickness(15, 12, 15, 8) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            title.Children.Add(Ui.AccentBar(14, 3));
            title.Children.Add(new TextBlock
            {
                Text = "MESMO UNIVERSO",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Accent2,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
            });
            title.Children.Add(new Border
            {
                Background = Theme.AccentSoft,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "AUTOMATICO",
                    FontSize = 8.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = Theme.Accent2,
                },
            });
            head.Children.Add(title);

            var total = _discovery.Links.Count + 1;
            var where = total + (total == 1 ? " obra" : " obras");
            if (_discovery.Sources > 1) where += "  -  " + _discovery.Sources + " fontes";
            if (_discovery.GraphUsed) where += "  -  MangaDex";

            // Universo grande abre recolhido: uma lista de 149 obras nao pode
            // empurrar o botao de leitura. Quem decide abrir e o usuario.
            var expanded = _universeToggled ? _universeExpanded : _discovery.Links.Count <= 6;

            var right = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
            };
            right.Children.Add(new TextBlock
            {
                Text = where,
                FontSize = 11.5,
                Foreground = Theme.Muted,
                VerticalAlignment = VerticalAlignment.Center,
            });
            var toggle = Theme.Btn(expanded ? "Recolher" : "Mostrar", "GhostButton");
            toggle.FontSize = 11;
            toggle.Padding = new Thickness(9, 3, 9, 3);
            toggle.Margin = new Thickness(10, 0, 0, 0);
            toggle.Click += (_, _) =>
            {
                _universeToggled = true;
                _universeExpanded = !expanded;
                FillUniverseSection();
            };
            right.Children.Add(toggle);
            Grid.SetColumn(right, 1);
            head.Children.Add(right);
            stack.Children.Add(head);

            if (expanded)
            {
                if (!string.IsNullOrEmpty(_discovery.AnchorRelation) && _discovery.AnchorRelation != Relations.Main)
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = "Esta obra: " + Relations.Label(_discovery.AnchorRelation).ToLowerInvariant(),
                        FontSize = 11,
                        Foreground = Theme.Muted,
                        Margin = new Thickness(15, -4, 15, 7),
                    });
                }

                for (var i = 0; i < _discovery.Links.Count; i++)
                {
                    if (i > 0)
                    {
                        stack.Children.Add(new Border
                        {
                            Height = 1,
                            Background = Theme.Line,
                            Opacity = 0.6,
                            Margin = new Thickness(15, 0, 15, 0),
                            IsHitTestVisible = false,
                        });
                    }
                    stack.Children.Add(BuildSiblingRow(_discovery.Links[i]));
                }

                if (_universeJoined != null)
                {
                    var open = Theme.Btn("Ver universo: " + _universeJoined.Name, "SoftButton");
                    open.HorizontalAlignment = HorizontalAlignment.Left;
                    open.Margin = new Thickness(0);
                    open.Click += (_, _) => _host.ShowCollection(_universeJoined.Id);

                    stack.Children.Add(new Border
                    {
                        BorderBrush = Theme.Line,
                        BorderThickness = new Thickness(0, 1, 0, 0),
                        Padding = new Thickness(13, 9, 13, 9),
                        Child = open,
                    });
                }
            }

            _universeHost.Children.Add(card);
        }

        /// <summary>
        /// Estado da verificacao quando nao ha cartao: procurando, sem irmas ou
        /// sem rede. Diz em quais fontes o app olhou, para "nada" nao parecer
        /// "nao implementado".
        /// </summary>
        private FrameworkElement BuildUniverseStatus()
        {
            var failed = _discovery != null && _discovery.Failed;
            var idle = _discovery == null && !_universeSearching;
            var loading = _universeSearching;

            var card = new Border
            {
                Background = Theme.Panel,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(15, 12, 15, 12),
            };
            Ui.RoundClip(card, 14);

            var stack = new StackPanel();

            var head = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            head.Children.Add(Ui.AccentBar(14, 3));
            head.Children.Add(new TextBlock
            {
                Text = "MESMO UNIVERSO",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Accent2,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
            });
            stack.Children.Add(head);

            var message = idle
                ? "Procure outras obras desta franquia nas fontes e na MangaDex. A busca só roda quando você pede."
                : loading
                    ? "Procurando outras obras desta franquia…"
                    : failed
                        ? "Não foi possível verificar a franquia agora."
                        : "Nenhuma outra obra desta franquia nas fontes consultadas.";
            stack.Children.Add(new TextBlock
            {
                Text = message,
                FontSize = 12.5,
                Foreground = loading ? Theme.Muted : Theme.Text,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 7, 0, 0),
            });

            if (!loading && !failed && !idle && _discovery.Checked.Count > 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "Consultado: " + string.Join(" · ", _discovery.Checked),
                    FontSize = 11,
                    Foreground = Theme.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 3, 0, 0),
                });
            }

            if (idle)
            {
                var search = Theme.Btn("Procurar outras obras", "PrimaryButton");
                search.HorizontalAlignment = HorizontalAlignment.Left;
                search.Margin = new Thickness(0, 9, 0, 0);
                search.Click += (_, _) =>
                    _ = DiscoverUniverseAsync(_adultMode || LocalStore.Instance.Settings.Adult);
                stack.Children.Add(search);
            }
            else if (!loading)
            {
                var retry = Theme.Btn("Verificar de novo", "GhostButton");
                retry.HorizontalAlignment = HorizontalAlignment.Left;
                retry.Margin = new Thickness(0, 9, 0, 0);
                retry.Click += (_, _) =>
                    _ = DiscoverUniverseAsync(_adultMode || LocalStore.Instance.Settings.Adult);
                stack.Children.Add(retry);
            }

            card.Child = stack;
            return card;
        }

        /// <summary>Uma obra do universo: capa, titulo, selo da relacao e a fonte onde abrir.</summary>
        private FrameworkElement BuildSiblingRow(UniverseLink link)
        {
            var work = link.Work;
            var row = new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(15, 8, 12, 8),
                Cursor = Cursors.Hand,
                ToolTip = string.IsNullOrWhiteSpace(link.Evidence) ? "Abrir " + work.Title : link.Evidence,
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });

            var coverBox = new Border
            {
                Width = 34,
                Height = 46,
                CornerRadius = new CornerRadius(7),
                Background = Theme.Panel3,
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Ui.RoundClip(coverBox, 7);
            coverBox.Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(work.Title) ? "?" : work.Title.Trim().Substring(0, 1).ToUpperInvariant(),
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.Display,
                Foreground = Theme.AccentSoft,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _ = LoadSiblingCoverAsync(work, coverBox);
            grid.Children.Add(coverBox);

            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 8, 0) };
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(new TextBlock
            {
                Text = work.Title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 420,
            });
            line.Children.Add(RelationChip(link.Relation));
            texts.Children.Add(line);

            var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            var source = SourceRegistry.Instance.NameOf(work.Source);
            if (!string.IsNullOrWhiteSpace(source))
                sub.Children.Add(new TextBlock { Text = source, FontSize = 10.5, Foreground = Theme.Accent2 });
            if (work.Chapters > 0)
                sub.Children.Add(new TextBlock
                {
                    Text = "   -   " + work.Chapters + " capitulos",
                    FontSize = 10.5,
                    Foreground = Theme.Muted,
                });
            if (work.Year > 0)
                sub.Children.Add(new TextBlock
                {
                    Text = "   -   " + work.Year,
                    FontSize = 10.5,
                    Foreground = Theme.Muted,
                });
            if (work.Adult)
                sub.Children.Add(new TextBlock
                {
                    Text = "   -   +18",
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.Ember,
                });
            texts.Children.Add(sub);
            Grid.SetColumn(texts, 1);
            grid.Children.Add(texts);

            var arrow = new TextBlock
            {
                Text = ">",
                FontSize = 13,
                Foreground = Theme.Muted,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            Grid.SetColumn(arrow, 3);
            grid.Children.Add(arrow);

            row.Child = grid;
            row.MouseEnter += (_, _) => row.Background = Theme.Panel2;
            row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
            row.MouseLeftButtonUp += (_, _) =>
                _host.ShowManga(work.Source, work.Id, work.Adult || _adultHint, resetStack: false);

            return row;
        }

        private static Border RelationChip(string relation)
        {
            var ink = relation == Relations.Main || relation == Relations.SpinOff ? Theme.Accent2
                : relation == Relations.Sequel || relation == Relations.Prequel ? Theme.Good
                : relation == Relations.Adaptation || relation == Relations.Alternative ? Theme.Gold
                : Theme.Muted;

            var chip = new Border
            {
                Background = Theme.Panel3,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            chip.Child = new TextBlock
            {
                Text = Relations.Label(relation),
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ink,
            };
            return chip;
        }


        private static async Task LoadSiblingCoverAsync(UniverseWork work, Border coverBox)
        {
            if (string.IsNullOrWhiteSpace(work.Cover)) return;
            try
            {
                var bmp = await ImageLoader.LoadAsync(work.Cover, 76, MangaCard.RefererFor(work.Source)).ConfigureAwait(true);
                if (bmp == null) return;
                coverBox.Child = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
            }
            catch
            {
                // capa e enfeite: sem ela a linha continua com a letra
            }
        }

        private void OpenChapter(Chapter chapter)
        {
            if (_manga == null) return;
            _host.ShowReader(_manga, _chapters, chapter);
        }

        /// <summary>Cartao compacto do universo ao qual a obra pertence.</summary>
        private Border BuildUniversePanel(Collection universe)
        {
            var box = new Border
            {
                Background = Theme.Panel2,
                BorderBrush = Theme.AccentLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand,
                ToolTip = "Abrir o universo " + universe.Name,
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var texts = new StackPanel();
            texts.Children.Add(new TextBlock
            {
                Text = "◈  UNIVERSO",
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Accent2,
            });
            texts.Children.Add(new TextBlock
            {
                Text = universe.Name,
                FontSize = 15.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0),
            });

            var info = universe.Items.Count + (universe.Items.Count == 1 ? " obra" : " obras");
            var main = universe.Items.FirstOrDefault(i =>
                string.Equals(i.Key, universe.MainKey, StringComparison.OrdinalIgnoreCase));
            if (main != null) info += " · principal: " + main.Title;
            info += " · ordem " + UniverseOrder.Label(universe.Order).ToLowerInvariant();
            texts.Children.Add(new TextBlock
            {
                Text = info,
                FontSize = 11.5,
                Foreground = Theme.Muted,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 560,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 0),
            });
            Grid.SetColumn(texts, 0);
            grid.Children.Add(texts);

            var open = Theme.Btn("Ver universo  →", "SoftButton");
            open.VerticalAlignment = VerticalAlignment.Center;
            open.Margin = new Thickness(12, 0, 0, 0);
            open.Click += (_, _) => _host.ShowCollection(universe.Id);
            Grid.SetColumn(open, 1);
            grid.Children.Add(open);

            box.Child = grid;
            box.MouseEnter += (_, _) => box.Background = Theme.Panel3;
            box.MouseLeave += (_, _) => box.Background = Theme.Panel2;
            box.MouseLeftButtonUp += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject d && Ui.FindAncestor<Button>(d) != null) return;
                _host.ShowCollection(universe.Id);
            };
            return box;
        }

        /// <summary>
        /// Menu de colecoes da obra: marca e desmarca em cada lista e permite criar
        /// uma nova sem sair da pagina.
        /// </summary>
        private void ShowCollectionMenu(Button anchor)
        {
            if (_manga == null) return;

            var menu = new ContextMenu();
            var collections = LocalStore.Instance.Collections;

            if (collections.Count == 0)
            {
                menu.Items.Add(new MenuItem { Header = "Nenhuma coleção ainda", IsEnabled = false });
            }
            else
            {
                foreach (var c in collections)
                {
                    var collection = c;
                    var item = new MenuItem
                    {
                        Header = collection.Name,
                        IsCheckable = true,
                        IsChecked = LocalStore.Instance.IsInCollection(collection.Id, _manga.Source, _manga.Id),
                    };
                    item.Click += (_, _) =>
                    {
                        var added = LocalStore.Instance.ToggleInCollection(collection.Id, _manga);
                        _host.Toast(added
                            ? "Guardada em \"" + collection.Name + "\"."
                            : "Removida de \"" + collection.Name + "\".");
                        RenderInfo();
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
                LocalStore.Instance.ToggleInCollection(created.Id, _manga);
                if (created.IsUniverse)
                    LocalStore.Instance.SetItemRelation(created.Id, _manga.Source, _manga.Id, Relations.Main);
                _host.Toast("Guardada em \"" + created.Name + "\".");
                RenderInfo();
            };
            menu.Items.Add(create);

            menu.PlacementTarget = anchor;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private static bool IsSafeWebUrl(string url, out Uri uri)
        {
            uri = null;
            return Uri.TryCreate(url, UriKind.Absolute, out uri) &&
                   (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
                   string.IsNullOrEmpty(uri.UserInfo);
        }
    }
}
