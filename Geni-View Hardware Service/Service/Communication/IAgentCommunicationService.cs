using GeniView.Data.Agent;
using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Hardware.Service.Repository;
using System;
using System.Collections.Generic;
using CoreWCF;

namespace GeniView.Hardware.Service.Communication
{
    [ServiceContract]
    [System.ServiceModel.ServiceContract]
    public interface IAgentCommunicationServiceCallbackContract
    {
        [OperationContract(IsOneWay = true)]
        [System.ServiceModel.OperationContract(IsOneWay = true)]
        void DeviceChangedCallback(Device device, DeviceChangedEventTypes eventType, IEnumerable<Device> allDevices);

        [OperationContract(IsOneWay = true)]
        [System.ServiceModel.OperationContract(IsOneWay = true)]
        void AgentDeviceDataAvailableCallback(Device device);

        [OperationContract(IsOneWay = true)]
        [System.ServiceModel.OperationContract(IsOneWay = true)]
        void ActiveDeviceEventsChangedCallback(IEnumerable<DeviceEvent> addedEvents, IEnumerable<DeviceEvent> removedEvents, IEnumerable<DeviceEvent> allEvents);
    }

    // Creating a contract that requires a session states that the group of operations that the service 
    // contract declares must all be executed within the same session and that messages must be delivered in order. 
    // When session is accepted by service, all calls between a WCF client object are handled by the same service instance.
    // https://msdn.microsoft.com/en-us/library/ms733040(v=vs.110).aspx
    [ServiceContract(CallbackContract = typeof(IAgentCommunicationServiceCallbackContract), SessionMode = SessionMode.Required)]
    [System.ServiceModel.ServiceContract(CallbackContract = typeof(IAgentCommunicationServiceCallbackContract), SessionMode = System.ServiceModel.SessionMode.Required)]
    public interface IAgentCommunicationService
    {
        [OperationContract]
        [System.ServiceModel.OperationContract]
        IEnumerable<Device> GetPhysicallyConnectedDevices();

        [OperationContract]
        [System.ServiceModel.OperationContract]
        IEnumerable<Device> GetDevices();

        [OperationContract]
        [System.ServiceModel.OperationContract]
        Device GetAgentDeviceData(Device device);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        IEnumerable<DeviceEvent> GetActiveDeviceEvents(Device device);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        string ExecuteDeviceCommand(Device device, string command);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetBatteryServiceSettings(Device device, int bay, int serviceInterval);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceToFirmwareUpdateMode(Device device);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceChargingMode(string securityToken, Device device, ChargingDischargingModes mode);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceDischargingMode(string securityToken, Device device, ChargingDischargingModes mode);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDevicePowerOutputSettings(Device device, DevicePowerOutputSettings settings);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetBatteryStateOfChargeSettings(Device device, BatteryStateOfChargeSettings settings);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceDateTime(Device device, DateTime dateTime);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceStandbySettings(Device device, DeviceStandbySettings settings);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceUserInfo(Device device, DeviceUserInfo info);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceSystemInfo(Device device, DeviceSystemInfo info);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceAlertSettings(Device device, DeviceAlertSettings settings);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceBargraphDimming(Device device, bool enable);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceBayCount(string securityToken, Device device, int bays);

        //[OperationContract]
        //void SetDeviceFactoryParameters(string securityToken, Device device, string serial, bool isDCConverterFitted, ushort oemIdentifier);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetDeviceLoggingInterval(string securityToken, Device device, int time);

        //[OperationContract]
        //void SetBatteryDateOfManufacture(string securityToken, Device device, int bay, DateTime date);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetBatterySerialNumber(string securityToken, Device device, int bay, uint serial);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SetBatteryOemIdentifier(string securityToken, Device device, int bay, ushort id);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SaveDeviceFactoryDefaults(string securityToken, Device device);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void ResetDeviceToFactoryDefaults(Device device);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void ResetDevice(string securityToken, Device device);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void EraseBatteryLogs(string securityToken, Device device, int bay);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void EraseDeviceLogs(string securityToken, Device device);

        #region Log functions

        [OperationContract]
        [System.ServiceModel.OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<Device> GetLoggedDevices();

        [OperationContract]
        [System.ServiceModel.OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<DeviceEvent> GetDeviceEvents(Device device, DeviceDataFilters filters, int page);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<InternalDeviceLog> GetInternalDeviceLogs(Device device, DeviceDataFilters filters, int page);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<AgentDeviceLog> GetAgentDeviceLogs(Device device, DeviceDataFilters filters, int page);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<AgentBatteryLog> GetAgentBatteryLogs(Battery battery, DeviceDataFilters filters, int page);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<Battery> GetLoggedBatteries();

        [OperationContract]
        [System.ServiceModel.OperationContract]
        [ApplyDataContractResolver]
        IEnumerable<InternalBatteryLog> GetInternalBatteryLogs(Battery battery, DeviceDataFilters filters, int page);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        DeviceDataRepositoryStats GetDeviceDataRepositoryStats(Device device, Battery battery);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        bool DeleteDeviceDataRepository();

        [OperationContract]
        [System.ServiceModel.OperationContract]
        DeviceChartDataModel GetDeviceChartsData(Device device, DateTime from, DateTime to, int page);

        #endregion

        #region Agent settings

        [OperationContract]
        [System.ServiceModel.OperationContract]
        AgentSettings GetAgentSettings();

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void SaveAgentSettings(AgentSettings settings);

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void ResetAgentSettings();

        #endregion

        #region Agent service control

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void StartAgentServices();

        [OperationContract]
        [System.ServiceModel.OperationContract]
        void StopAgentServices();

        [OperationContract]
        [System.ServiceModel.OperationContract]
        IEnumerable<AgentServiceStatusInfo> GetAgentServiceStatuses();

        #endregion
    }
}
