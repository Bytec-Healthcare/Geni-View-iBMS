using GeniView.Data.Agent;
using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Hardware.Service.Agent;
using GeniView.Hardware.Service.GeniViewCloudDeviceDataPublishService;
using NLog;
using System;
using System.Collections.Generic;
using System.Data.Entity;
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
                    db.Configuration.LazyLoadingEnabled = false;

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
                    db.Configuration.LazyLoadingEnabled = false;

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
                    db.Configuration.LazyLoadingEnabled = false;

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
            if (device.SerialNumber == null)
                return;

            try
            {
                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    // Device data
                    Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == device.SerialNumber);

                    if (originalDevice != null)
                    {
                        // Update all relevant properties.
                        originalDevice.FirmwareVersion = device.FirmwareVersion;
                        originalDevice.Manufacturer = device.Manufacturer;
                        originalDevice.ProductName = device.ProductName;
                        originalDevice.DeviceType = device.DeviceType;

                        originalDevice.AgentDeviceLogCollection.Add(device.AgentDeviceLog);

                        // Update DeviceSettingsCollection only if it changes.
                        var latestDeviceSettings = originalDevice.DeviceSettingsCollection.OrderByDescending(x => x.Timestamp).FirstOrDefault();

                        if (latestDeviceSettings == null || latestDeviceSettings != device.DeviceSettings)
                            originalDevice.DeviceSettingsCollection.Add(device.DeviceSettings);
                    }
                    else
                    {
                        db.Devices.Add(device);
                    }

                    // Battery data
                    foreach (var bay in device.AgentDeviceLog.BayData)
                    {
                        if (bay.Battery != null)
                        {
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

        private void AddAgentBatteryData(Battery battery, GeniViewDataRepository db)
        {
            // Don't log without SN.
            if (battery.SerialNumberCode == null || battery.SerialNumberCode == 0)
                return;

            Battery originalBattery = db.Batteries.FirstOrDefault(b => b.SerialNumberCode == battery.SerialNumberCode);

            if (originalBattery != null)
            {
                originalBattery.DesignCapacity = battery.DesignCapacity;
                originalBattery.DesignVoltage = battery.DesignVoltage;
                originalBattery.FirmwareVersion = battery.FirmwareVersion;
                originalBattery.BatteryConfiguration = battery.BatteryConfiguration;
                originalBattery.BatteryPackFirmwareVersion = battery.BatteryPackFirmwareVersion;
                originalBattery.BatteryChemistry = battery.BatteryChemistry;
                originalBattery.BatteryTechnology = battery.BatteryTechnology;

                originalBattery.AgentBatteryLogCollection.Add(battery.AgentBatteryLog);

                // Update BatterySettingsCollection only if it changes.
                var latestBatterySettings = originalBattery.BatterySettingsCollection.OrderByDescending(x => x.Timestamp).FirstOrDefault();

                if (latestBatterySettings == null || latestBatterySettings != battery.BatterySettings)
                    originalBattery.BatterySettingsCollection.Add(battery.BatterySettings);
            }
            else
            {
                db.Batteries.Add(battery);
            }
        }

        public IEnumerable<Device> GetDevices()
        {
            try
            {
                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    // Disable loading navigation properties.
                    db.Configuration.LazyLoadingEnabled = false;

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
                    db.Configuration.LazyLoadingEnabled = false;
                    db.Configuration.ProxyCreationEnabled = false;

                    Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == device.SerialNumber);

                    if (originalDevice == null)
                        return null;

                    // Load data explicitly.
                    var availableDeviceEventCollection = db.Entry(originalDevice).Collection(x => x.DeviceEventCollection)
                                                                                 .Query()
                                                                                 .AsNoTracking()
                                                                                 .OrderByDescending(d => d.Timestamp)
                                                                                 // If filter by date is not set, get everything, else get within date contraints.
                                                                                 .Where(x => (filters.FilterByDate == false ? true : ((x.Timestamp >= filters.FromDate && x.Timestamp <= filters.ToDate) ? true : false)))
                                                                                 .Skip((page - 1) * DEVICE_DATA_LOCAL_PAGE_SIZE)
                                                                                 .Take(DEVICE_DATA_LOCAL_PAGE_SIZE)
                                                                                 .ToList();

                    // If, after the selection, the items are 0, it means no more data.
                    if (availableDeviceEventCollection.Count() > 0)
                        return availableDeviceEventCollection.AsEnumerable();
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
                    db.Configuration.LazyLoadingEnabled = false;
                    db.Configuration.ProxyCreationEnabled = false;

                    Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == device.SerialNumber);

                    if (originalDevice == null)
                        return null;

                    // Load data explicitly.
                    var availableDeviceLogCollection = db.Entry(originalDevice).Collection(x => x.InternalDeviceLogCollection)
                                                                               .Query()
                                                                               .AsNoTracking()
                                                                               .OrderBy(d => d.Timestamp)
                                                                               // If filter by date is not set, get everything, else get within date contraints.
                                                                               .Where(x => (filters.FilterByDate == false ? true : ((x.Timestamp >= filters.FromDate && x.Timestamp <= filters.ToDate) ? true : false)))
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

        public IEnumerable<Battery> GetBatteries()
        {
            try
            {
                using (GeniViewDataRepository db = new GeniViewDataRepository())
                {
                    // Disable loading navigation properties.
                    db.Configuration.LazyLoadingEnabled = false;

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
                    db.Configuration.LazyLoadingEnabled = false;
                    db.Configuration.ProxyCreationEnabled = false;

                    Battery originalBattery = db.Batteries.FirstOrDefault(d => d.SerialNumberCode == battery.SerialNumberCode);

                    if (originalBattery == null)
                        return null;

                    // Load data explicitly.
                    var availableBatteryLogCollection = db.Entry(originalBattery).Collection(x => x.InternalBatteryLogCollection)
                                                                                 .Query()
                                                                                 .AsNoTracking()
                                                                                 .OrderBy(d => d.Timestamp)
                                                                                 // If filter by date is not set, get everything, else get within date contraints.
                                                                                 .Where(x => (filters.FilterByDate == false ? true : ((x.Timestamp >= filters.FromDate && x.Timestamp <= filters.ToDate) ? true : false)))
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
                    db.Configuration.LazyLoadingEnabled = false;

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
                    result = db.Database.Delete();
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
                        originalDevice.AgentDeviceLogCollection = originalDevice.AgentDeviceLogCollection.Where(x =>
                                                                                                 {
                                                                                                     // Data must be within date limits.
                                                                                                     if ((x.Timestamp >= from && x.Timestamp <= to))
                                                                                                         return true;
                                                                                                     else
                                                                                                         return false;
                                                                                                 })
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
                                sysPowerSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = item.PowerOutput.Current * item.PowerOutput.Voltage });
                                deviceTemperatureSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = item.Status.Temperature });
                            }

                            data.ChartSeries.Add(sysPowerSeries);
                            data.ChartSeries.Add(deviceTemperatureSeries);
                        }

                        originalDevice.DeviceSettings = originalDevice.DeviceSettingsCollection.OrderByDescending(x => x.Timestamp).FirstOrDefault();

                        if (originalDevice.DeviceSettings != null && originalDevice.DeviceSettings.Bays > 0)
                        {
                            // Info per bay.
                            for (int i = 0; i < originalDevice.DeviceSettings.Bays; i++)
                            {
                                int currentBay = i + 1;
                                var batteryData = db.AgentBatteryLogs.AsEnumerable() // It appears we need this otherwise lambda expressions will fail while converting to SQL.
                                                                                     // This gets it to memory so not executed as SQL.
                                                                .Where(x =>
                                                                            {
                                                                                // Data must be for the current device and bay, and within date limits.
                                                                                if (x.DeviceSerialNumber == originalDevice.SerialNumber && x.Bay == currentBay &&
                                                                                    (x.Timestamp >= from && x.Timestamp <= to))
                                                                                    return true;
                                                                                else
                                                                                    return false;
                                                                            })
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
                                    voltageSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = item.OperatingData.Voltage });
                                    currentSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = item.OperatingData.Current });
                                    chargeSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = item.SlowChangingDataB.DisplayBoardStatus.PerceivedStateOfCharge });
                                    temperatureSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = item.SlowChangingDataB.BatteryInternalTemperature });
                                    displayTemperatureSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Timestamp, Y = item.SlowChangingDataB.DisplayBoardTemperature });
                                }

                                data.ChartSeries.Add(voltageSeries);
                                data.ChartSeries.Add(currentSeries);
                                data.ChartSeries.Add(chargeSeries);
                                data.ChartSeries.Add(temperatureSeries);
                                data.ChartSeries.Add(displayTemperatureSeries);
                            }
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
    }
}
