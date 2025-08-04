using System;

namespace GeniView.Engineer.Model
{
    public class ApplicationEvent
    {
        public NotificationTypes EventType { get; set; }

        public string EventMessage { get; set; }

        public DateTime EventTime { get; set; }
    }
}
