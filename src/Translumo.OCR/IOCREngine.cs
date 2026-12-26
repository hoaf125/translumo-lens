using Translumo.Infrastructure.Language;

namespace Translumo.OCR
{
    public interface IOCREngine
    {
        byte PrimaryPriority { get; }
        bool SecondaryPrimaryCheck { get; }
        int Confidence { get; }
        Languages DetectionLanguage { get; }

        string[] GetTextLines(byte[] image);

        /// <summary>
        /// Capitals are often confused with small letters in handwritten fonts, so engines that support it ignore small ones
        /// </summary>
        string[] GetCapitalTextLines(byte[] image) => GetTextLines(image);
    }
}
