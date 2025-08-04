using GalaSoft.MvvmLight;
using GeniView.Engineer.Model;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace GeniView.Engineer.ViewModel
{
    public class ApplicationEventViewModel : ViewModelBase, IDisposable
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();
        private IApplicationEventService _applicationEventService;

        public ApplicationEventViewModel(IApplicationEventService applicationEventService)
        {
            if (IsInDesignMode)
            {
                // Code runs in Blend --> create design time data.
#if DEBUG
                ApplicationEvents = DesignData.ApplicationEventServiceDesignData.ApplicationEvents;
#endif
            }
            else
            {
                // Code runs "for real"

                _applicationEventService = applicationEventService;
                ApplicationEvents = _applicationEventService.ApplicationEvents;

                // Use the same collection, but return recent events for RecentDeviceEvents.
                ApplicationEvents.CollectionChanged += (o, e) =>
                  {
                      RaisePropertyChanged(RecentApplicationEventsPropertyName);
                  };
            }
        }

        public void Dispose()
        {
            System.Diagnostics.Debug.WriteLine("DeviceInformationViewModel disposing...");

            _applicationEventService = null;
        }

        #region Commands


        #endregion

        #region Properties

        /// <summary>
        /// The <see cref="IsBusy" /> property's name.
        /// </summary>
        public const string IsBusyPropertyName = "IsBusy";

        private bool _isBusy = true;

        /// <summary>
        /// Sets and gets the IsBusy property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsBusy
        {
            get
            {
                return _isBusy;
            }

            private set
            {
                if (_isBusy == value)
                {
                    return;
                }

                _isBusy = value;
                RaisePropertyChanged(IsBusyPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="ApplicationEvents" /> property's name.
        /// </summary>
        public const string ApplicationEventsPropertyName = "ApplicationEvents";

        private ObservableCollection<ApplicationEvent> _applicationEvents = null;

        /// <summary>
        /// Sets and gets the ApplicationEvents property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public ObservableCollection<ApplicationEvent> ApplicationEvents
        {
            get
            {
                return _applicationEvents;
            }

            set
            {
                if (_applicationEvents == value)
                {
                    return;
                }

                _applicationEvents = value;
                RaisePropertyChanged(ApplicationEventsPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="RecentApplicationEvents" /> property's name.
        /// </summary>
        public const string RecentApplicationEventsPropertyName = "RecentApplicationEvents";

        /// <summary>
        /// Sets and gets the RecentApplicationEvents property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public IEnumerable<ApplicationEvent> RecentApplicationEvents
        {
            get
            {
                return ApplicationEvents.Take(50);
            }
        }

        #endregion

    }
}

