namespace GeniView.Engineer.Model
{
    public class DeviceSecurityTokens
    {
        //public static readonly string SetDeviceFactoryParameters = "7E2B";

        //public static readonly string SetBatteryOemIdentifier = "6FAB";

        //public static readonly string SetBatterySerialNumber = "6FAB";

        //public static readonly string SetBatteryDateOfManufacture = "6FAB";

#if ENGINEER

        public static readonly string SetDeviceBayCount = "3AE1";

        public static readonly string SetDeviceChargingMode = "9FC2";

        public static readonly string SetDeviceDischargingMode = "EA7B";

        public static readonly string SetDeviceLoggingInterval = "A82E";

        public static readonly string SaveDeviceFactoryDefaults = "D34F";

        public static readonly string EraseBatteryLogs = "ACEA";

        public static readonly string EraseDeviceLogs = "93BA";

#endif

        public static readonly string ResetDevice = "D35F";
    }
}
