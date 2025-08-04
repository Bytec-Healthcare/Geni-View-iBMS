using GeniView.Engineer.ViewModel;
using System;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for About.xaml
    /// </summary>
    public partial class About : UserControl, IDisposable
    {
        public About()
        {
            InitializeComponent();
        }

        public void Dispose()
        {
            // Need to clean all external refs, otherwise destructor doesn't get called (mem leak).
            ViewModel.Dispose();
        }

        /// <summary>
        /// Gets the view's ViewModel.
        /// </summary>
        public AboutViewModel ViewModel
        {
            get
            {
                return (AboutViewModel)DataContext;
            }
        }
    }
}
