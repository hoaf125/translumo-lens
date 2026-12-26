using System;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using Translumo.Infrastructure.Language;

namespace Translumo.OCR.WindowsOCR
{
    public class WindowsOCREngine : IOCREngine
    {
        public Languages DetectionLanguage => LanguageDescriptor.Language;
        public virtual int Confidence => 5;
        public virtual byte PrimaryPriority => 10;
        public bool SecondaryPrimaryCheck => true;

        protected readonly OcrEngine MsEngine;
        protected readonly LanguageDescriptor LanguageDescriptor;

        public WindowsOCREngine(LanguageDescriptor languageDescriptor)
        {
            LanguageDescriptor = languageDescriptor;
            MsEngine = OcrEngine.TryCreateFromLanguage(new Language(LanguageDescriptor.Code));
        }

        public string[] GetTextLines(byte[] image)
        {
            if (MsEngine == null) 
                return [];

            // Native stream: decoder does many small reads, which are slow through a managed stream wrapper
            using var randStream = new InMemoryRandomAccessStream();
            randStream.WriteAsync(PreProcess(image).AsBuffer()).AsTask().Wait();
            randStream.Seek(0);
            var decoder = BitmapDecoder.CreateAsync(randStream).AsTask().Result;
            using var softwareBitmap = decoder.GetSoftwareBitmapAsync().AsTask().Result;

            OcrResult result = MsEngine.RecognizeAsync(softwareBitmap).AsTask().Result;

            return result.Lines
                .Select(line => LanguageDescriptor.UseSpaceRemover ? line.Text.Replace(" ", string.Empty) : line.Text)
                .ToArray();
        }

        protected virtual byte[] PreProcess(byte[] image)
        {
            return image;
        }
    }
}
