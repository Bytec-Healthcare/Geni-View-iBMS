using GeniView.Engineer.Model;

namespace GeniView.Engineer.Service
{
    public class ApplicationSettingsManager
    {
        public static ApplicationSettings GetSettings()
        {
            return new ApplicationSettings()
            {
                TrayNotificationsEnabled = Properties.Settings.Default.TrayNotificationsEnabled,
                TrayNotificationDurationSeconds = Properties.Settings.Default.TrayNotificationDurationSeconds,
                DesktopWidgetEnabled = Properties.Settings.Default.DesktopWidgetEnabled,
                DesktopWidgetPositionLeft = Properties.Settings.Default.DesktopWidgetPositionLeft,
                DesktopWidgetPositionTop = Properties.Settings.Default.DesktopWidgetPositionTop,
                PeriodicUpdateCheckEnabled = Properties.Settings.Default.PeriodicUpdateCheckEnabled
            };
        }

        public static void SaveSettings(ApplicationSettings settings)
        {
            if (settings == null)
                return;

            Properties.Settings.Default.TrayNotificationsEnabled = settings.TrayNotificationsEnabled;
            Properties.Settings.Default.TrayNotificationDurationSeconds = settings.TrayNotificationDurationSeconds;
            Properties.Settings.Default.DesktopWidgetEnabled = settings.DesktopWidgetEnabled;
            Properties.Settings.Default.DesktopWidgetPositionLeft = settings.DesktopWidgetPositionLeft;
            Properties.Settings.Default.DesktopWidgetPositionTop = settings.DesktopWidgetPositionTop;
            Properties.Settings.Default.PeriodicUpdateCheckEnabled = settings.PeriodicUpdateCheckEnabled;

            Properties.Settings.Default.Save();

            // Update items with settings as necessary.
            UpdateItemSettings();
        }

        public static void ResetSettings()
        {
            Properties.Settings.Default.Reset();

            // Update items with settings as necessary.
            UpdateItemSettings();
        }

        private static void UpdateItemSettings()
        {
            // Update desktop widget.
            App.InitDesktopWidget();

            // Update app updater.
            App.InitAppUpdater();
        }
    }
}
