using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GeniView.Lite
{
    public class ChargeRing : FrameworkElement
    {
        private static readonly Brush NavyBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x1E, 0x4D, 0x6B)));
        private static readonly Brush TrackBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE4, 0xE7, 0xEB)));
        private static readonly Brush ChargeBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)));
        private static readonly Brush PercentBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x1C, 0x28, 0x34)));
        private static readonly Brush CaptionBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x6B, 0x7C, 0x8F)));

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                nameof(Value),
                typeof(double),
                typeof(ChargeRing),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty IsChargingProperty =
            DependencyProperty.Register(
                nameof(IsCharging),
                typeof(bool),
                typeof(ChargeRing),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, OnIsChargingChanged));

        private bool _pulsing;
        private double _pulse;

        public ChargeRing()
        {
            Loaded += (sender, args) =>
            {
                if (IsCharging)
                    StartPulse();
            };
            Unloaded += (sender, args) => StopPulse();
        }

        public double Value
        {
            get { return (double)GetValue(ValueProperty); }
            set { SetValue(ValueProperty, value); }
        }

        public bool IsCharging
        {
            get { return (bool)GetValue(IsChargingProperty); }
            set { SetValue(IsChargingProperty, value); }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            double side = 168;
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
            var center = new Point(width / 2, height / 2);
            double outerRadius = (side / 2) - 1.5;
            double outerThickness = Math.Max(3, side * 0.045);
            double trackThickness = Math.Max(10, side * 0.115);
            double trackRadius = outerRadius - outerThickness - (trackThickness / 2) - (side * 0.012);

            drawingContext.DrawEllipse(null, new Pen(NavyBrush, outerThickness), center, outerRadius - (outerThickness / 2), outerRadius - (outerThickness / 2));

            double innerRadius = trackRadius - (trackThickness / 2);
            double bandRadius = trackRadius + (trackThickness / 2);
            const int segmentCount = 10;
            const double segmentShare = 10.0;
            const double gapDegrees = 3.5;
            double segmentSweep = (360.0 / segmentCount) - gapDegrees;
            for (int index = 0; index < segmentCount; index++)
            {
                double start = -90.0 + (index * (360.0 / segmentCount)) + (gapDegrees / 2.0);
                drawingContext.DrawGeometry(TrackBrush, null, RingSector(center, innerRadius, bandRadius, start, segmentSweep));

                double filled = (value - (index * segmentShare)) / segmentShare;
                if (filled <= 0)
                    continue;
                if (filled > 1)
                    filled = 1;
                double chargeSweep = segmentSweep * filled;
                if (chargeSweep < 0.6)
                    continue;
                drawingContext.DrawGeometry(ChargeBrush, null, RingSector(center, innerRadius, bandRadius, start, chargeSweep));
            }

            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var percent = CreateText(string.Format(CultureInfo.CurrentCulture, "{0:F0}%", value), side * 0.20, FontWeights.Bold, PercentBrush, pixelsPerDip);
            string captionText = IsCharging ? "Charging" : "Charge";
            var caption = CreateText(captionText, side * 0.085, FontWeights.Normal, CaptionBrush, pixelsPerDip);
            double boltSide = side * 0.11;
            double boltWidth = boltSide * 0.62;
            double boltGap = side * 0.018;
            double captionRowWidth = caption.Width;
            double captionRowHeight = caption.Height;
            if (IsCharging)
            {
                captionRowWidth += boltWidth + boltGap;
                captionRowHeight = Math.Max(caption.Height, boltSide);
            }

            double blockHeight = percent.Height + captionRowHeight - 1;
            double textTop = center.Y - (blockHeight / 2);
            drawingContext.DrawText(percent, new Point(center.X - (percent.Width / 2), textTop));

            double rowTop = textTop + percent.Height - 1;
            double rowLeft = center.X - (captionRowWidth / 2);
            if (IsCharging)
            {
                double pulse = 0.4 + (0.6 * (0.5 + (0.5 * Math.Sin(_pulse))));
                var boltBounds = new Rect(rowLeft, rowTop + ((captionRowHeight - boltSide) / 2), boltWidth, boltSide);
                drawingContext.PushOpacity(pulse);
                drawingContext.DrawGeometry(ChargeBrush, null, LightningBolt(boltBounds));
                drawingContext.Pop();
                rowLeft += boltWidth + boltGap;
            }

            drawingContext.DrawText(caption, new Point(rowLeft, rowTop + ((captionRowHeight - caption.Height) / 2)));
        }

        private static void OnIsChargingChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            var ring = (ChargeRing)sender;
            if ((bool)args.NewValue)
                ring.StartPulse();
            else
                ring.StopPulse();
        }

        private void StartPulse()
        {
            if (_pulsing)
                return;
            _pulsing = true;
            CompositionTarget.Rendering += OnPulseFrame;
        }

        private void StopPulse()
        {
            if (!_pulsing)
                return;
            _pulsing = false;
            CompositionTarget.Rendering -= OnPulseFrame;
        }

        private void OnPulseFrame(object sender, EventArgs args)
        {
            _pulse += 0.08;
            if (_pulse > Math.PI * 2)
                _pulse -= Math.PI * 2;
            InvalidateVisual();
        }

        private static Geometry LightningBolt(Rect bounds)
        {
            double x0 = bounds.X;
            double y0 = bounds.Y;
            double w = bounds.Width;
            double h = bounds.Height;
            var bolt = new StreamGeometry();
            using (StreamGeometryContext context = bolt.Open())
            {
                context.BeginFigure(new Point(x0 + (w * 0.55), y0), true, true);
                context.LineTo(new Point(x0 + (w * 0.05), y0 + (h * 0.56)), true, false);
                context.LineTo(new Point(x0 + (w * 0.48), y0 + (h * 0.56)), true, false);
                context.LineTo(new Point(x0 + (w * 0.30), y0 + h), true, false);
                context.LineTo(new Point(x0 + w, y0 + (h * 0.38)), true, false);
                context.LineTo(new Point(x0 + (w * 0.52), y0 + (h * 0.38)), true, false);
            }
            bolt.Freeze();
            return bolt;
        }

        private static Geometry RingSector(Point center, double innerRadius, double outerRadius, double startDegrees, double sweepDegrees)
        {
            Point outerStart = PointOnCircle(center, outerRadius, startDegrees);
            Point outerEnd = PointOnCircle(center, outerRadius, startDegrees + sweepDegrees);
            Point innerEnd = PointOnCircle(center, innerRadius, startDegrees + sweepDegrees);
            Point innerStart = PointOnCircle(center, innerRadius, startDegrees);
            bool largeArc = sweepDegrees > 180;
            var sector = new StreamGeometry();
            using (StreamGeometryContext context = sector.Open())
            {
                context.BeginFigure(outerStart, true, true);
                context.ArcTo(outerEnd, new Size(outerRadius, outerRadius), 0, largeArc, SweepDirection.Clockwise, true, false);
                context.LineTo(innerEnd, true, false);
                context.ArcTo(innerStart, new Size(innerRadius, innerRadius), 0, largeArc, SweepDirection.Counterclockwise, true, false);
            }
            sector.Freeze();
            return sector;
        }

        private static Point PointOnCircle(Point center, double radius, double degrees)
        {
            double radians = degrees * Math.PI / 180.0;
            return new Point(center.X + (radius * Math.Cos(radians)), center.Y + (radius * Math.Sin(radians)));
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
