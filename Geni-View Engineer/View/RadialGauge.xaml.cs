using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for RadialGauge.xaml
    /// </summary>
    public partial class RadialGauge : UserControl
    {
        public RadialGauge()
        {
            InitializeComponent();
            Loaded += (s, e) => UpdateSegments();
        }

        [Description("Gets or sets the value of the gauge level. Must be between 0 and 100."), Category("Radial Gauge")]
        public double GaugeLevel
        {
            get { return (double)GetValue(GaugeLevelProperty); }
            set { SetValue(GaugeLevelProperty, value); }
        }

        // Using a DependencyProperty as the backing store for Value.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty GaugeLevelProperty =
            DependencyProperty.Register("GaugeLevel", typeof(double), typeof(RadialGauge),
                                        new PropertyMetadata(0.0,
                                                             (d, e) =>
                                                             {
                                                                 DoubleAnimation da = new DoubleAnimation((double)e.OldValue, (double)e.NewValue, TimeSpan.FromMilliseconds(500));
                                                                 da.EasingFunction = new CircleEase() { EasingMode = EasingMode.EaseOut };
                                                                 ((RadialGauge)d).BeginAnimation(GaugeLevelInternalProperty, da);
                                                             }));

        private double GaugeLevelInternal
        {
            get { return (double)GetValue(GaugeLevelInternalProperty); }
            set { SetValue(GaugeLevelInternalProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryLevelInternal.  This enables animation, styling, binding, etc...
        private static readonly DependencyProperty GaugeLevelInternalProperty =
            DependencyProperty.Register("GaugeLevelInternal", typeof(double), typeof(RadialGauge),
                                        new PropertyMetadata(50.0,
                                                             (d, e) =>
                                                             {
                                                                 ((RadialGauge)d).UpdateSegments();
                                                             },
                                                             (d, v) =>
                                                             {
                                                                 // Coerce value between 0-100.
                                                                 var value = (double)v;
                                                                 if (value > 100)
                                                                     value = 100;
                                                                 else if (value < 0)
                                                                     value = 0;

                                                                 return value;
                                                             }));


        [Description("Gets or sets the width of the range"), Category("Radial Gauge")]
        public double RangeWidth
        {
            get { return (double)GetValue(RangeWidthProperty); }
            set { SetValue(RangeWidthProperty, value); }
        }

        // Using a DependencyProperty as the backing store for RangeWidth.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty RangeWidthProperty =
            DependencyProperty.Register("RangeWidth", typeof(double), typeof(RadialGauge),
                                        new PropertyMetadata(20.0, null,
                                                             (d, v) =>
                                                             {
                                                                 // Coerce value to be above 0.
                                                                 var value = (double)v;
                                                                 if (value < 0)
                                                                     value = 0;
                                                                 if (value > 50)
                                                                     value = 50;

                                                                 return value;
                                                             }));

        public Brush RangeBrush
        {
            get { return (Brush)GetValue(RangeBrushProperty); }
            set { SetValue(RangeBrushProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryNormalBrush.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty RangeBrushProperty =
            DependencyProperty.Register("RangeBrush", typeof(Brush), typeof(RadialGauge),
                                        new PropertyMetadata(new SolidColorBrush(Color.FromArgb(0xFF, 0x8F, 0xCD, 0x3E)),
                                                             (d, e) => ((RadialGauge)d).UpdateSegments()));

        public Brush RangeBackgroundBrush
        {
            get { return (Brush)GetValue(RangeBackgroundBrushProperty); }
            set { SetValue(RangeBackgroundBrushProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryNormalBrush.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty RangeBackgroundBrushProperty =
            DependencyProperty.Register("RangeBackgroundBrush", typeof(Brush), typeof(RadialGauge),
                                        new PropertyMetadata(new SolidColorBrush(Color.FromArgb(0xFF, 0xE4, 0xE7, 0xEB)),
                                                             (d, e) => ((RadialGauge)d).UpdateSegments()));

        private void UpdateSegments()
        {
            if (Segments == null)
                return;

            Segments.Children.Clear();

            const int count = 32;
            const double center = 50;
            const double radius = 37;
            double level = GaugeLevelInternal;
            int filled = (int)Math.Round(level / 100.0 * count);
            if (filled < 0)
                filled = 0;
            if (filled > count)
                filled = count;

            Brush active = RangeBrush ?? Brushes.LimeGreen;
            Brush idle = RangeBackgroundBrush ?? Brushes.LightGray;

            for (int i = 0; i < count; i++)
            {
                double angleDeg = -90 + (i + 0.5) * (360.0 / count);
                double angleRad = angleDeg * Math.PI / 180.0;
                double x = center + radius * Math.Cos(angleRad);
                double y = center + radius * Math.Sin(angleRad);

                var mark = new Border
                {
                    Width = 6.2,
                    Height = 15,
                    CornerRadius = new CornerRadius(1.6),
                    Background = i < filled ? active : idle,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = new RotateTransform(angleDeg + 90)
                };

                Canvas.SetLeft(mark, x - mark.Width / 2);
                Canvas.SetTop(mark, y - mark.Height / 2);
                Segments.Children.Add(mark);
            }
        }

    }



    /*
     * Gauge is drawn using an ArcSegment on a 100x100 fixed grid as coordinate system.
     * ArcSegment StartPoint will be top middle, adjusted by stroke thickness to keep within coordinate system.
     * ArcSegment Size determines the radius, adjusted by stroke thickness to keep within coordinate system.
     * ArcSegment Point determines the end of the segment, in our case the progress level 0-100 (0-360 degrees).
     * ArcSegment IsLargeArc determines whether the arc is 180 degrees or larger.
     * 
     */

    public class StrokeThicknessToStartPointConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            double thickness = (double)value;

            // Arc starts at top middle, offset by thickness vertically.
            return new Point(50, thickness / 2);
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class StrokeThicknessToSizeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            double thickness = (double)value;
            double xy = 50 - thickness / 2;

            // Arc has a radius of half of grid, minus half of stroke thickness.
            return new Size(xy, xy);
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class ValueAndSizeToPointConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            // Randomly it's throwing cast exception, wrap in try/catch to avoid designer errors.
            try
            {
                // Value is expected to be between 0 - 100.
                double value = (double)values[0];

                // Size of arc segment that determines radius x/y.
                Size size = (Size)values[1];

                // Convert to between 0 - 360.
                double angle = value / 100 * 360;

                // Adjust if 360 so arc segments gets drawn as a whole circle.
                if (angle == 360)
                    angle = 359.999;

                // Shift by 90 degrees so 0 starts at the top of the circle.
                angle = angle - 90;

                // Convert to radians.
                double angleRad = (Math.PI / 180.0) * angle;

                // Circle circumference point (center point x/y + radius * Cos/Sin(angleRad).
                double x = 50 + size.Width * Math.Cos(angleRad);
                double y = 50 + size.Height * Math.Sin(angleRad);

                return new Point(x, y);
            }
            catch
            {
                return new Point(0, 0);
            }
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class ValueToIsLargeArcConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            double current = (double)value;

            // Arc larger than 180 degrees requires IsLargeArc to be true.
            return current >= 50;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
