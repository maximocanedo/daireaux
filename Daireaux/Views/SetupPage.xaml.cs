using System;
using Daireaux.Helpers;
using Daireaux.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Daireaux.Views
{
    public sealed partial class SetupPage : Page
    {
        public SetupPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            // Al volver del escáner se conservan los datos que se cargaron.
            if (e.NavigationMode == NavigationMode.Back) return;
            UrlBox.Text = SettingsService.ServerUrl ?? string.Empty;
            ApiKeyBox.Password = SettingsService.ApiKey ?? string.Empty;
            IgnoreCertBox.IsChecked = SettingsService.IgnoreCertificateErrors;
            LogoutButton.Visibility = SettingsService.IsConfigured ? Visibility.Visible : Visibility.Collapsed;
        }

        async void OnConnectClick(object sender, RoutedEventArgs e)
        {
            var url = UrlBox.Text.Trim();
            var key = ApiKeyBox.Password.Trim();
            var ignoreCert = IgnoreCertBox.IsChecked == true;

            if (url.Length == 0 || key.Length == 0)
            {
                StatusText.Text = "Completá la dirección y la API key.";
                return;
            }

            SetBusy(true);
            StatusText.Text = "Conectando…";
            try
            {
                using (var client = new GrocyClient(url, key, ignoreCert))
                {
                    var info = await client.GetSystemInfoAsync();
                    // /system/info no exige permisos especiales, así que se prueba también
                    // un endpoint autenticado para validar la API key.
                    await client.GetQuantityUnitsAsync();

                    SettingsService.ServerUrl = url;
                    SettingsService.ApiKey = key;
                    SettingsService.IgnoreCertificateErrors = ignoreCert;
                    var version = info != null && info.GrocyVersion != null ? info.GrocyVersion.Version : null;
                    SettingsService.GrocyVersion = version;
                    App.ResetClient();
                    App.MasterDataDirty = true;

                    StatusText.Text = version != null ? "Conectado a Grocy " + version + "." : "Conectado.";
                }

                Frame.Navigate(typeof(MainPage));
                Frame.BackStack.Clear();
            }
            catch (Exception ex)
            {
                StatusText.Text = ex.Message;
            }
            finally
            {
                SetBusy(false);
            }
        }

        async void OnScanQrClick(object sender, RoutedEventArgs e)
        {
            var text = await ScannerPage.ScanAsync(Frame, "Escaneá el QR de la API key de Grocy", true);
            if (string.IsNullOrWhiteSpace(text)) return;

            string url, key;
            ParseApiKeyQr(text, out url, out key);
            if (!string.IsNullOrEmpty(url)) UrlBox.Text = url;
            if (!string.IsNullOrEmpty(key)) ApiKeyBox.Password = key;
            StatusText.Text = string.IsNullOrEmpty(url)
                ? "Se leyó la API key. Completá la dirección y tocá Conectar."
                : "Se leyeron la dirección y la API key. Tocá Conectar.";
        }

        /// <summary>
        /// El QR de Grocy tiene el formato "https://servidor/api|APIKEY". También se acepta
        /// una URL con ?GROCY-API-KEY=... o la clave sola.
        /// </summary>
        public static void ParseApiKeyQr(string text, out string url, out string key)
        {
            url = null;
            key = null;
            text = text.Trim();

            var pipe = text.IndexOf('|');
            if (pipe >= 0)
            {
                url = text.Substring(0, pipe).Trim();
                key = text.Substring(pipe + 1).Trim();
            }
            else
            {
                var marker = "GROCY-API-KEY=";
                var idx = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    key = Uri.UnescapeDataString(text.Substring(idx + marker.Length).Split('&')[0]);
                    url = text.Substring(0, idx).TrimEnd('?', '&');
                }
                else if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    url = text;
                }
                else
                {
                    key = text;
                }
            }

            if (!string.IsNullOrEmpty(url))
            {
                url = url.TrimEnd('/');
                if (url.EndsWith("/api", StringComparison.OrdinalIgnoreCase)) url = url.Substring(0, url.Length - 4);
            }
        }

        async void OnLogoutClick(object sender, RoutedEventArgs e)
        {
            var ok = await Dialogs.ConfirmAsync("Olvidar servidor", "Se borrarán la dirección y la API key guardadas en este teléfono.", "Olvidar");
            if (!ok) return;
            SettingsService.Clear();
            App.ResetClient();
            UrlBox.Text = string.Empty;
            ApiKeyBox.Password = string.Empty;
            IgnoreCertBox.IsChecked = false;
            LogoutButton.Visibility = Visibility.Collapsed;
            Frame.BackStack.Clear();
            StatusText.Text = string.Empty;
        }

        void SetBusy(bool busy)
        {
            Progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            ConnectButton.IsEnabled = !busy;
            UrlBox.IsEnabled = !busy;
            ApiKeyBox.IsEnabled = !busy;
        }
    }
}
