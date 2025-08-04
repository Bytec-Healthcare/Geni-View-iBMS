using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace GeniView.WidgetHost
{
    /// <summary>
    /// Interaction logic for WidgetWindow.xaml
    /// </summary>
    public partial class WidgetWindow : Window
    {
        public WidgetWindow()
        {
            InitializeComponent();
        }

        private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                if (FindAncestor<ScrollBar>((DependencyObject)e.OriginalSource) == null) // To ensure we can scroll.
                    DragMove();
        }

        private void Window_MouseEnter(object sender, MouseEventArgs e)
        {

        }

        private void Window_MouseLeave(object sender, MouseEventArgs e)
        {

        }

        private T FindAncestor<T>(DependencyObject dependencyObject) where T : DependencyObject
        {
            var parent = VisualTreeHelper.GetParent(dependencyObject);
            if (parent == null) return null;
            var parentT = parent as T;
            return parentT ?? FindAncestor<T>(parent);
        }
    }
}
