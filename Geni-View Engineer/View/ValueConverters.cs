using GeniView.Hardware.Service;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Generic converter. Inherit by declaring T like this:
    /// public class BooleanToStringConverter : BooleanToValueConverter<String> { }
    /// public class BooleanToBrushConverter : BooleanToValueConverter<Brush> { }
    /// public class BooleanToVisibilityConverter : BooleanToValueConverter<Visibility> { }
    /// </summary>
    /// <typeparam name="T"></typeparam>
    abstract public class BooleanToValueConverter<T> : IValueConverter
    {
        public T FalseValue { get; set; }
        public T TrueValue { get; set; }

        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value == null)
                return FalseValue;
            else
                return (bool)value ? TrueValue : FalseValue;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            return value != null ? value.Equals(TrueValue) : false;
        }
    }

    public class BooleanToStringConverter : IValueConverter
    {
        public string FalseValue { get; set; }
        public string TrueValue { get; set; }
        public string NullValue { get; set; }

        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value == null)
            {
                if (NullValue != null)
                    return NullValue;
                else
                    return FalseValue;
            }
            else
                return (bool)value ? TrueValue : FalseValue;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class BooleanToVisibilityConverter : BooleanToValueConverter<Visibility> { }

    public class BooleanToBooleanConverter : BooleanToValueConverter<Boolean> { }

    public class NumberToHexStringConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // We just interested in parsing HEX string, so just pass the value to string (use string format in binding).
            return value;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string text = value as string;
            if (string.IsNullOrWhiteSpace(text))
                return null;

            Type type = Nullable.GetUnderlyingType(targetType) ?? targetType;
            if (type == typeof(long))
            {
                long longResult;
                if (long.TryParse(text, NumberStyles.HexNumber, null, out longResult))
                    return longResult;
                return null;
            }

            int result;
            if (int.TryParse(text, NumberStyles.HexNumber, null, out result))
                return result;
            return null;
        }
    }

    public class NullToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null)
                return Visibility.Collapsed;
            else
                return Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class NumberToPercentageConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length < 2 || values[0] == null || values[0] == DependencyProperty.UnsetValue ||
                                     values[1] == null || values[1] == DependencyProperty.UnsetValue)
                return null;

            var t = values[0].GetType();
            var t2 = values[1].GetType();
            try
            {
                double currentValue = System.Convert.ToDouble(values[0]);
                double maxValue = System.Convert.ToDouble(values[1]);

                double percentage = (currentValue / maxValue) * 100;
                return percentage.ToString("F1") + "%";
            }
            catch (Exception)
            {
                return null;
            }
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class TaskStatusToSpinnerVisiblityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            try
            {
                TaskStatus status = (TaskStatus)value;

                if (status == TaskStatus.Starting || status == TaskStatus.Stopping)
                    return Visibility.Visible;
                else
                    return Visibility.Collapsed;
            }
            catch (Exception)
            {
                return Visibility.Collapsed;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
