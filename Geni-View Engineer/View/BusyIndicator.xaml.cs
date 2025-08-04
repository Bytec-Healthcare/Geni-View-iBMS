using System.Windows;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for BusyIndicator.xaml
    /// </summary>
    public partial class BusyIndicator : UserControl
    {
        public BusyIndicator()
        {
            InitializeComponent();

            // Looks like changing Visibility property in visual state does not work
            // when the control is obscured (e.g. in tab view), manually set to collapsed.
            IsVisibleChanged += (o, e) =>
              {
                  if (IsVisible && IsBusy == false)
                  {
                      VisualStateManager.GoToState(this, "Normal", false);
                      Visibility = Visibility.Collapsed;
                  }
              };
        }


        public bool IsBusy
        {
            get { return (bool)GetValue(IsBusyProperty); }
            set { SetValue(IsBusyProperty, value); }
        }

        // Using a DependencyProperty as the backing store for IsBusy.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty IsBusyProperty =
            DependencyProperty.Register("IsBusy", typeof(bool), typeof(BusyIndicator), new PropertyMetadata(true));
    }
}