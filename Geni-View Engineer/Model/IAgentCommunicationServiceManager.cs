using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Engineer.GeniViewAgentCommunicationService;
using System;

namespace GeniView.Engineer.Model
{
    public interface IAgentCommunicationServiceManager
    {
        event EventHandler AgentWindowsServiceStatusChanged;
        bool IsAgentWindowsServiceRunning { get; }

        event EventHandler AgentCommunicationStatusChanged;
        bool IsAgentCommunicationOpen { get; }

        event EventHandler<DeviceChangedEventArgs<Device>> DeviceChanged;
        event EventHandler<Device> AgentDeviceDataAvailable;
        event EventHandler<ActiveDeviceEventsChangedEventArgs> ActiveDeviceEventsChanged;

        void SafeExecute(Action<AgentCommunicationServiceClient> operation);

        TReturn SafeExecute<TReturn>(Func<AgentCommunicationServiceClient, TReturn> operation);
    }
}