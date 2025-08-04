using System;

namespace GeniView.Engineer.Model
{
    public class DeviceEventActionRule
    {
        public Guid EventUid { get; set; }

        public bool ShowSummaryScreenAlert { get; set; }

        public bool ShowPopupNotification { get; set; }

        public bool AddToEventHistory { get; set; }
    }
}
