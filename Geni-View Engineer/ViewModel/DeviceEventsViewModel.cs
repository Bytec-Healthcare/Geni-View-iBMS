using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Data;
using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Hardware.Service.Repository;
using GeniView.Engineer.Model;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace GeniView.Engineer.ViewModel
{
    public class DeviceEventsViewModel : ViewModelBase, IDisposable
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private IAgentCommunicationServiceManager _serviceManager;
        private IDialogService _dialogService;

        public DeviceEventsViewModel(IAgentCommunicationServiceManager serviceManager, IDialogService dialogService)
        {
            if (IsInDesignMode)
            {
                // Code runs in Blend --> create design time data.
#if DEBUG

#endif
            }
            else
            {
                // Code runs "for real"

                _serviceManager = serviceManager;
                _serviceManager.AgentCommunicationStatusChanged += _serviceManager_AgentCommunicationStatusChanged;
                _dialogService = dialogService;

                Initialize();
            }
        }

        public void Dispose()
        {
            System.Diagnostics.Debug.WriteLine("DeviceEventsViewModel disposing...");

            if (_serviceManager != null)
            {
                _serviceManager.AgentCommunicationStatusChanged -= _serviceManager_AgentCommunicationStatusChanged;
                _serviceManager = null;
            }
        }

        private void _serviceManager_AgentCommunicationStatusChanged(object sender, EventArgs e)
        {
            App.Current.Dispatcher.Invoke(() => Initialize());
        }

        private void Initialize()
        {
            Task.Run(async () =>
            {
                IsServiceOffline = !_serviceManager.IsAgentCommunicationOpen;

                if (IsServiceOffline)
                    return;

                try
                {
                    IsBusy = true;

                    // Clear everything in case this is re-init.
                    DeviceEvents = null;

                    SelectedDevice = null;
                    Devices = null;

                    var deviceList = new List<Device>();

                    try
                    {
                        var loggedDevices = await _serviceManager.SafeExecute(x => x.GetLoggedDevicesAsync());
                        if (loggedDevices != null)
                            deviceList.AddRange(loggedDevices);
                    }
                    catch (Exception ex)
                    {
                        _logger.Error(ex, "Obtaining list of Devices from repository failed.");
                    }

                    try
                    {
                        var connected = _serviceManager.SafeExecute(x => x.GetDevices());
                        if (connected != null)
                        {
                            foreach (var device in connected)
                            {
                                if (device == null || string.IsNullOrWhiteSpace(device.SerialNumber))
                                    continue;

                                if (!deviceList.Any(d => d.SerialNumber == device.SerialNumber))
                                    deviceList.Add(device);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.Error(ex, "Obtaining connected devices failed.");
                    }

                    Devices = deviceList;

                    if (Devices != null && Devices.Count() > 0)
                        SelectedDevice = Devices.First();

                    IsBusy = false;
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Initialization failed.");

                    DeviceEvents = null;

                    SelectedDevice = null;
                    Devices = null;

                    IsBusy = false;
                }
            });
        }

        private async Task<IEnumerable<DeviceEvent>> GetDeviceEventsAsync(Device device, DeviceDataFilterSettings settings)
        {
            List<DeviceEvent> deviceEvents = new List<DeviceEvent>();

            try
            {
                await Task.Run(() =>
                {
                    DeviceDataFilters filters = settings.ToDeviceDataFilters();

                    int page = 1;

                    while (deviceEvents.Count < settings.MaxItems)
                    {
                        var obtainedEvents = _serviceManager.SafeExecute(x => x.GetDeviceEvents(device, filters, page++));

                        if (obtainedEvents == null)
                            break;

                        deviceEvents.AddRange(obtainedEvents);
                    }

                    // Onboard logs keep events from times this application was not connected.
                    int logPage = 1;
                    while (true)
                    {
                        var onboardLogs = _serviceManager.SafeExecute(x => x.GetInternalDeviceLogs(device, filters, logPage++));
                        if (onboardLogs == null)
                            break;

                        foreach (InternalDeviceLog log in onboardLogs)
                        {
                            string description = log.EventCodeText;
                            if (string.IsNullOrWhiteSpace(description) && log.EventCodeRaw != 0 && Enum.IsDefined(typeof(InternalDeviceLogEventCodes), log.EventCodeRaw))
                                description = EnumHelper.GetFriendlyText((InternalDeviceLogEventCodes)log.EventCodeRaw, ",");
                            if (string.IsNullOrWhiteSpace(description))
                                continue;

                            bool alreadyListed = deviceEvents.Any(existing =>
                                existing.Timestamp == log.Timestamp &&
                                existing.Description == description);
                            if (alreadyListed)
                                continue;

                            deviceEvents.Add(new DeviceEvent
                            {
                                DeviceSerialNumber = device.SerialNumber,
                                Timestamp = log.Timestamp,
                                Description = description,
                                Source = DeviceEventSources.InternalDeviceLog,
                                SourceText = "Internal Device Log",
                                EventType = DeviceEventTypes.Information,
                                EventTypeText = "Information"
                            });
                        }
                    }

                    deviceEvents.Sort((left, right) => right.Timestamp.CompareTo(left.Timestamp));
                    if (settings.MaxItems > 0 && deviceEvents.Count > settings.MaxItems)
                        deviceEvents.RemoveRange(settings.MaxItems, deviceEvents.Count - settings.MaxItems);
                });

                if (deviceEvents.Count == 0)
                {
                    return null;
                }
                else
                {
                    return deviceEvents.AsEnumerable();
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Obtaining Device Events failed.");

                return null;
            }
        }

        #region Commands

        private RelayCommand _getDeviceEventsCommand;

        /// <summary>
        /// Gets the GetDeviceEventsCommand.
        /// </summary>
        public RelayCommand GetDeviceEventsCommand
        {
            get
            {
                return _getDeviceEventsCommand
                    ?? (_getDeviceEventsCommand = new RelayCommand(
                   async () =>
                    {
                        try
                        {
                            IsBusy = true;

                            DeviceEvents = await GetDeviceEventsAsync(SelectedDevice, DeviceEventFilterSettings);

                            IsBusy = false;

                            _logger.Info("Obtaining Device Events succeeded.");

                            if (DeviceEvents == null || DeviceEvents.Count() == 0)
                                _dialogService.ShowMessageBox(NotificationTypes.Information, "No device events were found that match the selected data filters.", null, NotificationButtons.OK);
                        }
                        catch (Exception ex)
                        {
                            IsBusy = false;

                            DeviceEvents = null;

                            string message = "Obtaining Device Events failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => SelectedDevice != null && IsBusy == false));
            }
        }

        #endregion

        #region Properties

        /// <summary>
        /// The <see cref="IsServiceOffline" /> property's name.
        /// </summary>
        public const string IsServiceOfflinePropertyName = "IsServiceOffline";

        private bool _isServiceOffline = true;

        /// <summary>
        /// Sets and gets the IsServiceOffline property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsServiceOffline
        {
            get
            {
                return _isServiceOffline;
            }

            set
            {
                if (_isServiceOffline == value)
                {
                    return;
                }

                _isServiceOffline = value;
                RaisePropertyChanged(IsServiceOfflinePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="IsBusy" /> property's name.
        /// </summary>
        public const string IsBusyPropertyName = "IsBusy";

        private bool _isBusy = false;

        /// <summary>
        /// Sets and gets the IsBusy property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsBusy
        {
            get
            {
                return _isBusy;
            }

            private set
            {
                if (_isBusy == value)
                {
                    return;
                }

                _isBusy = value;
                RaisePropertyChanged(IsBusyPropertyName);

                // It's not getting refreshed automatically, so raise.
                GetDeviceEventsCommand.RaiseCanExecuteChanged();
            }
        }

        /// <summary>
        /// The <see cref="Devices" /> property's name.
        /// </summary>
        public const string DevicesPropertyName = "Devices";

        private IEnumerable<Device> _devices = null;

        /// <summary>
        /// Sets and gets the DevicesForDataExport property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public IEnumerable<Device> Devices
        {
            get
            {
                return _devices;
            }

            set
            {
                if (_devices == value)
                {
                    return;
                }

                _devices = value;
                RaisePropertyChanged(DevicesPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="SelectedDevice" /> property's name.
        /// </summary>
        public const string SelectedDevicePropertyName = "SelectedDevice";

        private Device _selectedDevice = null;

        /// <summary>
        /// Sets and gets the SelectedDeviceForDataExport property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public Device SelectedDevice
        {
            get
            {
                return _selectedDevice;
            }

            set
            {
                if (_selectedDevice == value)
                {
                    return;
                }

                _selectedDevice = value;
                RaisePropertyChanged(SelectedDevicePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="DeviceEventFilterSettings" /> property's name.
        /// </summary>
        public const string DeviceEventFilterSettingsPropertyName = "DeviceEventFilterSettings";

        private DeviceDataFilterSettings _deviceEventFilterSettings = new DeviceDataFilterSettings()
        {
            MaxItems = 10000,
            FromDate = DateTime.Now.AddDays(-7),
            ToDate = DateTime.Now,
            FilterByDate = true,
        };

        /// <summary>
        /// Sets and gets the DeviceLogExportSettings property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public DeviceDataFilterSettings DeviceEventFilterSettings
        {
            get
            {
                return _deviceEventFilterSettings;
            }

            set
            {
                if (_deviceEventFilterSettings == value)
                {
                    return;
                }

                _deviceEventFilterSettings = value;
                RaisePropertyChanged(DeviceEventFilterSettingsPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="DeviceEvents" /> property's name.
        /// </summary>
        public const string DeviceEventsPropertyName = "DeviceEvents";

        private IEnumerable<DeviceEvent> _deviceEvents = null;

        /// <summary>
        /// Sets and gets the DeviceEvents property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public IEnumerable<DeviceEvent> DeviceEvents
        {
            get
            {
                return _deviceEvents;
            }

            set
            {
                if (_deviceEvents == value)
                {
                    return;
                }

                _deviceEvents = value;
                RaisePropertyChanged(DeviceEventsPropertyName);
            }
        }

        #endregion
    }
}
