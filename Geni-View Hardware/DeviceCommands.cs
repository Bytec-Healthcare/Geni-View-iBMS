using GeniView.Data;
using GeniView.Data.Hardware;
using NLog;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;

namespace GeniView.Hardware
{
    public class DeviceCommands
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private const char REPORT_ID = '\0';
        private const char COMMAND_TERMINATOR = '\r';
        private readonly char[] COMMAND_DELIMITERS = new char[] { ' ', ',' };

        // Error messages
        private const string ERROR_INVALID_DATA = "Device returned invalid data.";
        private const string ERROR_INVALID_BAY = "Non-existing battery bay specified.";
        private const string ERROR_COMMAND_NOTSUPPORTED = "This command is not supported on current device.";
        private const string ERROR_INVALID_COMMAND = "Command is not recognized or has a syntax error.";

        private const string SECURITY_TOKEN_REPLACEMENT = "TOKEN";

        private UsbDevice _device;
        private int _bayCount = 0;

        // Used for caching command results that are static/do not change frequently
        private ConcurrentDictionary<string, object> _dataCache = new ConcurrentDictionary<string, object>();
        private readonly HashSet<string> _unsupportedLogIndexCommands = new HashSet<string>();

        private enum BatteryRegisters
        {
            DateOfManufacture = 0x1B,
            SerialNumberLowWord = 0x1C,
            SerialNumberHighWord = 0x03,
            OemIdentifier = 0x42
        }

        internal DeviceCommands(UsbDevice device)
        {
            this._device = device;
        }

        private void CheckDeviceBayArgument(int bay)
        {
            if (bay < 1 && bay > BayCount)
                throw new ArgumentOutOfRangeException(ERROR_INVALID_BAY);
        }

        private int BayCount
        {
            get
            {
                // If current value is 0, retrieve the value.
                if (_bayCount == 0)
                    _bayCount = GetDeviceBayCount();

                return _bayCount;
            }
        }

        /// <summary>
        /// While a log download is walking onboard memory, the one-second
        /// reading must not send its own log command on the same link.
        /// </summary>
        public bool SuspendUnreadLogPolling { get; set; }

        public string[] ExecuteCommand(string command, out string readData, bool ignoreDeviceErrorCharacter = false, string securityTokenToHide = null)
        {
            string fullCommand = REPORT_ID + command + COMMAND_TERMINATOR;

#if !DEBUG
            // Warning, this will cause a lot of logs.
            _logger.Debug("Command: " + (securityTokenToHide == null ? command : command.Replace(securityTokenToHide, SECURITY_TOKEN_REPLACEMENT)));
#endif

            // Send the command and read the response. DeviceException is thrown if it fails.
            readData = _device.WriteAndReadData(fullCommand);

#if !DEBUG
            // Warning, this will cause a lot of logs.
            _logger.Debug("Response: " + (securityTokenToHide == null ? readData : readData.Replace(securityTokenToHide, SECURITY_TOKEN_REPLACEMENT)));
#endif

            if (readData != null && readData.StartsWith(command))
            {
                // Device returning 'U' means invalid command or syntax.
                // We need to suppress this for USER info strings as they may contain legitimate 'U' characters.
                if (ignoreDeviceErrorCharacter == false)
                {
                    if (readData.StartsWith(command + " U"))
                        throw new DeviceException(ERROR_INVALID_COMMAND + " Command: " + (securityTokenToHide == null ? command : command.Replace(securityTokenToHide, SECURITY_TOKEN_REPLACEMENT))
                            + ", Response: " + (securityTokenToHide == null ? readData : readData.Replace(securityTokenToHide, SECURITY_TOKEN_REPLACEMENT)));
                }

                string[] dataSegments = readData.TrimEnd(',').Split(COMMAND_DELIMITERS);

                return dataSegments;
            }
            else
            {
                _logger.Error("Device did not return an expected response.");

                // A reply that starts with R is another command's answer, not a dead link.
                // Closing and reopening here sends a new command and makes the next read
                // pick up that reply, so the live values keep dropping out and coming back.
                bool shiftedReply = readData != null && readData.StartsWith("R");
                if (shiftedReply == false)
                {
                    try
                    {
                        // Get reset setting from app settings. Need to make sure we can read the value.
                        var settings = (ClientSettingsSection)ConfigurationManager.GetSection("userSettings/GeniView.Hardware.Service.Properties.Settings");
                        string resetText = settings.Settings.Get("DeviceCommunicationErrorResetEnabled").Value.ValueXml.InnerText;
                        var resetSetting = bool.Parse(resetText.Trim());

                        // 0 means disabled.
                        if (resetSetting)
                        {
                            var result = this._device.Reset();
                            _logger.Warn("Resetting Device communication {0}", (result ? "succeeded." : "failed."));
                        }
                    }
                    catch (Exception)
                    {
                        // To be safe that we can read the property value always even when namespace changes.
                        throw new InvalidOperationException("DeviceCommunicationErrorResetEnabled must be set");
                    }
                }

                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + (securityTokenToHide == null ? command : command.Replace(securityTokenToHide, SECURITY_TOKEN_REPLACEMENT))
                            + ", Response: " + (securityTokenToHide == null ? readData : readData.Replace(securityTokenToHide, SECURITY_TOKEN_REPLACEMENT)));
            }
        }

        #region Command Protocol - Operational Information

        /// <summary>
        /// Gets the dock/charger firmware version and the serial number.
        /// </summary>
        /// <returns>DeviceInfo class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public DeviceInfo GetDeviceInfo()
        {
            // Get from cache if available.
            DeviceInfo data = GetFromCache(nameof(DeviceInfo)) as DeviceInfo;
            if (data != null)
                return data;

            string command = "R01";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 5)
            {
                try
                {
                    data = new DeviceInfo()
                    {
                        FirmwareVersion = dataSegments[1] + " " + dataSegments[2],
                        SerialNumber = dataSegments[3],
                        OemIdentifier = ushort.Parse(dataSegments[4], System.Globalization.NumberStyles.HexNumber)
                    };

                    // Add to cache.
                    AddToCache(nameof(DeviceInfo), data);

                    return data;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the OEM identifier from a battery.
        /// </summary>
        /// <param name="bay">Device bay the battery is attached to.</param>
        /// <returns>OEM identifier.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public ushort GetBatteryOemIdentifier(int bay)
        {
            // Check arguments.
            CheckDeviceBayArgument(bay);

            string command = "R02" + bay.ToString("X");
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 2)
            {
                try
                {
                    return ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber);
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the dock/charger status.
        /// </summary>
        /// <returns>Device status class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public DeviceStatus GetDeviceStatus()
        {
            string command = "R03";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 3)
            {
                try
                {
                    return new DeviceStatus(ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber),
                        short.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber));
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        #region R04 - Battery Temperature
        // NOTE: This command is redundant since the BatteryInternalTemperature reported in R09 is identical to this.

        ///// <summary>
        ///// Gets the temperature of the battery.
        ///// </summary>
        ///// <param name="bay">Device bay the battery is attached to.</param>
        ///// <returns>Temperature in degrees Celsius.</returns>
        ///// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        ///// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        ///// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        ///// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        //public int GetBatteryTemperature(int bay)
        //{
        //    // Check arguments.
        //    CheckDeviceBayArgument(bay);

        //    string command = "R04" + bay.ToString("X");
        //    string fullCommand;
        //    string readData;

        //    string[] dataSegments = ExecuteCommand(command, out fullCommand, out readData);

        //    // Check to make sure the return values match the Bytec comm spec.
        //    if (dataSegments.Count() == 2)
        //    {
        //        try
        //        {
        //            return short.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber);
        //        }
        //        catch
        //        {
        //            throw new DeviceException(ERROR_INVALID_DATA + " Command: " + fullCommand + ", Response: " + readData);
        //        }
        //    }
        //    else
        //    {
        //        throw new DeviceException(ERROR_INVALID_DATA + " Command: " + fullCommand + ", Response: " + readData);
        //    }
        //}

        #endregion

        /// <summary>
        /// Gets the dock/charger power input.
        /// </summary>
        /// <returns>DevicePowerInput class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public DevicePower GetDevicePowerInput()
        {
            string command = "R05";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 3)
            {
                try
                {
                    return new DevicePower()
                    {
                        Voltage = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mV -> V
                        Current = ushort.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber) / 1000.00 // Convert mA -> A
                    };
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the variable data for the battery.
        /// </summary>
        /// <param name="bay">Device bay the battery is attached to.</param>
        /// <returns>BatteryOperatingData class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public BatteryOperatingData GetBatteryOperatingData(int bay)
        {
            // Check arguments.
            CheckDeviceBayArgument(bay);

            string command = "R06" + bay.ToString("X");
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 7)
            {
                try
                {
                    return new BatteryOperatingData()
                    {
                        Voltage = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert to mV -> V
                        Current = short.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mA -> A
                        AverageCurrent = short.Parse(dataSegments[3], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mA -> A
                        CycleCount = ushort.Parse(dataSegments[4], System.Globalization.NumberStyles.HexNumber),

                        BatteryOperatingStatus = new BatteryOperatingStatus(ushort.Parse(dataSegments[5], System.Globalization.NumberStyles.HexNumber) & 0xF8FF, // Clear bits 8-10 that contain battery bay position.
                                                                            ushort.Parse(dataSegments[6], System.Globalization.NumberStyles.HexNumber))
                    };
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the constant data for a battery.
        /// </summary>
        /// <param name="bay">Device bay the battery is attached to.</param>
        /// <returns>BatteryConstaintData class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public BatteryConstantData GetBatteryConstantData(int bay)
        {
            // Check arguments.
            CheckDeviceBayArgument(bay);

            string command = "R07" + bay.ToString("X");
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 10)
            {
                try
                {
                    return new BatteryConstantData()
                    {
                        DateOfManufacture = DeviceDataHelpers.BatteryDateToDateTime(ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber)),
                        DesignCapacity = ushort.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mAh -> Ah
                        DesignVoltage = ushort.Parse(dataSegments[3], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mV -> V
                        SerialNumberCode = uint.Parse(dataSegments[4], System.Globalization.NumberStyles.HexNumber),
                        SerialNumber = DataHelpers.BatterySerialNumberCodeToSerialNumber(uint.Parse(dataSegments[4], System.Globalization.NumberStyles.HexNumber)), // Parse SN to text
                        FirmwareVersion = ushort.Parse(dataSegments[5], System.Globalization.NumberStyles.HexNumber),
                        BatteryConfiguration = ushort.Parse(dataSegments[6], System.Globalization.NumberStyles.HexNumber),
                        BatteryPackFirmwareVersion = ushort.Parse(dataSegments[7], System.Globalization.NumberStyles.HexNumber),
                        BatteryChemistry = ushort.Parse(dataSegments[8], System.Globalization.NumberStyles.HexNumber),
                        BatteryTechnology = dataSegments[9],
                    };
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the slowly changing data for a battery.
        /// </summary>
        /// <param name="bay">Device bay the battery is attached to.</param>
        /// <returns>BatterySlowChangingDataA class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public BatterySlowChangingDataA GetBatterySlowChangingDataA(int bay)
        {
            // Check arguments.
            CheckDeviceBayArgument(bay);

            string command = "R08" + bay.ToString("X");
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 7)
            {
                try
                {
                    return new BatterySlowChangingDataA()
                    {
                        RelativeStateOfCharge = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber),
                        AbsoluteStateOfCharge = ushort.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber),
                        RemainingCapacity = ushort.Parse(dataSegments[3], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mAh -> Ah
                        EndOfLifeCapacity = ushort.Parse(dataSegments[4], System.Globalization.NumberStyles.HexNumber),
                        DischargeCapacity = ushort.Parse(dataSegments[5], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mAh -> Ah
                        CalculatedCapacity = ushort.Parse(dataSegments[6], System.Globalization.NumberStyles.HexNumber) / 1000.00 // Convert mAh -> Ah
                    };
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the slowly changing data for a battery.
        /// </summary>
        /// <param name="bay">Device bay the battery is attached to.</param>
        /// <returns>BatterySlowChangingDataB class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public BatterySlowChangingDataB GetBatterySlowChangingDataB(int bay)
        {
            // Check arguments.
            CheckDeviceBayArgument(bay);

            string command = "R09" + bay.ToString("X");
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 10)
            {
                try
                {
                    return new BatterySlowChangingDataB()
                    {
                        PassedCharge = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mAh -> Ah
                        BatteryInternalTemperature = short.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber),
                        AverageTimeToEmpty = ushort.Parse(dataSegments[3], System.Globalization.NumberStyles.HexNumber),
                        AverageTimeToFull = ushort.Parse(dataSegments[4], System.Globalization.NumberStyles.HexNumber),
                        AvailableEnergy = ushort.Parse(dataSegments[5], System.Globalization.NumberStyles.HexNumber),
                        AvailablePower = ushort.Parse(dataSegments[6], System.Globalization.NumberStyles.HexNumber),
                        DisplayBoardTemperature = short.Parse(dataSegments[7], System.Globalization.NumberStyles.HexNumber),
                        DisplayBoardStatus = DeviceDataHelpers.ParseDisplayBoardStatus(ushort.Parse(dataSegments[8], System.Globalization.NumberStyles.HexNumber)),
                        LifeTime = ushort.Parse(dataSegments[9], System.Globalization.NumberStyles.HexNumber)
                    };
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the data for the LTC1760 charger chip.
        /// </summary>
        /// <param name="bay">Device bay the battery is attached to. Only applies to chargers. See remarks.</param>
        /// <returns>LtcData class that contains the retrieved data.</returns>
        /// <remarks>
        /// Docks do not accept a bay number for this command as there is only one LTC chip per system.
        /// Chargers require a bay number as there are up to 5 LTC chips per system, one for each bay. 
        /// LTC chip has 2 battery positions. Chargers never have a battery in LTC position 2.  
        /// </remarks>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public BatterySystemStates GetLtcData(int bay)
        {
            // Check arguments.
            // Bay is only applicable to chargers.
            if (_device.DeviceType == DeviceTypes.Charger)
                CheckDeviceBayArgument(bay);

            string command = "R0A" + (_device.DeviceType == DeviceTypes.Charger ? bay.ToString("X") : string.Empty);
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 4)
            {
                try
                {
                    return DeviceDataHelpers.ParseLtcData(dataSegments[1], dataSegments[2]);
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the dock/charger power output and temperature.
        /// </summary>
        /// <returns>DevicePower class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public DevicePower GetDevicePowerOutput()
        {
            string command = "R0B";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 3)
            {
                try
                {
                    return new DevicePower()
                    {
                        Voltage = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mV -> V
                        Current = ushort.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mA -> A
                    };
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        #endregion

        #region Command Protocol - Logging Information

        /// <summary>
        /// Gets the dock/charger log indices.
        /// </summary>
        /// <returns>LogIndex class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <summary>
        /// Reads dock log indices. A dock that answers "U" is remembered so later
        /// samples do not send the command again.
        /// </summary>
        public bool TryGetDeviceLogIndices(out LogInfo logInfo)
        {
            return TryReadLogIndices("RA1", () => GetDeviceLogIndices(), out logInfo);
        }

        /// <summary>
        /// Reads battery log indices for one bay. An unsupported bay command is remembered.
        /// </summary>
        public bool TryGetBatteryLogIndices(int bay, out LogInfo logInfo)
        {
            string command = "RA2" + bay.ToString("X");
            return TryReadLogIndices(command, () => GetBatteryLogIndices(bay), out logInfo);
        }

        private bool TryReadLogIndices(string command, Func<LogInfo> read, out LogInfo logInfo)
        {
            logInfo = null;

            if (_unsupportedLogIndexCommands.Contains(command))
                return false;

            try
            {
                logInfo = read();
                return logInfo != null;
            }
            catch (DeviceException ex) when (ex.Message.IndexOf(ERROR_INVALID_COMMAND, StringComparison.Ordinal) >= 0)
            {
                _unsupportedLogIndexCommands.Add(command);
                _logger.Warn("Log index command {0} was not accepted by this dock.", command);
                return false;
            }
        }

        public LogInfo GetDeviceLogIndices()
        {
            string command = "RA1";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 3)
            {
                try
                {
                    return new LogInfo()
                    {
                        StartIndex = uint.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber),
                        EndIndex = uint.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber)
                    };
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the battery log indices.
        /// </summary>
        /// <param name="bay">Device bay the battery is attached to.</param>
        /// <returns>LogIndex class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public LogInfo GetBatteryLogIndices(int bay)
        {
            // Check arguments.
            CheckDeviceBayArgument(bay);

            string command = "RA2" + bay.ToString("X");
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 3)
            {
                try
                {
                    return new LogInfo()
                    {
                        StartIndex = uint.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber),
                        EndIndex = uint.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber)
                    };
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the dock/charger log with the specified index and sets a pointer to next log. When index is not specified,
        /// returns the log with the pointer and moves the pointer to next log. For performance reasons, use without index whenever possible.
        /// </summary>
        /// <param name="index">Index of the log to retrieve.</param>
        /// <returns><see cref="InternalDeviceLog"/> class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public InternalDeviceLog GetDeviceLog(long? index)
        {
            const int DEVICELOGSIZE = 11;

            // Check arguments.
            if (index.HasValue)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException("Log index cannot be a negative value.");

                if (index > uint.MaxValue)
                    throw new ArgumentOutOfRangeException("Log index is too large, must be less than or equal to " + uint.MaxValue.ToString("X") + ".");
            }

            string command = "RA3" + (index.HasValue ? " " + index.Value.ToString("X") : "");
            string readData;

            // Suppress 'U' character and return null if no log is available.
            string[] dataSegments = ExecuteCommand(command, out readData, true);

            if (readData.StartsWith(command + " U"))
                return null;

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() > DEVICELOGSIZE)
            {
                try
                {
                    // When index is given, the data shifts by one because index is returned as first value.
                    int readIndexOffset = index.HasValue ? 1 : 0;

                    DeviceInfo dv = GetDeviceInfo();

                    InternalDeviceLog dl = DeviceDataHelpers.ParseDeviceLog(dataSegments, readIndexOffset, dv.SerialNumber);

                    // Add raw data from Device.
                    dl.RawData = readData;

                    // Copy raw data to Batteries as well.
                    if (dl.InternalBatteryLogs != null)
                        dl.InternalBatteryLogs.ForEach(x => x.RawData = dl.RawData);

                    // Make sure returned data is actually for the given index.
                    if (index.HasValue)
                    {
                        if (index.Value != dl.LogIndex)
                            throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                    }

                    return dl;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the battery log with the specified index and sets a pointer to the next log. When index is not specified,
        /// returns the log with the pointer and moves the pointer to next log. For performance reasons, use without index whenever possible.
        /// </summary>
        /// <param name="index">Index of the log to retrieve.</param>
        /// <returns><see cref="InternalBatteryLog"/> class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public InternalBatteryLog GetBatteryLog(int bay, long? index)
        {
            // Check arguments.
            if (index.HasValue)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException("Log index cannot be a negative value.");

                if (index > uint.MaxValue)
                    throw new ArgumentOutOfRangeException("Log index is too large, must be less than or equal to " + uint.MaxValue.ToString("X") + ".");
            }

            CheckDeviceBayArgument(bay);

            string command = "RA4" + bay.ToString("X") + (index.HasValue ? " " + index.Value.ToString("X") : "");
            string readData;

            // Suppress 'U' character and return null if no log is available.
            string[] dataSegments = ExecuteCommand(command, out readData, true);

            if (readData.StartsWith(command + " U"))
                return null;

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == (index.HasValue ? 18 : 17))
            {
                try
                {
                    BatteryConstantData batData = GetBatteryConstantData(bay);

                    // When index is given, the data shifts by one because index is returned as first value.
                    int readIndexOffset = index.HasValue ? 1 : 0;

                    InternalBatteryLog bl = new InternalBatteryLog(ushort.Parse(dataSegments[readIndexOffset + 2], System.Globalization.NumberStyles.HexNumber),
                        ushort.Parse(dataSegments[readIndexOffset + 13], System.Globalization.NumberStyles.HexNumber),
                         ushort.Parse(dataSegments[readIndexOffset + 14], System.Globalization.NumberStyles.HexNumber))
                    {
                        LogIndex = uint.Parse(dataSegments[readIndexOffset + 1], System.Globalization.NumberStyles.HexNumber),
                        Timestamp = DeviceDataHelpers.UnixTimeToDateTime(uint.Parse(dataSegments[readIndexOffset + 3], System.Globalization.NumberStyles.HexNumber)),
                        BatterySerialNumberCode = batData.SerialNumberCode.Value,
                        BatterySerialNumber = batData.SerialNumber,
                        BatteryFirmwareVersion = batData.FirmwareVersion,
                        DeviceSerialNumber = dataSegments[readIndexOffset + 4],
                        DeviceLogIndex = uint.Parse(dataSegments[readIndexOffset + 5], System.Globalization.NumberStyles.HexNumber),
                        Voltage = ushort.Parse(dataSegments[readIndexOffset + 6], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert to mV -> V
                        Current = short.Parse(dataSegments[readIndexOffset + 7], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mA -> A
                        AverageCurrent = short.Parse(dataSegments[readIndexOffset + 8], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mA -> A
                        RelativeStateOfCharge = ushort.Parse(dataSegments[readIndexOffset + 9], System.Globalization.NumberStyles.HexNumber),
                        RemainingCapacity = ushort.Parse(dataSegments[readIndexOffset + 10], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mAh -> Ah
                        //EndOfLifeCapacity = ushort.Parse(dataSegments[readIndexOffset + 11], System.Globalization.NumberStyles.HexNumber), // Removed because battery log embedded in device log no longer has this field, replaced with OemIdentifier.
                        OemIdentifier = GetBatteryOemIdentifier(bay),
                        CycleCount = ushort.Parse(dataSegments[readIndexOffset + 12], System.Globalization.NumberStyles.HexNumber),
                        Temperature = short.Parse(dataSegments[readIndexOffset + 15], System.Globalization.NumberStyles.HexNumber),
                        CalculatedCapacity = ushort.Parse(dataSegments[readIndexOffset + 16], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mAh -> Ah
                        Source = InternalBatteryLogSources.Battery // This log is directly from Battery
                    };

                    // Set unique index.
                    bl.UniqueLogIndex = bl.LogIndex.ToString() + bl.DeviceLogIndex.ToString() + "B"; // "B" for Battery sourced.

                    // Battery state cannot be determined due to missing data (LTC data). Set to unknown.
                    bl.Status = BatteryStates.Unknown;
                    bl.StatusText = EnumHelper.GetFriendlyText(bl.Status, ",");

                    // Add raw data from Battery
                    bl.RawData = readData;

                    // Make sure returned data is actually for the given index.
                    if (index.HasValue)
                    {
                        if (index.Value != bl.LogIndex)
                            throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                    }

                    return bl;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the first dock/charger unread log and sets a pointer to the next log.
        /// </summary>
        /// <param name="moveToLastLog">If set to true, moves to the last log available and returns that log.</param>
        /// <returns><see cref="InternalDeviceLog"/> class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public InternalDeviceLog GetUnreadDeviceLog(bool moveToLastLog)
        {
            const int DEVICELOGSIZE = 11;

            string command = "RA5" + (moveToLastLog ? " 1" : string.Empty);
            string readData;

            // Suppress 'U' character and return null if no log is available.
            string[] dataSegments = ExecuteCommand(command, out readData, true);

            if (readData.StartsWith(command + " U"))
                return null;

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() > DEVICELOGSIZE)
            {
                try
                {
                    // When moveToLastLog is given, the data shifts by one because moveToLastLog is returned as first value.
                    int readIndexOffset = moveToLastLog ? 1 : 0;

                    DeviceInfo dv = GetDeviceInfo();

                    InternalDeviceLog dl = DeviceDataHelpers.ParseDeviceLog(dataSegments, readIndexOffset, dv.SerialNumber);

                    // Add raw data from Device.
                    dl.RawData = readData;

                    // Copy raw data to Batteries as well.
                    if (dl.InternalBatteryLogs != null)
                        dl.InternalBatteryLogs.ForEach(x => x.RawData = dl.RawData);

                    return dl;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        #endregion

        #region Command Protocol - System Setup

        /// <summary>
        /// Gets the date and time from the on-board RTC.
        /// </summary>
        /// <returns>Date and time from device.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public DateTime GetDeviceTime()
        {
            string command = "RB1";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 7)
            {
                try
                {
                    int year = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber);
                    int month = ushort.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber);
                    int day = ushort.Parse(dataSegments[3], System.Globalization.NumberStyles.HexNumber);
                    int hour = ushort.Parse(dataSegments[4], System.Globalization.NumberStyles.HexNumber);
                    int minute = ushort.Parse(dataSegments[5], System.Globalization.NumberStyles.HexNumber);
                    int second = ushort.Parse(dataSegments[6], System.Globalization.NumberStyles.HexNumber);

                    return new DateTime(year, month, day, hour, minute, second);
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Sets the date and time to the on-board RTC.
        /// </summary>
        /// <param name="dateTime">Date and time to set on the device.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void SetDeviceTime(DateTime dateTime)
        {
            // Trailing comma is required
            string command = "WB1" + " " + dateTime.Year.ToString("X") + "," + dateTime.Month.ToString("X") + "," + dateTime.Day.ToString("X") + ","
                                           + dateTime.Hour.ToString("X") + "," + dateTime.Minute.ToString("X") + "," + dateTime.Second.ToString("X") + ",";
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        /// <summary>
        /// Gets the standby settings for the dock.
        /// Note: This command is not supported on chargers.
        /// </summary>
        /// <returns>StandbySettings class that contains the retrieved data.</returns>
        /// <remarks>
        /// This command is used to get the current and time for the automatic dock power-down. 
        /// If the output current is less than the programmed standby current for longer than the standby 
        /// time when powered from batteries then the dock powers down. 
        /// If the dock is powered from VIN then the power mux is switched off.
        /// </remarks>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public DeviceStandbySettings GetDeviceStandbySettings()
        {
            // Get from cache if available.
            DeviceStandbySettings data = GetFromCache(nameof(DeviceStandbySettings)) as DeviceStandbySettings;
            if (data != null)
                return data;

            string command = "RB2";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 4)
            {
                try
                {
                    data = new DeviceStandbySettings()
                    {
                        Current = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber),
                        Time = ushort.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber),
                        StandbyOnExternalPowerInput = ushort.Parse(dataSegments[3]) == 0 ? false : true
                    };

                    // Add to cache.
                    AddToCache(nameof(DeviceStandbySettings), data);

                    return data;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Sets the standby settings for the dock.
        /// Note: This command is not supported on chargers.        
        /// </summary>
        /// <param name="DeviceStandbySettings">Current in milliamps.</param>
        /// <remarks>
        /// This command is used to set the current and time for the automatic dock power-down. 
        /// If the output current is less than the programmed standby current for longer than the standby 
        /// time when powered from batteries then the dock powers down. 
        /// If the dock is powered from VIN then the power mux is switched off if StandbyOnExternalPower is true.
        /// </remarks>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public void SetDeviceStandbySettings(DeviceStandbySettings settings)
        {
            // Check arguments.
            if (settings.Current < 0)
                throw new ArgumentOutOfRangeException("Current cannot be a negative value.");

            if (settings.Time < 0)
                throw new ArgumentOutOfRangeException("Time cannot be a negative value.");

            // Remove cached data.
            RemoveFromCache(nameof(DeviceStandbySettings));

            string command = "WB2" + " " + settings.Current.ToString("X") + "," + settings.Time.ToString("X") + "," + (settings.StandbyOnExternalPowerInput.HasValue ? (settings.StandbyOnExternalPowerInput.Value ? "1" : "0") : "0");
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        /// <summary>
        /// Gets the audible alert settings.
        /// </summary>
        /// <returns>Current alert settings.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public DeviceAlertSettings GetDeviceAlertSettings()
        {
            // Get from cache if available.
            DeviceAlertSettings data = GetFromCache(nameof(DeviceAlertSettings)) as DeviceAlertSettings;
            if (data != null)
                return data;

            string command = "RB3";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 2)
            {
                try
                {
                    data = DeviceDataHelpers.ParseDeviceAlertSettings(ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber));

                    // Add to cache.
                    AddToCache(nameof(DeviceAlertSettings), data);

                    return data;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Sets the audible alert settings.
        /// </summary>
        /// <param name="settings">alert settings to set.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public void SetDeviceAlertSettings(DeviceAlertSettings settings)
        {
            // Check arguments.
            if (settings == null)
                throw new ArgumentNullException();

            // Remove cached data.
            RemoveFromCache(nameof(DeviceAlertSettings));

            string command = "WB3" + " " + DeviceDataHelpers.CreateDeviceAlertSettingsValue(settings).ToString("X");
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        /// <summary>
        /// Gets the state of the battery bar graph dimming.
        /// </summary>
        /// <returns>True if dimming is enabled, False otherwise.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public bool GetDeviceBargraphDimming()
        {
            // Get from cache if available.
            bool? data = GetFromCache("DeviceBargraphDimming") as bool?;
            if (data != null && data.HasValue)
                return data.Value;

            string command = "RB4";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 2)
            {
                try
                {
                    data = ushort.Parse(dataSegments[1]) == 0 ? false : true;

                    // Add to cache.
                    AddToCache("DeviceBargraphDimming", data);

                    return data.Value;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Sets the battery bar graph dimming.
        /// </summary>
        /// <param name="enable">True to enable dimming, False to disable.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void SetDeviceBargraphDimming(bool enable)
        {
            // Remove cached data.
            RemoveFromCache("DeviceBargraphDimming");

            string command = "WB4" + " " + (enable ? "1" : "0");
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        /// <summary>
        /// Gets the dock/charger power output.
        /// </summary>
        /// <returns>DevicePowerOutputSettings class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public DevicePowerOutputSettings GetDevicePowerOutputSettings()
        {
            // Get from cache if available.
            DevicePowerOutputSettings data = GetFromCache(nameof(DevicePowerOutputSettings)) as DevicePowerOutputSettings;
            if (data != null)
                return data;

            string command = "RB5";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 6)
            {
                try
                {
                    data = new DevicePowerOutputSettings()
                    {
                        Voltage = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mV -> V
                        Power = uint.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber) / 1000, // Convert mW -> W, rounded to whole number so int ok
                        Trim = short.Parse(dataSegments[3], System.Globalization.NumberStyles.HexNumber),
                        PotValue = ushort.Parse(dataSegments[4], System.Globalization.NumberStyles.HexNumber),
                        IsDCConverterFitted = ushort.Parse(dataSegments[5], System.Globalization.NumberStyles.HexNumber) == 1 ? true : false
                    };

                    // Add to cache.
                    AddToCache(nameof(DevicePowerOutputSettings), data);

                    return data;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Sets the dock/charger power output.
        /// </summary>
        /// <param name="settings">DevicePowerOutputSettings class that contains the data.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public void SetDevicePowerOutputSettings(DevicePowerOutputSettings settings)
        {
            //Check arguments.
            if (settings == null)
                throw new ArgumentNullException();

            // Remove cached data.
            RemoveFromCache(nameof(DevicePowerOutputSettings));

            // [Pot Value] WRITING - A value of FFFF should be written to this field in all cases other than when you want 
            // to commit the current digital pot wiper value to the non-volatile memory of the digital pot.
            // Sending the original Pot Value saves it to the digital pot memory.
            // WARNING: The digital pot has only 10 writes possible, so this function should be used carefully.

            // Convert values back.
            string command = "WB5" + " " + ((ushort)(settings.Voltage * 1000)).ToString("X") + "," + ((uint)(settings.Power * 1000)).ToString("X")
                                 + "," + settings.Trim.ToString("X") + "," + (settings.SaveToDigitalPot ? settings.PotValue.ToString("X") : "FFFF");
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        /// <summary>
        /// Gets the battery state of charge settings.
        /// </summary>
        /// <returns>BatteryStateOfChargeSettings class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public BatteryStateOfChargeSettings GetBatteryStateOfChargeSettings()
        {
            // Get from cache if available.
            BatteryStateOfChargeSettings data = GetFromCache(nameof(BatteryStateOfChargeSettings)) as BatteryStateOfChargeSettings;
            if (data != null)
                return data;

            string command = "RB6";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 3)
            {
                try
                {
                    data = new BatteryStateOfChargeSettings()
                    {
                        VoltageCutOff = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber) / 1000.00, // Convert mV -> V
                        PercentageCutOff = ushort.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber)
                    };

                    // Add to cache.
                    AddToCache(nameof(BatteryStateOfChargeSettings), data);

                    return data;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Sets the battery state of charge settings.
        /// </summary>
        /// <param name="settings">BatteryStateOfChargeSettings class that contains the data.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public void SetBatteryStateOfChargeSettings(BatteryStateOfChargeSettings settings)
        {
            //Check arguments.
            if (settings == null)
                throw new ArgumentNullException();

            // Remove cached data.
            RemoveFromCache(nameof(BatteryStateOfChargeSettings));

            // Convert values back.
            string command = "WB6" + " " + ((ushort)(settings.VoltageCutOff * 1000)).ToString("X") + "," + ((ushort)(settings.PercentageCutOff)).ToString("X");
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        /// <summary>
        /// Gets the battery service information. 
        /// A counter is used to check cycle count against a preset value, and when reached the power module service light is illuminated.
        /// This prompts the user to seek a service check. On successful completion, the service engineer will reset the service light.
        /// </summary>
        /// <param name="bay">Device bay the battery is attached to.</param>
        /// <returns>BatteryServiceInfo class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public BatteryServiceSettings GetBatteryServiceSettings(int bay)
        {
            // Check arguments.
            CheckDeviceBayArgument(bay);

            string command = "RB7" + bay.ToString("X");
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 3)
            {
                try
                {
                    return new BatteryServiceSettings()
                    {
                        ServiceInterval = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber),
                        ServiceCycleCount = ushort.Parse(dataSegments[2], System.Globalization.NumberStyles.HexNumber)
                    };
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Gets the battery service information. 
        /// A counter is used to check cycle count against a preset value, and when reached the power module service light is illuminated.
        /// This prompts the user to seek a service check. On successful completion, the service engineer will reset the service light.
        /// </summary>
        /// <param name="bay">Device bay the battery is attached to.</param>
        /// <param name="serviceInterval">Service interval to activate the service indicator on battery.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void SetBatteryServiceSettings(int bay, int serviceInterval)
        {
            // Check arguments.
            if (serviceInterval < 0)
                throw new ArgumentOutOfRangeException("Service Interval cannot be a negative value.");

            if (serviceInterval > ushort.MaxValue)
                throw new ArgumentOutOfRangeException("Service Interval is too large, must be less than or equal to " + ushort.MaxValue.ToString() + ".");

            CheckDeviceBayArgument(bay);

            // Convert values back.
            string command = "WB7" + bay.ToString("X") + " " + ((ushort)(serviceInterval)).ToString("X");
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        #endregion

        #region Command Protocol - User Definable Fields

        /// <summary>
        /// Gets the USER information strings from internal storage.
        /// </summary>
        /// <returns>DeviceUserInfo class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public DeviceUserInfo GetDeviceUserInfo()
        {
            // Get from cache if available.
            DeviceUserInfo data = GetFromCache(nameof(DeviceUserInfo)) as DeviceUserInfo;
            if (data != null)
                return data;

            // Error is handled by individual commands.
            data = new DeviceUserInfo()
            {
                Name = GetDeviceUserName()
            };

            // Add to cache.
            AddToCache(nameof(DeviceUserInfo), data);

            return data;
        }

        /// <summary>
        /// Writes USER information strings to internal storage.
        /// </summary>
        /// <param name="info">DeviceUserInfo class that contains the information, each field maximum 25 characters.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void SetDeviceUserInfo(DeviceUserInfo info)
        {
            // Remove cached data.
            RemoveFromCache(nameof(DeviceUserInfo));

            // Error is handled by individual commands.
            SetDeviceUserName(info.Name);
        }

        /// <summary>
        /// Gets the system information strings from internal storage.
        /// </summary>
        /// <returns>DeviceSystemInfo class that contains the retrieved data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public DeviceSystemInfo GetDeviceSystemInfo()
        {
            // Get from cache if available.
            DeviceSystemInfo data = GetFromCache(nameof(DeviceSystemInfo)) as DeviceSystemInfo;
            if (data != null)
                return data;

            // Error is handled by individual commands.
            data = new DeviceSystemInfo()
            {
                SystemPartNumber = GetDeviceSystemPartNumber(),
                SystemSerialNumber = GetDeviceSystemSerialNumber(),
                SlaveSerialNumber = GetDeviceSlaveSerialNumber(),
            };

            // Add to cache.
            AddToCache(nameof(DeviceSystemInfo), data);

            return data;
        }

        /// <summary>
        /// Writes system information strings to internal storage.
        /// </summary>
        /// <param name="info">DeviceSystemInfo class that contains the information, each field maximum 25 characters.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void SetDeviceSystemInfo(DeviceSystemInfo info)
        {
            // Remove cached data.
            RemoveFromCache(nameof(DeviceSystemInfo));

            // Error is handled by individual commands.
            SetDeviceSlaveSerialNumber(info.SlaveSerialNumber);
            SetDeviceSystemSerialNumber(info.SystemSerialNumber);
            SetDeviceSystemPartNumber(info.SystemPartNumber);
        }

        /// <summary>
        /// Gets the string from the USER Name storage.
        /// </summary>
        /// <returns>Name string.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        private string GetDeviceUserName()
        {
            string command = "RE1";
            string readData;

            // Device returning 'U' means invalid command or syntax, but we cannot check since data might have legitimate 'U'.
            // Suppress device 'U' checking.
            ExecuteCommand(command, out readData, true);

            // Cannot use delimiters here as the final data is a string and might
            // include spaces or other valid chars.
            return readData.Replace(command, string.Empty).Trim(COMMAND_DELIMITERS);
        }

        /// <summary>
        /// Writes a string to the USER Name storage.
        /// </summary>
        /// <param name="name">Name to store. Maximum 25 characters.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        private void SetDeviceUserName(string name)
        {
            //Check arguments.
            if (name == null)
                throw new ArgumentNullException();

            if (name.Length > 25)
                throw new ArgumentOutOfRangeException("Name field can have maximum 25 characters.");

            string command = "WE1" + " " + name.Trim();
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        /// <summary>
        /// Gets the string from System Part Number storage.
        /// </summary>
        /// <returns>System Part Number string.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        private string GetDeviceSystemPartNumber()
        {
            string command = "RE2";
            string readData;

            // Device returning 'U' means invalid command or syntax, but we cannot check since data might have legitimate 'U'.
            // Suppress device 'U' checking.
            ExecuteCommand(command, out readData, true);

            // Cannot use delimiters here as the final data is a string and might
            // include spaces or other valid chars.
            return readData.Replace(command, string.Empty).Trim(COMMAND_DELIMITERS);
        }

        /// <summary>
        /// Writes a string to System Part Number storage.
        /// </summary>
        /// <param name="sysPartNo">System Part Number to store. Maximum 25 characters.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        private void SetDeviceSystemPartNumber(string sysPartNo)
        {
            //Check arguments.
            if (sysPartNo == null)
                throw new ArgumentNullException();

            if (sysPartNo.Length > 25)
                throw new ArgumentOutOfRangeException("System Part Number field can have maximum 25 characters.");

            string command = "WE2" + " " + sysPartNo.Trim();
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        /// <summary>
        /// Gets the string from System Serial Number storage.
        /// </summary>
        /// <returns>System Serial Number string.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        private string GetDeviceSystemSerialNumber()
        {
            string command = "RE3";
            string readData;

            // Device returning 'U' means invalid command or syntax, but we cannot check since data might have legitimate 'U'.
            // Suppress device 'U' checking.
            ExecuteCommand(command, out readData, true);

            // Cannot use delimiters here as the final data is a string and might
            // include spaces or other valid chars.
            return readData.Replace(command, string.Empty).Trim(COMMAND_DELIMITERS);
        }

        /// <summary>
        /// Writes a string to System Serial Number storage.
        /// </summary>
        /// <param name="systemSn">System Serial Number to store. Maximum 25 characters.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        private void SetDeviceSystemSerialNumber(string systemSn)
        {
            //Check arguments.
            if (systemSn == null)
                throw new ArgumentNullException();

            if (systemSn.Length > 25)
                throw new ArgumentOutOfRangeException("System Serial Number field can have maximum 25 characters.");

            string command = "WE3" + " " + systemSn.Trim();
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        /// <summary>
        /// Gets the string from Slave Serial Number storage.
        /// </summary>
        /// <returns>Slave Serial Number string.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        private string GetDeviceSlaveSerialNumber()
        {
            string command = "RE4";
            string readData;

            // Device returning 'U' means invalid command or syntax, but we cannot check since data might have legitimate 'U'.
            // Suppress device 'U' checking.
            ExecuteCommand(command, out readData, true);

            // Cannot use delimiters here as the final data is a string and might
            // include spaces or other valid chars.
            return readData.Replace(command, string.Empty).Trim(COMMAND_DELIMITERS);
        }

        /// <summary>
        /// Writes a string to Slave Serial Number storage.
        /// </summary>
        /// <param name="slaveSn">Slave Serial Number to store. Maximum 25 characters.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        private void SetDeviceSlaveSerialNumber(string slaveSn)
        {
            //Check arguments.
            if (slaveSn == null)
                throw new ArgumentNullException();

            if (slaveSn.Length > 25)
                throw new ArgumentOutOfRangeException("Slave Serial Number field can have maximum 25 characters.");

            string command = "WE4" + " " + slaveSn.Trim();
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        #endregion

        #region Command Protocol - Special Functions

        /// <summary>
        /// Causes the dock or charger micro to enter its bootloader.
        /// </summary>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void SetDeviceToFirmwareUpdateMode()
        {
            string command = "WF1";
            string readData;

            ExecuteCommand(command, out readData, true);

            // Success. The device will change to different PID for firmware upgrade using Bytec tool.
            if (readData.Contains("Comms lost. Please use Bootloader."))
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        ///// <summary>
        ///// Sets the device serial number and an indicator whether DC converter is fitted.
        ///// </summary>
        ///// <param name="device">Device to send command to.</param>
        ///// <param name="serial">Serial number, maximum 10 characters.</param>
        ///// <param name="isDCConverterFitted">True if the DC-to-DC converter is fitted.</param>
        ///// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        ///// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        ///// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        ///// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        //public void SetDeviceFactoryParameters(string securityToken, string serial, bool isDCConverterFitted, ushort oemIdentifier)
        //{
        //    //Check arguments.
        //    if (serial == null)
        //        throw new ArgumentNullException();

        //    if (serial.Length > 10)
        //        throw new ArgumentOutOfRangeException("Serial number can have maximum 10 characters.");

        //    // Remove cached data.
        //    RemoveFromCache(nameof(DeviceInfo));

        //    string command = "WF2" + " " + securityToken + "," + serial.Trim() + "," + (isDCConverterFitted ? "1" : "0") + "," + oemIdentifier.ToString("X");
        //    string readData;

        //    ExecuteCommand(command, out readData, securityTokenToHide: securityToken);

        //    // Success. The reponse should have been echo of the command.
        //    if (readData.Trim() == command.Trim())
        //        return;
        //    else
        //        throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT) + ", Response: " + readData.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT));
        //}

        /// <summary>
        /// Gets the number of bays for a dock or charger.
        /// </summary>
        /// <returns>Number of existing bays.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public int GetDeviceBayCount()
        {
            // Get from cache if available.
            int? data = GetFromCache("DeviceBayCount") as int?;
            if (data != null && data.HasValue)
                return data.Value;

            string command = "RF3";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 2)
            {
                try
                {
                    if (dataSegments[1] == "\0")
                        data = 0;
                    else
                        data = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber);

                    // Add to cache.
                    AddToCache("DeviceBayCount", data);

                    return data.Value;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Sets the device bay count. Vital for the operation of battery related commands.
        /// </summary>
        /// <param name="device">Device to send command to.</param>
        /// <param name="bays">Number of bays available on the device.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public void SetDeviceBayCount(string securityToken, int bays)
        {
            //Check arguments.
            if (bays < 0)
                throw new ArgumentOutOfRangeException("Number of bays cannot be a negative value.");

            // Remove cached data.
            RemoveFromCache("DeviceBayCount");

            string command = "WF3" + " " + securityToken + "," + bays.ToString("X");
            string readData;

            ExecuteCommand(command, out readData, securityTokenToHide: securityToken);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT) + ", Response: " + readData.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT));
        }

        /// <summary>
        /// Gets whether parallel or sequential charging is selected.
        /// Note: This command is not supported on chargers.
        /// </summary>
        /// <returns>Charging mode.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public ChargingDischargingModes GetDeviceChargingMode()
        {
            // Throw exception on chargers, works only for docks.
            if (_device.DeviceType == DeviceTypes.Charger)
                throw new DeviceException(ERROR_COMMAND_NOTSUPPORTED);

            // Get from cache if available.
            ChargingDischargingModes? data = GetFromCache("DeviceChargingMode") as ChargingDischargingModes?;
            if (data != null && data.HasValue)
                return data.Value;

            string command = "RF4";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 2)
            {
                try
                {
                    var value = (ChargingDischargingModes)ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber);
                    if (Enum.IsDefined(typeof(ChargingDischargingModes), value))
                    {
                        data = value;

                        // Add to cache.
                        AddToCache("DeviceChargingMode", data);

                        return data.Value;
                    }
                    else
                        throw new Exception("Unexpected value is returned.");
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Selects parallel or sequential charging.
        /// Note: This command is not supported on chargers.
        /// </summary>
        /// <param name="mode">Charging mode.</param>
        /// <remarks>
        /// This command is used to override the normal operation of the charge control.
        /// Note that parallel charging may be overridden by the dock firmware if batteries of different chemistries are fitted.
        /// </remarks>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void SetDeviceChargingMode(string securityToken, ChargingDischargingModes mode)
        {
            // Throw exception on chargers, works only for docks.
            if (_device.DeviceType == DeviceTypes.Charger)
                throw new DeviceException(ERROR_COMMAND_NOTSUPPORTED);

            // Remove cached data.
            RemoveFromCache("DeviceChargingMode");

            string command = "WF4" + " " + securityToken + "," + ((ushort)mode).ToString("X");
            string readData;

            ExecuteCommand(command, out readData, securityTokenToHide: securityToken);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT) + ", Response: " + readData.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT));
        }

        /// <summary>
        /// Gets whether parallel or sequential discharging is selected.
        /// Note: This command is not supported on chargers.
        /// </summary>
        /// <returns>Discharging mode.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public ChargingDischargingModes GetDeviceDischargingMode()
        {
            // Throw exception on chargers, works only for docks.
            if (_device.DeviceType == DeviceTypes.Charger)
                throw new DeviceException(ERROR_COMMAND_NOTSUPPORTED);

            // Get from cache if available.
            ChargingDischargingModes? data = GetFromCache("DeviceDischargingMode") as ChargingDischargingModes?;
            if (data != null && data.HasValue)
                return data.Value;

            string command = "RF5";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 2)
            {
                try
                {
                    var value = (ChargingDischargingModes)ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber);
                    if (Enum.IsDefined(typeof(ChargingDischargingModes), value))
                    {
                        data = value;

                        // Add to cache.
                        AddToCache("DeviceDischargingMode", data);

                        return data.Value;
                    }
                    else
                        throw new Exception("Unexpected value is returned.");
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Selects parallel or sequential discharging.
        /// Note: This command is not supported on chargers.
        /// </summary>
        /// <param name="mode">Discharging mode.</param>
        /// <remarks>
        /// This command is used to override the normal operation of the discharge control.
        /// </remarks>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void SetDeviceDischargingMode(string securityToken, ChargingDischargingModes mode)
        {
            // Throw exception on chargers, works only for docks.
            if (_device.DeviceType == DeviceTypes.Charger)
                throw new DeviceException(ERROR_COMMAND_NOTSUPPORTED);

            // Remove cached data.
            RemoveFromCache("DeviceDischargingMode");

            string command = "WF5" + " " + securityToken + "," + ((ushort)mode).ToString("X");
            string readData;

            ExecuteCommand(command, out readData, securityTokenToHide: securityToken);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT) + ", Response: " + readData.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT));
        }

        /// <summary>
        /// Gets the device's time-based logging interval
        /// </summary>
        /// <returns>Time in minutes. A value of zero disables the time sync logging.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public int GetDeviceLoggingInterval()
        {
            // Get from cache if available.
            int? data = GetFromCache("DeviceLoggingInterval") as int?;
            if (data != null && data.HasValue)
                return data.Value;

            string command = "RF6";
            string readData;

            string[] dataSegments = ExecuteCommand(command, out readData);

            // Check to make sure the return values match the Bytec comm spec.
            if (dataSegments.Count() == 2)
            {
                try
                {
                    data = ushort.Parse(dataSegments[1], System.Globalization.NumberStyles.HexNumber);

                    // Add to cache.
                    AddToCache("DeviceLoggingInterval", data);

                    return data.Value;
                }
                catch
                {
                    throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
                }
            }
            else
            {
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
            }
        }

        /// <summary>
        /// Sets the device's time-based logging interval
        /// </summary>
        /// <param name="time">Time in minutes. A value of zero disables the time sync logging.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        /// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        public void SetDeviceLoggingInterval(string securityToken, int time)
        {
            // Check arguments.
            if (time < 0)
                throw new ArgumentOutOfRangeException("Time cannot be a negative value.");

            // Remove cached data.
            RemoveFromCache("DeviceLoggingInterval");

            string command = "WF6" + " " + securityToken + "," + time.ToString("X");
            string readData;

            ExecuteCommand(command, out readData, securityTokenToHide: securityToken);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT) + ", Response: " + readData.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT));
        }

        //public void SetBatteryDateOfManufacture(string securityToken, int bay, DateTime date)
        //{
        //    // The date from the battery is in a special packed format. 
        //    // (year - 1980) * 512 + month * 32 + day. 

        //    int intDate = (date.Year - 1980) * 512 + date.Month * 32 + date.Day;

        //    SetBatteryRegisterData(securityToken, BatteryRegisters.DateOfManufacture, bay, (ushort)intDate);
        //}

        //public void SetBatterySerialNumber(string securityToken, int bay, uint serial)
        //{
        //    // Battery serial number is a 32 bit value. Because the WF7 command accepts only 16 bit values,
        //    // the high word and low words of the serial number must be written separately.

        //    ushort low = (ushort)(serial & 0xFFFF);
        //    ushort high = (ushort)(serial >> 16);

        //    SetBatteryRegisterData(securityToken, BatteryRegisters.SerialNumberLowWord, bay, low);
        //    SetBatteryRegisterData(securityToken, BatteryRegisters.SerialNumberHighWord, bay, high);
        //}

        //public void SetBatteryOemIdentifier(string securityToken, int bay, ushort id)
        //{
        //    SetBatteryRegisterData(securityToken, BatteryRegisters.OemIdentifier, bay, id);
        //}

        ///// <summary>
        ///// Writes to the battery register.
        ///// </summary>
        ///// <param name="register">Battery register to write to.</param>
        ///// <param name="bay">Device bay the battery is attached to.</param>
        ///// <param name="data">Data to write to, unsigned integer 16.</param>
        ///// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        ///// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        ///// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        ///// <exception cref="System.ArgumentException">Thrown when invalid arguments are specified.</exception>
        //private void SetBatteryRegisterData(string securityToken, BatteryRegisters register, int bay, ushort data)
        //{
        //    // Check arguments.
        //    CheckDeviceBayArgument(bay);

        //    string command = "WF7" + bay.ToString("X") + " " + securityToken + "," + ((ushort)register).ToString("X2") + "," + data.ToString("X");
        //    string readData;

        //    ExecuteCommand(command, out readData, securityTokenToHide: securityToken);

        //    // Success. The reponse should have been echo of the command.
        //    if (readData.Trim() == command.Trim())
        //        return;
        //    else
        //        throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT) + ", Response: " + readData.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT));
        //}

        /// <summary>
        /// Write all variable dock/charger settings to non-volatile memory, excluding User definable fields (E1-EF).
        /// </summary>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void SaveDeviceFactoryDefaults(string securityToken)
        {
            string command = "EFB" + " " + securityToken;
            string readData;

            ExecuteCommand(command, out readData, securityTokenToHide: securityToken);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT) + ", Response: " + readData.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT));
        }

        /// <summary>
        /// Write all variable dock/charger settings previously stored to memory using the EFB command back into active memory.
        /// </summary>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void ResetDeviceToFactoryDefaults()
        {
            // Reset cache.
            ResetCache();

            string command = "EFC";
            string readData;

            ExecuteCommand(command, out readData);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command + ", Response: " + readData);
        }

        /// <summary>
        /// Resets the device firmware. Causes the devices to be re-enumerated by the OS.
        /// </summary>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void ResetDevice(string securityToken)
        {
            string command = "EFD" + " " + securityToken;
            string readData;

            ExecuteCommand(command, out readData, securityTokenToHide: securityToken);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT) + ", Response: " + readData.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT));
        }

        /// <summary>
        /// Erases all device logs stored on-board memory.
        /// </summary>
        /// <param name="bay">Device bay the battery is attached to.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void EraseBatteryLogs(string securityToken, int bay)
        {
            // Check arguments.
            CheckDeviceBayArgument(bay);

            string command = "EFE" + bay.ToString("X") + " " + securityToken;
            string readData;

            ExecuteCommand(command, out readData, securityTokenToHide: securityToken);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT) + ", Response: " + readData.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT));
        }

        /// <summary>
        /// Erases all device logs stored on-board memory.
        /// </summary>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public void EraseDeviceLogs(string securityToken)
        {
            string command = "EFF" + " " + securityToken;
            string readData;

            ExecuteCommand(command, out readData, securityTokenToHide: securityToken);

            // Success. The reponse should have been echo of the command.
            if (readData.Trim() == command.Trim())
                return;
            else
                throw new DeviceException(ERROR_INVALID_DATA + " Command: " + command.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT) + ", Response: " + readData.Replace(securityToken, SECURITY_TOKEN_REPLACEMENT));
        }

        #endregion

        #region Cache Helpers

        private void AddToCache(string key, object value)
        {
            _logger.Debug($"Add {key} data to device data cache.");

            _dataCache.AddOrUpdate(key,
                                   value,
                                   (k, v) => { return value; });
        }

        private object GetFromCache(string key)
        {
            object data = null;
            if (_dataCache.TryGetValue(key, out data))
            {
                _logger.Debug($"Get {key} data from device data cache.");

                return data;
            }
            else
                return null;
        }

        private void RemoveFromCache(string key)
        {
            object data = null;
            bool success = _dataCache.TryRemove(key, out data);

            _logger.Debug($"Remove {key} data from device data cache with result {success}.");
        }

        private void ResetCache()
        {
            _logger.Debug("Reset device data cache.");

            _dataCache.Clear();
        }

        #endregion
    }
}
