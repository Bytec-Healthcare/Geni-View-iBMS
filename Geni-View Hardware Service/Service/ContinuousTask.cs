using System;
using System.Threading;
using System.Threading.Tasks;

namespace GeniView.Hardware.Service
{
    public enum TaskStatus
    {
        Starting,
        Started,
        Stopping,
        Stopped
    }

    /// <summary>
    /// Represents a task that runs continuously until stopped.
    /// </summary>
    public abstract class ContinuousTask
    {
        private static object _syncRoot = new Object();
        private CancellationTokenSource _cancelTokenSource;
        private TaskStatus _status = TaskStatus.Stopped;

        /// <summary>
        /// Occurs when the task <see cref="Status"/> changes.
        /// </summary>
        public event EventHandler<TaskStatus> StatusChanged;

        /// <summary>
        /// Starts the task.
        /// </summary>
        public void Start()
        {
            // Don't take action if status is transitioning or started.
            if (Status != TaskStatus.Stopped)
                return;

            Status = TaskStatus.Starting;

            _cancelTokenSource = new CancellationTokenSource();

            Task.Factory.StartNew(
                () => StartTask(_cancelTokenSource.Token),
                _cancelTokenSource.Token,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default
                );
        }

        private async void StartTask(CancellationToken cancellationToken)
        {
            Status = TaskStatus.Started;

            try
            {
                await ExecuteTaskAsync(cancellationToken);
            }
            catch { } // Ignore errors, task being executed should deal with its own errors.

            Status = TaskStatus.Stopped;
        }

        /// <summary>
        /// Override this method to do the actual work. The job should be stopped as soon as <see cref="CancellationToken"/>
        /// is cancelled.
        /// </summary>
        /// <param name="cancellationToken"><see cref="CancellationToken"/> that signals when the task should be stopped.</param>
        protected abstract Task ExecuteTaskAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Stops the task.
        /// </summary>
        public void Stop()
        {
            // Don't take action if status is transitioning or stopped.
            if (Status != TaskStatus.Started)
                return;

            Status = TaskStatus.Stopping;

            _cancelTokenSource.Cancel();
        }

        /// <summary>
        /// Returns the current state of the task.
        /// </summary>
        public TaskStatus Status
        {
            get { return _status; }
            private set
            {
                lock (_syncRoot)
                {
                    if (_status != value)
                    {
                        _status = value;
                        StatusChanged?.Invoke(this, _status);
                    }
                }
            }
        }
    }
}
