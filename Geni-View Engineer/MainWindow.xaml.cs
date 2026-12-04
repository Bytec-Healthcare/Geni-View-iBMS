using GeniView.Data.Hardware;
using GeniView.Engineer.Model;
using GeniView.Engineer.View;
using GeniView.Engineer.ViewModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace GeniView.Engineer
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window, IDisposable
    {
        private IAgentCommunicationServiceManager _serviceManager;

        public MainWindow(IAgentCommunicationServiceManager serviceManager)
        {
            InitializeComponent();

            this.Closed += (o, e) =>
              {
                  // To ensure app updater doesn't try to show dialog when update is available.
                  Dispose();
                  // The tray icon used to keep this process alive after the window closed,
                  // which held the dock and left the next launch with no live data.
                  Application.Current.Shutdown();
              };

            DeviceButtonList.Children.Clear();

            _serviceManager = serviceManager;

            _serviceManager.AgentCommunicationStatusChanged += (o, e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (_serviceManager.IsAgentCommunicationOpen)
                        PopulateDeviceButtonList();
                    else
                        ClearDeviceButtonList();
                });
            };

            _serviceManager.DeviceChanged += (o, e) =>
            {
                Dispatcher.Invoke(() => { UpdateDeviceButtonList(e); });
            };

            // Update UI if comms open, else do it in event.
            if (_serviceManager.IsAgentCommunicationOpen)
                PopulateDeviceButtonList();
        }

        public void Dispose()
        {
            ViewModel?.Dispose();
        }

        private void PopulateDeviceButtonList()
        {
            ClearDeviceButtonList();

            var devices = new List<Device>();

            try
            {
                devices = _serviceManager.SafeExecute(x => x.GetDevices()).ToList();
            }
            catch (Exception)
            {
            }

            if (devices?.Count() > 0)
            {
                foreach (var item in devices)
                {
                    MainMenuButton button = GenerateButtonForDevice(item);

                    DeviceButtonList.Children.Add(button);
                }
            }

            // Select a device if UI is empty (i.e. no other view is displayed).
            if (MainPanel.Child == null)
                SetDeviceSelection();
        }

        private void UpdateDeviceButtonList(DeviceChangedEventArgs<Device> info)
        {
            switch (info.EventType)
            {
                case DeviceChangedEventTypes.Attached:

                    MainMenuButton newButton = GenerateButtonForDevice(info.ChangedDevice);

                    DeviceButtonList.Children.Add(newButton);

                    // Select the new device if UI is empty (i.e. no other view is displayed).
                    if (MainPanel.Child == null)
                        SetDeviceSelection();

                    break;
                case DeviceChangedEventTypes.Detached:

                    MainMenuButton buttonToRemove = null;

                    // Find the corresponding button for the device.
                    foreach (var item in DeviceButtonList.Children)
                    {
                        var currentButton = item as MainMenuButton;
                        var currentButtonDevice = currentButton.Tag as Device;

                        if (currentButtonDevice.DevicePath == info.ChangedDevice.DevicePath)
                        {
                            buttonToRemove = currentButton;
                            break;
                        }
                    }

                    // Remove device view if the removed device is the active view.
                    // Also update device selection, only do this if "selection" is changed, i.e. selected device removed.
                    if (buttonToRemove.IsSelected)
                    {
                        ClearMainPanel();
                        SetDeviceSelection();
                    }

                    // Remove the button from list.
                    DeviceButtonList.Children.Remove(buttonToRemove);

                    break;
                default:
                    break;
            }
        }

        private void ClearDeviceButtonList()
        {
            // Clear main panel if one of the device was active view.
            foreach (var item in DeviceButtonList.Children)
            {
                if (((MainMenuButton)item).IsSelected)
                {
                    ClearMainPanel();
                    NoDeviceIndicator.Visibility = Visibility.Visible;

                    break;
                }
            }

            // Clear device button list.
            DeviceButtonList.Children.Clear();
        }

        private MainMenuButton GenerateButtonForDevice(Device device)
        {
            MainMenuButton button = new MainMenuButton()
            {
                Text = device.ToString(),
                Tag = device
            };

            button.Selected += (o, e) =>
            {
                var selectedDevice = button.Tag as Device;

                ClearMainPanel();
                MainPanel.Child = new DeviceInformation(selectedDevice);
            };

            return button;
        }

        private void SetDeviceSelection()
        {
            // If no device, show no device message. Else, select the first device.
            if (DeviceButtonList.Children.Count == 0)
            {
                NoDeviceIndicator.Visibility = Visibility.Visible;
            }
            else
            {
                var firstDeviceButton = DeviceButtonList.Children[0] as MainMenuButton;

                firstDeviceButton.IsSelected = true;

                var selectedDevice = firstDeviceButton.Tag as Device;

                ClearMainPanel();
                MainPanel.Child = new DeviceInformation(selectedDevice);
            }
        }

        /// <summary>
        /// Gets the view's ViewModel.
        /// </summary>
        public MainWindowViewModel ViewModel
        {
            get
            {
                return (MainWindowViewModel)LayoutRoot.DataContext;
            }
        }

        private void ClearMainPanel()
        {
            NoDeviceIndicator.Visibility = Visibility.Collapsed;

            if (MainPanel.Child != null)
            {
                ((IDisposable)MainPanel.Child).Dispose();
                MainPanel.Child = null;
            }
        }

        private void DeviceEventsButton_Select(object sender, EventArgs e)
        {
            ClearMainPanel();
            MainPanel.Child = new DeviceEvents();
        }

        private void DeviceLogsButton_Select(object sender, EventArgs e)
        {
            ClearMainPanel();
            MainPanel.Child = new DeviceLogs();
        }

        private void ChartsButton_Select(object sender, EventArgs e)
        {
            ClearMainPanel();
            MainPanel.Child = new DeviceCharts();
        }

        private void SettingsButton_Selected(object sender, EventArgs e)
        {
            ClearMainPanel();
            MainPanel.Child = new View.ApplicationSettings();
        }

        private void AboutButton_Select(object sender, EventArgs e)
        {
            ClearMainPanel();
            MainPanel.Child = new About();
        }

        private void MenuItem_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            // Need a way to keep background tasks running, etc.
            Application.Current.Shutdown();
        }
    }
}
