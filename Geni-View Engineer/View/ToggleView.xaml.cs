using System.Windows;
using System.Windows.Controls;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for ToggleView.xaml
    /// </summary>
    public partial class ToggleView : UserControl
    {
        public ToggleView()
        {
            InitializeComponent();

            this.PreviewMouseDown += (o, e) =>
              {
                  IsToggled = !IsToggled;
              };
        }

        public object PrimaryContent
        {
            get { return (object)GetValue(PrimaryContentProperty); }
            set { SetValue(PrimaryContentProperty, value); }
        }

        // Using a DependencyProperty as the backing store for PrimaryContent.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty PrimaryContentProperty =
            DependencyProperty.Register("PrimaryContent", typeof(object), typeof(ToggleView), new PropertyMetadata(null));


        public object AlternativeContent
        {
            get { return (object)GetValue(AlternativeContentProperty); }
            set { SetValue(AlternativeContentProperty, value); }
        }

        // Using a DependencyProperty as the backing store for AlternativeContent.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty AlternativeContentProperty =
            DependencyProperty.Register("AlternativeContent", typeof(object), typeof(ToggleView), new PropertyMetadata(null));


        public bool IsToggled
        {
            get { return (bool)GetValue(IsToggledProperty); }
            set { SetValue(IsToggledProperty, value); }
        }

        // Using a DependencyProperty as the backing store for IsToggled.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty IsToggledProperty =
            DependencyProperty.Register("IsToggled", typeof(bool), typeof(ToggleView), new PropertyMetadata(false));

    }
}
