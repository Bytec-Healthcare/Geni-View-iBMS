using System;

namespace GeniView.Hardware.Service.Repository
{
    public class DeviceDataRepositoryStats
    {
        public int LoggedDeviceCount { get; set; }

        public int LoggedBatteryCount { get; set; }

        public int TotalAgentDeviceLogsCount { get; set; }

        public int? TotalAgentDeviceLogsInCloudCount { get; set; }

        public int TotalInternalDeviceLogsCount { get; set; }

        public long? TotalInternalDeviceLogsOnDeviceCount { get; set; }

        public int? TotalInternalDeviceLogsInCloudCount { get; set; }

        public int TotalAgentBatteryLogsCount { get; set; }

        public int? TotalAgentBatteryLogsInCloudCount { get; set; }

        public int TotalInternalBatteryLogsCount { get; set; }

        public long? TotalInternalBatteryLogsOnBatteryCount { get; set; }

        public int? TotalInternalBatteryLogsInCloudCount { get; set; }

        public DateTime? OldestAgentDeviceLogDate { get; set; }

        public DateTime? NewestAgentDeviceLogDate { get; set; }

        public DateTime? OldestInternalDeviceLogDate { get; set; }

        public DateTime? NewestInternalDeviceLogDate { get; set; }

        public DateTime? OldestAgentBatteryLogDate { get; set; }

        public DateTime? NewestAgentBatteryLogDate { get; set; }

        public DateTime? OldestInternalBatteryLogDate { get; set; }

        public DateTime? NewestInternalBatteryLogDate { get; set; }

        public bool AgentDeviceDataLoggingEnabled { get; set; }

        public uint AgentDeviceDataLoggingIntervalSeconds { get; set; }

        public bool InternalDeviceLogRetrievalEnabled { get; set; }

        public uint InternalDeviceLogRetrievalIntervalMinutes { get; set; }

        public double LogFileSizeKiloBytes { get; set; }
    }
}
