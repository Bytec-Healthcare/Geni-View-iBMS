using GeniView.Engineer.ViewModel;
using System.Windows;
using System.Windows.Controls;

namespace GeniView.Lite
{
    public partial class BatteryCard : UserControl
    {
        public BatteryCard()
        {
            InitializeComponent();
        }

        private void Edit_Click(object sender, RoutedEventArgs e)
        {
            BatteryInformationViewModel bay = DataContext as BatteryInformationViewModel;
            if (bay == null || bay.DeviceBay == null)
                return;

            bay.IsInEditMode = true;
        }
    }
}
