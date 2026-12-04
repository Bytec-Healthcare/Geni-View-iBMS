using GeniView.Data.Agent;
using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Hardware.Service.Agent;
using GeniView.Hardware.Service.Repository;
using NLog;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GeniView.Hardware.Service
{
    /// <summary>
    /// Continuously monitors devices and adds data to repository.
    /// Implemented as a thread-safe singleton. Source: https://msdn.microsoft.com/en-us/library/ff650316.aspx.
    /// </summary>
    internal sealed class DeviceMonitorService : ContinuousTask
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private static volatile DeviceMonitorService instance;
        private static object syncRoot = new Object();

        private DeviceHelper _deviceHelper;

        private ConcurrentDictionary<string, Device> _devicesWithData; // Device Path keyed
        private ConcurrentDictionary<string, List<DeviceEvent>> _activeDeviceEvents; // SN keyed

        private DeviceEventChecker _eventsChecker;

        public event EventHandler<DeviceChangedEventArgs<Device>> DeviceChanged;
        public event EventHandler<Device> AgentDeviceDataAvailable;
        public event EventHandler<ActiveDeviceEventsChangedEventArgs> ActiveDeviceEventsChanged;

        private DeviceMonitorService()
        {
            _deviceHelper = new DeviceHelper();
            _devicesWithData = new ConcurrentDictionary<string, Device>();
            _activeDeviceEvents = new ConcurrentDictionary<string, List<DeviceEvent>>();

            _eventsChecker = new DeviceEventChecker();
        }

        public static DeviceMonitorService Instance
        {
            get
            {
                if (instance == null)
                {
                    lock (syncRoot)
                    {
                        if (instance == null)
                        {
                            instance = new DeviceMonitorService();
                            instance.StatusChanged += Instance_StatusChanged;
                        }
                    }
                }

                return instance;
            }
        }

        private static void Instance_StatusChanged(object sender, TaskStatus e)
        {
            _logger.Info($"Device Monitor Service {e}.");
        }

        protected override async Task ExecuteTaskAsync(CancellationToken cancellationToken)
        {
            try
            {
                // Check if already canceled.
                cancellationToken.ThrowIfCancellationRequested();

                Stopwatch sw = Stopwatch.StartNew();

                while (true)
                {
                    RetrieveAgentDeviceData();

                    await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);

                    if (sw.ElapsedMilliseconds >= (AgentSettingsManager.GetSettings().AgentDeviceDataLoggingIntervalSeconds * 1000))
                    {
                        AddAgentDataToRepository();
                        sw.Restart();
                    }

                    // Check for cancellation.
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                // Clear cached data.
                ClearDeviceList();
                ClearActiveDeviceEvents();
            }
        }

        private void ClearDeviceList()
        {
            // Remove each item one at a time raising event so the clients can take proper action.
            var devicePaths = _devicesWithData.Select(kv => kv.Key);

            foreach (var item in devicePaths)
            {
                Device removedDevice = null;
                _devicesWithData.TryRemove(item, out removedDevice);

                if (removedDevice != null)
                    OnDeviceChanged(new DeviceChangedEventArgs<Device>(removedDevice, DeviceChangedEventTypes.Detached, GetDevices()));
            }
        }

        private void ClearActiveDeviceEvents()
        {
            // Remove each item one at a time raising event so the clients can take proper action.
            var deviceSerials = _activeDeviceEvents.Select(kv => kv.Key);

            foreach (var item in deviceSerials)
            {
                List<DeviceEvent> removedDeviceEvents = null;
                _activeDeviceEvents.TryRemove(item, out removedDeviceEvents);

                if (removedDeviceEvents != null)
                    OnActiveDeviceEventsChanged(new ActiveDeviceEventsChangedEventArgs(new List<DeviceEvent>(), removedDeviceEvents.AsEnumerable(), new List<DeviceEvent>()));
            }
        }

        public IEnumerable<Device> GetDevices()
        {
            return _devicesWithData.Select(kv => kv.Value).AsEnumerable();
        }
        public Device GetAgentDeviceData(Device device)
        {
            Device deviceWithData = null;
            if (_devicesWithData.TryGetValue(device.DevicePath, out deviceWithData))
                return deviceWithData;
            else
                return null;
        }

        public IEnumerable<DeviceEvent> GetActiveDeviceEvents(Device device)
        {
            if (_activeDeviceEvents.ContainsKey(device.SerialNumber))
                return _activeDeviceEvents[device.SerialNumber].AsEnumerable();
            else
                return new List<DeviceEvent>().AsEnumerable();
        }

        private void RetrieveAgentDeviceData()
        {
            try
            {
                var connectedUsbDevices = DeviceManager.Instance.GetDevices();

                // Remove devices that are no longer connected.
                var disconnectedDevicePaths = _devicesWithData.Select(kv => kv.Key).Except(connectedUsbDevices.Select(d => d.DevicePath));

                foreach (var item in disconnectedDevicePaths)
                {
                    Device removedDevice = null;
                    _devicesWithData.TryRemove(item, out removedDevice);

                    if (removedDevice != null)
                        OnDeviceChanged(new DeviceChangedEventArgs<Device>(removedDevice, DeviceChangedEventTypes.Detached, GetDevices()));
                }

                // Update data for each connected device.
                foreach (var usbDevice in connectedUsbDevices)
                {
                    var deviceWithData = _deviceHelper.GetAgentDeviceData(_deviceHelper.CreateDevice(usbDevice));

                    Device addedDevice = null;

                    _devicesWithData.AddOrUpdate(deviceWithData.DevicePath,
                        (k) =>                                   // Add 
                        {
                            addedDevice = deviceWithData;
                            return deviceWithData;
                        },
                        (k, v) => { return deviceWithData; });   // Update

                    // addedDevice not being null means add function was called above.
                    if (addedDevice != null)
                        OnDeviceChanged(new DeviceChangedEventArgs<Device>(addedDevice, DeviceChangedEventTypes.Attached, GetDevices()));

                    // Make sure this event is raised after device changed event so the device is added to client list first.
                    OnAgentDeviceDataAvailable(deviceWithData);

                    // Sync time.
                    SyncDeviceTimeIfEnabled(deviceWithData);
                }

                // Check for events.
                UpdateDeviceEvents(_devicesWithData.Select(kv => kv.Value));
            }
            catch (Exception ex)
            {
                string message = "Retrieving Device data failed.";
                _logger.Error(ex, message);
            }
        }

        private void OnDeviceChanged(DeviceChangedEventArgs<Device> e)
        {
            DeviceChanged?.Invoke(this, e);
        }

        private void OnAgentDeviceDataAvailable(Device e)
        {
            AgentDeviceDataAvailable?.Invoke(this, e);
        }

        private void OnActiveDeviceEventsChanged(ActiveDeviceEventsChangedEventArgs e)
        {
            ActiveDeviceEventsChanged?.Invoke(this, e);
        }

        private DeviceLocation GetDeviceLocation()
        {
            return DeviceLocationService.Instance.Location;
        }

        private void SyncDeviceTimeIfEnabled(Device device)
        {
            try
            {
                // Sync device time if option is enabled.
                if (Properties.Settings.Default.AutomaticDeviceTimeSyncEnabled && device.DeviceSettings != null && device.DeviceSettings.DeviceTime.HasValue)
                {
                    if (Math.Abs(device.DeviceSettings.DeviceTime.Value.Subtract(DateTime.Now).TotalSeconds) > Properties.Settings.Default.AutomaticDeviceTimeSyncToleranceSeconds)
                    {
                        _deviceHelper.GetUsbDevice(device).Commands.SetDeviceTime(DateTime.Now);

                        string message = "Device " + device.SerialNumber + " time exceeded tolerance limit of " + Properties.Settings.Default.AutomaticDeviceTimeSyncToleranceSeconds + " seconds. Automatically synced device time.";

                        _logger.Info(message);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private void AddAgentDataToRepository()
        {
            AgentSettings agentSettings = AgentSettingsManager.GetSettings();

            if (agentSettings.AgentDeviceDataLoggingEnabled)
            {
                try
                {
                    DeviceLocation currentDeviceLocation = GetDeviceLocation();

                    foreach (var device in _devicesWithData)
                    {
                        AddAgentDataToRepository(device.Value, currentDeviceLocation);
                    }
                }
                catch (Exception ex)
                {
                    string message = "Adding Device data to repository failed.";
                    _logger.Error(ex, message);
                }
            }
        }

        private void AddAgentDataToRepository(Device device, DeviceLocation currentDeviceLocation)
        {
            try
            {
                DeviceDataRepository repo = new DeviceDataRepository();

                // Add location data.
                device.AgentDeviceLog.Location = currentDeviceLocation;

                // Pass a copy, otherwise WCF will complain about proxy.
                repo.AddAgentDeviceData(device.DeepCopy());

                _logger.Info("Added Device data to repository.");
            }
            catch (Exception ex)
            {
                string message = "Adding Device data to repository failed.";
                _logger.Error(ex, message);
            }
        }

        private void AddnternalDeviceLogToRepository(string deviceSerialNumber, InternalDeviceLog deviceLog)
        {
            try
            {
                DeviceDataRepository repo = new DeviceDataRepository();

                // Pass a copy, otherwise WCF will complain about proxy.
                repo.AddInternalDeviceLog(deviceSerialNumber, deviceLog.DeepCopy());

                _logger.Info("Added Device internal log repository.");
            }
            catch (Exception ex)
            {
                string message = "Adding Device internal log to repository failed.";
                _logger.Error(ex, message);
            }
        }

        private void UpdateDeviceEvents(IEnumerable<Device> devices)
        {
            // Remove devices that are no longer connected.
            var disconnectedDevicesSerials = _activeDeviceEvents.Select(kv => kv.Key).Except(devices.Select(d => d.SerialNumber));

            foreach (var item in disconnectedDevicesSerials)
            {
                List<DeviceEvent> removedDeviceEvents = null;
                _activeDeviceEvents.TryRemove(item, out removedDeviceEvents);

                if (removedDeviceEvents != null)
                    OnActiveDeviceEventsChanged(new ActiveDeviceEventsChangedEventArgs(new List<DeviceEvent>(), removedDeviceEvents.AsEnumerable(), new List<DeviceEvent>()));
            }

            // Update events for each connected device.
            foreach (var device in devices)
            {
                if (device == null || string.IsNullOrWhiteSpace(device.SerialNumber) || device.AgentDeviceLog == null)
                    continue;

                // Check for Device events.
                var incomingEvents = _eventsChecker.CheckForEvents(device.SerialNumber, device.AgentDeviceLog, device.InternalDeviceLog);

                List<DeviceEvent> addedEvents = new List<DeviceEvent>();
                List<DeviceEvent> removedEvents = new List<DeviceEvent>();

                if (incomingEvents.Count() > 0)
                {
                    _activeDeviceEvents.AddOrUpdate(device.SerialNumber,
                                                    (k) =>     // Add key if it does not exist.
                                                    {
                                                        AddDeviceEventToRepository(device, incomingEvents);

                                                        addedEvents.AddRange(incomingEvents);

                                                        return new List<DeviceEvent>(incomingEvents);
                                                    },
                                                    (k, v) =>  // Update key if it exists.
                                                    {
                                                        var newEvents = incomingEvents.Except(v).ToList();
                                                        AddDeviceEventToRepository(device, newEvents);
                                                        newEvents.ForEach(x => v.Add(x));

                                                        addedEvents.AddRange(newEvents);

                                                        return v;
                                                    });
                }

                // Clear expired events.
                if (_activeDeviceEvents.ContainsKey(device.SerialNumber))
                {
                    var expiredEvents = _activeDeviceEvents[device.SerialNumber].Except(incomingEvents).ToList();

                    removedEvents.AddRange(expiredEvents);

                    foreach (var item in expiredEvents)
                    {
                        _activeDeviceEvents[device.SerialNumber].Remove(item);
                    }
                }

                // Raise event.
                if (addedEvents.Count() > 0 || removedEvents.Count() > 0)
                    OnActiveDeviceEventsChanged(new ActiveDeviceEventsChangedEventArgs(addedEvents.AsEnumerable(), removedEvents.AsEnumerable(), GetActiveDeviceEvents(device)));
            }
        }

        private void AddDeviceEventToRepository(Device device, IEnumerable<DeviceEvent> deviceEvents)
        {
            if (device == null || String.IsNullOrWhiteSpace(device.SerialNumber) || deviceEvents?.Count() == 0)
                return;

            try
            {
                DeviceDataRepository repo = new DeviceDataRepository();
                DeviceDataPublisher publisher = new DeviceDataPublisher();

                // Add the corresponding agent data to repo here, otherwise the periodic adding while monitoring might skip it.
                if (deviceEvents.Any(x => x.Source == DeviceEventSources.AgentDeviceLog))
                    AddAgentDataToRepository(device, GetDeviceLocation());

                // Add the corresponding device internal log to repo.
                if (deviceEvents.Any(x => x.Source == DeviceEventSources.InternalDeviceLog))
                    AddnternalDeviceLogToRepository(device.SerialNumber, device.InternalDeviceLog);

                foreach (var item in deviceEvents)
                {
                    // Pass a copy, otherwise WCF will complain about proxy.
                    repo.AddDeviceEvent(device.SerialNumber, item.DeepCopy());

                    // Also publish the event to Cloud right away.
                    publisher.PublishNewDeviceEvents(device.SerialNumber);
                }

                _logger.Info("Added Device event to repository.");
            }
            catch (Exception ex)
            {
                string message = "Adding Device event to repository failed.";
                _logger.Error(ex, message);
            }
        }
    }
}
