using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Daireaux.Helpers;
using Windows.Devices.Enumeration;
using Windows.Graphics.Display;
using Windows.Graphics.Imaging;
using Windows.Media;
using Windows.Media.Capture;
using Windows.Media.Devices;
using Windows.Media.MediaProperties;
using Windows.System.Display;
using Windows.System.Profile;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;
using ZXing;
using ZXing.Common;

namespace Daireaux.Views
{
    public class ScanRequest
    {
        public string Title { get; set; }
        public bool QrOnly { get; set; }
        public TaskCompletionSource<string> Completion { get; set; }
    }

    /// <summary>
    /// Escáner de QR y códigos de barras con la cámara. Usa MediaCapture para la
    /// vista previa y ZXing.Net (que tiene build para UWP sin dependencias) para
    /// decodificar los cuadros. Funciona en Windows 10 Mobile.
    /// </summary>
    public sealed partial class ScannerPage : Page
    {
        ScanRequest _request;
        MediaCapture _capture;
        CancellationTokenSource _cts;
        DisplayRequest _displayRequest;
        DisplayOrientations _previousOrientation;
        bool _finished;
        string _result;

        public ScannerPage()
        {
            InitializeComponent();
        }

        /// <summary>Abre el escáner y devuelve el texto leído, o null si se canceló.</summary>
        public static Task<string> ScanAsync(Frame frame, string title, bool qrOnly)
        {
            var request = new ScanRequest
            {
                Title = title,
                QrOnly = qrOnly,
                Completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously)
            };
            frame.Navigate(typeof(ScannerPage), request);
            return request.Completion.Task;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _request = e.Parameter as ScanRequest;
            TitleText.Text = _request != null ? _request.Title : "Escaneá un código";

            _previousOrientation = DisplayInformation.AutoRotationPreferences;
            if (IsPhone) DisplayInformation.AutoRotationPreferences = DisplayOrientations.Portrait;

            try
            {
                _displayRequest = new DisplayRequest();
                _displayRequest.RequestActive();
            }
            catch (Exception) { _displayRequest = null; }

            _cts = new CancellationTokenSource();
            var ignored = RunAsync(_cts.Token);
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            if (_cts != null) _cts.Cancel();
            DisplayInformation.AutoRotationPreferences = _previousOrientation;
            if (_displayRequest != null)
            {
                try { _displayRequest.RequestRelease(); } catch (Exception) { }
                _displayRequest = null;
            }
            // Primero se vuelve a la página anterior y recién después se entrega el resultado,
            // así quien llamó puede navegar a otra página sin pisarse con este GoBack.
            Complete(_result);
        }

        static bool IsPhone
        {
            get { return AnalyticsInfo.VersionInfo.DeviceFamily == "Windows.Mobile"; }
        }

        void Complete(string result)
        {
            if (_request != null && _request.Completion != null)
                _request.Completion.TrySetResult(result);
        }

        void Finish(string result)
        {
            if (_finished) return;
            _finished = true;
            _result = result;
            if (Frame.CanGoBack) Frame.GoBack();
            else Complete(result);
        }

        BarcodeReaderGeneric CreateReader()
        {
            var formats = _request != null && _request.QrOnly
                ? new List<BarcodeFormat> { BarcodeFormat.QR_CODE }
                : new List<BarcodeFormat>
                {
                    BarcodeFormat.EAN_13, BarcodeFormat.EAN_8, BarcodeFormat.UPC_A, BarcodeFormat.UPC_E,
                    BarcodeFormat.CODE_128, BarcodeFormat.CODE_39, BarcodeFormat.CODE_93, BarcodeFormat.ITF,
                    BarcodeFormat.CODABAR, BarcodeFormat.QR_CODE, BarcodeFormat.DATA_MATRIX
                };
            return new BarcodeReaderGeneric
            {
                AutoRotate = true,
                Options = new DecodingOptions { TryHarder = true, PossibleFormats = formats }
            };
        }

        async Task RunAsync(CancellationToken token)
        {
            try
            {
                if (!await StartCameraAsync()) return;

                var reader = CreateReader();
                var props = _capture.VideoDeviceController.GetMediaStreamProperties(MediaStreamType.VideoPreview) as VideoEncodingProperties;
                if (props == null || props.Width == 0) return;
                int width = (int)props.Width, height = (int)props.Height;
                var pixels = new byte[width * height * 4];

                while (!token.IsCancellationRequested)
                {
                    string text = null;
                    using (var frame = new VideoFrame(BitmapPixelFormat.Bgra8, width, height))
                    {
                        try
                        {
                            await _capture.GetPreviewFrameAsync(frame);
                        }
                        catch (Exception)
                        {
                            await Task.Delay(300);
                            continue;
                        }
                        var bitmap = frame.SoftwareBitmap;
                        if (bitmap == null) continue;
                        bitmap.CopyToBuffer(pixels.AsBuffer());

                        text = await Task.Run(() =>
                        {
                            var source = new RGBLuminanceSource(pixels, width, height, RGBLuminanceSource.BitmapFormat.BGRA32);
                            var result = reader.Decode(source);
                            return result != null ? result.Text : null;
                        });
                    }

                    if (!string.IsNullOrEmpty(text) && !token.IsCancellationRequested)
                    {
                        Finish(text);
                        break;
                    }
                    await Task.Delay(150);
                }
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested) StatusText.Text = "Error de la cámara: " + ex.Message;
            }
            finally
            {
                await StopCameraAsync();
            }
        }

        async Task<bool> StartCameraAsync()
        {
            var devices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
            var device = devices.FirstOrDefault(d => d.EnclosureLocation != null && d.EnclosureLocation.Panel == Windows.Devices.Enumeration.Panel.Back)
                         ?? devices.FirstOrDefault();
            if (device == null)
            {
                StatusText.Text = "No se encontró ninguna cámara. Podés escribir el código con el botón de abajo.";
                return false;
            }

            _capture = new MediaCapture();
            try
            {
                await _capture.InitializeAsync(new MediaCaptureInitializationSettings
                {
                    VideoDeviceId = device.Id,
                    StreamingCaptureMode = StreamingCaptureMode.Video
                });
            }
            catch (UnauthorizedAccessException)
            {
                StatusText.Text = "La app no tiene permiso para usar la cámara. Activalo en Configuración › Privacidad › Cámara.";
                _capture.Dispose();
                _capture = null;
                return false;
            }

            await ChoosePreviewResolutionAsync();

            Preview.Source = _capture;
            if (IsPhone) _capture.SetPreviewRotation(VideoRotation.Clockwise90Degrees);
            await _capture.StartPreviewAsync();

            await ConfigureFocusAsync();

            var torch = _capture.VideoDeviceController.TorchControl;
            TorchButton.Visibility = torch.Supported ? Visibility.Visible : Visibility.Collapsed;
            return true;
        }

        /// <summary>Elige una resolución de vista previa de hasta 1280 px para que decodificar sea rápido.</summary>
        async Task ChoosePreviewResolutionAsync()
        {
            try
            {
                var controller = _capture.VideoDeviceController;
                var best = controller.GetAvailableMediaStreamProperties(MediaStreamType.VideoPreview)
                    .OfType<VideoEncodingProperties>()
                    .Where(p => p.Width <= 1280 && p.Width >= 480)
                    .OrderByDescending(p => p.Width * p.Height)
                    .FirstOrDefault();
                if (best != null) await controller.SetMediaStreamPropertiesAsync(MediaStreamType.VideoPreview, best);
            }
            catch (Exception) { }
        }

        async Task ConfigureFocusAsync()
        {
            try
            {
                var focus = _capture.VideoDeviceController.FocusControl;
                if (!focus.Supported) return;
                if (focus.SupportedFocusModes.Contains(FocusMode.Continuous))
                {
                    focus.Configure(new FocusSettings { Mode = FocusMode.Continuous, AutoFocusRange = AutoFocusRange.FullRange });
                }
                else if (focus.SupportedFocusModes.Contains(FocusMode.Auto))
                {
                    focus.Configure(new FocusSettings { Mode = FocusMode.Auto, AutoFocusRange = AutoFocusRange.FullRange });
                }
                await focus.FocusAsync();
            }
            catch (Exception) { }
        }

        async Task StopCameraAsync()
        {
            var capture = _capture;
            _capture = null;
            if (capture == null) return;
            try
            {
                if (capture.VideoDeviceController.TorchControl.Supported)
                    capture.VideoDeviceController.TorchControl.Enabled = false;
            }
            catch (Exception) { }
            try { await capture.StopPreviewAsync(); } catch (Exception) { }
            try { Preview.Source = null; } catch (Exception) { }
            capture.Dispose();
        }

        async void OnPreviewTapped(object sender, TappedRoutedEventArgs e)
        {
            try
            {
                if (_capture != null && _capture.VideoDeviceController.FocusControl.Supported)
                    await _capture.VideoDeviceController.FocusControl.FocusAsync();
            }
            catch (Exception) { }
        }

        void OnTorchClick(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_capture != null)
                    _capture.VideoDeviceController.TorchControl.Enabled = TorchButton.IsChecked == true;
            }
            catch (Exception) { }
        }

        async void OnManualClick(object sender, RoutedEventArgs e)
        {
            var box = new TextBox { Header = "Código", IsSpellCheckEnabled = false };
            var dialog = new ContentDialog
            {
                Title = "Escribir código",
                Content = box,
                PrimaryButtonText = "Aceptar",
                SecondaryButtonText = "Cancelar"
            };
            if (await Dialogs.ShowAsync(dialog) != ContentDialogResult.Primary) return;
            var text = box.Text.Trim();
            if (text.Length > 0) Finish(text);
        }
    }
}
