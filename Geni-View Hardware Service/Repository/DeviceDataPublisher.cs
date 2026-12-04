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
using DeviceSettings = GeniView.Data.Hardware.DeviceSettings;
using AgentDeviceLog = GeniView.Data.Hardware.AgentDeviceLog;
using AgentBatteryLog = GeniView.Data.Hardware.AgentBatteryLog;
using BatterySettings = GeniView.Data.Hardware.BatterySettings;
using System.Linq;
using System.Threading;

namespace GeniView.Hardware.Service.Repository
{
    internal class DeviceDataPublisher
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        // Too high will cause WCF message limit error, so need to adjust WCF message sizes.
        private const int DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT = 100; // Maximum item count for each type of item (settings, data, logs) sent in each method call to Cloud.
        private const int DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT = 1000; // Maximum missing item count to query from Cloud at one time.

        public void PublishNewDeviceEvents(string deviceSerialNumber)
        {
            if (AgentSettingsManager.GetSettings().DeviceDataPublishEnabled)
            {
                // SN required
                if (String.IsNullOrWhiteSpace(deviceSerialNumber))
                    return;

                _logger.Info($"Publishing new Device Events to Cloud for Device with SN {deviceSerialNumber} has started.");

                try
                {
                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();

                    using (GeniViewDataRepository db = new GeniViewDataRepository())
                    {

                        Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == deviceSerialNumber);

                        if (originalDevice != null)
                        {
                            using (DeviceDataPublishServiceClient client = new DeviceDataPublishServiceClient())
                            {
                                PublishNewDeviceEvents(originalDevice, client, db);
                            }
                        }
                    }
                    _logger.Info($"Publishing new Device Events to Cloud for Device with SN {deviceSerialNumber} has completed. Elapsed time: {0}.", sw.Elapsed);
                }
                catch (Exception ex)
                {
                    string message = "Publishing new Device Events to Cloud failed.";
                    _logger.Error(ex, message);
                }
            }
        }

        public void PublishAgentDeviceData(CancellationToken cancellationToken)
        {
            if (AgentSettingsManager.GetSettings().DeviceDataPublishEnabled)
            {
                try
                {
                    _logger.Info("Publishing Agent Device data to Cloud has started.");
                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();

                    // Check if already canceled.
                    cancellationToken.ThrowIfCancellationRequested();

                    using (GeniViewDataRepository db = new GeniViewDataRepository())
                    {

                        using (DeviceDataPublishServiceClient client = new DeviceDataPublishServiceClient())
                        {
                            foreach (var device in db.Devices)
                            {
                                // Check for cancellation.
                                cancellationToken.ThrowIfCancellationRequested();

                                // PROCESS NEW/MISSING DEVICE EVENTS FOR DEVICE.
                                PublishNewDeviceEvents(device, client, db);

                                // Check for cancellation.
                                cancellationToken.ThrowIfCancellationRequested();

                                PublishMissingDeviceEvents(device, client, db);

                                // Check for cancellation.
                                cancellationToken.ThrowIfCancellationRequested();

                                // PROCESS NEW AGENT DATA FOR DEVICE.
                                PublishNewAgentDeviceData(device, client, db);

                                // Check for cancellation.
                                cancellationToken.ThrowIfCancellationRequested();

                                // PROCESS MISSING AGENT DATA FOR DEVICE.
                                PublishMissingAgentDeviceData(device, client, db);
                            }

                            // PROCESS DATA FOR BATTERY.
                            // No need to check for new data since battery data will be paired to device for syncing.
                            foreach (var battery in db.Batteries)
                            {
                                // Check for cancellation.
                                cancellationToken.ThrowIfCancellationRequested();

                                // PROCESS MISSING DATA FOR BATTERY.
                                PublishMissingAgentBatteryData(battery, client, db);
                            }
                        }
                    }

                    sw.Stop();
                    _logger.Info("Publishing Agent Device data to Cloud has completed. Elapsed time: {0}.", sw.Elapsed);
                }
                catch (Exception ex)
                {
                    string message = "Publishing Agent Device data to Cloud failed.";
                    _logger.Error(ex, message);
                }
            }
        }

        public void PublishInternalDeviceData(CancellationToken cancellationToken)
        {
            if (AgentSettingsManager.GetSettings().DeviceDataPublishEnabled)
            {
                try
                {
                    _logger.Info("Publishing Internal Device data to Cloud has started.");
                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();

                    // Check if already canceled.
                    cancellationToken.ThrowIfCancellationRequested();

                    using (GeniViewDataRepository db = new GeniViewDataRepository())
                    {

                        using (DeviceDataPublishServiceClient client = new DeviceDataPublishServiceClient())
                        {
                            foreach (var device in db.Devices)
                            {
                                // Check for cancellation.
                                cancellationToken.ThrowIfCancellationRequested();

                                // PROCESS NEW AGENT DATA FOR DEVICE.
                                PublishNewInternalDeviceData(device, client, db);

                                // Check for cancellation.
                                cancellationToken.ThrowIfCancellationRequested();

                                // PROCESS MISSING AGENT DATA FOR DEVICE.
                                PublishMissingInternalDeviceData(device, client, db);
                            }

                            // PROCESS DATA FOR BATTERY.
                            // No need to check for new data since battery data will be paired to device for syncing.
                            foreach (var battery in db.Batteries)
                            {
                                // Check for cancellation.
                                cancellationToken.ThrowIfCancellationRequested();

                                // PROCESS MISSING DATA FOR BATTERY.
                                PublishMissingInternalBatteryData(battery, client, db);
                            }
                        }
                    }

                    sw.Stop();
                    _logger.Info("Publishing Internal Device data to Cloud has completed. Elapsed time: {0}.", sw.Elapsed);
                }
                catch (Exception ex)
                {
                    string message = "Publishing Internal Device data to Cloud failed.";
                    _logger.Error(ex, message);
                }
            }
        }

        /// <summary>
        /// Publishes Device Events only.
        /// </summary>
        private void PublishNewDeviceEvents(Device deviceInDb, DeviceDataPublishServiceClient client, GeniViewDataRepository db)
        {
            _logger.Debug($"Publishing new Device Events to Cloud for Device {deviceInDb.SerialNumber}.");

            // Need to clear all navigation properties.
            var tempDevice = deviceInDb.DeepCopy();
            tempDevice.ClearNavigationProperties();

            // Total published data counters.
            int totalEventCount = 0;

            // DEVICE EVENTS
            // Load data explicitly.
            var localDeviceEventsCollection = db.Entry(deviceInDb).Collection(x => x.DeviceEventCollection)
                                                                  .Query()
                                                                  .AsNoTracking()
                                                                  .OrderByDescending(x => x.Timestamp);

            int localDeviceEventsCollectionCount = localDeviceEventsCollection.Count();

            DateTime? fromDeviceEventDate = null;
            DateTime? toDeviceEventDate = null;
            DateTime? latestPublishedDeviceEventDate = null;
            PublishedEventsInformation publishedEventInfo = null;

            if (localDeviceEventsCollectionCount > 0)
            {
                fromDeviceEventDate = localDeviceEventsCollection.Min(x => x.Timestamp);
                toDeviceEventDate = localDeviceEventsCollection.Max(x => x.Timestamp);

                _logger.Debug("Local repository reported available Device Events for Device {0}: Count {1} between {2} and {3}.", deviceInDb.SerialNumber, localDeviceEventsCollectionCount, fromDeviceEventDate, toDeviceEventDate);

                publishedEventInfo = client.GetPublishedDeviceEventsInformation(deviceInDb.SerialNumber, fromDeviceEventDate.Value.ToUniversalTime(), toDeviceEventDate.Value.ToUniversalTime());
                latestPublishedDeviceEventDate = publishedEventInfo.LatestEntryDate?.ToLocalTime();

                _logger.Debug("Cloud reported Device Events for Device {0}: Count {1} with Latest Entry on {2} for given time constraints.", deviceInDb.SerialNumber, publishedEventInfo.Count, latestPublishedDeviceEventDate);

                // If cloud data entry count is 0, or new data available, publish
                if (publishedEventInfo.Count == 0 || latestPublishedDeviceEventDate < toDeviceEventDate)
                {
                    int totalEventsToPublishCount = localDeviceEventsCollection.Where(x => (latestPublishedDeviceEventDate != null ? x.Timestamp > latestPublishedDeviceEventDate : true))
                                                                               .Count();

                    _logger.Debug("Device Events for Device {0} that need to be published: Count {1}.", tempDevice.SerialNumber, totalEventsToPublishCount);
                }
            }

            int page = 1;
            bool hasDataToPublish = false;

            // Get information and publish in pages.
            do
            {
                // Need to clear all navigation properties.
                tempDevice.ClearNavigationProperties();

                // DEVICE EVENTS
                if (localDeviceEventsCollectionCount > 0)
                {
                    // If cloud data entry count is 0, or new data available, publish
                    if (publishedEventInfo.Count == 0 || latestPublishedDeviceEventDate < toDeviceEventDate)
                    {
                        tempDevice.DeviceEventCollection = localDeviceEventsCollection.Where(x => (latestPublishedDeviceEventDate != null ? x.Timestamp > latestPublishedDeviceEventDate : true))
                                                                                      .Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                      .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                      .ToList();

                        // Convert all dates to UTC.
                        foreach (var item in tempDevice.DeviceEventCollection)
                        {
                            item.Timestamp = item.Timestamp.ToUniversalTime();
                        }
                    }
                }

                // Next page.
                page++;

                if (tempDevice.DeviceEventCollection != null && tempDevice.DeviceEventCollection.Count > 0)
                {
                    hasDataToPublish = true;

                    totalEventCount += (tempDevice.DeviceEventCollection == null ? 0 : tempDevice.DeviceEventCollection.Count);

                    PublishDeviceData(tempDevice, client, false, db);
                }
                else
                {
                    hasDataToPublish = false;
                }
            } while (hasDataToPublish);

            _logger.Debug($"Publishing new Device Events to Cloud for Device {deviceInDb.SerialNumber} complete. Published Device Events - {totalEventCount}.");
        }

        /// <summary>
        /// Publishes Device Settings and Agent Device Logs and corresponding Battery Logs.
        /// </summary>
        private void PublishNewAgentDeviceData(Device deviceInDb, DeviceDataPublishServiceClient client, GeniViewDataRepository db)
        {
            _logger.Debug($"Publishing new Agent Device data to Cloud for Device {deviceInDb.SerialNumber}.");

            // Need to clear all navigation properties.
            var tempDevice = deviceInDb.DeepCopy();
            tempDevice.ClearNavigationProperties();

            // Total published data counters.
            int totalSettingsCount = 0;
            int totalLogCount = 0;

            // DEVICE SETTINGS
            // Load data explicitly.
            var localDeviceSettingsCollection = db.Entry(deviceInDb).Collection(x => x.DeviceSettingsCollection)
                                                                    .Query()
                                                                    .AsNoTracking()
                                                                    .OrderByDescending(x => x.Timestamp);

            int localDeviceSettingsCollectionCount = localDeviceSettingsCollection.Count();

            DateTime? fromDeviceSettingsDate = null;
            DateTime? toDeviceSettingsDate = null;
            DateTime? latestPublishedDeviceSettingsDate = null;
            PublishedSettingsInformation publishedSettingsInfo = null;

            if (localDeviceSettingsCollectionCount > 0)
            {
                fromDeviceSettingsDate = localDeviceSettingsCollection.Min(x => x.Timestamp);
                toDeviceSettingsDate = localDeviceSettingsCollection.Max(x => x.Timestamp);

                _logger.Debug("Local repository reported available Device Settings for Device {0}: Count {1} between {2} and {3}.", deviceInDb.SerialNumber, localDeviceSettingsCollectionCount, fromDeviceSettingsDate, toDeviceSettingsDate);

                publishedSettingsInfo = client.GetPublishedDeviceSettingsInformation(deviceInDb.SerialNumber, fromDeviceSettingsDate.Value.ToUniversalTime(), toDeviceSettingsDate.Value.ToUniversalTime());
                latestPublishedDeviceSettingsDate = publishedSettingsInfo.LatestEntryDate?.ToLocalTime();

                _logger.Debug("Cloud reported Device Settings for Device {0}: Count {1} with Latest Entry on {2} for given time constraints.", deviceInDb.SerialNumber, publishedSettingsInfo.Count, latestPublishedDeviceSettingsDate);

                // If cloud data entry count is 0, or new data available, publish.
                if (publishedSettingsInfo.Count == 0 || latestPublishedDeviceSettingsDate < toDeviceSettingsDate)
                {
                    int totalSettingsToPublishCount = localDeviceSettingsCollection.Where(x => (latestPublishedDeviceSettingsDate != null ? x.Timestamp > latestPublishedDeviceSettingsDate : true))
                                                                                   .Count();

                    _logger.Debug("Device Settings for Device {0} that need to be published: Count {1}.", tempDevice.SerialNumber, totalSettingsToPublishCount);
                }
            }

            // AGENT DEVICE LOGS
            // Load data explicitly.
            var localAgentDeviceLogCollection = db.Entry(deviceInDb).Collection(x => x.AgentDeviceLogCollection)
                                                                    .Query()
                                                                    .AsNoTracking()
                                                                    .OrderByDescending(x => x.Timestamp);

            int localAgentDeviceLogCollectionCount = localAgentDeviceLogCollection.Count();

            DateTime? fromAgentDeviceLogDate = null;
            DateTime? toAgentDeviceLogDate = null;
            DateTime? latestPublishedAgentDeviceLogDate = null;
            PublishedAgentDataInformation publishedAgentDeviceLogsInfo = null;

            if (localAgentDeviceLogCollectionCount > 0)
            {
                fromAgentDeviceLogDate = localAgentDeviceLogCollection.Min(x => x.Timestamp);
                toAgentDeviceLogDate = localAgentDeviceLogCollection.Max(x => x.Timestamp);

                _logger.Debug("Local repository reported available Agent Device Logs for Device {0}: Count {1} between {2} and {3}.", deviceInDb.SerialNumber, localAgentDeviceLogCollectionCount, fromAgentDeviceLogDate, toAgentDeviceLogDate);

                publishedAgentDeviceLogsInfo = client.GetPublishedAgentDeviceLogsInformation(deviceInDb.SerialNumber, fromAgentDeviceLogDate.Value.ToUniversalTime(), toAgentDeviceLogDate.Value.ToUniversalTime());
                latestPublishedAgentDeviceLogDate = publishedAgentDeviceLogsInfo.LatestEntryDate?.ToLocalTime();

                _logger.Debug("Cloud reported Agent Device Logs for Device {0}: Count {1} with Latest Entry on {2} for given time constraints.", deviceInDb.SerialNumber, publishedAgentDeviceLogsInfo.Count, latestPublishedAgentDeviceLogDate);

                // If cloud data entry count is 0, or new data available, publish
                if (publishedAgentDeviceLogsInfo.Count == 0 || latestPublishedAgentDeviceLogDate < toAgentDeviceLogDate)
                {
                    int totalDataToPublishCount = localAgentDeviceLogCollection.Where(x => (publishedAgentDeviceLogsInfo.LatestEntryDate != null ? x.Timestamp > latestPublishedAgentDeviceLogDate : true))
                                                                               .Count();

                    _logger.Debug("Agent Device Logs for Device {0} that need to be published: Count {1}.", tempDevice.SerialNumber, totalDataToPublishCount);
                }
            }

            int page = 1;
            bool hasDataToPublish = false;

            // Get information and publish in pages.
            do
            {
                // Need to clear all navigation properties.
                tempDevice.ClearNavigationProperties();

                // DEVICE SETTINGS
                if (localDeviceSettingsCollectionCount > 0)
                {
                    // If cloud data entry count is 0, or new data available, publish.
                    if (publishedSettingsInfo.Count == 0 || latestPublishedDeviceSettingsDate < toDeviceSettingsDate)
                    {
                        tempDevice.DeviceSettingsCollection = localDeviceSettingsCollection.Where(x => (latestPublishedDeviceSettingsDate != null ? x.Timestamp > latestPublishedDeviceSettingsDate : true))
                                                                                           .Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                           .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                           .ToList();

                        // Convert all dates to UTC.
                        foreach (var item in tempDevice.DeviceSettingsCollection)
                        {
                            item.Timestamp = item.Timestamp.ToUniversalTime();
                            if (item.DeviceTime.HasValue)
                                item.DeviceTime = item.DeviceTime.Value.ToUniversalTime();
                        }
                    }
                }

                // AGENT DEVICE LOGS
                if (localAgentDeviceLogCollectionCount > 0)
                {
                    // If cloud data entry count is 0, or new data available, publish
                    if (publishedAgentDeviceLogsInfo.Count == 0 || latestPublishedAgentDeviceLogDate < toAgentDeviceLogDate)
                    {
                        tempDevice.AgentDeviceLogCollection = localAgentDeviceLogCollection.Where(x => (publishedAgentDeviceLogsInfo.LatestEntryDate != null ? x.Timestamp > latestPublishedAgentDeviceLogDate : true))
                                                                                           .Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                           .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                           .ToList();

                        // Convert all dates to UTC.
                        foreach (var item in tempDevice.AgentDeviceLogCollection)
                        {
                            item.Timestamp = item.Timestamp.ToUniversalTime();
                        }
                    }
                }

                // Next page.
                page++;

                if ((tempDevice.DeviceSettingsCollection != null && tempDevice.DeviceSettingsCollection.Count > 0) ||
                    (tempDevice.AgentDeviceLogCollection != null && tempDevice.AgentDeviceLogCollection.Count > 0))
                {
                    hasDataToPublish = true;

                    totalSettingsCount += (tempDevice.DeviceSettingsCollection == null ? 0 : tempDevice.DeviceSettingsCollection.Count);
                    totalLogCount += (tempDevice.AgentDeviceLogCollection == null ? 0 : tempDevice.AgentDeviceLogCollection.Count);

                    PublishDeviceData(tempDevice, client, true, db);
                }
                else
                {
                    hasDataToPublish = false;
                }
            } while (hasDataToPublish);

            _logger.Debug($"Publishing new Agent Device data to Cloud for Device {deviceInDb.SerialNumber} complete. Published Device Settings - {totalSettingsCount}, Agent Device Logs - {totalLogCount}.");
        }

        private void PublishNewInternalDeviceData(Device deviceInDb, DeviceDataPublishServiceClient client, GeniViewDataRepository db)
        {
            _logger.Debug($"Publishing new Internal Device data to Cloud for Device {deviceInDb.SerialNumber}.");

            // Need to clear all navigation properties.
            var tempDevice = deviceInDb.DeepCopy();
            tempDevice.ClearNavigationProperties();

            // Total published data counters.
            int totalPublishedInternalLogLogCount = 0;

            // INTERNAL DEVICE LOGS
            // Load data explicitly.
            var localInternalDeviceLogCollection = db.Entry(deviceInDb).Collection(x => x.InternalDeviceLogCollection)
                                                                       .Query()
                                                                       .AsNoTracking()
                                                                       .OrderByDescending(x => x.LogIndex);

            int localInternalDeviceLogCollectionCount = localInternalDeviceLogCollection.Count();

            long fromLogIndex = 0;
            long toLogIndex = 0;
            PublishedInternalLogsInformation publishedInternalDeviceLogsInfo = null;

            if (localInternalDeviceLogCollectionCount > 0)
            {
                fromLogIndex = localInternalDeviceLogCollection.Min(x => x.LogIndex);
                toLogIndex = localInternalDeviceLogCollection.Max(x => x.LogIndex);

                _logger.Debug("Local repository reported available Internal Device Logs for Device {0}: Count {1} between Index {2} and {3}.", deviceInDb.SerialNumber, localInternalDeviceLogCollectionCount, fromLogIndex, toLogIndex);

                publishedInternalDeviceLogsInfo = client.GetPublishedInternalDeviceLogsInformation(deviceInDb.SerialNumber, fromLogIndex, toLogIndex);

                _logger.Debug("Cloud reported Internal Device Logs for Device {0}: Count {1} with Latest Entry Index {2} for given index constraints.", deviceInDb.SerialNumber, publishedInternalDeviceLogsInfo.Count, publishedInternalDeviceLogsInfo.LatestEntryIndex);

                // If cloud data entry count is 0, need to add all available data.
                if (publishedInternalDeviceLogsInfo.Count == 0 || publishedInternalDeviceLogsInfo.LatestEntryIndex < toLogIndex)
                {
                    int totalLogsToPublishCount = localInternalDeviceLogCollection.Where(x => (publishedInternalDeviceLogsInfo.LatestEntryIndex != null ? x.LogIndex > publishedInternalDeviceLogsInfo.LatestEntryIndex : true))
                                                                                  .Count();

                    _logger.Debug("Internal Device Logs for Device {0} that need to be published: Count {1}.", tempDevice.SerialNumber, totalLogsToPublishCount);
                }
            }

            int page = 1;
            bool hasDataToPublish = false;

            // Get information and publish in pages.
            do
            {
                // Need to clear all navigation properties.
                tempDevice.ClearNavigationProperties();

                // INTERNAL DEVICE LOGS
                if (localInternalDeviceLogCollectionCount > 0)
                {
                    // If cloud data entry count is 0, need to add all available data.
                    if (publishedInternalDeviceLogsInfo.Count == 0 || publishedInternalDeviceLogsInfo.LatestEntryIndex < toLogIndex)
                    {
                        tempDevice.InternalDeviceLogCollection = localInternalDeviceLogCollection.Where(x => (publishedInternalDeviceLogsInfo.LatestEntryIndex != null ? x.LogIndex > publishedInternalDeviceLogsInfo.LatestEntryIndex : true))
                                                                                                 .Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                                 .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                                 .ToList();
                    }
                }

                // Next page.
                page++;

                if (tempDevice.InternalDeviceLogCollection != null && tempDevice.InternalDeviceLogCollection.Count > 0)
                {
                    hasDataToPublish = true;

                    totalPublishedInternalLogLogCount += (tempDevice.InternalDeviceLogCollection == null ? 0 : tempDevice.InternalDeviceLogCollection.Count);

                    // Convert all dates to UTC.
                    foreach (var item in tempDevice.InternalDeviceLogCollection)
                    {
                        item.Timestamp = item.Timestamp.ToUniversalTime();
                    }

                    PublishDeviceData(tempDevice, client, true, db);
                }
                else
                {
                    hasDataToPublish = false;
                }
            } while (hasDataToPublish);

            _logger.Debug($"Publishing new Internal Device data to Cloud for Device {deviceInDb.SerialNumber} complete. Published Internal Device Logs - {totalPublishedInternalLogLogCount}.");
        }

        private void PublishMissingDeviceEvents(Device deviceInDb, DeviceDataPublishServiceClient client, GeniViewDataRepository db)
        {
            _logger.Debug($"Publishing missing Device Events to Cloud for Device {deviceInDb.SerialNumber}.");

            // Need to clear all navigation properties.
            var tempDevice = deviceInDb.DeepCopy();
            tempDevice.ClearNavigationProperties();

            // Total published data counters.
            int totalEventCount = 0;

            // DEVICE EVENTS
            // Load data explicitly.
            var localDeviceEventsCollection = db.Entry(deviceInDb).Collection(x => x.DeviceEventCollection)
                                                                  .Query()
                                                                  .AsNoTracking()
                                                                  .OrderByDescending(x => x.Timestamp);

            int localDeviceEventsCollectionCount = localDeviceEventsCollection.Count();

            DateTime? fromDeviceEventDate = null;
            DateTime? toDeviceEventDate = null;
            DateTime? latestPublishedDeviceEventDate = null;
            PublishedEventsInformation publishedEventInfo = null;

            if (localDeviceEventsCollectionCount > 0)
            {
                fromDeviceEventDate = localDeviceEventsCollection.Min(x => x.Timestamp);
                toDeviceEventDate = localDeviceEventsCollection.Max(x => x.Timestamp);

                _logger.Debug("Local repository reported available Device Events for Device {0}: Count {1} between {2} and {3}.", deviceInDb.SerialNumber, localDeviceEventsCollectionCount, fromDeviceEventDate, toDeviceEventDate);

                publishedEventInfo = client.GetPublishedDeviceEventsInformation(deviceInDb.SerialNumber, fromDeviceEventDate.Value.ToUniversalTime(), toDeviceEventDate.Value.ToUniversalTime());
                latestPublishedDeviceEventDate = publishedEventInfo.LatestEntryDate?.ToLocalTime();

                _logger.Debug("Cloud reported Device Events for Device {0}: Count {1} with Latest Entry on {2} for given time constraints.", deviceInDb.SerialNumber, publishedEventInfo.Count, latestPublishedDeviceEventDate);
            }

            int eventsPage = 1;
            bool hasDataToPublish = false;

            // Get information and publish in pages.
            do
            {
                // Need to clear all navigation properties.
                tempDevice.ClearNavigationProperties();

                // DEVICE EVENTS
                if (localDeviceEventsCollectionCount > 0)
                {
                    // If event count is less than available event in repository, we must be missing some.
                    if (publishedEventInfo.Count < localDeviceEventsCollectionCount)
                    {
                        List<DeviceEvent> tempEventList = new List<DeviceEvent>();

                        // Since publish event is also paged, exceeding max item count here is ok.
                        while (tempEventList.Count < DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                        {
                            var availableEventDatesUtc = localDeviceEventsCollection.Select(x => x.Timestamp)
                                                                                    .Skip((eventsPage++ - 1) * DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                    .Take(DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                     .ToList()
                                                                                     .Select(x => x.ToUniversalTime()) // Executes locally after ToList()
                                                                                     .ToList();

                            if (availableEventDatesUtc.Count() > 0)
                            {
                                var neededDataUtc = client.GetMissingDeviceEventDates(deviceInDb.SerialNumber, availableEventDatesUtc);

                                if (neededDataUtc != null && neededDataUtc.Count() > 0)
                                {
                                    var neededData = neededDataUtc.Select(x => x.ToLocalTime());
                                    tempEventList.AddRange(localDeviceEventsCollection.Where(x => neededData.Contains(x.Timestamp)).ToList());
                                }
                            }
                            else
                                break;
                        }

                        tempDevice.DeviceEventCollection = tempEventList;

                        // Convert all dates to UTC.
                        foreach (var item in tempDevice.DeviceEventCollection)
                        {
                            item.Timestamp = item.Timestamp.ToUniversalTime();
                        }

                        _logger.Debug("Missing Device Events for Device {0} that need to be published: Count {1}.", tempDevice.SerialNumber, tempDevice.DeviceEventCollection.Count);
                    }
                }

                if (tempDevice.DeviceEventCollection != null && tempDevice.DeviceEventCollection.Count > 0)
                {
                    hasDataToPublish = true;

                    totalEventCount += (tempDevice.DeviceEventCollection == null ? 0 : tempDevice.DeviceEventCollection.Count);

                    PublishDeviceData(tempDevice, client, false, db);
                }
                else
                {
                    hasDataToPublish = false;
                }
            } while (hasDataToPublish);

            _logger.Debug($"Publishing missing Device Events to Cloud for Device {deviceInDb.SerialNumber} complete. Published Device Events - {totalEventCount}.");
        }

        private void PublishMissingAgentDeviceData(Device deviceInDb, DeviceDataPublishServiceClient client, GeniViewDataRepository db)
        {
            _logger.Debug($"Publishing missing Agent Device data to Cloud for Device {deviceInDb.SerialNumber}.");

            // Need to clear all navigation properties.
            var tempDevice = deviceInDb.DeepCopy();
            tempDevice.ClearNavigationProperties();

            // Total published data counters.
            int totalSettingsCount = 0;
            int totalLogCount = 0;

            // DEVICE SETTINGS
            // Load data explicitly.
            var localDeviceSettingsCollection = db.Entry(deviceInDb).Collection(x => x.DeviceSettingsCollection)
                                                                    .Query()
                                                                    .AsNoTracking()
                                                                    .OrderByDescending(x => x.Timestamp);

            int localDeviceSettingsCollectionCount = localDeviceSettingsCollection.Count();

            DateTime? fromDeviceSettingsDate = null;
            DateTime? toDeviceSettingsDate = null;
            DateTime? latestPublishedDeviceSettingsDate = null;
            PublishedSettingsInformation publishedSettingsInfo = null;

            if (localDeviceSettingsCollectionCount > 0)
            {
                fromDeviceSettingsDate = localDeviceSettingsCollection.Min(x => x.Timestamp);
                toDeviceSettingsDate = localDeviceSettingsCollection.Max(x => x.Timestamp);

                _logger.Debug("Local repository reported available Device Settings for Device {0}: Count {1} between {2} and {3}.", deviceInDb.SerialNumber, localDeviceSettingsCollectionCount, fromDeviceSettingsDate, toDeviceSettingsDate);

                publishedSettingsInfo = client.GetPublishedDeviceSettingsInformation(deviceInDb.SerialNumber, fromDeviceSettingsDate.Value.ToUniversalTime(), toDeviceSettingsDate.Value.ToUniversalTime());
                latestPublishedDeviceSettingsDate = publishedSettingsInfo.LatestEntryDate?.ToLocalTime();

                _logger.Debug("Cloud reported Device Settings for Device {0}: Count {1} with Latest Entry on {2} for given time constraints.", deviceInDb.SerialNumber, publishedSettingsInfo.Count, latestPublishedDeviceSettingsDate);
            }

            // AGENT DEVICE LOGS
            // Load data explicitly.
            var localAgentDeviceLogCollection = db.Entry(deviceInDb).Collection(x => x.AgentDeviceLogCollection)
                                                                    .Query()
                                                                    .AsNoTracking()
                                                                    .OrderByDescending(x => x.Timestamp);

            int localAgentDeviceLogCollectionCount = localAgentDeviceLogCollection.Count();

            DateTime? fromAgentDeviceLogDate = null;
            DateTime? toAgentDeviceLogDate = null;
            DateTime? latestPublishedAgentDeviceLogDate = null;
            PublishedAgentDataInformation publishedAgentDeviceLogsInfo = null;

            if (localAgentDeviceLogCollectionCount > 0)
            {
                fromAgentDeviceLogDate = localAgentDeviceLogCollection.Min(x => x.Timestamp);
                toAgentDeviceLogDate = localAgentDeviceLogCollection.Max(x => x.Timestamp);

                _logger.Debug("Local repository reported available Agent Device Logs for Device {0}: Count {1} between {2} and {3}.", deviceInDb.SerialNumber, localAgentDeviceLogCollectionCount, fromAgentDeviceLogDate, toAgentDeviceLogDate);

                publishedAgentDeviceLogsInfo = client.GetPublishedAgentDeviceLogsInformation(deviceInDb.SerialNumber, fromAgentDeviceLogDate.Value.ToUniversalTime(), toAgentDeviceLogDate.Value.ToUniversalTime());
                latestPublishedAgentDeviceLogDate = publishedAgentDeviceLogsInfo.LatestEntryDate?.ToLocalTime();

                _logger.Debug("Cloud reported Agent Device Logs for Device {0}: Count {1} with Latest Entry on {2} for given time constraints.", deviceInDb.SerialNumber, publishedAgentDeviceLogsInfo.Count, latestPublishedAgentDeviceLogDate);
            }

            int settingsPage = 1;
            int dataPage = 1;
            bool hasDataToPublish = false;

            // Get information and publish in pages.
            do
            {
                // Need to clear all navigation properties.
                tempDevice.ClearNavigationProperties();

                // DEVICE SETTINGS
                if (localDeviceSettingsCollectionCount > 0)
                {
                    // If data count is less than available data in repository, we must be missing some.
                    if (publishedSettingsInfo.Count < localDeviceSettingsCollectionCount)
                    {
                        List<DeviceSettings> tempSettingsList = new List<DeviceSettings>();

                        // Since publish data is also paged, exceeding max item count here is ok.
                        while (tempSettingsList.Count < DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                        {
                            var availableSettingsDatesUtc = localDeviceSettingsCollection.Select(x => x.Timestamp)
                                                                                         .Skip((settingsPage++ - 1) * DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                         .Take(DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                         .ToList()
                                                                                         .Select(x => x.ToUniversalTime()) // Executes locally after ToList()
                                                                                         .ToList();

                            if (availableSettingsDatesUtc.Count() > 0)
                            {
                                var neededDataUtc = client.GetMissingDeviceSettingsDates(deviceInDb.SerialNumber, availableSettingsDatesUtc);

                                if (neededDataUtc != null && neededDataUtc.Count() > 0)
                                {
                                    var neededData = neededDataUtc.Select(x => x.ToLocalTime());
                                    tempSettingsList.AddRange(localDeviceSettingsCollection.Where(x => neededData.Contains(x.Timestamp)).ToList());
                                }
                            }
                            else
                                break;
                        }

                        tempDevice.DeviceSettingsCollection = tempSettingsList;

                        // Convert all dates to UTC.
                        foreach (var item in tempDevice.DeviceSettingsCollection)
                        {
                            item.Timestamp = item.Timestamp.ToUniversalTime();
                            if (item.DeviceTime.HasValue)
                                item.DeviceTime = item.DeviceTime.Value.ToUniversalTime();
                        }

                        _logger.Debug("Missing Device Settings for Device {0} that need to be published: Count {1}.", tempDevice.SerialNumber, tempDevice.DeviceSettingsCollection.Count);
                    }
                }

                // AGENT DEVICE LOGS
                if (localAgentDeviceLogCollectionCount > 0)
                {
                    // If data count is less than available data in repository, we must be missing some.
                    if (publishedAgentDeviceLogsInfo.Count < localAgentDeviceLogCollectionCount)
                    {
                        List<AgentDeviceLog> tempDataList = new List<AgentDeviceLog>();

                        // Since publish data is also paged, exceeding max item count here is ok.
                        while (tempDataList.Count < DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                        {
                            var availableDataDatesUtc = localAgentDeviceLogCollection.Select(x => x.Timestamp)
                                                                                     .Skip((dataPage++ - 1) * DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                     .Take(DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                     .ToList()
                                                                                     .Select(x => x.ToUniversalTime()) // Executes locally after ToList()
                                                                                     .ToList();

                            if (availableDataDatesUtc.Count() > 0)
                            {
                                var neededDataUtc = client.GetMissingAgentDeviceLogDates(deviceInDb.SerialNumber, availableDataDatesUtc);

                                if (neededDataUtc != null && neededDataUtc.Count() > 0)
                                {
                                    var neededData = neededDataUtc.Select(x => x.ToLocalTime());
                                    tempDataList.AddRange(localAgentDeviceLogCollection.Where(x => neededData.Contains(x.Timestamp)).ToList());
                                }
                            }
                            else
                                break;
                        }

                        tempDevice.AgentDeviceLogCollection = tempDataList;

                        // Convert all dates to UTC.
                        foreach (var item in tempDevice.AgentDeviceLogCollection)
                        {
                            item.Timestamp = item.Timestamp.ToUniversalTime();
                        }

                        _logger.Debug("Missing Agent Device Logs for Device {0} that need to be published: Count {1}.", tempDevice.SerialNumber, tempDevice.AgentDeviceLogCollection.Count);
                    }
                }

                if ((tempDevice.DeviceSettingsCollection != null && tempDevice.DeviceSettingsCollection.Count > 0) ||
                    (tempDevice.AgentDeviceLogCollection != null && tempDevice.AgentDeviceLogCollection.Count > 0))
                {
                    hasDataToPublish = true;

                    totalSettingsCount += (tempDevice.DeviceSettingsCollection == null ? 0 : tempDevice.DeviceSettingsCollection.Count);
                    totalLogCount += (tempDevice.AgentDeviceLogCollection == null ? 0 : tempDevice.AgentDeviceLogCollection.Count);

                    PublishDeviceData(tempDevice, client, true, db);
                }
                else
                {
                    hasDataToPublish = false;
                }
            } while (hasDataToPublish);

            _logger.Debug($"Publishing missing Agent Device data to Cloud for Device {deviceInDb.SerialNumber} complete. Published Device Settings - {totalSettingsCount}, Agent Device Logs - {totalLogCount}.");
        }

        private void PublishMissingInternalDeviceData(Device deviceInDb, DeviceDataPublishServiceClient client, GeniViewDataRepository db)
        {
            _logger.Debug($"Publishing missing Internal Device data to Cloud for Device {deviceInDb.SerialNumber}.");

            // Need to clear all navigation properties.
            var tempDevice = deviceInDb.DeepCopy();
            tempDevice.ClearNavigationProperties();

            // Total published data counters.
            int totalLogCount = 0;

            // INTERNAL DEVICE LOGS
            // Load data explicitly.
            var localInternalDeviceLogCollection = db.Entry(deviceInDb).Collection(x => x.InternalDeviceLogCollection)
                                                                       .Query()
                                                                       .AsNoTracking()
                                                                       .OrderByDescending(x => x.LogIndex);

            int localInternalDeviceLogCollectionCount = localInternalDeviceLogCollection.Count();

            long fromLogIndex = 0;
            long toLogIndex = 0;
            PublishedInternalLogsInformation publishedInternalDeviceLogsInfo = null;

            if (localInternalDeviceLogCollectionCount > 0)
            {
                fromLogIndex = localInternalDeviceLogCollection.Min(x => x.LogIndex);
                toLogIndex = localInternalDeviceLogCollection.Max(x => x.LogIndex);

                _logger.Debug("Local repository reported available Internal Device Logs for Device {0}: Count {1} between Index {2} and {3}.", deviceInDb.SerialNumber, localInternalDeviceLogCollectionCount, fromLogIndex, toLogIndex);

                publishedInternalDeviceLogsInfo = client.GetPublishedInternalDeviceLogsInformation(deviceInDb.SerialNumber, fromLogIndex, toLogIndex);

                _logger.Debug("Cloud reported Internal Device Logs for Device {0}: Count {1} with Latest Entry Index {2} for given index constraints.", deviceInDb.SerialNumber, publishedInternalDeviceLogsInfo.Count, publishedInternalDeviceLogsInfo.LatestEntryIndex);
            }

            int page = 1;
            bool hasDataToPublish = false;

            // Get information and publish in pages.
            do
            {
                // Need to clear all navigation properties.
                tempDevice.ClearNavigationProperties();

                // INTERNAL DEVICE LOGS
                if (localInternalDeviceLogCollectionCount > 0)
                {
                    // If data count is less than available data in repository, we must be missing some.
                    if (publishedInternalDeviceLogsInfo.Count < localInternalDeviceLogCollectionCount)
                    {
                        List<InternalDeviceLog> tempLogsList = new List<InternalDeviceLog>();

                        // Since publish data is also paged, exceeding max item count here is ok.
                        while (tempLogsList.Count < DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                        {
                            var availableLogIndices = localInternalDeviceLogCollection.Select(x => x.LogIndex)
                                                                                      .Skip((page++ - 1) * DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                      .Take(DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                      .ToList();
                            if (availableLogIndices.Count() > 0)
                            {
                                var neededData = client.GetMissingInternalDeviceLogIndices(deviceInDb.SerialNumber, availableLogIndices);

                                if (neededData != null && neededData.Count() > 0)
                                {
                                    tempLogsList.AddRange(localInternalDeviceLogCollection.Where(x => neededData.Contains(x.LogIndex)).ToList());
                                }
                            }
                            else
                                break;
                        }

                        tempDevice.InternalDeviceLogCollection = tempLogsList;

                        // Convert all dates to UTC.
                        foreach (var item in tempDevice.InternalDeviceLogCollection)
                        {
                            item.Timestamp = item.Timestamp.ToUniversalTime();
                        }

                        _logger.Debug("Missing Internal Device Logs for Device {0} that need to be published: Count {1}.", tempDevice.SerialNumber, tempDevice.InternalDeviceLogCollection.Count);
                    }
                }

                if (tempDevice.InternalDeviceLogCollection != null && tempDevice.InternalDeviceLogCollection.Count > 0)
                {
                    hasDataToPublish = true;

                    totalLogCount += (tempDevice.InternalDeviceLogCollection == null ? 0 : tempDevice.InternalDeviceLogCollection.Count);

                    PublishDeviceData(tempDevice, client, true, db);
                }
                else
                {
                    hasDataToPublish = false;
                }
            } while (hasDataToPublish);

            _logger.Debug($"Publishing missing Internal Device data to Cloud for Device {deviceInDb.SerialNumber} complete. Internal Device Logs - {totalLogCount}.");
        }

        private void PublishDeviceData(Device device, DeviceDataPublishServiceClient client, bool includeReferencedBatteries, GeniViewDataRepository db)
        {
            if (device == null)
                return;

            int totalBatterySettingsCount = 0;
            int totalBatteryDataCount = 0;
            int totalBatteryLogsCount = 0;

            _logger.Debug("Publishing information to Cloud for Device {0}.", device.SerialNumber);

            var agent = AgentBuilder.Build();

            var tempDevice = device.DeepCopy();

            int page = 1;
            bool hasDataToPublish = false;

            do
            {
                // Set this to true if any data type has something to publish.
                hasDataToPublish = false;

                // Need to clear all navigation properties.
                tempDevice.ClearNavigationProperties();

                // DEVICE SETTINGS
                if (device.DeviceSettingsCollection != null && device.DeviceSettingsCollection.Count > 0)
                {
                    tempDevice.DeviceSettingsCollection = device.DeviceSettingsCollection.Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                         .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                         .ToList();

                    if (tempDevice.DeviceSettingsCollection.Count > 0)
                    {
                        hasDataToPublish = true;

                        // Clear navigation properties.
                        foreach (var item in tempDevice.DeviceSettingsCollection)
                        {
                            item.ClearNavigationProperties();
                        }
                    }
                }

                // AGENT DEVICE LOGS
                if (device.AgentDeviceLogCollection != null && device.AgentDeviceLogCollection.Count > 0)
                {
                    tempDevice.AgentDeviceLogCollection = device.AgentDeviceLogCollection.Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                         .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                         .ToList();

                    if (tempDevice.AgentDeviceLogCollection.Count > 0)
                    {
                        hasDataToPublish = true;

                        // Clear navigation properties.
                        foreach (var item in tempDevice.AgentDeviceLogCollection)
                        {
                            item.ClearNavigationProperties();
                        }
                    }
                }

                // INTERNAL DEVICE LOGS
                if (device.InternalDeviceLogCollection != null && device.InternalDeviceLogCollection.Count > 0)
                {
                    tempDevice.InternalDeviceLogCollection = device.InternalDeviceLogCollection.Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                               .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                               .ToList();

                    if (tempDevice.InternalDeviceLogCollection.Count > 0)
                    {
                        hasDataToPublish = true;

                        // Clear navigation properties.
                        foreach (var item in tempDevice.InternalDeviceLogCollection)
                        {
                            item.ClearNavigationProperties();
                        }
                    }
                }

                // DEVICE EVENTS
                if (device.DeviceEventCollection != null && device.DeviceEventCollection.Count > 0)
                {
                    tempDevice.DeviceEventCollection = device.DeviceEventCollection.Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                   .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                   .ToList();

                    if (tempDevice.DeviceEventCollection.Count > 0)
                    {
                        hasDataToPublish = true;

                        // Clear navigation properties.
                        foreach (var item in tempDevice.DeviceEventCollection)
                        {
                            item.ClearNavigationProperties();
                        }
                    }
                }

                // Next page.
                page++;

                if (hasDataToPublish)
                {
                    IEnumerable<Battery> batteriesToPublish = null;

                    if (includeReferencedBatteries)
                    {
                        batteriesToPublish = GetBatteriesToPublishForDevice(tempDevice, client, db);

                        if (batteriesToPublish != null)
                        {
                            foreach (var battery in batteriesToPublish)
                            {
                                totalBatterySettingsCount += (battery.BatterySettingsCollection == null ? 0 : battery.BatterySettingsCollection.Count);
                                totalBatteryDataCount += (battery.AgentBatteryLogCollection == null ? 0 : battery.AgentBatteryLogCollection.Count);
                                totalBatteryLogsCount += (battery.InternalBatteryLogCollection == null ? 0 : battery.InternalBatteryLogCollection.Count);
                            }
                        }
                    }

                    client.PublishDeviceData(tempDevice, (batteriesToPublish == null ? null : batteriesToPublish.ToList()), agent);
                }

            } while (hasDataToPublish);

            _logger.Debug("Published information to Cloud for Device {0} with Device Settings - {1}, Agent Device Logs - {2}, Internal Device Logs - {3}, Device Events - {4}.",
                device.SerialNumber,
                (device.DeviceSettingsCollection == null ? "0" : device.DeviceSettingsCollection.Count.ToString()),
                (device.AgentDeviceLogCollection == null ? "0" : device.AgentDeviceLogCollection.Count.ToString()),
                (device.InternalDeviceLogCollection == null ? "0" : device.InternalDeviceLogCollection.Count.ToString()),
                (device.DeviceEventCollection == null ? "0" : device.DeviceEventCollection.Count.ToString()));

            if (includeReferencedBatteries)
            {
                _logger.Debug("Published referenced Battery information to Cloud for Device {0} with Battery Settings - {1}, Agent Battery Logs - {2}, and Internal Battery Logs - {3}.",
                    device.SerialNumber, totalBatterySettingsCount, totalBatteryDataCount, totalBatteryLogsCount);
            }

            _logger.Debug("Publishing information to Cloud for Device {0} completed.", device.SerialNumber);
        }

        private IEnumerable<Battery> GetBatteriesToPublishForDevice(Device device, DeviceDataPublishServiceClient client, GeniViewDataRepository db)
        {
            _logger.Debug("Processing referenced Battery information to publish for Device {0}.", device.SerialNumber);

            // List of unique batteries that contain data items (data, log, etc.).
            List<Battery> batteriesToPublish = new List<Battery>();

            // AGENT BATTERY LOGS
            if (device.AgentDeviceLogCollection != null && device.AgentDeviceLogCollection.Count > 0)
            {
                // Dates are here already in UTC, convert back to local.
                var dataDates = device.AgentDeviceLogCollection.Select(x => x.Timestamp.ToLocalTime());
                // Get battery data that matches current device and given device data timestamps.
                var agentBatteryLogsToPublish = db.AgentBatteryLogs.Where(x => x.DeviceSerialNumber == device.SerialNumber && dataDates.Contains(x.Timestamp))
                                                                   .Include(x => x.Battery)
                                                                   .AsNoTracking()
                                                                   .ToList();
                // Convert all dates to UTC.
                agentBatteryLogsToPublish.ForEach(x => x.Timestamp = x.Timestamp.ToUniversalTime());

                foreach (var agentBatteryLog in agentBatteryLogsToPublish)
                {
                    var battery = batteriesToPublish.FirstOrDefault(x => x.SerialNumberCode == agentBatteryLog.Battery.SerialNumberCode);

                    // If battery is not in the list already, prep and add.
                    if (battery == null)
                    {
                        battery = agentBatteryLog.Battery.DeepCopy();
                        battery.ClearNavigationProperties();

                        batteriesToPublish.Add(battery);
                    }

                    // Clear navigation properties.
                    agentBatteryLog.ClearNavigationProperties();

                    if (battery.AgentBatteryLogCollection == null)
                        battery.AgentBatteryLogCollection = new List<AgentBatteryLog>();

                    battery.AgentBatteryLogCollection.Add(agentBatteryLog);
                }
            }

            // INTERNAL BATTERY LOGS
            if (device.InternalDeviceLogCollection != null && device.InternalDeviceLogCollection.Count > 0)
            {
                var logIndices = device.InternalDeviceLogCollection.Select(x => x.LogIndex);
                // Get battery log that matches current device and given device log indices.
                var internalBatteryLogsToPublish = db.InternalBatteryLogs.Where(x => x.DeviceSerialNumber == device.SerialNumber && logIndices.Contains(x.DeviceLogIndex))
                                                                         .Include(x => x.Battery)
                                                                         .AsNoTracking()
                                                                         .ToList();
                // Convert all dates to UTC.
                internalBatteryLogsToPublish.ForEach(x => x.Timestamp = x.Timestamp.ToUniversalTime());

                foreach (var internalBatteryLog in internalBatteryLogsToPublish)
                {
                    var battery = batteriesToPublish.FirstOrDefault(x => x.SerialNumberCode == internalBatteryLog.Battery.SerialNumberCode);

                    // If battery is not in the list already, prep and add.
                    if (battery == null)
                    {
                        battery = internalBatteryLog.Battery.DeepCopy();
                        battery.ClearNavigationProperties();

                        batteriesToPublish.Add(battery);
                    }

                    // Clear navigation properties.
                    internalBatteryLog.ClearNavigationProperties();

                    if (battery.InternalBatteryLogCollection == null)
                        battery.InternalBatteryLogCollection = new List<InternalBatteryLog>();

                    battery.InternalBatteryLogCollection.Add(internalBatteryLog);
                }
            }

            // BATTERY SETTINGS
            // Once the battery list is ready to be sent, just send the latest settings for each battery. The rest will be synced by missing battery checks.
            // There's no link between device and battery settings to sync.
            foreach (var battery in batteriesToPublish)
            {
                var batteryInDb = db.Batteries.FirstOrDefault(x => x.SerialNumberCode == battery.SerialNumberCode);

                if (batteryInDb != null)
                {
                    // Load data explicitly.
                    var latestLocalBatterySettings = db.Entry(batteryInDb).Collection(x => x.BatterySettingsCollection)
                                                                          .Query()
                                                                          .AsNoTracking()
                                                                          .OrderByDescending(x => x.Timestamp)
                                                                          .FirstOrDefault();

                    if (latestLocalBatterySettings != null)
                    {
                        // Clear navigation properties.
                        latestLocalBatterySettings.ClearNavigationProperties();
                        // Convert all dates to UTC.
                        latestLocalBatterySettings.Timestamp = latestLocalBatterySettings.Timestamp.ToUniversalTime();

                        battery.BatterySettingsCollection = new List<BatterySettings>();
                        battery.BatterySettingsCollection.Add(latestLocalBatterySettings);
                    }
                }
            }

            if (batteriesToPublish.Count > 0)
            {
                foreach (var battery in batteriesToPublish)
                {
                    _logger.Debug("Found referenced Battery {0} to publish for Device {1} with Battery Settings - {2}, Agent Battery Logs - {3}, and Internal Battery Logs - {4}.",
                        battery.SerialNumberCode,
                        device.SerialNumber,
                        (battery.BatterySettingsCollection == null ? "0" : battery.BatterySettingsCollection.Count.ToString()),
                        (battery.AgentBatteryLogCollection == null ? "0" : battery.AgentBatteryLogCollection.Count.ToString()),
                        (battery.InternalBatteryLogCollection == null ? "0" : battery.InternalBatteryLogCollection.Count.ToString()));
                }

                return batteriesToPublish;
            }
            else
            {
                _logger.Debug("Did not find any referenced Battery to publish for Device {0}.", device.SerialNumber);

                return null;
            }
        }

        private void PublishMissingAgentBatteryData(Battery batteryInDb, DeviceDataPublishServiceClient client, GeniViewDataRepository db)
        {
            _logger.Debug($"Publishing missing Agent Battery data in Cloud for Battery {batteryInDb.SerialNumberCode}.");

            // Need to clear all navigation properties.
            var tempBattery = batteryInDb.DeepCopy();
            tempBattery.ClearNavigationProperties();

            // Total published data counters.
            int totalSettingsCount = 0;
            int totalLogCount = 0;

            // BATTERY SETTINGS
            // Load data explicitly.
            var localBatterySettingsCollection = db.Entry(batteryInDb).Collection(x => x.BatterySettingsCollection)
                                                                      .Query()
                                                                      .AsNoTracking()
                                                                      .OrderByDescending(x => x.Timestamp);

            int localBatterySettingsCollectionCount = localBatterySettingsCollection.Count();

            DateTime? fromBatterySettingsDate = null;
            DateTime? toBatterySettingsDate = null;
            DateTime? latestPublishedBatterySettingsDate = null;
            PublishedSettingsInformation publishedSettingsInfo = null;

            if (localBatterySettingsCollectionCount > 0)
            {
                fromBatterySettingsDate = localBatterySettingsCollection.Min(x => x.Timestamp);
                toBatterySettingsDate = localBatterySettingsCollection.Max(x => x.Timestamp);

                _logger.Debug("Local repository reported available Battery Settings for Battery {0}: Count {1} between {2} and {3}.", batteryInDb.SerialNumberCode, localBatterySettingsCollectionCount, fromBatterySettingsDate, toBatterySettingsDate);

                publishedSettingsInfo = client.GetPublishedBatterySettingsInformation(batteryInDb.SerialNumberCode.Value, fromBatterySettingsDate.Value.ToUniversalTime(), toBatterySettingsDate.Value.ToUniversalTime());
                latestPublishedBatterySettingsDate = publishedSettingsInfo.LatestEntryDate?.ToLocalTime();

                _logger.Debug("Cloud reported Battery Settings for Battery {0}: Count {1} with Latest Entry on {2} for given time constraints.", batteryInDb.SerialNumberCode, publishedSettingsInfo.Count, latestPublishedBatterySettingsDate);
            }

            // AGENT BATTERY LOGS
            // Load data explicitly.
            var localAgentBatteryLogCollection = db.Entry(batteryInDb).Collection(x => x.AgentBatteryLogCollection)
                                                                      .Query()
                                                                      .AsNoTracking()
                                                                      .OrderByDescending(x => x.Timestamp);

            int localAgentBatteryLogCollectionCount = localAgentBatteryLogCollection.Count();

            DateTime? fromAgentBatteryLogDate = null;
            DateTime? toAgentBatteryLogDate = null;
            DateTime? latestPublishedAgentBatteryLogDate = null;
            PublishedAgentDataInformation publishedAgentBatteryLogsInfo = null;

            if (localAgentBatteryLogCollectionCount > 0)
            {
                fromAgentBatteryLogDate = localAgentBatteryLogCollection.Min(x => x.Timestamp);
                toAgentBatteryLogDate = localAgentBatteryLogCollection.Max(x => x.Timestamp);

                _logger.Debug("Local repository reported available Agent Battery Logs for Battery {0}: Count {1} between {2} and {3}.", batteryInDb.SerialNumberCode, localAgentBatteryLogCollectionCount, fromAgentBatteryLogDate, toAgentBatteryLogDate);

                publishedAgentBatteryLogsInfo = client.GetPublishedAgentBatteryLogsInformation(batteryInDb.SerialNumberCode.Value, fromAgentBatteryLogDate.Value.ToUniversalTime(), toAgentBatteryLogDate.Value.ToUniversalTime());
                latestPublishedAgentBatteryLogDate = publishedAgentBatteryLogsInfo.LatestEntryDate?.ToLocalTime();

                _logger.Debug("Cloud reported Agent Battery Logs for Battery {0}: Count {1} with Latest Entry on {2} for given time constraints.", batteryInDb.SerialNumberCode, publishedAgentBatteryLogsInfo.Count, latestPublishedAgentBatteryLogDate);
            }

            int settingsPage = 1;
            int logPage = 1;
            bool hasDataToPublish = false;

            // Get information and publish in pages.
            do
            {
                // Need to clear all navigation properties.
                tempBattery.ClearNavigationProperties();

                // BATTERY SETTINGS
                if (localBatterySettingsCollectionCount > 0)
                {
                    // If data count is less than available data in repository, we must be missing some.
                    if (publishedSettingsInfo.Count < localBatterySettingsCollectionCount)
                    {
                        List<BatterySettings> tempSettingsList = new List<BatterySettings>();

                        // Since publish data is also paged, exceeding max item count here is ok.
                        while (tempSettingsList.Count < DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                        {
                            var availableSettingsDatesUtc = localBatterySettingsCollection.Select(x => x.Timestamp)
                                                                                          .Skip((settingsPage++ - 1) * DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                          .Take(DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                          .ToList()
                                                                                          .Select(x => x.ToUniversalTime()) // Executes locally after ToList()
                                                                                          .ToList();

                            if (availableSettingsDatesUtc.Count() > 0)
                            {
                                var neededDataUtc = client.GetMissingBatterySettingsDates(batteryInDb.SerialNumberCode.Value, availableSettingsDatesUtc);

                                if (neededDataUtc != null && neededDataUtc.Count() > 0)
                                {
                                    var neededData = neededDataUtc.Select(x => x.ToLocalTime());
                                    tempSettingsList.AddRange(localBatterySettingsCollection.Where(x => neededData.Contains(x.Timestamp)).ToList());
                                }
                            }
                            else
                                break;
                        }

                        tempBattery.BatterySettingsCollection = tempSettingsList;

                        // Convert all dates to UTC.
                        foreach (var item in tempBattery.BatterySettingsCollection)
                        {
                            item.Timestamp = item.Timestamp.ToUniversalTime();
                        }

                        _logger.Debug("Missing Battery Settings for Battery {0} that need to be published: Count {1}.", tempBattery.SerialNumberCode, tempBattery.BatterySettingsCollection.Count);
                    }
                }

                // AGENT BATTERY LOGS
                if (localAgentBatteryLogCollectionCount > 0)
                {
                    // If data count is less than available data in repository, we must be missing some.
                    if (publishedAgentBatteryLogsInfo.Count < localAgentBatteryLogCollectionCount)
                    {
                        List<AgentBatteryLog> tempDataList = new List<AgentBatteryLog>();

                        // Since publish data is also paged, exceeding max item count here is ok.
                        while (tempDataList.Count < DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                        {
                            var availableDataDatesUtc = localAgentBatteryLogCollection.Select(x => x.Timestamp)
                                                                                      .Skip((logPage++ - 1) * DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                      .Take(DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                      .ToList()
                                                                                      .Select(x => x.ToUniversalTime()) // Executes locally after ToList()
                                                                                      .ToList();

                            if (availableDataDatesUtc.Count() > 0)
                            {
                                var neededDataUtc = client.GetMissingAgentBatteryLogDates(batteryInDb.SerialNumberCode.Value, availableDataDatesUtc);

                                if (neededDataUtc != null && neededDataUtc.Count() > 0)
                                {
                                    var neededData = neededDataUtc.Select(x => x.ToLocalTime());
                                    tempDataList.AddRange(localAgentBatteryLogCollection.Where(x => neededData.Contains(x.Timestamp)).ToList());
                                }
                            }
                            else
                                break;
                        }

                        tempBattery.AgentBatteryLogCollection = tempDataList;

                        // Convert all dates to UTC.
                        foreach (var item in tempBattery.AgentBatteryLogCollection)
                        {
                            item.Timestamp = item.Timestamp.ToUniversalTime();
                        }

                        _logger.Debug("Missing Agent Battery Logs for Battery {0} that need to be published: Count {1}.", tempBattery.SerialNumberCode, tempBattery.AgentBatteryLogCollection.Count);
                    }
                }

                if ((tempBattery.BatterySettingsCollection != null && tempBattery.BatterySettingsCollection.Count > 0) ||
                    (tempBattery.AgentBatteryLogCollection != null && tempBattery.AgentBatteryLogCollection.Count > 0))
                {
                    hasDataToPublish = true;

                    totalSettingsCount += (tempBattery.BatterySettingsCollection == null ? 0 : tempBattery.BatterySettingsCollection.Count);
                    totalLogCount += (tempBattery.AgentBatteryLogCollection == null ? 0 : tempBattery.AgentBatteryLogCollection.Count);

                    PublishBatteryData(tempBattery, client);
                }
                else
                {
                    hasDataToPublish = false;
                }
            } while (hasDataToPublish);

            _logger.Debug($"Publishing missing Agent Battery data in Cloud for Battery {batteryInDb.SerialNumberCode} complete. Published Battery Settings - {totalSettingsCount}, Agent Battery Logs - {totalLogCount}.");
        }

        private void PublishMissingInternalBatteryData(Battery batteryInDb, DeviceDataPublishServiceClient client, GeniViewDataRepository db)
        {
            _logger.Debug($"Publishing missing Internal Battery data in Cloud for Battery {batteryInDb.SerialNumberCode}.");

            // Need to clear all navigation properties.
            var tempBattery = batteryInDb.DeepCopy();
            tempBattery.ClearNavigationProperties();

            // Total published data counters.
            int totalLogCount = 0;

            // INTERNAL BATTERY LOGS
            // Load data explicitly.
            var localInternalBatteryLogCollection = db.Entry(batteryInDb).Collection(x => x.InternalBatteryLogCollection)
                                                                         .Query()
                                                                         .AsNoTracking()
                                                                         .OrderByDescending(x => x.LogIndex);

            int localInternalBatteryLogCollectionCount = localInternalBatteryLogCollection.Count();

            long fromLogIndex = 0;
            long toLogIndex = 0;
            PublishedInternalLogsInformation publishedInternalBatteryLogsInfo = null;

            if (localInternalBatteryLogCollectionCount > 0)
            {
                fromLogIndex = localInternalBatteryLogCollection.Min(x => x.LogIndex);
                toLogIndex = localInternalBatteryLogCollection.Max(x => x.LogIndex);

                _logger.Debug("Local repository reported available Internal Battery Logs for Battery {0}: Count {1} between Index {2} and {3}.", batteryInDb.SerialNumberCode, localInternalBatteryLogCollectionCount, fromLogIndex, toLogIndex);

                publishedInternalBatteryLogsInfo = client.GetPublishedInternalBatteryLogsInformation(batteryInDb.SerialNumberCode.Value, fromLogIndex, toLogIndex);

                _logger.Debug("Cloud reported Internal Battery Logs for Battery {0}: Count {1} with Latest Entry Index {2} for given index constraints.", batteryInDb.SerialNumberCode, publishedInternalBatteryLogsInfo.Count, publishedInternalBatteryLogsInfo.LatestEntryIndex);
            }

            int logsPage = 1;
            bool hasDataToPublish = false;

            // Get information and publish in pages.
            do
            {
                // Need to clear all navigation properties.
                tempBattery.ClearNavigationProperties();

                // INTERNAL BATTERY LOGS
                if (localInternalBatteryLogCollectionCount > 0)
                {
                    // If data count is less than available data in repository, we must be missing some.
                    if (publishedInternalBatteryLogsInfo.Count < localInternalBatteryLogCollectionCount)
                    {
                        List<InternalBatteryLog> tempLogsList = new List<InternalBatteryLog>();

                        // Since publish data is also paged, exceeding max item count here is ok.
                        while (tempLogsList.Count < DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                        {
                            var availableUniqueLogIndices = localInternalBatteryLogCollection.Select(x => x.UniqueLogIndex)
                                                                                             .Skip((logsPage++ - 1) * DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                             .Take(DEVICE_DATA_PUBLISH_MISSING_ITEM_MAX_QUERY_COUNT)
                                                                                             .ToList();
                            if (availableUniqueLogIndices.Count() > 0)
                            {
                                var neededData = client.GetMissingInternalBatteryLogUniqueIndices(batteryInDb.SerialNumberCode.Value, availableUniqueLogIndices);

                                if (neededData != null && neededData.Count() > 0)
                                {
                                    tempLogsList.AddRange(localInternalBatteryLogCollection.Where(x => neededData.Contains(x.UniqueLogIndex)).ToList());
                                }
                            }
                            else
                                break;
                        }

                        tempBattery.InternalBatteryLogCollection = tempLogsList;

                        // Convert all dates to UTC.
                        foreach (var item in tempBattery.InternalBatteryLogCollection)
                        {
                            item.Timestamp = item.Timestamp.ToUniversalTime();
                        }

                        _logger.Debug("Missing Internal Battery Logs for Battery {0} that need to be published: Count {1}.", tempBattery.SerialNumberCode, tempBattery.InternalBatteryLogCollection.Count);
                    }
                }

                if (tempBattery.InternalBatteryLogCollection != null && tempBattery.InternalBatteryLogCollection.Count > 0)
                {
                    hasDataToPublish = true;

                    totalLogCount += (tempBattery.InternalBatteryLogCollection == null ? 0 : tempBattery.InternalBatteryLogCollection.Count);

                    hasDataToPublish = true;
                    PublishBatteryData(tempBattery, client);
                }
                else
                {
                    hasDataToPublish = false;
                }
            } while (hasDataToPublish);

            _logger.Debug($"Publishing missing Internal Battery data in Cloud for Battery {batteryInDb.SerialNumberCode} complete. Published Internal Battery Logs - {totalLogCount}.");
        }

        private void PublishBatteryData(Battery battery, DeviceDataPublishServiceClient client)
        {
            if (battery == null)
                return;

            _logger.Debug("Publishing information to Cloud for Battery {0}.", battery.SerialNumberCode);

            var agent = AgentBuilder.Build();

            var tempBattery = battery.DeepCopy();

            int page = 1;

            bool hasDataToPublish = false;

            do
            {
                // Set this to true if any data type has something to publish.
                hasDataToPublish = false;

                // Need to clear all navigation properties.
                tempBattery.ClearNavigationProperties();

                // BATTERY SETTINGS
                if (battery.BatterySettingsCollection != null && battery.BatterySettingsCollection.Count > 0)
                {
                    tempBattery.BatterySettingsCollection = battery.BatterySettingsCollection.Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                             .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                             .ToList();

                    if (tempBattery.BatterySettingsCollection.Count > 0)
                    {
                        hasDataToPublish = true;

                        // Clear navigation properties.
                        foreach (var item in tempBattery.BatterySettingsCollection)
                        {
                            item.ClearNavigationProperties();
                        }
                    }
                }

                // AGENT BATTERY LOGS
                if (battery.AgentBatteryLogCollection != null && battery.AgentBatteryLogCollection.Count > 0)
                {
                    tempBattery.AgentBatteryLogCollection = battery.AgentBatteryLogCollection.Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                             .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                             .ToList();

                    if (tempBattery.AgentBatteryLogCollection.Count > 0)
                    {
                        hasDataToPublish = true;

                        // Clear navigation properties.
                        foreach (var item in tempBattery.AgentBatteryLogCollection)
                        {
                            item.ClearNavigationProperties();
                        }
                    }
                }

                // INTERNAL BATTERY LOGS
                if (battery.InternalBatteryLogCollection != null && battery.InternalBatteryLogCollection.Count > 0)
                {
                    tempBattery.InternalBatteryLogCollection = battery.InternalBatteryLogCollection.Skip((page - 1) * DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                                   .Take(DEVICE_DATA_PUBLISH_PER_ITEM_MAX_COUNT)
                                                                                                   .ToList();

                    if (tempBattery.InternalBatteryLogCollection.Count > 0)
                    {
                        hasDataToPublish = true;

                        // Clear navigation properties.
                        foreach (var item in tempBattery.InternalBatteryLogCollection)
                        {
                            item.ClearNavigationProperties();
                        }
                    }
                }

                // Next page.
                page++;

                if (hasDataToPublish)
                    client.PublishBatteryData(tempBattery, agent);

            } while (hasDataToPublish);

            _logger.Debug("Publishing information to Cloud for Battery {0} completed.", battery.SerialNumberCode);
        }
    }
}
