using GeniView.Data.Hardware;
using GeniView.Engineer.ViewModel;
using System;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for DeviceInformation.xaml
    /// </summary>
    public partial class DeviceInformation : UserControl, IDisposable
    {
        public DeviceInformation()
        {
            InitializeComponent();
        }

        public DeviceInformation(Device device) : this()
        {
            // This will start obtaining data.
            ViewModel.Device = device;
        }

        ~DeviceInformation()
        {
            System.Diagnostics.Debug.WriteLine(this.ToString() + " destructor called.");
        }

        public void Dispose()
        {
            // Clean device summary.
            if (DeviceSummary.Child != null)
            {
                ((IDisposable)DeviceSummary.Child).Dispose();
                DeviceSummary.Child = null;
            }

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
