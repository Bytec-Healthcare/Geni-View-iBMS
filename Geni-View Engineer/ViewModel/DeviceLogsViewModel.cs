using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Data.Hardware;
using GeniView.Hardware.Service.Repository;
using GeniView.Engineer.Model;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Xml.Serialization;

namespace GeniView.Engineer.ViewModel
{
    public class DeviceLogsViewModel : ViewModelBase, IDisposable
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private IAgentCommunicationServiceManager _serviceManager;
        private IDialogService _dialogService;

        public class DeviceLogExportFile
        {
            public string SerialNumber { get; set; }

            public bool FilteredByDate { get; set; }

            public DateTime? From { get; set; }

            public DateTime? Until { get; set; }

            [XmlElement("Log")]
            public DeviceLogReading[] Logs { get; set; }
        }

        public class DeviceLogReading
        {
            public DateTime Timestamp { get; set; }

            public int ChargePercent { get; set; }

            public double InputVoltage { get; set; }

            public double InputCurrent { get; set; }

            public double InputPower { get; set; }

            public double OutputVoltage { get; set; }

            public double OutputCurrent { get; set; }

            public double OutputPower { get; set; }

            public int Temperature { get; set; }

            public string Status { get; set; }

            public string BatteriesPresent { get; set; }

            public string BatteriesPowering { get; set; }

            public string BatteriesCharging { get; set; }

            public string Runtime { get; set; }
        }

        public class BatteryLogExportFile
        {
            public string SerialNumber { get; set; }

            public bool FilteredByDate { get; set; }

            public DateTime? From { get; set; }

            public DateTime? Until { get; set; }

            [XmlElement("Log")]
            public BatteryLogReading[] Logs { get; set; }
        }

        public class BatteryLogReading
        {
            public DateTime Timestamp { get; set; }

            public string DeviceSerialNumber { get; set; }

            public int Bay { get; set; }

            public double Voltage { get; set; }

            public double Current { get; set; }

            public int ChargePercent { get; set; }

            public int InternalTemperature { get; set; }

            public int DisplayTemperature { get; set; }

            public string Status { get; set; }
        }

        public DeviceLogsViewModel(IAgentCommunicationServiceManager serviceManager, IDialogService dialogService)
        {
            if (IsInDesignMode)
            {
                // Code runs in Blend --> create design time data.
#if DEBUG
                DeviceDataRepositoryStats = DesignData.DeviceDataRepositoryStatsDesignData.DeviceDataRepositoryStats;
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
            System.Diagnostics.Debug.WriteLine("DeviceLogsViewModel disposing...");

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

                IsBusy = true;

                try
                {
                    var deviceList = new List<Device>();
                    var batteryList = new List<Battery>();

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
                        var loggedBatteries = await _serviceManager.SafeExecute(x => x.GetLoggedBatteriesAsync());
                        if (loggedBatteries != null)
                            batteryList.AddRange(loggedBatteries);
                    }
                    catch (Exception ex)
                    {
                        _logger.Error(ex, "Obtaining list of Batteries from repository failed.");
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

                                var bays = device.AgentDeviceLog == null ? null : device.AgentDeviceLog.BayData;
                                if (bays == null)
                                    continue;

                                foreach (var bay in bays)
                                {
                                    var battery = bay == null ? null : bay.Battery;
                                    if (battery == null || string.IsNullOrWhiteSpace(battery.SerialNumber))
                                        continue;

                                    if (!batteryList.Any(b => b.SerialNumber == battery.SerialNumber))
                                        batteryList.Add(battery);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.Error(ex, "Obtaining connected devices failed.");
                    }

                    var selectedDevice = deviceList.FirstOrDefault();
                    var selectedBattery = batteryList.FirstOrDefault();
                    var deviceFilter = new List<object> { "All Devices" };
                    deviceFilter.AddRange(deviceList);
                    var batteryFilter = new List<object> { "All Batteries" };
                    batteryFilter.AddRange(batteryList);

                    var dispatcher = System.Windows.Application.Current.Dispatcher;
                    await dispatcher.InvokeAsync(() =>
                    {
                        DevicesForDataExport = deviceList;
                        BatteriesForDataExport = batteryList;
                        DevicesForDataStatsFilter = deviceFilter;
                        BatteriesForDataStatsFilter = batteryFilter;
                    });

                    // Replacing the list clears the current selection. Apply it after that update.
                    await dispatcher.InvokeAsync(() =>
                    {
                        SelectedDeviceForDataExport = selectedDevice;
                        SelectedBatteryForDataExport = selectedBattery;
                        SelectedDeviceForDataStatsFilter = deviceFilter[0];
                        SelectedBatteryForDataStatsFilter = batteryFilter[0];
                    }, DispatcherPriority.Loaded);

                    await GetDeviceDataRepositoryStatsAsync();
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Obtaining data from repository failed.");
                    IsBusy = false;
                }
            });
        }

        private async Task GetDeviceDataRepositoryStatsAsync()
        {
            IsBusy = true;

            try
            {
                // First element is not a Device/Battery, it's a placeholder string to represent all devices/batteries (null).
                DeviceDataRepositoryStats = await _serviceManager.SafeExecute(x => x.GetDeviceDataRepositoryStatsAsync(SelectedDeviceForDataStatsFilter as Device, SelectedBatteryForDataStatsFilter as Battery));

                IsBusy = false;

                _logger.Info("Obtaining device data repository statistics succeeded.");
            }
            catch (Exception ex)
            {
                IsBusy = false;

                DeviceDataRepositoryStats = null;

                string message = "Obtaining device data repository statistics failed.";

                _logger.Error(ex, message);
                _dialogService.ShowMessageBox(NotificationTypes.Critical, message, null, NotificationButtons.OK);
            }
        }

        private async Task<int> ExportDeviceLogsAsync(Device device, DeviceDataFilterSettings settings, string path)
        {
            return await Task.Run(() =>
            {
                DeviceDataFilters filters = settings.ToDeviceDataFilters();
                int limit = settings.MaxItems > 0 ? settings.MaxItems : 10000;
                List<DeviceLogReading> readings = new List<DeviceLogReading>();
                int page = 1;

                while (readings.Count < limit)
                {
                    var onboardLogs = _serviceManager.SafeExecute(x => x.GetInternalDeviceLogs(device, filters, page++));
                    if (onboardLogs == null)
                        break;

                    foreach (InternalDeviceLog log in onboardLogs)
                    {
                        if (readings.Count >= limit)
                            break;

                        readings.Add(new DeviceLogReading
                        {
                            Timestamp = log.Timestamp,
                            OutputVoltage = log.PowerOutput == null ? 0 : log.PowerOutput.Voltage,
                            OutputCurrent = log.PowerOutput == null ? 0 : log.PowerOutput.Current,
                            OutputPower = log.PowerOutput == null ? 0 : log.PowerOutput.Voltage * log.PowerOutput.Current,
                            Temperature = log.Status == null ? 0 : log.Status.Temperature,
                            Status = string.IsNullOrWhiteSpace(log.EventCodeText) ? (log.Status == null ? null : log.Status.StatusText) : log.EventCodeText,
                            BatteriesPresent = log.BatteriesPresentText,
                            BatteriesPowering = log.BatteriesPoweringSystemText,
                            BatteriesCharging = log.BatteriesChargingText
                        });
                    }
                }

                if (readings.Count == 0)
                {
                    page = 1;
                    while (readings.Count < limit)
                    {
                        var obtainedLogs = _serviceManager.SafeExecute(x => x.GetAgentDeviceLogs(device, filters, page++));
                        if (obtainedLogs == null)
                            break;

                        foreach (AgentDeviceLog log in obtainedLogs)
                        {
                            if (readings.Count >= limit)
                                break;

                            readings.Add(new DeviceLogReading
                            {
                                Timestamp = log.Timestamp,
                                ChargePercent = log.DeviceCapacity,
                                InputVoltage = log.PowerInput == null ? 0 : log.PowerInput.Voltage,
                                InputCurrent = log.PowerInput == null ? 0 : log.PowerInput.Current,
                                InputPower = log.PowerInput == null ? 0 : log.PowerInput.Power,
                                OutputVoltage = log.PowerOutput == null ? 0 : log.PowerOutput.Voltage,
                                OutputCurrent = log.PowerOutput == null ? 0 : log.PowerOutput.Current,
                                OutputPower = log.PowerOutput == null ? 0 : log.PowerOutput.Power,
                                Temperature = log.Status == null ? 0 : log.Status.Temperature,
                                Status = log.Status == null ? null : log.Status.StatusText,
                                BatteriesPresent = log.BatteriesPresentText,
                                BatteriesPowering = log.BatteriesPoweringSystemText,
                                BatteriesCharging = log.BatteriesChargingText,
                                Runtime = log.TimeEstimate == null ? null : log.TimeEstimate.EstimateDescription
                            });
                        }
                    }
                }

                if (readings.Count == 0)
                    throw new Exception("No saved logs match the selected dates.");

                DeviceLogExportFile file = new DeviceLogExportFile
                {
                    SerialNumber = device == null ? null : device.SerialNumber,
                    FilteredByDate = filters.FilterByDate,
                    From = filters.FromDate,
                    Until = filters.ToDate,
                    Logs = readings.ToArray()
                };

                XmlSerializer serializer = new XmlSerializer(typeof(DeviceLogExportFile));
                using (StreamWriter writer = new StreamWriter(path))
                    serializer.Serialize(writer, file);

                return readings.Count;
            });
        }

        private async Task<int> ExportBatteryLogsAsync(Battery battery, DeviceDataFilterSettings settings, string path)
        {
            return await Task.Run(() =>
            {
                DeviceDataFilters filters = settings.ToDeviceDataFilters();
                int limit = settings.MaxItems > 0 ? settings.MaxItems : 10000;
                List<BatteryLogReading> readings = new List<BatteryLogReading>();
                int page = 1;

                while (readings.Count < limit)
                {
                    var onboardLogs = _serviceManager.SafeExecute(x => x.GetInternalBatteryLogs(battery, filters, page++));
                    if (onboardLogs == null)
                        break;

                    foreach (InternalBatteryLog log in onboardLogs)
                    {
                        if (readings.Count >= limit)
                            break;

                        readings.Add(new BatteryLogReading
                        {
                            Timestamp = log.Timestamp,
                            DeviceSerialNumber = log.DeviceSerialNumber,
                            Bay = log.Bay,
                            Voltage = log.Voltage,
                            Current = log.Current,
                            ChargePercent = log.RelativeStateOfCharge,
                            InternalTemperature = log.Temperature,
                            Status = string.IsNullOrWhiteSpace(log.EventCodeText) ? log.StatusText : log.EventCodeText
                        });
                    }
                }

                if (readings.Count == 0)
                {
                    page = 1;
                    while (readings.Count < limit)
                    {
                        var obtainedLogs = _serviceManager.SafeExecute(x => x.GetAgentBatteryLogs(battery, filters, page++));
                        if (obtainedLogs == null)
                            break;

                        foreach (AgentBatteryLog log in obtainedLogs)
                        {
                            if (readings.Count >= limit)
                                break;

                            readings.Add(new BatteryLogReading
                            {
                                Timestamp = log.Timestamp,
                                DeviceSerialNumber = log.DeviceSerialNumber,
                                Bay = log.Bay,
                                Voltage = log.OperatingData == null ? 0 : log.OperatingData.Voltage,
                                Current = log.OperatingData == null ? 0 : log.OperatingData.Current,
                                ChargePercent = log.SlowChangingDataA == null ? 0 : log.SlowChangingDataA.RelativeStateOfCharge,
                                InternalTemperature = log.SlowChangingDataB == null ? 0 : log.SlowChangingDataB.BatteryInternalTemperature,
                                DisplayTemperature = log.SlowChangingDataB == null ? 0 : log.SlowChangingDataB.DisplayBoardTemperature,
                                Status = log.StatusText
                            });
                        }
                    }
                }

                if (readings.Count == 0)
                    throw new Exception("No saved logs match the selected dates.");

                BatteryLogExportFile file = new BatteryLogExportFile
                {
                    SerialNumber = battery == null ? null : battery.SerialNumber,
                    FilteredByDate = filters.FilterByDate,
                    From = filters.FromDate,
                    Until = filters.ToDate,
                    Logs = readings.ToArray()
                };

                XmlSerializer serializer = new XmlSerializer(typeof(BatteryLogExportFile));
                using (StreamWriter writer = new StreamWriter(path))
                    serializer.Serialize(writer, file);

                return readings.Count;
            });
        }


        #region Commands

        private RelayCommand _deleteDeviceDataRepositoryCommand;

        /// <summary>
        /// Gets the DeleteDeviceDataRepositoryCommand.
        /// </summary>
        public RelayCommand DeleteDeviceDataRepositoryCommand
        {
            get
            {
                return _deleteDeviceDataRepositoryCommand
                    ?? (_deleteDeviceDataRepositoryCommand = new RelayCommand(
                    async () =>
                    {
                        try
                        {
                            if (_dialogService.ShowMessageBox(NotificationTypes.Warning, "Are you sure you wish to delete local Device data repository?",
                                "This action cannot be undone.", NotificationButtons.YesNo) == true)
                            {
                                IsBusy = true;

                                await _serviceManager.SafeExecute(x => x.DeleteDeviceDataRepositoryAsync());

                                // Re-initialize all data.
                                Initialize();

                                IsBusy = false;

                                string message = "Deleting Device data repository succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                        }
                        catch (Exception ex)
                        {
                            IsBusy = false;

                            string message = "Deleting Device data repository failed.";

                            _logger.Error(ex, message);
                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, null, NotificationButtons.OK);
                        }
                    },
                    () => IsBusy == false));
            }
        }

        private RelayCommand _refreshDataCommand;

        /// <summary>
        /// Gets the RefreshDataCommand.
        /// </summary>
        public RelayCommand RefreshDataCommand
        {
            get
            {
                return _refreshDataCommand
                    ?? (_refreshDataCommand = new RelayCommand(
                    () =>
                    {
                        Initialize();
                    },
                    () => IsBusy == false));
            }
        }

        private RelayCommand _exportInternalDeviceLogsCommand;

        /// <summary>
        /// Gets the ExportInternalDeviceLogsCommand.
        /// </summary>
        public RelayCommand ExportInternalDeviceLogsCommand
        {
            get
            {
                return _exportInternalDeviceLogsCommand
                    ?? (_exportInternalDeviceLogsCommand = new RelayCommand(
                   async () =>
                    {
                        try
                        {
                            string path = _dialogService.ShowSaveFileDialog("Geni-View Device Logs", ".xml", "XML Files | *.xml");

                            if (path != null)
                            {
                                IsBusy = true;

                                int count = await ExportDeviceLogsAsync(SelectedDeviceForDataExport, DeviceLogExportSettings, path);

                                IsBusy = false;

                                string message = "Exporting Device Logs succeeded. " + count + " logs were saved.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                        }
                        catch (Exception ex)
                        {
                            IsBusy = false;

                            string message = "Exporting Device Logs failed.";

                            _logger.Error(ex, message);
                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => SelectedDeviceForDataExport != null && IsBusy == false));
            }
        }

        private RelayCommand _exportInternalBatteryLogsCommand;

        /// <summary>
        /// Gets the ExportInternalBatteryLogsCommand.
        /// </summary>
        public RelayCommand ExportInternalBatteryLogsCommand
        {
            get
            {
                return _exportInternalBatteryLogsCommand
                    ?? (_exportInternalBatteryLogsCommand = new RelayCommand(
                   async () =>
                   {
                       try
                       {
                           string path = _dialogService.ShowSaveFileDialog("Geni-View Battery Logs", ".xml", "XML Files | *.xml");

                           if (path != null)
                           {
                               IsBusy = true;

                               int count = await ExportBatteryLogsAsync(SelectedBatteryForDataExport, BatteryLogExportSettings, path);

                               IsBusy = false;

                               string message = "Exporting Battery Logs succeeded. " + count + " logs were saved.";

                               _logger.Info(message);
                               _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                           }
                       }
                       catch (Exception ex)
                       {
                           IsBusy = false;

                           string message = "Exporting Battery Logs failed.";

                           _logger.Error(ex, message);
                           _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                       }
                   },
                    () => SelectedBatteryForDataExport != null && IsBusy == false));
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
                var dispatcher = System.Windows.Application.Current == null ? null : System.Windows.Application.Current.Dispatcher;
                if (dispatcher != null && !dispatcher.CheckAccess())
                {
                    dispatcher.Invoke(() => IsBusy = value);
                    return;
                }

                if (_isBusy == value)
                {
                    return;
                }

                _isBusy = value;
                RaisePropertyChanged(IsBusyPropertyName);

                RefreshDataCommand.RaiseCanExecuteChanged();
                if (_exportInternalDeviceLogsCommand != null)
                    _exportInternalDeviceLogsCommand.RaiseCanExecuteChanged();
                if (_exportInternalBatteryLogsCommand != null)
                    _exportInternalBatteryLogsCommand.RaiseCanExecuteChanged();
                if (_deleteDeviceDataRepositoryCommand != null)
                    _deleteDeviceDataRepositoryCommand.RaiseCanExecuteChanged();
            }
        }

        /// <summary>
        /// The <see cref="DevicesForDataStatsFilter" /> property's name.
        /// </summary>
        public const string DevicesForDataStatsFilterPropertyName = "DevicesForDataStatsFilter";

        private IEnumerable<object> _devicesForDataStatsFilter = null;

        /// <summary>
        /// Sets and gets the DevicesForDataStatsFilter property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public IEnumerable<object> DevicesForDataStatsFilter
        {
            get
            {
                return _devicesForDataStatsFilter;
            }

            set
            {
                if (_devicesForDataStatsFilter == value)
                {
                    return;
                }

                _devicesForDataStatsFilter = value;
                RaisePropertyChanged(DevicesForDataStatsFilterPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="SelectedDeviceForDataStatsFilter" /> property's name.
        /// </summary>
        public const string SelectedDeviceForDataStatsFilterPropertyName = "SelectedDeviceForDataStatsFilter";

        private object _selectedDeviceForDataStatsFilter = false;

        /// <summary>
        /// Sets and gets the SelectedDeviceForDataStatsFilter property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public object SelectedDeviceForDataStatsFilter
        {
            get
            {
                return _selectedDeviceForDataStatsFilter;
            }

            set
            {
                if (_selectedDeviceForDataStatsFilter == value)
                {
                    return;
                }

                _selectedDeviceForDataStatsFilter = value;
                RaisePropertyChanged(SelectedDeviceForDataStatsFilterPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="BatteriesForDataStatsFilter" /> property's name.
        /// </summary>
        public const string BatteriesForDataStatsFilterPropertyName = "BatteriesForDataStatsFilter";

        private IEnumerable<object> _batteriesForDataStatsFilter = null;

        /// <summary>
        /// Sets and gets the BatteriesForDataStatsFilter property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public IEnumerable<object> BatteriesForDataStatsFilter
        {
            get
            {
                return _batteriesForDataStatsFilter;
            }

            set
            {
                if (_batteriesForDataStatsFilter == value)
                {
                    return;
                }

                _batteriesForDataStatsFilter = value;
                RaisePropertyChanged(BatteriesForDataStatsFilterPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="SelectedBatteryForDataStatsFilter" /> property's name.
        /// </summary>
        public const string SelectedBatteryForDataStatsFilterPropertyName = "SelectedBatteryForDataStatsFilter";

        private object _selectedBatteryForDataStatsFilter = null;

        /// <summary>
        /// Sets and gets the SelectedBatteryForDataStatsFilter property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public object SelectedBatteryForDataStatsFilter
        {
            get
            {
                return _selectedBatteryForDataStatsFilter;
            }

            set
            {
                if (_selectedBatteryForDataStatsFilter == value)
                {
                    return;
                }

                _selectedBatteryForDataStatsFilter = value;
                RaisePropertyChanged(SelectedBatteryForDataStatsFilterPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="DeviceDataRepositoryStats" /> property's name.
        /// </summary>
        public const string DeviceDataRepositoryStatsPropertyName = "DeviceDataRepositoryStats";

        private DeviceDataRepositoryStats _deviceDataRepositoryStats = null;

        /// <summary>
        /// Sets and gets the DeviceDataRepositoryStats property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public DeviceDataRepositoryStats DeviceDataRepositoryStats
        {
            get
            {
                return _deviceDataRepositoryStats;
            }

            set
            {
                if (_deviceDataRepositoryStats == value)
                {
                    return;
                }

                _deviceDataRepositoryStats = value;
                RaisePropertyChanged(DeviceDataRepositoryStatsPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="DevicesForDataExport" /> property's name.
        /// </summary>
        public const string DevicesForDataExportPropertyName = "DevicesForDataExport";

        private IEnumerable<Device> _devicesForDataExport = null;

        /// <summary>
        /// Sets and gets the DevicesForDataExport property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public IEnumerable<Device> DevicesForDataExport
        {
            get
            {
                return _devicesForDataExport;
            }

            set
            {
                if (_devicesForDataExport == value)
                {
                    return;
                }

                _devicesForDataExport = value;
                RaisePropertyChanged(DevicesForDataExportPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="SelectedDeviceForDataExport" /> property's name.
        /// </summary>
        public const string SelectedDeviceForDataExportPropertyName = "SelectedDeviceForDataExport";

        private Device _selectedDeviceForDataExport = null;

        /// <summary>
        /// Sets and gets the SelectedDeviceForDataExport property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public Device SelectedDeviceForDataExport
        {
            get
            {
                return _selectedDeviceForDataExport;
            }

            set
            {
                if (_selectedDeviceForDataExport == value)
                {
                    return;
                }

                _selectedDeviceForDataExport = value;
                RaisePropertyChanged(SelectedDeviceForDataExportPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="BatteriesForDataExport" /> property's name.
        /// </summary>
        public const string BatteriesForDataExportPropertyName = "BatteriesForDataExport";

        private IEnumerable<Battery> _batteriesForDataExport = null;

        /// <summary>
        /// Sets and gets the BatteriesForDataExport property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public IEnumerable<Battery> BatteriesForDataExport
        {
            get
            {
                return _batteriesForDataExport;
            }

            set
            {
                if (_batteriesForDataExport == value)
                {
                    return;
                }

                _batteriesForDataExport = value;
                RaisePropertyChanged(BatteriesForDataExportPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="SelectedBatteryForDataExport" /> property's name.
        /// </summary>
        public const string SelectedBatteryForDataExportPropertyName = "SelectedBatteryForDataExport";

        private Battery _selectedBatteryForDataExport = null;

        /// <summary>
        /// Sets and gets the SelectedBatteryForDataExport property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public Battery SelectedBatteryForDataExport
        {
            get
            {
                return _selectedBatteryForDataExport;
            }

            set
            {
                if (_selectedBatteryForDataExport == value)
                {
                    return;
                }

                _selectedBatteryForDataExport = value;
                RaisePropertyChanged(SelectedBatteryForDataExportPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="DeviceLogExportSettings" /> property's name.
        /// </summary>
        public const string DeviceLogExportSettingsPropertyName = "DeviceLogExportSettings";

        private DeviceDataFilterSettings _deviceLogExportSettings = new DeviceDataFilterSettings()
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
        public DeviceDataFilterSettings DeviceLogExportSettings
        {
            get
            {
                return _deviceLogExportSettings;
            }

            set
            {
                if (_deviceLogExportSettings == value)
                {
                    return;
                }

                _deviceLogExportSettings = value;
                RaisePropertyChanged(DeviceLogExportSettingsPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="BatteryLogExportSettings" /> property's name.
        /// </summary>
        public const string BatteryLogExportSettingsPropertyName = "BatteryLogExportSettings";

        private DeviceDataFilterSettings _batteryLogExportSettings = new DeviceDataFilterSettings()
        {
            MaxItems = 10000,
            FromDate = DateTime.Now.AddDays(-7),
            ToDate = DateTime.Now,
            FilterByDate = true,
        };

        /// <summary>
        /// Sets and gets the BatteryLogExportSettings property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public DeviceDataFilterSettings BatteryLogExportSettings
        {
            get
            {
                return _batteryLogExportSettings;
            }

            set
            {
                if (_batteryLogExportSettings == value)
                {
                    return;
                }

                _batteryLogExportSettings = value;
                RaisePropertyChanged(BatteryLogExportSettingsPropertyName);
            }
        }

        #endregion
    }
}
