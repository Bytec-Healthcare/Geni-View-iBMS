using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Engineer.GeniViewAgentCommunicationService;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GeniView.Engineer.Model
{
    public class AgentCommunicationServiceCallback : IAgentCommunicationServiceCallback
    {
        public event EventHandler<DeviceChangedEventArgs<Device>> DeviceChanged;
        public event EventHandler<Device> AgentDeviceDataAvailable;
        public event EventHandler<ActiveDeviceEventsChangedEventArgs> ActiveDeviceEventsChanged;

        public void DeviceChangedCallback(Device device, DeviceChangedEventTypes eventType, List<Device> allDevices)
        {
            // Raise within task so as not to block the channel.
            Task.Run(() => DeviceChanged?.Invoke(this, new DeviceChangedEventArgs<Device>(device, eventType, allDevices)));
        }

        public void AgentDeviceDataAvailableCallback(Device device)
        {
            // Raise within task so as not to block the channel.
            Task.Run(() => AgentDeviceDataAvailable?.Invoke(this, device));
        }

        public void ActiveDeviceEventsChangedCallback(List<DeviceEvent> addedEvents, List<DeviceEvent> removedEvents, List<DeviceEvent> allEvents)
        {
            // Raise within task so as not to block the channel.
            Task.Run(() => ActiveDeviceEventsChanged?.Invoke(this, new ActiveDeviceEventsChangedEventArgs(addedEvents, removedEvents, allEvents)));
        }
    }
}
