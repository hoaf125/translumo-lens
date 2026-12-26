namespace Translumo.OCR
{
    /// <param name="Image">Black text on white, PNG</param>
    /// <param name="SmallerImage">The same text for the second reading: Windows OCR skips random words, but rarely the same ones in both sizes</param>
    /// <param name="IsOnlyCapitals">All letters have the same height</param>
    public sealed record CleanedText(byte[] Image, byte[] SmallerImage, bool IsOnlyCapitals);
}
