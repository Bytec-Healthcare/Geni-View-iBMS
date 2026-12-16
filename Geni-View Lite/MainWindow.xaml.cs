using CommonServiceLocator;
using GeniView.Data.Hardware;
using GeniView.Engineer.Model;
using GeniView.Engineer.ViewModel;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace GeniView.Lite
{
    public partial class MainWindow : Window
    {
        private static readonly Logger Log = LogManager.GetCurrentClassLogger();

        private readonly IAgentCommunicationServiceManager _serviceManager;
        private readonly DeviceInformationViewModel _deviceViewModel;
        private readonly DispatcherTimer _deviceRefresh;
        private string _shownPath;
        private string _dockListKey;

        public MainWindow(IAgentCommunicationServiceManager serviceManager)
        {
            InitializeComponent();

            _serviceManager = serviceManager;
            _deviceViewModel = ServiceLocator.Current.GetInstance<DeviceInformationViewModel>();
            Overview.DataContext = _deviceViewModel;
            _serviceManager.AgentCommunicationStatusChanged += (sender, args) => Dispatcher.BeginInvoke(new Action(RefreshDevices));
            _serviceManager.DeviceChanged += (sender, args) => Dispatcher.BeginInvoke(new Action(RefreshDevices));

            _deviceRefresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _deviceRefresh.Tick += (sender, args) => RefreshDevices();
            _deviceRefresh.Start();

            RefreshDevices();
        }

        private void RefreshDevices()
        {
            if (!_serviceManager.IsAgentCommunicationOpen)
            {
                if (_shownPath != null || Overview.Visibility == Visibility.Visible)
                    ClearDevices();
                return;
            }

            List<Device> devices;
            try
            {
                devices = _serviceManager.SafeExecute(x => x.GetDevices()).Where(device => device != null).ToList();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "The dock list could not be read.");
                return;
            }

            string key = string.Join("|", devices.Select(device => device.DevicePath + "=" + device.SerialNumber));
            if (key != _dockListKey)
            {
                _dockListKey = key;
                Log.Info("Dock list has {0} device(s).", devices.Count);
            }

            Device next = null;
            if (_shownPath != null)
                next = devices.FirstOrDefault(device => device.DevicePath == _shownPath);
            if (next == null && devices.Count > 0)
                next = devices[0];

            if (next == null)
            {
                if (_shownPath != null || Overview.Visibility == Visibility.Visible)
                    ShowNoDevice();
                return;
            }

            Device shown = _deviceViewModel.Device;
            bool sameDock = shown != null
                && shown.DevicePath == next.DevicePath
                && shown.SerialNumber == next.SerialNumber;
            if (sameDock && (Overview.Visibility == Visibility.Visible || AboutPage.Visibility == Visibility.Visible))
                return;

            if (AboutPage.Visibility == Visibility.Visible)
            {
                ApplyDevice(next);
                return;
            }

            ShowDevice(next);
        }

        private void ClearDevices()
        {
            _dockListKey = string.Empty;
            ShowNoDevice();
        }

        private void ApplyDevice(Device device)
        {
            _shownPath = device.DevicePath;
            _deviceViewModel.Device = device;
            ReplaceBatteries(device);
            Log.Info("Showing dock {0}.", device.SerialNumber);
        }

        private void ShowDevice(Device device)
        {
            ApplyDevice(device);
            NoDevice.Visibility = Visibility.Collapsed;
            AboutPage.Visibility = Visibility.Collapsed;
            Overview.Visibility = Visibility.Visible;
        }

        private void ReplaceBatteries(Device device)
        {
            if (_deviceViewModel.Batteries != null)
            {
                foreach (BatteryInformationViewModel bay in _deviceViewModel.Batteries.ToList())
                    bay.Dispose();
            }

            if (device == null || device.AgentDeviceLog == null || device.AgentDeviceLog.BayData == null)
            {
                _deviceViewModel.Batteries = null;
                return;
            }

            IDialogService dialogs = ServiceLocator.Current.GetInstance<IDialogService>();
            IAuthenticationService authentication = ServiceLocator.Current.GetInstance<IAuthenticationService>();
            ObservableCollection<BatteryInformationViewModel> batteries = new ObservableCollection<BatteryInformationViewModel>();
            foreach (DeviceBay bay in device.AgentDeviceLog.BayData)
            {
                BatteryInformationViewModel viewModel = new BatteryInformationViewModel(_serviceManager, dialogs, authentication);
                viewModel.Device = device;
                viewModel.Bay = bay.Bay;
                viewModel.DeviceBay = bay;
                viewModel.IsDeviceBayEmpty = !bay.IsBatteryPresent;
                batteries.Add(viewModel);
            }

            _deviceViewModel.BayCount = device.DeviceSettings == null ? (int?)null : device.DeviceSettings.Bays;
            _deviceViewModel.Batteries = batteries;
        }

        private void ShowNoDevice()
        {
            _shownPath = null;
            _deviceViewModel.Device = null;
            ReplaceBatteries(null);
            Overview.Visibility = Visibility.Collapsed;
            AboutPage.Visibility = Visibility.Collapsed;
            NoDevice.Visibility = Visibility.Visible;
        }

        private void SummaryBody_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            double side = Math.Floor(SummaryBody.ActualHeight);
            if (side < 1)
                return;
            if (Math.Abs(SummaryRing.Width - side) < 0.5 && Math.Abs(SummaryRing.Height - side) < 0.5)
                return;
            SummaryRing.Width = side;
            SummaryRing.Height = side;
        }

        private void AboutButton_Click(object sender, RoutedEventArgs e)
        {
            if (AboutPage.Visibility == Visibility.Visible)
                CloseAbout();
            else
                OpenAbout();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            CloseAbout();
        }

        private void HomeButton_Click(object sender, RoutedEventArgs e)
        {
            if (AboutPage.Visibility == Visibility.Visible)
                CloseAbout();
        }

        private void OpenAbout()
        {
            Overview.Visibility = Visibility.Collapsed;
            NoDevice.Visibility = Visibility.Collapsed;
            AboutPage.Visibility = Visibility.Visible;
        }

        private void CloseAbout()
        {
            AboutPage.Visibility = Visibility.Collapsed;
            if (_deviceViewModel.Device != null)
                Overview.Visibility = Visibility.Visible;
            else
                NoDevice.Visibility = Visibility.Visible;
        }
    }
}
