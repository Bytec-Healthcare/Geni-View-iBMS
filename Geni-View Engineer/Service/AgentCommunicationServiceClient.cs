using GeniView.Data.Agent;
using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Hardware.Service;
using GeniView.Hardware.Service.Communication;
using GeniView.Hardware.Service.Repository;
using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.Threading.Tasks;

namespace GeniView.Engineer.GeniViewAgentCommunicationService
{
    public class AgentCommunicationServiceClient : DuplexClientBase<IAgentCommunicationService>, IAgentCommunicationService
    {
        public AgentCommunicationServiceClient(InstanceContext callbackInstance)
            : base(callbackInstance, CreateBinding(), new EndpointAddress("net.tcp://localhost:8733/GeniView/Agent"))
        {
        }

        private static Binding CreateBinding()
        {
            NetTcpBinding binding = new NetTcpBinding(SecurityMode.None)
            {
                MaxReceivedMessageSize = 20000000,
                MaxBufferSize = 20000000,
                SendTimeout = TimeSpan.FromMinutes(10),
                ReceiveTimeout = TimeSpan.FromMinutes(10)
            };
            return binding;
        }

        public IEnumerable<Device> GetPhysicallyConnectedDevices() => Channel.GetPhysicallyConnectedDevices();
        public IEnumerable<Device> GetDevices() => Channel.GetDevices();
        public Device GetAgentDeviceData(Device device) => Channel.GetAgentDeviceData(device);
        public IEnumerable<DeviceEvent> GetActiveDeviceEvents(Device device) => Channel.GetActiveDeviceEvents(device);
        public string ExecuteDeviceCommand(Device device, string command) => Channel.ExecuteDeviceCommand(device, command);
        public void SetBatteryServiceSettings(Device device, int bay, int serviceInterval) => Channel.SetBatteryServiceSettings(device, bay, serviceInterval);
        public void SetBatterySerialNumber(string securityToken, Device device, int bay, uint serial) => Channel.SetBatterySerialNumber(securityToken, device, bay, serial);
        public void SetBatteryOemIdentifier(string securityToken, Device device, int bay, ushort id) => Channel.SetBatteryOemIdentifier(securityToken, device, bay, id);
        public void SetDeviceToFirmwareUpdateMode(Device device) => Channel.SetDeviceToFirmwareUpdateMode(device);
        public void SetDeviceChargingMode(string securityToken, Device device, ChargingDischargingModes mode) => Channel.SetDeviceChargingMode(securityToken, device, mode);
        public void SetDeviceDischargingMode(string securityToken, Device device, ChargingDischargingModes mode) => Channel.SetDeviceDischargingMode(securityToken, device, mode);
        public void SetDevicePowerOutputSettings(Device device, DevicePowerOutputSettings settings) => Channel.SetDevicePowerOutputSettings(device, settings);
        public void SetBatteryStateOfChargeSettings(Device device, BatteryStateOfChargeSettings settings) => Channel.SetBatteryStateOfChargeSettings(device, settings);
        public void SetDeviceDateTime(Device device, DateTime dateTime) => Channel.SetDeviceDateTime(device, dateTime);
        public void SetDeviceStandbySettings(Device device, DeviceStandbySettings settings) => Channel.SetDeviceStandbySettings(device, settings);
        public void SetDeviceUserInfo(Device device, DeviceUserInfo info) => Channel.SetDeviceUserInfo(device, info);
        public void SetDeviceSystemInfo(Device device, DeviceSystemInfo info) => Channel.SetDeviceSystemInfo(device, info);
        public void SetDeviceAlertSettings(Device device, DeviceAlertSettings settings) => Channel.SetDeviceAlertSettings(device, settings);
        public void SetDeviceBargraphDimming(Device device, bool enable) => Channel.SetDeviceBargraphDimming(device, enable);
        public void SetDeviceBayCount(string securityToken, Device device, int bays) => Channel.SetDeviceBayCount(securityToken, device, bays);
        public void SetDeviceLoggingInterval(string securityToken, Device device, int time) => Channel.SetDeviceLoggingInterval(securityToken, device, time);
        public void SaveDeviceFactoryDefaults(string securityToken, Device device) => Channel.SaveDeviceFactoryDefaults(securityToken, device);
        public void ResetDeviceToFactoryDefaults(Device device) => Channel.ResetDeviceToFactoryDefaults(device);
        public void ResetDevice(string securityToken, Device device) => Channel.ResetDevice(securityToken, device);
        public void EraseBatteryLogs(string securityToken, Device device, int bay) => Channel.EraseBatteryLogs(securityToken, device, bay);
        public void EraseDeviceLogs(string securityToken, Device device) => Channel.EraseDeviceLogs(securityToken, device);
        public IEnumerable<Device> GetLoggedDevices() => Channel.GetLoggedDevices();
        public IEnumerable<DeviceEvent> GetDeviceEvents(Device device, DeviceDataFilters filters, int page) => Channel.GetDeviceEvents(device, filters, page);
        public IEnumerable<InternalDeviceLog> GetInternalDeviceLogs(Device device, DeviceDataFilters filters, int page) => Channel.GetInternalDeviceLogs(device, filters, page);
        public IEnumerable<AgentDeviceLog> GetAgentDeviceLogs(Device device, DeviceDataFilters filters, int page) => Channel.GetAgentDeviceLogs(device, filters, page);
        public IEnumerable<AgentBatteryLog> GetAgentBatteryLogs(Battery battery, DeviceDataFilters filters, int page) => Channel.GetAgentBatteryLogs(battery, filters, page);
        public IEnumerable<Battery> GetLoggedBatteries() => Channel.GetLoggedBatteries();
        public IEnumerable<InternalBatteryLog> GetInternalBatteryLogs(Battery battery, DeviceDataFilters filters, int page) => Channel.GetInternalBatteryLogs(battery, filters, page);
        public DeviceDataRepositoryStats GetDeviceDataRepositoryStats(Device device, Battery battery) => Channel.GetDeviceDataRepositoryStats(device, battery);
        public bool DeleteDeviceDataRepository() => Channel.DeleteDeviceDataRepository();
        public DeviceChartDataModel GetDeviceChartsData(Device device, DateTime from, DateTime to, int page) => Channel.GetDeviceChartsData(device, from, to, page);
        public AgentSettings GetAgentSettings() => Channel.GetAgentSettings();
        public void SaveAgentSettings(AgentSettings settings) => Channel.SaveAgentSettings(settings);
        public void ResetAgentSettings() => Channel.ResetAgentSettings();
        public void StartAgentServices() => Channel.StartAgentServices();
        public void StopAgentServices() => Channel.StopAgentServices();
        public IEnumerable<AgentServiceStatusInfo> GetAgentServiceStatuses() => Channel.GetAgentServiceStatuses();

        public Task<AgentSettings> GetAgentSettingsAsync() => Task.Run(() => Channel.GetAgentSettings());
        public Task SaveAgentSettingsAsync(AgentSettings settings) => Task.Run(() => Channel.SaveAgentSettings(settings));
        public Task ResetAgentSettingsAsync() => Task.Run(() => Channel.ResetAgentSettings());
        public Task<IEnumerable<Device>> GetLoggedDevicesAsync() => Task.Run(() => Channel.GetLoggedDevices());
        public Task<IEnumerable<Battery>> GetLoggedBatteriesAsync() => Task.Run(() => Channel.GetLoggedBatteries());
        public Task<DeviceDataRepositoryStats> GetDeviceDataRepositoryStatsAsync(Device device, Battery battery) => Task.Run(() => Channel.GetDeviceDataRepositoryStats(device, battery));
        public Task<bool> DeleteDeviceDataRepositoryAsync() => Task.Run(() => Channel.DeleteDeviceDataRepository());
        public Task<IEnumerable<AgentServiceStatusInfo>> GetAgentServiceStatusesAsync() => Task.Run(() => Channel.GetAgentServiceStatuses());
        public Task StartAgentServicesAsync() => Task.Run(() => Channel.StartAgentServices());
        public Task StopAgentServicesAsync() => Task.Run(() => Channel.StopAgentServices());
    }
}
