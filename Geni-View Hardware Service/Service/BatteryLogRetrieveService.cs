using GeniView.Hardware.Service.Repository;
using NLog;
using System;
using System.Linq;
using System.Threading;

namespace GeniView.Hardware.Service
{
    internal class BatteryLogRetrieveService
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private CancellationTokenSource _cancelToken;

        public bool IsRunning { get; private set; }

        public void StartRetrieveBatteryLogs(int bay, long fromIndex, long toIndex, int maxLogs)
        {
            // TODO: This is not used at the moment because dock firmware crashes if used. Consider improving this (db caching, etc.) when FW fixed and this feature is needed.

            if (IsRunning)
                return;

            _cancelToken = new CancellationTokenSource();

            try
            {
                _logger.Info("Retrieving Battery internal logs has started.");

                if (fromIndex < toIndex)
                    throw new InvalidOperationException("Logs are retrieved from new to old. \"From\" index should be higher than \"To\" index.");

                // Use the first connected device.
                var usbDevice = DeviceManager.Instance.GetDevices().FirstOrDefault();

                if (usbDevice == null)
                    throw new InvalidOperationException("No device detected. Connect a device and try again.");

                DeviceDataRepository repo = new DeviceDataRepository();

                int logCount = 0;

                // Note: Log retrieval with internal pointers vs. by explicit index did not have significant performance
                //       difference. Considering the benefits of having the latest logs first, we changed to retrieval from newest to oldest.
                for (long i = fromIndex; i >= toIndex; i--)
                {
                    // Check if task canceled.
                    _cancelToken.Token.ThrowIfCancellationRequested();

                    var batteryLog = usbDevice.Commands.GetBatteryLog(bay, i);
                    if (batteryLog != null)
                        repo.AddInternalBatteryLog(batteryLog);

                    if (++logCount >= maxLogs)
                        break;
                }

                _logger.Info("Retrieving Battery internal logs has completed.");
            }
            catch (Exception ex)
            {
                string message = "Retrieving Battery internal logs failed.";
                _logger.Error(ex, message);

                throw ex;
            }
            finally
            {
                IsRunning = false;
            }
        }

        public void EndRetrieveBatteryLogs()
        {
            if (IsRunning)
                _cancelToken.Cancel();
        }
    }
}
