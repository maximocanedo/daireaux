using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Daireaux.Models;
using Windows.UI.Xaml.Controls;

namespace Daireaux.Helpers
{
    /// <summary>Diálogo para elegir un producto buscándolo por nombre.</summary>
    public static class ProductPicker
    {
        public static async Task<Product> PickAsync(string title, IEnumerable<Product> products)
        {
            var all = products.Where(p => p.Name != null).OrderBy(p => p.Name).ToList();
            Product selected = null;

            var box = new AutoSuggestBox
            {
                Header = "Producto",
                PlaceholderText = "Escribí para buscar",
                DisplayMemberPath = "Name",
                TextMemberPath = "Name"
            };
            box.TextChanged += (s, a) =>
            {
                if (a.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
                if (selected != null && selected.Name != box.Text) selected = null;
                var q = box.Text.Trim();
                box.ItemsSource = q.Length == 0
                    ? null
                    : all.Where(p => p.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(20).ToList();
            };
            box.SuggestionChosen += (s, a) => { selected = a.SelectedItem as Product; };

            var dialog = new ContentDialog
            {
                Title = title,
                Content = box,
                PrimaryButtonText = "Elegir",
                SecondaryButtonText = "Cancelar"
            };
            if (await Dialogs.ShowAsync(dialog) != ContentDialogResult.Primary) return null;

            if (selected == null)
            {
                var text = box.Text.Trim();
                selected = all.FirstOrDefault(p => string.Equals(p.Name, text, StringComparison.CurrentCultureIgnoreCase));
            }
            if (selected == null)
                await Dialogs.ShowMessageAsync(title, "No se eligió ningún producto.");
            return selected;
        }
    }
}
