using GeniView.Engineer.Model;
using System.Windows;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for NotifyIconNotification.xaml
    /// </summary>
    public partial class Notification : UserControl
    {
        public Notification(NotificationTypes type, string message, string details, NotificationButtons buttons)
        {
            InitializeComponent();

            SetVisualState(type);
            Message.Text = message;
            Details.Text = details;
            if (string.IsNullOrWhiteSpace(details))
                Details.Visibility = Visibility.Collapsed;

            switch (buttons)
            {
                case NotificationButtons.None:
                    Buttons.Visibility = Visibility.Collapsed;
                    break;
                case NotificationButtons.OK:
                    ButtonOK.Visibility = Visibility.Visible;
                    ButtonCancel.Visibility = Visibility.Collapsed;
                    ButtonYes.Visibility = Visibility.Collapsed;
                    ButtonNo.Visibility = Visibility.Collapsed;
                    break;
                case NotificationButtons.OKCancel:
                    ButtonOK.Visibility = Visibility.Visible;
                    ButtonCancel.Visibility = Visibility.Visible;
                    ButtonYes.Visibility = Visibility.Collapsed;
                    ButtonNo.Visibility = Visibility.Collapsed;
                    break;
                case NotificationButtons.YesNo:
                    ButtonOK.Visibility = Visibility.Collapsed;
                    ButtonCancel.Visibility = Visibility.Collapsed;
                    ButtonYes.Visibility = Visibility.Visible;
                    ButtonNo.Visibility = Visibility.Visible;
                    break;
                default:
                    Buttons.Visibility = Visibility.Collapsed;
                    break;
            }
        }

        private void SetVisualState(NotificationTypes type)
        {
            VisualStateManager.GoToState(this, type.ToString(), false);
        }
    }
}
