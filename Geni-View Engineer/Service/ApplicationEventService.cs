using GeniView.Engineer.Model;
using System;
using System.Collections.ObjectModel;

namespace GeniView.Engineer.Service
{
    public class ApplicationEventService : IApplicationEventService
    {
        private ObservableCollection<ApplicationEvent> _deviceEvents;

        private ISystemTrayIconService _systemTrayIconService;
        private IDialogService _dialogService;

        public event EventHandler<ApplicationEvent> NewApplicationEvent;

        public ApplicationEventService(ISystemTrayIconService systemTrayIconService, IDialogService dialogservice)
        {
            _systemTrayIconService = systemTrayIconService;
            _dialogService = dialogservice;

            _deviceEvents = new ObservableCollection<ApplicationEvent>();

            AddEvent(new ApplicationEvent() { EventType = NotificationTypes.Information, EventMessage = "Device event monitoring started", EventTime = DateTime.Now }, false);
        }

        public void AddEvent(ApplicationEvent applicationEvent, bool showNotification)
        {
            App.Current.Dispatcher.Invoke(() =>
            {
                _deviceEvents.Insert(0, applicationEvent);

                // Raise the event.
                if (NewApplicationEvent != null)
                    NewApplicationEvent(this, applicationEvent);

                // Either show window notification or tray notification depending on MainWindow status.
                //if (App.Current.MainWindow == null)
                //{
                if (showNotification)
                    _systemTrayIconService.ShowNotification(applicationEvent.EventType, applicationEvent.EventMessage);
                //}
                //else
                //{
                //    //_dialogService.ShowMessage(deviceEvent.EventMessage, "Device Event");
                //}
            });
        }

        public ObservableCollection<ApplicationEvent> ApplicationEvents
        {
            get
            {
                return _deviceEvents;
            }
        }
    }
}
