namespace Translumo.Processing
{
    /// <param name="Text">Recognized text, empty if there is no text in the captured area</param>
    public sealed record OnceTranslationResult(string Text, string Translation)
    {
        public static readonly OnceTranslationResult NoText = new OnceTranslationResult(string.Empty, string.Empty);

        public bool HasText => Text.Length > 0;
    }
}
