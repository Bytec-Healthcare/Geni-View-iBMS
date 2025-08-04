using GeniView.Data.Hardware;
using GeniView.Engineer.ViewModel;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for BatteryGauge.xaml
    /// </summary>
    public partial class BatteryGauge : UserControl
    {
        public BatteryGauge()
        {
            InitializeComponent();

            BatteryLevel = 11;
        }

        private void SetBatteryLevelVisualState()
        {
            // Play animation when battery is critical and no AC power.
            double value = BatteryLevel;
            double criticial = BatteryLevelCriticalThreshhold;
            BatteryStates status = BatteryStatus;

            if (value <= criticial)
            {
                if (status == BatteryStates.Charging || status == BatteryStates.IdlePluggedIn)
                    VisualStateManager.GoToState(this, "Normal", this.IsVisible);
                else
                    VisualStateManager.GoToState(this, "Critical", this.IsVisible);
            }
            else
            {
                VisualStateManager.GoToState(this, "Normal", this.IsVisible);
            }
        }

        [Description("Gets or sets the battery gauge title."), Category("BatteryGauge")]
        public string BatteryTitle
        {
            get { return (string)GetValue(BatteryTitleProperty); }
            set { SetValue(BatteryTitleProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryTitle.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatteryTitleProperty =
            DependencyProperty.Register("BatteryTitle", typeof(string), typeof(BatteryGauge), new PropertyMetadata("Battery"));


        [Description("Gets or sets the battery gauge title visibility."), Category("BatteryGauge")]
        public Visibility BatteryTitleVisibility
        {
            get { return (Visibility)GetValue(BatteryTitleVisibilityProperty); }
            set { SetValue(BatteryTitleVisibilityProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryTitleVisibility.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatteryTitleVisibilityProperty =
            DependencyProperty.Register("BatteryTitleVisibility", typeof(Visibility), typeof(BatteryGauge), new PropertyMetadata(Visibility.Visible));

        [Description("Gets or sets the battery gauge subtitle."), Category("BatteryGauge")]
        public string BatterySubtitle
        {
            get { return (string)GetValue(BatterySubtitleProperty); }
            set { SetValue(BatterySubtitleProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryTitle.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatterySubtitleProperty =
            DependencyProperty.Register("BatterySubtitle", typeof(string), typeof(BatteryGauge), new PropertyMetadata("Battery"));


        [Description("Gets or sets the battery gauge subtitle visibility."), Category("BatteryGauge")]
        public Visibility BatterySubtitleVisibility
        {
            get { return (Visibility)GetValue(BatterySubtitleVisibilityProperty); }
            set { SetValue(BatterySubtitleVisibilityProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatterySubtitleVisibility.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatterySubtitleVisibilityProperty =
            DependencyProperty.Register("BatterySubtitleVisibility", typeof(Visibility), typeof(BatteryGauge), new PropertyMetadata(Visibility.Visible));


        [Description("Gets or sets the battery state. Cannot be used with DeviceState at the same time."), Category("BatteryGauge")]
        public BatteryStates BatteryStatus
        {
            get { return (BatteryStates)GetValue(BatteryStateProperty); }
            set { SetValue(BatteryStateProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryStatus.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatteryStateProperty =
            DependencyProperty.Register("BatteryStatus", typeof(BatteryStates), typeof(BatteryGauge),
                                        new PropertyMetadata(BatteryStates.Unknown,
                                                             (d, e) =>
                                                             {
                                                                 VisualStateManager.GoToState((BatteryGauge)d, e.NewValue.ToString(), ((BatteryGauge)d).IsVisible);

                                                                 ((BatteryGauge)d).SetBatteryLevelVisualState();
                                                             }));

        [Description("Gets or sets the device state (systemwide battery state). Cannot be used with BatteryStatus at the same time."), Category("BatteryGauge")]
        public DeviceDisplayStates DeviceState
        {
            get { return (DeviceDisplayStates)GetValue(DeviceStateProperty); }
            set { SetValue(DeviceStateProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryStatus.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty DeviceStateProperty =
            DependencyProperty.Register("DeviceState", typeof(DeviceDisplayStates), typeof(BatteryGauge),
                                        new PropertyMetadata(DeviceDisplayStates.Unknown,
                                                             (d, e) =>
                                                             {
                                                                 VisualStateManager.GoToState((BatteryGauge)d, e.NewValue.ToString(), ((BatteryGauge)d).IsVisible);
                                                             }));


        [Description("Gets or sets whether to show or hide the Power Indicator Ring."), Category("BatteryGauge")]
        public bool IsPowerRingVisible
        {
            get { return (bool)GetValue(IsPowerRingVisibleProperty); }
            set { SetValue(IsPowerRingVisibleProperty, value); }
        }

        // Using a DependencyProperty as the backing store for IsPowerRingVisible.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty IsPowerRingVisibleProperty =
            DependencyProperty.Register("IsPowerRingVisible", typeof(bool), typeof(BatteryGauge), new PropertyMetadata(true));


        [Description("Gets or sets the value of the battery level. Must be between 0 and 100."), Category("BatteryGauge")]
        public double BatteryLevel
        {
            get { return (double)GetValue(BatteryLevelProperty); }
            set { SetValue(BatteryLevelProperty, value); }
        }

        // Using a DependencyProperty as the backing store for Value.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatteryLevelProperty =
            DependencyProperty.Register("BatteryLevel", typeof(double), typeof(BatteryGauge),
                                                        new PropertyMetadata(0.0,
                                                             (d, e) =>
                                                             {
                                                                 ((BatteryGauge)d).SetBatteryLevelVisualState();
                                                             }));


        [Description("Gets or sets the value of the battery level that is considered low."), Category("BatteryGauge")]
        public double BatteryLevelLowThreshhold
        {
            get { return (double)GetValue(BatteryLevelLowThreshholdProperty); }
            set { SetValue(BatteryLevelLowThreshholdProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryLevelLowThreshhold.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatteryLevelLowThreshholdProperty =
            DependencyProperty.Register("BatteryLevelLowThreshhold", typeof(double), typeof(BatteryGauge),
                                        new PropertyMetadata(20.0, null,
                                                             (d, v) =>
                                                             {
                                                                 // Coerce value between 0-100.
                                                                 var value = (double)v;
                                                                 if (value > 100)
                                                                     value = 100;
                                                                 else if (value < 0)
                                                                     value = 0;

                                                                 var criticial = (double)d.GetValue(BatteryLevelCriticalThreshholdProperty);
                                                                 if (value < criticial)
                                                                     value = criticial;

                                                                 return value;
                                                             }));


        [Description("Gets or sets the value of the battery level that is considered critically low."), Category("BatteryGauge")]
        public double BatteryLevelCriticalThreshhold
        {
            get { return (double)GetValue(BatteryLevelCriticalThreshholdProperty); }
            set { SetValue(BatteryLevelCriticalThreshholdProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryLevelCriticalThreshhold.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatteryLevelCriticalThreshholdProperty =
            DependencyProperty.Register("BatteryLevelCriticalThreshhold", typeof(double), typeof(BatteryGauge),
                                        new PropertyMetadata(5.0,
                                                             (d, e) =>
                                                             {
                                                                 ((BatteryGauge)d).SetBatteryLevelVisualState();
                                                             },
                                                             (d, v) =>
                                                             {
                                                                 // Coerce value between 0-100.
                                                                 var value = (double)v;
                                                                 if (value > 100)
                                                                     value = 100;
                                                                 else if (value < 0)
                                                                     value = 0;

                                                                 var low = (double)d.GetValue(BatteryLevelLowThreshholdProperty);
                                                                 if (value > low)
                                                                     value = low;

                                                                 return value;
                                                             }));



        public Brush BatteryNormalBrush
        {
            get { return (Brush)GetValue(BatteryNormalBrushProperty); }
            set { SetValue(BatteryNormalBrushProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryNormalBrush.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatteryNormalBrushProperty =
            DependencyProperty.Register("BatteryNormalBrush", typeof(Brush), typeof(BatteryGauge),
                                        new PropertyMetadata(new SolidColorBrush(Color.FromArgb(0xFF, 0x8F, 0xCD, 0x3E))));


        public Brush BatteryLowBrush
        {
            get { return (Brush)GetValue(BatteryLowBrushProperty); }
            set { SetValue(BatteryLowBrushProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryLowBrush.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatteryLowBrushProperty =
            DependencyProperty.Register("BatteryLowBrush", typeof(Brush), typeof(BatteryGauge),
                                        new PropertyMetadata(new SolidColorBrush(Color.FromArgb(0xFF, 0xFF, 0xA5, 0x00))));


        public Brush BatteryCriticalBrush
        {
            get { return (Brush)GetValue(BatteryCriticalBrushProperty); }
            set { SetValue(BatteryCriticalBrushProperty, value); }
        }

        // Using a DependencyProperty as the backing store for BatteryCriticalBrush.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty BatteryCriticalBrushProperty =
            DependencyProperty.Register("BatteryCriticalBrush", typeof(Brush), typeof(BatteryGauge),
                                        new PropertyMetadata(new SolidColorBrush(Color.FromArgb(0xFF, 0xD1, 0x36, 0x36))));

    }

    public class ValueToBrushConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            // Randomly it's throwing cast exception, wrap in try/catch to avoid designer errors.
            try
            {
                double value = (double)values[0];
                double low = (double)values[1];
                double critical = (double)values[2];
                Brush normalBrush = (Brush)values[3];
                Brush lowBrush = (Brush)values[4];
                Brush criticalBrush = (Brush)values[5];

                if (value > low)
                    return normalBrush;
                else if (value <= critical)
                    return criticalBrush;
                else
                    return lowBrush;
            }
            catch
            {
                return new SolidColorBrush();
            }
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
