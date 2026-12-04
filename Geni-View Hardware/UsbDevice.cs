using GeniView.Data.Hardware;
using HidSharp;
using NLog;
using System;
using System.Configuration;
using System.IO;
using System.Text;

namespace GeniView.Hardware
{
    public class UsbDevice : IEquatable<UsbDevice>
    {
        private HidDevice _hidDevice;
        private HidStream _hidStream;

        private static object _syncRoot = new Object();

        private static Logger _logger = LogManager.GetCurrentClassLogger();

        internal UsbDevice(HidDevice device)
        {
            _hidDevice = device;

            Manufacturer = _hidDevice.GetManufacturer();
            ProductName = _hidDevice.GetProductName();
            SerialNumber = _hidDevice.GetSerialNumber();
            DevicePath = _hidDevice.DevicePath;
            Commands = new DeviceCommands(this);

            // Set device type. Throw exception for unsupported to make sure 
            // we remember adding proper support for new devices in the future.
            if (_hidDevice.ProductID == DeviceManager.DOCK_PID)
                DeviceType = Data.Hardware.DeviceTypes.Dock;
            else if (_hidDevice.ProductID == DeviceManager.CHARGER_PID)
                DeviceType = Data.Hardware.DeviceTypes.Charger;
            else
                throw new InvalidOperationException("Unsupported device.");
        }

        public bool Open()
        {
            lock (_syncRoot)
            {
                if (!IsOpen)
                {
                    IsOpen = _hidDevice.TryOpen(out _hidStream);

                    if (IsOpen)
                    {
                        try
                        {
                            // Get timeout value from app settings. Need to make sure we can read the value.
                            var settings = (ClientSettingsSection)ConfigurationManager.GetSection("userSettings/GeniView.Hardware.Service.Properties.Settings");
                            string timeoutText = settings.Settings.Get("DeviceCommunicationTimeoutSeconds").Value.ValueXml.InnerText;
                            var timeoutSetting = int.Parse(timeoutText.Trim());

                            // 0 means disabled.
                            if (timeoutSetting == 0)
                            {
                                _hidStream.ReadTimeout = System.Threading.Timeout.Infinite;
                                _hidStream.WriteTimeout = System.Threading.Timeout.Infinite;
                            }
                            else
                            {
                                _hidStream.ReadTimeout = timeoutSetting * 1000; // ms
                                _hidStream.WriteTimeout = timeoutSetting * 1000; // ms
                            }
                        }
                        catch (Exception)
                        {
                            // To be safe that we can read the property value always even when namespace changes.
                            throw new InvalidOperationException("DeviceCommunicationTimeoutSeconds must be set");
                        }

                        try
                        {
                            // Looks like this command does not always return last unread log.
                            // Move to latest log so internally the index is set to a known state.
                            this.Commands.GetUnreadDeviceLog(true);
                        }
                        catch
                        {
                        }

                        _logger.Info("Device communication opened successfully");
                        _logger.Info("Device communication timeout set to {0}.", (_hidStream.ReadTimeout == System.Threading.Timeout.Infinite ? "DISABLED" : _hidStream.ReadTimeout + " milliseconds"));
                    }
                    else
                    {
                        _logger.Error("Device communication could not be opened.");
                    }
                }

                return IsOpen;
            }
        }

        public bool Reset()
        {
            lock (_syncRoot)
            {
                IsOpen = false;
                _hidStream.Close();

                return Open();
            }
        }

        public DeviceCommands Commands { get; private set; }

        /// <summary>
        /// Writes data to the device and returns the result.
        /// </summary>
        /// <param name="data">Data to write.</param>
        /// <returns>Returns the response from the device in response to the sent data.</returns>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        public string WriteAndReadData(string data)
        {
            // Looks like there will be race condition when read and write are separate and being called by multiple
            // WCF clients or threads of the same application. Combining these work, ONLY if the device responds to
            // commands only, i.e. it will never respond to a read command without a write command.
            // If this is not the case, then separate read and write loops will be necessary.
            // Bytec device is known not to reply to a read request without a write request, at the time of this writing.
            // So, to be safe, we will make the read/write commands private and expose the combined operation here.
            lock (_syncRoot)
            {
                // A previous reply can sit in the HID buffer. Reading that first makes every
                // later command look like it returned the wrong data, so the summary and
                // battery values stay blank. Drop those leftover reports before the new command.
                DiscardPendingInput();

                byte[] binaryCommand = ASCIIEncoding.ASCII.GetBytes(data);

                WriteData(binaryCommand);

                // The dock echoes the command at the start of its reply. A late reply from
                // the previous command (or from the installed Agent service) can arrive
                // first. Keep reading until the reply belongs to this command.
                string command = data.Trim('\0', '\r');
                string result = null;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    result = ReadData();
                    if (ResponseMatchesCommand(result, command))
                        return result;

                    _logger.Warn("Discarding a device reply that does not match {0}: {1}", command, result);
                }

                return result;
            }
        }

        /// <summary>
        /// Writes data to the device.
        /// </summary>
        /// <param name="data">Data to write.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        private static bool ResponseMatchesCommand(string response, string command)
        {
            if (string.IsNullOrEmpty(response) || string.IsNullOrEmpty(command))
                return false;
            if (!response.StartsWith(command, StringComparison.Ordinal))
                return false;
            if (response.Length == command.Length)
                return true;

            char next = response[command.Length];
            return next == ' ' || next == ',';
        }

        private void DiscardPendingInput()
        {
            int savedTimeout = _hidStream.ReadTimeout;
            try
            {
                _hidStream.ReadTimeout = 30;
                for (int i = 0; i < 8; i++)
                {
                    try
                    {
                        _hidStream.Read();
                    }
                    catch (TimeoutException)
                    {
                        break;
                    }
                }
            }
            finally
            {
                _hidStream.ReadTimeout = savedTimeout;
            }
        }

        private void WriteData(byte[] data)
        {
            lock (_syncRoot)
            {
                try
                {
                    _hidStream.Write(data);
                }
                catch (TimeoutException)
                {
                    string message = "Device communication timed out.";

                    _logger.Error(message);

                    // Try to close and open the device.
                    _hidStream.Close();
                    IsOpen = false;
                    Open();

                    // To remove lower stack trace.
                    throw new TimeoutException(message);
                }
                catch (IOException)
                {
                    string message = "Unable to communicate with the device. Make sure it's connected.";

                    _logger.Error(message);

                    IsOpen = false;

                    // To remove lower stack trace.
                    throw new IOException(message);
                }
                catch (Exception e)
                {
                    _logger.Error(e.Message);

                    throw new Data.Hardware.DeviceException(e.Message);
                }
            }
        }

        /// <summary>
        /// Reads data from the device.
        /// </summary>
        /// <param name="data">Data read from the device.</param>
        /// <exception cref="System.IO.IOException">Thrown when the device is closed or detached. Try opening the device.</exception>
        /// <exception cref="System.TimeoutException">Thrown when the command does not complete within the time limit.</exception>
        /// <exception cref="GeniView.Hardware.Data.DeviceException">Thrown for general errors related to device.</exception>
        private string ReadData()
        {
            lock (_syncRoot)
            {
                try
                {
                    StringBuilder sb = new StringBuilder();

                    while (true)
                    {
                        byte[] rawData = _hidStream.Read();

                        // Omit index 0 which contains HID Report ID (always 0 for whatever reason).
                        for (int i = 1; i < rawData.Length; i++)
                        {
                            // According to spec, data ends with '\r' and could span multiple packets.
                            if (rawData[i] == '\r')
                            {
                                // Reached the end of message.
                                return sb.ToString();
                            }

                            sb.Append(Convert.ToChar(rawData[i]));
                        }
                    }
                }
                catch (TimeoutException)
                {
                    string message = "Device communication timed out.";

                    _logger.Error(message);

                    // To remove lower stack trace.
                    throw new TimeoutException(message);
                }
                catch (IOException)
                {
                    string message = "Unable to communicate with the device. Make sure it's connected.";

                    _logger.Error(message);

                    IsOpen = false;

                    // To remove lower stack trace.
                    throw new IOException(message);
                }
                catch (Exception e)
                {
                    _logger.Error(e.Message);

                    throw new Data.Hardware.DeviceException(e.Message);
                }
            }
        }

        public string Manufacturer { get; private set; }

        public string ProductName { get; private set; }

        public string SerialNumber { get; private set; }

        public Data.Hardware.DeviceTypes DeviceType { get; private set; }

        public string DevicePath { get; private set; }

        public bool IsOpen { get; private set; }

        //internal HidDevice InternalDevice { get { return _hidDevice; } }

        public override string ToString()
        {
            return Manufacturer + " " + ProductName + " (Serial No. " + SerialNumber + ")";
        }

        # region Equality comparison

        public bool Equals(UsbDevice other)
        {
            return this.DevicePath == other.DevicePath;
        }

        public override int GetHashCode()
        {
            return this.DevicePath.GetHashCode();
        }

        #endregion

    }
}
