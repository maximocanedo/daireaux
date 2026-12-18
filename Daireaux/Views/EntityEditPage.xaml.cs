using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Daireaux.Helpers;
using Daireaux.Models;
using Daireaux.Services;
using Newtonsoft.Json.Linq;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace Daireaux.Views
{
    /// <summary>Parámetro de navegación de <see cref="EntityEditPage"/>.</summary>
    public class EditRequest
    {
        public EntityDefinition Definition { get; set; }
        /// <summary>Id del objeto a editar; null para crear uno nuevo.</summary>
        public int? Id { get; set; }
        /// <summary>Valores iniciales (al crear) o el objeto completo (cuando hay SaveOverride).</summary>
        public JObject Initial { get; set; }
        /// <summary>Guardado alternativo, para lo que no se edita por /objects (p. ej. entradas de stock).</summary>
        public Func<JObject, Task> SaveOverride { get; set; }
        /// <summary>Se llama después de guardar con el id del objeto (el nuevo, si se creó).</summary>
        public Func<int?, Task> Saved { get; set; }
        public bool AllowDelete { get; set; }
        public string Title { get; set; }

        public EditRequest()
        {
            AllowDelete = true;
        }
    }

    public class LookupItem
    {
        public int? Id { get; set; }
        public string Name { get; set; }
        public override string ToString() { return Name; }
    }

    /// <summary>
    /// Formulario genérico: arma los controles a partir de un <see cref="EntityDefinition"/>
    /// y guarda con la API /objects de Grocy.
    /// </summary>
    public sealed partial class EntityEditPage : Page
    {
        EditRequest _request;
        EntityDefinition _def;
        JObject _original;
        HashSet<string> _knownKeys;
        readonly List<KeyValuePair<FieldDefinition, FrameworkElement>> _editors = new List<KeyValuePair<FieldDefinition, FrameworkElement>>();
        readonly Dictionary<string, List<LookupItem>> _lookups = new Dictionary<string, List<LookupItem>>();
        bool _busy;

        public EntityEditPage()
        {
            InitializeComponent();
        }

        bool IsNew { get { return _request.Id == null && _request.SaveOverride == null; } }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (e.NavigationMode == NavigationMode.Back && _def != null) return;

            _request = e.Parameter as EditRequest;
            if (_request == null || _request.Definition == null || App.Client == null)
            {
                if (Frame.CanGoBack) Frame.GoBack();
                return;
            }
            _def = _request.Definition;

            CaptionText.Text = ("DAIREAUX · " + (IsNew ? "nuevo " : "editar ") + _def.Singular).ToUpper();
            TitleText.Text = _request.Title ?? (IsNew ? "nuevo " + _def.Singular : _def.Singular);
            DeleteButton.Visibility = !IsNew && _request.AllowDelete ? Visibility.Visible : Visibility.Collapsed;

            await LoadAsync();
        }

        async Task LoadAsync()
        {
            SetBusy(true);
            try
            {
                var client = App.Client;

                // Opciones de los campos "Lookup".
                foreach (var entity in _def.Fields.Where(f => f.Type == FieldType.Lookup).Select(f => f.LookupEntity).Distinct())
                {
                    var objects = await client.GetObjectsAsync(entity) ?? new List<JObject>();
                    _lookups[entity] = objects
                        .Select(o => new LookupItem { Id = Int(o["id"]), Name = DisplayName(o) })
                        .Where(i => i.Id.HasValue)
                        .OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
                        .ToList();
                }

                // Objeto a editar.
                if (_request.SaveOverride != null)
                {
                    _original = _request.Initial ?? new JObject();
                    if (_original.Count > 0) _knownKeys = new HashSet<string>(_original.Properties().Select(p => p.Name));
                }
                else if (_request.Id.HasValue)
                {
                    _original = await client.GetObjectAsync(_def.Entity, _request.Id.Value) ?? new JObject();
                    _knownKeys = new HashSet<string>(_original.Properties().Select(p => p.Name));
                }
                else
                {
                    _original = _request.Initial ?? new JObject();
                    // Se mira un objeto existente para no mandar columnas que esta versión de Grocy no tiene.
                    try
                    {
                        var sample = await client.GetSampleObjectAsync(_def.Entity);
                        if (sample != null) _knownKeys = new HashSet<string>(sample.Properties().Select(p => p.Name));
                    }
                    catch (Exception) { }
                }

                if (!IsNew && _request.Title == null)
                {
                    var name = DisplayName(_original);
                    if (!string.IsNullOrEmpty(name)) TitleText.Text = name;
                }

                BuildForm();
                SaveButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                FieldsPanel.Children.Clear();
                FieldsPanel.Children.Add(new TextBlock { Text = "No se pudo cargar: " + ex.Message, TextWrapping = TextWrapping.Wrap });
            }
            finally
            {
                SetBusy(false);
            }
        }

        bool ShouldShow(FieldDefinition field)
        {
            // Si conocemos las columnas reales (objeto cargado o de muestra), mandan ellas;
            // si no, se decide por la versión de Grocy.
            if (_knownKeys != null) return _knownKeys.Contains(field.Key);
            return field.IsSupported(SettingsService.GrocyMajorVersion);
        }

        void BuildForm()
        {
            FieldsPanel.Children.Clear();
            _editors.Clear();

            foreach (var field in _def.Fields)
            {
                if (!ShouldShow(field)) continue;

                JToken token = _original[field.Key];
                bool hasValue = token != null && token.Type != JTokenType.Null;
                bool useDefault = IsNew && !hasValue && field.Default != null;
                var header = field.Label + (field.Required ? " *" : "");
                FrameworkElement editor;

                switch (field.Type)
                {
                    case FieldType.Text:
                    case FieldType.MultiLineText:
                        {
                            var box = new TextBox { Header = header, Text = hasValue ? token.ToString() : (useDefault ? field.Default.ToString() : "") };
                            if (field.Type == FieldType.MultiLineText)
                            {
                                box.AcceptsReturn = true;
                                box.TextWrapping = TextWrapping.Wrap;
                                box.MinHeight = 96;
                                if (box.Text.Contains("<")) box.Text = Formatting.StripHtml(box.Text);
                            }
                            editor = box;
                            break;
                        }
                    case FieldType.Integer:
                    case FieldType.Decimal:
                        {
                            var box = Dialogs.CreateAmountBox(header, 0);
                            double number;
                            if (hasValue && Formatting.TryParseAmount(token.ToString(), out number)) box.Text = Formatting.Amount(number);
                            else if (useDefault) box.Text = Formatting.Amount(Convert.ToDouble(field.Default));
                            else box.Text = string.Empty;
                            editor = box;
                            break;
                        }
                    case FieldType.Flag:
                    case FieldType.JsonBool:
                        {
                            bool on = hasValue ? ParseBool(token) : (useDefault && Convert.ToBoolean(field.Default));
                            editor = new ToggleSwitch { Header = field.Label, IsOn = on, OnContent = "Sí", OffContent = "No" };
                            break;
                        }
                    case FieldType.Date:
                        {
                            var picker = new CalendarDatePicker { Header = header, PlaceholderText = "Sin fecha", HorizontalAlignment = HorizontalAlignment.Stretch };
                            var date = hasValue ? Formatting.ParseDate(token.ToString()) : null;
                            if (date.HasValue && date.Value.Year < 2999) picker.Date = new DateTimeOffset(date.Value.Date);
                            var clear = new HyperlinkButton { Content = "quitar fecha", Padding = new Thickness(0, 4, 0, 0) };
                            clear.Click += (s, a) => picker.Date = null;
                            var panel = new StackPanel { Tag = picker };
                            panel.Children.Add(picker);
                            panel.Children.Add(clear);
                            editor = panel;
                            break;
                        }
                    case FieldType.Lookup:
                        {
                            var items = new List<LookupItem>();
                            if (!field.Required) items.Add(new LookupItem { Id = null, Name = "(ninguno)" });
                            List<LookupItem> options;
                            if (_lookups.TryGetValue(field.LookupEntity, out options)) items.AddRange(options);

                            int? current = hasValue ? Int(token) : (useDefault ? (int?)Convert.ToInt32(field.Default) : null);
                            var combo = new ComboBox { Header = header, ItemsSource = items, HorizontalAlignment = HorizontalAlignment.Stretch };
                            combo.SelectedItem = items.FirstOrDefault(i => i.Id == current) ?? (field.Required ? null : items.FirstOrDefault());
                            editor = combo;
                            break;
                        }
                    case FieldType.Choice:
                        {
                            var value = hasValue ? token.ToString() : (useDefault ? field.Default.ToString() : null);
                            var combo = new ComboBox { Header = header, ItemsSource = field.Choices, HorizontalAlignment = HorizontalAlignment.Stretch };
                            combo.SelectedItem = field.Choices.FirstOrDefault(c => c.Value == value);
                            editor = combo;
                            break;
                        }
                    default:
                        continue;
                }

                editor.Margin = new Thickness(0, 12, 0, 0);
                FieldsPanel.Children.Add(editor);
                _editors.Add(new KeyValuePair<FieldDefinition, FrameworkElement>(field, editor));

                if (!string.IsNullOrEmpty(field.Help))
                {
                    FieldsPanel.Children.Add(new TextBlock
                    {
                        Text = field.Help,
                        TextWrapping = TextWrapping.Wrap,
                        Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                        Foreground = (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["SystemControlForegroundBaseMediumBrush"],
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                }
            }
        }

        /// <summary>Lee el formulario. Devuelve null (y avisa) si falta algo obligatorio.</summary>
        async Task<JObject> ReadFormAsync()
        {
            var data = new JObject();
            foreach (var pair in _editors)
            {
                var field = pair.Key;
                var editor = pair.Value;
                JToken value = JValue.CreateNull();

                switch (field.Type)
                {
                    case FieldType.Text:
                    case FieldType.MultiLineText:
                        {
                            var text = ((TextBox)editor).Text.Trim();
                            if (text.Length > 0) value = text;
                            break;
                        }
                    case FieldType.Integer:
                    case FieldType.Decimal:
                        {
                            var text = ((TextBox)editor).Text.Trim();
                            if (text.Length > 0)
                            {
                                double number;
                                if (!Formatting.TryParseAmount(text, out number))
                                {
                                    await Dialogs.ShowMessageAsync("Revisá el formulario", "\"" + field.Label + "\" tiene que ser un número.");
                                    return null;
                                }
                                if (field.Type == FieldType.Integer) value = (int)Math.Round(number);
                                else value = number;
                            }
                            break;
                        }
                    case FieldType.Flag:
                        value = ((ToggleSwitch)editor).IsOn ? 1 : 0;
                        break;
                    case FieldType.JsonBool:
                        value = ((ToggleSwitch)editor).IsOn;
                        break;
                    case FieldType.Date:
                        {
                            var picker = (CalendarDatePicker)((FrameworkElement)editor).Tag;
                            if (picker.Date.HasValue) value = Formatting.ToApiDate(picker.Date.Value);
                            break;
                        }
                    case FieldType.Lookup:
                        {
                            var item = ((ComboBox)editor).SelectedItem as LookupItem;
                            if (item != null && item.Id.HasValue) value = item.Id.Value;
                            break;
                        }
                    case FieldType.Choice:
                        {
                            var choice = ((ComboBox)editor).SelectedItem as Choice;
                            if (choice != null) value = choice.Value;
                            break;
                        }
                }

                if (field.Required && value.Type == JTokenType.Null)
                {
                    await Dialogs.ShowMessageAsync("Revisá el formulario", "Completá \"" + field.Label + "\".");
                    return null;
                }
                data[field.Key] = value;
            }
            return data;
        }

        async void OnSaveClick(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var data = await ReadFormAsync();
            if (data == null) return;

            SetBusy(true);
            try
            {
                int? id = _request.Id;
                if (_request.SaveOverride != null)
                {
                    await _request.SaveOverride(data);
                }
                else if (_request.Id.HasValue)
                {
                    await App.Client.UpdateObjectAsync(_def.Entity, _request.Id.Value, data);
                }
                else
                {
                    id = await App.Client.CreateObjectAsync(_def.Entity, data);
                }

                App.MasterDataDirty = true;
                if (_request.Saved != null) await _request.Saved(id);
                if (Frame.CanGoBack) Frame.GoBack();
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

        async void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            if (_busy || !_request.Id.HasValue) return;
            var ok = await Dialogs.ConfirmAsync("Eliminar " + _def.Singular, "¿Seguro? Esto no se puede deshacer.", "Eliminar");
            if (!ok) return;

            SetBusy(true);
            try
            {
                await App.Client.DeleteObjectAsync(_def.Entity, _request.Id.Value);
                App.MasterDataDirty = true;
                if (Frame.CanGoBack) Frame.GoBack();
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

        void SetBusy(bool busy)
        {
            _busy = busy;
            Progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            AppBar.IsEnabled = !busy;
        }

        // ------------------------------------------------------------------ utilidades

        public static int? Int(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return null;
            int value;
            if (int.TryParse(token.ToString(), out value)) return value;
            return null;
        }

        public static bool ParseBool(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return false;
            if (token.Type == JTokenType.Boolean) return token.Value<bool>();
            var s = token.ToString().Trim().ToLowerInvariant();
            return s == "1" || s == "true";
        }

        /// <summary>Nombre legible de un objeto de cualquier entidad.</summary>
        public static string DisplayName(JObject o)
        {
            if (o == null) return string.Empty;
            foreach (var key in new[] { "name", "barcode", "note" })
            {
                var t = o[key];
                if (t != null && t.Type != JTokenType.Null && t.ToString().Length > 0) return t.ToString();
            }
            var id = o["id"];
            return id != null ? "#" + id : string.Empty;
        }
    }
}
