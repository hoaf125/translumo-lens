using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Translumo.Infrastructure.Constants;
using Translumo.Infrastructure.Language;
using Translumo.OCR;
using Translumo.Processing.Configuration;
using Translumo.Processing.Exceptions;
using static System.Threading.Tasks.Task;

namespace Translumo.Processing.TextProcessing
{
    public class TextDetectionProvider : IDisposable
    {
        public Languages Language
        {
            get => _textValidityPredictor.Language;
            set
            {
                _textValidityPredictor.Language = value;
                _languageDescriptor = _languageService.GetLanguageDescriptor(value);
            }
        }

        private LanguageDescriptor _languageDescriptor;

        private readonly TextValidityPredictor _textValidityPredictor;
        private readonly LanguageService _languageService;
        private readonly TextProcessingConfiguration _configuration;
        
        public TextDetectionProvider(TextValidityPredictor textValidityPredictor, LanguageService languageService, 
            TextProcessingConfiguration configuration)
        {
            this._textValidityPredictor = textValidityPredictor;
            this._languageService = languageService;
            this._configuration = configuration;
        }

        /// <param name="keepFormatting">Overrides configured value if specified</param>
        /// <param name="onlyCapitals">The image is known to have no small letters</param>
        public virtual TextDetectionResult GetText(IOCREngine ocrEngine, byte[] img, bool? keepFormatting = null, bool onlyCapitals = false)
        {
            try
            {
                var detectedLines = onlyCapitals ? ocrEngine.GetCapitalTextLines(img) : ocrEngine.GetTextLines(img);
                var resultText = PreProcessTextLines(detectedLines);
                var scorePrediction = _textValidityPredictor.Predict(detectedLines, out var validatedText);

                if (onlyCapitals)
                {
                    scorePrediction *= 1 - GetSmallLettersRatio(resultText);
                }

                return new TextDetectionResult(ocrEngine, _languageDescriptor)
                {
                    ValidityScore = scorePrediction,
                    Text = keepFormatting ?? _configuration.KeepFormatting ? string.Join(Environment.NewLine, detectedLines) :  resultText,
                    ValidatedText = validatedText
                };
            }
            catch (Exception ex)
            {
                throw new TextDetectionException("Text detection failed", ocrEngine.GetType(), ex);
            }
        }

        public virtual Task<TextDetectionResult> GetTextAsync(IOCREngine ocrEngine, byte[] img, bool? keepFormatting = null)
        {
            return Factory.StartNew(() => GetText(ocrEngine, img, keepFormatting));
        }

        /// <summary>
        /// Small letters are recognition mistakes if the text has only capitals
        /// </summary>
        private static float GetSmallLettersRatio(string text)
        {
            var lettersCount = text.Count(char.IsLetter);

            return lettersCount == 0 ? 0 : text.Count(char.IsLower) / (float)lettersCount;
        }

        private string PreProcessTextLines(IEnumerable<string> textLines)
        {
            return RegexStorage.MultipleSpacesRegex.Replace(string.Join(' ', textLines), " ");
        }

        public void Dispose()
        {
            _textValidityPredictor.Dispose();
        }
    }
}
