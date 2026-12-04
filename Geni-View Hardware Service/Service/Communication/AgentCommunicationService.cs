using GeniView.Data.Agent;
using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Hardware.Service.Agent;
using GeniView.Hardware.Service;
using GeniView.Hardware.Service.Repository;
using NLog;
using System;
using System.Collections.Generic;
using CoreWCF;

namespace GeniView.Hardware.Service.Communication
{
    // WCF service is automatically set to fault state if an exception is thrown by service methods. WCF recommends
    // using SOAP faults via FaultException instead of CLR exceptions. Inject IErrorHandler implementing
    // class to the service via custom ServiceErrorBehavior attritube to convert all exceptions to fault messages.
    // Source: http://www.codeproject.com/Articles/801898/WCF-Global-Exception-Handling-using-IErrorHandler
    [ServiceBehavior(InstanceContextMode = InstanceContextMode.PerSession, ConcurrencyMode = ConcurrencyMode.Single)]
    [ServiceErrorBehavior(typeof(ServiceErrorHandler))]
    public class AgentCommunicationService : IAgentCommunicationService, IDisposable
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private DeviceHelper _deviceHelper;
        private DeviceDataRepository _deviceDataRepository;

        // Callback to notify of device events for clients.
        private IAgentCommunicationServiceCallbackContract _callbackContract;

        public AgentCommunicationService()
        {
            _callbackContract = OperationContext.Current.GetCallbackChannel<IAgentCommunicationServiceCallbackContract>();

#if DEBUG
            AgentServicesManager.Instance.StartServices();
#endif

            _deviceHelper = new DeviceHelper();
            _deviceDataRepository = new Repository.DeviceDataRepository();

            DeviceMonitorService.Instance.DeviceChanged += DeviceMonitorService_DeviceChanged;
            DeviceMonitorService.Instance.AgentDeviceDataAvailable += DeviceMonitorService_AgentDeviceDataAvailable;
            DeviceMonitorService.Instance.ActiveDeviceEventsChanged += DeviceMonitorService_ActiveDeviceEventsChanged;

            _logger.Info("Agent Communication Service instance created.");
        }

        public void Dispose()
        {
            _logger.Info("Disposing Agent Communication Service instance.");

            DeviceMonitorService.Instance.DeviceChanged -= DeviceMonitorService_DeviceChanged;
            DeviceMonitorService.Instance.AgentDeviceDataAvailable -= DeviceMonitorService_AgentDeviceDataAvailable;
            DeviceMonitorService.Instance.ActiveDeviceEventsChanged -= DeviceMonitorService_ActiveDeviceEventsChanged;

            _deviceHelper = null;
            _deviceDataRepository = null;
            _callbackContract = null;
        }

        private void DeviceMonitorService_DeviceChanged(object o, DeviceChangedEventArgs<Device> e)
        {
            try
            {
                _callbackContract.DeviceChangedCallback(e.ChangedDevice, e.EventType, e.AllDevices);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to raise Device Changed callback.");
            }
        }

        private void DeviceMonitorService_AgentDeviceDataAvailable(object o, Device e)
        {
            try
            {
                _callbackContract.AgentDeviceDataAvailableCallback(e);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to raise Agent Device Data Available callback.");
            }
        }

        private void DeviceMonitorService_ActiveDeviceEventsChanged(object o, ActiveDeviceEventsChangedEventArgs e)
        {
            try
            {
                _callbackContract.ActiveDeviceEventsChangedCallback(e.AddedEvents, e.RemovedEvents, e.AllEvents);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to raise Active Device Events Changed callback.");
            }
        }

        public IEnumerable<Device> GetPhysicallyConnectedDevices()
        {
            // To be used when DeviceMonitor service is stopped, e.g. sending raw commands to device.
            foreach (var device in DeviceManager.Instance.GetDevices())
            {
                yield return _deviceHelper.CreateDevice(device);
            }
        }

        public IEnumerable<Device> GetDevices()
        {
            return DeviceMonitorService.Instance.GetDevices();
        }

        public Device GetAgentDeviceData(Device device)
        {
            // Get cached data for efficiency.
            return DeviceMonitorService.Instance.GetAgentDeviceData(device);
            // return _deviceHelper.GetDeviceData(device);
        }

        public IEnumerable<DeviceEvent> GetActiveDeviceEvents(Device device)
        {
            return DeviceMonitorService.Instance.GetActiveDeviceEvents(device);
        }

        public string ExecuteDeviceCommand(Device device, string command)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            string response = null;
            dev.Commands.ExecuteCommand(command, out response);

            return response;
        }

        public void SetBatteryServiceSettings(Device device, int bay, int serviceInterval)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetBatteryServiceSettings(bay, serviceInterval);
        }

        public void SetDeviceToFirmwareUpdateMode(Device device)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceToFirmwareUpdateMode();
        }

        public void SetDeviceChargingMode(string securityToken, Device device, ChargingDischargingModes mode)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceChargingMode(securityToken, mode);
        }

        public void SetDeviceDischargingMode(string securityToken, Device device, ChargingDischargingModes mode)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceDischargingMode(securityToken, mode);
        }

        public void SetDevicePowerOutputSettings(Device device, DevicePowerOutputSettings settings)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDevicePowerOutputSettings(settings);
        }

        public void SetBatteryStateOfChargeSettings(Device device, BatteryStateOfChargeSettings settings)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetBatteryStateOfChargeSettings(settings);
        }

        public void SetDeviceDateTime(Device device, DateTime dateTime)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceTime(dateTime);
        }

        public void SetDeviceStandbySettings(Device device, DeviceStandbySettings settings)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceStandbySettings(settings);
        }

        public void SetDeviceUserInfo(Device device, DeviceUserInfo info)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceUserInfo(info);
        }

        public void SetDeviceSystemInfo(Device device, DeviceSystemInfo info)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceSystemInfo(info);
        }

        public void SetDeviceAlertSettings(Device device, DeviceAlertSettings settings)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceAlertSettings(settings);
        }

        public void SetDeviceBargraphDimming(Device device, bool enable)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceBargraphDimming(enable);
        }

        public void SetDeviceBayCount(string securityToken, Device device, int bays)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceBayCount(securityToken, bays);
        }

        //public void SetDeviceFactoryParameters(string securityToken, Device device, string serial, bool isDCConverterFitted, ushort oemIdentifier)
        //{
        //    // Locate and check device, exception is thrown if cannot find or open.
        //    UsbDevice dev = _deviceHelper.GetUsbDevice(device);

        //    dev.Commands.SetDeviceFactoryParameters(securityToken, serial, isDCConverterFitted, oemIdentifier);
        //}

        public void SetDeviceLoggingInterval(string securityToken, Device device, int time)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SetDeviceLoggingInterval(securityToken, time);
        }

        //public void SetBatteryDateOfManufacture(string securityToken, Device device, int bay, DateTime date)
        //{
        //    // Locate and check device, exception is thrown if cannot find or open.
        //    UsbDevice dev = _deviceHelper.GetUsbDevice(device);

        //    dev.Commands.SetBatteryDateOfManufacture(securityToken, bay, date);
        //}

        //public void SetBatterySerialNumber(string securityToken, Device device, int bay, uint serial)
        //{
        //    // Locate and check device, exception is thrown if cannot find or open.
        //    UsbDevice dev = _deviceHelper.GetUsbDevice(device);

        //    dev.Commands.SetBatterySerialNumber(securityToken, bay, serial);
        //}

        //public void SetBatteryOemIdentifier(string securityToken, Device device, int bay, ushort id)
        //{
        //    // Locate and check device, exception is thrown if cannot find or open.
        //    UsbDevice dev = _deviceHelper.GetUsbDevice(device);

        //    dev.Commands.SetBatteryOemIdentifier(securityToken, bay, id);
        //}

        public void SaveDeviceFactoryDefaults(string securityToken, Device device)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.SaveDeviceFactoryDefaults(securityToken);
        }

        public void ResetDeviceToFactoryDefaults(Device device)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.ResetDeviceToFactoryDefaults();
        }

        public void ResetDevice(string securityToken, Device device)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.ResetDevice(securityToken);
        }

        public void EraseBatteryLogs(string securityToken, Device device, int bay)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.EraseBatteryLogs(securityToken, bay);
        }

        public void EraseDeviceLogs(string securityToken, Device device)
        {
            // Locate and check device, exception is thrown if cannot find or open.
            UsbDevice dev = _deviceHelper.GetUsbDevice(device);

            dev.Commands.EraseDeviceLogs(securityToken);
        }

        public IEnumerable<Device> GetLoggedDevices()
        {
            return _deviceDataRepository.GetDevices();
        }

        public IEnumerable<DeviceEvent> GetDeviceEvents(Device device, DeviceDataFilters filters, int page)
        {
            return _deviceDataRepository.GetDeviceEvents(device, filters, page);
        }

        public IEnumerable<InternalDeviceLog> GetInternalDeviceLogs(Device device, DeviceDataFilters filters, int page)
        {
            if (page <= 1 && device != null && string.IsNullOrWhiteSpace(device.SerialNumber) == false)
            {
                DateTime? oldest = filters != null && filters.FilterByDate ? filters.FromDate : (DateTime?)null;
                int maxLogs = filters != null && filters.MaxItems > 0 ? filters.MaxItems : 10000;
                DeviceLogRetrieveService.Instance.RetrieveForExport(device.SerialNumber, oldest, maxLogs);
            }

            return _deviceDataRepository.GetInternalDeviceLogs(device, filters, page);
        }

        public IEnumerable<AgentDeviceLog> GetAgentDeviceLogs(Device device, DeviceDataFilters filters, int page)
        {
            return _deviceDataRepository.GetAgentDeviceLogs(device, filters, page);
        }

        public IEnumerable<AgentBatteryLog> GetAgentBatteryLogs(Battery battery, DeviceDataFilters filters, int page)
        {
            return _deviceDataRepository.GetAgentBatteryLogs(battery, filters, page);
        }

        public IEnumerable<Battery> GetLoggedBatteries()
        {
            return _deviceDataRepository.GetBatteries();
        }

        public IEnumerable<InternalBatteryLog> GetInternalBatteryLogs(Battery battery, DeviceDataFilters filters, int page)
        {
            return _deviceDataRepository.GetInternalBatteryLogs(battery, filters, page);
        }

        public DeviceDataRepositoryStats GetDeviceDataRepositoryStats(Device device, Battery battery)
        {
            return _deviceDataRepository.GetRepositoryStats(device, battery);
        }

        public bool DeleteDeviceDataRepository()
        {
            return _deviceDataRepository.DeleteRepository();
        }

        public DeviceChartDataModel GetDeviceChartsData(Device device, DateTime from, DateTime to, int page)
        {
            return _deviceDataRepository.GetDeviceChartsData(device, from, to, page);
        }

        public AgentSettings GetAgentSettings()
        {
            return AgentSettingsManager.GetSettings();
        }

        public void SaveAgentSettings(AgentSettings settings)
        {
            AgentSettingsManager.SaveSettings(settings);
        }

        public void ResetAgentSettings()
        {
            AgentSettingsManager.ResetSettings();
        }

        public void StartAgentServices()
        {
            AgentServicesManager.Instance.StartServices();
        }

        public void StopAgentServices()
        {
            AgentServicesManager.Instance.StopServices();
        }

        public IEnumerable<AgentServiceStatusInfo> GetAgentServiceStatuses()
        {
            return AgentServicesManager.Instance.GetServiceStatuses();
        }
    }
}
