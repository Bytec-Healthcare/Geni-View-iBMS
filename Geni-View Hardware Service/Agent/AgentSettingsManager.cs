using GeniView.Data.Agent;
using NLog;

namespace GeniView.Hardware.Service.Agent
{
    internal class AgentSettingsManager
    {
        public static AgentSettings GetSettings()
        {
            // If agent id is not set, create it.
            if (string.IsNullOrWhiteSpace(Properties.Settings.Default.AgentID))
            {
                Properties.Settings.Default.AgentID = MachineIdentification.GetUniqueID();
                Properties.Settings.Default.Save();
            }

            return new AgentSettings()
            {
                AgentID = Properties.Settings.Default.AgentID,
                AgentName = Properties.Settings.Default.AgentName,
                AgentDescription = Properties.Settings.Default.AgentDescription,
                AgentDeviceDataLoggingEnabled = Properties.Settings.Default.AgentDeviceDataLoggingEnabled,
                AgentDeviceDataLoggingIntervalSeconds = Properties.Settings.Default.AgentDeviceDataLoggingIntervalSeconds,
                DeviceDataPublishEnabled = Properties.Settings.Default.DeviceDataPublishEnabled,
                DeviceDataPublishIntervalMinutes = Properties.Settings.Default.DeviceDataPublishIntervalMinutes,
                InternalDeviceLogRetrievalEnabled = Properties.Settings.Default.InternalDeviceLogRetrievalEnabled,
                InternalDeviceLogRetrievalIntervalMinutes = Properties.Settings.Default.InternalDeviceLogRetrievalIntervalMinutes,
                DeviceCommunicationTimeoutSeconds = Properties.Settings.Default.DeviceCommunicationTimeoutSeconds,
                DeviceCommunicationErrorResetEnabled = Properties.Settings.Default.DeviceCommunicationErrorResetEnabled,
                AgentDebugLoggingEnabled = Properties.Settings.Default.AgentDebugLoggingEnabled,
                DeviceLocationMonitoringEnabled = Properties.Settings.Default.DeviceLocationMonitoringEnabled,
                AutomaticDeviceTimeSyncEnabled = Properties.Settings.Default.AutomaticDeviceTimeSyncEnabled,
                AutomaticDeviceTimeSyncToleranceSeconds = Properties.Settings.Default.AutomaticDeviceTimeSyncToleranceSeconds,
            };
        }

        public static void SaveSettings(AgentSettings settings)
        {
            if (settings == null)
                return;

            // Properties.Settings.Default.AgentID = settings.AgentID; // TODO: Do we need this to be saved? It's generated when null.
            Properties.Settings.Default.AgentName = settings.AgentName;
            Properties.Settings.Default.AgentDescription = settings.AgentDescription;
            Properties.Settings.Default.AgentDeviceDataLoggingEnabled = settings.AgentDeviceDataLoggingEnabled;
            Properties.Settings.Default.AgentDeviceDataLoggingIntervalSeconds = settings.AgentDeviceDataLoggingIntervalSeconds;
            Properties.Settings.Default.DeviceDataPublishEnabled = settings.DeviceDataPublishEnabled;
            Properties.Settings.Default.DeviceDataPublishIntervalMinutes = settings.DeviceDataPublishIntervalMinutes;
            Properties.Settings.Default.InternalDeviceLogRetrievalEnabled = settings.InternalDeviceLogRetrievalEnabled;
            Properties.Settings.Default.InternalDeviceLogRetrievalIntervalMinutes = settings.InternalDeviceLogRetrievalIntervalMinutes;
            Properties.Settings.Default.DeviceCommunicationTimeoutSeconds = settings.DeviceCommunicationTimeoutSeconds;
            Properties.Settings.Default.DeviceCommunicationErrorResetEnabled = settings.DeviceCommunicationErrorResetEnabled;
            Properties.Settings.Default.AgentDebugLoggingEnabled = settings.AgentDebugLoggingEnabled;
            Properties.Settings.Default.DeviceLocationMonitoringEnabled = settings.DeviceLocationMonitoringEnabled;
            Properties.Settings.Default.AutomaticDeviceTimeSyncEnabled = settings.AutomaticDeviceTimeSyncEnabled;
            Properties.Settings.Default.AutomaticDeviceTimeSyncToleranceSeconds = settings.AutomaticDeviceTimeSyncToleranceSeconds;

            Properties.Settings.Default.Save();

            // Update items with settings as necessary.
            UpdateItemSettings(settings);
        }

        public static void ResetSettings()
        {
            Properties.Settings.Default.Reset();

            // Update items with settings as necessary.
            UpdateItemSettings(GetSettings());
        }

        private static void UpdateItemSettings(AgentSettings settings)
        {
            // Update logger settings.
            ReconfigureLogger(settings.AgentDebugLoggingEnabled);

            // Start/stop the location watcher in response to settings change.
            if (settings.DeviceLocationMonitoringEnabled)
                DeviceLocationService.Instance.Start();
            else
                DeviceLocationService.Instance.Stop();
        }

        private static void ReconfigureLogger(bool enableDebugLevel)
        {
            if (LogManager.Configuration != null)
            {
                foreach (var rule in LogManager.Configuration.LoggingRules)
                {
                    if (enableDebugLevel)
                        rule.EnableLoggingForLevel(LogLevel.Debug);
                    else
                        rule.DisableLoggingForLevel(LogLevel.Debug);
                }

                //Call to update existing Loggers created with GetLogger() or 
                //GetCurrentClassLogger()
                LogManager.ReconfigExistingLoggers();
            }
        }
    }
}
