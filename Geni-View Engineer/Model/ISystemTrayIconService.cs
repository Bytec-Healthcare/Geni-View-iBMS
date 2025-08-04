using System.Windows.Media;

namespace GeniView.Engineer.Model
{
    public enum NotificationTypes
    {
        Information,
        Warning,
        Critical
    }

    public enum NotificationButtons
    {
        None,
        OK,
        OKCancel,
        YesNo
    }

    /// <summary>
    /// Provides methods for NotifyIcon.
    /// </summary>
    public interface ISystemTrayIconService
    {
        void ShowNotification(NotificationTypes type, string message);
        void SetIcon(ImageSource image);
        void SetToolTip(string text);
    }
}
