namespace Translumo.OCR
{
    /// <param name="Image">Black text on white, PNG</param>
    /// <param name="IsOnlyCapitals">All letters have the same height</param>
    public sealed record CleanedText(byte[] Image, bool IsOnlyCapitals);
}
