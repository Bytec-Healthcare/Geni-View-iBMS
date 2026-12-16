using CommonServiceLocator;
using GalaSoft.MvvmLight;
using GeniView.Engineer.Model;
using GeniView.Engineer.Service;
using GeniView.Engineer.View;
using GeniView.Engineer.ViewModel;
using GeniView.WidgetHost;
using Hardcodet.Wpf.TaskbarNotification;
using NLog;
using SimpleInjector;
using System;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;

namespace GeniView.Engineer
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        // NOTE: There are two builds according to Bytec document titled "Geni-View Feature Matrix".
        // ENGINEER - fully featured app for Bytec engineers.
        // USER - limited app for Bytec customers. This version has password protected features.
#if ENGINEER
        public const string APP_TITLE = "Geni-View Service";
        public static readonly string APP_DATA_FOLDER = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + @"\Bytec\" + APP_TITLE;
#endif

#if USER
        public const string APP_TITLE = "Geni-View User";
        public static readonly string APP_DATA_FOLDER = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + @"\Bytec\" + APP_TITLE;
#endif

        public static TaskbarIcon NotifyIcon { get; private set; }

        public static WidgetWindow WidgetWindow { get; private set; }

        private static Logger _logger = LogManager.GetCurrentClassLogger();

        public App()
        {
            // Set log file location based on build configuration.
            LogManager.Configuration.Variables["appdatafolder"] = APP_DATA_FOLDER;

            // For tray minimization.
            ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;
        }

        public static Container Bootstrap()
        {
            // Create the container as usual.
            var container = new Container();
            container.Options.EnableAutoVerification = false;

            SimpleInjectorServiceLocatorAdapter adapter = new SimpleInjectorServiceLocatorAdapter(container);
            ServiceLocator.SetLocatorProvider(() => adapter);

            if (ViewModelBase.IsInDesignModeStatic)
            {
                // Create design time view services and models
#if DEBUG
                // Register device event service.
                container.Register<IApplicationEventService, DesignData.DesignTimeApplicationEventService>(Lifestyle.Singleton);

                // Register design time device service custom service client wrapper.
                container.Register<Model.IAgentCommunicationServiceManager, DesignData.DesignTimeAgentCommunicationServiceManager>(Lifestyle.Singleton);
#endif
            }
            else
            {
                // Create run time view services and models

                // Register device event service.
                container.Register<IApplicationEventService, ApplicationEventService>(Lifestyle.Singleton);

                // Register device service custom service client wrapper.
                container.Register<IAgentCommunicationServiceManager, AgentCommunicationServiceManager>(Lifestyle.Singleton);
            }

            // Register authentication service.
            container.Register<IAuthenticationService, AuthenticationService>(Lifestyle.Singleton);

            // Register dialog service.
            container.Register<IDialogService, DialogService>(Lifestyle.Singleton);

            // Register notify icon service.
            container.Register<ISystemTrayIconService, NotifyIconViewModel>(Lifestyle.Singleton);

            // Register tray icon manager service.
            container.Register<SystemTrayIconManagerService>(Lifestyle.Singleton);

            // Register application updater service.
            container.Register<ApplicationUpdaterService>(Lifestyle.Singleton);

            // Register agent windows controller.
            container.Register<AgentWindowsServiceController>(Lifestyle.Singleton);

            // Register your windows and view models:
            container.Register<MainWindow>();
            container.Register<MainWindowViewModel>();
            container.Register<DeviceInformationViewModel>();
            container.Register<BatteryInformationViewModel>();
            container.Register<DeviceEventsViewModel>();
            container.Register<DeviceLogsViewModel>();
            container.Register<DeviceChartsViewModel>();
            container.Register<ApplicationEventViewModel>();
            container.Register<AgentControlViewModel>();
            container.Register<ApplicationSettingsViewModel>();
            container.Register<AboutViewModel>();

            // Calling this throws exception due to ViewModelLocator.
            //container.Verify();

            return container;
        }

        public static void InitTrayIconManager()
        {
            var trayIconManager = ServiceLocator.Current.GetInstance<SystemTrayIconManagerService>();
        }

        public static void InitDesktopWidget()
        {
            var appSettings = ApplicationSettingsManager.GetSettings();

            if (appSettings.DesktopWidgetEnabled)
            {
                if (WidgetWindow == null)
                {
                    WidgetWindow = new WidgetWindow();
                    WidgetWindow.Content = new DesktopWidget(ServiceLocator.Current.GetInstance<Model.IAgentCommunicationServiceManager>());

                    WidgetWindow.PreviewMouseUp += (o, ev) =>
                    {
                        // Save widget position.
                        var settings = ApplicationSettingsManager.GetSettings();
                        settings.DesktopWidgetPositionLeft = WidgetWindow.Left;
                        settings.DesktopWidgetPositionTop = WidgetWindow.Top;

                        ApplicationSettingsManager.SaveSettings(settings);
                    };

                    WidgetWindow.Show();
                }

                // Update position.
                WidgetWindow.Left = appSettings.DesktopWidgetPositionLeft;
                WidgetWindow.Top = appSettings.DesktopWidgetPositionTop;
            }
            else
            {
                if (WidgetWindow != null)
                {
                    WidgetWindow.Close();
                    WidgetWindow = null;
                }
            }
        }

        public static void InitAppUpdater()
        {
            var appUpdater = ServiceLocator.Current.GetInstance<ApplicationUpdaterService>();
            var appSettings = ApplicationSettingsManager.GetSettings();
            if (appSettings.PeriodicUpdateCheckEnabled)
                appUpdater.StartMonitoringUpdate();
            else
                appUpdater.StopMonitoringUpdate();
        }

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            _logger.Info($"{APP_TITLE} version {Assembly.GetEntryAssembly().GetName().Version} has started.");

            try
            {
                GeniView.Hardware.Service.Repository.GeniViewDataPaths.DataDirectory = APP_DATA_FOLDER;
                GeniView.Hardware.Service.Repository.HistoricalAgentLogImport.ImportIfPresent();
                GeniView.Hardware.Service.Repository.SiblingHistoryImport.ImportIfPresent();
                Task.Run(() => InProcessAgentHost.StartAsync()).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "The in-process device link did not start. Live dock data will stay unavailable until it is started from Tools.");
            }

            // Call ViewModelLocator so that it gets initialized.
            var d = this.FindResource("ViewModelLocator");

            // Create the notifyicon (it's a resource declared in NotifyIconResources.xaml
            NotifyIcon = (TaskbarIcon)FindResource("NotifyIcon");

            MainWindow = ServiceLocator.Current.GetInstance<MainWindow>();
            MainWindow.Show();

            // Init tray icon manager.
            InitTrayIconManager();

            // Init desktop widget.
            InitDesktopWidget();

            // Init application updater.
            InitAppUpdater();
        }

        private void Application_Exit(object sender, ExitEventArgs e)
        {
            _logger.Info($"{APP_TITLE} is shutting down.");
            try
            {
                NotifyIcon?.Dispose();
                NotifyIcon = null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Removing the tray icon failed.");
            }
            try
            {
                Task.Run(() => InProcessAgentHost.StopAsync()).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Stopping the in-process device link failed.");
            }
        }
    }
}
