using GeniView.Hardware.Service;
using NLog;
using System.Reflection;
using System.ServiceModel;
using System.ServiceProcess;

namespace GeniView.Agent
{
    public partial class GeniViewAgentService : ServiceBase
    {
        // Hosts WCF services.
        private ServiceHost _serviceHost;

        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private AgentServicesManager _agentServicesManager;

        public GeniViewAgentService()
        {
            InitializeComponent();
        }

        protected override void OnStart(string[] args)
        {
            _logger.Info($"Geni-View Agent version {Assembly.GetEntryAssembly().GetName().Version} starting.");

            if (_serviceHost != null)
            {
                _serviceHost.Close();
                _serviceHost = null;
            }

            if (_agentServicesManager != null)
            {
                // TODO: Check if there's enough time to stop and start all services.
                //       If stopping services, stop/start commands might not work.
                _agentServicesManager.StopServices();
                _agentServicesManager = null;
            }

            // Create and start system monitor.
            _agentServicesManager = AgentServicesManager.Instance;
            _agentServicesManager.StartServices();

            // Create the service.
            _serviceHost = new ServiceHost(typeof(Hardware.Service.Communication.AgentCommunicationService));

            // Start listening to requests.
            _serviceHost.Open();

            _logger.Info($"Geni-View Agent started.");
        }

        protected override void OnStop()
        {
            _logger.Info("Geni-View Agent stopping.");

            // Shut down the host.
            if (_serviceHost != null)
            {
                _serviceHost.Close();
                _serviceHost = null;
            }

            // Stop system monitor.
            if (_agentServicesManager != null)
            {
                _agentServicesManager.StopServices();
                _agentServicesManager = null;
            }

            _logger.Info("Geni-View Agent stopped.");
        }
    }
}
