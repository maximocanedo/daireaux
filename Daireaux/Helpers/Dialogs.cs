using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Daireaux.Helpers
{
    /// <summary>
    /// Diálogos simples. Solo puede haber un ContentDialog abierto a la vez, por eso
    /// se serializan con un semáforo. Se evita CloseButtonText/DefaultButton porque
    /// no existen en la build 14393.
    /// </summary>
    public static class Dialogs
    {
        static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);

        public static async Task<ContentDialogResult> ShowAsync(ContentDialog dialog)
        {
            await Gate.WaitAsync();
            try
            {
                return await dialog.ShowAsync();
            }
            finally
            {
                Gate.Release();
            }
        }

        public static Task ShowMessageAsync(string title, string message)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                PrimaryButtonText = "Aceptar"
            };
            return ShowAsync(dialog);
        }

        public static Task ShowErrorAsync(Exception ex)
        {
            return ShowMessageAsync("Algo salió mal", ex.Message);
        }

        public static async Task<bool> ConfirmAsync(string title, string message, string yes = "Sí", string no = "Cancelar")
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                PrimaryButtonText = yes,
                SecondaryButtonText = no
            };
            return await ShowAsync(dialog) == ContentDialogResult.Primary;
        }

        /// <summary>Caja de texto numérica para cantidades.</summary>
        public static TextBox CreateAmountBox(string header, double initial)
        {
            var scope = new InputScope();
            scope.Names.Add(new InputScopeName(InputScopeNameValue.Number));
            return new TextBox
            {
                Header = header,
                Text = Formatting.Amount(initial),
                InputScope = scope
            };
        }
    }
}
