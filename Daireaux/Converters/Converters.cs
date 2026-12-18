using System;
using Daireaux.Helpers;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;

namespace Daireaux.Converters
{
    /// <summary>Color según el estado de vencimiento (rojo vencido, ámbar pronto).</summary>
    public class DueStateToBrushConverter : IValueConverter
    {
        static readonly SolidColorBrush Overdue = new SolidColorBrush(Color.FromArgb(255, 0xE8, 0x11, 0x23));
        static readonly SolidColorBrush Soon = new SolidColorBrush(Color.FromArgb(255, 0xF7, 0x8C, 0x00));

        public object Convert(object value, Type targetType, object parameter, string language)
        {
            if (value is DueState)
            {
                switch ((DueState)value)
                {
                    case DueState.Overdue: return Overdue;
                    case DueState.Soon: return Soon;
                }
            }
            return Application.Current.Resources["SystemControlForegroundBaseMediumBrush"];
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Barra de color a la izquierda de cada elemento.</summary>
    public class DueStateToAccentConverter : IValueConverter
    {
        static readonly SolidColorBrush Overdue = new SolidColorBrush(Color.FromArgb(255, 0xE8, 0x11, 0x23));
        static readonly SolidColorBrush Soon = new SolidColorBrush(Color.FromArgb(255, 0xF7, 0x8C, 0x00));
        static readonly SolidColorBrush None = new SolidColorBrush(Colors.Transparent);

        public object Convert(object value, Type targetType, object parameter, string language)
        {
            if (value is DueState)
            {
                switch ((DueState)value)
                {
                    case DueState.Overdue: return Overdue;
                    case DueState.Soon: return Soon;
                }
            }
            return None;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotSupportedException();
        }
    }

    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            var visible = value is bool && (bool)value;
            if (parameter as string == "invert") visible = !visible;
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotSupportedException();
        }
    }
}
