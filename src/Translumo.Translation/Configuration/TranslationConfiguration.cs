using Translumo.Infrastructure.Language;
using Translumo.Utils;

namespace Translumo.Translation.Configuration
{
    public class TranslationConfiguration : BindableBase
    {
        public static TranslationConfiguration Default => new TranslationConfiguration()
        {
            TranslateFromLang = Languages.English,
            TranslateToLang = Languages.Russian,
            Translator = Translators.Google,
            DeeplApiKey = string.Empty,
            YandexApiKey = string.Empty
        };

        public Languages TranslateFromLang
        {
            get => _translateFromLang;
            set
            {
                SetProperty(ref _translateFromLang, value);
            }
        }

        public Languages TranslateToLang
        {
            get => _translateToLang;
            set
            {
                SetProperty(ref _translateToLang, value);
            }
        }

        public Translators Translator
        {
            get => _translator;
            set
            {
                SetProperty(ref _translator, value);
            }
        }

        public string DeeplApiKey
        {
            get => _deeplApiKey;
            set
            {
                SetProperty(ref _deeplApiKey, value);
            }
        }

        public string YandexApiKey
        {
            get => _yandexApiKey;
            set
            {
                SetProperty(ref _yandexApiKey, value);
            }
        }

        public string LocalLlmUrl
        {
            get => _localLlmUrl;
            set
            {
                SetProperty(ref _localLlmUrl, value);
            }
        }

        public string LocalLlmModel
        {
            get => _localLlmModel;
            set
            {
                SetProperty(ref _localLlmModel, value);
            }
        }

        public string LocalLlmApiKey
        {
            get => _localLlmApiKey;
            set
            {
                SetProperty(ref _localLlmApiKey, value);
            }
        }

        public bool LocalLlmUseGoogleBackup
        {
            get => _localLlmUseGoogleBackup;
            set
            {
                SetProperty(ref _localLlmUseGoogleBackup, value);
            }
        }

        private Languages _translateFromLang;
        private Languages _translateToLang;
        private Translators _translator;
        private string _deeplApiKey = string.Empty;
        private string _yandexApiKey = string.Empty;
        private string _localLlmUrl = "http://127.0.0.1:11434/v1";
        private string _localLlmModel = string.Empty;
        private string _localLlmApiKey = string.Empty;
        private bool _localLlmUseGoogleBackup = true;
    }
}
