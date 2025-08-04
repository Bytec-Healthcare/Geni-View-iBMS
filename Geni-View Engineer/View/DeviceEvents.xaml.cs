using GeniView.Engineer.ViewModel;
using System;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for DeviceEvents.xaml
    /// </summary>
    public partial class DeviceEvents : UserControl, IDisposable
    {
        public DeviceEvents()
        {
            InitializeComponent();
        }
        public void Dispose()
        {
            // Need to clean all external refs, otherwise destructor doesn't get called (mem leak).
            ViewModel.Dispose();
        }

        /// <summary>
        /// Gets the view's ViewModel.
        /// </summary>
        public DeviceEventsViewModel ViewModel
        {
            get
            {
                return (DeviceEventsViewModel)DataContext;
            }
        }
    }
}