namespace Translumo
{
    /// <summary>
    /// Window that shows translation progress and then its result
    /// </summary>
    internal interface ICaptureResultWindow
    {
        void ShowOriginal(string text);

        void ShowTranslation(string text);

        void ShowError(string message);
    }
}
