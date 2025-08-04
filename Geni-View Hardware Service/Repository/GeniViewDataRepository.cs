using GeniView.Data.Hardware;
using System;
using System.Data.Entity;
using System.IO;

namespace GeniView.Hardware.Service.Repository
{
    class GeniViewDataRepository : DbContext
    {
        public GeniViewDataRepository() : base("GeniViewDataRepository")
        {
            string dataDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + @"\Bytec\Geni-View Agent");

            if(!Directory.Exists(dataDirectoryPath))
            {
                try
                {
                    Directory.CreateDirectory(dataDirectoryPath);
                }
                catch (Exception)
                {

                    throw;
                }
            }

            // To set data directory dynamically, i.e. without hardcoding in config file. Use connectionString="|DataDirectory|\GeniViewDataRepository.sdf".
            AppDomain.CurrentDomain.SetData("DataDirectory", dataDirectoryPath);
            DatabaseFullPath = Path.Combine(dataDirectoryPath, "GeniViewDataRepository.sdf");
        }

        internal string DatabaseFullPath { get; private set; }

        public virtual DbSet<Device> Devices { get; set; }

        public virtual DbSet<AgentDeviceLog> AgentDeviceLogs { get; set; }

        public virtual DbSet<InternalDeviceLog> InternalDeviceLogs { get; set; }

        public virtual DbSet<Battery> Batteries { get; set; }

        public virtual DbSet<AgentBatteryLog> AgentBatteryLogs { get; set; }

        public virtual DbSet<InternalBatteryLog> InternalBatteryLogs { get; set; }
    }
}
