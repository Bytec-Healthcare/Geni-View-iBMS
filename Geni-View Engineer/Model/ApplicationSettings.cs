namespace GeniView.Engineer.Model
{
    public class ApplicationSettings
    {
        public ApplicationSettings DeepCopy()
        {
            // MemberwiseClone creates a shallow copy.
            // Use it for value types, then manually create ref types.
            ApplicationSettings n = (ApplicationSettings)this.MemberwiseClone();
            n.AgentSettings = this.AgentSettings == null ? null : this.AgentSettings.DeepCopy();

            return n;
        }

        public bool TrayNotificationsEnabled { get; set; }

        private int _trayNotificationDurationSeconds;

        public int TrayNotificationDurationSeconds
        {
            get { return _trayNotificationDurationSeconds; }
            set
            {
                if (value < 1)
                    value = 1;
                else if (value > 10)
                    value = 10;

                _trayNotificationDurationSeconds = value;
            }
        }

        public bool DesktopWidgetEnabled { get; set; }

        public double DesktopWidgetPositionLeft { get; set; }

        public double DesktopWidgetPositionTop { get; set; }

        public bool PeriodicUpdateCheckEnabled { get; set; }

        public Data.Agent.AgentSettings AgentSettings { get; set; }

        #region Equality Check

        public static bool operator ==(ApplicationSettings a, ApplicationSettings b)
        {
            // If both are null, or both are same instance, return true.
            if (System.Object.ReferenceEquals(a, b))
            {
                return true;
            }

            // If one is null, but not both, return false.
            if (((object)a == null) || ((object)b == null))
            {
                return false;
            }

            return a.Equals(b);
        }

        public static bool operator !=(ApplicationSettings a, ApplicationSettings b)
        {
            return !(a == b);
        }

        public override bool Equals(object obj)
        {
            ApplicationSettings other = obj as ApplicationSettings;

            if (other == null) return false;

            return TrayNotificationsEnabled == other.TrayNotificationsEnabled &&
                TrayNotificationDurationSeconds == other.TrayNotificationDurationSeconds &&
                DesktopWidgetEnabled == other.DesktopWidgetEnabled &&
                DesktopWidgetPositionLeft == other.DesktopWidgetPositionLeft &&
                DesktopWidgetPositionTop == other.DesktopWidgetPositionTop &&
                PeriodicUpdateCheckEnabled == other.PeriodicUpdateCheckEnabled &&
                AgentSettings == other.AgentSettings;
        }

        public override int GetHashCode()
        {
            return (TrayNotificationsEnabled.ToString() + TrayNotificationDurationSeconds
                + DesktopWidgetEnabled + DesktopWidgetPositionLeft
                + DesktopWidgetPositionTop + PeriodicUpdateCheckEnabled + AgentSettings).GetHashCode();
        }

        #endregion

    }
}
