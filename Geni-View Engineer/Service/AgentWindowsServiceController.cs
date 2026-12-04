using NLog;
using System;
using System.Threading.Tasks;

namespace GeniView.Engineer.Service
{
    /// <summary>
    /// Controls the device link that runs inside Geni-View Service.
    /// </summary>
    public class AgentWindowsServiceController
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        public bool IsRunning
        {
            get { return InProcessAgentHost.IsListening; }
        }

        public async Task StartAsync(TimeSpan timeout)
        {
            _logger.Info("Starting the in-process device link.");
            await InProcessAgentHost.StartAsync();
            _logger.Info("In-process device link start finished.");
        }

        public async Task StopAsync(TimeSpan timeout)
        {
            _logger.Info("Stopping the in-process device link.");
            await InProcessAgentHost.StopAsync();
            _logger.Info("In-process device link stopped.");
        }
    }
}
