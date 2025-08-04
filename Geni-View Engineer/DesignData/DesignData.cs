// Only for design purposes. Not to be included in release.
#if DEBUG

using GeniView.Data.Hardware;
using GeniView.Engineer.GeniViewAgentCommunicationService;
using GeniView.Engineer.Model;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GeniView.Engineer.DesignData
{
    public static class DeviceDesignData
    {
        public static Device Device
        {
            get
            {
                return new Device()
                {
                    DevicePath = "Device path",
                    DeviceType = DeviceTypes.Dock,
                    Manufacturer = "Bytec",
                    ProductName = "Nerio Dock",
                    IsOpen = true,
                    FirmwareVersion = "DOCK 1.11",
                    SerialNumber = "ABCD12345",

                    AgentDeviceLog = new AgentDeviceLog()
                    {
                        BayData = new List<DeviceBay>()
                        {
                            new DeviceBay()
                            {
                                Bay =1,
                                Battery = new Battery()
                                {
                                    FirmwareVersion = 12345,
                                    SerialNumberCode = 12345678,
                                    DesignCapacity = 30000,
                                    DesignVoltage = 23000,
                                    BatteryChemistry = 3,
                                    BatteryTechnology = "LiP",
                                    BatterySettings = BatterySettings(),
                                    AgentBatteryLog = AgentBatteryLog()
                                },
                                IsBatteryPresent = true
                            },

                            new DeviceBay()
                            {
                                Bay =1,
                                Battery = new Battery()
                                {
                                    FirmwareVersion = 54321,
                                    SerialNumberCode = 12345678,
                                    DesignCapacity = 30000,
                                    DesignVoltage = 23000,
                                    BatteryChemistry = 3,
                                    BatteryTechnology = "LiP",
                                    BatteryConfiguration = 1234,
                                    BatteryPackFirmwareVersion = 213,
                                    BatterySettings = BatterySettings(),
                                    AgentBatteryLog = AgentBatteryLog()
                                },
                                IsBatteryPresent = true
                            },
                        },

                        PowerInput = new DevicePower() { Current = 5000, Voltage = 28000 },
                        PowerOutput = new DevicePower() { Current = 20, Voltage = 25 },
                        Status = new DeviceStatus((int)DeviceStates.BatteryOneFailedEncryption, 100),
                        IsExternalPowerInputApplied = true,
                        IsExternalPowerInputNotGood = false,
                        BatteriesCharging = Batteries.BatteryOne | Batteries.BatteryTwo,
                        BatteriesPoweringSystem = Batteries.BatteryThree,
                        BatteriesPresent = Batteries.BatteryFour | Batteries.BatteryFive,
                        InternalDeviceLogCount = 432
                    },

                    DeviceSettings = new DeviceSettings()
                    {
                        AlertSettings = new DeviceAlertSettings(),
                        Bays = 2,
                        BargraphDimming = false,
                        ChargingMode = ChargingDischargingModes.Parallel,
                        DischargingMode = ChargingDischargingModes.Sequential,
                        UserInformation = new DeviceUserInfo() { Name = "User Name" },
                        SystemInformation = new DeviceSystemInfo() { SystemPartNumber = "System Part No.", SystemSerialNumber = "System SN", SlaveSerialNumber = "Slave SN" },
                        StandbySettings = new DeviceStandbySettings() { Current = 100, Time = 10, StandbyOnExternalPowerInput = true },
                        PowerOutputSettings = new DevicePowerOutputSettings() { Voltage = 26000, Power = 150000, Trim = 100, PotValue = 200 },
                        BatteryStateOfChargeSettings = new BatteryStateOfChargeSettings() { PercentageCutOff = 100, VoltageCutOff = 200 },
                        LoggingInterval = 5,
                        DeviceTime = DateTime.Now
                    }
                };
            }
        }

        private static BatterySettings BatterySettings()
        {
            return new BatterySettings()
            {
                OemIdentifier = 12345,
                DateOfManufacture = DateTime.Now,
                ServiceSettings = new BatteryServiceSettings() { ServiceInterval = 1200, ServiceCycleCount = 100 }
            };
        }

        private static AgentBatteryLog AgentBatteryLog()
        {
            return new AgentBatteryLog()
            {
                Bay = 2,
                OperatingData = new BatteryOperatingData()
                {
                    Voltage = 28000,
                    Current = 300,
                    AverageCurrent = 30,
                    CycleCount = 200,
                    BatteryOperatingStatus = new BatteryOperatingStatus()
                    {
                        StatusBRaw = (int)(BatteryOperatingStatesB.PowerMuxOff | BatteryOperatingStatesB.DischargeRequired),
                        StatusARaw = (int)(BatteryOperatingStatesA.TerminateCharge | BatteryOperatingStatesA.OverTemperature)
                    }
                },
                SlowChangingDataA = new BatterySlowChangingDataA()
                {
                    AbsoluteStateOfCharge = 20,
                    CalculatedCapacity = 98,
                    EndOfLifeCapacity = 50,
                    DischargeCapacity = 1000,
                    RelativeStateOfCharge = 99,
                    RemainingCapacity = 11000
                },
                SlowChangingDataB = new BatterySlowChangingDataB()
                {
                    PassedCharge = 10,
                    BatteryInternalTemperature = 100,
                    AverageTimeToEmpty = 20,
                    AverageTimeToFull = 40,
                    AvailableEnergy = 34,
                    AvailablePower = 200,
                    DisplayBoardTemperature = 90,
                    DisplayBoardStatus = new BatteryDisplayBoardStatus()
                    {
                        ActiveLEDs = 2,
                        ChargeMode = FuelGaugeChargeModes.UPSModeOne,
                        IsDisplayFlashing = true,
                        IsDisplayRed = false,
                        PerceivedStateOfCharge = 90,
                        StatusRaw = 1000
                    },
                    LifeTime = 200
                },
                InternalBatteryLogCount = 1234
            };
        }
    }

    public static class DeviceDataRepositoryStatsDesignData
    {
        public static DeviceDataRepositoryStats DeviceDataRepositoryStats
        {
            get
            {
                return new DeviceDataRepositoryStats()
                {
                    LoggedDeviceCount = 20,
                    LoggedBatteryCount = 50,
                    TotalAgentDeviceLogsCount = 100000,
                    TotalInternalDeviceLogsCount = 200,
                    TotalAgentBatteryLogsCount = 50000,
                    TotalInternalBatteryLogsCount = 6000,
                    OldestAgentDeviceLogDate = DateTime.Now.AddDays(-1000),
                    NewestAgentDeviceLogDate = DateTime.Now.AddDays(-1),
                    OldestInternalDeviceLogDate = DateTime.Now.AddDays(-200),
                    NewestInternalDeviceLogDate = DateTime.Now.AddDays(-2),
                    OldestAgentBatteryLogDate = DateTime.Now.AddDays(-600),
                    NewestAgentBatteryLogDate = DateTime.Now,
                    OldestInternalBatteryLogDate = DateTime.Now.AddDays(-400),
                    NewestInternalBatteryLogDate = DateTime.Now.AddDays(-4),
                    AgentDeviceDataLoggingEnabled = true,
                    AgentDeviceDataLoggingIntervalSeconds = 60,
                    InternalDeviceLogRetrievalEnabled = false,
                    InternalDeviceLogRetrievalIntervalMinutes = 5,
                    LogFileSizeKiloBytes = Int32.MaxValue,
                };
            }
        }
    }

    public static class ApplicationEventServiceDesignData
    {
        public static ObservableCollection<ApplicationEvent> ApplicationEvents
        {
            get
            {
                return new ObservableCollection<ApplicationEvent>()
                {
                    new ApplicationEvent()
                    {
                        EventType = NotificationTypes.Critical,
                        EventMessage = "Critical error event",
                        EventTime = DateTime.Now.AddHours(-2)
                    },

                    new ApplicationEvent()
                    {
                        EventType = NotificationTypes.Information,
                        EventMessage = "Information event",
                        EventTime = DateTime.Now.AddHours(-1)
                    },

                    new ApplicationEvent()
                    {
                        EventType = NotificationTypes.Warning,
                        EventMessage = "Warning event",
                        EventTime = DateTime.Now
                    }
                };
            }
        }

    }
}

#endif
