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
                    App.ResetClient();

                    var version = info != null && info.GrocyVersion != null ? info.GrocyVersion.Version : null;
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
