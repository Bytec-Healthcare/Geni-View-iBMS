using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Engineer.GeniViewAgentCommunicationService;
using GeniView.Engineer.Model;
using NLog;
using System;
using System.IO;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

namespace GeniView.Engineer.Service
{
    /// <summary>
    /// Provides convenience methods for the service client such as event source and client recovery.
    /// Intended to be used as a singleton.
    /// </summary>
    public class AgentCommunicationServiceManager : Model.IAgentCommunicationServiceManager
    {
        // We wrap the WCF client to this wrapper for 3 reasons:
        // 1. To allow global event source for device callbacks.
        // 2. Safely execute and try to re-open the channel if error.
        // 3. Monitor devices globally, even when no UI for notification.
        // Use IoC to expose a single instance.

        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private AgentCommunicationServiceClient _client;

        private static object _syncRoot = new Object();

        public event EventHandler AgentWindowsServiceStatusChanged;

        public event EventHandler AgentCommunicationStatusChanged;

        public event EventHandler<DeviceChangedEventArgs<Device>> DeviceChanged;
        public event EventHandler<Device> AgentDeviceDataAvailable;
        public event EventHandler<ActiveDeviceEventsChangedEventArgs> ActiveDeviceEventsChanged;

        private string _errorMessage = "Error communicating with the Agent Communication Service.";

        // Device events and notifications.
        private IApplicationEventService _applicationEventService;

        private AgentWindowsServiceController _agentWindowsServiceController;

        public AgentCommunicationServiceManager(IApplicationEventService applicationEventService,
            AgentWindowsServiceController agentWindowsServiceController)
        {
            _applicationEventService = applicationEventService;
            _agentWindowsServiceController = agentWindowsServiceController;

            StartMonitoringService();
        }

        public bool IsAgentWindowsServiceRunning { get; private set; }

        public bool IsAgentCommunicationOpen { get; private set; }

        private void StartMonitoringService()
        {
            Task.Run(async () =>
            {
                while (true)
                {
                    UpdateAgentWindowsServiceStatus();

                    UpdateAgentCommunicationStatus();

                    // Try to restart communication if service is running and WCF state is not open.
                    if (IsAgentWindowsServiceRunning & !IsAgentCommunicationOpen)
                    {
                        try
                        {
                            CreateClient();
                        }
                        catch (Exception)
                        {
                        }
                    }

                    await Task.Delay(TimeSpan.FromSeconds(1));
                }
            });
        }

        private void CreateClient()
        {
            if (_client != null)
            {
                if (_client.State == CommunicationState.Opened)
                    return;

                if (_client.State == CommunicationState.Faulted)
                    _client.Abort();
                else
                    _client.Close();
            }

            AgentCommunicationServiceCallback callback = new AgentCommunicationServiceCallback();
            callback.DeviceChanged += (o, e) =>
                                    {
                                        OnDeviceChanged(e);
                                    };

            callback.AgentDeviceDataAvailable += (o, e) =>
                                    {
                                        OnAgentDeviceDataAvailable(e);
                                    };

            callback.ActiveDeviceEventsChanged += (o, e) =>
                                    {
                                        OnActiveDeviceEventsChanged(e);
                                    };

            InstanceContext context = new InstanceContext(callback);
            _client = new AgentCommunicationServiceClient(context);
            _client.Open();
        }

        private void UpdateAgentWindowsServiceStatus()
        {
            if (IsAgentWindowsServiceRunning != _agentWindowsServiceController.IsRunning)
            {
                IsAgentWindowsServiceRunning = _agentWindowsServiceController.IsRunning;

                OnAgentWindowsServiceStatusChanged();
            }
        }

        private void UpdateAgentCommunicationStatus()
        {
            bool isCommunicationOpen = _client?.State == CommunicationState.Opened;
            if (IsAgentCommunicationOpen != isCommunicationOpen)
            {
                IsAgentCommunicationOpen = isCommunicationOpen;
                OnDeviceCommunicationStatusChanged();
            }
        }

        private void OnAgentWindowsServiceStatusChanged()
        {
            string status = IsAgentWindowsServiceRunning ? "running" : "stopped";
            _logger.Info($"Agent Windows Service status changed to {status}.");

            AgentWindowsServiceStatusChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnDeviceCommunicationStatusChanged()
        {
            string status = IsAgentCommunicationOpen ? "open" : "closed";
            _logger.Info($"Agent Communication status changed to {status}.");

            AgentCommunicationStatusChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnDeviceChanged(DeviceChangedEventArgs<Device> e)
        {
            _logger.Info($"Device changed: event type - {e.EventType}, device type - {e.ChangedDevice.DeviceType}, device path - {e.ChangedDevice.DevicePath}.");

            string message = string.Empty;

            switch (e.EventType)
            {
                case DeviceChangedEventTypes.Attached:
                    message = "Device connected";
                    break;
                case DeviceChangedEventTypes.Detached:
                    message = "Device disconnected";
                    break;
                default:
                    break;
            }

            _applicationEventService.AddEvent(new ApplicationEvent() { EventType = NotificationTypes.Information, EventMessage = message, EventTime = DateTime.Now }, true);

            DeviceChanged?.Invoke(this, e);
        }

        private void OnAgentDeviceDataAvailable(Device e)
        {
            AgentDeviceDataAvailable?.Invoke(this, e);
        }

        private void OnActiveDeviceEventsChanged(ActiveDeviceEventsChangedEventArgs e)
        {
            _logger.Info($"Active Device Events changed: added - {e.AddedEvents.Count()}, removed - {e.RemovedEvents.Count()}.");

            // TODO: Should we handle currently active events, or just the events from this point onward?

            // Handle events
            var eventsToHandle = e.AddedEvents;

            if (eventsToHandle?.Count() > 0)
            {
                foreach (var item in eventsToHandle)
                {
                    var eventActionRule = DeviceEventActionMappings.GetActionRuleForEvent(item.UID);
                    NotificationTypes notificationType = NotificationTypes.Information;

                    switch (item.EventType)
                    {
                        case DeviceEventTypes.Information:
                            break;
                        case DeviceEventTypes.Warning:
                            notificationType = NotificationTypes.Warning;
                            break;
                        case DeviceEventTypes.Error:
                            // TODO: Consider adding error category for notifications as well.
                            notificationType = NotificationTypes.Critical;
                            break;
                        case DeviceEventTypes.Critical:
                            notificationType = NotificationTypes.Critical;
                            break;
                        default:
                            break;
                    }

                    // TODO: Consider separating app event from notification popups.
                    if (eventActionRule.AddToEventHistory)
                    {
                        _applicationEventService.AddEvent(
                            new ApplicationEvent()
                            {
                                EventType = notificationType,
                                EventMessage = item.Description,
                                EventTime = item.Timestamp
                            },
                            eventActionRule.ShowPopupNotification);
                    }

                }
            }

            ActiveDeviceEventsChanged?.Invoke(this, e);
        }

        /// <summary>
        /// Executes the given command to the client. If fails, it will try to re-create the client and try again.
        /// If fails for the second time, it will throw the exception that occurred.
        /// </summary>
        /// <typeparam name="TReturn">Return type depends on the command return type.</typeparam>
        /// <param name="operation">Command to execute</param>
        /// <returns>Returns the result of the command.</returns>
        public TReturn SafeExecute<TReturn>(Func<AgentCommunicationServiceClient, TReturn> operation)
        {
            try
            {
                if (IsAgentCommunicationOpen)
                    return operation(_client);
                else
                    return default(TReturn);
            }
            catch (ArgumentException ex)
            {
                // From PrivateCommands.

                _logger.Error(ex, _errorMessage);
                throw;
            }
            catch (IOException ex)
            {
                // From PrivateCommands.

                _logger.Error(ex, _errorMessage);
                throw;
            }
            catch (TimeoutException ex)
            {
                // From PrivateCommands.

                _logger.Error(ex, _errorMessage);
                throw;
            }
            catch (DeviceException ex)
            {
                // From PrivateCommands.

                _logger.Error(ex, _errorMessage);
                throw;
            }
            catch (FaultException ex)
            {
                // No need to abort here, should be errors from device.
                // FaultCodes will have our categories.

                _logger.Error(ex, _errorMessage);
                throw;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, _errorMessage);

                CreateClient();

                try
                {
                    return operation(_client);
                }
                catch
                {
                    // Something is really wrong. Maybe service is offline.
                    _logger.Fatal(ex, _errorMessage);
                    throw;
                }
            }
        }

        /// <summary>
        /// Executes the given command to the client. If fails, it will try to re-create the client and try again.
        /// If fails for the second time, it will throw the exception that occurred.
        /// </summary>
        /// <param name="operation">Command to execute</param>
        public void SafeExecute(Action<AgentCommunicationServiceClient> operation)
        {
            try
            {
                if (IsAgentCommunicationOpen)
                    operation(_client);
            }
            catch (ArgumentException ex)
            {
                // From PrivateCommands.

                _logger.Error(ex, _errorMessage);
                throw;
            }
            catch (IOException ex)
            {
                // From PrivateCommands.

                _logger.Error(ex, _errorMessage);
                throw;
            }
            catch (TimeoutException ex)
            {
                // From PrivateCommands.

                _logger.Error(ex, _errorMessage);
                throw;
            }
            catch (DeviceException ex)
            {
                // From PrivateCommands.

                _logger.Error(ex, _errorMessage);
                throw;
            }
            catch (FaultException ex)
            {
                // No need to abort here, should be errors from device.
                // FaultCodes will have our categories.

                _logger.Error(ex, _errorMessage);
                throw;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, _errorMessage);

                CreateClient();

                try
                {
                    operation(_client);
                }
                catch
                {
                    // Something is really wrong. Maybe service is offline.
                    _logger.Fatal(ex, _errorMessage);
                    throw;
                }
            }
        }
    }
}
