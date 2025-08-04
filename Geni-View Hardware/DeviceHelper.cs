using GeniView.Data;
using GeniView.Data.Hardware;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GeniView.Hardware
{
    public class DeviceHelper
    {
        private class CommandResult<T>
        {
            public bool Success { get; set; }
            public T Data { get; set; }
        }

        private static Logger _logger = LogManager.GetCurrentClassLogger();

        public UsbDevice GetUsbDevice(Device device)
        {
            if (device == null)
                throw new ArgumentNullException("Device argument cannot be null.");

            UsbDevice dev = DeviceManager.Instance.GetDevices().FirstOrDefault(x => x.DevicePath == device.DevicePath);

            if (dev == null)
                throw new ArgumentException("Cannot find the specified device.");

            if (dev.Open() == false)
                throw new DeviceException("Unable to communicate with the device. Make sure it's connected.");

            return dev;
        }

        public Device CreateDevice(UsbDevice usbDevice)
        {
            Device d = new Device()
            {
                // Only info without commands.
                IsOpen = usbDevice.IsOpen,
                Manufacturer = usbDevice.Manufacturer,
                ProductName = usbDevice.ProductName,
                DeviceType = usbDevice.DeviceType,
                DevicePath = usbDevice.DevicePath
            };

            return d;
        }

        private CommandResult<TReturn> SafeExecute<TReturn>(UsbDevice usbDevice, Func<DeviceCommands, TReturn> operation)
        {
            CommandResult<TReturn> result = new CommandResult<TReturn>();

            try
            {
                result.Data = operation(usbDevice.Commands);
                result.Success = true;

                return result;
            }
            catch (Exception ex)
            {
                string message = "Error obtaining device data.";
                _logger.Error(ex, message);

                result.Data = default(TReturn);
                result.Success = false;

                return result;
            }
        }

        private Data.Hardware.Abstract.Data SetDataError(Data.Hardware.Abstract.Data data)
        {
            if (data == null)
                return null;

            string message = "Error obtaining device data.";

            data.SetErrorsForAllProperties(new List<string>() { message });

            return data;
        }

        private Data.Hardware.Abstract.Data SetDataError(Data.Hardware.Abstract.Data data, string propertyName)
        {
            if (data == null)
                return null;

            string message = "Error obtaining device data.";

            data.SetErrors(propertyName, new List<string>() { message });

            return data;
        }

        public Device GetAgentDeviceData(Device device)
        {
            UsbDevice usbDevice = GetUsbDevice(device);

            // Use unspecified kind for time zone agnostic values.
            // SQL datetime accuracy is lower than that of .NET counterpart, so equality check sometimes fails.
            // We ignore milliseconds for recording time for data, to-the-second accuracy should be acceptable.
            var now = DateTime.Now;
            DateTime timestamp = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);

            AgentDeviceLog deviceData = new AgentDeviceLog();
            deviceData.Timestamp = timestamp;

            DeviceSettings deviceSettings = new DeviceSettings();
            deviceSettings.Timestamp = timestamp;

            // Create new device so that all fields are up-to-date.
            device = CreateDevice(usbDevice);

            try
            {
                // If attached and can communicate, get the rest of the info.
                if (usbDevice.IsOpen == false)
                    throw new DeviceException("Unable to communicate with the device. Make sure it's connected.");

                //DeviceVersion
                var dv = SafeExecute(usbDevice, x => x.GetDeviceInfo());
                if (dv.Success == false)
                {
                    dv.Data = new DeviceInfo();
                    SetDataError(device, "FirmwareVersion");
                    SetDataError(device, "SerialNumber");
                    SetDataError(deviceSettings, "OemIdentifier");
                }
                device.FirmwareVersion = dv.Data.FirmwareVersion;
                device.SerialNumber = dv.Data.SerialNumber;
                deviceSettings.OemIdentifier = dv.Data.OemIdentifier;

                // Make sure SN is not empty.
                if (device.SerialNumber == null || device.SerialNumber == string.Empty)
                    SetDataError(device, "SerialNumber");

                //DeviceStatus
                var status = SafeExecute(usbDevice, x => x.GetDeviceStatus());
                deviceData.Status = status.Success ? status.Data : (DeviceStatus)SetDataError(new DeviceStatus());

                //PowerInput
                var pi = SafeExecute(usbDevice, x => x.GetDevicePowerInput());
                deviceData.PowerInput = pi.Success ? pi.Data : (DevicePower)SetDataError(new DevicePower());

                //PowerOutput
                var po = SafeExecute(usbDevice, x => x.GetDevicePowerOutput());
                deviceData.PowerOutput = po.Success ? po.Data : (DevicePower)SetDataError(new DevicePower());

                //DeviceLogCount
                var dlc = SafeExecute(usbDevice, x => x.GetDeviceLogIndices());
                if (dlc.Success == false)
                {
                    deviceData.InternalDeviceLogCount = null;
                    SetDataError(deviceData, "DeviceLogCount");
                }
                else
                    deviceData.InternalDeviceLogCount = dlc.Data.LogCount;

                //BayCount
                var bc = SafeExecute(usbDevice, x => x.GetDeviceBayCount());
                if (bc.Success == false)
                {
                    SetDataError(deviceSettings, "Bays");

                    //Default to 2 bays, since so many other items depend on this property.
                    deviceSettings.Bays = 2;
                }
                else
                    deviceSettings.Bays = bc.Data;

                //PowerOutputSettings
                var pos = SafeExecute(usbDevice, x => x.GetDevicePowerOutputSettings());
                deviceSettings.PowerOutputSettings = pos.Success ? pos.Data : (DevicePowerOutputSettings)SetDataError(new DevicePowerOutputSettings());

                //ChargingMode
                var cm = SafeExecute(usbDevice, x => x.GetDeviceChargingMode());
                if (cm.Success == false)
                {
                    deviceSettings.ChargingMode = null;
                    SetDataError(deviceSettings, "ChargingMode");
                }
                else
                    deviceSettings.ChargingMode = cm.Data;

                //DischargingMode
                var dm = SafeExecute(usbDevice, x => x.GetDeviceDischargingMode());
                if (dm.Success == false)
                {
                    deviceSettings.DischargingMode = null;
                    SetDataError(deviceSettings, "DischargingMode");
                }
                else
                    deviceSettings.DischargingMode = dm.Data;

                //StandbySettings
                var ss = SafeExecute(usbDevice, x => x.GetDeviceStandbySettings());
                deviceSettings.StandbySettings = ss.Success ? ss.Data : (DeviceStandbySettings)SetDataError(new DeviceStandbySettings());

                //UserInformation
                var userInfo = SafeExecute(usbDevice, x => x.GetDeviceUserInfo());
                deviceSettings.UserInformation = userInfo.Success ? userInfo.Data : (DeviceUserInfo)SetDataError(new DeviceUserInfo());

                //SystemInformation
                var systemInfo = SafeExecute(usbDevice, x => x.GetDeviceSystemInfo());
                deviceSettings.SystemInformation = systemInfo.Success ? systemInfo.Data : (DeviceSystemInfo)SetDataError(new DeviceSystemInfo());

                //AlarmSettings
                var ast = SafeExecute(usbDevice, x => x.GetDeviceAlertSettings());
                deviceSettings.AlertSettings = ast.Success ? ast.Data : (DeviceAlertSettings)SetDataError(new DeviceAlertSettings());

                //BargraphDimming
                var bd = SafeExecute(usbDevice, x => x.GetDeviceBargraphDimming());
                if (bd.Success == false)
                {
                    deviceSettings.BargraphDimming = null;
                    SetDataError(deviceSettings, "BargraphDimming");
                }
                else
                    deviceSettings.BargraphDimming = bd.Data;

                //BatteryStateOfChargeSettings
                var bsoc = SafeExecute(usbDevice, x => x.GetBatteryStateOfChargeSettings());
                deviceSettings.BatteryStateOfChargeSettings = bsoc.Success ? bsoc.Data : (BatteryStateOfChargeSettings)SetDataError(new BatteryStateOfChargeSettings());

                //LoggingInterval
                var li = SafeExecute(usbDevice, x => x.GetDeviceLoggingInterval());
                if (li.Success == false)
                    SetDataError(deviceSettings, "LoggingInterval");
                deviceSettings.LoggingInterval = li.Data;

                //DeviceTime
                var dt = SafeExecute(usbDevice, x => x.GetDeviceTime());
                if (dt.Success == false)
                {
                    deviceSettings.DeviceTime = null;
                    SetDataError(deviceSettings, "DeviceTime");
                }
                else
                    deviceSettings.DeviceTime = dt.Data;

                // Create DeviceBay with all data.
                if (deviceSettings.Bays > 0)
                {
                    List<DeviceBay> bays = new List<DeviceBay>();

                    for (int i = 1; i <= deviceSettings.Bays; i++)
                    {
                        DeviceBay bay = new DeviceBay();
                        bay.Bay = i;
                        bay.IsBatteryPresent = false;

                        BatterySystemStates batterySystemState = BatterySystemStates.Unknown;
                        BatteryStates batteryOpState = BatteryStates.Unknown;

                        // Set the state converting from LTC data. Docks have single LTC chip. 
                        // Chargers have one LTC per bay, only using position 1 of the LTC.
                        switch (device.DeviceType)
                        {
                            case DeviceTypes.Charger:

                                //BatterySystemState
                                var bssc = SafeExecute(usbDevice, x => x.GetLtcData(i - 1)); // One per bay in charger.
                                if (bssc.Success == false)
                                {
                                    batterySystemState = BatterySystemStates.Unknown;
                                    batteryOpState = BatteryStates.Unknown;

                                    bay.IsBatteryPresent = false;
                                    deviceData.SetBatteriesPresent(Batteries.Unknown);
                                    deviceData.SetBatteriesPoweringSystem(Batteries.Unknown);
                                    deviceData.SetBatteriesCharging(Batteries.Unknown);
                                    deviceData.IsExternalPowerInputApplied = null;
                                    deviceData.IsExternalPowerInputNotGood = null;

                                    SetDataError(bay, "IsBatteryPresent");

                                    SetDataError(deviceData, "BatteriesPresent");
                                    SetDataError(deviceData, "BatteriesPresentText");
                                    SetDataError(deviceData, "BatteriesPresentCount");

                                    SetDataError(deviceData, "BatteriesCharging");
                                    SetDataError(deviceData, "BatteriesChargingText");
                                    SetDataError(deviceData, "BatteriesChargingCount");

                                    SetDataError(deviceData, "BatteriesPoweringSystem");
                                    SetDataError(deviceData, "BatteriesPoweringSystemText");
                                    SetDataError(deviceData, "BatteriesPoweringSystemCount");

                                    SetDataError(deviceData, "IsExternalPowerInputApplied");
                                    SetDataError(deviceData, "IsExternalPowerInputNotGood");
                                }
                                else
                                {
                                    batterySystemState = bssc.Data;

                                    if ((batterySystemState & BatterySystemStates.BatteryOnePresent) == BatterySystemStates.BatteryOnePresent)
                                    {
                                        bay.IsBatteryPresent = true;

                                        switch (i)
                                        {
                                            case 1:
                                                deviceData.SetBatteriesPresent(deviceData.BatteriesPresent | Batteries.BatteryOne);
                                                break;
                                            case 2:
                                                deviceData.SetBatteriesPresent(deviceData.BatteriesPresent | Batteries.BatteryTwo);
                                                break;
                                            case 3:
                                                deviceData.SetBatteriesPresent(deviceData.BatteriesPresent | Batteries.BatteryThree);
                                                break;
                                            case 4:
                                                deviceData.SetBatteriesPresent(deviceData.BatteriesPresent | Batteries.BatteryFour);
                                                break;
                                            case 5:
                                                deviceData.SetBatteriesPresent(deviceData.BatteriesPresent | Batteries.BatteryFive);
                                                break;
                                        }

                                        if ((batterySystemState & BatterySystemStates.BatteryOneCharging) == BatterySystemStates.BatteryOneCharging)
                                        {
                                            batteryOpState = BatteryStates.Charging;

                                            switch (i)
                                            {
                                                case 1:
                                                    deviceData.SetBatteriesCharging(deviceData.BatteriesCharging | Batteries.BatteryOne);
                                                    break;
                                                case 2:
                                                    deviceData.SetBatteriesCharging(deviceData.BatteriesCharging | Batteries.BatteryTwo);
                                                    break;
                                                case 3:
                                                    deviceData.SetBatteriesCharging(deviceData.BatteriesCharging | Batteries.BatteryThree);
                                                    break;
                                                case 4:
                                                    deviceData.SetBatteriesCharging(deviceData.BatteriesCharging | Batteries.BatteryFour);
                                                    break;
                                                case 5:
                                                    deviceData.SetBatteriesCharging(deviceData.BatteriesCharging | Batteries.BatteryFive);
                                                    break;
                                            }
                                        }
                                        else if ((batterySystemState & BatterySystemStates.BatteryOnePoweringSystem) == BatterySystemStates.BatteryOnePoweringSystem)
                                        {
                                            batteryOpState = BatteryStates.PoweringSystem;

                                            switch (i)
                                            {
                                                case 1:
                                                    deviceData.SetBatteriesPoweringSystem(deviceData.BatteriesPoweringSystem | Batteries.BatteryOne);
                                                    break;
                                                case 2:
                                                    deviceData.SetBatteriesPoweringSystem(deviceData.BatteriesPoweringSystem | Batteries.BatteryTwo);
                                                    break;
                                                case 3:
                                                    deviceData.SetBatteriesPoweringSystem(deviceData.BatteriesPoweringSystem | Batteries.BatteryThree);
                                                    break;
                                                case 4:
                                                    deviceData.SetBatteriesPoweringSystem(deviceData.BatteriesPoweringSystem | Batteries.BatteryFour);
                                                    break;
                                                case 5:
                                                    deviceData.SetBatteriesPoweringSystem(deviceData.BatteriesPoweringSystem | Batteries.BatteryFive);
                                                    break;
                                            }
                                        }
                                        else if ((batterySystemState & BatterySystemStates.ExternalPowerApplied) == BatterySystemStates.ExternalPowerApplied)
                                        {
                                            batteryOpState = BatteryStates.IdlePluggedIn;
                                        }
                                        else
                                        {
                                            batteryOpState = BatteryStates.Idle;
                                        }
                                    }
                                    else
                                    {
                                        bay.IsBatteryPresent = false;
                                    }

                                    if ((batterySystemState & BatterySystemStates.ExternalPowerApplied) == BatterySystemStates.ExternalPowerApplied)
                                    {
                                        deviceData.IsExternalPowerInputApplied = true;
                                    }
                                    else
                                    {
                                        deviceData.IsExternalPowerInputApplied = false;
                                    }

                                    if ((batterySystemState & BatterySystemStates.ExternalPowerNotGood) == BatterySystemStates.ExternalPowerNotGood)
                                    {
                                        deviceData.IsExternalPowerInputNotGood = true;
                                    }
                                    else
                                    {
                                        deviceData.IsExternalPowerInputNotGood = false;
                                    }
                                }

                                break;
                            case DeviceTypes.Dock:

                                //BatterySystemState
                                var bssd = SafeExecute(usbDevice, x => x.GetLtcData(0)); // Only single LTC chip on Dock.
                                if (bssd.Success == false)
                                {
                                    batterySystemState = BatterySystemStates.Unknown;
                                    batteryOpState = BatteryStates.Unknown;

                                    bay.IsBatteryPresent = false;
                                    deviceData.SetBatteriesPresent(Batteries.Unknown);
                                    deviceData.SetBatteriesPoweringSystem(Batteries.Unknown);
                                    deviceData.SetBatteriesCharging(Batteries.Unknown);
                                    deviceData.IsExternalPowerInputApplied = null;
                                    deviceData.IsExternalPowerInputNotGood = null;

                                    SetDataError(bay, "IsBatteryPresent");

                                    SetDataError(deviceData, "BatteriesPresent");
                                    SetDataError(deviceData, "BatteriesPresentText");
                                    SetDataError(deviceData, "BatteriesPresentCount");

                                    SetDataError(deviceData, "BatteriesCharging");
                                    SetDataError(deviceData, "BatteriesChargingText");
                                    SetDataError(deviceData, "BatteriesChargingCount");

                                    SetDataError(deviceData, "BatteriesPoweringSystem");
                                    SetDataError(deviceData, "BatteriesPoweringSystemText");
                                    SetDataError(deviceData, "BatteriesPoweringSystemCount");

                                    SetDataError(deviceData, "IsExternalPowerInputApplied");
                                    SetDataError(deviceData, "IsExternalPowerInputNotGood");
                                }
                                else
                                {
                                    batterySystemState = bssd.Data;

                                    switch (i)
                                    {
                                        case 1:
                                            if ((batterySystemState & BatterySystemStates.BatteryOnePresent) == BatterySystemStates.BatteryOnePresent)
                                            {
                                                bay.IsBatteryPresent = true;
                                                deviceData.SetBatteriesPresent(deviceData.BatteriesPresent | Batteries.BatteryOne);

                                                if ((batterySystemState & BatterySystemStates.BatteryOneCharging) == BatterySystemStates.BatteryOneCharging)
                                                {
                                                    batteryOpState = BatteryStates.Charging;
                                                    deviceData.SetBatteriesCharging(deviceData.BatteriesCharging | Batteries.BatteryOne);
                                                }
                                                else if ((batterySystemState & BatterySystemStates.BatteryOnePoweringSystem) == BatterySystemStates.BatteryOnePoweringSystem)
                                                {
                                                    batteryOpState = BatteryStates.PoweringSystem;
                                                    deviceData.SetBatteriesPoweringSystem(deviceData.BatteriesPoweringSystem | Batteries.BatteryOne);
                                                }
                                                else if ((batterySystemState & BatterySystemStates.ExternalPowerApplied) == BatterySystemStates.ExternalPowerApplied)
                                                {
                                                    batteryOpState = BatteryStates.IdlePluggedIn;
                                                }
                                                else
                                                {
                                                    batteryOpState = BatteryStates.Idle;
                                                }
                                            }
                                            else
                                            {
                                                bay.IsBatteryPresent = false;
                                            }

                                            break;
                                        case 2:
                                            if ((batterySystemState & BatterySystemStates.BatteryTwoPresent) == BatterySystemStates.BatteryTwoPresent)
                                            {
                                                bay.IsBatteryPresent = true;
                                                deviceData.SetBatteriesPresent(deviceData.BatteriesPresent | Batteries.BatteryTwo);

                                                if ((batterySystemState & BatterySystemStates.BatteryTwoCharging) == BatterySystemStates.BatteryTwoCharging)
                                                {
                                                    batteryOpState = BatteryStates.Charging;
                                                    deviceData.SetBatteriesCharging(deviceData.BatteriesCharging | Batteries.BatteryTwo);
                                                }
                                                else if ((batterySystemState & BatterySystemStates.BatteryTwoPoweringSystem) == BatterySystemStates.BatteryTwoPoweringSystem)
                                                {
                                                    batteryOpState = BatteryStates.PoweringSystem;
                                                    deviceData.SetBatteriesPoweringSystem(deviceData.BatteriesPoweringSystem | Batteries.BatteryTwo);
                                                }
                                                else if ((batterySystemState & BatterySystemStates.ExternalPowerApplied) == BatterySystemStates.ExternalPowerApplied)
                                                {
                                                    batteryOpState = BatteryStates.IdlePluggedIn;
                                                }
                                                else
                                                {
                                                    batteryOpState = BatteryStates.Idle;
                                                }
                                            }
                                            else
                                            {
                                                bay.IsBatteryPresent = false;
                                            }

                                            break;
                                    }

                                    if ((batterySystemState & BatterySystemStates.ExternalPowerApplied) == BatterySystemStates.ExternalPowerApplied)
                                    {
                                        deviceData.IsExternalPowerInputApplied = true;
                                    }
                                    else
                                    {
                                        deviceData.IsExternalPowerInputApplied = false;
                                    }

                                    if ((batterySystemState & BatterySystemStates.ExternalPowerNotGood) == BatterySystemStates.ExternalPowerNotGood)
                                    {
                                        deviceData.IsExternalPowerInputNotGood = true;
                                    }
                                    else
                                    {
                                        deviceData.IsExternalPowerInputNotGood = false;
                                    }
                                }

                                break;
                            default:
                                throw new InvalidOperationException("Unsupported device type.");
                                break;
                        }

                        // Obtain battery data if it's attached.
                        if (bay.IsBatteryPresent)
                        {
                            bay.Battery = new Battery();
                            bay.Battery.AgentBatteryLog = new AgentBatteryLog();
                            bay.Battery.AgentBatteryLog.Timestamp = timestamp;
                            bay.Battery.AgentBatteryLog.Status = batteryOpState;                                    // Assign battery state.
                            bay.Battery.AgentBatteryLog.StatusText = EnumHelper.GetFriendlyText(batteryOpState);    // Assign battery status text for display/analytics.
                            bay.Battery.AgentBatteryLog.Bay = bay.Bay;
                            bay.Battery.AgentBatteryLog.DeviceSerialNumber = device.SerialNumber;

                            //OperatingData
                            var bop = SafeExecute(usbDevice, x => x.GetBatteryOperatingData(i));
                            if (bop.Success == false)
                            {
                                bay.Battery.AgentBatteryLog.OperatingData = (BatteryOperatingData)SetDataError(new BatteryOperatingData());
                                bay.Battery.AgentBatteryLog.OperatingData.BatteryOperatingStatus = (BatteryOperatingStatus)SetDataError(new BatteryOperatingStatus());
                            }
                            else
                                bay.Battery.AgentBatteryLog.OperatingData = bop.Data;

                            //SlowChangingDataA
                            var bsda = SafeExecute(usbDevice, x => x.GetBatterySlowChangingDataA(i));
                            bay.Battery.AgentBatteryLog.SlowChangingDataA = bsda.Success ? bsda.Data : (BatterySlowChangingDataA)SetDataError(new BatterySlowChangingDataA());

                            //SlowChangingDataB
                            var bsdb = SafeExecute(usbDevice, x => x.GetBatterySlowChangingDataB(i));
                            bay.Battery.AgentBatteryLog.SlowChangingDataB = bsdb.Success ? bsdb.Data : (BatterySlowChangingDataB)SetDataError(new BatterySlowChangingDataB());

                            if (bsdb.Success == false)
                            {
                                bay.Battery.AgentBatteryLog.SlowChangingDataB = (BatterySlowChangingDataB)SetDataError(new BatterySlowChangingDataB());
                                bay.Battery.AgentBatteryLog.SlowChangingDataB.DisplayBoardStatus = (BatteryDisplayBoardStatus)SetDataError(new BatteryDisplayBoardStatus());
                            }
                            else
                                bay.Battery.AgentBatteryLog.SlowChangingDataB = bsdb.Data;

                            //BatteryLogCount
                            var blc = SafeExecute(usbDevice, x => x.GetBatteryLogIndices(i));
                            if (blc.Success == false)
                            {
                                bay.Battery.AgentBatteryLog.InternalBatteryLogCount = null;
                                SetDataError(bay.Battery.AgentBatteryLog, "BatteryLogCount");
                            }
                            else
                                bay.Battery.AgentBatteryLog.InternalBatteryLogCount = blc.Data.LogCount;

                            // Add battery calculated values.
                            bay.Battery.AgentBatteryLog.TimeEstimate = CalculateBatteryTimeEstimates(bay.Battery.AgentBatteryLog, deviceSettings.BatteryStateOfChargeSettings.PercentageCutOff);

                            bay.Battery.BatterySettings = new BatterySettings();
                            bay.Battery.BatterySettings.Timestamp = timestamp;
                            bay.Battery.BatterySettings.Bay = bay.Bay;
                            bay.Battery.BatterySettings.DeviceSerialNumber = device.SerialNumber;

                            //OemIdentifier
                            var boem = SafeExecute(usbDevice, x => x.GetBatteryOemIdentifier(i));
                            if (boem.Success == false)
                                SetDataError(bay.Battery.BatterySettings, "OemIdentifier");
                            bay.Battery.BatterySettings.OemIdentifier = boem.Data;

                            //ServiceSettings
                            var bss = SafeExecute(usbDevice, x => x.GetBatteryServiceSettings(i));
                            bay.Battery.BatterySettings.ServiceSettings = bss.Success ? bss.Data : (BatteryServiceSettings)SetDataError(new BatteryServiceSettings());

                            //BatteryConstantData
                            var bcd = SafeExecute(usbDevice, x => x.GetBatteryConstantData(i));
                            if (bcd.Success == false)
                            {
                                bcd.Data = new BatteryConstantData();
                                SetDataError(bay.Battery, "DesignCapacity");
                                SetDataError(bay.Battery, "DesignVoltage");
                                SetDataError(bay.Battery, "SerialNumberCode");
                                SetDataError(bay.Battery, "SerialNumber");
                                SetDataError(bay.Battery, "FirmwareVersion");
                                SetDataError(bay.Battery, "BatteryConfiguration");
                                SetDataError(bay.Battery, "BatteryPackFirmwareVersion");
                                SetDataError(bay.Battery, "BatteryChemistry");
                                SetDataError(bay.Battery, "BatteryTechnology");

                                SetDataError(bay.Battery.BatterySettings, "DateOfManufacture");
                            }
                            bay.Battery.DesignCapacity = bcd.Data.DesignCapacity;
                            bay.Battery.DesignVoltage = bcd.Data.DesignVoltage;
                            bay.Battery.SerialNumberCode = bcd.Data.SerialNumberCode;
                            bay.Battery.SerialNumber = bcd.Data.SerialNumber;
                            bay.Battery.FirmwareVersion = bcd.Data.FirmwareVersion;
                            bay.Battery.BatteryConfiguration = bcd.Data.BatteryConfiguration;
                            bay.Battery.BatteryPackFirmwareVersion = bcd.Data.BatteryPackFirmwareVersion;
                            bay.Battery.BatteryChemistry = bcd.Data.BatteryChemistry;
                            bay.Battery.BatteryTechnology = bcd.Data.BatteryTechnology;

                            bay.Battery.BatterySettings.DateOfManufacture = bcd.Data.DateOfManufacture;

                            // Serial and DateOfManufacture are critical, set error if null.
                            if (bay.Battery.SerialNumberCode == null || bay.Battery.SerialNumberCode == 0 || string.IsNullOrWhiteSpace(bay.Battery.SerialNumber))
                            {
                                SetDataError(bay.Battery, "SerialNumberCode");
                                SetDataError(bay.Battery, "SerialNumber");
                            }

                            if (bay.Battery.BatterySettings.DateOfManufacture == null)
                                SetDataError(bay.Battery.BatterySettings, "DateOfManufacture");
                        }

                        bays.Add(bay);
                    }

                    deviceData.BayData = bays.ToList();
                }

                // Add calculated values. Call after all info has been gathered.
                // Device capacity.
                deviceData.DeviceCapacity = CalculateDeviceCapacity(deviceData.BayData);

                // Device runtime.
                deviceData.TimeEstimate = CalculateDeviceRuntime(deviceData, deviceSettings);

                device.AgentDeviceLog = deviceData;
                device.DeviceSettings = deviceSettings;

                // Device log.
                int logTimeToleranceSeconds = 60;

                // If log is too old, move to latest log and only include if it's within tolerated time difference between present and log time.
                var log = SafeExecute(usbDevice, x => x.GetUnreadDeviceLog(false));
                if (log.Success && log.Data != null)
                {
                    if (Math.Abs(log.Data.Timestamp.Subtract(timestamp).TotalSeconds) <= logTimeToleranceSeconds)
                        device.InternalDeviceLog = log.Data; // No need to set error for log as there might not be new log(s).
                    else
                    {
                        var latestLog = SafeExecute(usbDevice, x => x.GetUnreadDeviceLog(true));

                        if (latestLog.Success && latestLog.Data != null && Math.Abs(latestLog.Data.Timestamp.Subtract(timestamp).TotalSeconds) <= logTimeToleranceSeconds)
                            device.InternalDeviceLog = latestLog.Data; // No need to set error for log as there might not be new log(s).
                    }
                }

                return device;
            }
            catch (Exception ex)
            {
                string message = "Error obtaining Device data.";
                _logger.Error(ex, message);

                throw new DeviceException(message, ex);
            }
        }

        private int CalculateDeviceCapacity(IEnumerable<DeviceBay> bays)
        {
            if (bays == null || bays.Count() == 0)
                return 0;

            int totalBatteryCapacity = 0;

            foreach (var bay in bays)
            {
                if (bay.Battery != null)
                {
                    totalBatteryCapacity += bay.Battery.AgentBatteryLog.SlowChangingDataB.DisplayBoardStatus.PerceivedStateOfCharge;
                }
            }

            return totalBatteryCapacity / bays.Count();
        }

        /// <summary>
        /// Device runtime in seconds.
        /// </summary>
        /// <param name="data"></param>
        /// <param name="settings"></param>
        /// <returns></returns>
        private DeviceTimeEstimate CalculateDeviceRuntime(AgentDeviceLog data, DeviceSettings settings)
        {
            try
            {
                // No need to calculate if no batteries are present.
                if (data.BatteriesPresent == Batteries.None)
                    return new DeviceTimeEstimate(0, DeviceTimeEstimateModes.NoBattery);

                if (data.IsExternalPowerInputApplied == true)
                {
                    // Device has external power input.
                    double totalRemainingPower = 0;
                    int totalRelativeStateOfCharge = 0;
                    int totalPerceivedStateOfCharge = 0;
                    double outputPower = data.PowerOutput.Power;

                    // No power output, would cause division by 0 if tried to calculate.
                    if (outputPower == 0)
                        return new DeviceTimeEstimate(0, DeviceTimeEstimateModes.NoPowerOutput);

                    foreach (var bay in data.BayData)
                    {
                        if (bay.Battery != null && bay.Battery.AgentBatteryLog != null && bay.Battery.AgentBatteryLog.OperatingData != null)
                        {
                            totalRemainingPower += bay.Battery.AgentBatteryLog.SlowChangingDataA.RemainingCapacity * bay.Battery.AgentBatteryLog.OperatingData.Voltage;
                            totalRelativeStateOfCharge += bay.Battery.AgentBatteryLog.SlowChangingDataA.RelativeStateOfCharge;
                            totalPerceivedStateOfCharge += bay.Battery.AgentBatteryLog.SlowChangingDataB.DisplayBoardStatus.PerceivedStateOfCharge;
                        }
                    }

                    double time = TimeSpan.FromHours(((totalRemainingPower / outputPower) / totalRelativeStateOfCharge) * totalPerceivedStateOfCharge - 0.05).TotalSeconds; // Deduct 3 minutes.

                    return new DeviceTimeEstimate(time, DeviceTimeEstimateModes.OnExternalPower);
                }
                else
                {
                    // Device on battery power.
                    double totalRemainingCapacity = 0;
                    double totalCalculatedCapacity = 0;
                    double totalAverageCurrent = 0;

                    foreach (var bay in data.BayData)
                    {
                        if (bay.Battery != null && bay.Battery.AgentBatteryLog != null && bay.Battery.AgentBatteryLog.OperatingData != null)
                        {
                            totalRemainingCapacity += bay.Battery.AgentBatteryLog.SlowChangingDataA.RemainingCapacity;
                            totalCalculatedCapacity += bay.Battery.AgentBatteryLog.SlowChangingDataA.CalculatedCapacity;
                            totalAverageCurrent += Math.Abs(bay.Battery.AgentBatteryLog.OperatingData.AverageCurrent);
                        }
                    }

                    var timeToFullDischargeInHours = (totalRemainingCapacity - totalCalculatedCapacity * ((settings.BatteryStateOfChargeSettings.PercentageCutOff + 1) / 100.0)) / totalAverageCurrent;
                    double time = TimeSpan.FromHours(timeToFullDischargeInHours - 0.05).TotalSeconds; // Deduct 3 minutes.

                    return new DeviceTimeEstimate(time, DeviceTimeEstimateModes.OnBatteryPower);
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error calculating Device runtime.");
                return null;
            }
        }

        /// <summary>
        /// Calculates time in seconds for 1) if charging, time to full charge,
        /// and 2) else, time to full discharge.
        /// </summary>
        /// <param name="deviceBsocPercentageCutoff"></param>
        /// <returns></returns>
        public BatteryTimeEstimate CalculateBatteryTimeEstimates(AgentBatteryLog data, int deviceBsocPercentageCutoff)
        {
            try
            {
                if (data.Status == BatteryStates.Charging)
                {
                    // Battery is charging.
                    var timeToFullChargeInHours = (data.SlowChangingDataA.CalculatedCapacity - data.SlowChangingDataA.RemainingCapacity) / Math.Abs(data.OperatingData.AverageCurrent);
                    var time = TimeSpan.FromHours(timeToFullChargeInHours);

                    return new BatteryTimeEstimate(time.TotalSeconds, BatteryTimeEstimateModes.Charging);
                }
                else
                {
                    // Battery is discharging.
                    var timeToFullDischargeInHours = (data.SlowChangingDataA.RemainingCapacity - data.SlowChangingDataA.CalculatedCapacity * ((deviceBsocPercentageCutoff + 1) / 100.0)) / Math.Abs(data.OperatingData.AverageCurrent);
                    var time = TimeSpan.FromHours(timeToFullDischargeInHours);

                    return new BatteryTimeEstimate(time.TotalSeconds, BatteryTimeEstimateModes.Discharging);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
