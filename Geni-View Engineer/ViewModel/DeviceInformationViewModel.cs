using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Engineer.Model;
using GeniView.Engineer.View;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace GeniView.Engineer.ViewModel
{
    public enum DeviceDisplayStates
    {
        Unknown = 0,

        PluggedInAndStandingBy = 1,
        PluggedInAndOn = 2,
        Unplugged = 3
    }

    public class DeviceInformationViewModel : ViewModelBase, IDisposable
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private IAgentCommunicationServiceManager _serviceManager;
        private IDialogService _dialogService;
        private IAuthenticationService _authenticationService;

        private bool _isRunning = true;
        private Device _originalDevice;

        public DeviceInformationViewModel(IAgentCommunicationServiceManager serviceManager, IDialogService dialogService, IAuthenticationService authenticationService)
        {
            if (IsInDesignMode)
            {
                // Code runs in Blend --> create design time data.
#if DEBUG
                Device = DesignData.DeviceDesignData.Device;
                BayCount = 2;

                Batteries = new ObservableCollection<BatteryInformationViewModel>()
                {
                    new BatteryInformationViewModel(serviceManager, dialogService, authenticationService) {Device = this.Device, Bay = 1 },
                    new BatteryInformationViewModel(serviceManager, dialogService, authenticationService) {Device = this.Device, Bay = 2 }
                };
#endif
            }
            else
            {
                // Code runs "for real"

                _serviceManager = serviceManager;
                _serviceManager.AgentDeviceDataAvailable += _serviceManager_AgentDeviceDataAvailable;
                _serviceManager.ActiveDeviceEventsChanged += _serviceManager_ActiveDeviceEventsChanged;

                _dialogService = dialogService;

                _authenticationService = authenticationService;
                _authenticationService.AuthenticationStatusChanged += _authenticationService_AuthenticationStatusChanged;
                IsAdminMode = _authenticationService.IsAuthenticated;
            }
        }

        public void Dispose()
        {
            System.Diagnostics.Debug.WriteLine("DeviceInformationViewModel disposing...");

            _isRunning = false;

            if (_serviceManager != null)
            {
                _serviceManager.AgentDeviceDataAvailable -= _serviceManager_AgentDeviceDataAvailable;
                _serviceManager.ActiveDeviceEventsChanged -= _serviceManager_ActiveDeviceEventsChanged;
                _serviceManager = null;
            }

            if (_authenticationService != null)
            {
                _authenticationService.AuthenticationStatusChanged -= _authenticationService_AuthenticationStatusChanged;
                _authenticationService = null;
            }
        }

        private void _authenticationService_AuthenticationStatusChanged(object sender, EventArgs e)
        {
            IsAdminMode = _authenticationService.IsAuthenticated;
        }

        private void _serviceManager_AgentDeviceDataAvailable(object sender, Device e)
        {
            App.Current.Dispatcher.Invoke(() =>
            {
                UpdateDeviceData(e);
                IsBusy = false;
            });
        }

        private void _serviceManager_ActiveDeviceEventsChanged(object sender, ActiveDeviceEventsChangedEventArgs e)
        {
            App.Current.Dispatcher.Invoke(() => UpdateDeviceEvents(e));
        }

        private void UpdateDeviceData(Device device)
        {
            if (_isRunning == false)
                return;

            // If editing, don't assign data. A live sample would put the old voltage back.
            if (IsInEditMode == false && IsPowerEditMode == false)
            {
                try
                {
                    // Process new data only if device matches with the device assigned to this VM.
                    if (Device != null && Device.DevicePath == device.DevicePath)
                    {
                        Device = device;

                        if (Device.AgentDeviceLog != null)
                        {
                            // Update battery list when null initially, as well as when bay count changes.
                            if (Batteries == null || BayCount != Device.DeviceSettings.Bays)
                            {
                                //If battery list is being renewed, dispose old ones.
                                if (Batteries != null)
                                {
                                    foreach (var bat in Batteries)
                                    {
                                        bat.Dispose();
                                    }
                                }

                                Batteries = new ObservableCollection<BatteryInformationViewModel>();

                                foreach (var item in Device.AgentDeviceLog.BayData)
                                {
                                    BatteryInformationViewModel bivm = new BatteryInformationViewModel(_serviceManager, _dialogService, _authenticationService);
                                    bivm.Device = Device;
                                    bivm.Bay = item.Bay;
                                    Batteries.Add(bivm);
                                }
                            }

                            BayCount = Device.DeviceSettings.Bays;

                            if (Device.AgentDeviceLog.IsExternalPowerInputApplied.HasValue)
                            {
                                if (Device.AgentDeviceLog.IsExternalPowerInputApplied.Value == true)
                                {
                                    // PowerMuxOff means standby.
                                    if ((Device.AgentDeviceLog.Status.Status & DeviceStates.PowerMuxOff) == DeviceStates.PowerMuxOff)
                                        DeviceDisplayState = DeviceDisplayStates.PluggedInAndStandingBy;
                                    else
                                        DeviceDisplayState = DeviceDisplayStates.PluggedInAndOn;
                                }
                                else
                                {
                                    DeviceDisplayState = DeviceDisplayStates.Unplugged;
                                }
                            }
                            else
                            {
                                DeviceDisplayState = DeviceDisplayStates.Unknown;
                            }
                        }
                        else
                        {
                            BayCount = null;
                            DeviceDisplayState = DeviceDisplayStates.Unknown;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Updating Device Data failed.");
                }
            }
        }

        private void UpdateDeviceEvents(ActiveDeviceEventsChangedEventArgs info)
        {
            if (Device?.SerialNumber == null)
                return;

            // Add new events.
            // Process new data only if device matches with the device assigned to this VM.
            // Process the events only with ShowSummaryScreenAlert set to true.
            foreach (var item in info.AddedEvents.Where(x => x.DeviceSerialNumber == Device.SerialNumber))
            {
                var eventActionRule = DeviceEventActionMappings.GetActionRuleForEvent(item.UID);

                if (eventActionRule.ShowSummaryScreenAlert)
                    ActiveDeviceEvents.Add(item);
            }

            // Remove expired events
            foreach (var item in info.RemovedEvents.Where(x => x.DeviceSerialNumber == Device.SerialNumber))
            {
                ActiveDeviceEvents.Remove(item);
            }
        }

        private async Task SaveDeviceSettingsAsync(bool forceSave)
        {
            await Task.Run(() =>
            {
                // Check for overlows in casting to ushort for SN and USER No., OEM ID, etc. We use int for code first db creation (unsigned not supported).
                if (ForceSaveDeviceData || Device.DeviceSettings != _originalDevice.DeviceSettings) // || Device.SerialNumber != _originalDevice.SerialNumber)
                {
                    // Save only the changed data.
                    //if (ForceSaveDeviceData || (Device.SerialNumber != _originalDevice.SerialNumber ||
                    //        Device.DeviceSettings.PowerOutputSettings.IsDCConverterFitted != _originalDevice.DeviceSettings.PowerOutputSettings.IsDCConverterFitted ||
                    //        Device.DeviceSettings.OemIdentifier != _originalDevice.DeviceSettings.OemIdentifier))
                    //    _serviceManager.SafeExecute(x => x.SetDeviceFactoryParameters(DeviceSecurityTokens.SetDeviceFactoryParameters, Device, Device.SerialNumber, Device.DeviceSettings.PowerOutputSettings.IsDCConverterFitted.Value, (ushort)Device.DeviceSettings.OemIdentifier));

#if ENGINEER
                    if (ForceSaveDeviceData || Device.DeviceSettings.Bays != _originalDevice.DeviceSettings.Bays)
                        _serviceManager.SafeExecute(x => x.SetDeviceBayCount(DeviceSecurityTokens.SetDeviceBayCount, Device, Device.DeviceSettings.Bays));

                    if (ForceSaveDeviceData || Device.DeviceSettings.SystemInformation != _originalDevice.DeviceSettings.SystemInformation)
                        _serviceManager.SafeExecute(x => x.SetDeviceSystemInfo(Device, Device.DeviceSettings.SystemInformation));

                    if (ForceSaveDeviceData || Device.DeviceSettings.ChargingMode != _originalDevice.DeviceSettings.ChargingMode)
                        _serviceManager.SafeExecute(x => x.SetDeviceChargingMode(DeviceSecurityTokens.SetDeviceChargingMode, Device, Device.DeviceSettings.ChargingMode.Value));

                    if (ForceSaveDeviceData || Device.DeviceSettings.DischargingMode != _originalDevice.DeviceSettings.DischargingMode)
                        _serviceManager.SafeExecute(x => x.SetDeviceDischargingMode(DeviceSecurityTokens.SetDeviceDischargingMode, Device, Device.DeviceSettings.DischargingMode.Value));

                    if (ForceSaveDeviceData || Device.DeviceSettings.LoggingInterval != _originalDevice.DeviceSettings.LoggingInterval)
                        _serviceManager.SafeExecute(x => x.SetDeviceLoggingInterval(DeviceSecurityTokens.SetDeviceLoggingInterval, Device, Device.DeviceSettings.LoggingInterval));
#endif
#if USER
                    SaveVoltageAndPower();
#else
                    if (ForceSaveDeviceData || Device.DeviceSettings.BatteryStateOfChargeSettings != _originalDevice.DeviceSettings.BatteryStateOfChargeSettings)
                        _serviceManager.SafeExecute(x => x.SetBatteryStateOfChargeSettings(Device, Device.DeviceSettings.BatteryStateOfChargeSettings));

                    if (ForceSaveDeviceData || Device.DeviceSettings.StandbySettings != _originalDevice.DeviceSettings.StandbySettings)
                        _serviceManager.SafeExecute(x => x.SetDeviceStandbySettings(Device, Device.DeviceSettings.StandbySettings));

                    if (ForceSaveDeviceData || Device.DeviceSettings.UserInformation != _originalDevice.DeviceSettings.UserInformation)
                        _serviceManager.SafeExecute(x => x.SetDeviceUserInfo(Device, Device.DeviceSettings.UserInformation));

                    if (ForceSaveDeviceData || Device.DeviceSettings.AlertSettings != _originalDevice.DeviceSettings.AlertSettings)
                        _serviceManager.SafeExecute(x => x.SetDeviceAlertSettings(Device, Device.DeviceSettings.AlertSettings));

                    if (ForceSaveDeviceData || Device.DeviceSettings.BargraphDimming != _originalDevice.DeviceSettings.BargraphDimming)
                        _serviceManager.SafeExecute(x => x.SetDeviceBargraphDimming(Device, Device.DeviceSettings.BargraphDimming.Value));

                    if (ForceSaveDeviceData || Device.DeviceSettings.PowerOutputSettings != _originalDevice.DeviceSettings.PowerOutputSettings)
                        _serviceManager.SafeExecute(x => x.SetDevicePowerOutputSettings(Device, Device.DeviceSettings.PowerOutputSettings));
#endif
                }
            });
        }

#if USER
        private void SaveVoltageAndPower()
        {
            if (_originalDevice == null || Device?.DeviceSettings?.PowerOutputSettings == null)
                return;

            var edited = Device.DeviceSettings.PowerOutputSettings;
            var original = _originalDevice.DeviceSettings.PowerOutputSettings;
            if (edited.Voltage == original.Voltage && edited.Power == original.Power)
                return;

            edited.Trim = original.Trim;
            edited.PotValue = original.PotValue;
            edited.IsDCConverterFitted = original.IsDCConverterFitted;
            edited.SaveToDigitalPot = original.SaveToDigitalPot;
            _serviceManager.SafeExecute(x => x.SetDevicePowerOutputSettings(Device, edited));
        }
#endif

        #region Commands

#if USER
        private RelayCommand _beginPowerEditCommand;

        /// <summary>
        /// Starts an edit of output voltage and power. Other device settings stay read-only.
        /// </summary>
        public RelayCommand BeginPowerEditCommand
        {
            get
            {
                return _beginPowerEditCommand
                    ?? (_beginPowerEditCommand = new RelayCommand(
                    () =>
                    {
                        IsPowerEditMode = true;
                    },
                    () => IsAdminMode && IsPowerEditMode == false && IsBusy == false && Device != null && Device.IsOpen));
            }
        }
#endif

        private RelayCommand _saveDeviceSettingsCommand;

        /// <summary>
        /// Gets the SaveDeviceSettingsCommand.
        /// </summary>
        public RelayCommand SaveDeviceSettingsCommand
        {
            get
            {
                return _saveDeviceSettingsCommand
                    ?? (_saveDeviceSettingsCommand = new RelayCommand(
                   async () =>
                    {
                        ProgressDialog pd = new ProgressDialog()
                        {
                            Message = "Processing, please wait..."
                        };

                        try
                        {
                            IsBusy = true;

                            // Intentionally not awaited to prevent blocking.
                            _dialogService.ShowDialogAsync(pd);

                            await SaveDeviceSettingsAsync(ForceSaveDeviceData);

                            IsInEditMode = false;
                            IsPowerEditMode = false;
                            ForceSaveDeviceData = false;

                            string message = "Saving Device Settings succeeded.";

                            _logger.Info(message);

                            IsBusy = false;
                            pd.Close();

                            _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                        }
                        catch (Exception ex)
                        {
                            IsBusy = false;
                            pd.Close();

                            string message = "Saving Device Settings failed.";
                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => (IsInEditMode || IsPowerEditMode) && Device != null && Device.IsOpen));
            }
        }

        private RelayCommand _cancelEditCommand;

        /// <summary>
        /// Gets the CancelEditCommand.
        /// </summary>
        public RelayCommand CancelEditCommand
        {
            get
            {
                return _cancelEditCommand
                    ?? (_cancelEditCommand = new RelayCommand(
                    () =>
                    {
                        // Recover the original data.
                        if (_originalDevice != null)
                            Device = _originalDevice.DeepCopy();

                        // End edit mode.
                        IsInEditMode = false;
                        IsPowerEditMode = false;
                    },
                    () => IsInEditMode || IsPowerEditMode));
            }
        }

#if ENGINEER
        private RelayCommand _setDeviceToFirmwareUpdateModeCommand;

        /// <summary>
        /// Gets the SetDeviceToFirmwareUpdateModeCommand.
        /// </summary>
        public RelayCommand SetDeviceToFirmwareUpdateModeCommand
        {
            get
            {
                return _setDeviceToFirmwareUpdateModeCommand
                    ?? (_setDeviceToFirmwareUpdateModeCommand = new RelayCommand(
                    () =>
                    {
                        try
                        {
                            if (_dialogService.ShowMessageBox(NotificationTypes.Warning, "Are you sure you wish to set Device to firmware update mode?",
                                "You will need a Bytec firmware update utility to complete the procedure.", NotificationButtons.YesNo) == true)
                            {
                                _serviceManager.SafeExecute(x => x.SetDeviceToFirmwareUpdateMode(Device));

                                IsInEditMode = false;

                                string message = "Entering into firmware update mode succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }

                        }
                        catch (Exception ex)
                        {
                            string message = "Entering into firmware update mode failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode && Device != null && Device.IsOpen));
            }
        }

        private RelayCommand _eraseDeviceLogsCommand;

        /// <summary>
        /// Gets the EraseDeviceLogsCommand.
        /// </summary>
        public RelayCommand EraseDeviceLogsCommand
        {
            get
            {
                return _eraseDeviceLogsCommand
                    ?? (_eraseDeviceLogsCommand = new RelayCommand(
                    () =>
                    {
                        try
                        {
                            if (_dialogService.ShowMessageBox(NotificationTypes.Warning, "Are you sure you wish to erase Device internal logs?",
                                "This action cannot be undone.", NotificationButtons.YesNo) == true)
                            {
                                _serviceManager.SafeExecute(x => x.EraseDeviceLogs(DeviceSecurityTokens.EraseDeviceLogs, Device));

                                string message = "Erasing Device internal logs succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                        }
                        catch (Exception ex)
                        {
                            string message = "Erasing Device internal logs failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode && Device != null && Device.IsOpen));
            }
        }

        private RelayCommand _saveDeviceFactoryDefaultsCommand;

        /// <summary>
        /// Gets the SaveDeviceFactoryDefaultsCommand.
        /// </summary>
        public RelayCommand SaveDeviceFactoryDefaultsCommand
        {
            get
            {
                return _saveDeviceFactoryDefaultsCommand
                    ?? (_saveDeviceFactoryDefaultsCommand = new RelayCommand(
                    () =>
                    {
                        try
                        {
                            if (_dialogService.ShowMessageBox(NotificationTypes.Warning, "Are you sure you wish to save Device Factory Defaults?",
                                "This will save the current Device configuration as a Factory Default.", NotificationButtons.YesNo) == true)
                            {
                                _serviceManager.SafeExecute(x => x.SaveDeviceFactoryDefaults(DeviceSecurityTokens.SaveDeviceFactoryDefaults, Device));

                                IsInEditMode = false;

                                string message = "Saving Device Factory Defaults succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                        }
                        catch (Exception ex)
                        {
                            string message = "Saving Device Factory Defaults failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode && Device != null && Device.IsOpen));
            }
        }
#endif

        private RelayCommand _syncDeviceTimeCommand;

        /// <summary>
        /// Gets the SyncDeviceTimeCommand.
        /// </summary>
        public RelayCommand SyncDeviceTimeCommand
        {
            get
            {
                return _syncDeviceTimeCommand
                    ?? (_syncDeviceTimeCommand = new RelayCommand(
                    () =>
                    {
                        try
                        {
                            _serviceManager.SafeExecute(x => x.SetDeviceDateTime(Device, DateTime.Now));

                            string message = "Syncing Device time succeeded.";

                            _logger.Info(message);

                            _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                        }
                        catch (Exception ex)
                        {
                            string message = "Syncing Device time failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode && Device != null && Device.IsOpen));
            }
        }

        private RelayCommand _resetDeviceToFactoryDefaultsCommand;

        /// <summary>
        /// Gets the ResetDeviceToFactoryDefaultsCommand.
        /// </summary>
        public RelayCommand ResetDeviceToFactoryDefaultsCommand
        {
            get
            {
                return _resetDeviceToFactoryDefaultsCommand
                    ?? (_resetDeviceToFactoryDefaultsCommand = new RelayCommand(
                    () =>
                    {
                        try
                        {
                            if (_dialogService.ShowMessageBox(NotificationTypes.Warning, "Are you sure you wish to reset Device to Factory Defaults?",
                                "This will apply the Device Factory Defaults as the current configuration.", NotificationButtons.YesNo) == true)
                            {
                                _serviceManager.SafeExecute(x => x.ResetDeviceToFactoryDefaults(Device));

                                IsInEditMode = false;

                                string message = "Resetting to Device Factory Defaults succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                        }
                        catch (Exception ex)
                        {
                            string message = "Resetting to Device Factory Defaults failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode && Device != null && Device.IsOpen));
            }
        }

        private RelayCommand _resetDeviceCommand;

        /// <summary>
        /// Gets the ResetDeviceCommand.
        /// </summary>
        public RelayCommand ResetDeviceCommand
        {
            get
            {
                return _resetDeviceCommand
                    ?? (_resetDeviceCommand = new RelayCommand(
                    () =>
                    {
                        try
                        {
                            if (_dialogService.ShowMessageBox(NotificationTypes.Warning, "Are you sure you wish to reset the Device?",
                                "This will reboot the Device, no configuration changes will occur.", NotificationButtons.YesNo) == true)
                            {
                                _serviceManager.SafeExecute(x => x.ResetDevice(DeviceSecurityTokens.ResetDevice, Device));

                                IsInEditMode = false;

                                string message = "Resetting Device succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                        }
                        catch (Exception ex)
                        {
                            string message = "Resetting Device failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode && Device != null && Device.IsOpen));
            }
        }

        private RelayCommand _importDeviceConfigurationCommand;

        /// <summary>
        /// Gets the ImportDeviceConfigurationCommand.
        /// </summary>
        public RelayCommand ImportDeviceConfigurationCommand
        {
            get
            {
                return _importDeviceConfigurationCommand
                    ?? (_importDeviceConfigurationCommand = new RelayCommand(
                    () =>
                    {
                        string path = _dialogService.ShowOpenFileDialog("Geni-View Device Configuration", ".config", "Configuration Files | *.config");

                        if (path != null)
                        {
                            try
                            {
                                XmlSerializer xs = new XmlSerializer(typeof(DeviceSettings));
                                FileStream fs = new FileStream(path, FileMode.Open);

                                Device.DeviceSettings = (DeviceSettings)xs.Deserialize(fs);

                                fs.Close();

                                // Retrieve device time as it's not exported, for display only.
                                Device.DeviceSettings.DeviceTime = _originalDevice.DeviceSettings.DeviceTime;

                                // Update UI.
                                RaisePropertyChanged(DevicePropertyName);

                                string message = "Importing Device configuration succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                            catch (Exception ex)
                            {
                                string message = "Importing Device configuration failed.";

                                _logger.Error(ex, message);
                                _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                            }
                        }
                    },
                    () => Device != null && Device.IsOpen));
            }
        }

        private RelayCommand _exportDeviceConfigurationCommand;

        /// <summary>
        /// Gets the ExportDeviceConfigurationCommand.
        /// </summary>
        public RelayCommand ExportDeviceConfigurationCommand
        {
            get
            {
                return _exportDeviceConfigurationCommand
                    ?? (_exportDeviceConfigurationCommand = new RelayCommand(
                    () =>
                    {
                        string path = _dialogService.ShowSaveFileDialog("Geni-View Device Configuration", ".config", "Configuration Files | *.config");

                        if (path != null)
                        {
                            try
                            {
                                XmlSerializer xs = new XmlSerializer(typeof(DeviceSettings));
                                StreamWriter sw = new StreamWriter(path);

                                xs.Serialize(sw, Device.DeviceSettings);
                                sw.Close();

                                string message = "Exporting Device configuration succeeded.";

                                _logger.Info(message);
                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                            catch (Exception ex)
                            {
                                string message = "Exporting Device configuration failed.";

                                _logger.Error(ex, message);
                                _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                            }
                        }
                    },
                    () => Device != null && Device.IsOpen));
            }
        }

        #endregion

        #region Properties

        /// <summary>
        /// The <see cref="IsInEditMode" /> property's name.
        /// </summary>
        public const string IsInEditModePropertyName = "IsInEditMode";

        private bool _isInEditMode = false;

        /// <summary>
        /// Sets and gets the IsInEditMode property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsInEditMode
        {
            get
            {
                return _isInEditMode;
            }

            set
            {
                // Service does not edit device settings. Reject any attempt to turn edit mode on.
                if (value || _isInEditMode == value)
                {
                    return;
                }

                _isInEditMode = value;

                if (_isInEditMode)
                {
                    // Temporarily keep the original data for cancellation support.
                    if (Device != null)
                        _originalDevice = Device.DeepCopy();
                }
                else
                {
                    _originalDevice = null;
                }

                RaisePropertyChanged(IsInEditModePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="IsBusy" /> property's name.
        /// </summary>
        public const string IsBusyPropertyName = "IsBusy";

        private bool _isBusy = true;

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
            }
        }

        /// <summary>
        /// The <see cref="IsAdminMode" /> property's name.
        /// </summary>
        public const string IsAdminModePropertyName = "IsAdminMode";

        private bool _isAdminMode = false;

        /// <summary>
        /// Sets and gets the IsAdminMode property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsAdminMode
        {
            get
            {
                return _isAdminMode;
            }

            set
            {
                if (_isAdminMode == value)
                {
                    return;
                }

                _isAdminMode = value;
                if (_isAdminMode == false)
                    IsPowerEditMode = false;
                RaisePropertyChanged(IsAdminModePropertyName);
            }
        }

        /// <summary>
        /// True while an administrator is editing output voltage and power.
        /// </summary>
        public const string IsPowerEditModePropertyName = "IsPowerEditMode";

        private bool _isPowerEditMode = false;

        public bool IsPowerEditMode
        {
            get
            {
                return _isPowerEditMode;
            }

            set
            {
                if (_isPowerEditMode == value)
                    return;

                if (value && IsAdminMode == false)
                    return;

                _isPowerEditMode = value;

                if (_isPowerEditMode)
                {
                    if (Device != null)
                    {
                        _originalDevice = Device.DeepCopy();
                        Device = _originalDevice.DeepCopy();
                    }
                }
                else
                {
                    _originalDevice = null;
                }

                RaisePropertyChanged(IsPowerEditModePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="Device" /> property's name.
        /// </summary>
        public const string DevicePropertyName = "Device";

        private Device _device = null;

        /// <summary>
        /// Sets and gets the Device property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public Device Device
        {
            get
            {
                return _device;
            }

            set
            {
                if (_device == value)
                {
                    return;
                }

                _device = value;
                RaisePropertyChanged(DevicePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="BayCount" /> property's name.
        /// </summary>
        public const string BayCountPropertyName = "BayCount";

        private int? _bayCount = null;

        /// <summary>
        /// Sets and gets the BayCount property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public int? BayCount
        {
            get
            {
                return _bayCount;
            }

            set
            {
                if (_bayCount == value)
                {
                    return;
                }

                _bayCount = value;
                RaisePropertyChanged(BayCountPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="DeviceDisplayState" /> property's name.
        /// </summary>
        public const string DeviceDisplayStatePropertyName = "DeviceDisplayState";

        private DeviceDisplayStates _deviceDisplayState = DeviceDisplayStates.Unknown;

        /// <summary>
        /// Sets and gets the DeviceDisplayState property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public DeviceDisplayStates DeviceDisplayState
        {
            get
            {
                return _deviceDisplayState;
            }

            set
            {
                if (_deviceDisplayState == value)
                {
                    return;
                }

                _deviceDisplayState = value;
                RaisePropertyChanged(DeviceDisplayStatePropertyName);
            }
        }

        public IEnumerable<int> DeviceLowBatteryAlertChoices
        {
            get
            {
                // 4 bit value in 5 minute steps, so total 16 options.
                for (int i = 0; i < 16; i++)
                {
                    yield return i * 5;
                }
            }
        }

        public IEnumerable<int> DeviceLowBatteryAlertIntervalChoices
        {
            get
            {
                // 4 bit value in 10 second steps, so total 16 options.
                for (int i = 0; i < 16; i++)
                {
                    yield return i * 10;
                }
            }
        }

        /// <summary>
        /// The <see cref="Batteries" /> property's name.
        /// </summary>
        public const string BatteriesPropertyName = "Batteries";

        private ObservableCollection<BatteryInformationViewModel> _batteries = null;

        /// <summary>
        /// Sets and gets the Batteries property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public ObservableCollection<BatteryInformationViewModel> Batteries
        {
            get
            {
                return _batteries;
            }

            set
            {
                if (_batteries == value)
                {
                    return;
                }

                _batteries = value;
                RaisePropertyChanged(BatteriesPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="ForceSaveDeviceData" /> property's name.
        /// </summary>
        public const string ForceSaveDeviceDataPropertyName = "ForceSaveDeviceData";

        private bool _forceSaveDeviceData = false;

        /// <summary>
        /// Sets and gets the ForceSaveDeviceData property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool ForceSaveDeviceData
        {
            get
            {
                return _forceSaveDeviceData;
            }

            set
            {
                if (_forceSaveDeviceData == value)
                {
                    return;
                }

                _forceSaveDeviceData = value;
                RaisePropertyChanged(ForceSaveDeviceDataPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="ActiveDeviceEvents" /> property's name.
        /// </summary>
        public const string ActiveDeviceEventsPropertyName = "ActiveDeviceEvents";

        private ObservableCollection<DeviceEvent> _activeDeviceEvents = new ObservableCollection<DeviceEvent>();

        /// <summary>
        /// Sets and gets the ActiveDeviceEvents property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public ObservableCollection<DeviceEvent> ActiveDeviceEvents
        {
            get
            {
                return _activeDeviceEvents;
            }

            set
            {
                if (_activeDeviceEvents == value)
                {
                    return;
                }

                _activeDeviceEvents = value;
                RaisePropertyChanged(ActiveDeviceEventsPropertyName);
            }
        }

        #endregion

    }
}
