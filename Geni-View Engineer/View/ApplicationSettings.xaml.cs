using GeniView.Engineer.ViewModel;
using System;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for ApplicationSettings.xaml
    /// </summary>
    public partial class ApplicationSettings : UserControl, IDisposable
    {
        public ApplicationSettings()
        {
            InitializeComponent();
        }

        public void Dispose()
        {
            ViewModel.Dispose();
        }

        /// <summary>
        /// Gets the view's ViewModel.
        /// </summary>
        public ApplicationSettingsViewModel ViewModel
        {
            get
            {
                return (ApplicationSettingsViewModel)DataContext;
            }
        }
    }
}
