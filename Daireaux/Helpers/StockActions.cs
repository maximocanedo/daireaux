using System;
using System.Threading.Tasks;
using Daireaux.Models;
using Daireaux.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Daireaux.Helpers
{
    /// <summary>
    /// Acciones de stock compartidas entre la lista principal y el detalle de producto.
    /// Cada método muestra un diálogo, llama a la API y devuelve true si se hizo un cambio.
    /// </summary>
    public static class StockActions
    {
        static string AmountHeader(QuantityUnit unit)
        {
            if (unit == null) return "Cantidad";
            var name = !string.IsNullOrWhiteSpace(unit.NamePlural) ? unit.NamePlural : unit.Name;
            return "Cantidad (" + name + ")";
        }

        static async Task<bool> ReadAmountAsync(TextBox box, Action<double> onValid)
        {
            double amount;
            if (!Formatting.TryParseAmount(box.Text, out amount) || amount <= 0)
            {
                await Dialogs.ShowMessageAsync("Cantidad inválida", "Ingresá un número mayor que cero.");
                return false;
            }
            onValid(amount);
            return true;
        }

        public static async Task<bool> ConsumeAsync(GrocyClient client, int productId, string productName, QuantityUnit unit)
        {
            var amountBox = Dialogs.CreateAmountBox(AmountHeader(unit), 1);
            var spoiledBox = new CheckBox { Content = "Se echó a perder", Margin = new Thickness(0, 12, 0, 0) };
            var panel = new StackPanel();
            panel.Children.Add(amountBox);
            panel.Children.Add(spoiledBox);

            var dialog = new ContentDialog
            {
                Title = "Consumir " + productName,
                Content = panel,
                PrimaryButtonText = "Consumir",
                SecondaryButtonText = "Cancelar"
            };
            if (await Dialogs.ShowAsync(dialog) != ContentDialogResult.Primary) return false;

            double amount = 0;
            if (!await ReadAmountAsync(amountBox, a => amount = a)) return false;

            try
            {
                await client.ConsumeStockAsync(productId, amount, spoiledBox.IsChecked == true);
                return true;
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
                return false;
            }
        }

        public static async Task<bool> OpenAsync(GrocyClient client, int productId, string productName, QuantityUnit unit)
        {
            var amountBox = Dialogs.CreateAmountBox(AmountHeader(unit), 1);
            var dialog = new ContentDialog
            {
                Title = "Abrir " + productName,
                Content = amountBox,
                PrimaryButtonText = "Marcar abierto",
                SecondaryButtonText = "Cancelar"
            };
            if (await Dialogs.ShowAsync(dialog) != ContentDialogResult.Primary) return false;

            double amount = 0;
            if (!await ReadAmountAsync(amountBox, a => amount = a)) return false;

            try
            {
                await client.OpenStockAsync(productId, amount);
                return true;
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
                return false;
            }
        }

        public static async Task<bool> PurchaseAsync(GrocyClient client, int productId, string productName, int defaultBestBeforeDays, QuantityUnit unit)
        {
            var amountBox = Dialogs.CreateAmountBox(AmountHeader(unit), 1);

            var datePicker = new CalendarDatePicker
            {
                Header = "Vencimiento",
                PlaceholderText = "Elegir fecha",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 12, 0, 0)
            };
            var neverBox = new CheckBox { Content = "No vence", Margin = new Thickness(0, 4, 0, 0) };
            neverBox.Checked += (s, e) => datePicker.IsEnabled = false;
            neverBox.Unchecked += (s, e) => datePicker.IsEnabled = true;

            if (defaultBestBeforeDays == -1)
                neverBox.IsChecked = true;
            else if (defaultBestBeforeDays > 0)
                datePicker.Date = DateTimeOffset.Now.Date.AddDays(defaultBestBeforeDays);

            var priceBox = Dialogs.CreateAmountBox("Precio por unidad (opcional)", 0);
            priceBox.Text = string.Empty;
            priceBox.Margin = new Thickness(0, 12, 0, 0);

            var panel = new StackPanel();
            panel.Children.Add(amountBox);
            panel.Children.Add(datePicker);
            panel.Children.Add(neverBox);
            panel.Children.Add(priceBox);

            var dialog = new ContentDialog
            {
                Title = "Comprar " + productName,
                Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                PrimaryButtonText = "Agregar al stock",
                SecondaryButtonText = "Cancelar"
            };
            if (await Dialogs.ShowAsync(dialog) != ContentDialogResult.Primary) return false;

            double amount = 0;
            if (!await ReadAmountAsync(amountBox, a => amount = a)) return false;

            string bestBefore = null;
            if (neverBox.IsChecked == true) bestBefore = "2999-12-31";
            else if (datePicker.Date.HasValue) bestBefore = Formatting.ToApiDate(datePicker.Date.Value);

            double? price = null;
            double parsedPrice;
            if (Formatting.TryParseAmount(priceBox.Text, out parsedPrice) && parsedPrice >= 0) price = parsedPrice;

            try
            {
                await client.AddStockAsync(productId, amount, bestBefore, price);
                return true;
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
                return false;
            }
        }

        public static async Task<bool> AddToShoppingListAsync(GrocyClient client, int productId, string productName, QuantityUnit unit, int listId)
        {
            var amountBox = Dialogs.CreateAmountBox(AmountHeader(unit), 1);
            var noteBox = new TextBox { Header = "Nota (opcional)", Margin = new Thickness(0, 12, 0, 0) };
            var panel = new StackPanel();
            panel.Children.Add(amountBox);
            panel.Children.Add(noteBox);

            var dialog = new ContentDialog
            {
                Title = "Agregar " + productName + " a la lista",
                Content = panel,
                PrimaryButtonText = "Agregar",
                SecondaryButtonText = "Cancelar"
            };
            if (await Dialogs.ShowAsync(dialog) != ContentDialogResult.Primary) return false;

            double amount = 0;
            if (!await ReadAmountAsync(amountBox, a => amount = a)) return false;

            try
            {
                await client.AddProductToShoppingListAsync(productId, amount, noteBox.Text, listId);
                return true;
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
                return false;
            }
        }
    }
}
