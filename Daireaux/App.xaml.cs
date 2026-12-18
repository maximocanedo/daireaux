using System;
using Daireaux.Services;
using Daireaux.Views;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Daireaux
{
    sealed partial class App : Application
    {
        static GrocyClient _client;

        /// <summary>Cliente compartido, creado a partir de la configuración guardada.</summary>
        public static GrocyClient Client
        {
            get
            {
                if (_client == null && SettingsService.IsConfigured)
                    _client = SettingsService.CreateClient();
                return _client;
            }
        }

        /// <summary>
        /// Se marca cuando se crea, edita o borra algo desde los formularios, para que
        /// la pantalla principal recargue productos, unidades y ubicaciones.
        /// </summary>
        public static bool MasterDataDirty { get; set; }

        public static void ResetClient()
        {
            if (_client != null) _client.Dispose();
            _client = null;
        }

        public App()
        {
            InitializeComponent();
            Suspending += OnSuspending;
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            var rootFrame = Window.Current.Content as Frame;

            if (rootFrame == null)
            {
                rootFrame = new Frame();
                rootFrame.NavigationFailed += OnNavigationFailed;
                rootFrame.Navigated += OnNavigated;
                Window.Current.Content = rootFrame;

                SystemNavigationManager.GetForCurrentView().BackRequested += OnBackRequested;
            }

            if (e.PrelaunchActivated == false)
            {
                if (rootFrame.Content == null)
                {
                    if (SettingsService.IsConfigured)
                        rootFrame.Navigate(typeof(MainPage), e.Arguments);
                    else
                        rootFrame.Navigate(typeof(SetupPage), e.Arguments);
                }
                Window.Current.Activate();
            }
        }

        void OnNavigated(object sender, NavigationEventArgs e)
        {
            // En PC muestra la flecha de "atrás" en la barra de título; en el teléfono
            // se usa el botón físico/virtual de atrás.
            var frame = (Frame)sender;
            SystemNavigationManager.GetForCurrentView().AppViewBackButtonVisibility =
                frame.CanGoBack ? AppViewBackButtonVisibility.Visible : AppViewBackButtonVisibility.Collapsed;
        }

        void OnBackRequested(object sender, BackRequestedEventArgs e)
        {
            var frame = Window.Current.Content as Frame;
            if (frame != null && frame.CanGoBack && !e.Handled)
            {
                e.Handled = true;
                frame.GoBack();
            }
        }

        void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            throw new Exception("No se pudo cargar la página " + e.SourcePageType.FullName);
        }

        void OnSuspending(object sender, SuspendingEventArgs e)
        {
            var deferral = e.SuspendingOperation.GetDeferral();
            deferral.Complete();
        }
    }
}
