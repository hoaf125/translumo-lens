using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Translumo.Utils;

namespace Translumo.MVVM.Views
{
    /// <summary>
    /// Interaction logic for SettingsView.xaml
    /// </summary>
    public partial class SettingsView : Window
    {
        private const double SCREEN_MARGIN = 16;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public SettingsView()
        {
            InitializeComponent();

            MaxHeight = SystemParameters.WorkArea.Height - 2 * SCREEN_MARGIN;
            SourceInitialized += (_, _) => UpdateTitleBar();
            Loaded += (_, _) => Activate();
            SizeChanged += OnSizeChanged;
            ThemeManager.ThemeChanged += UpdateTitleBar;
            Closed += (_, _) => ThemeManager.ThemeChanged -= UpdateTitleBar;
        }

        private void UpdateTitleBar()
        {
            var isDark = ThemeManager.CurrentTheme == AppTheme.Dark ? 1 : 0;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref isDark, sizeof(int));
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            // Additional rows make the window higher, its bottom has to stay on the main screen
            var workArea = SystemParameters.WorkArea;
            var isOnMainScreen = Left < workArea.Right && Left + ActualWidth > workArea.Left && Top < workArea.Bottom && Top >= workArea.Top;
            if (isOnMainScreen && Top + ActualHeight > workArea.Bottom - SCREEN_MARGIN)
            {
                Top = Math.Max(workArea.Top, workArea.Bottom - SCREEN_MARGIN - ActualHeight);
            }
        }
    }
}
