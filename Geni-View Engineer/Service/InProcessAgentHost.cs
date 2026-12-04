using CoreWCF;
using CoreWCF.Configuration;
using GeniView.Hardware.Service;
using GeniView.Hardware.Service.Communication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NLog;
using System;
using System.Net;
using System.ServiceProcess;
using System.Threading.Tasks;

namespace GeniView.Engineer.Service
{
    /// <summary>
    /// Hosts the dock monitor and the local device API inside this process,
    /// so Geni-View Service does not need a separate Agent Windows service.
    /// </summary>
    public static class InProcessAgentHost
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private static readonly object Sync = new object();
        private static IHost _host;

        public static bool IsListening { get; private set; }

        public static async Task StartAsync()
        {
            if (IsListening)
                return;

            lock (Sync)
            {
                if (_host != null)
                    return;
            }

            ReleaseDockFromInstalledAgent();
            Logger.Info("Starting the in-process device link.");

            IHost host = Host.CreateDefaultBuilder()
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseSetting(WebHostDefaults.PreferHostingUrlsKey, "false");
                    webBuilder.UseUrls("http://127.0.0.1:0");
                    webBuilder.UseNetTcp(IPAddress.Loopback, 8733);
                    webBuilder.ConfigureServices(services =>
                    {
                        services.AddServiceModelServices();
                        services.AddServiceModelMetadata();
                    });
                    webBuilder.Configure(app =>
                    {
                        app.UseServiceModel(serviceBuilder =>
                        {
                            serviceBuilder.AddService<AgentCommunicationService>(serviceOptions =>
                            {
                                serviceOptions.DebugBehavior.IncludeExceptionDetailInFaults = true;
                            });

                            NetTcpBinding binding = new NetTcpBinding(SecurityMode.None)
                            {
                                MaxReceivedMessageSize = 20000000,
                                SendTimeout = TimeSpan.FromMinutes(10),
                                ReceiveTimeout = TimeSpan.FromMinutes(10)
                            };
                            serviceBuilder.AddServiceEndpoint<AgentCommunicationService, IAgentCommunicationService>(
                                binding,
                                "/GeniView/Agent");
                        });

                        IHostApplicationLifetime lifetime = app.ApplicationServices.GetRequiredService<IHostApplicationLifetime>();
                        lifetime.ApplicationStarted.Register(() => AgentServicesManager.Instance.StartServices());
                        lifetime.ApplicationStopping.Register(() => AgentServicesManager.Instance.StopServices());
                    });
                })
                .Build();

            await host.StartAsync().ConfigureAwait(false);

            lock (Sync)
            {
                _host = host;
                IsListening = true;
            }

            Logger.Info("In-process device link is listening on net.tcp://localhost:8733/GeniView/Agent.");
        }

        public static async Task StopAsync()
        {
            IHost host;

            lock (Sync)
            {
                host = _host;
                _host = null;
                IsListening = false;
            }

            if (host == null)
                return;

            Logger.Info("Stopping the in-process device link.");
            await host.StopAsync().ConfigureAwait(false);
            host.Dispose();
        }

        /// <summary>
        /// The installed Geni-View Agent service talks to the same dock. Two processes
        /// reading that link swap replies, so charge and temperature vanish and return.
        /// </summary>
        private static void ReleaseDockFromInstalledAgent()
        {
            try
            {
                using (ServiceController service = new ServiceController("gvagent"))
                {
                    if (service.Status == ServiceControllerStatus.Stopped || service.Status == ServiceControllerStatus.StopPending)
                        return;

                    Logger.Info("Stopping the installed Geni-View Agent service so this app can use the dock.");
                    service.Stop();
                    service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                    Logger.Info("Installed Geni-View Agent service stopped.");
                }
            }
            catch (InvalidOperationException ex) when (ex.Message.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // The service is not installed on this machine.
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "The installed Geni-View Agent service is still running. Live readings can drop out while both are talking to the dock.");
            }
        }
    }
}
