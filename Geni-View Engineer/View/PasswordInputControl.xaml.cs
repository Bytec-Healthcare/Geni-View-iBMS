using System.Windows;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for PasswordInputControl.xaml
    /// </summary>
    public partial class PasswordInputControl : UserControl
    {
        public PasswordInputControl()
        {
            InitializeComponent();

            ErrorText.Text = string.Empty;
            ErrorText.Visibility = Visibility.Collapsed;

            PasswordText.Password = string.Empty;
            PasswordText.Focus();
        }

        public string Password { get; private set; }

        private void ButtonOK_Click(object sender, RoutedEventArgs e)
        {
            string input = PasswordText.Password.Trim();
            string error = string.Empty;
            bool hasError = false;

            if (input == string.Empty)
            {
                hasError = true;
                error = "Password cannot be empty.";
            }

            if (hasError)
            {
                ErrorText.Text = error;
                ErrorText.Visibility = Visibility.Visible;
            }
            else
            {
                Password = input;
                ((Window)Parent).DialogResult = true;
            }
        }
    }
}
