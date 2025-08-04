using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Data.Hardware;
using GeniView.Engineer.GeniViewAgentCommunicationService;
using GeniView.Engineer.Model;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace GeniView.Engineer.ViewModel
{
    public class DeviceLogsViewModel : ViewModelBase, IDisposable
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private IAgentCommunicationServiceManager _serviceManager;
        private IDialogService _dialogService;

        // For exporting logs only.
        public class DeviceLogs
        {
            // Using the XmlElement with sub-item type will remove the Items itself from XML hierarchy.
            [XmlElement("DeviceLog")]
            public InternalDeviceLog[] Items { get; set; }
        }

        // For exporting logs only.
        public class BatteryLogs
        {
            // Using the XmlElement with sub-item type will remove the Items itself from XML hierarchy.
            [XmlElement("BatteryLog")]
            public InternalBatteryLog[] Items { get; set; }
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

                try
                {
                    IsBusy = true;

                    // Clear everything in case this is re-init.
                    DeviceDataRepositoryStats = null;

                    SelectedDeviceForDataStatsFilter = null;
                    DevicesForDataStatsFilter = null;

                    SelectedDeviceForDataExport = null;
                    DevicesForDataExport = null;

                    SelectedDeviceForDataStatsFilter = null;
                    BatteriesForDataStatsFilter = null;

                    SelectedBatteryForDataExport = null;
                    BatteriesForDataExport = null;

                    // Device list
                    var deviceList = await _serviceManager.SafeExecute(x => x.GetLoggedDevicesAsync());

                    DevicesForDataExport = deviceList;

                    if (DevicesForDataExport != null && DevicesForDataExport.Count() > 0)
                        SelectedDeviceForDataExport = DevicesForDataExport.First();

                    // Add entry for all devices (null) for data stats filtering.
                    var deviceListForDataStatsFilter = new List<object>(deviceList);
                    deviceListForDataStatsFilter.Insert(0, "All Devices");
                    DevicesForDataStatsFilter = deviceListForDataStatsFilter;
                    SelectedDeviceForDataStatsFilter = DevicesForDataStatsFilter.First();

                    // Battery list
                    var batteryList = await _serviceManager.SafeExecute(x => x.GetLoggedBatteriesAsync());

                    BatteriesForDataExport = batteryList;

                    if (BatteriesForDataExport != null && BatteriesForDataExport.Count() > 0)
                        SelectedBatteryForDataExport = BatteriesForDataExport.First();

                    // Add entry for all batteries (null) for data stats filtering.
                    var batteryListForDataStatsFilter = new List<object>(batteryList);
                    batteryListForDataStatsFilter.Insert(0, "All Batteries");
                    BatteriesForDataStatsFilter = batteryListForDataStatsFilter;
                    SelectedBatteryForDataStatsFilter = BatteriesForDataStatsFilter.First();

                    await GetDeviceDataRepositoryStatsAsync();
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Obtaining data from repository failed.");

                    DeviceDataRepositoryStats = null;

                    SelectedDeviceForDataStatsFilter = null;
                    DevicesForDataStatsFilter = null;

                    SelectedDeviceForDataExport = null;
                    DevicesForDataExport = null;

                    SelectedDeviceForDataStatsFilter = null;
                    BatteriesForDataStatsFilter = null;

                    SelectedBatteryForDataExport = null;
                    BatteriesForDataExport = null;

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

        private async Task ExportDeviceLogsAsync(Device device, DeviceDataFilterSettings settings, string path)
        {
            try
            {
                await Task.Run(() =>
                {
                    List<InternalDeviceLog> deviceLogs = new List<InternalDeviceLog>();
                    DeviceDataFilters filters = settings.ToDeviceDataFilters();

                    int page = 1;

                    // Obtain device logs.
                    while (deviceLogs.Count < settings.MaxItems)
                    {
                        var obtainedLogs = _serviceManager.SafeExecute(x => x.GetInternalDeviceLogs(device, filters, page++));

                        // Reached the end of data.
                        if (obtainedLogs == null)
                            break;

                        deviceLogs.AddRange(obtainedLogs);
                    }

                    if (deviceLogs.Count == 0)
                    {
                        throw new Exception("Current data export settings returned no data.");
                    }
                    else
                    {
                        DeviceLogs logstoExport = new DeviceLogs();
                        logstoExport.Items = deviceLogs.Take(settings.MaxItems).ToArray(); // Limit to max log export settings.

                        XmlSerializer xs = new XmlSerializer(typeof(DeviceLogs));
                        StreamWriter sw = new StreamWriter(path);

                        xs.Serialize(sw, logstoExport);
                        sw.Close();
                    }
                });
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private async Task ExportBatteryLogsAsync(Battery battery, DeviceDataFilterSettings settings, string path)
        {
            try
            {
                await Task.Run(() =>
                {
                    List<InternalBatteryLog> batteryLogs = new List<InternalBatteryLog>();
                    DeviceDataFilters filters = settings.ToDeviceDataFilters();

                    int page = 1;

                    // Obtain device logs.
                    while (batteryLogs.Count < settings.MaxItems)
                    {
                        var obtainedLogs = _serviceManager.SafeExecute(x => x.GetInternalBatteryLogs(battery, filters, page++));

                        // Reached the end of data.
                        if (obtainedLogs == null)
                            break;

                        batteryLogs.AddRange(obtainedLogs);
                    }

                    if (batteryLogs.Count == 0)
                    {
                        throw new Exception("Current data export settings returned no data.");
                    }
                    else
                    {
                        BatteryLogs logstoExport = new BatteryLogs();
                        logstoExport.Items = batteryLogs.Take(settings.MaxItems).ToArray(); // Limit to max log export settings.

                        XmlSerializer xs = new XmlSerializer(typeof(BatteryLogs));
                        StreamWriter sw = new StreamWriter(path);

                        xs.Serialize(sw, logstoExport);
                        sw.Close();
                    }
                });
            }
            catch (Exception ex)
            {
                throw ex;
            }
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
                    async () =>
                    {
                        await GetDeviceDataRepositoryStatsAsync();
                    },
                    () => IsBusy == false && SelectedDeviceForDataStatsFilter != null && SelectedBatteryForDataStatsFilter != null));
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
                            string path = _dialogService.ShowSaveFileDialog("Geni-View Internal Device Logs", ".xml", "XML Files | *.xml");

                            if (path != null)
                            {
                                IsBusy = true;

                                await ExportDeviceLogsAsync(SelectedDeviceForDataExport, DeviceLogExportSettings, path);

                                IsBusy = false;

                                string message = "Exporting Internal Device Logs succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                        }
                        catch (Exception ex)
                        {
                            IsBusy = false;

                            string message = "Exporting Internal Device Logs failed.";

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
                           string path = _dialogService.ShowSaveFileDialog("Geni-View Internal Battery Logs", ".xml", "XML Files | *.xml");

                           if (path != null)
                           {
                               IsBusy = true;

                               await ExportBatteryLogsAsync(SelectedBatteryForDataExport, BatteryLogExportSettings, path);

                               IsBusy = false;

                               string message = "Exporting Internal Battery Logs succeeded.";

                               _logger.Info(message);
                               _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                           }
                       }
                       catch (Exception ex)
                       {
                           IsBusy = false;

                           string message = "Exporting Internal Battery Logs failed.";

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
                if (_isBusy == value)
                {
                    return;
                }

                _isBusy = value;
                RaisePropertyChanged(IsBusyPropertyName);

                // It's not getting refreshed automatically, so raise.
                RefreshDataCommand.RaiseCanExecuteChanged();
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
            FilterByDate = false,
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
            FilterByDate = false,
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
