using GeniView.Data.Hardware;
using GeniView.Engineer.ViewModel;
using System;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for DeviceSummary.xaml
    /// </summary>
    public partial class DeviceSummary : UserControl, IDisposable
    {
        public DeviceSummary()
        {
            InitializeComponent();
        }

        public DeviceSummary(Device device) : this()
        {
            // This will start obtaining data.
            ViewModel.Device = device;
        }

        ~DeviceSummary()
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
        public DeviceInformationViewModel ViewModel
        {
            get
            {
                return (DeviceInformationViewModel)DataContext;
            }
        }
    }
}
