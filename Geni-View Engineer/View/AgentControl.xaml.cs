using GeniView.Engineer.ViewModel;
using System;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for AgentControl.xaml
    /// </summary>
    public partial class AgentControl : UserControl, IDisposable
    {
        public AgentControl()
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
        public AgentControlViewModel ViewModel
        {
            get
            {
                return (AgentControlViewModel)DataContext;
            }
        }
    }
}
