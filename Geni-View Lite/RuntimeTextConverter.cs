using System;
using System.Globalization;
using System.Windows.Data;

namespace GeniView.Lite
{
    public class RuntimeTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string text = value as string;
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            const string remaining = "Remaining runtime: ";
            const string available = "Available runtime: ";
            if (text.StartsWith(remaining, StringComparison.OrdinalIgnoreCase))
                return text.Substring(remaining.Length);
            if (text.StartsWith(available, StringComparison.OrdinalIgnoreCase))
                return text.Substring(available.Length);
            return text;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
