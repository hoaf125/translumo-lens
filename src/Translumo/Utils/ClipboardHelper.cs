using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using MaterialDesignThemes.Wpf;

namespace Translumo.Utils
{
    internal static class ClipboardHelper
    {
        private const int RESULT_DELAY_MS = 1500;

        /// <summary>
        /// Copies the text and shows the result for a while in the icon of the button
        /// </summary>
        public static async Task CopyAsync(string text, Button button)
        {
            var icon = (PackIcon)button.Content;
            try
            {
                Clipboard.SetDataObject(text, true);
                icon.Kind = PackIconKind.Check;
            }
            catch (ExternalException)
            {
                // Clipboard is locked by another app
                icon.Kind = PackIconKind.AlertCircleOutline;
            }

            await Task.Delay(RESULT_DELAY_MS);
            icon.Kind = PackIconKind.ContentCopy;
        }
    }
}
