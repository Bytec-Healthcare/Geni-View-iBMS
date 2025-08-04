using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Data;
using System.Windows.Markup;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Markup extension that provides a list of the members of a given enumeration. If the enum members
    /// have DescriptionAttribute, it can return friendly strings instead, when AsString = true.
    /// 
    /// Usage Example:
    /// <ComboBox x:Name="cboDayOfWeek"
    /// ItemsSource="{Binding Source = { local:EnumList { x:Type sys:DayOfWeek } }}" />
    /// </summary>
    public class EnumListExtension : MarkupExtension
    {
        private Type _enumType;

        /// <summary>
        /// Creates a new instance of <see cref="EnumListExtension"/>.
        /// </summary>
        public EnumListExtension()
        {

        }

        /// <summary>
        /// Creates a new instance of <see cref="EnumListExtension"/>.
        /// </summary>
        /// <param name="enumType">The type of enum whose members are to be returned.</param>
        public EnumListExtension(Type enumType)
        {
            EnumType = enumType;
        }

        /// <summary>
        /// Returns a list of items for the specified <see cref="EnumType"/>. Depending on the <see cref="AsString"/> property, the
        /// items will be returned as the enum member value or as strings.
        /// </summary>
        /// <param name=”serviceProvider”>An object that provides services for the markup extension.</param>
        /// <returns></returns>
        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            if (null == this._enumType)
                throw new InvalidOperationException("The EnumType must be specified.");


            Type actualEnumType = Nullable.GetUnderlyingType(this._enumType) ?? this._enumType;
            Array enumValues = Enum.GetValues(actualEnumType);


            // if the object itself is to be returned then just use GetValues
            if (AsString == false)
            {
                if (actualEnumType == this._enumType)
                    return enumValues;


                Array tempArray = Array.CreateInstance(actualEnumType, enumValues.Length + 1);
                enumValues.CopyTo(tempArray, 1);
                return tempArray;
            }


            List<string> items = new List<string>();


            if (actualEnumType != this._enumType)
                items.Add(null);


            // otherwise we must process the list
            foreach (object item in Enum.GetValues(this._enumType))
            {
                string itemString = item.ToString();
                FieldInfo field = this._enumType.GetField(itemString);
                object[] attribs = field.GetCustomAttributes(typeof(DescriptionAttribute), false);


                if (null != attribs && attribs.Length > 0)
                    itemString = ((DescriptionAttribute)attribs[0]).Description;


                items.Add(itemString);
            }


            return items.ToArray();
        }

        /// <summary>
        /// Gets/sets the type of enumeration to return
        /// </summary>
        public Type EnumType
        {
            get { return this._enumType; }
            set
            {
                if (value != this._enumType)
                {
                    if (null != value)
                    {
                        Type enumType = Nullable.GetUnderlyingType(value) ?? value;


                        if (enumType.IsEnum == false)
                            throw new ArgumentException("Type must be for an Enum.");
                    }


                    this._enumType = value;
                }
            }
        }

        /// <summary>
        /// Gets/sets a value indicating whether to display the enumeration members as strings using the Description on the member if available.
        /// </summary>
        public bool AsString { get; set; }
    }

    /// <summary>
    /// Gets the DescriptionAttribute Description text of the enumeration member. Used for friendly string display.
    /// </summary>
    public class EnumToEnumDescriptionConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // If parameter is passed, use it to separate enums, default use '\n'
            string divider = parameter as string;
            if (divider == null)
                divider = "\n";

            if (value == null)
                return null;

            Type enumType = value.GetType();

            if (enumType.IsEnum == false)
                return null;

            Enum currentValue = (Enum)value;
            var zeroValue = Enum.ToObject(enumType, 0);

            // Get all possible values.
            var allValues = Enum.GetValues(enumType);
            List<Enum> currentValues = new List<Enum>();

            // Looks like if FlagsAttribute is not set in enum and values are consecutive,
            // HasFlag is returning true for multiple items. When FlagsAttritubute is not used,
            // Enum should have a single value.

            // If no FlagsAttribute, just process the only value.
            if (enumType.GetCustomAttributes<FlagsAttribute>().Any())
            {
                foreach (Enum item in allValues)
                {
                    if (currentValue.HasFlag(item))
                        currentValues.Add(item);
                }
            }
            else
            {
                currentValues.Add(currentValue);
            }

            StringBuilder returnValues = new StringBuilder();

            foreach (Enum item in currentValues)
            {
                // If has Flags attribute, remove the enum with 0 value (OK, Unknown, None, etc.),
                // unless it's the only value. Here we having multiple values automatically means
                // Flags attribute, so no need for reflection to check Flags attribute itself.
                if (zeroValue.Equals(item) && currentValues.Count > 1)
                    continue;

                DescriptionAttribute descriptionAttribute = enumType.GetField(item.ToString()).GetCustomAttribute<DescriptionAttribute>();

                // If no DescriptionAttribute, just return the value string.
                if (descriptionAttribute != null)
                {
                    returnValues.Append(descriptionAttribute.Description);
                    returnValues.Append(divider);
                }
                else
                {
                    returnValues.Append(item.ToString());
                    returnValues.Append(divider);
                }
            }

            return returnValues.ToString().TrimEnd(divider.ToCharArray());
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
