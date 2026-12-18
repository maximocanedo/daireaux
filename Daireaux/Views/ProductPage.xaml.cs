using System;
using System.Threading.Tasks;
using Daireaux.Helpers;
using Daireaux.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Daireaux.Views
{
    public sealed partial class ProductPage : Page
    {
        int _productId;
        ProductDetails _details;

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
                _details = await App.Client.GetProductDetailsAsync(_productId);
                Render();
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
                await Dialogs.ShowMessageAsync("Lista de compras", ProductName + " se agregó a la lista de compras.");
        }

        async void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }
    }
}
