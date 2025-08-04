using GeniView.Data.Hardware;
using GeniView.Engineer.ViewModel;
using System;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for BatterySummary.xaml
    /// </summary>
    public partial class BatterySummary : UserControl, IDisposable
    {
        public BatterySummary()
        {
            InitializeComponent();
        }

        public BatterySummary(Device device, int bay) : this()
        {
            ViewModel.Device = device;
            ViewModel.Bay = bay;
        }

        ~BatterySummary()
        {
            System.Diagnostics.Debug.WriteLine(this.ToString() + " destructor called.");
        }

        public void Dispose()
        {
            // Need to clean all external refs, otherwise destructor doesn't get called (mem leak).
            ViewModel.Dispose();
        }

        /// <summary>
        /// Gets the view's ViewModel.
        /// </summary>
        public BatteryInformationViewModel ViewModel
        {
            get
            {
                return (BatteryInformationViewModel)DataContext;
            }
        }
    }
}
