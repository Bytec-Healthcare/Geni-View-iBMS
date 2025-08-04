using GeniView.Hardware.Service.Agent;
using GeniView.Hardware.Service.Repository;
using NLog;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GeniView.Hardware.Service
{
    /// <summary>
    /// Periodically publishes device data to cloud.
    /// Implemented as a thread-safe singleton. Source: https://msdn.microsoft.com/en-us/library/ff650316.aspx.
    /// </summary>
    internal sealed class DeviceDataPublishService : ContinuousTask
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private DeviceDataPublisher _dataPublisher = new DeviceDataPublisher();

        private static volatile DeviceDataPublishService instance;
        private static object syncRoot = new Object();

        private DeviceDataPublishService() { }

        public static DeviceDataPublishService Instance
        {
            get
            {
                if (instance == null)
                {
                    lock (syncRoot)
                    {
                        if (instance == null)
                        {
                            instance = new DeviceDataPublishService();
                            instance.StatusChanged += Instance_StatusChanged;
                        }
                    }
                }

                return instance;
            }
        }

        private static void Instance_StatusChanged(object sender, TaskStatus e)
        {
            _logger.Info($"Device Data Publish Service {e}.");
        }

        protected override async Task ExecuteTaskAsync(CancellationToken cancellationToken)
        {
            var tasks = new List<Task>
            {
                StartPublishingAgentDeviceDataAsync(cancellationToken),
                StartPublishingInternalDeviceDataAsync(cancellationToken)
            };

            try
            {
                await Task.WhenAll(tasks);
            }
            catch (Exception)
            { }
        }

        private async Task StartPublishingAgentDeviceDataAsync(CancellationToken cancellationToken)
        {
            try
            {
                // Check if already canceled.
                cancellationToken.ThrowIfCancellationRequested();

                while (true)
                {
                    _dataPublisher.PublishAgentDeviceData(cancellationToken);

                    await Task.Delay(TimeSpan.FromMinutes(AgentSettingsManager.GetSettings().DeviceDataPublishIntervalMinutes), cancellationToken);

                    // Check for cancellation.
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            catch (Exception)
            {
            }
        }

        private async Task StartPublishingInternalDeviceDataAsync(CancellationToken cancellationToken)
        {
            try
            {
                // Check if already canceled.
                cancellationToken.ThrowIfCancellationRequested();

                while (true)
                {
                    _dataPublisher.PublishInternalDeviceData(cancellationToken);

                    await Task.Delay(TimeSpan.FromMinutes(AgentSettingsManager.GetSettings().DeviceDataPublishIntervalMinutes), cancellationToken);

                    // Check for cancellation.
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
