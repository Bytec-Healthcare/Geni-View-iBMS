/*
  In App.xaml:
  <Application.Resources>
      <vm:ViewModelLocator xmlns:vm="clr-namespace:GeniView.Engineer" x:Key="ViewModelLocator"/>
  </Application.Resources>
  
  In the View:
  DataContext="{Binding Source={StaticResource ViewModelLocator}, Path=ViewModelName}"

  You can also use Blend to do all this with the tool's support.
  See http://www.galasoft.ch/mvvm
*/

using CommonServiceLocator;
using GeniView.Engineer.Model;

namespace GeniView.Engineer.ViewModel
{
    /// <summary>
    /// This class contains static references to all the view models in the
    /// application and provides an entry point for the bindings.
    /// </summary>
    public class ViewModelLocator
    {
        /// <summary>
        /// Initializes a new instance of the ViewModelLocator class.
        /// </summary>
        public ViewModelLocator()
        {
            // IoC and MVVM Light design-time support was very hard to get it working right.
            // The following is the sequence of events that needs to happen exactly to make it work:
            //  1. App constructor is called. Too early to access its resources. ViewModelLocator is one.
            //  2. App Startup is called. Access ViewModelLocator resource so it's initialized.
            //  3. ViewModelLocator constructor is called. Call App.Bootstrap to init IoC.
            //     If called within App, design-time data is not shown for some reason.
            //  4. Create ViewModel properties to assign to View DataContext.
            //       In the View:
            //       DataContext="{Binding Source={StaticResource ViewModelLocator}, Path=ViewModelName}"

            App.Bootstrap();
        }

        public MainWindowViewModel MainWindowViewModel
        {
            get
            {
                return ServiceLocator.Current.GetInstance<MainWindowViewModel>();
            }
        }

        public NotifyIconViewModel NotifyIconViewModel
        {
            get
            {
                // Accessing NotifyIconViewModel directly appears to create implicit registration and affecting
                // item lifestyle (from singleton to transient) which causes error. So we access via interface.
                return ServiceLocator.Current.GetInstance<ISystemTrayIconService>() as NotifyIconViewModel;
            }
        }

        public DeviceInformationViewModel DeviceInformationViewModel
        {
            get
            {
                return ServiceLocator.Current.GetInstance<DeviceInformationViewModel>();
            }
        }

        public BatteryInformationViewModel BatteryInformationViewModel
        {
            get
            {
                return ServiceLocator.Current.GetInstance<BatteryInformationViewModel>();
            }
        }

        public DeviceEventsViewModel DeviceEventsViewModel
        {
            get
            {
                return ServiceLocator.Current.GetInstance<DeviceEventsViewModel>();
            }
        }

        public DeviceLogsViewModel DeviceLogsViewModel
        {
            get
            {
                return ServiceLocator.Current.GetInstance<DeviceLogsViewModel>();
            }
        }

        public DeviceChartsViewModel DeviceChartsViewModel
        {
            get
            {
                return ServiceLocator.Current.GetInstance<DeviceChartsViewModel>();
            }
        }

        public ApplicationEventViewModel ApplicationEventViewModel
        {
            get
            {
                return ServiceLocator.Current.GetInstance<ApplicationEventViewModel>();
            }
        }

        public AgentControlViewModel AgentControlViewModel
        {
            get
            {
                return ServiceLocator.Current.GetInstance<AgentControlViewModel>();
            }
        }

        public ApplicationSettingsViewModel ApplicationSettingsViewModel
        {
            get
            {
                return ServiceLocator.Current.GetInstance<ApplicationSettingsViewModel>();
            }
        }

        public AboutViewModel AboutViewModel
        {
            get
            {
                return ServiceLocator.Current.GetInstance<AboutViewModel>();
            }
        }
    }
}