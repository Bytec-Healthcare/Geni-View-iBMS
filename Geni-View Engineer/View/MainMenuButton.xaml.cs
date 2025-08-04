using FontAwesome.WPF;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace GeniView.Engineer.View
{
    /// <summary>
    /// Interaction logic for MainMenuButton.xaml
    /// </summary>
    public partial class MainMenuButton : UserControl
    {
        public event EventHandler Selected;

        public MainMenuButton()
        {
            InitializeComponent();

            // Can't set custom property bindings in XAML,
            // unless using style for user control.
            Binding binding = new Binding();
            binding.Source = Button;
            binding.Path = new PropertyPath("IsChecked");
            binding.Mode = BindingMode.TwoWay;
            SetBinding(IsSelectedProperty, binding);
        }

        protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
        {
            if (IsSelected == false)
            {
                // Raise Selected event.
                IsSelected = true;

                if (Selected != null)
                    Selected(this, EventArgs.Empty);
            }

            base.OnPreviewMouseDown(e);
        }

        /// <summary>
        /// Gets whether this button is already selected. Used to prevent reloading the 
        /// content for each click.
        /// </summary>
        public bool IsSelected
        {
            get { return (bool)GetValue(IsSelectedProperty); }
            set { SetValue(IsSelectedProperty, value); }
        }

        // Using a DependencyProperty as the backing store for IsSelected.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty IsSelectedProperty =
            DependencyProperty.Register("IsSelected", typeof(bool), typeof(MainMenuButton), new PropertyMetadata(false));



        /// <summary>
        /// Gets or sets the text for this button.
        /// </summary>
        public string Text
        {
            get { return (string)GetValue(TextProperty); }
            set { SetValue(TextProperty, value); }
        }

        // Using a DependencyProperty as the backing store for Text.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register("Text", typeof(string), typeof(MainMenuButton), new PropertyMetadata("MainMenuButton"));


        /// <summary>
        /// Gets or sets the icon displayed for this icon.
        /// </summary>
        public FontAwesomeIcon Icon
        {
            get { return (FontAwesomeIcon)GetValue(IconProperty); }
            set { SetValue(IconProperty, value); }
        }

        // Using a DependencyProperty as the backing store for Icon.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty IconProperty =
            DependencyProperty.Register("Icon", typeof(FontAwesomeIcon), typeof(MainMenuButton), new PropertyMetadata(FontAwesomeIcon.HddOutline));

    }
}
