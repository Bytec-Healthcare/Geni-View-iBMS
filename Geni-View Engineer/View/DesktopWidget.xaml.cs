using GeniView.Data.Hardware;
using GeniView.Engineer.Model;
using GeniView.Engineer.ViewModel;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for DesktopWidget.xaml
    /// </summary>
    public partial class DesktopWidget : UserControl, IDisposable
    {
        private IAgentCommunicationServiceManager _serviceManager;

        public DesktopWidget(IAgentCommunicationServiceManager serviceManager)
        {
            InitializeComponent();

            _serviceManager = serviceManager;

            _serviceManager.AgentCommunicationStatusChanged += (o, e) =>
            {
                Dispatcher.Invoke(() => GetDevicesAndUpdateUI());
            };

            _serviceManager.DeviceChanged += (o, e) =>
            {
                Dispatcher.Invoke(() => UpdateUI(e.AllDevices.FirstOrDefault()));
            };

            // Update UI if comms open, else do it in event.
            if (_serviceManager.IsAgentCommunicationOpen)
                GetDevicesAndUpdateUI();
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

        private void GetDevicesAndUpdateUI()
        {
            Device device = null;

            try
            {
                device = _serviceManager.SafeExecute(x => x.GetDevices().FirstOrDefault());
            }
            catch (Exception)
            {
            }

            UpdateUI(device);
        }

        private void UpdateUI(Device device)
        {
            ViewModel.Device = device;

            if (ViewModel.Device == null)
                NoDeviceIndicator.Visibility = Visibility.Visible;
            else
                NoDeviceIndicator.Visibility = Visibility.Collapsed;
        }
    }
}
