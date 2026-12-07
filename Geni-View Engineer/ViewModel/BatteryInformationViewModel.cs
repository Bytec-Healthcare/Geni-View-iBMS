using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Data;
using GeniView.Data.Hardware;
using GeniView.Engineer.Model;
using NLog;
using System;
using System.Linq;

namespace GeniView.Engineer.ViewModel
{
    public class BatteryInformationViewModel : ViewModelBase, IDisposable
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private IAgentCommunicationServiceManager _serviceManager;
        private IDialogService _dialogService;
        private IAuthenticationService _authenticationService;

        private bool _isRunning = true;

        private DeviceBay _originalData;

        public BatteryInformationViewModel(IAgentCommunicationServiceManager serviceManager, IDialogService dialogService, IAuthenticationService authenticationService)
        {
            if (IsInDesignMode)
            {
                // Code runs in Blend --> create design time data.
#if DEBUG
                Device = DesignData.DeviceDesignData.Device;
                DeviceBay = DesignData.DeviceDesignData.Device.AgentDeviceLog.BayData.FirstOrDefault();
                Bay = 2;
#endif
            }
            else
            {
                // Code runs "for real"

                _serviceManager = serviceManager;
                _serviceManager.AgentDeviceDataAvailable += _serviceManager_AgentDeviceDataAvailable;

                _dialogService = dialogService;

                _authenticationService = authenticationService;
                _authenticationService.AuthenticationStatusChanged += _authenticationService_AuthenticationStatusChanged;
                IsAdminMode = _authenticationService.IsAuthenticated;
            }
        }

        public void Dispose()
        {
            System.Diagnostics.Debug.WriteLine("BatteryInformationViewModel disposing...");

            _isRunning = false;

            if (_serviceManager != null)
            {
                _serviceManager.AgentDeviceDataAvailable -= _serviceManager_AgentDeviceDataAvailable;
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
            UpdateDeviceData(e);
        }

        private void UpdateDeviceData(Device device)
        {
            if (_isRunning == false)
                return;

            // If editing, don't assign data.
            if (IsInEditMode == false)
            {
                try
                {
                    // Process new data only if device matches with the device assigned to this VM.
                    if (Device != null && Bay != null && Device.DevicePath == device.DevicePath)
                    {
                        Device = device;
                        DeviceBay = device.AgentDeviceLog.BayData.ElementAt(Bay.Value - 1);

                        if (DeviceBay != null)
                        {
                            IsDeviceBayEmpty = !DeviceBay.IsBatteryPresent;
                        }
                        else
                        {
                            IsDeviceBayEmpty = true;
                        }

                        IsBusy = false;
                    }
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Updating device data failed.");
                }
            }
        }

        #region Commands

        private RelayCommand _saveBatterySettingsCommand;

        /// <summary>
        /// Gets the SaveBatterySettingsCommand.
        /// </summary>
        public RelayCommand SaveBatterySettingsCommand
        {
            get
            {
                return _saveBatterySettingsCommand
                    ?? (_saveBatterySettingsCommand = new RelayCommand(
                    () =>
                    {
                        try
                        { // Check for overlows in casting to unsigned for SN and OEM No. We use int for code first db creation (unsigned not supported).

                            bool serialChanged = DeviceBay.Battery.SerialNumberCode != _originalData.Battery.SerialNumberCode;
                            bool oemChanged = DeviceBay.Battery.BatterySettings.OemIdentifier != _originalData.Battery.BatterySettings.OemIdentifier;
                            bool serviceChanged = DeviceBay.Battery.BatterySettings.ServiceSettings.ServiceInterval != _originalData.Battery.BatterySettings.ServiceSettings.ServiceInterval;

                            if (serialChanged || oemChanged || serviceChanged)
                            {
                                if (serialChanged)
                                {
                                    long? code = DeviceBay.Battery.SerialNumberCode;
                                    if (code == null || code < 0 || code > uint.MaxValue)
                                        throw new ArgumentException("Serial number code must be a hex value up to 8 digits.");

                                    uint serial = (uint)code.Value;
                                    _serviceManager.SafeExecute(x => x.SetBatterySerialNumber(DeviceSecurityTokens.SetBatterySerialNumber, Device, Bay.Value, serial));
                                    DeviceBay.Battery.SerialNumber = DataHelpers.BatterySerialNumberCodeToSerialNumber(serial);
                                }

                                if (oemChanged)
                                {
                                    int oem = DeviceBay.Battery.BatterySettings.OemIdentifier;
                                    if (oem < 0 || oem > ushort.MaxValue)
                                        throw new ArgumentException("OEM identifier must be a hex value up to 4 digits.");

                                    _serviceManager.SafeExecute(x => x.SetBatteryOemIdentifier(DeviceSecurityTokens.SetBatteryOemIdentifier, Device, Bay.Value, (ushort)oem));
                                }

                                if (serviceChanged)
                                    _serviceManager.SafeExecute(x => x.SetBatteryServiceSettings(Device, Bay.Value, DeviceBay.Battery.BatterySettings.ServiceSettings.ServiceInterval));

                                IsInEditMode = false;

                                string message = "Saving Battery Settings succeeded.";

                                _logger.Info(message);

                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }

                            IsInEditMode = false;
                        }
                        catch (Exception ex)
                        {
                            string message = "Saving Battery Settings failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode && Device != null && Device.IsOpen));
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
                        DeviceBay = _originalData.DeepCopy();

                        // End edit mode.
                        IsInEditMode = false;
                    },
                    () => IsInEditMode));
            }
        }

        private RelayCommand _resetBatteryServiceSettingsCommand;

        /// <summary>
        /// Gets the ResetBatteryServiceSettingsCommand.
        /// </summary>
        public RelayCommand ResetBatteryServiceSettingsCommand
        {
            get
            {
                return _resetBatteryServiceSettingsCommand
                    ?? (_resetBatteryServiceSettingsCommand = new RelayCommand(
                    () =>
                    {
                        try
                        {
                            if (_dialogService.ShowMessageBox(NotificationTypes.Warning, "Are you sure you wish to reset Battery service settings?",
                                "This action cannot be undone.", NotificationButtons.YesNo) == true)
                            {
                                // Writing to this command will reset the service counter.
                                _serviceManager.SafeExecute(x => x.SetBatteryServiceSettings(Device, Bay.Value, DeviceBay.Battery.BatterySettings.ServiceSettings.ServiceInterval));

                                string message = "Resetting Battery Service Settings succeeded.";

                                _logger.Info(message);

                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                        }
                        catch (Exception ex)
                        {
                            string message = "Resetting Battery Service Settings failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode && Device != null && Device.IsOpen));
            }
        }

#if ENGINEER
        private RelayCommand _eraseBatteryLogsCommand;

        /// <summary>
        /// Gets the EraseBatteryLogsCommand.
        /// </summary>
        public RelayCommand EraseBatteryLogsCommand
        {
            get
            {
                return _eraseBatteryLogsCommand
                    ?? (_eraseBatteryLogsCommand = new RelayCommand(
                    () =>
                    {
                        try
                        {
                            if (_dialogService.ShowMessageBox(NotificationTypes.Warning, "Are you sure you wish to erase Battery internal logs?",
                                "This action cannot be undone.", NotificationButtons.YesNo) == true)
                            {
                                _serviceManager.SafeExecute(x => x.EraseBatteryLogs(DeviceSecurityTokens.EraseBatteryLogs, Device, Bay.Value));

                                string message = "Erasing Battery internal logs succeeded.";

                                _logger.Info(message);

                                _dialogService.ShowMessageBox(NotificationTypes.Information, message, null, NotificationButtons.OK);
                            }
                        }
                        catch (Exception ex)
                        {
                            string message = "Erasing Battery internal logs failed.";

                            _logger.Error(ex, message);

                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsInEditMode && Device != null && Device.IsOpen));
            }
        }
#endif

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
                if (_isInEditMode == value)
                {
                    return;
                }

                _isInEditMode = value;

                if (_isInEditMode)
                {
                    // Temporarily keep the original data for cancellation support.
                    _originalData = DeviceBay.DeepCopy();
                }
                else
                {
                    _originalData = null;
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

            set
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
                RaisePropertyChanged(IsAdminModePropertyName);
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
        /// The <see cref="Bay" /> property's name.
        /// </summary>
        public const string BayPropertyName = "Bay";

        private int? _bay = null;

        /// <summary>
        /// Sets and gets the Bay property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public int? Bay
        {
            get
            {
                return _bay;
            }

            set
            {
                if (_bay == value)
                {
                    return;
                }

                _bay = value;
                RaisePropertyChanged(BayPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="DeviceBay" /> property's name.
        /// </summary>
        public const string DeviceBayPropertyName = "DeviceBay";

        private DeviceBay _deviceBay = null;

        /// <summary>
        /// Sets and gets the DeviceBay property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public DeviceBay DeviceBay
        {
            get
            {
                return _deviceBay;
            }

            set
            {
                if (_deviceBay == value)
                {
                    return;
                }

                _deviceBay = value;
                RaisePropertyChanged(DeviceBayPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="IsDeviceBayEmpty" /> property's name.
        /// </summary>
        public const string IsDeviceBayEmptyPropertyName = "IsDeviceBayEmpty";

        private bool _isDeviceBayEmpty = true;

        /// <summary>
        /// Sets and gets the IsDeviceBayEmpty property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsDeviceBayEmpty
        {
            get
            {
                return _isDeviceBayEmpty;
            }

            set
            {
                if (_isDeviceBayEmpty == value)
                {
                    return;
                }

                _isDeviceBayEmpty = value;
                RaisePropertyChanged(IsDeviceBayEmptyPropertyName);
            }
        }

        #endregion
    }
}
