using GeniView.Data.Hardware;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GeniView.Hardware.Service
{
    /// <summary>
    /// Records the PC location for device logs.
    /// Windows.Devices.Geolocation is not wired yet, so the location stays unknown.
    /// </summary>
    internal sealed class DeviceLocationService : ContinuousTask
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private static volatile DeviceLocationService instance;
        private static object syncRoot = new Object();

        private DeviceLocationService()
        {
        }

        public static DeviceLocationService Instance
        {
            get
            {
                if (instance == null)
                {
                    lock (syncRoot)
                    {
                        if (instance == null)
                        {
                            instance = new DeviceLocationService();
                            instance.StatusChanged += Instance_StatusChanged;
                        }
                    }
                }

                return instance;
            }
        }

        private static void Instance_StatusChanged(object sender, TaskStatus e)
        {
            _logger.Info($"Device Location Service {e}.");
        }

        protected override async Task ExecuteTaskAsync(CancellationToken cancellationToken)
        {
            Location = new DeviceLocation { IsUnknown = true };

            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                Location = new DeviceLocation { IsUnknown = true };
            }
        }

        public DeviceLocation Location { get; private set; } = new DeviceLocation() { IsUnknown = true };
    }
}
