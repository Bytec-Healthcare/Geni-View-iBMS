using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Data.Hardware;
using GeniView.Hardware.Service.Repository;
using GeniView.Engineer.Model;
using NLog;
using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Legends;
using OxyPlot.Series;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;

namespace GeniView.Engineer.ViewModel
{
    public class DeviceChartsViewModel : ViewModelBase, IDisposable
    {
        private static Logger _logger = LogManager.GetCurrentClassLogger();

        private IAgentCommunicationServiceManager _serviceManager;
        private IDialogService _dialogService;

        private bool _isRunning = true;
        private bool _chartOutdated = false;

        public event EventHandler DeviceChartUpdated;

        public DeviceChartsViewModel(IAgentCommunicationServiceManager serviceManager, IDialogService dialogService)
        {
            if (IsInDesignMode)
            {
                // Code runs in Blend --> create design time data.
#if DEBUG

#endif
            }
            else
            {
                // Code runs "for real"
                FromDate = DateTime.Now.AddDays(-7);
                ToDate = DateTime.Now;

                _serviceManager = serviceManager;
                _serviceManager.AgentCommunicationStatusChanged += _serviceManager_AgentCommunicationStatusChanged;
                _serviceManager.AgentDeviceDataAvailable += _serviceManager_AgentDeviceDataAvailable;

                _dialogService = dialogService;

                CompositionTarget.Rendering += CompositionTarget_Rendering;

                Initialize();
            }
        }

        private void Initialize()
        {
            IsServiceOffline = !_serviceManager.IsAgentCommunicationOpen;

            if (!IsServiceOffline)
            {
                CreateDeviceChartPlotModel();

                ClearDeviceList();
                PopulateDeviceList(false);
            }
            else
            {
                ClearDeviceList();
            }
        }

        public void Dispose()
        {
            System.Diagnostics.Debug.WriteLine("DeviceChartsViewModel disposing...");

            CompositionTarget.Rendering -= CompositionTarget_Rendering;
            _isRunning = false;

            if (_serviceManager != null)
            {
                _serviceManager.AgentCommunicationStatusChanged -= _serviceManager_AgentCommunicationStatusChanged;
                _serviceManager.AgentDeviceDataAvailable -= _serviceManager_AgentDeviceDataAvailable;
                _serviceManager = null;
            }
        }

        private void _serviceManager_AgentCommunicationStatusChanged(object sender, EventArgs e)
        {
            App.Current.Dispatcher.Invoke(() => Initialize());
        }

        private void _serviceManager_AgentDeviceDataAvailable(object sender, Device e)
        {
            // Applicable only to live mode. Make sure the event device is same as selected device.
            if (_isRunning && IsLiveMode)
            {
                if (SelectedDevice != null && SelectedDevice.SerialNumber == e.SerialNumber)
                {
                    UpdateLiveChartData(e);
                }
            }
        }

        private async void UpdateLiveChartData(Device device)
        {
            var model = GetLiveDeviceChartsData(device);
            await UpdateDeviceChartAsync(model, false);
        }

        private void CompositionTarget_Rendering(object sender, EventArgs e)
        {
            // Update plot if has new data.
            if (_chartOutdated)
            {
                // To prevent chart showing 1900 year when empty.
                if (DeviceChartPlotModel.Series.Count == 0)
                    DeviceChartPlotModel.Axes[0].Minimum = DateTimeAxis.ToDouble(DateTime.Now);
                else
                    DeviceChartPlotModel.Axes[0].Minimum = double.NaN;

                DeviceChartPlotModel.InvalidatePlot(true);

                _chartOutdated = false;
            }
        }

        private void PopulateDeviceList(bool isLiveMode)
        {
            try
            {
                if (isLiveMode)
                {
                    Devices = _serviceManager.SafeExecute(x => x.GetDevices());
                }
                else
                {
                    var deviceList = new List<Device>();
                    try
                    {
                        var loggedDevices = _serviceManager.SafeExecute(x => x.GetLoggedDevices());
                        if (loggedDevices != null)
                            deviceList.AddRange(loggedDevices);
                    }
                    catch (Exception ex)
                    {
                        _logger.Error(ex, "Obtaining list of Devices from repository failed.");
                    }

                    var connected = _serviceManager.SafeExecute(x => x.GetDevices());
                    if (connected != null)
                    {
                        foreach (var device in connected)
                        {
                            if (device == null || string.IsNullOrWhiteSpace(device.SerialNumber))
                                continue;

                            if (!deviceList.Any(d => d.SerialNumber == device.SerialNumber))
                                deviceList.Add(device);
                        }
                    }

                    Devices = deviceList;
                }

                if (Devices != null && Devices.Count() > 0)
                    SelectedDevice = Devices.First();
            }
            catch (Exception ex)
            {
                ClearDeviceList();

                _logger.Error(ex, "Obtaining Device list from repository failed.");
            }
        }

        private void ClearDeviceList()
        {
            Devices = null;
            SelectedDevice = null;
        }

        private void CreateDeviceChartPlotModel()
        {
            var plotModel = new PlotModel();
            //plotModel.Title = "Device Parameters";
            plotModel.TextColor = OxyColors.Gray;
            plotModel.PlotAreaBorderColor = OxyColors.Gray;
            plotModel.Legends.Add(new Legend { LegendPlacement = LegendPlacement.Outside });

            plotModel.MouseDown += (sender, args) =>
            {
                if (args.ChangedButton == OxyMouseButton.Left && args.ClickCount == 2)
                {
                    plotModel.ResetAllAxes();
                    plotModel.InvalidatePlot(false);
                }
            };

            var dateAxis = new DateTimeAxis();

            dateAxis.AxislineColor = OxyColors.Gray;
            dateAxis.TicklineColor = OxyColors.Gray;
            dateAxis.MajorGridlineStyle = LineStyle.Solid;
            dateAxis.Position = AxisPosition.Bottom;
            plotModel.Axes.Add(dateAxis);

            var linearAxis = new LinearAxis();
            linearAxis.AxislineColor = OxyColors.Gray;
            linearAxis.TicklineColor = OxyColors.Gray;
            linearAxis.IsZoomEnabled = false;
            //linearAxis.IsPanEnabled = false;
            linearAxis.MajorGridlineStyle = LineStyle.Solid;
            plotModel.Axes.Add(linearAxis);

            DeviceChartPlotModel = plotModel;
        }

        public DeviceChartDataModel GetLiveDeviceChartsData(Device device)
        {
            try
            {
                if (device == null)
                    return null;

                DeviceChartDataModel data = new DeviceChartDataModel();
                data.ChartSeries = new List<ChartSeries>();

                // Device-wide info.
                ChartSeries sysPowerSeries = new ChartSeries() { Title = "Output Power (W)", Data = new List<ChartSeries.ChartDataPoint>() };
                ChartSeries deviceTemperatureSeries = new ChartSeries() { Title = "Device Temperature (°C)", Data = new List<ChartSeries.ChartDataPoint>() };

                sysPowerSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = device.AgentDeviceLog.Timestamp, Y = device.AgentDeviceLog.PowerOutput.Current * device.AgentDeviceLog.PowerOutput.Voltage });
                deviceTemperatureSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = device.AgentDeviceLog.Timestamp, Y = device.AgentDeviceLog.Status.Temperature });

                data.ChartSeries.Add(sysPowerSeries);
                data.ChartSeries.Add(deviceTemperatureSeries);

                // Info per bay.
                foreach (var item in device.AgentDeviceLog.BayData)
                {
                    if (item.Battery == null)
                        continue;

                    ChartSeries voltageSeries = new ChartSeries() { Title = "Bay " + item.Bay + " Voltage (V)", Data = new List<ChartSeries.ChartDataPoint>() };
                    ChartSeries currentSeries = new ChartSeries() { Title = "Bay " + item.Bay + " Current (A)", Data = new List<ChartSeries.ChartDataPoint>() };
                    ChartSeries chargeSeries = new ChartSeries() { Title = "Bay " + item.Bay + " Charge Level (%)", Data = new List<ChartSeries.ChartDataPoint>() };
                    ChartSeries temperatureSeries = new ChartSeries() { Title = "Bay " + item.Bay + " Internal Temperature (°C)", Data = new List<ChartSeries.ChartDataPoint>() };
                    ChartSeries displayTemperatureSeries = new ChartSeries() { Title = "Bay " + item.Bay + " Display Temperature (°C)", Data = new List<ChartSeries.ChartDataPoint>() };

                    voltageSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Battery.AgentBatteryLog.Timestamp, Y = item.Battery.AgentBatteryLog.OperatingData.Voltage });
                    currentSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Battery.AgentBatteryLog.Timestamp, Y = item.Battery.AgentBatteryLog.OperatingData.Current });
                    chargeSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Battery.AgentBatteryLog.Timestamp, Y = item.Battery.AgentBatteryLog.SlowChangingDataB.DisplayBoardStatus.PerceivedStateOfCharge });
                    temperatureSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Battery.AgentBatteryLog.Timestamp, Y = item.Battery.AgentBatteryLog.SlowChangingDataB.BatteryInternalTemperature });
                    displayTemperatureSeries.Data.Add(new ChartSeries.ChartDataPoint() { X = item.Battery.AgentBatteryLog.Timestamp, Y = item.Battery.AgentBatteryLog.SlowChangingDataB.DisplayBoardTemperature });

                    data.ChartSeries.Add(voltageSeries);
                    data.ChartSeries.Add(currentSeries);
                    data.ChartSeries.Add(chargeSeries);
                    data.ChartSeries.Add(temperatureSeries);
                    data.ChartSeries.Add(displayTemperatureSeries);
                }

                return data;
            }
            catch (Exception ex)
            {
                string message = "Obtaining live device chart data failed.";

                _logger.Error(ex, message);

                _dialogService.ShowMessageBox(NotificationTypes.Critical, "Obtaining live device chart data failed.", ex.Message, NotificationButtons.OK);

                return null;
            }
        }

        private async Task<DeviceChartDataModel> GetDeviceChartDataAsync(Device device, DateTime from, DateTime to)
        {
            int page = 1;

            if (device == null)
            {
                return null;
            }

            DeviceChartDataModel dataModel = new DeviceChartDataModel();
            dataModel.ChartSeries = new List<ChartSeries>();

            if (to.TimeOfDay == TimeSpan.Zero)
                to = to.Date.AddDays(1).AddTicks(-1);

            try
            {
                await Task.Run(() =>
                {
                    while (_isRunning)
                    {
                        DeviceChartDataModel dataModelPage = _serviceManager.SafeExecute(x => x.GetDeviceChartsData(device, from, to, page++));

                        if (_isRunning == false)
                            break;

                        if (dataModelPage == null || dataModelPage.ChartSeries == null)
                            break;

                        foreach (var item in dataModelPage.ChartSeries)
                        {
                            var existingSeries = dataModel.ChartSeries.FirstOrDefault(x => x.Title == item.Title);

                            if (existingSeries != null)
                            {
                                existingSeries.Data.AddRange(item.Data);
                            }
                            else
                            {
                                dataModel.ChartSeries.Add(item);
                            }
                        }
                    }
                });

                _logger.Info("Obtaining device chart data succeeded.");

                if (dataModel.ChartSeries.Count > 0)
                    return dataModel;
                else
                    return null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Obtaining device chart data failed.");

                return null;
            }
        }

        private async Task UpdateDeviceChartAsync(DeviceChartDataModel model, bool clearExistingData)
        {
            if (model != null)
            {
                await Task.Run(() =>
                {
                    foreach (var item in model.ChartSeries)
                    {
                        var lineSeries = DeviceChartPlotModel.Series.FirstOrDefault(x => x.Title == item.Title) as LineSeries;

                        // If series already exists (update case), add new points, else create new series.
                        if (lineSeries != null)
                        {
                            // If not cleared, data must be guaranteed not to repeat/overlap, e.g. when IsLiveMode = false.
                            // If not cleared, overlapping data will cause multiple lines in same series.
                            if (clearExistingData)
                                lineSeries.Points.Clear();

                            item.Data.ToList().ForEach(p => lineSeries.Points.Add(new DataPoint(DateTimeAxis.ToDouble(p.X), LinearAxis.ToDouble(p.Y))));
                        }
                        else
                        {
                            LineSeries newSeries = new LineSeries()
                            {
                                Title = item.Title,

                                // { 0 } the title of the series
                                // { 1 } the title of the x - axis
                                // { 2 } the x - value
                                // { 3 } the title of the y - axis
                                // { 4 } the y - value
                                TrackerFormatString = "{0}\n{1}: {2:F}\n{3}: {4:F}", // Date and percentace display.
                                                                                     //MarkerType = MarkerType.Circle,
                                                                                     //MarkerSize = 2
                            };

                            item.Data.ToList().ForEach(p => newSeries.Points.Add(new DataPoint(DateTimeAxis.ToDouble(p.X), LinearAxis.ToDouble(p.Y))));
                            DeviceChartPlotModel.Series.Add(newSeries);
                        }
                    }
                });
            }
            else
            {
                // No data, remove the previous chart series.
                DeviceChartPlotModel.Series.Clear();
            }

            // Raise the event.
            DeviceChartUpdated?.Invoke(this, EventArgs.Empty);

            // Chart will be updated in CompositionTarget.Rendering
            _chartOutdated = true;
        }

        private void ClearChart()
        {
            DeviceChartPlotModel.Series.Clear();
            DeviceChartPlotModel.ResetAllAxes();

            _chartOutdated = true;
        }

        #region Commands

        private RelayCommand _updateChartCommand;

        /// <summary>
        /// Gets the UpdateChartCommand.
        /// </summary>
        public RelayCommand UpdateChartCommand
        {
            get
            {
                return _updateChartCommand
                    ?? (_updateChartCommand = new RelayCommand(
                    async () =>
                    {
                        if (!IsInDesignMode)
                        {
                            if (SelectedDevice == null)
                                return;

                            IsBusy = true;

                            var model = await GetDeviceChartDataAsync(SelectedDevice, FromDate, ToDate);
                            await UpdateDeviceChartAsync(model, true);

                            IsBusy = false;
                        }
                    },
                    () => IsLiveMode == false && SelectedDevice != null));
            }
        }

        #endregion

        #region Properties

        /// <summary>
        /// The <see cref="IsServiceOffline" /> property's name.
        /// </summary>
        public const string IsServiceOfflinePropertyName = "IsServiceOffline";

        private bool _isServiceOffline = true;

        /// <summary>
        /// Sets and gets the IsServiceOffline property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsServiceOffline
        {
            get
            {
                return _isServiceOffline;
            }

            set
            {
                if (_isServiceOffline == value)
                {
                    return;
                }

                _isServiceOffline = value;
                RaisePropertyChanged(IsServiceOfflinePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="IsBusy" /> property's name.
        /// </summary>
        public const string IsBusyPropertyName = "IsBusy";

        private bool _isBusy = false;

        /// <summary>
        /// Sets and gets the IsBusy property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsBusy
        {
            get
            {
                return _isBusy;
            }

            private set
            {
                if (_isBusy == value)
                {
                    return;
                }

                _isBusy = value;
                RaisePropertyChanged(IsBusyPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="IsLiveMode" /> property's name.
        /// </summary>
        public const string IsLiveModePropertyName = "IsLiveMode";

        private bool _isLiveMode = false;

        /// <summary>
        /// Sets and gets the IsLiveMode property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public bool IsLiveMode
        {
            get
            {
                return _isLiveMode;
            }

            set
            {
                if (_isLiveMode == value)
                {
                    return;
                }

                _isLiveMode = value;

                // Clear the existing data on mode change only.
                ClearChart();

                PopulateDeviceList(_isLiveMode);

                RaisePropertyChanged(IsLiveModePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="Devices" /> property's name.
        /// </summary>
        public const string DevicesPropertyName = "Devices";

        private IEnumerable<Device> _devices = null;

        /// <summary>
        /// Sets and gets the Devices property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public IEnumerable<Device> Devices
        {
            get
            {
                return _devices;
            }

            set
            {
                if (_devices == value)
                {
                    return;
                }

                _devices = value;
                RaisePropertyChanged(DevicesPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="SelectedDevice" /> property's name.
        /// </summary>
        public const string SelectedDevicePropertyName = "SelectedDevice";

        private Device _selectedDevice = null;

        /// <summary>
        /// Sets and gets the SelectedDevice property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public Device SelectedDevice
        {
            get
            {
                return _selectedDevice;
            }

            set
            {
                if (_selectedDevice == value)
                {
                    return;
                }

                _selectedDevice = value;

                ClearChart();

                RaisePropertyChanged(SelectedDevicePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="DeviceChartPlotModel" /> property's name.
        /// </summary>
        public const string DeviceChartPlotModelPropertyName = "DeviceChartPlotModel";

        private PlotModel _deviceChartPlotModel = null;

        /// <summary>
        /// Sets and gets the DeviceChartsDataModel property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public PlotModel DeviceChartPlotModel
        {
            get
            {
                return _deviceChartPlotModel;
            }

            set
            {
                if (_deviceChartPlotModel == value)
                {
                    return;
                }

                _deviceChartPlotModel = value;
                RaisePropertyChanged(DeviceChartPlotModelPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="FromDate" /> property's name.
        /// </summary>
        public const string FromDatePropertyName = "FromDate";

        private DateTime _fromDate = DateTime.Now.AddDays(-7); // Initially, just show last 7 days.

        /// <summary>
        /// Sets and gets the FromDate property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public DateTime FromDate
        {
            get
            {
                return _fromDate;
            }

            set
            {
                if (_fromDate == value)
                {
                    return;
                }

                _fromDate = value;
                RaisePropertyChanged(FromDatePropertyName);
            }
        }

        /// <summary>
        /// The <see cref="ToDate" /> property's name.
        /// </summary>
        public const string ToDatePropertyName = "ToDate";

        private DateTime _toDate = DateTime.Now;

        /// <summary>
        /// Sets and gets the ToDate property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public DateTime ToDate
        {
            get
            {
                return _toDate;
            }

            set
            {
                if (_toDate == value)
                {
                    return;
                }

                _toDate = value;
                RaisePropertyChanged(ToDatePropertyName);
            }
        }

        #endregion
    }
}
