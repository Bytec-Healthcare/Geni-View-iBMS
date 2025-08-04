using GeniView.Data.Hardware;
using GeniView.Hardware.Service.Agent;
using GeniView.Hardware.Service.Repository;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GeniView.Hardware.Service
{
    /// <summary>
    /// Periodically retrieves internal device logs.
    /// Implemented as a thread-safe singleton. Source: https://msdn.microsoft.com/en-us/library/ff650316.aspx.
    /// </summary>
    internal sealed class DeviceLogRetrieveService : ContinuousTask
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private static volatile DeviceLogRetrieveService instance;
        private static object syncRoot = new Object();

        private DeviceLogRetrieveService() { }

        public static DeviceLogRetrieveService Instance
        {
            get
            {
                if (instance == null)
                {
                    lock (syncRoot)
                    {
                        if (instance == null)
                        {
                            instance = new DeviceLogRetrieveService();
                            instance.StatusChanged += Instance_StatusChanged;
                        }
                    }
                }

                return instance;
            }
        }

        private static void Instance_StatusChanged(object sender, TaskStatus e)
        {
            _logger.Info($"Device Log Retrieve Service {e}.");
        }

        protected override async Task ExecuteTaskAsync(CancellationToken cancellationToken)
        {
            try
            {
                // Check if already canceled.
                cancellationToken.ThrowIfCancellationRequested();

                while (true)
                {
                    RetrieveDeviceLogs(cancellationToken);

                    await Task.Delay(TimeSpan.FromMinutes(AgentSettingsManager.GetSettings().InternalDeviceLogRetrievalIntervalMinutes), cancellationToken);

                    // Check for cancellation.
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            catch (Exception)
            { }
        }

        private void RetrieveDeviceLogs(CancellationToken cancellationToken)
        {
            if (AgentSettingsManager.GetSettings().InternalDeviceLogRetrievalEnabled)
            {
                try
                {
                    _logger.Info("Retrieving Device internal logs has started.");

                    // Check if already canceled.
                    cancellationToken.ThrowIfCancellationRequested();

                    DeviceDataRepository repo = new DeviceDataRepository();

                    using (GeniViewDataRepository db = new GeniViewDataRepository())
                    {
                        // For performance, use explicit loading.
                        db.Configuration.LazyLoadingEnabled = false;

                        foreach (var usbDevice in DeviceManager.Instance.GetDevices())
                        {
                            // Check for cancellation.
                            cancellationToken.ThrowIfCancellationRequested();

                            DeviceInfo deviceInfo = usbDevice.Commands.GetDeviceInfo();
                            Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == deviceInfo.SerialNumber);

                            if (originalDevice != null)
                            {
                                // Get currently available logs in device memory.
                                LogInfo dli = usbDevice.Commands.GetDeviceLogIndices();

                                if (dli.LogCount > 0)
                                {
                                    _logger.Debug($"Processing Device internal logs for Device {deviceInfo.SerialNumber}.");

                                    _logger.Debug($"Available logs on Device: Start Index {dli.StartIndex}, End Index {dli.EndIndex}, Count {dli.LogCount}.");

                                    var logsInDbQuery = db.Entry(originalDevice).Collection(x => x.InternalDeviceLogCollection)
                                                                                .Query()
                                                                                .Where(x => x.LogIndex >= dli.StartIndex && x.LogIndex <= dli.EndIndex);

                                    long? endIndexInDb = logsInDbQuery.Count() > 0 ? logsInDbQuery.OrderByDescending(x => x.LogIndex).First().LogIndex : (long?)null;
                                    // Last() does not work in EF SQL (there is TOP query, but no BOTTOM). So we solve by reordering and selecting First().
                                    long? startIndexInDb = logsInDbQuery.Count() > 0 ? logsInDbQuery.OrderBy(x => x.LogIndex).First().LogIndex : (long?)null;
                                    _logger.Debug($"Available logs in Repository: Start Index {startIndexInDb.HasValue}, End Index {endIndexInDb}, Count {logsInDbQuery.Count()}.");

                                    // New log indexes are between dli.EndIndex ~ endIndexInDb + 1, or dli.EndIndex ~ dli.StartIndex if no data in DB.
                                    long newLogsStartIndex = endIndexInDb.HasValue ? endIndexInDb.Value + 1 : dli.StartIndex;

                                    // If there are new logs...
                                    if (dli.EndIndex >= newLogsStartIndex)
                                    {
                                        // Retrieve from newest to oldest.
                                        _logger.Debug($"Retrieving Device internal logs from {dli.EndIndex} to {newLogsStartIndex}.");

                                        // Note: Log retrieval with internal pointers vs. by explicit index did not have significant performance
                                        //       difference. Considering the benefits of having the latest logs first, we changed to retrieval from newest to oldest.
                                        for (long i = dli.EndIndex; i >= newLogsStartIndex; i--)
                                        {
                                            // Check for cancellation.
                                            cancellationToken.ThrowIfCancellationRequested();

                                            var deviceLog = usbDevice.Commands.GetDeviceLog(i);
                                            if (deviceLog != null)
                                                repo.AddInternalDeviceLog(deviceInfo.SerialNumber, deviceLog);
                                        }
                                    }

                                    // If, after above ops, data count still less than available logs in device memory, we must be missing some.
                                    if (dli.LogCount > logsInDbQuery.Count())
                                    {
                                        _logger.Warn("Missing Device internal logs in repository, trying to retrieve individually by Index.");

                                        List<long> logsInDbIndexes = new List<long>();
                                        const int maxIndexes = 1000;
                                        int dataPage = 1;

                                        for (long i = dli.EndIndex; i >= dli.StartIndex; i--)
                                        {
                                            // Check for cancellation.
                                            cancellationToken.ThrowIfCancellationRequested();

                                            // Obtain a paged list of indexes in DB to compare against what the Dock has.
                                            if (logsInDbIndexes.Count == 0 || logsInDbIndexes.Last() > i)
                                            {
                                                // Update the list until either the end of data in DB is reached, or currently processed index (i) 
                                                // is within range of paged indexes being checked.
                                                do
                                                {
                                                    // Check for cancellation.
                                                    cancellationToken.ThrowIfCancellationRequested();

                                                    logsInDbIndexes = logsInDbQuery.OrderByDescending(x => x.LogIndex)
                                                                                   .Skip((dataPage++ - 1) * maxIndexes)
                                                                                   .Take(maxIndexes)
                                                                                   .Select(x => x.LogIndex)
                                                                                   .ToList();
                                                } while (logsInDbIndexes.Count != 0 && logsInDbIndexes.Last() > i);
                                            }

                                            // If logsInDbIndexes count is 0 here, it means all DB indexes have been checked,
                                            // and what remains should all be added to DB.
                                            if (logsInDbIndexes.Count == 0 || !logsInDbIndexes.Contains(i))
                                            {
                                                // TODO: Implement logic for permanently lost logs to prevent keep trying.

                                                var deviceLog = usbDevice.Commands.GetDeviceLog(i);
                                                if (deviceLog != null)
                                                    repo.AddInternalDeviceLog(deviceInfo.SerialNumber, deviceLog);
                                            }
                                        }
                                    }

                                    endIndexInDb = logsInDbQuery.Count() > 0 ? logsInDbQuery.OrderByDescending(x => x.LogIndex).First().LogIndex : (long?)null;
                                    // Last() does not work in EF SQL (there is TOP query, but no BOTTOM). So we solve by reordering and selecting First().
                                    startIndexInDb = logsInDbQuery.Count() > 0 ? logsInDbQuery.OrderBy(x => x.LogIndex).First().LogIndex : (long?)null;
                                    _logger.Debug($"Processing Device internal logs for Device {deviceInfo.SerialNumber} has completed.");
                                    _logger.Debug($"Available logs in Repository after processing: Start Index {startIndexInDb}, End Index {endIndexInDb}, Count {logsInDbQuery.Count()}.");
                                }
                            }
                        }
                    }

                    _logger.Info("Retrieving Device internal logs has completed.");
                }
                catch (Exception ex)
                {
                    string message = "Retrieving Device internal logs failed.";
                    _logger.Error(ex, message);
                }
            }
        }
    }
}
