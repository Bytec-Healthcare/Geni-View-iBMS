using GeniView.Engineer.Model;
using GeniView.Engineer.View;
using Microsoft.Win32;
using System.Threading.Tasks;
using System.Windows;

namespace GeniView.Engineer.Service
{
    public class DialogService : IDialogService
    {
        public bool ShowMessageBox(NotificationTypes type, string message, string details, NotificationButtons buttons)
        {
            Window mw = new Window();
            mw.WindowStyle = WindowStyle.None;
            mw.ShowInTaskbar = false;
            mw.SizeToContent = SizeToContent.WidthAndHeight;
            mw.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            mw.ResizeMode = ResizeMode.NoResize;
            mw.SnapsToDevicePixels = true;

            Notification n = new Notification(type, message, details, buttons);
            n.Width = 500;
            n.ButtonOK.Click += (o, e) => { mw.DialogResult = true; };
            n.ButtonCancel.Click += (o, e) => { mw.DialogResult = false; };
            n.ButtonYes.Click += (o, e) => { mw.DialogResult = true; };
            n.ButtonNo.Click += (o, e) => { mw.DialogResult = false; };

            mw.Content = n;

            if (App.Current.MainWindow != null)
                mw.Owner = App.Current.MainWindow;

            return mw.ShowDialog().Value;
        }

        public bool ShowDialog(object content)
        {
            bool success = false;

            Application.Current.Dispatcher.Invoke(() =>
            {
                Window mw = new Window();
                mw.WindowStyle = WindowStyle.None;
                mw.ShowInTaskbar = false;
                mw.SizeToContent = SizeToContent.WidthAndHeight;
                mw.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                mw.ResizeMode = ResizeMode.NoResize;
                mw.SnapsToDevicePixels = true;
                mw.Title = App.APP_TITLE;

                mw.Content = content;

                if (App.Current.MainWindow != null)
                    mw.Owner = App.Current.MainWindow;

                success = mw.ShowDialog().Value;
            });

            return success;
        }

        public async Task ShowDialogAsync(object content)
        {
            await Task.Run(() =>
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    Window mw = new Window();
                    mw.WindowStyle = WindowStyle.None;
                    mw.ShowInTaskbar = false;
                    mw.SizeToContent = SizeToContent.WidthAndHeight;
                    mw.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                    mw.ResizeMode = ResizeMode.NoResize;
                    mw.SnapsToDevicePixels = true;
                    mw.Title = App.APP_TITLE;

                    mw.Content = content;

                    if (App.Current.MainWindow != null)
                        mw.Owner = App.Current.MainWindow;

                    mw.ShowDialog();
                });
            });
        }

        public string ShowOpenFileDialog(string fileName, string extension, string filter)
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.FileName = fileName;
            dlg.DefaultExt = extension;
            dlg.Filter = filter;

            if (dlg.ShowDialog() == true)
                return dlg.FileName;
            else
                return null;
        }

        public string ShowSaveFileDialog(string fileName, string extension, string filter)
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.FileName = fileName;
            dlg.DefaultExt = extension;
            dlg.Filter = filter;

            if (dlg.ShowDialog() == true)
                return dlg.FileName;
            else
                return null;
        }
    }
}
