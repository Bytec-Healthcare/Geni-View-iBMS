using NLog;
using System;
using System.Collections.Generic;

namespace GeniView.Hardware.Service
{
    public class AgentServiceStatusInfo
    {
        public string Name { get; set; }
        public TaskStatus Status { get; set; }
    }

    /// <summary>
    /// Acts as a facade for all continously running tasks.
    /// Implemented as a thread-safe singleton. Source: https://msdn.microsoft.com/en-us/library/ff650316.aspx.
    /// </summary>
    public sealed class AgentServicesManager
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private static volatile AgentServicesManager instance;
        private static object syncRoot = new Object();

        private AgentServicesManager() { }

        public static AgentServicesManager Instance
        {
            get
            {
                if (instance == null)
                {
                    lock (syncRoot)
                    {
                        if (instance == null)
                            instance = new AgentServicesManager();
                    }
                }

                return instance;
            }
        }

        public void StartServices()
        {
            _logger.Info("Starting all Agent Services.");

            // Respect user preferences and don't start disabled services.
            var agentSettings = Agent.AgentSettingsManager.GetSettings();

            if (agentSettings.DeviceLocationMonitoringEnabled)
                DeviceLocationService.Instance.Start();

            DeviceMonitorService.Instance.Start();
            DeviceLogRetrieveService.Instance.Start();
            DeviceDataPublishService.Instance.Start();
        }

        public void StopServices()
        {
            _logger.Info("Stopping all Agent Services.");

            DeviceLocationService.Instance.Stop();

            DeviceMonitorService.Instance.Stop();
            DeviceLogRetrieveService.Instance.Stop();
            DeviceDataPublishService.Instance.Stop();
        }

        public IEnumerable<AgentServiceStatusInfo> GetServiceStatuses()
        {
            var list = new List<AgentServiceStatusInfo>()
            {
                new AgentServiceStatusInfo()
                {
                    Name = "Device Location Service",
                    Status = DeviceLocationService.Instance.Status
                },
                new AgentServiceStatusInfo()
                {
                    Name = "Device Monitor Service",
                    Status = DeviceMonitorService.Instance.Status
                },
                new AgentServiceStatusInfo()
                {
                    Name = "Device Log Retrieve Service",
                    Status = DeviceLogRetrieveService.Instance.Status
                },
                new AgentServiceStatusInfo()
                {
                    Name = "Device Data Publish Service",
                    Status = DeviceDataPublishService.Instance.Status
                }
            };

            return list;
        }
    }
}
