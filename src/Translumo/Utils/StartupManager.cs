using System;
using Microsoft.Win32;

namespace Translumo.Utils
{
    /// <summary>
    /// Launch of the app at Windows startup, the registry is the only place where this setting is stored
    /// </summary>
    public static class StartupManager
    {
        /// <summary>
        /// The app is started without showing the settings window
        /// </summary>
        public const string BACKGROUND_ARGUMENT = "--background";

        private const string RUN_KEY_PATH = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string VALUE_NAME = "Translumo";

        private static string Command => $"\"{Environment.ProcessPath}\" {BACKGROUND_ARGUMENT}";

        public static bool IsEnabled()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RUN_KEY_PATH);

            return string.Equals(key?.GetValue(VALUE_NAME) as string, Command, StringComparison.OrdinalIgnoreCase);
        }

        public static void SetEnabled(bool enabled)
        {
            using var key = Registry.CurrentUser.CreateSubKey(RUN_KEY_PATH);
            if (enabled)
            {
                key.SetValue(VALUE_NAME, Command);
            }
            else
            {
                key.DeleteValue(VALUE_NAME, false);
            }
        }
    }
}
