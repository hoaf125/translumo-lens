using Translumo.Infrastructure.Language;

namespace Translumo.OCR.WindowsOCR
{
    public sealed class WinOCREngineWithPreprocess : WindowsOCREngine
    {
        public override int Confidence => 4;
        public override byte PrimaryPriority => 5;

        public WinOCREngineWithPreprocess(LanguageDescriptor languageDescriptor) : base(languageDescriptor)
        {
        }

        protected override byte[] PreProcess(byte[] image)
        {
            using var grayScale = ImageHelper.ToGrayScale(image);

            return grayScale.ToBytes(".bmp");
        }
    }
}
