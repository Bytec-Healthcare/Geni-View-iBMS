using GeniView.Data.Agent;
using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Hardware.Service.Repository;
using System;
using System.Collections.Generic;
using System.ServiceModel;

namespace GeniView.Hardware.Service.Communication
{
    [ServiceContract]
    public interface IAgentCommunicationServiceCallbackContract
    {
        [OperationContract(IsOneWay = true)]
        void DeviceChangedCallback(Device device, DeviceChangedEventTypes eventType, IEnumerable<Device> allDevices);

        [OperationContract(IsOneWay = true)]
        void AgentDeviceDataAvailableCallback(Device device);

        [OperationContract(IsOneWay = true)]
        void ActiveDeviceEventsChangedCallback(IEnumerable<DeviceEvent> addedEvents, IEnumerable<DeviceEvent> removedEvents, IEnumerable<DeviceEvent> allEvents);
    }

    // Creating a contract that requires a session states that the group of operations that the service 
    // contract declares must all be executed within the same session and that messages must be delivered in order. 
    // When session is accepted by service, all calls between a WCF client object are handled by the same service instance.
    // https://msdn.microsoft.com/en-us/library/ms733040(v=vs.110).aspx
    [ServiceContract(CallbackContract = typeof(IAgentCommunicationServiceCallbackContract), SessionMode = SessionMode.Required)]
    public interface IAgentCommunicationService
    {
        [OperationContract]
        IEnumerable<Device> GetPhysicallyConnectedDevices();

        [OperationContract]
        IEnumerable<Device> GetDevices();

        [OperationContract]
        Device GetAgentDeviceData(Device device);

        [OperationContract]
        IEnumerable<DeviceEvent> GetActiveDeviceEvents(Device device);

        [OperationContract]
        string ExecuteDeviceCommand(Device device, string command);

        [OperationContract]
        void SetBatteryServiceSettings(Device device, int bay, int serviceInterval);

        [OperationContract]
        void SetDeviceToFirmwareUpdateMode(Device device);

        [OperationContract]
        void SetDeviceChargingMode(string securityToken, Device device, ChargingDischargingModes mode);

        [OperationContract]
        void SetDeviceDischargingMode(string securityToken, Device device, ChargingDischargingModes mode);

        [OperationContract]
        void SetDevicePowerOutputSettings(Device device, DevicePowerOutputSettings settings);

        [OperationContract]
        void SetBatteryStateOfChargeSettings(Device device, BatteryStateOfChargeSettings settings);

        [OperationContract]
        void SetDeviceDateTime(Device device, DateTime dateTime);

        [OperationContract]
        void SetDeviceStandbySettings(Device device, DeviceStandbySettings settings);

        [OperationContract]
        void SetDeviceUserInfo(Device device, DeviceUserInfo info);

        [OperationContract]
        void SetDeviceSystemInfo(Device device, DeviceSystemInfo info);

        [OperationContract]
        void SetDeviceAlertSettings(Device device, DeviceAlertSettings settings);

        [OperationContract]
        void SetDeviceBargraphDimming(Device device, bool enable);

        [OperationContract]
        void SetDeviceBayCount(string securityToken, Device device, int bays);

        //[OperationContract]
        //void SetDeviceFactoryParameters(string securityToken, Device device, string serial, bool isDCConverterFitted, ushort oemIdentifier);

        [OperationContract]
        void SetDeviceLoggingInterval(string securityToken, Device device, int time);

        //[OperationContract]
        //void SetBatteryDateOfManufacture(string securityToken, Device device, int bay, DateTime date);

        //[OperationContract]
        //void SetBatterySerialNumber(string securityToken, Device device, int bay, uint serial);

        //[OperationContract]
        //void SetBatteryOemIdentifier(string securityToken, Device device, int bay, ushort id);

        [OperationContract]
        void SaveDeviceFactoryDefaults(string securityToken, Device device);

        [OperationContract]
        void ResetDeviceToFactoryDefaults(Device device);

        [OperationContract]
        void ResetDevice(string securityToken, Device device);

        [OperationContract]
        void EraseBatteryLogs(string securityToken, Device device, int bay);

        [OperationContract]
        void EraseDeviceLogs(string securityToken, Device device);

        #region Log functions

        [OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<Device> GetLoggedDevices();

        [OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<DeviceEvent> GetDeviceEvents(Device device, DeviceDataFilters filters, int page);

        [OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<InternalDeviceLog> GetInternalDeviceLogs(Device device, DeviceDataFilters filters, int page);

        [OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<Battery> GetLoggedBatteries();

        [OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<InternalBatteryLog> GetInternalBatteryLogs(Battery battery, DeviceDataFilters filters, int page);

        [OperationContract]
        DeviceDataRepositoryStats GetDeviceDataRepositoryStats(Device device, Battery battery);

        [OperationContract]
        bool DeleteDeviceDataRepository();

        [OperationContract]
        DeviceChartDataModel GetDeviceChartsData(Device device, DateTime from, DateTime to, int page);

        #endregion

        #region Agent settings

        [OperationContract]
        AgentSettings GetAgentSettings();

        [OperationContract]
        void SaveAgentSettings(AgentSettings settings);

        [OperationContract]
        void ResetAgentSettings();

        #endregion

        #region Agent service control

        [OperationContract]
        void StartAgentServices();

        [OperationContract]
        void StopAgentServices();

        [OperationContract]
        IEnumerable<AgentServiceStatusInfo> GetAgentServiceStatuses();

        #endregion
    }
}
