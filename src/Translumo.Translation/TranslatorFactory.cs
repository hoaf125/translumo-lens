using System;
using Microsoft.Extensions.Logging;
using Translumo.Infrastructure.Language;
using Translumo.Translation.Configuration;
using Translumo.Translation.Deepl;
using Translumo.Translation.Google;
using Translumo.Translation.LocalLlm;
using Translumo.Translation.Yandex;

namespace Translumo.Translation
{
    public class TranslatorFactory
    {
        private readonly LanguageService _languageService;
        private readonly ILogger _logger;

        public TranslatorFactory(LanguageService languageService, ILogger<TranslatorFactory> logger)
        {
            this._languageService = languageService;
            this._logger = logger;
        }

        public ITranslator CreateTranslator(TranslationConfiguration translatorConfiguration)
        {
            switch (translatorConfiguration.Translator)
            {
                case Translators.Deepl:
                    return new DeepLTranslator(translatorConfiguration, _languageService, _logger);
                case Translators.Yandex:
                    return new YandexTranslator(translatorConfiguration, _languageService, _logger);
                case Translators.Google:
                    return new GoogleTranslator(translatorConfiguration, _languageService, _logger);
                case Translators.LocalLlm:
                    return CreateLocalLlmTranslator(translatorConfiguration, translatorConfiguration.LocalLlmUseGoogleBackup);
                default:
                    throw new NotSupportedException();
            }
        }

        public LocalLlmTranslator CreateLocalLlmTranslator(TranslationConfiguration translatorConfiguration, bool useBackup)
        {
            var backup = useBackup ? new GoogleTranslator(translatorConfiguration, _languageService, _logger) : null;

            return new LocalLlmTranslator(translatorConfiguration, _languageService, backup, _logger);
        }
    }
}
