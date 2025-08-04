using GeniView.Data.Hardware;
using GeniView.Engineer.Model;
using NLog;
using System;
using System.Linq;
using System.Windows.Media.Imaging;

namespace GeniView.Engineer.Service
{
    public class SystemTrayIconManagerService
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private Model.IAgentCommunicationServiceManager _serviceManager;
        private ISystemTrayIconService _systemTrayIconService;

        private string _currentIconUrl = null;
        private string _currentToolTip = null;

        private const int LEVEL_THRESHOLD = 10;

        private const string DEFAULT_ICON = @"pack://application:,,,/Resources/gv_icon.ico";

        private readonly string[] _batteryChargingIconUrls =
        {
            @"pack://application:,,,/Resources/Battery/battery_charging_001.ico",
            @"pack://application:,,,/Resources/Battery/battery_charging_002.ico",
            @"pack://application:,,,/Resources/Battery/battery_charging_003.ico",
            @"pack://application:,,,/Resources/Battery/battery_charging_004.ico",
            @"pack://application:,,,/Resources/Battery/battery_charging_005.ico",
        };

        private readonly string[] _batteryDischaringIconUrls =
        {
            @"pack://application:,,,/Resources/Battery/battery_discharging_001.ico",
            @"pack://application:,,,/Resources/Battery/battery_discharging_002.ico",
            @"pack://application:,,,/Resources/Battery/battery_discharging_003.ico",
            @"pack://application:,,,/Resources/Battery/battery_discharging_004.ico",
            @"pack://application:,,,/Resources/Battery/battery_discharging_005.ico",
        };

        public SystemTrayIconManagerService(Model.IAgentCommunicationServiceManager serviceManager, ISystemTrayIconService systemTrayIconService)
        {
            _serviceManager = serviceManager;
            _serviceManager.AgentCommunicationStatusChanged += _serviceManager_AgentCommunicationStatusChanged;
            _serviceManager.DeviceChanged += _serviceManager_DeviceChanged;
            _serviceManager.AgentDeviceDataAvailable += _serviceManager_AgentDeviceDataAvailable;

            _systemTrayIconService = systemTrayIconService;

            SetSystemTrayIconDefaults();
        }

        private void _serviceManager_AgentCommunicationStatusChanged(object sender, EventArgs e)
        {
            App.Current.Dispatcher.Invoke(() => SetSystemTrayIconDefaults());
        }

        private void _serviceManager_DeviceChanged(object sender, DeviceChangedEventArgs<Device> e)
        {
            App.Current.Dispatcher.Invoke(() =>
            {
                SetSystemTrayIconFromDeviceData(e.AllDevices.FirstOrDefault());
            });
        }

        private void _serviceManager_AgentDeviceDataAvailable(object sender, Device e)
        {
            App.Current.Dispatcher.Invoke(() =>
            {
                SetSystemTrayIconFromDeviceData(e);
            });
        }

        private void Initialize()
        {
            SetSystemTrayIconDefaults();
        }

        private void SetSystemTrayIconDefaults()
        {
            SetIcon(DEFAULT_ICON);
            SetToolTip(App.APP_TITLE);
        }

        private void SetSystemTrayIconFromDeviceData(Device device)
        {
            try
            {
                if (device == null || device.AgentDeviceLog == null)
                    throw new Exception("Device does not have valid data.");

                int deviceCapacity = device.AgentDeviceLog.DeviceCapacity;
                bool? isExternalPowerInputApplied = device.AgentDeviceLog.IsExternalPowerInputApplied;

                string newIconUri = null;

                int deviceCapacityIndex = 0;

                if (deviceCapacity >= 100 - LEVEL_THRESHOLD)
                    deviceCapacityIndex = 4;
                else if (deviceCapacity >= 75 - LEVEL_THRESHOLD)
                    deviceCapacityIndex = 3;
                else if (deviceCapacity >= 50 - LEVEL_THRESHOLD)
                    deviceCapacityIndex = 2;
                else if (deviceCapacity >= 25 - LEVEL_THRESHOLD)
                    deviceCapacityIndex = 1;
                else
                    deviceCapacityIndex = 0;

                if (isExternalPowerInputApplied == true)
                    newIconUri = _batteryChargingIconUrls[deviceCapacityIndex];
                else
                    newIconUri = _batteryDischaringIconUrls[deviceCapacityIndex];

                SetIcon(newIconUri);
                SetToolTip($"{App.APP_TITLE} - Device Capacity: {deviceCapacity}%");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to set System Tray Icon based on Device data.");

                // Revert to default.
                SetSystemTrayIconDefaults();
            }
        }

        private void SetIcon(string uri)
        {
            try
            {
                // Only set if new icon.
                if (uri != _currentIconUrl)
                {
                    _currentIconUrl = uri;

                    // Create the source
                    BitmapImage newIcon = new BitmapImage(new Uri(uri));

                    _systemTrayIconService.SetIcon(newIcon);
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to set System Tray Icon.");
            }
        }

        private void SetToolTip(string text)
        {
            try
            {
                // Only set if new icon.
                if (text != _currentToolTip)
                {
                    _currentToolTip = text;

                    _systemTrayIconService.SetToolTip(text);
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to set System Tray ToolTip.");
            }
        }
    }
}
