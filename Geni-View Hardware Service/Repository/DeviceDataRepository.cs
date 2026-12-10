using GeniView.Data.Agent;
using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Hardware.Service.Agent;
using GeniView.Hardware.Service.GeniViewCloudDeviceDataPublishService;
using NLog;
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Device = GeniView.Data.Hardware.Device;
using Battery = GeniView.Data.Hardware.Battery;
using DeviceEvent = GeniView.Data.Hardware.Event.DeviceEvent;
using InternalDeviceLog = GeniView.Data.Hardware.InternalDeviceLog;
using InternalBatteryLog = GeniView.Data.Hardware.InternalBatteryLog;
using System.Linq;

namespace GeniView.Hardware.Service.Repository
{
    internal class DeviceDataRepository
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        // Too high will cause WCF message limit error, so need to adjust WCF message sizes.
        private const int DEVICE_DATA_LOCAL_PAGE_SIZE = 10000; // Maximum data sent in each method call.

        public DeviceDataRepository()
        {

        }

        public void AddDeviceEvent(string deviceSerialNumber, DeviceEvent deviceEvent)
        {
            // Don't log without SN.
            if (String.IsNullOrWhiteSpace(deviceSerialNumber))
                return;

            try
            {
                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    // For performance, use explicit loading.

                    Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == deviceSerialNumber);

                    if (originalDevice != null)
                    {
                        // Insert appears to be loading the whole collection which is problematic for large data.
                        // Load only the data matching what is to be inserted for PK violation (existing data) checks, then insert what is new.
                        originalDevice.DeviceEventCollection = db.Entry(originalDevice).Collection(x => x.DeviceEventCollection)
                                                                                       .Query()
                                                                                       .Where(x => x.UID == deviceEvent.UID && x.Timestamp == deviceEvent.Timestamp)
                                                                                       .ToList();

                        // Add only if does not exist already.
                        if (originalDevice.DeviceEventCollection.Count == 0)
                        {
                            originalDevice.DeviceEventCollection.Add(deviceEvent);
                            db.SaveChanges();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                string message = "Adding Device event to repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        public void AddInternalDeviceLog(string deviceSerialNumber, InternalDeviceLog deviceLog)
        {
            // Don't log without SN.
            if (String.IsNullOrWhiteSpace(deviceSerialNumber))
                return;

            // Don't try if data is null.
            if (deviceLog == null)
                return;

            try
            {
                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    // For performance, use explicit loading.

                    Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == deviceSerialNumber);

                    if (originalDevice != null)
                    {
                        // Insert appears to be loading the whole collection which is problematic for large data.
                        // Load only the data matching what is to be inserted for PK violation (existing data) checks, then insert what is new.
                        originalDevice.InternalDeviceLogCollection = db.Entry(originalDevice).Collection(x => x.InternalDeviceLogCollection)
                                                                                             .Query()
                                                                                             .Where(x => x.LogIndex == deviceLog.LogIndex)
                                                                                             .ToList();

                        // Add only if does not exist already.
                        if (originalDevice.InternalDeviceLogCollection.Count == 0)
                        {
                            originalDevice.InternalDeviceLogCollection.Add(deviceLog);
                        }
                    }

                    if (deviceLog.InternalBatteryLogs != null)
                    {
                        foreach (var batteryLog in deviceLog.InternalBatteryLogs)
                        {
                            AddInternalBatteryLog(db, batteryLog);
                        }
                    }

                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                string message = "Adding Device Internal log to repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        public void AddInternalBatteryLog(InternalBatteryLog batteryLog)
        {
            // Don't try if data is null.
            if (batteryLog == null || batteryLog.BatterySerialNumberCode == 0)
                return;

            try
            {
                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    // For performance, use explicit loading.

                    AddInternalBatteryLog(db, batteryLog);

                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                string message = "Adding Battery Internal log to repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        private void AddInternalBatteryLog(GeniViewDataRepository db, InternalBatteryLog batteryLog)
        {
            Battery originalBattery = db.Batteries.FirstOrDefault(x => x.SerialNumberCode == batteryLog.BatterySerialNumberCode);

            if (originalBattery != null)
            {
                // NOTE: Originally, we only add battery log to db if log with same index does not exist for given battery.
                //       It appears that device logs can have same battery log embedded, but with different device log indices obviosly.
                //       Due to this, many battery logs would be "missing" in joint device log + battery log queries.
                //       To fix this, we allow battery log index to be non-unique, but batterylog index + device log index should be unique.

                // Insert appears to be loading the whole collection which is problematic for large data.
                // Load only the data matching what is to be inserted for PK violation (existing data) checks, then insert what is new.
                originalBattery.InternalBatteryLogCollection = db.Entry(originalBattery).Collection(x => x.InternalBatteryLogCollection)
                                                                                        .Query()
                                                                                        .Where(x => x.UniqueLogIndex == batteryLog.UniqueLogIndex)
                                                                                        .ToList();

                // Add only if does not exist already.
                if (originalBattery.InternalBatteryLogCollection.Count == 0)
                {
                    originalBattery.InternalBatteryLogCollection.Add(batteryLog);
                }
            }
            else
            {
                // If battery is not in DB, create new battery to preserve FK in DB.
                // This could happen if device logged battery while not connected to Agent for a battery,
                // which is removed before communicating with Agent.
                Battery newBattery = new Battery(batteryLog.BatterySerialNumberCode)
                {
                    FirmwareVersion = batteryLog.BatteryFirmwareVersion,
                    InternalBatteryLogCollection = new List<InternalBatteryLog>() { batteryLog }
                };

                // Don't log without SN.
                if (newBattery.SerialNumberCode != null && newBattery.SerialNumberCode != 0)
                {
                    db.Batteries.Add(newBattery);
                }
            }
        }

        public void AddAgentDeviceData(Device device)
        {
            // Don't log without SN.
            if (device.SerialNumber == null || device.AgentDeviceLog == null)
                return;

            try
            {
                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    // The sample and the settings are separate rows. The navigation
                    // lists are not loaded, so inserting through them dropped the sample.
                    Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == device.SerialNumber);

                    if (originalDevice == null)
                    {
                        originalDevice = new Device
                        {
                            SerialNumber = device.SerialNumber,
                            FirmwareVersion = device.FirmwareVersion,
                            Manufacturer = device.Manufacturer,
                            ProductName = device.ProductName,
                            DeviceType = device.DeviceType
                        };
                        db.Devices.Add(originalDevice);
                    }
                    else
                    {
                        originalDevice.FirmwareVersion = device.FirmwareVersion;
                        originalDevice.Manufacturer = device.Manufacturer;
                        originalDevice.ProductName = device.ProductName;
                        originalDevice.DeviceType = device.DeviceType;
                    }

                    AttachDeviceLog(db, originalDevice, device.AgentDeviceLog);
                    AttachDeviceSettings(db, originalDevice, device.DeviceSettings);

                    if (device.AgentDeviceLog.BayData != null)
                    {
                        foreach (var bay in device.AgentDeviceLog.BayData)
                        {
                            if (bay.Battery != null)
                                AddAgentBatteryData(bay.Battery, db);
                        }
                    }

                    // Save after all the ops to keep device/battery data atomic.
                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                string message = "Adding Device data to repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        private static void AttachDeviceLog(GeniViewDataRepository db, Device device, GeniView.Data.Hardware.AgentDeviceLog log)
        {
            log.ClearNavigationProperties();
            log.Device = device;
            db.AgentDeviceLogs.Add(log);
        }

        private static void AttachDeviceSettings(GeniViewDataRepository db, Device device, GeniView.Data.Hardware.DeviceSettings settings)
        {
            if (settings == null)
                return;

            GeniView.Data.Hardware.DeviceSettings latest = null;
            if (device.ID != 0)
            {
                long deviceId = device.ID;
                latest = db.Set<GeniView.Data.Hardware.DeviceSettings>()
                    .Where(item => EF.Property<long?>(item, "DeviceID") == deviceId)
                    .OrderByDescending(item => item.Timestamp)
                    .FirstOrDefault();
            }

            if (latest != null && latest == settings)
                return;

            settings.ClearNavigationProperties();
            settings.Device = device;
            db.Set<GeniView.Data.Hardware.DeviceSettings>().Add(settings);
        }

        private void AddAgentBatteryData(Battery battery, GeniViewDataRepository db)
        {
            // Don't log without SN.
            if (battery.SerialNumberCode == null || battery.SerialNumberCode == 0)
                return;

            Battery originalBattery = db.Batteries.FirstOrDefault(b => b.SerialNumberCode == battery.SerialNumberCode);

            if (originalBattery == null)
            {
                originalBattery = new Battery(battery.SerialNumberCode.Value)
                {
                    DesignCapacity = battery.DesignCapacity,
                    DesignVoltage = battery.DesignVoltage,
                    FirmwareVersion = battery.FirmwareVersion,
                    BatteryConfiguration = battery.BatteryConfiguration,
                    BatteryPackFirmwareVersion = battery.BatteryPackFirmwareVersion,
                    BatteryChemistry = battery.BatteryChemistry,
                    BatteryTechnology = battery.BatteryTechnology
                };
                db.Batteries.Add(originalBattery);
            }
            else
            {
                originalBattery.DesignCapacity = battery.DesignCapacity;
                originalBattery.DesignVoltage = battery.DesignVoltage;
                originalBattery.FirmwareVersion = battery.FirmwareVersion;
                originalBattery.BatteryConfiguration = battery.BatteryConfiguration;
                originalBattery.BatteryPackFirmwareVersion = battery.BatteryPackFirmwareVersion;
                originalBattery.BatteryChemistry = battery.BatteryChemistry;
                originalBattery.BatteryTechnology = battery.BatteryTechnology;
            }

            if (battery.AgentBatteryLog != null)
            {
                battery.AgentBatteryLog.ClearNavigationProperties();
                battery.AgentBatteryLog.Battery = originalBattery;
                db.AgentBatteryLogs.Add(battery.AgentBatteryLog);
            }

            if (battery.BatterySettings == null)
                return;

            GeniView.Data.Hardware.BatterySettings latestBatterySettings = null;
            if (originalBattery.ID != 0)
            {
                long batteryId = originalBattery.ID;
                latestBatterySettings = db.Set<GeniView.Data.Hardware.BatterySettings>()
                    .Where(item => EF.Property<long?>(item, "BatteryID") == batteryId)
                    .OrderByDescending(item => item.Timestamp)
                    .FirstOrDefault();
            }

            if (latestBatterySettings != null && latestBatterySettings == battery.BatterySettings)
                return;

            battery.BatterySettings.ClearNavigationProperties();
            battery.BatterySettings.Battery = originalBattery;
            db.Set<GeniView.Data.Hardware.BatterySettings>().Add(battery.BatterySettings);
        }

        public IEnumerable<Device> GetDevices()
        {
            try
            {
                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    // Disable loading navigation properties.

                    return db.Devices.ToList();
                }
            }
            catch (Exception ex)
            {
                string message = "Obtaining list of Devices from repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        public IEnumerable<DeviceEvent> GetDeviceEvents(Device device, DeviceDataFilters filters, int page)
        {
            try
            {
                if (page < 1)
                    page = 1;

                if (device == null)
                    return null;

                if (filters == null)
                    return null;

                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {

                    Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == device.SerialNumber);

                    if (originalDevice == null)
                        return null;

                    long deviceId = originalDevice.ID;
                    IQueryable<DeviceEvent> eventQuery = db.Set<DeviceEvent>().AsNoTracking()
                        .Where(x => EF.Property<long?>(x, "DeviceID") == deviceId);

                    if (filters.FilterByDate)
                    {
                        if (filters.FromDate.HasValue)
                        {
                            DateTime from = filters.FromDate.Value;
                            eventQuery = eventQuery.Where(x => x.Timestamp >= from);
                        }
                        if (filters.ToDate.HasValue)
                        {
                            DateTime to = filters.ToDate.Value;
                            eventQuery = eventQuery.Where(x => x.Timestamp <= to);
                        }
                    }

                    List<DeviceEvent> availableDeviceEventCollection = eventQuery
                        .OrderByDescending(d => d.Timestamp)
                        .Skip((page - 1) * DEVICE_DATA_LOCAL_PAGE_SIZE)
                        .Take(DEVICE_DATA_LOCAL_PAGE_SIZE)
                        .ToList();

                    foreach (DeviceEvent item in availableDeviceEventCollection)
                        item.ClearNavigationProperties();

                    if (availableDeviceEventCollection.Count > 0)
                        return availableDeviceEventCollection;
                    else
                        return null;
                }
            }
            catch (Exception ex)
            {
                string message = "Obtaining Device events from repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        public IEnumerable<InternalDeviceLog> GetInternalDeviceLogs(Device device, DeviceDataFilters filters, int page)
        {
            try
            {
                if (page < 1)
                    page = 1;

                if (device == null)
                    return null;

                if (filters == null)
                    return null;

                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {

                    Device originalDevice = db.Devices.AsNoTracking().FirstOrDefault(d => d.SerialNumber == device.SerialNumber);

                    if (originalDevice == null)
                        return null;

                    long deviceId = originalDevice.ID;
                    IQueryable<InternalDeviceLog> deviceLogQuery = db.InternalDeviceLogs.AsNoTracking()
                        .Where(x => EF.Property<long?>(x, "DeviceID") == deviceId)
                        .OrderBy(d => d.Timestamp);
                    if (filters.FilterByDate)
                    {
                        if (filters.FromDate.HasValue)
                        {
                            DateTime from = filters.FromDate.Value;
                            deviceLogQuery = deviceLogQuery.Where(x => x.Timestamp >= from);
                        }
                        if (filters.ToDate.HasValue)
                        {
                            DateTime to = filters.ToDate.Value;
                            deviceLogQuery = deviceLogQuery.Where(x => x.Timestamp <= to);
                        }
                    }

                    var availableDeviceLogCollection = deviceLogQuery
                                                                               .Skip((page - 1) * DEVICE_DATA_LOCAL_PAGE_SIZE)
                                                                               .Take(DEVICE_DATA_LOCAL_PAGE_SIZE)
                                                                               .ToList();

                    // If, after the selection, the items are 0, it means no more data.
                    if (availableDeviceLogCollection.Count() > 0)
                        return availableDeviceLogCollection.AsEnumerable();
                    else
                        return null;
                }
            }
            catch (Exception ex)
            {
                string message = "Obtaining Device logs from repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        public IEnumerable<GeniView.Data.Hardware.AgentDeviceLog> GetAgentDeviceLogs(Device device, DeviceDataFilters filters, int page)
        {
            try
            {
                if (page < 1)
                    page = 1;

                if (device == null || filters == null || string.IsNullOrWhiteSpace(device.SerialNumber))
                    return null;

                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    Device originalDevice = db.Devices.AsNoTracking().FirstOrDefault(d => d.SerialNumber == device.SerialNumber);
                    if (originalDevice == null)
                        return null;

                    long deviceId = originalDevice.ID;
                    IQueryable<GeniView.Data.Hardware.AgentDeviceLog> query = db.AgentDeviceLogs.AsNoTracking()
                        .Where(x => EF.Property<long?>(x, "DeviceID") == deviceId);

                    if (filters.FilterByDate)
                    {
                        if (filters.FromDate.HasValue)
                        {
                            DateTime from = filters.FromDate.Value;
                            query = query.Where(x => x.Timestamp >= from);
                        }
                        if (filters.ToDate.HasValue)
                        {
                            DateTime to = filters.ToDate.Value;
                            query = query.Where(x => x.Timestamp <= to);
                        }
                    }

                    List<GeniView.Data.Hardware.AgentDeviceLog> logs = query.OrderBy(x => x.Timestamp)
                        .Skip((page - 1) * DEVICE_DATA_LOCAL_PAGE_SIZE)
                        .Take(DEVICE_DATA_LOCAL_PAGE_SIZE)
                        .ToList();

                    foreach (GeniView.Data.Hardware.AgentDeviceLog log in logs)
                        log.ClearNavigationProperties();

                    return logs.Count > 0 ? logs : null;
                }
            }
            catch (Exception ex)
            {
                string message = "Obtaining agent device logs from repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        public IEnumerable<GeniView.Data.Hardware.AgentBatteryLog> GetAgentBatteryLogs(Battery battery, DeviceDataFilters filters, int page)
        {
            try
            {
                if (page < 1)
                    page = 1;

                if (battery == null || filters == null || battery.SerialNumberCode.HasValue == false)
                    return null;

                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    Battery originalBattery = db.Batteries.AsNoTracking().FirstOrDefault(d => d.SerialNumberCode == battery.SerialNumberCode);
                    if (originalBattery == null)
                        return null;

                    long batteryId = originalBattery.ID;
                    IQueryable<GeniView.Data.Hardware.AgentBatteryLog> query = db.AgentBatteryLogs.AsNoTracking()
                        .Where(x => EF.Property<long?>(x, "BatteryID") == batteryId);

                    if (filters.FilterByDate)
                    {
                        if (filters.FromDate.HasValue)
                        {
                            DateTime from = filters.FromDate.Value;
                            query = query.Where(x => x.Timestamp >= from);
                        }
                        if (filters.ToDate.HasValue)
                        {
                            DateTime to = filters.ToDate.Value;
                            query = query.Where(x => x.Timestamp <= to);
                        }
                    }

                    List<GeniView.Data.Hardware.AgentBatteryLog> logs = query.OrderBy(x => x.Timestamp)
                        .Skip((page - 1) * DEVICE_DATA_LOCAL_PAGE_SIZE)
                        .Take(DEVICE_DATA_LOCAL_PAGE_SIZE)
                        .ToList();

                    foreach (GeniView.Data.Hardware.AgentBatteryLog log in logs)
                        log.ClearNavigationProperties();

                    return logs.Count > 0 ? logs : null;
                }
            }
            catch (Exception ex)
            {
                string message = "Obtaining agent battery logs from repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        public IEnumerable<Battery> GetBatteries()
        {
            try
            {
                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    // Disable loading navigation properties.

                    return db.Batteries.ToList();
                }
            }
            catch (Exception ex)
            {
                string message = "Obtaining list of Batteries from repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        public IEnumerable<InternalBatteryLog> GetInternalBatteryLogs(Battery battery, DeviceDataFilters filters, int page)
        {
            try
            {
                if (page < 1)
                    page = 1;

                if (battery == null)
                    return null;

                if (filters == null)
                    return null;

                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {

                    Battery originalBattery = db.Batteries.AsNoTracking().FirstOrDefault(d => d.SerialNumberCode == battery.SerialNumberCode);

                    if (originalBattery == null)
                        return null;

                    long batteryId = originalBattery.ID;
                    IQueryable<InternalBatteryLog> batteryLogQuery = db.InternalBatteryLogs.AsNoTracking()
                        .Where(x => EF.Property<long?>(x, "BatteryID") == batteryId)
                        .OrderBy(d => d.Timestamp);

                    if (filters.FilterByDate)
                    {
                        if (filters.FromDate.HasValue)
                        {
                            DateTime from = filters.FromDate.Value;
                            batteryLogQuery = batteryLogQuery.Where(x => x.Timestamp >= from);
                        }
                        if (filters.ToDate.HasValue)
                        {
                            DateTime to = filters.ToDate.Value;
                            batteryLogQuery = batteryLogQuery.Where(x => x.Timestamp <= to);
                        }
                    }

                    var availableBatteryLogCollection = batteryLogQuery
                                                                                 .Skip((page - 1) * DEVICE_DATA_LOCAL_PAGE_SIZE)
                                                                                 .Take(DEVICE_DATA_LOCAL_PAGE_SIZE)
                                                                                 .ToList();

                    // If, after the selection, the items are 0, it means no more data.
                    if (availableBatteryLogCollection.Count() > 0)
                        return availableBatteryLogCollection.AsEnumerable();
                    else
                        return null;
                }
            }
            catch (Exception ex)
            {
                string message = "Obtaining Battery logs from repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        /// <summary>
        /// Gets the repository stats, optionally filtered by device or battery.
        /// </summary>
        /// <param name="device">Device to filter the data for, null for all devices.</param>
        /// <param name="battery">Battery to filter data for, or null for all batteries.</param>
        /// <returns></returns>
        public DeviceDataRepositoryStats GetRepositoryStats(Device device, Battery battery)
        {
            try
            {
                AgentSettings agentSettings = AgentSettingsManager.GetSettings();

                DeviceDataRepositoryStats stats = new DeviceDataRepositoryStats();

                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {

                    stats.LoggedDeviceCount = db.Devices.Count();
                    stats.LoggedBatteryCount = db.Batteries.Count();

                    using (DeviceDataPublishServiceClient client = new DeviceDataPublishServiceClient())
                    {
                        // Stats for device or all devices if device is not specified.
                        if (device != null)
                        {
                            var originalDevice = db.Devices.First(x => x.SerialNumber == device.SerialNumber);

                            var agentDeviceLogCollection = db.Entry(originalDevice).Collection(x => x.AgentDeviceLogCollection)
                                                                                   .Query()
                                                                                   .AsNoTracking();

                            var internalDeviceLogCollection = db.Entry(originalDevice).Collection(x => x.InternalDeviceLogCollection)
                                                                                      .Query()
                                                                                      .AsNoTracking();

                            stats.TotalAgentDeviceLogsCount = agentDeviceLogCollection.Count();
                            stats.TotalInternalDeviceLogsCount = internalDeviceLogCollection.Count();

                            if (stats.TotalAgentDeviceLogsCount > 0)
                            {
                                var oldestAgentDeviceLog = agentDeviceLogCollection.OrderBy(d => d.Timestamp).First();
                                stats.OldestAgentDeviceLogDate = oldestAgentDeviceLog.Timestamp;

                                var newestAgentDeviceLog = agentDeviceLogCollection.OrderByDescending(d => d.Timestamp).First();
                                stats.NewestAgentDeviceLogDate = newestAgentDeviceLog.Timestamp;

                                stats.TotalInternalDeviceLogsOnDeviceCount = newestAgentDeviceLog.InternalDeviceLogCount;

                                try
                                {
                                    stats.TotalAgentDeviceLogsInCloudCount = client.GetPublishedAgentDeviceLogsInformation(
                                                                                                                           originalDevice.SerialNumber,
                                                                                                                           oldestAgentDeviceLog.Timestamp.ToUniversalTime(),
                                                                                                                           newestAgentDeviceLog.Timestamp.ToUniversalTime()
                                                                                                                           ).Count;
                                }
                                catch (Exception)
                                {
                                    // Silently fail, still need to show the other stats.
                                    stats.TotalAgentDeviceLogsInCloudCount = null;
                                }
                            }

                            if (stats.TotalInternalDeviceLogsCount > 0)
                            {
                                var oldestInternalDeviceLog = internalDeviceLogCollection.OrderBy(d => d.LogIndex).First();
                                stats.OldestInternalDeviceLogDate = oldestInternalDeviceLog.Timestamp;

                                var newestInternalDeviceLog = internalDeviceLogCollection.OrderByDescending(d => d.LogIndex).First();
                                stats.NewestInternalDeviceLogDate = newestInternalDeviceLog.Timestamp;

                                try
                                {
                                    stats.TotalInternalDeviceLogsInCloudCount = client.GetPublishedInternalDeviceLogsInformation(
                                                                                                                                 originalDevice.SerialNumber,
                                                                                                                                 oldestInternalDeviceLog.LogIndex,
                                                                                                                                 newestInternalDeviceLog.LogIndex
                                                                                                                                ).Count;
                                }
                                catch (Exception)
                                {
                                    // Silently fail, still need to show the other stats.
                                    stats.TotalInternalDeviceLogsInCloudCount = null;
                                }
                            }
                        }
                        else
                        {
                            stats.TotalAgentDeviceLogsCount = db.AgentDeviceLogs.Count();
                            stats.TotalInternalDeviceLogsCount = db.InternalDeviceLogs.Count();

                            if (stats.TotalAgentDeviceLogsCount > 0)
                            {
                                stats.OldestAgentDeviceLogDate = db.AgentDeviceLogs.OrderBy(d => d.Timestamp).First().Timestamp;
                                stats.NewestAgentDeviceLogDate = db.AgentDeviceLogs.OrderByDescending(d => d.Timestamp).First().Timestamp;
                            }

                            if (stats.TotalInternalDeviceLogsCount > 0)
                            {
                                stats.OldestInternalDeviceLogDate = db.InternalDeviceLogs.OrderBy(d => d.LogIndex).First().Timestamp;
                                stats.NewestInternalDeviceLogDate = db.InternalDeviceLogs.OrderByDescending(d => d.LogIndex).First().Timestamp;
                            }
                        }

                        // Stats for battery or all batteries if not specified.
                        if (battery != null)
                        {
                            var originalBattery = db.Batteries.First(x => x.SerialNumberCode == battery.SerialNumberCode);

                            var agentBatteryLogCollection = db.Entry(originalBattery).Collection(x => x.AgentBatteryLogCollection)
                                                                                     .Query()
                                                                                     .AsNoTracking();

                            var internalBatteryLogCollection = db.Entry(originalBattery).Collection(x => x.InternalBatteryLogCollection)
                                                                                        .Query()
                                                                                        .AsNoTracking();


                            stats.TotalAgentBatteryLogsCount = agentBatteryLogCollection.Count();
                            stats.TotalInternalBatteryLogsCount = internalBatteryLogCollection.Count();

                            if (stats.TotalAgentBatteryLogsCount > 0)
                            {
                                var oldestAgentBatteryLog = agentBatteryLogCollection.OrderBy(b => b.Timestamp).First();
                                stats.OldestAgentBatteryLogDate = oldestAgentBatteryLog.Timestamp;

                                var newestAgentBatteryLog = agentBatteryLogCollection.OrderByDescending(b => b.Timestamp).First();
                                stats.NewestAgentBatteryLogDate = newestAgentBatteryLog.Timestamp;

                                stats.TotalInternalBatteryLogsOnBatteryCount = newestAgentBatteryLog.InternalBatteryLogCount;

                                try
                                {
                                    stats.TotalAgentBatteryLogsInCloudCount = client.GetPublishedAgentBatteryLogsInformation(
                                                                                                                             originalBattery.SerialNumberCode.Value,
                                                                                                                             oldestAgentBatteryLog.Timestamp.ToUniversalTime(),
                                                                                                                             newestAgentBatteryLog.Timestamp.ToUniversalTime()
                                                                                                                            ).Count;
                                }
                                catch (Exception)
                                {
                                    // Silently fail, still need to show the other stats.
                                    stats.TotalAgentBatteryLogsInCloudCount = null;
                                }
                            }

                            if (stats.TotalInternalBatteryLogsCount > 0)
                            {
                                var oldestInternalBatteryLog = internalBatteryLogCollection.OrderBy(b => b.LogIndex).First();
                                stats.OldestInternalBatteryLogDate = oldestInternalBatteryLog.Timestamp;

                                var newestInternalBatteryLog = internalBatteryLogCollection.OrderByDescending(b => b.LogIndex).First();
                                stats.NewestInternalBatteryLogDate = newestInternalBatteryLog.Timestamp;

                                try
                                {
                                    stats.TotalInternalBatteryLogsInCloudCount = client.GetPublishedInternalBatteryLogsInformation(
                                                                                                                                   originalBattery.SerialNumberCode.Value,
                                                                                                                                   oldestInternalBatteryLog.LogIndex,
                                                                                                                                   newestInternalBatteryLog.LogIndex
                                                                                                                                  ).Count;
                                }
                                catch (Exception)
                                {
                                    // Silently fail, still need to show the other stats.
                                    stats.TotalInternalBatteryLogsInCloudCount = null;
                                }
                            }
                        }
                        else
                        {
                            stats.TotalAgentBatteryLogsCount = db.AgentBatteryLogs.Count();
                            stats.TotalInternalBatteryLogsCount = db.InternalBatteryLogs.Count();

                            if (stats.TotalAgentBatteryLogsCount > 0)
                            {
                                stats.OldestAgentBatteryLogDate = db.AgentBatteryLogs.OrderBy(b => b.Timestamp).First().Timestamp;
                                stats.NewestAgentBatteryLogDate = db.AgentBatteryLogs.OrderByDescending(b => b.Timestamp).First().Timestamp;
                            }

                            if (stats.TotalInternalBatteryLogsCount > 0)
                            {
                                stats.OldestInternalBatteryLogDate = db.InternalBatteryLogs.OrderBy(b => b.LogIndex).First().Timestamp;
                                stats.NewestInternalBatteryLogDate = db.InternalBatteryLogs.OrderByDescending(b => b.LogIndex).First().Timestamp;
                            }
                        }

                        stats.AgentDeviceDataLoggingEnabled = agentSettings.AgentDeviceDataLoggingEnabled;
                        stats.AgentDeviceDataLoggingIntervalSeconds = agentSettings.AgentDeviceDataLoggingIntervalSeconds;

                        stats.InternalDeviceLogRetrievalEnabled = agentSettings.InternalDeviceLogRetrievalEnabled;
                        stats.InternalDeviceLogRetrievalIntervalMinutes = agentSettings.InternalDeviceLogRetrievalIntervalMinutes;

                        System.IO.FileInfo fi = new System.IO.FileInfo(db.DatabaseFullPath);
                        if (fi.Exists)
                            stats.LogFileSizeKiloBytes = fi.Length / 1024.0; // KB
                    }
                }

                return stats;
            }
            catch (Exception ex)
            {
                string message = "Obtaining repository statistics failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        public bool DeleteRepository()
        {
            bool result = false;

            try
            {
                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    result = db.Database.EnsureDeleted();
                }

                return result;
            }
            catch (Exception ex)
            {
                string message = "Deleting repository failed.";
                _logger.Error(ex, message);

                throw new Exception(message, ex);
            }
        }

        public DeviceChartDataModel GetDeviceChartsData(Device device, DateTime from, DateTime to, int page)
        {
            try
            {
                if (page < 1)
                    page = 1;

                if (device == null)
                    return null;

                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    DeviceChartDataModel data = new DeviceChartDataModel();
                    data.ChartSeries = new List<ChartSeries>();

                    // Device-wide info.
                    Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == device.SerialNumber);

                    if (originalDevice != null)
                    {
                        long deviceId = originalDevice.ID;
                        originalDevice.AgentDeviceLogCollection = db.AgentDeviceLogs.AsNoTracking()
                            .Where(x => EF.Property<long?>(x, "DeviceID") == deviceId && x.Timestamp >= from && x.Timestamp <= to)
                            .OrderBy(x => x.Timestamp)
                            .Skip((page - 1) * DEVICE_DATA_LOCAL_PAGE_SIZE)
                            .Take(DEVICE_DATA_LOCAL_PAGE_SIZE)
                            .ToList();

                        // If, after the selection, the items are 0, it means no more data.
                        if (originalDevice.AgentDeviceLogCollection.Count > 0)
                        {
                            ChartSeries sysPowerSeries = new ChartSeries() { Title = "Output Power (W)", Data = new List<ChartSeries.ChartDataPoint>() };
                            ChartSeries deviceTemperatureSeries = new ChartSeries() { Title = "Device Temperature (°C)", Data = new List<ChartSeries.ChartDataPoint>() };

                            foreach (var item in originalDevice.AgentDeviceLogCollection)
                            {
                                double power = item.PowerOutput == null ? 0 : item.PowerOutput.Current * item.PowerOutput.Voltage;
                                int temperature = item.Status == null ? 0 : item.Status.Temperature;
                                sysPowerSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = power });
                                deviceTemperatureSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = temperature });
                            }

                            data.ChartSeries.Add(sysPowerSeries);
                            data.ChartSeries.Add(deviceTemperatureSeries);
                        }

                        originalDevice.DeviceSettings = db.Set<GeniView.Data.Hardware.DeviceSettings>().AsNoTracking()
                            .Where(item => EF.Property<long?>(item, "DeviceID") == originalDevice.ID)
                            .OrderByDescending(item => item.Timestamp)
                            .FirstOrDefault();

                        if (originalDevice.DeviceSettings != null && originalDevice.DeviceSettings.Bays > 0)
                        {
                            // Info per bay.
                            for (int i = 0; i < originalDevice.DeviceSettings.Bays; i++)
                            {
                                int currentBay = i + 1;
                                var batteryData = db.AgentBatteryLogs.AsNoTracking()
                                    .Where(x => x.DeviceSerialNumber == originalDevice.SerialNumber && x.Bay == currentBay && x.Timestamp >= from && x.Timestamp <= to)
                                    .OrderBy(x => x.Timestamp)
                                    .Skip((page - 1) * DEVICE_DATA_LOCAL_PAGE_SIZE)
                                    .Take(DEVICE_DATA_LOCAL_PAGE_SIZE)
                                    .ToList();

                                // If no more data for current bay, move to next bay.
                                if (batteryData.Count == 0)
                                    continue;

                                ChartSeries voltageSeries = new ChartSeries() { Title = "Bay " + currentBay + " Voltage (V)", Data = new List<ChartSeries.ChartDataPoint>() };
                                ChartSeries currentSeries = new ChartSeries() { Title = "Bay " + currentBay + " Current (A)", Data = new List<ChartSeries.ChartDataPoint>() };
                                ChartSeries chargeSeries = new ChartSeries() { Title = "Bay " + currentBay + " Charge Level (%)", Data = new List<ChartSeries.ChartDataPoint>() };
                                ChartSeries temperatureSeries = new ChartSeries() { Title = "Bay " + currentBay + " Internal Temperature (°C)", Data = new List<ChartSeries.ChartDataPoint>() };
                                ChartSeries displayTemperatureSeries = new ChartSeries() { Title = "Bay " + currentBay + " Display Temperature (°C)", Data = new List<ChartSeries.ChartDataPoint>() };

                                foreach (var item in batteryData)
                                {
                                    double voltage = item.OperatingData == null ? 0 : item.OperatingData.Voltage;
                                    double current = item.OperatingData == null ? 0 : item.OperatingData.Current;
                                    int charge = 0;
                                    int internalTemperature = 0;
                                    int displayTemperature = 0;
                                    if (item.SlowChangingDataB != null)
                                    {
                                        internalTemperature = item.SlowChangingDataB.BatteryInternalTemperature;
                                        displayTemperature = item.SlowChangingDataB.DisplayBoardTemperature;
                                        if (item.SlowChangingDataB.DisplayBoardStatus != null)
                                            charge = item.SlowChangingDataB.DisplayBoardStatus.PerceivedStateOfCharge;
                                    }

                                    voltageSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = voltage });
                                    currentSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = current });
                                    chargeSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = charge });
                                    temperatureSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = internalTemperature });
                                    displayTemperatureSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = displayTemperature });
                                }

                                data.ChartSeries.Add(voltageSeries);
                                data.ChartSeries.Add(currentSeries);
                                data.ChartSeries.Add(chargeSeries);
                                data.ChartSeries.Add(temperatureSeries);
                                data.ChartSeries.Add(displayTemperatureSeries);
                            }
                        }

                        AddSavedOnboardReadings(db, originalDevice.SerialNumber, from, to, page, data);

                        foreach (ChartSeries series in data.ChartSeries)
                        {
                            if (series.Data == null || series.Data.Count < 2)
                                continue;
                            series.Data.Sort((left, right) =>
                            {
                                DateTime leftTime = left.X is DateTime leftValue ? leftValue : DateTime.MinValue;
                                DateTime rightTime = right.X is DateTime rightValue ? rightValue : DateTime.MinValue;
                                return leftTime.CompareTo(rightTime);
                            });
                        }
                    }

                    // Return null if no more data.
                    if (data.ChartSeries.Count == 0)
                        return null;
                    else
                        return data;
                }
            }
            catch (Exception ex)
            {
                string message = "Obtaining Device Chart data from repository failed.";
                _logger.Error(ex, message);
                throw new Exception(message, ex);
            }
        }

        private static void AddSavedOnboardReadings(GeniViewDataRepository db, string serialNumber, DateTime from, DateTime to, int page, DeviceChartDataModel data)
        {
            if (string.IsNullOrWhiteSpace(serialNumber))
                return;

            List<InternalDeviceLog> deviceLogs = db.InternalDeviceLogs.AsNoTracking()
                .Where(x => x.DeviceSerialNumber == serialNumber && x.Timestamp >= from && x.Timestamp <= to)
                .OrderBy(x => x.Timestamp)
                .Skip((page - 1) * DEVICE_DATA_LOCAL_PAGE_SIZE)
                .Take(DEVICE_DATA_LOCAL_PAGE_SIZE)
                .ToList();

            foreach (InternalDeviceLog log in deviceLogs)
            {
                double power = 0;
                if (log.PowerOutput != null)
                    power = log.PowerOutput.Voltage * log.PowerOutput.Current;
                int temperature = log.Status == null ? 0 : log.Status.Temperature;
                AddChartPoint(data, "Output Power (W)", log.Timestamp, power);
                AddChartPoint(data, "Device Temperature (°C)", log.Timestamp, temperature);
            }

            Dictionary<string, int> bayBySerial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var bayRows = db.AgentBatteryLogs.AsNoTracking()
                .Where(x => x.DeviceSerialNumber == serialNumber && x.Bay >= 1 && x.Bay <= 8)
                .OrderByDescending(x => x.Timestamp)
                .Select(x => new { BatteryId = EF.Property<long?>(x, "BatteryID"), x.Bay })
                .Take(2000)
                .ToList();
            if (bayRows.Count > 0)
            {
                Dictionary<long, string> serialById = db.Batteries.AsNoTracking()
                    .Select(b => new { b.ID, b.SerialNumber })
                    .ToList()
                    .Where(b => !string.IsNullOrWhiteSpace(b.SerialNumber))
                    .ToDictionary(b => b.ID, b => b.SerialNumber);
                foreach (var row in bayRows)
                {
                    if (row.BatteryId.HasValue == false)
                        continue;
                    if (!serialById.TryGetValue(row.BatteryId.Value, out string batterySerial))
                        continue;
                    if (!bayBySerial.ContainsKey(batterySerial))
                        bayBySerial[batterySerial] = row.Bay;
                }
            }

            List<InternalBatteryLog> batteryLogs = db.InternalBatteryLogs.AsNoTracking()
                .Where(x => x.DeviceSerialNumber == serialNumber && x.Timestamp >= from && x.Timestamp <= to)
                .OrderBy(x => x.Timestamp)
                .Skip((page - 1) * DEVICE_DATA_LOCAL_PAGE_SIZE)
                .Take(DEVICE_DATA_LOCAL_PAGE_SIZE)
                .ToList();

            foreach (InternalBatteryLog log in batteryLogs)
            {
                int bay = log.Bay;
                if ((bay < 1 || bay > 8) && !string.IsNullOrWhiteSpace(log.BatterySerialNumber))
                    bayBySerial.TryGetValue(log.BatterySerialNumber, out bay);
                if (bay < 1 || bay > 8)
                    continue;

                string prefix = "Bay " + bay + " ";
                AddChartPoint(data, prefix + "Voltage (V)", log.Timestamp, log.Voltage);
                AddChartPoint(data, prefix + "Current (A)", log.Timestamp, log.Current);
                AddChartPoint(data, prefix + "Charge Level (%)", log.Timestamp, log.RelativeStateOfCharge);
                AddChartPoint(data, prefix + "Internal Temperature (°C)", log.Timestamp, log.Temperature);
            }
        }

        private static void AddChartPoint(DeviceChartDataModel data, string title, DateTime timestamp, double value)
        {
            ChartSeries series = data.ChartSeries.FirstOrDefault(x => x.Title == title);
            if (series == null)
            {
                series = new ChartSeries { Title = title, Data = new List<ChartSeries.ChartDataPoint>() };
                data.ChartSeries.Add(series);
            }
            if (series.Data.Any(point => point.X is DateTime existing && existing == timestamp))
                return;

            series.Data.Add(new ChartSeries.ChartDataPoint { X = timestamp, Y = value });
        }
    }
}
