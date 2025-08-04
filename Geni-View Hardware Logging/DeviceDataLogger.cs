using GeniView.Hardware.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GeniView.Hardware.Logging
{
    public class DeviceDataLogger
    {
        private DeviceManager _deviceManager;

        public DeviceDataLogger(DeviceManager manager)
        {
            _deviceManager = manager;

            GeniViewDataRepository db = new GeniViewDataRepository();
            var d = db.Devices.ToList();
        }

        public void Log(Device device)
        {
            using (GeniViewDataRepository db = new GeniViewDataRepository())
            {
                Device entry = db.Devices.FirstOrDefault(d => d.DeviceParameters.Version.SerialNumber == device.DeviceParameters.Version.SerialNumber);

                if(entry != null)
                {
                    
                }

                // TODO: Add proper existence checking including subclasses.
                db.Devices.Add(device);
                db.SaveChanges();
            }
        }
    }
}
