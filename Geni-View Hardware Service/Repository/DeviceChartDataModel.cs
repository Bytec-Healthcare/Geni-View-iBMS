using System.Collections.Generic;

namespace GeniView.Hardware.Service.Repository
{
    public class ChartSeries
    {
        public class ChartDataPoint
        {
            public object X { get; set; }
            public object Y { get; set; }
        }

        public string Title { get; set; }
        public List<ChartDataPoint> Data { get; set; }
    }

    public class DeviceChartDataModel
    {
        public List<ChartSeries> ChartSeries { get; set; }
    }
}
