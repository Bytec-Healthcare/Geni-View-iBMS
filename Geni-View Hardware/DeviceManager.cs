using GeniView.Data.Hardware;
using HidSharp;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace GeniView.Hardware
{
    /// <summary>
    /// Main class to control all devices. Implemented as singleton, use Instance to get the only instance.
    /// Appears to be the preferred way over static classes. https://msdn.microsoft.com/en-us/library/ff650316.aspx.
    /// </summary>
    public sealed class DeviceManager
    {
        private static volatile DeviceManager _instance;
        private static object _syncRoot = new Object();

        private static Logger _logger = LogManager.GetCurrentClassLogger();

        internal const int VID = 0x9444;
        internal const int DOCK_PID = 0x0101;
        internal const int CHARGER_PID = 0x0111;

        private SynchronizedCollection<UsbDevice> _currentDevices;
        private DeviceList _deviceListProvider;

        public event EventHandler<DeviceChangedEventArgs<UsbDevice>> DeviceChanged;

        private DeviceManager()
        {
            _currentDevices = new SynchronizedCollection<UsbDevice>(_syncRoot);
            _deviceListProvider = DeviceList.Local;

            // Create the initial list.
            EnumerateDevices();

            // Start monitoring the devices.
            StartMonitoringDevices();
        }

        public static DeviceManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_syncRoot)
                    {
                        if (_instance == null)
                            _instance = new DeviceManager();
                    }
                }

                return _instance;
            }
        }

        public IEnumerable<UsbDevice> GetDevices()
        {
            return _currentDevices.AsEnumerable();
        }

        private void EnumerateDevices()
        {
            var enumeratedDevices = from d in _deviceListProvider.GetHidDevices()
                                    where d.VendorID == VID && (d.ProductID == DOCK_PID || d.ProductID == CHARGER_PID)
                                    select d;

            // Check for detached devices and remove them from list.
            for (int i = _currentDevices.Count - 1; i >= 0; i--)
            {
                bool isAttached = enumeratedDevices.Any(x => x.DevicePath == _currentDevices[i].DevicePath);

                if (isAttached == false)
                {
                    var detachedDevice = _currentDevices[i];
                    _currentDevices.RemoveAt(i);

                    OnDeviceChanged(new DeviceChangedEventArgs<UsbDevice>(detachedDevice, DeviceChangedEventTypes.Detached, GetDevices()));
                }
            }

            // Check for new devices and add them to the list.
            foreach (var device in enumeratedDevices)
            {
                if (_currentDevices.Any(x => x.DevicePath == device.DevicePath) == false)
                {
                    var newDevice = new UsbDevice(device);
                    _currentDevices.Add(newDevice);
                    OnDeviceChanged(new DeviceChangedEventArgs<UsbDevice>(newDevice, DeviceChangedEventTypes.Attached, GetDevices()));
                }
            }
        }

        private void StartMonitoringDevices()
        {
            Task.Run(() =>
            {
                while (true)
                {
                    EnumerateDevices();

                    System.Threading.Thread.Sleep(1000);
                }
            });
        }

        private void OnDeviceChanged(DeviceChangedEventArgs<UsbDevice> e)
        {
            _logger.Info("Device event: {0}, device type: {1}, device path: {2}.", e.EventType, e.ChangedDevice.DeviceType, e.ChangedDevice.DevicePath);

            DeviceChanged?.Invoke(this, e);
        }
    }
}
