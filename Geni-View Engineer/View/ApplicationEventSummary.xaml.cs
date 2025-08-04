using GeniView.Engineer.ViewModel;
using System;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for DeviceEventSummary.xaml
    /// </summary>
    public partial class ApplicationEventSummary : UserControl, IDisposable
    {
        public ApplicationEventSummary()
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
        public ApplicationEventViewModel ViewModel
        {
            get
            {
                return (ApplicationEventViewModel)DataContext;
            }
        }
    }
}
