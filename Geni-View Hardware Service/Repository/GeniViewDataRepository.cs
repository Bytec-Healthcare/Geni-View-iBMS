using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using Microsoft.EntityFrameworkCore;
using System;
using System.IO;

namespace GeniView.Hardware.Service.Repository
{
    public static class GeniViewDataPaths
    {
        public static string DataDirectory { get; set; }
    }

    class GeniViewDataRepository : DbContext
    {
        public GeniViewDataRepository()
        {
            DatabaseFullPath = GetDatabasePath();
            Database.EnsureCreated();
        }

        internal string DatabaseFullPath { get; private set; }

        public virtual DbSet<Device> Devices { get; set; }

        public virtual DbSet<AgentDeviceLog> AgentDeviceLogs { get; set; }

        public virtual DbSet<InternalDeviceLog> InternalDeviceLogs { get; set; }

        public virtual DbSet<Battery> Batteries { get; set; }

        public virtual DbSet<AgentBatteryLog> AgentBatteryLogs { get; set; }

        public virtual DbSet<InternalBatteryLog> InternalBatteryLogs { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlite($"Data Source={GetDatabasePath()}");
        }

        private static string GetDatabasePath()
        {
            string dataDirectoryPath = GeniViewDataPaths.DataDirectory;
            if (string.IsNullOrWhiteSpace(dataDirectoryPath))
            {
                dataDirectoryPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Bytec",
                    "Geni-View Service");
            }

            Directory.CreateDirectory(dataDirectoryPath);
            return Path.Combine(dataDirectoryPath, "GeniViewDataRepository.db");
        }
    }
}
