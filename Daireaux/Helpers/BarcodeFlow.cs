using System;
using System.Threading.Tasks;
using Daireaux.Models;
using Daireaux.Views;
using Windows.UI.Xaml.Controls;

namespace Daireaux.Helpers
{
    /// <summary>Qué hacer con un código de barras escaneado.</summary>
    public static class BarcodeFlow
    {
        /// <summary>Escanea y busca el producto. Si no existe, ofrece crearlo o asignar el código a uno existente.</summary>
        /// <param name="onProduct">Se llama con el producto encontrado o asignado (no al crear uno nuevo).</param>
        public static async Task ScanAsync(Frame frame, Func<int, Task> onProduct)
        {
            var code = await ScannerPage.ScanAsync(frame, "Escaneá el código de barras del producto", false);
            if (string.IsNullOrWhiteSpace(code)) return;
            code = code.Trim();

            ProductDetails details;
            try
            {
                details = await App.Client.GetProductByBarcodeAsync(code);
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
                return;
            }

            if (details != null && details.Product != null)
            {
                await onProduct(details.Product.Id);
                return;
            }

            await HandleUnknownAsync(frame, code, onProduct);
        }

        static async Task HandleUnknownAsync(Frame frame, string code, Func<int, Task> onProduct)
        {
            var dialog = new ContentDialog
            {
                Title = "Código desconocido",
                Content = new TextBlock
                {
                    Text = "Ningún producto tiene el código " + code + ". ¿Querés crear un producto nuevo o agregarle este código a uno que ya existe?",
                    TextWrapping = Windows.UI.Xaml.TextWrapping.Wrap
                },
                PrimaryButtonText = "Crear producto",
                SecondaryButtonText = "Asignar a uno"
            };
            var choice = await Dialogs.ShowAsync(dialog);

            if (choice == ContentDialogResult.Primary)
            {
                frame.Navigate(typeof(EntityEditPage), new EditRequest
                {
                    Definition = EntityCatalog.Products,
                    Title = "nuevo producto",
                    Saved = async id =>
                    {
                        if (id.HasValue) await App.Client.AddProductBarcodeAsync(id.Value, code);
                    }
                });
            }
            else if (choice == ContentDialogResult.Secondary)
            {
                try
                {
                    var products = await App.Client.GetProductsAsync();
                    var product = await ProductPicker.PickAsync("Asignar código " + code, products);
                    if (product == null) return;
                    await App.Client.AddProductBarcodeAsync(product.Id, code);
                    App.MasterDataDirty = true;
                    await onProduct(product.Id);
                }
                catch (Exception ex)
                {
                    await Dialogs.ShowErrorAsync(ex);
                }
            }
        }
    }
}
