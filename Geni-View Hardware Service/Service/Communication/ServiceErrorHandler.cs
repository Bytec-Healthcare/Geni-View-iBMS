using GeniView.Data.Hardware;
using NLog;
using System;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.ServiceModel.Dispatcher;

namespace GeniView.Hardware.Service.Communication
{
    /// <summary>
    /// Provides error information to clients and handles errors.
    /// </summary>
    public class ServiceErrorHandler : IErrorHandler
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        public bool HandleError(Exception error)
        {
            _logger.Error(error, "Harware service error occurred.");

            // Set error handled. If not, service will enter fault state automatically.
            return true;
        }

        public void ProvideFault(Exception error, System.ServiceModel.Channels.MessageVersion version, ref System.ServiceModel.Channels.Message fault)
        {
            Type errorType = error.GetType();
            string faultCode = FaultCodes.Other.ToString();

            // These are the errors thrown by device.
            if (errorType == typeof(System.IO.IOException))
            {
                faultCode = FaultCodes.DeviceIOError.ToString();
            }
            else if (errorType == typeof(System.TimeoutException))
            {
                faultCode = FaultCodes.DeviceTimeoutError.ToString();
            }
            else if (errorType == typeof(System.ArgumentException))
            {
                faultCode = FaultCodes.ArgumentError.ToString();
            }
            else if (errorType == typeof(DeviceException))
            {
                faultCode = FaultCodes.DeviceError.ToString();
            }

            // Provide a fault to client.
            var faultException = new FaultException(error.Message, new FaultCode(faultCode));
            MessageFault messageFault = faultException.CreateMessageFault();

            fault = Message.CreateMessage(version, messageFault, faultException.Action);
        }
    }
}
