using GeniView.Data.Hardware;
using GeniView.Data.Hardware.Event;
using GeniView.Hardware.Service.Communication;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GeniView.Engineer.Model
{
    public class AgentCommunicationServiceCallback : IAgentCommunicationServiceCallbackContract
    {
        public event EventHandler<DeviceChangedEventArgs<Device>> DeviceChanged;
        public event EventHandler<Device> AgentDeviceDataAvailable;
        public event EventHandler<ActiveDeviceEventsChangedEventArgs> ActiveDeviceEventsChanged;

        public void DeviceChangedCallback(Device device, DeviceChangedEventTypes eventType, IEnumerable<Device> allDevices)
        {
            // Raise within task so as not to block the channel.
            Task.Run(() => DeviceChanged?.Invoke(this, new DeviceChangedEventArgs<Device>(device, eventType, allDevices)));
        }

        public void AgentDeviceDataAvailableCallback(Device device)
        {
            // Raise within task so as not to block the channel.
            Task.Run(() => AgentDeviceDataAvailable?.Invoke(this, device));
        }

        public void ActiveDeviceEventsChangedCallback(IEnumerable<DeviceEvent> addedEvents, IEnumerable<DeviceEvent> removedEvents, IEnumerable<DeviceEvent> allEvents)
        {
            // Raise within task so as not to block the channel.
            Task.Run(() => ActiveDeviceEventsChanged?.Invoke(this, new ActiveDeviceEventsChangedEventArgs(addedEvents, removedEvents, allEvents)));
        }
    }
}
