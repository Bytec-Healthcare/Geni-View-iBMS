using GeniView.Data.Hardware;
using NLog;
using System;
using System.Device.Location;
using System.Threading;
using System.Threading.Tasks;

namespace GeniView.Hardware.Service
{
    /// <summary>
    /// Retrieves current location of the PC.
    /// Implemented as thread-safe singleton. Source: https://msdn.microsoft.com/en-us/library/ff650316.aspx.
    /// </summary>
    internal sealed class DeviceLocationService : ContinuousTask
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private static volatile DeviceLocationService instance;
        private static object syncRoot = new Object();

        private GeoCoordinateWatcher _watcher;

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
            try
            {
                // Check if already canceled.
                cancellationToken.ThrowIfCancellationRequested();

                _watcher = new GeoCoordinateWatcher();
                _watcher.PositionChanged += _watcher_PositionChanged;
                bool started = _watcher.TryStart(true, TimeSpan.FromSeconds(2));

                if (!started)
                {
                    _logger.Error($"Device Location Service failed to start.");
                    return;
                }

                while (true)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        _watcher.Stop();
                        _watcher.PositionChanged -= _watcher_PositionChanged;
                        _watcher.Dispose();
                        _watcher = null;
                        Location = new DeviceLocation { IsUnknown = true };
                        break;
                    }

                    // Using cancellation token for Task.Delay will throw exception when task cancelled,
                    // which will cause the below actions not to be executed, so avoid token for delay since it's short delay.
                    await Task.Delay(TimeSpan.FromSeconds(1));
                }
            }
            catch (Exception)
            {
            }
        }

        public DeviceLocation Location { get; private set; } = new DeviceLocation() { IsUnknown = true };

        private void _watcher_PositionChanged(object sender, GeoPositionChangedEventArgs<GeoCoordinate> e)
        {
            // Filter out events with same info.
            if (Location.IsUnknown == e.Position.Location.IsUnknown &&
                Location.Longitude == e.Position.Location.Longitude &&
                Location.Lattitude == e.Position.Location.Latitude)
                return;

            _logger.Info($"Device location changed {e.Position.Location}.");

            Location.IsUnknown = e.Position.Location.IsUnknown;
            Location.Longitude = e.Position.Location.Longitude;
            Location.Lattitude = e.Position.Location.Latitude;
        }
    }
}
