using System.Globalization;
using Translumo.Utils;

namespace Translumo.Configuration
{
    public enum ThemeMode
    {
        System = 0,
        Light = 1,
        Dark = 2
    }

    public class SystemConfiguration : BindableBase
    {
        public static SystemConfiguration Default => new SystemConfiguration()
        {
            ApplicationCulture = LocalizationManager.GetSystemLocalization().Name
        };

        public string ApplicationCulture
        {
            get => _applicationCulture;
            set
            {
                SetProperty(ref _applicationCulture, value);
                UpdateSelectedLanguage();
            }
        }

        public ThemeMode Theme
        {
            get => _theme;
            set => SetProperty(ref _theme, value);
        }

        private string _applicationCulture;
        private ThemeMode _theme;

        private void UpdateSelectedLanguage()
        {
            LocalizationManager.ChangeAppCulture(new CultureInfo(ApplicationCulture));
        }
    }
}
