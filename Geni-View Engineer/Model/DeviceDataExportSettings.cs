using GeniView.Hardware.Service.Repository;
using System;

namespace GeniView.Engineer.Model
{
    public class DeviceDataFilterSettings
    {
        public bool FilterByDate { get; set; }

        public DateTime? FromDate { get; set; }

        public DateTime? ToDate { get; set; }

        public int MaxItems { get; set; }

        public int MaxLogs
        {
            get { return MaxItems; }
            set { MaxItems = value; }
        }

        public DeviceDataFilters ToDeviceDataFilters()
        {
            DateTime? toDate = this.ToDate;
            if (toDate.HasValue && toDate.Value.TimeOfDay == TimeSpan.Zero)
                toDate = toDate.Value.Date.AddDays(1).AddTicks(-1);

            return new DeviceDataFilters()
            {
                FilterByDate = this.FilterByDate,
                FromDate = this.FromDate,
                ToDate = toDate,
                MaxItems = this.MaxItems
            };
        }
    }
}
