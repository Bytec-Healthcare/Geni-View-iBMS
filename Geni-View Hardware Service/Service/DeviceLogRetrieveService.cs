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
        private readonly object _retrieveLock = new object();
        private bool _catchingUp;

        private DeviceLogRetrieveService() { }

        /// <summary>
        /// Downloads onboard dock logs before a date-range export. Newest logs are read
        /// first and reading stops once the selected start date has been passed.
        /// </summary>
        public void RetrieveForExport(string serialNumber, DateTime? oldestInclusive, int maxLogs)
        {
            lock (_retrieveLock)
            {
                RetrieveDeviceLogs(CancellationToken.None, serialNumber, oldestInclusive, maxLogs, true);
            }
        }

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
                    lock (_retrieveLock)
                    {
                        RetrieveDeviceLogs(cancellationToken, null, null, 0, false);
                    }

                    TimeSpan wait = _catchingUp
                        ? TimeSpan.FromSeconds(20)
                        : TimeSpan.FromMinutes(AgentSettingsManager.GetSettings().InternalDeviceLogRetrievalIntervalMinutes);
                    await Task.Delay(wait, cancellationToken);

                    // Check for cancellation.
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            catch (Exception)
            { }
        }

        private void RetrieveDeviceLogs(CancellationToken cancellationToken, string onlySerialNumber, DateTime? oldestInclusive, int maxLogs, bool throwOnFailure)
        {
            if (throwOnFailure || AgentSettingsManager.GetSettings().InternalDeviceLogRetrievalEnabled)
            {
                try
                {
                    _logger.Info("Retrieving Device internal logs has started.");
                    _catchingUp = false;

                    // Check if already canceled.
                    cancellationToken.ThrowIfCancellationRequested();

                    DeviceDataRepository repo = new DeviceDataRepository();

                    using (GeniViewDataRepository db = new GeniViewDataRepository())
                    {
                        // For performance, use explicit loading.

                        foreach (var usbDevice in DeviceManager.Instance.GetDevices())
                        {
                            // Check for cancellation.
                            cancellationToken.ThrowIfCancellationRequested();

                            DeviceInfo deviceInfo = usbDevice.Commands.GetDeviceInfo();
                            if (onlySerialNumber != null && deviceInfo.SerialNumber != onlySerialNumber)
                                continue;

                            Device originalDevice = db.Devices.FirstOrDefault(d => d.SerialNumber == deviceInfo.SerialNumber);
                            if (originalDevice == null && !string.IsNullOrWhiteSpace(deviceInfo.SerialNumber))
                            {
                                originalDevice = new Device
                                {
                                    SerialNumber = deviceInfo.SerialNumber,
                                    FirmwareVersion = deviceInfo.FirmwareVersion
                                };
                                db.Devices.Add(originalDevice);
                                db.SaveChanges();
                            }

                            if (originalDevice != null)
                            {
                                usbDevice.Commands.SuspendUnreadLogPolling = true;
                                try
                                {
                                LogInfo dli;
                                try
                                {
                                    dli = usbDevice.Commands.GetDeviceLogIndices();
                                }
                                catch (DeviceException)
                                {
                                    _logger.Info("Log index command was not accepted. Reading the newest onboard log instead.");
                                    InternalDeviceLog latestLog = usbDevice.Commands.GetUnreadDeviceLog(true);
                                    if (latestLog == null)
                                        throw new DeviceException("The dock did not return an onboard log.");
                                    _logger.Info("Newest onboard log index is {0}, recorded at {1}.", latestLog.LogIndex, latestLog.Timestamp);

                                    dli = new LogInfo
                                    {
                                        StartIndex = 0,
                                        EndIndex = latestLog.LogIndex
                                    };
                                    repo.AddInternalDeviceLog(deviceInfo.SerialNumber, latestLog);
                                }

                                if (dli.LogCount > 0)
                                {
                                    // A full memory scan talks to the dock for every index and blocks live updates.
                                    const int readsPerCycle = 25;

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
                                    int savedLogs = 0;

                                    // If there are new logs...
                                    if (dli.EndIndex >= newLogsStartIndex)
                                    {
                                        // Retrieve from newest to oldest.
                                        _logger.Debug($"Retrieving Device internal logs from {dli.EndIndex} to {newLogsStartIndex}.");

                                        // Note: Log retrieval with internal pointers vs. by explicit index did not have significant performance
                                        //       difference. Considering the benefits of having the latest logs first, we changed to retrieval from newest to oldest.
                                        int consecutiveReadFailures = 0;
                                        int cycleLimit = maxLogs > 0 ? maxLogs : readsPerCycle;
                                        for (long i = dli.EndIndex; i >= newLogsStartIndex; i--)
                                        {
                                            // Check for cancellation.
                                            cancellationToken.ThrowIfCancellationRequested();

                                            InternalDeviceLog deviceLog;
                                            try
                                            {
                                                deviceLog = usbDevice.Commands.GetDeviceLog(i);
                                            }
                                            catch (Exception ex)
                                            {
                                                consecutiveReadFailures++;
                                                _logger.Warn(ex, "Skipping device log index {0}.", i);
                                                if (consecutiveReadFailures >= 5)
                                                    throw;
                                                continue;
                                            }

                                            consecutiveReadFailures = 0;
                                            if (deviceLog == null)
                                                continue;

                                            repo.AddInternalDeviceLog(deviceInfo.SerialNumber, deviceLog);
                                            savedLogs++;

                                            if (oldestInclusive.HasValue && deviceLog.Timestamp < oldestInclusive.Value)
                                                break;

                                            if (savedLogs >= cycleLimit)
                                                break;
                                        }
                                    }

                                    // New logs are saved from the newest index down. Older onboard
                                    // history still has to be copied, including when the dock added
                                    // a new log during this cycle. A date-range export stops at the
                                    // selected start date and does not walk the rest of the memory.
                                    long gapStart = savedLogs > 0
                                        ? newLogsStartIndex - 1
                                        : (endIndexInDb ?? dli.EndIndex);
                                    if (oldestInclusive.HasValue == false && maxLogs <= 0 && gapStart >= dli.StartIndex && dli.LogCount > logsInDbQuery.Count())
                                    {
                                        _logger.Warn("Missing Device internal logs in repository, trying to retrieve individually by Index.");

                                        List<long> logsInDbIndexes = new List<long>();
                                        const int maxIndexes = 1000;
                                        int dataPage = 1;
                                        int gapReads = 0;

                                        for (long i = gapStart; i >= dli.StartIndex && gapReads < readsPerCycle; i--)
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
                                                gapReads++;
                                                if (deviceLog != null)
                                                    repo.AddInternalDeviceLog(deviceInfo.SerialNumber, deviceLog);
                                            }
                                        }
                                    }

                                    if (logsInDbQuery.Count() + savedLogs < dli.LogCount)
                                        _catchingUp = true;

                                    endIndexInDb = logsInDbQuery.Count() > 0 ? logsInDbQuery.OrderByDescending(x => x.LogIndex).First().LogIndex : (long?)null;
                                    // Last() does not work in EF SQL (there is TOP query, but no BOTTOM). So we solve by reordering and selecting First().
                                    startIndexInDb = logsInDbQuery.Count() > 0 ? logsInDbQuery.OrderBy(x => x.LogIndex).First().LogIndex : (long?)null;
                                    _logger.Debug($"Processing Device internal logs for Device {deviceInfo.SerialNumber} has completed.");
                                    _logger.Debug($"Available logs in Repository after processing: Start Index {startIndexInDb}, End Index {endIndexInDb}, Count {logsInDbQuery.Count()}.");
                                }
                                }
                                finally
                                {
                                    usbDevice.Commands.SuspendUnreadLogPolling = false;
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
                    if (throwOnFailure)
                        throw;
                }
            }
        }
    }
}
