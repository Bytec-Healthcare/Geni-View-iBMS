using System;
using System.Collections.ObjectModel;

namespace GeniView.Engineer.Model
{
    public interface IApplicationEventService
    {
        ObservableCollection<ApplicationEvent> ApplicationEvents { get; }

        event EventHandler<ApplicationEvent> NewApplicationEvent;

        void AddEvent(ApplicationEvent applicationEvent, bool showNotification);
    }
}