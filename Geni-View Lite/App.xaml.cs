using CommonServiceLocator;
using GeniView.Engineer.Model;
using GeniView.Engineer.Service;
using GeniView.Engineer.ViewModel;
using NLog;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;

namespace GeniView.Lite
{
    public partial class App : Application
    {
        public const string AppTitle = "Geni-View Lite";

        public static readonly string AppDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Bytec",
            "Geni-View Lite");

        public App()
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            try
            {
                LogManager.Configuration.Variables["appdatafolder"] = AppDataFolder;
            }
            catch (Exception)
            {
            }
        }

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            Directory.CreateDirectory(AppDataFolder);
            GeniView.Hardware.Service.Repository.GeniViewDataPaths.DataDirectory = AppDataFolder;
            Resources["ViewModelLocator"] = new ViewModelLocator();

            try
            {
                Task.Run(() => InProcessAgentHost.StartAsync()).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                LogManager.GetCurrentClassLogger().Error(ex, "The device link did not start.");
            }

            try
            {
                IAgentCommunicationServiceManager service = ServiceLocator.Current.GetInstance<IAgentCommunicationServiceManager>();
                MainWindow window = new MainWindow(service);
                MainWindow = window;
                window.Show();
            }
            catch (Exception ex)
            {
                System.IO.File.WriteAllText(System.IO.Path.Combine(AppDataFolder, "startup-error.txt"), ex.ToString());
                LogManager.GetCurrentClassLogger().Error(ex, "The window did not open.");
                Shutdown();
            }
        }

        private void Application_Exit(object sender, ExitEventArgs e)
        {
            try
            {
                Task.Run(() => InProcessAgentHost.StopAsync()).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                LogManager.GetCurrentClassLogger().Error(ex, "Stopping the device link failed.");
            }
        }
    }
}
