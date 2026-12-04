using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GeniView.Engineer.View
{
    public class HexChargeGauge : FrameworkElement
    {
        private static readonly Brush TrackBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE1, 0xE6, 0xED)));
        private static readonly Brush ChargeBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)));
        private static readonly Brush GlowBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x40, 0x22, 0xC5, 0x5E)));
        private static readonly Brush PercentBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x1C, 0x28, 0x34)));
        private static readonly Brush CaptionBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x6B, 0x7C, 0x8F)));

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                nameof(Value),
                typeof(double),
                typeof(HexChargeGauge),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty CaptionProperty =
            DependencyProperty.Register(
                nameof(Caption),
                typeof(string),
                typeof(HexChargeGauge),
                new FrameworkPropertyMetadata("Charge", FrameworkPropertyMetadataOptions.AffectsRender));

        public double Value
        {
            get { return (double)GetValue(ValueProperty); }
            set { SetValue(ValueProperty, value); }
        }

        public string Caption
        {
            get { return (string)GetValue(CaptionProperty); }
            set { SetValue(CaptionProperty, value); }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            double side = 188;
            if (!double.IsInfinity(availableSize.Width))
                side = Math.Min(side, Math.Max(0, availableSize.Width));
            if (!double.IsInfinity(availableSize.Height))
                side = Math.Min(side, Math.Max(0, availableSize.Height));

            return new Size(side, side);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            double width = ActualWidth;
            double height = ActualHeight;
            if (width < 8 || height < 8)
                return;

            double value = Value;
            if (double.IsNaN(value) || double.IsInfinity(value))
                value = 0;
            value = Math.Max(0, Math.Min(100, value));

            double side = Math.Min(width, height);
            double thickness = Math.Max(4.5, side * 0.052);
            double pad = (thickness * 1.7) + 2;
            double radius = (side / 2) - pad;
            if (radius < 12)
                return;

            var center = new Point(width / 2, height / 2);
            var hexagon = CreateHexagon(center, radius);
            double length = 6 * radius;

            var trackPen = new Pen(TrackBrush, thickness)
            {
                LineJoin = PenLineJoin.Round,
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            drawingContext.DrawGeometry(null, trackPen, hexagon);

            if (value > 0.5)
            {
                DrawChargeStroke(drawingContext, hexagon, GlowBrush, thickness * 1.55, length, value);
                DrawChargeStroke(drawingContext, hexagon, ChargeBrush, thickness, length, value);
            }

            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            string percentText = string.Format(CultureInfo.CurrentCulture, "{0:F0}%", value);
            double percentSize = radius * 0.50;
            double captionSize = radius * 0.20;
            var percent = CreateText(percentText, percentSize, FontWeights.SemiBold, PercentBrush, pixelsPerDip);
            var caption = CreateText(string.IsNullOrWhiteSpace(Caption) ? "Charge" : Caption, captionSize, FontWeights.Normal, CaptionBrush, pixelsPerDip);

            double blockHeight = percent.Height + caption.Height + 2;
            double textTop = center.Y - (blockHeight / 2);
            drawingContext.DrawText(percent, new Point(center.X - (percent.Width / 2), textTop));
            drawingContext.DrawText(caption, new Point(center.X - (caption.Width / 2), textTop + percent.Height + 2));
        }

        private static void DrawChargeStroke(DrawingContext drawingContext, Geometry geometry, Brush brush, double thickness, double length, double value)
        {
            double units = length / thickness;
            double filled = units * (value / 100.0);
            double gap = Math.Max(0, units - filled);
            DashStyle dash = null;
            if (gap > 0.05)
            {
                dash = new DashStyle(new[] { filled, gap }, filled + (gap / 2.0));
                dash.Freeze();
            }

            var pen = new Pen(brush, thickness)
            {
                LineJoin = PenLineJoin.Round,
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                DashCap = PenLineCap.Round,
                DashStyle = dash
            };
            drawingContext.DrawGeometry(null, pen, geometry);
        }

        private static StreamGeometry CreateHexagon(Point center, double radius)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                var points = new Point[6];
                for (int i = 0; i < 6; i++)
                {
                    double angle = (-Math.PI / 2) + (i * Math.PI / 3);
                    points[i] = new Point(
                        center.X + (radius * Math.Cos(angle)),
                        center.Y + (radius * Math.Sin(angle)));
                }

                context.BeginFigure(points[0], false, true);
                context.PolyLineTo(new[] { points[1], points[2], points[3], points[4], points[5] }, true, true);
            }

            geometry.Freeze();
            return geometry;
        }

        private static FormattedText CreateText(string text, double size, FontWeight weight, Brush brush, double pixelsPerDip)
        {
            return new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
                size,
                brush,
                pixelsPerDip);
        }

        private static Brush Freeze(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
