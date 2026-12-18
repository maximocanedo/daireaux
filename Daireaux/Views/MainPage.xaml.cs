using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Daireaux.Helpers;
using Daireaux.Models;
using Daireaux.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace Daireaux.Views
{
    public sealed partial class MainPage : Page
    {
        const int StockPivotIndex = 0;
        const int ShoppingPivotIndex = 1;
        const int TasksPivotIndex = 2;
        const int ChoresPivotIndex = 3;

        Dictionary<int, Product> _products = new Dictionary<int, Product>();
        Dictionary<int, QuantityUnit> _units = new Dictionary<int, QuantityUnit>();
        Dictionary<int, Location> _locations = new Dictionary<int, Location>();
        List<StockItem> _stock = new List<StockItem>();
        List<ShoppingListItem> _shoppingItems = new List<ShoppingListItem>();
        List<ShoppingList> _shoppingLists = new List<ShoppingList>();
        int _currentListId = 1;
        int _busyCount;
        bool _updatingListPicker;

        public MainPage()
        {
            InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (App.Client == null)
            {
                Frame.Navigate(typeof(SetupPage));
                return;
            }

            // Al volver del detalle de un producto solo hace falta refrescar los datos.
            // Si se editó algo en los formularios, también se recargan productos, unidades, etc.
            await LoadAllAsync(e.NavigationMode != NavigationMode.Back || App.MasterDataDirty);
        }

        // ================================================================== Carga de datos

        async Task LoadAllAsync(bool includeMasterData)
        {
            var client = App.Client;
            if (client == null) return;

            SetBusy(true);
            try
            {
                if (includeMasterData || _products.Count == 0)
                {
                    App.MasterDataDirty = false;
                    try
                    {
                        try
                        {
                            var info = await client.GetSystemInfoAsync();
                            if (info != null && info.GrocyVersion != null) SettingsService.GrocyVersion = info.GrocyVersion.Version;
                        }
                        catch (Exception) { }

                        var productsTask = client.GetProductsAsync();
                        var unitsTask = client.GetQuantityUnitsAsync();
                        var locationsTask = client.GetLocationsAsync();
                        var listsTask = client.GetShoppingListsAsync();
                        await Task.WhenAll(productsTask, unitsTask, locationsTask, listsTask);

                        _products = (productsTask.Result ?? new List<Product>()).ToDictionary(p => p.Id);
                        _units = (unitsTask.Result ?? new List<QuantityUnit>()).ToDictionary(u => u.Id);
                        _locations = (locationsTask.Result ?? new List<Location>()).ToDictionary(l => l.Id);
                        _shoppingLists = (listsTask.Result ?? new List<ShoppingList>()).OrderBy(l => l.Id).ToList();
                        UpdateListPicker();
                    }
                    catch (GrocyException ex) when (ex.IsUnauthorized)
                    {
                        await HandleUnauthorizedAsync(ex);
                        return;
                    }
                    catch (Exception ex)
                    {
                        await Dialogs.ShowErrorAsync(ex);
                        return;
                    }
                }

                await Task.WhenAll(LoadStockAsync(), LoadShoppingAsync(), LoadTasksAsync(), LoadChoresAsync());
            }
            finally
            {
                SetBusy(false);
            }
        }

        async Task LoadStockAsync()
        {
            SetBusy(true);
            try
            {
                var stock = await App.Client.GetStockAsync() ?? new List<StockItem>();
                foreach (var item in stock)
                {
                    if (item.Product == null)
                    {
                        Product p;
                        if (_products.TryGetValue(item.ProductId, out p)) item.Product = p;
                    }
                    if (item.Product != null)
                    {
                        item.Unit = FindUnit(item.Product.QuIdStock);
                        Location loc;
                        if (item.Product.LocationId.HasValue && _locations.TryGetValue(item.Product.LocationId.Value, out loc))
                            item.LocationName = loc.Name;
                    }
                }
                _stock = stock.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                ApplyStockFilter();
            }
            catch (Exception ex)
            {
                _stock = new List<StockItem>();
                ApplyStockFilter();
                ShowEmpty(StockEmpty, "No se pudo cargar el stock: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        async Task LoadShoppingAsync()
        {
            SetBusy(true);
            try
            {
                var items = await App.Client.GetShoppingListItemsAsync() ?? new List<ShoppingListItem>();
                foreach (var item in items)
                {
                    Product p;
                    if (item.ProductId.HasValue && _products.TryGetValue(item.ProductId.Value, out p))
                    {
                        item.Product = p;
                        item.Unit = FindUnit(item.QuId ?? p.QuIdStock);
                    }
                }
                _shoppingItems = items;
                RenderShoppingList();
            }
            catch (Exception ex)
            {
                ShoppingItemsList.ItemsSource = null;
                ShowEmpty(ShoppingEmpty, "No se pudo cargar la lista de compras: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        async Task LoadTasksAsync()
        {
            SetBusy(true);
            try
            {
                var tasks = await App.Client.GetTasksAsync() ?? new List<GrocyTask>();
                var pending = tasks
                    .Where(t => !(t.Done.HasValue && t.Done.Value != 0))
                    .OrderBy(t => Formatting.ParseDate(t.DueDate) ?? DateTime.MaxValue)
                    .ThenBy(t => t.Name)
                    .ToList();
                TaskList.ItemsSource = pending;
                ShowEmpty(TaskEmpty, pending.Count == 0 ? "No hay tareas pendientes." : null);
            }
            catch (Exception ex)
            {
                TaskList.ItemsSource = null;
                ShowEmpty(TaskEmpty, "No se pudieron cargar las tareas: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        async Task LoadChoresAsync()
        {
            SetBusy(true);
            try
            {
                var chores = await App.Client.GetChoresAsync() ?? new List<Chore>();
                var sorted = chores
                    .OrderBy(c => Formatting.ParseDate(c.NextEstimatedExecutionTime) ?? DateTime.MaxValue)
                    .ThenBy(c => c.ChoreName)
                    .ToList();
                ChoreList.ItemsSource = sorted;
                ShowEmpty(ChoreEmpty, sorted.Count == 0 ? "No hay quehaceres configurados." : null);
            }
            catch (Exception ex)
            {
                ChoreList.ItemsSource = null;
                ShowEmpty(ChoreEmpty, "No se pudieron cargar los quehaceres: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        QuantityUnit FindUnit(int? id)
        {
            QuantityUnit unit;
            if (id.HasValue && _units.TryGetValue(id.Value, out unit)) return unit;
            return null;
        }

        async Task HandleUnauthorizedAsync(Exception ex)
        {
            var go = await Dialogs.ConfirmAsync("No autorizado", ex.Message + "\n\n¿Querés revisar la configuración?", "Configurar");
            if (go) Frame.Navigate(typeof(SetupPage));
        }

        // ================================================================== Stock

        void ApplyStockFilter()
        {
            var query = (StockSearchBox.Text ?? string.Empty).Trim();
            IEnumerable<StockItem> filtered = _stock;
            if (query.Length > 0)
                filtered = _stock.Where(s => s.Name != null && s.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0);
            var list = filtered.ToList();
            StockList.ItemsSource = list;

            var overdue = _stock.Count(s => s.DueState == DueState.Overdue);
            var soon = _stock.Count(s => s.DueState == DueState.Soon);
            var summary = _stock.Count + (_stock.Count == 1 ? " producto en stock" : " productos en stock");
            if (overdue > 0) summary += " · " + overdue + " vencido" + (overdue == 1 ? "" : "s");
            if (soon > 0) summary += " · " + soon + " por vencer";
            StockSummary.Text = summary;

            if (_stock.Count == 0) ShowEmpty(StockEmpty, "No hay productos en stock.");
            else if (list.Count == 0) ShowEmpty(StockEmpty, "Ningún producto coincide con la búsqueda.");
            else ShowEmpty(StockEmpty, null);
        }

        void OnStockSearchChanged(object sender, TextChangedEventArgs e)
        {
            ApplyStockFilter();
        }

        void OnStockItemClick(object sender, ItemClickEventArgs e)
        {
            var item = e.ClickedItem as StockItem;
            if (item != null) Frame.Navigate(typeof(ProductPage), item.ProductId);
        }

        void OnStockRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var item = element != null ? element.DataContext as StockItem : null;
            if (item == null) return;
            e.Handled = true;

            var menu = new MenuFlyout();
            var consume = new MenuFlyoutItem { Text = "consumir…" };
            consume.Click += async (s, a) => { if (await StockActions.ConsumeAsync(App.Client, item.ProductId, item.Name, item.Unit)) await LoadStockAsync(); };
            var open = new MenuFlyoutItem { Text = "marcar abierto…" };
            open.Click += async (s, a) => { if (await StockActions.OpenAsync(App.Client, item.ProductId, item.Name, item.Unit)) await LoadStockAsync(); };
            var purchase = new MenuFlyoutItem { Text = "comprar…" };
            purchase.Click += async (s, a) =>
            {
                var days = item.Product != null ? item.Product.DefaultBestBeforeDays : 0;
                if (await StockActions.PurchaseAsync(App.Client, item.ProductId, item.Name, days, item.Unit)) await LoadStockAsync();
            };
            var toList = new MenuFlyoutItem { Text = "agregar a la lista de compras…" };
            toList.Click += async (s, a) => { if (await StockActions.AddToShoppingListAsync(App.Client, item.ProductId, item.Name, item.Unit, _currentListId)) await LoadShoppingAsync(); };

            var edit = new MenuFlyoutItem { Text = "editar producto" };
            edit.Click += (s, a) => Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = EntityCatalog.Products, Id = item.ProductId });

            menu.Items.Add(consume);
            menu.Items.Add(open);
            menu.Items.Add(purchase);
            menu.Items.Add(toList);
            menu.Items.Add(new MenuFlyoutSeparator());
            menu.Items.Add(edit);
            menu.ShowAt(element);
        }

        // ================================================================== Lista de compras

        void UpdateListPicker()
        {
            _updatingListPicker = true;
            ShoppingListPicker.ItemsSource = _shoppingLists;
            var current = _shoppingLists.FirstOrDefault(l => l.Id == _currentListId) ?? _shoppingLists.FirstOrDefault();
            if (current != null) _currentListId = current.Id;
            ShoppingListPicker.SelectedItem = current;
            ShoppingListPicker.Visibility = _shoppingLists.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            _updatingListPicker = false;
        }

        void OnShoppingListPicked(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingListPicker) return;
            var list = ShoppingListPicker.SelectedItem as ShoppingList;
            if (list == null) return;
            _currentListId = list.Id;
            RenderShoppingList();
        }

        void RenderShoppingList()
        {
            var items = _shoppingItems
                .Where(i => (i.ShoppingListId ?? 1) == _currentListId)
                .OrderBy(i => i.IsDone)
                .ThenBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            ShoppingItemsList.ItemsSource = items;
            ShowEmpty(ShoppingEmpty, items.Count == 0 ? "La lista de compras está vacía. Tocá + para agregar algo." : null);
        }

        async void OnShoppingItemClick(object sender, ItemClickEventArgs e)
        {
            var item = e.ClickedItem as ShoppingListItem;
            if (item == null) return;
            await ToggleDoneAsync(item);
        }

        async Task ToggleDoneAsync(ShoppingListItem item)
        {
            SetBusy(true);
            try
            {
                await App.Client.SetShoppingListItemDoneAsync(item.Id, !item.IsDone);
                await LoadShoppingAsync();
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
            }
            finally
            {
                SetBusy(false);
            }
        }

        void OnShoppingRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var item = element != null ? element.DataContext as ShoppingListItem : null;
            if (item == null) return;
            e.Handled = true;

            var menu = new MenuFlyout();
            var toggle = new MenuFlyoutItem { Text = item.IsDone ? "marcar como pendiente" : "marcar como comprado" };
            toggle.Click += async (s, a) => await ToggleDoneAsync(item);
            menu.Items.Add(toggle);

            if (item.Product != null)
            {
                var purchase = new MenuFlyoutItem { Text = "comprar y agregar al stock…" };
                purchase.Click += async (s, a) =>
                {
                    if (await StockActions.PurchaseAsync(App.Client, item.Product.Id, item.Product.Name, item.Product.DefaultBestBeforeDays, FindUnit(item.Product.QuIdStock)))
                    {
                        try { await App.Client.DeleteShoppingListItemAsync(item.Id); }
                        catch (Exception ex) { await Dialogs.ShowErrorAsync(ex); }
                        await Task.WhenAll(LoadShoppingAsync(), LoadStockAsync());
                    }
                };
                menu.Items.Add(purchase);
            }

            var edit = new MenuFlyoutItem { Text = "editar" };
            edit.Click += (s, a) => Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = EntityCatalog.ShoppingListItems, Id = item.Id, Title = item.Title });
            menu.Items.Add(edit);

            var delete = new MenuFlyoutItem { Text = "eliminar" };
            delete.Click += async (s, a) =>
            {
                try
                {
                    await App.Client.DeleteShoppingListItemAsync(item.Id);
                    await LoadShoppingAsync();
                }
                catch (Exception ex)
                {
                    await Dialogs.ShowErrorAsync(ex);
                }
            };
            menu.Items.Add(delete);
            menu.ShowAt(element);
        }

        async Task AddShoppingAsync()
        {
            Product selected = null;
            var productBox = new AutoSuggestBox
            {
                Header = "Producto",
                PlaceholderText = "Buscar o escribir algo",
                DisplayMemberPath = "Name",
                TextMemberPath = "Name"
            };
            productBox.TextChanged += (s, a) =>
            {
                if (a.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
                if (selected != null && selected.Name != productBox.Text) selected = null;
                var q = productBox.Text.Trim();
                productBox.ItemsSource = q.Length == 0
                    ? null
                    : _products.Values
                        .Where(p => p.Name != null && p.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                        .OrderBy(p => p.Name)
                        .Take(20)
                        .ToList();
            };
            productBox.SuggestionChosen += (s, a) => { selected = a.SelectedItem as Product; };

            var amountBox = Dialogs.CreateAmountBox("Cantidad", 1);
            amountBox.Margin = new Thickness(0, 12, 0, 0);
            var noteBox = new TextBox { Header = "Nota (opcional)", Margin = new Thickness(0, 12, 0, 0) };
            var hint = new TextBlock
            {
                Text = "Si lo que escribís no es un producto de Grocy, se agrega como nota.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0),
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"]
            };

            var panel = new StackPanel();
            panel.Children.Add(productBox);
            panel.Children.Add(hint);
            panel.Children.Add(amountBox);
            panel.Children.Add(noteBox);

            var dialog = new ContentDialog
            {
                Title = "Agregar a la lista",
                Content = panel,
                PrimaryButtonText = "Agregar",
                SecondaryButtonText = "Cancelar"
            };
            if (await Dialogs.ShowAsync(dialog) != ContentDialogResult.Primary) return;

            double amount;
            if (!Formatting.TryParseAmount(amountBox.Text, out amount) || amount <= 0) amount = 1;

            // Si el texto coincide exactamente con un producto, se usa aunque no se haya elegido de la lista.
            var text = productBox.Text.Trim();
            if (selected == null && text.Length > 0)
                selected = _products.Values.FirstOrDefault(p => string.Equals(p.Name, text, StringComparison.CurrentCultureIgnoreCase));

            SetBusy(true);
            try
            {
                if (selected != null)
                {
                    await App.Client.AddProductToShoppingListAsync(selected.Id, amount, noteBox.Text.Trim(), _currentListId);
                }
                else
                {
                    var note = string.Join(" · ", new[] { text, noteBox.Text.Trim() }.Where(x => x.Length > 0));
                    if (note.Length == 0) return;
                    await App.Client.AddNoteToShoppingListAsync(note, amount, _currentListId);
                }
                await LoadShoppingAsync();
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
            }
            finally
            {
                SetBusy(false);
            }
        }

        async void OnAddMissingClick(object sender, RoutedEventArgs e)
        {
            SetBusy(true);
            try
            {
                await App.Client.AddMissingProductsToShoppingListAsync(_currentListId);
                await LoadShoppingAsync();
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
            }
            finally
            {
                SetBusy(false);
            }
        }

        async void OnRemoveDoneClick(object sender, RoutedEventArgs e)
        {
            var done = _shoppingItems.Where(i => i.IsDone && (i.ShoppingListId ?? 1) == _currentListId).ToList();
            if (done.Count == 0)
            {
                await Dialogs.ShowMessageAsync("Lista de compras", "No hay elementos marcados como comprados.");
                return;
            }
            var ok = await Dialogs.ConfirmAsync("Quitar comprados", "Se quitarán " + done.Count + " elemento(s) de la lista.", "Quitar");
            if (!ok) return;

            // Se borran de a uno: el endpoint "clear" con done_only no existe en versiones viejas
            // de Grocy y ahí borraría la lista entera.
            SetBusy(true);
            try
            {
                foreach (var item in done)
                    await App.Client.DeleteShoppingListItemAsync(item.Id);
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
            }
            finally
            {
                await LoadShoppingAsync();
                SetBusy(false);
            }
        }

        // ================================================================== Tareas y quehaceres

        async void OnTaskItemClick(object sender, ItemClickEventArgs e)
        {
            var task = e.ClickedItem as GrocyTask;
            if (task == null) return;
            await CompleteTaskAsync(task, true);
        }

        async Task CompleteTaskAsync(GrocyTask task, bool confirm)
        {
            if (confirm && !await Dialogs.ConfirmAsync(task.Name, "¿Marcar la tarea como completada?", "Completar")) return;

            SetBusy(true);
            try
            {
                await App.Client.CompleteTaskAsync(task.Id);
                await LoadTasksAsync();
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
            }
            finally
            {
                SetBusy(false);
            }
        }

        async void OnChoreItemClick(object sender, ItemClickEventArgs e)
        {
            var chore = e.ClickedItem as Chore;
            if (chore == null) return;
            await ExecuteChoreAsync(chore, true);
        }

        async Task ExecuteChoreAsync(Chore chore, bool confirm)
        {
            if (confirm && !await Dialogs.ConfirmAsync(chore.ChoreName, "¿Registrar que se hizo ahora?", "Registrar")) return;

            SetBusy(true);
            try
            {
                await App.Client.ExecuteChoreAsync(chore.ChoreId);
                await LoadChoresAsync();
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
            }
            finally
            {
                SetBusy(false);
            }
        }

        // ================================================================== Barra de comandos y UI

        void OnPivotSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (AddButton == null) return;
            var index = MainPivot.SelectedIndex;
            var shopping = index == ShoppingPivotIndex;
            var v = shopping ? Visibility.Visible : Visibility.Collapsed;
            AddMissingButton.Visibility = v;
            RemoveDoneButton.Visibility = v;
            ScanButton.Visibility = index == StockPivotIndex || shopping ? Visibility.Visible : Visibility.Collapsed;
            switch (index)
            {
                case StockPivotIndex: AddButton.Label = "nuevo producto"; break;
                case ShoppingPivotIndex: AddButton.Label = "agregar"; break;
                case TasksPivotIndex: AddButton.Label = "nueva tarea"; break;
                case ChoresPivotIndex: AddButton.Label = "nuevo quehacer"; break;
            }
        }

        async void OnAddClick(object sender, RoutedEventArgs e)
        {
            switch (MainPivot.SelectedIndex)
            {
                case StockPivotIndex:
                    Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = EntityCatalog.Products });
                    break;
                case ShoppingPivotIndex:
                    await AddShoppingAsync();
                    break;
                case TasksPivotIndex:
                    Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = EntityCatalog.Tasks });
                    break;
                case ChoresPivotIndex:
                    Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = EntityCatalog.Chores });
                    break;
            }
        }

        async void OnScanClick(object sender, RoutedEventArgs e)
        {
            if (MainPivot.SelectedIndex == ShoppingPivotIndex)
            {
                // Escanear para agregar a la lista de compras.
                await BarcodeFlow.ScanAsync(Frame, async productId =>
                {
                    Product p;
                    _products.TryGetValue(productId, out p);
                    var name = p != null ? p.Name : "producto";
                    var unit = p != null ? FindUnit(p.QuIdStock) : null;
                    if (await StockActions.AddToShoppingListAsync(App.Client, productId, name, unit, _currentListId))
                        await LoadShoppingAsync();
                });
            }
            else
            {
                // Escanear para abrir el producto.
                await BarcodeFlow.ScanAsync(Frame, productId =>
                {
                    Frame.Navigate(typeof(ProductPage), productId);
                    return Task.CompletedTask;
                });
            }
        }

        void OnManageClick(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(ManagePage));
        }

        void OnTaskRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var task = element != null ? element.DataContext as GrocyTask : null;
            if (task == null) return;
            e.Handled = true;

            var menu = new MenuFlyout();
            var complete = new MenuFlyoutItem { Text = "completar" };
            complete.Click += async (s, a) => await CompleteTaskAsync(task, false);
            var edit = new MenuFlyoutItem { Text = "editar" };
            edit.Click += (s, a) => Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = EntityCatalog.Tasks, Id = task.Id });
            var delete = new MenuFlyoutItem { Text = "eliminar" };
            delete.Click += async (s, a) => await DeleteAndReloadAsync("tasks", task.Id, task.Name, LoadTasksAsync);
            menu.Items.Add(complete);
            menu.Items.Add(edit);
            menu.Items.Add(delete);
            menu.ShowAt(element);
        }

        void OnChoreRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var chore = element != null ? element.DataContext as Chore : null;
            if (chore == null) return;
            e.Handled = true;

            var menu = new MenuFlyout();
            var execute = new MenuFlyoutItem { Text = "registrar que se hizo" };
            execute.Click += async (s, a) => await ExecuteChoreAsync(chore, false);
            var edit = new MenuFlyoutItem { Text = "editar" };
            edit.Click += (s, a) => Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = EntityCatalog.Chores, Id = chore.ChoreId });
            var delete = new MenuFlyoutItem { Text = "eliminar" };
            delete.Click += async (s, a) => await DeleteAndReloadAsync("chores", chore.ChoreId, chore.ChoreName, LoadChoresAsync);
            menu.Items.Add(execute);
            menu.Items.Add(edit);
            menu.Items.Add(delete);
            menu.ShowAt(element);
        }

        async Task DeleteAndReloadAsync(string entity, int id, string name, Func<Task> reload)
        {
            if (!await Dialogs.ConfirmAsync("Eliminar", "¿Eliminar \"" + name + "\"? Esto no se puede deshacer.", "Eliminar")) return;
            SetBusy(true);
            try
            {
                await App.Client.DeleteObjectAsync(entity, id);
                await reload();
            }
            catch (Exception ex)
            {
                await Dialogs.ShowErrorAsync(ex);
            }
            finally
            {
                SetBusy(false);
            }
        }

        async void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            await LoadAllAsync(true);
        }

        void OnSettingsClick(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SetupPage));
        }

        void SetBusy(bool busy)
        {
            _busyCount = Math.Max(0, _busyCount + (busy ? 1 : -1));
            Progress.Visibility = _busyCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        static void ShowEmpty(TextBlock block, string message)
        {
            block.Text = message ?? string.Empty;
            block.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
