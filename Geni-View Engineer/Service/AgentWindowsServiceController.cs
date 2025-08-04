using NLog;
using System;
using System.Diagnostics;
using System.ServiceProcess;
using System.Threading.Tasks;

namespace GeniView.Engineer.Service
{
    public class AgentWindowsServiceController
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private const string AGENT_WINDOWS_SERVICE_NAME = "Geni-View Agent";
        private ServiceController _agentWindowsService;

        public bool IsRunning
        {
            get
            {
                try
                {
#if DEBUG
                    return true;
#endif

                    // Need to call this to get latest status.
                    _agentWindowsService.Refresh();

                    return _agentWindowsService.Status == ServiceControllerStatus.Running;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        public AgentWindowsServiceController()
        {
            _agentWindowsService = new ServiceController(AGENT_WINDOWS_SERVICE_NAME);
        }

        public async Task StartAsync(TimeSpan timeout)
        {
            var task = Task.Run(() =>
            {
                _logger.Info("Starting Agent Windows Service.");

                // Need to call this to get latest status.
                _agentWindowsService.Refresh();

                if (_agentWindowsService.Status == ServiceControllerStatus.Running)
                    return;

                var p = Process.Start(new ProcessStartInfo
                {
                    FileName = "net",
                    Arguments = $"start \"{AGENT_WINDOWS_SERVICE_NAME}\"",
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    Verb = "runas"
                });
                p.WaitForExit();

                _agentWindowsService.WaitForStatus(ServiceControllerStatus.Running, timeout);

                _logger.Info("Starting Agent Windows Service succeeded.");
            });

            try
            {
                await task;
            }
            catch (Exception ex)
            {
                string message = "Starting Agent Windows Service failed.";

                _logger.Error(ex, message);

                throw new Exception(message, ex);
            }
        }

        public async Task StopAsync(TimeSpan timeout)
        {
            var task = Task.Run(() =>
            {
                _logger.Info("Stopping Agent Windows Service.");

                // Need to call this to get latest status.
                _agentWindowsService.Refresh();

                if (!_agentWindowsService.CanStop)
                    return;

                var p = Process.Start(new ProcessStartInfo
                {
                    FileName = "net",
                    Arguments = $"stop \"{AGENT_WINDOWS_SERVICE_NAME}\"",
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    Verb = "runas"
                });
                p.WaitForExit();

                _agentWindowsService.WaitForStatus(ServiceControllerStatus.Stopped, timeout);

                _logger.Info("Stopping Agent Windows Service succeeded.");
            });

            try
            {
                await task;
            }
            catch (Exception ex)
            {
                string message = "Stopping Agent Windows Service failed.";

                _logger.Error(ex, message);

                throw new Exception(message, ex);
            }
        }
    }
}
