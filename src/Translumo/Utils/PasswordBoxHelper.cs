using System.Windows;
using System.Windows.Controls;

namespace Translumo.Utils
{
    /// <summary>
    /// Makes password of <see cref="PasswordBox"/> bindable
    /// </summary>
    public static class PasswordBoxHelper
    {
        // Default value differs from any bound one, so the box is subscribed even if the password is empty
        public static readonly DependencyProperty PasswordProperty = DependencyProperty.RegisterAttached("Password", typeof(string),
            typeof(PasswordBoxHelper), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnPasswordChanged));

        public static string GetPassword(DependencyObject obj) => (string)obj.GetValue(PasswordProperty);

        public static void SetPassword(DependencyObject obj, string value) => obj.SetValue(PasswordProperty, value);

        private static void OnPasswordChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var passwordBox = (PasswordBox)sender;
            passwordBox.PasswordChanged -= OnBoxPasswordChanged;
            if (passwordBox.Password != (string)e.NewValue)
            {
                passwordBox.Password = (string)e.NewValue ?? string.Empty;
            }
            passwordBox.PasswordChanged += OnBoxPasswordChanged;
        }

        private static void OnBoxPasswordChanged(object sender, RoutedEventArgs e)
        {
            var passwordBox = (PasswordBox)sender;
            passwordBox.SetCurrentValue(PasswordProperty, passwordBox.Password);
        }
    }
}
