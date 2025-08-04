using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Data.Hardware;
using GeniView.Engineer.GeniViewAgentCommunicationService;
using GeniView.Engineer.Model;
using GeniView.Engineer.Service;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace GeniView.Engineer.ViewModel
{
    public class AgentControlViewModel : ViewModelBase, IDisposable
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private Model.IAgentCommunicationServiceManager _serviceManager;
        private IDialogService _dialogService;
        private AgentWindowsServiceController _agentWindowsServiceController;

        private CancellationTokenSource _agentServiceMonitoringCancelTokenSource;

        public AgentControlViewModel(Model.IAgentCommunicationServiceManager serviceManager,
            IDialogService dialogService,
            AgentWindowsServiceController agentWindowsServiceController)
        {
            if (IsInDesignMode)
            {
                // Code runs in Blend --> create design time data.
#if DEBUG
                AgentServiceStatuses = new List<AgentServiceStatusInfo>()
                {
                    new AgentServiceStatusInfo()
                    {
                        Name = "Service 1",
                        Status = GeniViewAgentCommunicationService.TaskStatus.Started
                    },
                    new AgentServiceStatusInfo()
                    {
                        Name = "Service 2",
                        Status = GeniViewAgentCommunicationService.TaskStatus.Started
                    },
                    new AgentServiceStatusInfo()
                    {
                        Name = "Service 3",
                        Status = GeniViewAgentCommunicationService.TaskStatus.Stopping
                    },
                    new AgentServiceStatusInfo()
                    {
                        Name = "Service 4",
                        Status = GeniViewAgentCommunicationService.TaskStatus.Stopped
                    },
                };
#endif
            }
            else
            {
                // Code runs "for real"

                _serviceManager = serviceManager;
                _serviceManager.AgentCommunicationStatusChanged += _serviceManager_AgentCommunicationStatusChanged;
                _dialogService = dialogService;
                _agentWindowsServiceController = agentWindowsServiceController;

                Initialize();

                StartMonitoringAgentServiceStatuses();
            }
        }

        private void Initialize()
        {
            IsServiceOffline = !_serviceManager.IsAgentCommunicationOpen;

            if (!IsServiceOffline)
            {
                PopulateDeviceList();
            }
            else
            {
                ClearDeviceList();
            }
        }

        public void Dispose()
        {
            System.Diagnostics.Debug.WriteLine("AgentControlViewModel disposing...");
            StopMonitoringAgentServiceStatuses();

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

        private void StartMonitoringAgentServiceStatuses()
        {
            _agentServiceMonitoringCancelTokenSource = new CancellationTokenSource();

            Task.Run(async () =>
            {
                try
                {
                    // Check if already canceled.
                    _agentServiceMonitoringCancelTokenSource.Token.ThrowIfCancellationRequested();

                    IsBusy = false;

                    while (true)
                    {
                        try
                        {
                            // Check for cancellation.
                            if (_agentServiceMonitoringCancelTokenSource.Token.IsCancellationRequested)
                                break;

                            IsAgentWindowsServiceRunning = _agentWindowsServiceController.IsRunning;

                            if (_serviceManager.IsAgentCommunicationOpen)
                                AgentServiceStatuses = await _serviceManager.SafeExecute(x => x.GetAgentServiceStatusesAsync());
                            else
                                AgentServiceStatuses = null;

                            await Task.Delay(TimeSpan.FromSeconds(1));
                        }
                        catch (Exception ex)
                        {
                            AgentServiceStatuses = null;
                        }
                    }
                }
                catch (Exception)
                {
                }
            }, _agentServiceMonitoringCancelTokenSource.Token);
        }

        private void StopMonitoringAgentServiceStatuses()
        {
            _agentServiceMonitoringCancelTokenSource?.Cancel();
        }

        private void PopulateDeviceList()
        {
            try
            {
                Devices = _serviceManager.SafeExecute(x => x.GetPhysicallyConnectedDevices());

                if (Devices != null && Devices.Count() > 0)
                    SelectedDevice = Devices.First();
            }
            catch (Exception ex)
            {
                ClearDeviceList();

                _logger.Error(ex, "Obtaining Device list from repository failed.");
            }
        }

        private void ClearDeviceList()
        {
            Devices = null;
            SelectedDevice = null;
        }

        private async Task StartAgentServicesAsync()
        {
            //IsBusy = true;

            try
            {
                await _serviceManager.SafeExecute(x => x.StartAgentServicesAsync());

                IsBusy = false;

                _logger.Info("Starting Agent Services succeeded.");
            }
            catch (Exception ex)
            {
                IsBusy = false;

                string message = "Starting Agent Services failed.";

                _logger.Error(ex, message);
                _dialogService.ShowMessageBox(NotificationTypes.Critical, message, null, NotificationButtons.OK);
            }
        }

        private async Task StopAgentServicesAsync()
        {
            //IsBusy = true;

            try
            {
                await _serviceManager.SafeExecute(x => x.StopAgentServicesAsync());

                IsBusy = false;

                _logger.Info("Stopping Agent Services succeeded.");
            }
            catch (Exception ex)
            {
                IsBusy = false;

                string message = "Stopping Agent Services failed.";

                _logger.Error(ex, message);
                _dialogService.ShowMessageBox(NotificationTypes.Critical, message, null, NotificationButtons.OK);
            }
        }

        private async Task StartAgentWindowsServiceAsync()
        {
            IsBusy = true;

            try
            {
                await _agentWindowsServiceController.StartAsync(TimeSpan.FromSeconds(10));

                IsBusy = false;

                _logger.Info("Starting Agent Windows Service succeeded.");
            }
            catch (Exception ex)
            {
                IsBusy = false;

                string message = "Starting Agent Windows Service failed.";

                _logger.Error(ex, message);
                _dialogService.ShowMessageBox(NotificationTypes.Critical, message, null, NotificationButtons.OK);
            }
        }

        private async Task StopAgentWindowsServiceAsync()
        {
            IsBusy = true;

            try
            {
                await _agentWindowsServiceController.StopAsync(TimeSpan.FromSeconds(10));

                IsBusy = false;

                _logger.Info("Stopping Agent Windows Service succeeded.");
            }
            catch (Exception ex)
            {
                IsBusy = false;

                string message = "Stopping Agent Windows Service failed.";

                _logger.Error(ex, message);
                _dialogService.ShowMessageBox(NotificationTypes.Critical, message, null, NotificationButtons.OK);
            }
        }

        #region Commands

        private RelayCommand _startAgentServicesCommand;

        /// <summary>
        /// Gets the StartAgentServicesCommand.
        /// </summary>
        public RelayCommand StartAgentServicesCommand
        {
            get
            {
                return _startAgentServicesCommand
                    ?? (_startAgentServicesCommand = new RelayCommand(
                    async () =>
                    {
                        await StartAgentServicesAsync();
                    },
                    () => IsBusy == false && IsServiceOffline == false && AgentServiceStatuses != null));
            }
        }

        private RelayCommand _stopAgentServicesCommand;

        /// <summary>
        /// Gets the StopAgentServicesCommand.
        /// </summary>
        public RelayCommand StopAgentServicesCommand
        {
            get
            {
                return _stopAgentServicesCommand
                    ?? (_stopAgentServicesCommand = new RelayCommand(
                    async () =>
                    {
                        await StopAgentServicesAsync();
                    },
                    () => IsBusy == false && IsServiceOffline == false && AgentServiceStatuses != null));
            }
        }

        private RelayCommand _startAgentWindowsServiceCommand;

        /// <summary>
        /// Gets the StartAgentWindowsServiceCommand.
        /// </summary>
        public RelayCommand StartAgentWindowsServiceCommand
        {
            get
            {
                return _startAgentWindowsServiceCommand
                    ?? (_startAgentWindowsServiceCommand = new RelayCommand(
                   async () =>
                   {
                       await StartAgentWindowsServiceAsync();
                   },
                   () => IsBusy == false && !IsAgentWindowsServiceRunning));
            }
        }

        private RelayCommand _stopAgentWindowsServiceCommand;

        /// <summary>
        /// Gets the StopAgentWindowsServiceCommand.
        /// </summary>
        public RelayCommand StopAgentWindowsServiceCommand
        {
            get
            {
                return _stopAgentWindowsServiceCommand
                    ?? (_stopAgentWindowsServiceCommand = new RelayCommand(
                    async () =>
                    {
                        await StopAgentWindowsServiceAsync();
                    },
                    () => IsBusy == false && IsAgentWindowsServiceRunning));
            }
        }

        private RelayCommand _sendDeviceCommandCommand;

        /// <summary>
        /// Gets the SendDeviceCommandCommand.
        /// </summary>
        public RelayCommand SendDeviceCommandCommand
        {
            get
            {
                return _sendDeviceCommandCommand
                    ?? (_sendDeviceCommandCommand = new RelayCommand(
                    () =>
                    {
                        try
                        {
                            DeviceCommandResponse = null;

                            if (string.IsNullOrWhiteSpace(DeviceCommand))
                                throw new InvalidOperationException("Command cannot be empty.");

                            DeviceCommandResponse = _serviceManager.SafeExecute(x => x.ExecuteDeviceCommand(SelectedDevice, DeviceCommand));

                            _logger.Info($"Sending Device Command succeeded: {DeviceCommand}.");
                        }
                        catch (Exception ex)
                        {
                            string message = "Sending Device Command failed.";

                            _logger.Error(ex, message);
                            _dialogService.ShowMessageBox(NotificationTypes.Critical, message, ex.Message, NotificationButtons.OK);
                        }
                    },
                    () => IsBusy == false && IsServiceOffline == false && SelectedDevice != null));
            }
        }

        private RelayCommand _copyDeviceCommandResonseToClipboardCommand;

        /// <summary>
        /// Gets the CopyDeviceCommandResonseToClipboardCommand
        /// </summary>
        public RelayCommand CopyDeviceCommandResonseToClipboardCommand
        {
            get
            {
                return _copyDeviceCommandResonseToClipboardCommand
                    ?? (_copyDeviceCommandResonseToClipboardCommand = new RelayCommand(
                    () =>
                    {
                        try
                        {
                            Clipboard.SetText(DeviceCommandResponse);
                        }
                        catch (Exception)
                        {
                        }
                    },
                    () => string.IsNullOrWhiteSpace(DeviceCommandResponse) == false));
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
        /// The <see cref="AgentServiceStatuses" /> property's name.
        /// </summary>
        public const string AgentServiceStatusesPropertyName = "AgentServiceStatuses";

        private IEnumerable<AgentServiceStatusInfo> _agentServiceStatuses = null;

        /// <summary>
        /// Sets and gets the AgentServiceStatuses property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public IEnumerable<AgentServiceStatusInfo> AgentServiceStatuses
        {
            get
            {
                return _agentServiceStatuses;
            }

            set
            {
                if (_agentServiceStatuses == value)
                {
                    return;
                }

                _agentServiceStatuses = value;
                RaisePropertyChanged(AgentServiceStatusesPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="IsAgentWindowsServiceRunning" /> property's name.
        /// </summary>
        public const string IsAgentWindowsServiceRunningPropertyName = "IsAgentWindowsServiceRunning";

        private bool _isAgentWindowsServiceRunning = false;

        /// <summary>
        /// Sets and gets the IsAgentWindowsServiceRunning property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsAgentWindowsServiceRunning
        {
            get
            {
                return _isAgentWindowsServiceRunning;
            }

            set
            {
                if (_isAgentWindowsServiceRunning == value)
                {
                    return;
                }

                _isAgentWindowsServiceRunning = value;
                RaisePropertyChanged(IsAgentWindowsServiceRunningPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="Devices" /> property's name.
        /// </summary>
        public const string DevicesPropertyName = "Devices";

        private IEnumerable<Device> _devices = null;

        /// <summary>
        /// Sets and gets the Devices property.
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
        /// Sets and gets the SelectedDevice property.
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
        /// The <see cref="DeviceCommand" /> property's name.
        /// </summary>
        public const string DeviceCommandPropertyName = "DeviceCommand";

        private string _deviceCommand = null;

        /// <summary>
        /// Sets and gets the DeviceCommand property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public string DeviceCommand
        {
            get
            {
                return _deviceCommand;
            }

            set
            {
                if (_deviceCommand == value)
                {
                    return;
                }

                _deviceCommand = value;
                RaisePropertyChanged(DeviceCommandPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="DeviceCommandResponse" /> property's name.
        /// </summary>
        public const string DeviceCommandResponsePropertyName = "DeviceCommandResponse";

        private string _deviceCommandResponse = null;

        /// <summary>
        /// Sets and gets the DeviceCommandResponse property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public string DeviceCommandResponse
        {
            get
            {
                return _deviceCommandResponse;
            }

            set
            {
                if (_deviceCommandResponse == value)
                {
                    return;
                }

                _deviceCommandResponse = value;
                RaisePropertyChanged(DeviceCommandResponsePropertyName);
            }
        }

        #endregion
    }
}
