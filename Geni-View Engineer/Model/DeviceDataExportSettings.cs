using GeniView.Engineer.GeniViewAgentCommunicationService;
using System;

namespace GeniView.Engineer.Model
{
    public class DeviceDataFilterSettings
    {
        public bool FilterByDate { get; set; }

        public DateTime? FromDate { get; set; }

        public DateTime? ToDate { get; set; }

        public int MaxItems { get; set; }

        public DeviceDataFilters ToDeviceDataFilters()
        {
            return new DeviceDataFilters()
            {
                FilterByDate = this.FilterByDate,
                FromDate = this.FromDate,
                ToDate = this.ToDate
            };
        }
    }
}
