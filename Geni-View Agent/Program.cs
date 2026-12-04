using CoreWCF;
using CoreWCF.Configuration;
using GeniView.Hardware.Service;
using GeniView.Hardware.Service.Communication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NLog;
using System.Net;
using System.Reflection;

namespace GeniView.Agent
{
    public static class Program
    {
        public static void Main(string[] args)
        {
            Logger logger = LogManager.GetCurrentClassLogger();
            logger.Info($"Geni-View Service agent {Assembly.GetEntryAssembly().GetName().Version} starting.");

            IHost host = Host.CreateDefaultBuilder(args)
                .UseWindowsService(options => options.ServiceName = "Geni-View Service")
                .ConfigureWebHostDefaults(webBuilder =>
                {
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
                                MaxReceivedMessageSize = 20000000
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

            host.Run();
            logger.Info("Geni-View Service agent stopped.");
        }
    }
}
