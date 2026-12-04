using System;

namespace GeniView.Hardware.Service.Repository
{
    public class DeviceDataFilters
    {
        public bool FilterByDate { get; set; }

        public DateTime? FromDate { get; set; }

        public DateTime? ToDate { get; set; }

        public int MaxItems { get; set; }
    }
}
