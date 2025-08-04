using GeniView.Engineer.Model;
using System;
using System.Collections.ObjectModel;

namespace GeniView.Engineer.DesignData
{
    public class DesignTimeApplicationEventService : IApplicationEventService
    {
        public ObservableCollection<ApplicationEvent> ApplicationEvents
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public event EventHandler<ApplicationEvent> NewApplicationEvent;

        public void AddEvent(ApplicationEvent applicationEvent, bool showNotification)
        {
            throw new NotImplementedException();
        }
    }
}
