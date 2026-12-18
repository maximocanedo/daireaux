using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Daireaux.Helpers;
using Daireaux.Models;
using Newtonsoft.Json.Linq;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace Daireaux.Views
{
    public sealed partial class ProductPage : Page
    {
        int _productId;
        ProductDetails _details;
        Dictionary<int, string> _locationNames = new Dictionary<int, string>();

        public ProductPage()
        {
            InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _productId = e.Parameter is int ? (int)e.Parameter : 0;
            await LoadAsync();
        }

        async Task LoadAsync()
        {
            if (App.Client == null) return;
            Progress.Visibility = Visibility.Visible;
            ErrorText.Visibility = Visibility.Collapsed;
            try
            {
                var detailsTask = App.Client.GetProductDetailsAsync(_productId);
                var entriesTask = App.Client.GetStockEntriesAsync(_productId);
                var barcodesTask = App.Client.GetProductBarcodesAsync(_productId);
                var locationsTask = App.Client.GetLocationsAsync();
                await Task.WhenAll(detailsTask, entriesTask, barcodesTask, locationsTask);

                _details = detailsTask.Result;
                _locationNames = (locationsTask.Result ?? new List<Location>()).ToDictionary(l => l.Id, l => l.Name);
                Render();
                RenderEntries(entriesTask.Result ?? new List<JObject>());
                RenderBarcodes(barcodesTask.Result ?? new List<JObject>());
                AppBar.IsEnabled = _details != null && _details.Product != null;
            }
            catch (Exception ex)
            {
                ErrorText.Text = "No se pudo cargar el producto: " + ex.Message;
                ErrorText.Visibility = Visibility.Visible;
            }
            finally
            {
                Progress.Visibility = Visibility.Collapsed;
            }
        }

        string ProductName
        {
            get { return _details != null && _details.Product != null ? _details.Product.Name : "producto"; }
        }

        QuantityUnit Unit
        {
            get { return _details != null ? _details.QuantityUnitStock : null; }
        }

        void Render()
        {
            if (_details == null || _details.Product == null) return;
            var p = _details.Product;
            NameText.Text = p.Name;

            var amount = _details.StockAmount ?? 0;
            var stock = Formatting.Amount(amount);
            if (Unit != null) stock += " " + Unit.For(amount);
            stock += " en stock";
            var opened = _details.StockAmountOpened ?? 0;
            if (opened > 0) stock += " (" + Formatting.Amount(opened) + " abierto" + (opened == 1 ? ")" : "s)");
            StockText.Text = stock;

            var due = Formatting.DueText(_details.NextDueDate);
            DueText.Text = string.IsNullOrEmpty(due) ? string.Empty : "Próximo vencimiento: " + due;
            DueText.Foreground = (Windows.UI.Xaml.Media.Brush)new Converters.DueStateToBrushConverter()
                .Convert(Formatting.GetDueState(_details.NextDueDate), null, null, null);

            DetailsGrid.Children.Clear();
            DetailsGrid.RowDefinitions.Clear();
            AddRow("Ubicación", _details.Location != null ? _details.Location.Name : "—");
            if (p.MinStockAmount > 0) AddRow("Stock mínimo", Formatting.Amount(p.MinStockAmount));
            AddRow("Última compra", Formatting.ShortDate(_details.LastPurchased));
            AddRow("Último uso", Formatting.ShortDate(_details.LastUsed));
            AddRow("Último precio", Formatting.Money(_details.LastPrice));
            AddRow("Precio promedio", Formatting.Money(_details.AveragePrice));
            if (_details.AverageShelfLifeDays.HasValue && _details.AverageShelfLifeDays.Value > 0)
                AddRow("Duración promedio", Math.Round(_details.AverageShelfLifeDays.Value) + " días");
            if (_details.SpoilRatePercent.HasValue)
                AddRow("Se echa a perder", Math.Round(_details.SpoilRatePercent.Value) + " %");

            var description = Formatting.StripHtml(p.Description);
            DescriptionText.Text = description;
            DescriptionText.Visibility = description.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void AddRow(string label, string value)
        {
            if (string.IsNullOrEmpty(value)) value = "—";
            var row = DetailsGrid.RowDefinitions.Count;
            DetailsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var labelBlock = new TextBlock
            {
                Text = label,
                Margin = new Thickness(0, 4, 16, 4),
                Style = (Style)Application.Current.Resources["BodyTextBlockStyle"],
                Foreground = (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["SystemControlForegroundBaseMediumBrush"]
            };
            var valueBlock = new TextBlock
            {
                Text = value,
                Margin = new Thickness(0, 4, 0, 4),
                TextWrapping = TextWrapping.Wrap,
                Style = (Style)Application.Current.Resources["BodyTextBlockStyle"]
            };
            Grid.SetRow(labelBlock, row);
            Grid.SetRow(valueBlock, row);
            Grid.SetColumn(valueBlock, 1);
            DetailsGrid.Children.Add(labelBlock);
            DetailsGrid.Children.Add(valueBlock);
        }

        // ================================================================== Entradas de stock

        void RenderEntries(List<JObject> entries)
        {
            var rows = entries
                .OrderBy(o => Formatting.ParseDate((string)o["best_before_date"]) ?? DateTime.MaxValue)
                .Select(o =>
                {
                    double amount;
                    Formatting.TryParseAmount((string)o["amount"], out amount);
                    var title = Formatting.Amount(amount);
                    if (Unit != null) title += " " + Unit.For(amount);
                    if (EntityEditPage.ParseBool(o["open"])) title += " · abierto";

                    var parts = new List<string>();
                    var due = Formatting.DueText((string)o["best_before_date"]);
                    if (due.Length > 0) parts.Add("Vence: " + due);
                    var locId = EntityEditPage.Int(o["location_id"]);
                    string loc;
                    if (locId.HasValue && _locationNames.TryGetValue(locId.Value, out loc)) parts.Add(loc);
                    var purchased = Formatting.ShortDate((string)o["purchased_date"]);
                    if (purchased.Length > 0) parts.Add("Comprado: " + purchased);
                    double price;
                    if (Formatting.TryParseAmount((string)o["price"], out price) && price > 0) parts.Add("$" + Formatting.Money(price));
                    var note = (string)o["note"];
                    if (!string.IsNullOrWhiteSpace(note)) parts.Add(note);

                    return new EntityRow { Id = EntityEditPage.Int(o["id"]) ?? 0, Title = title, Subtitle = string.Join(" · ", parts), Data = o };
                })
                .ToList();
            EntriesList.ItemsSource = rows;
            EntriesEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void EditEntry(EntityRow row)
        {
            var initial = (JObject)row.Data.DeepClone();
            Frame.Navigate(typeof(EntityEditPage), new EditRequest
            {
                Definition = EntityCatalog.StockEntries,
                Initial = initial,
                AllowDelete = false,
                Title = ProductName,
                SaveOverride = async data =>
                {
                    // Sin fecha = no vence (así lo representa Grocy).
                    if (data["best_before_date"] == null || data["best_before_date"].Type == JTokenType.Null)
                        data["best_before_date"] = "2999-12-31";
                    // Grocy no acepta null en estos campos del PUT: se omiten.
                    foreach (var key in new[] { "price", "shopping_location_id", "purchased_date", "note" })
                    {
                        if (data[key] != null && data[key].Type == JTokenType.Null) data.Remove(key);
                    }
                    await App.Client.UpdateStockEntryAsync(row.Id, data);
                }
            });
        }

        void OnEntryTapped(object sender, TappedRoutedEventArgs e)
        {
            var row = (sender as FrameworkElement)?.DataContext as EntityRow;
            if (row != null) EditEntry(row);
        }

        void OnEntryRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var row = element?.DataContext as EntityRow;
            if (row == null) return;
            e.Handled = true;

            var menu = new MenuFlyout();
            var edit = new MenuFlyoutItem { Text = "editar" };
            edit.Click += (s, a) => EditEntry(row);
            var consume = new MenuFlyoutItem { Text = "consumir esta entrada completa" };
            consume.Click += async (s, a) => await ConsumeEntryAsync(row, false);
            var spoiled = new MenuFlyoutItem { Text = "tirar (se echó a perder)" };
            spoiled.Click += async (s, a) => await ConsumeEntryAsync(row, true);
            menu.Items.Add(edit);
            menu.Items.Add(consume);
            menu.Items.Add(spoiled);
            menu.ShowAt(element);
        }

        async Task ConsumeEntryAsync(EntityRow row, bool spoiled)
        {
            double amount;
            Formatting.TryParseAmount((string)row.Data["amount"], out amount);
            var stockId = (string)row.Data["stock_id"];
            if (string.IsNullOrEmpty(stockId) || amount <= 0) return;

            var question = (spoiled ? "¿Tirar " : "¿Consumir ") + row.Title + "?";
            if (!await Dialogs.ConfirmAsync(ProductName, question, spoiled ? "Tirar" : "Consumir")) return;
            try
            {
                await App.Client.ConsumeStockEntryAsync(_productId, stockId, amount, spoiled);
                await LoadAsync();
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
            }
        }

        // ================================================================== Códigos de barras

        void RenderBarcodes(List<JObject> barcodes)
        {
            var rows = barcodes.Select(o =>
            {
                var parts = new List<string>();
                double amount;
                if (Formatting.TryParseAmount((string)o["amount"], out amount) && amount > 0) parts.Add("Cantidad: " + Formatting.Amount(amount));
                var note = (string)o["note"];
                if (!string.IsNullOrWhiteSpace(note)) parts.Add(note);
                return new EntityRow { Id = EntityEditPage.Int(o["id"]) ?? 0, Title = (string)o["barcode"], Subtitle = string.Join(" · ", parts), Data = o };
            }).ToList();
            BarcodesList.ItemsSource = rows;
            BarcodesEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void OnBarcodeTapped(object sender, TappedRoutedEventArgs e)
        {
            var row = (sender as FrameworkElement)?.DataContext as EntityRow;
            if (row != null)
                Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = EntityCatalog.ProductBarcodes, Id = row.Id });
        }

        void OnBarcodeRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var row = element?.DataContext as EntityRow;
            if (row == null) return;
            e.Handled = true;

            var menu = new MenuFlyout();
            var edit = new MenuFlyoutItem { Text = "editar" };
            edit.Click += (s, a) => Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = EntityCatalog.ProductBarcodes, Id = row.Id });
            var delete = new MenuFlyoutItem { Text = "eliminar" };
            delete.Click += async (s, a) =>
            {
                if (!await Dialogs.ConfirmAsync("Eliminar código", "¿Quitar el código " + row.Title + " de este producto?", "Eliminar")) return;
                try
                {
                    await App.Client.DeleteObjectAsync("product_barcodes", row.Id);
                    await LoadAsync();
                }
                catch (Exception ex)
                {
                    await Dialogs.ShowErrorAsync(ex);
                }
            };
            menu.Items.Add(edit);
            menu.Items.Add(delete);
            menu.ShowAt(element);
        }

        async Task AddBarcodeAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return;
            code = code.Trim();
            try
            {
                var existing = await App.Client.GetProductByBarcodeAsync(code);
                if (existing != null && existing.Product != null)
                {
                    await Dialogs.ShowMessageAsync("Código en uso", "El código " + code + " ya pertenece a " + existing.Product.Name + ".");
                    return;
                }
                await App.Client.AddProductBarcodeAsync(_productId, code);
                await LoadAsync();
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
            }
        }

        async void OnScanBarcodeClick(object sender, RoutedEventArgs e)
        {
            var code = await ScannerPage.ScanAsync(Frame, "Escaneá el código de " + ProductName, false);
            await AddBarcodeAsync(code);
        }

        async void OnTypeBarcodeClick(object sender, RoutedEventArgs e)
        {
            var box = new TextBox { Header = "Código de barras", IsSpellCheckEnabled = false };
            var dialog = new ContentDialog
            {
                Title = "Agregar código a " + ProductName,
                Content = box,
                PrimaryButtonText = "Agregar",
                SecondaryButtonText = "Cancelar"
            };
            if (await Dialogs.ShowAsync(dialog) != ContentDialogResult.Primary) return;
            await AddBarcodeAsync(box.Text);
        }

        // ================================================================== Producto

        void OnEditProductClick(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = EntityCatalog.Products, Id = _productId, AllowDelete = false });
        }

        async void OnDeleteProductClick(object sender, RoutedEventArgs e)
        {
            if (!await Dialogs.ConfirmAsync("Eliminar producto", "¿Eliminar " + ProductName + "? Esto no se puede deshacer.", "Eliminar")) return;
            try
            {
                await App.Client.DeleteObjectAsync("products", _productId);
                App.MasterDataDirty = true;
                if (Frame.CanGoBack) Frame.GoBack();
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
            }
        }

        async void OnConsumeClick(object sender, RoutedEventArgs e)
        {
            if (await StockActions.ConsumeAsync(App.Client, _productId, ProductName, Unit)) await LoadAsync();
        }

        async void OnOpenClick(object sender, RoutedEventArgs e)
        {
            if (await StockActions.OpenAsync(App.Client, _productId, ProductName, Unit)) await LoadAsync();
        }

        async void OnPurchaseClick(object sender, RoutedEventArgs e)
        {
            var days = _details != null && _details.Product != null ? _details.Product.DefaultBestBeforeDays : 0;
            if (await StockActions.PurchaseAsync(App.Client, _productId, ProductName, days, Unit)) await LoadAsync();
        }

        async void OnAddToListClick(object sender, RoutedEventArgs e)
        {
            if (await StockActions.AddToShoppingListAsync(App.Client, _productId, ProductName, Unit, 1))
            {
                App.MasterDataDirty = true;
                await Dialogs.ShowMessageAsync("Lista de compras", ProductName + " se agregó a la lista de compras.");
            }
        }

        async void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }
    }
}
