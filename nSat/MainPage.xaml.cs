using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.Streaming.Adaptive;
using Windows.Storage;
using Windows.System;
using Windows.System.Display;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.Web.Http;

namespace nSat
{
    public sealed partial class MainPage : Page
    {
        private const string FavoritesFile = "ulubione.txt";

        private readonly StorageFolder folder = ApplicationData.Current.LocalFolder;
        private readonly HttpClient http = new HttpClient();
        private readonly MediaPlayer player = new MediaPlayer { AutoPlay = true };
        private readonly DisplayRequest keepAwake = new DisplayRequest();
        private readonly HashSet<string> favorites = new HashSet<string>(StringComparer.Ordinal);

        private List<Channel> all = new List<Channel>();
        private List<Channel> visible = new List<Channel>();
        private Channel current;
        private int playRequest;
        private bool fullscreen;
        private bool awake;

        public MainPage()
        {
            InitializeComponent();
            Player.SetMediaPlayer(player);

            player.MediaFailed += async (s, e) => await OnUi(() =>
            {
                Busy.IsActive = false;
                Status.Text = "Nie można odtworzyć kanału: " + e.Error;
            });
            player.PlaybackSession.PlaybackStateChanged += async (s, e) => await OnUi(() =>
            {
                var state = s.PlaybackState;
                Busy.IsActive = state == MediaPlaybackState.Opening || state == MediaPlaybackState.Buffering;
                KeepAwake(state == MediaPlaybackState.Playing);
            });

            PreviewKeyDown += Page_PreviewKeyDown;
            SystemNavigationManager.GetForCurrentView().BackRequested += (s, e) =>
            {
                if (!fullscreen) return;
                e.Handled = true;
                SetFullscreen(false);
            };
            Loaded += async (s, e) => await RestoreAsync();
        }

        private Task OnUi(Action action) =>
            Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => action()).AsTask();

        // Wygaszacz nie może się włączyć w trakcie oglądania.
        private void KeepAwake(bool on)
        {
            if (on == awake) return;
            awake = on;
            if (on) keepAwake.RequestActive();
            else keepAwake.RequestRelease();
        }

        private async Task<string> ReadOrNullAsync(string file)
        {
            var item = await folder.TryGetItemAsync(file) as StorageFile;
            return item == null ? null : await FileIO.ReadTextAsync(item);
        }

        private async Task WriteAsync(string file, string text)
        {
            var target = await folder.CreateFileAsync(file, CreationCollisionOption.ReplaceExisting);
            await FileIO.WriteTextAsync(target, text);
        }

        private async Task RestoreAsync()
        {
            try
            {
                var saved = await ReadOrNullAsync(FavoritesFile);
                if (saved != null)
                    foreach (var line in saved.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        favorites.Add(line);

                UrlBox.Text = ApplicationData.Current.LocalSettings.Values["url"] as string ?? "";
                if (UrlBox.Text.Length > 0) await LoadAsync();
                else UrlBox.Focus(FocusState.Programmatic);
            }
            catch (Exception ex)
            {
                Status.Text = "Błąd odczytu zapisanych danych: " + ex.Message;
            }
        }

        private async void Load_Click(object sender, RoutedEventArgs e) => await LoadAsync();

        private async void UrlBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter) await LoadAsync();
        }

        private async Task LoadAsync()
        {
            Uri source;
            if (!Uri.TryCreate(UrlBox.Text.Trim(), UriKind.Absolute, out source)
                || (source.Scheme != "http" && source.Scheme != "https"))
            {
                Status.Text = "Wpisz pełny adres zaczynający się od http:// lub https://";
                return;
            }

            LoadButton.IsEnabled = false;
            Status.Text = "Wczytywanie listy...";
            try
            {
                string text;
                bool offline = false;
                try
                {
                    text = await http.GetStringAsync(source);
                }
                catch (Exception)
                {
                    // Brak sieci: użyj ostatniej kopii tej samej listy.
                    var lastUrl = ApplicationData.Current.LocalSettings.Values["url"] as string;
                    text = lastUrl == source.AbsoluteUri ? await ReadOrNullAsync("lista.m3u") : null;
                    if (text == null) throw;
                    offline = true;
                }

                var channels = Playlist.Parse(text, source);
                if (channels.Count == 0)
                {
                    Status.Text = "Na tej liście nie ma żadnych kanałów.";
                    return;
                }

                foreach (var c in channels) c.IsFavorite = favorites.Contains(c.Url.AbsoluteUri);
                all = channels;
                if (!offline)
                {
                    await WriteAsync("lista.m3u", text);
                    ApplicationData.Current.LocalSettings.Values["url"] = source.AbsoluteUri;
                }
                ApplyFilter();
                Status.Text = (offline ? "Kopia offline. " : "") + "Kanałów: " + all.Count;
                ChannelList.Focus(FocusState.Programmatic);
            }
            catch (Exception ex)
            {
                Status.Text = "Nie udało się wczytać listy: " + ex.Message;
            }
            finally
            {
                LoadButton.IsEnabled = true;
            }
        }

        private void Search_Changed(object sender, TextChangedEventArgs e) => ApplyFilter();

        private void Filter_Changed(object sender, RoutedEventArgs e) => ApplyFilter();

        private void ApplyFilter()
        {
            var query = SearchBox.Text.Trim();
            bool onlyFavorites = FavoritesOnly.IsChecked == true;
            visible = all.Where(c =>
                (!onlyFavorites || c.IsFavorite) &&
                (query.Length == 0 || c.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList();
            ChannelList.ItemsSource = visible;
        }

        private async void Channel_Click(object sender, ItemClickEventArgs e)
        {
            var channel = (Channel)e.ClickedItem;
            if (channel == current) SetFullscreen(true);
            else await PlayAsync(channel);
        }

        private async Task PlayAsync(Channel channel)
        {
            int request = ++playRequest;
            current = channel;
            Busy.IsActive = true;
            Status.Text = channel.Name;
            player.Source = null;
            try
            {
                MediaSource media = null;
                if (channel.Url.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase))
                {
                    var result = await AdaptiveMediaSource.CreateFromUriAsync(channel.Url, http);
                    if (result.Status == AdaptiveMediaSourceCreationStatus.Success)
                        media = MediaSource.CreateFromAdaptiveMediaSource(result.MediaSource);
                }
                // Użytkownik mógł w międzyczasie wybrać inny kanał.
                if (request != playRequest) return;
                player.Source = media ?? MediaSource.CreateFromUri(channel.Url);
            }
            catch (Exception ex)
            {
                if (request != playRequest) return;
                Busy.IsActive = false;
                Status.Text = "Nie można odtworzyć kanału: " + ex.Message;
            }
        }

        private async Task ToggleFavoriteAsync()
        {
            var focused = FocusManager.GetFocusedElement() as ListViewItem;
            var channel = fullscreen ? current : focused?.Content as Channel ?? current;
            if (channel == null) return;

            channel.IsFavorite = !channel.IsFavorite;
            var key = channel.Url.AbsoluteUri;
            if (channel.IsFavorite) favorites.Add(key);
            else favorites.Remove(key);
            foreach (var c in all.Where(c => c.Url.AbsoluteUri == key)) c.IsFavorite = channel.IsFavorite;

            if (!fullscreen)
            {
                int index = visible.IndexOf(channel);
                ApplyFilter();
                if (visible.Count > 0)
                {
                    var next = visible[Math.Max(0, Math.Min(index, visible.Count - 1))];
                    ChannelList.ScrollIntoView(next);
                    ChannelList.UpdateLayout();
                    (ChannelList.ContainerFromItem(next) as Control)?.Focus(FocusState.Programmatic);
                }
            }
            Status.Text = (channel.IsFavorite ? "Dodano do ulubionych: " : "Usunięto z ulubionych: ") + channel.Name;

            try { await WriteAsync(FavoritesFile, string.Join("\n", favorites)); }
            catch (Exception ex) { Status.Text = "Nie zapisano ulubionych: " + ex.Message; }
        }

        private void SetFullscreen(bool on)
        {
            fullscreen = on;
            var rest = on ? Visibility.Collapsed : Visibility.Visible;
            TopBar.Visibility = ListPanel.Visibility = Status.Visibility = rest;
            Root.Margin = on ? new Thickness(0) : new Thickness(48, 27, 48, 27);
            Grid.SetColumn(PlayerPanel, on ? 0 : 1);
            Grid.SetColumnSpan(PlayerPanel, on ? 2 : 1);
            FullscreenCatcher.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            UpdateLayout();

            if (on) FullscreenCatcher.Focus(FocusState.Programmatic);
            else
            {
                if (current != null && visible.Contains(current))
                {
                    ChannelList.ScrollIntoView(current);
                    ChannelList.UpdateLayout();
                }
                var item = current == null ? null : ChannelList.ContainerFromItem(current) as Control;
                if (item != null) item.Focus(FocusState.Programmatic);
                else ChannelList.Focus(FocusState.Programmatic);
            }
        }

        private async Task ZapAsync(int step)
        {
            if (visible.Count == 0) return;
            int index = visible.IndexOf(current);
            index = index < 0 ? 0 : (index + step + visible.Count) % visible.Count;
            await PlayAsync(visible[index]);
        }

        private async void Page_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            switch (e.Key)
            {
                case VirtualKey.GamepadY:
                    e.Handled = true;
                    await ToggleFavoriteAsync();
                    break;
                case VirtualKey.GamepadX:
                    if (fullscreen) return;
                    e.Handled = true;
                    SearchBox.Focus(FocusState.Keyboard);
                    break;
                case VirtualKey.GamepadView:
                    if (fullscreen) return;
                    e.Handled = true;
                    FavoritesOnly.IsChecked = FavoritesOnly.IsChecked != true;
                    break;
                case VirtualKey.Escape:
                    if (!fullscreen) return;
                    e.Handled = true;
                    SetFullscreen(false);
                    break;
                case VirtualKey.Up:
                case VirtualKey.GamepadDPadUp:
                case VirtualKey.GamepadLeftThumbstickUp:
                case VirtualKey.GamepadRightShoulder:
                    if (!fullscreen) return;
                    e.Handled = true;
                    await ZapAsync(-1);
                    break;
                case VirtualKey.Down:
                case VirtualKey.GamepadDPadDown:
                case VirtualKey.GamepadLeftThumbstickDown:
                case VirtualKey.GamepadLeftShoulder:
                    if (!fullscreen) return;
                    e.Handled = true;
                    await ZapAsync(1);
                    break;
            }
        }
    }
}
