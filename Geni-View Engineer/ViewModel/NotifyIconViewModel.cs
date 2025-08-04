using CommonServiceLocator;
using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.CommandWpf;
using GeniView.Engineer.Model;
using GeniView.Engineer.View;
using System.Windows;
using System.Windows.Media;

namespace GeniView.Engineer.ViewModel
{
    public class NotifyIconViewModel : ViewModelBase, ISystemTrayIconService
    {

        public void ShowNotification(NotificationTypes type, string message)
        {
            Notification n = new Notification(type, message, null, NotificationButtons.None);
            // TODO: Do we need message queue, looks like multiple rapid messages get overridden.
            if (Properties.Settings.Default.TrayNotificationsEnabled)
                App.NotifyIcon.ShowCustomBalloon(n, System.Windows.Controls.Primitives.PopupAnimation.Slide, Properties.Settings.Default.TrayNotificationDurationSeconds * 1000);
        }

        public void SetIcon(ImageSource image)
        {
            Icon = image;
        }

        public void SetToolTip(string text)
        {
            ToolTip = text;
        }

        #region Commands

        private RelayCommand _showWindowCommand;

        /// <summary>
        /// Shows the main window, if not already open.
        /// </summary>
        public RelayCommand ShowWindowCommand
        {
            get
            {
                return _showWindowCommand
                    ?? (_showWindowCommand = new RelayCommand(
                    () =>
                    {
                        Application.Current.MainWindow = ServiceLocator.Current.GetInstance<MainWindow>();
                        Application.Current.MainWindow.Show();
                    },
                    () => Application.Current.MainWindow == null));
            }
        }

        private RelayCommand _hideWindowCommand;

        /// <summary>
        /// Hides the main window. Enabled only when the window is open.
        /// </summary>
        public RelayCommand HideWindowCommand
        {
            get
            {
                return _hideWindowCommand
                    ?? (_hideWindowCommand = new RelayCommand(
                    () =>
                    {
                        Application.Current.MainWindow.Close();
                    },
                    () => Application.Current.MainWindow != null));
            }
        }

        private RelayCommand _exitApplicationCommand;

        /// <summary>
        /// Shuts down the application.
        /// </summary>
        public RelayCommand ExitApplicationCommand
        {
            get
            {
                return _exitApplicationCommand
                    ?? (_exitApplicationCommand = new RelayCommand(
                    () =>
                    {
                        Application.Current.Shutdown();
                    }));
            }
        }

        #endregion

        #region Properties

        /// <summary>
        /// The <see cref="Icon" /> property's name.
        /// </summary>
        public const string IconPropertyName = "Icon";

        private ImageSource _icon = null;

        /// <summary>
        /// Sets and gets the Icon property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public ImageSource Icon
        {
            get
            {
                return _icon;
            }

            set
            {
                if (_icon == value)
                {
                    return;
                }

                _icon = value;
                RaisePropertyChanged(IconPropertyName);
            }
        }

        /// <summary>
        /// The <see cref="ToolTip" /> property's name.
        /// </summary>
        public const string ToolTipPropertyName = "ToolTip";

        private string _toolTip = null;

        /// <summary>
        /// Sets and gets the ToolTip property.
        /// Changes to that property's value raise the PropertyChanged event. 
        /// </summary>
        public string ToolTip
        {
            get
            {
                return _toolTip;
            }

            set
            {
                if (_toolTip == value)
                {
                    return;
                }

                _toolTip = value;
                RaisePropertyChanged(ToolTipPropertyName);
            }
        }

        #endregion
    }
}
