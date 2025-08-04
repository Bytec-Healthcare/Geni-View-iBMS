#if DEBUG

using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Engineer.GeniViewAgentCommunicationService;
using GeniView.Engineer.Model;
using System;

namespace GeniView.Engineer.DesignData
{
    public class DesignTimeAgentCommunicationServiceManager : IAgentCommunicationServiceManager
    {
        public event EventHandler AgentWindowsServiceStatusChanged;
        public event EventHandler AgentCommunicationStatusChanged;
        public event EventHandler<DeviceChangedEventArgs<Device>> DeviceChanged;
        public event EventHandler<Device> AgentDeviceDataAvailable;
        public event EventHandler<ActiveDeviceEventsChangedEventArgs> ActiveDeviceEventsChanged;

        public bool IsAgentWindowsServiceRunning => throw new NotImplementedException();

        public bool IsAgentCommunicationOpen => throw new NotImplementedException();

        public void SafeExecute(Action<AgentCommunicationServiceClient> operation)
        {
            throw new NotImplementedException();
        }

        public TReturn SafeExecute<TReturn>(Func<AgentCommunicationServiceClient, TReturn> operation)
        {
            throw new NotImplementedException();
        }
    }
}

#endif