using GeniView.Engineer.ViewModel;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for DeviceCharts.xaml
    /// </summary>
    public partial class DeviceCharts : UserControl, IDisposable
    {
        public DeviceCharts()
        {
            InitializeComponent();

            DynamicChartSeriesFilters.Children.Clear();

            ViewModel.DeviceChartUpdated += ViewModel_DeviceChartUpdated;
        }

        public void Dispose()
        {
            ViewModel.DeviceChartUpdated -= ViewModel_DeviceChartUpdated;
            ViewModel.Dispose();
        }

        /// <summary>
        /// Gets the view's ViewModel.
        /// </summary>
        public DeviceChartsViewModel ViewModel
        {
            get
            {
                return (DeviceChartsViewModel)DataContext;
            }
        }

        private void ViewModel_DeviceChartUpdated(object sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                PopulateChartFilters();
            });
        }

        private void PopulateChartFilters()
        {
            DynamicChartSeriesFilters.Children.Clear();

            if (ViewModel != null && ViewModel.DeviceChartPlotModel != null && ViewModel.DeviceChartPlotModel.Series != null)
            {
                foreach (var item in ViewModel.DeviceChartPlotModel.Series)
                {
                    CheckBox cb = new CheckBox()
                    {
                        Content = item.Title,
                        IsChecked = item.IsVisible,
                        Foreground = (Brush)FindResource("MainForeground"), // These don't get applied, so apply manually.
                        Margin = (Thickness)FindResource("PanelItemMargin") // These don't get applied, so apply manually.
                    };

                    cb.Checked += (o, e) =>
                      {
                          if (ViewModel != null && ViewModel.DeviceChartPlotModel != null && ViewModel.DeviceChartPlotModel.Series != null)
                          {
                              var targetSeries = ViewModel.DeviceChartPlotModel.Series.FirstOrDefault(x => x.Title == ((CheckBox)o).Content.ToString());
                              if (targetSeries != null)
                              {
                                  targetSeries.IsVisible = true;
                                  ViewModel.DeviceChartPlotModel.InvalidatePlot(false);
                              }
                          }
                      };

                    cb.Unchecked += (o, e) =>
                    {
                        if (ViewModel != null && ViewModel.DeviceChartPlotModel != null && ViewModel.DeviceChartPlotModel.Series != null)
                        {
                            var targetSeries = ViewModel.DeviceChartPlotModel.Series.FirstOrDefault(x => x.Title == ((CheckBox)o).Content.ToString());
                            if (targetSeries != null)
                            {
                                targetSeries.IsVisible = false;
                                ViewModel.DeviceChartPlotModel.InvalidatePlot(false);
                            }
                        }
                    };

                    DynamicChartSeriesFilters.Children.Add(cb);
                }
            }

            if (ViewModel != null && ViewModel.DeviceChartPlotModel != null && ViewModel.DeviceChartPlotModel.Series != null)
            {
                // If there is no chart data, show no data indicator.
                if (ViewModel.DeviceChartPlotModel.Series.Count == 0)
                {
                    NoDataIndicator.Visibility = Visibility.Visible;
                }
                else
                {
                    NoDataIndicator.Visibility = Visibility.Collapsed;
                }
            }
        }
    }
}
