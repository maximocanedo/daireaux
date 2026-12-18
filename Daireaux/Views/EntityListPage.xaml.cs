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
    public class EntityRow
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public bool HasSubtitle { get { return !string.IsNullOrEmpty(Subtitle); } }
        public JObject Data { get; set; }
    }

    /// <summary>Lista genérica de una entidad de Grocy, con alta, edición y baja.</summary>
    public sealed partial class EntityListPage : Page
    {
        EntityDefinition _def;
        List<EntityRow> _rows = new List<EntityRow>();

        public EntityListPage()
        {
            InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            var entity = e.Parameter as string;
            _def = EntityCatalog.Get(entity);
            if (_def == null || App.Client == null)
            {
                if (Frame.CanGoBack) Frame.GoBack();
                return;
            }
            TitleText.Text = _def.Title;
            await LoadAsync();
        }

        async Task LoadAsync()
        {
            Progress.Visibility = Visibility.Visible;
            try
            {
                var objects = await App.Client.GetObjectsAsync(_def.Entity) ?? new List<JObject>();
                _rows = objects
                    .Select(o => new EntityRow
                    {
                        Id = EntityEditPage.Int(o["id"]) ?? 0,
                        Title = EntityEditPage.DisplayName(o),
                        Subtitle = BuildSubtitle(o),
                        Data = o
                    })
                    .OrderBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                ItemsList.ItemsSource = null;
                EmptyText.Text = "No se pudo cargar: " + ex.Message;
                EmptyText.Visibility = Visibility.Visible;
            }
            finally
            {
                Progress.Visibility = Visibility.Collapsed;
            }
        }

        string BuildSubtitle(JObject o)
        {
            if (string.IsNullOrEmpty(_def.SubtitleKey)) return null;
            var token = o[_def.SubtitleKey];
            if (token == null || token.Type == JTokenType.Null) return null;
            var text = token.ToString();

            var field = _def.Fields.FirstOrDefault(f => f.Key == _def.SubtitleKey);
            if (field != null && field.Type == FieldType.Date) return Formatting.DueText(text);
            if (field != null && field.Type == FieldType.Choice)
            {
                var choice = field.Choices.FirstOrDefault(c => c.Value == text);
                if (choice != null) return choice.Label;
            }
            text = Formatting.StripHtml(text);
            return text.Length > 80 ? text.Substring(0, 80) + "…" : text;
        }

        void ApplyFilter()
        {
            var q = (SearchBox.Text ?? string.Empty).Trim();
            var list = q.Length == 0
                ? _rows
                : _rows.Where(r => (r.Title ?? "").IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0
                                || (r.Subtitle ?? "").IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            ItemsList.ItemsSource = list;

            string empty = null;
            if (_rows.Count == 0) empty = "Todavía no hay " + _def.Title + ". Tocá + para crear uno.";
            else if (list.Count == 0) empty = "Nada coincide con la búsqueda.";
            EmptyText.Text = empty ?? string.Empty;
            EmptyText.Visibility = empty == null ? Visibility.Collapsed : Visibility.Visible;
        }

        void OnSearchChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter();
        }

        void OnItemClick(object sender, ItemClickEventArgs e)
        {
            var row = e.ClickedItem as EntityRow;
            if (row == null) return;
            if (_def == EntityCatalog.Products)
                Frame.Navigate(typeof(ProductPage), row.Id);
            else
                Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = _def, Id = row.Id });
        }

        void OnItemRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var row = element != null ? element.DataContext as EntityRow : null;
            if (row == null) return;
            e.Handled = true;

            var menu = new MenuFlyout();
            var edit = new MenuFlyoutItem { Text = "editar" };
            edit.Click += (s, a) => Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = _def, Id = row.Id });
            var delete = new MenuFlyoutItem { Text = "eliminar" };
            delete.Click += async (s, a) =>
            {
                if (!await Dialogs.ConfirmAsync("Eliminar " + _def.Singular, "¿Eliminar \"" + row.Title + "\"? Esto no se puede deshacer.", "Eliminar")) return;
                try
                {
                    await App.Client.DeleteObjectAsync(_def.Entity, row.Id);
                    App.MasterDataDirty = true;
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

        void OnAddClick(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(EntityEditPage), new EditRequest { Definition = _def });
        }

        async void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }
    }
}
