using GeniView.Engineer.ViewModel;
using System;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for DeviceLogs.xaml
    /// </summary>
    public partial class DeviceLogs : UserControl, IDisposable
    {
        public DeviceLogs()
        {
            InitializeComponent();
        }

        public void Dispose()
        {
            ViewModel.Dispose();
        }

        /// <summary>
        /// Gets the view's ViewModel.
        /// </summary>
        public DeviceLogsViewModel ViewModel
        {
            get
            {
                return (DeviceLogsViewModel)DataContext;
            }
        }
    }
}
