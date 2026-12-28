using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using Translumo.Configuration;
using Translumo.Dialog;
using Translumo.Infrastructure.Constants;
using Translumo.Services;
using Translumo.Translation;
using Translumo.Translation.Configuration;
using Translumo.Translation.Exceptions;
using Translumo.Utils;
using RelayCommand = Translumo.MVVM.Common.RelayCommand;

namespace Translumo.MVVM.ViewModels
{
    public sealed record TextSize(int Value, string Name)
    {
        public override string ToString() => Name;
    }

    public sealed class SettingsViewModel : BindableBase, IDisposable
    {
        public LanguagesSettingsViewModel Languages { get; }
        public OcrSettingsViewModel Ocr { get; }
        public HotkeysSettingsViewModel Hotkeys { get; }
        public SystemConfiguration SystemConfiguration { get; }
        public ChatWindowConfiguration WindowConfiguration { get; }
        public DialogService DialogService { get; }

        public IReadOnlyList<TextSize> TextSizes { get; }

        public string AboutText => $"Translumo v{Global.GetVersion()}";
        public bool HasUpdates { get; set; }

        public bool LaunchAtStartup
        {
            get => StartupManager.IsEnabled();
            set
            {
                try
                {
                    StartupManager.SetEnabled(value);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to change launch at startup");
                }

                OnPropertyChanged();
            }
        }

        public bool IsMoreOpened
        {
            get => _isMoreOpened;
            set => SetProperty(ref _isMoreOpened, value);
        }

        public bool IsConnectionTesting
        {
            get => _isConnectionTesting;
            private set => SetProperty(ref _isConnectionTesting, value);
        }

        /// <summary>
        /// Null if the connection hasn't been tested yet
        /// </summary>
        public bool? IsConnectionSuccessful
        {
            get => _isConnectionSuccessful;
            private set => SetProperty(ref _isConnectionSuccessful, value);
        }

        public string ConnectionMessage
        {
            get => _connectionMessage;
            private set => SetProperty(ref _connectionMessage, value);
        }

        public ICommand TranslateContinuouslyCommand { get; }
        public ICommand TranslateRegionCommand { get; }
        public ICommand TestConnectionCommand { get; }
        public ICommand OpenAboutCommand { get; }
        public ICommand ToggleMoreCommand { get; }

        private readonly TranslationConfiguration _translationConfiguration;
        private readonly TranslatorFactory _translatorFactory;
        private readonly ILogger _logger;

        private bool _isMoreOpened;
        private bool _isConnectionTesting;
        private bool? _isConnectionSuccessful;
        private string _connectionMessage;

        public SettingsViewModel(DialogService dialogService, OcrSettingsViewModel ocrVm, LanguagesSettingsViewModel languagesVm, HotkeysSettingsViewModel hotkeysVm,
            SystemConfiguration systemConfiguration, ChatWindowConfiguration windowConfiguration, TranslationConfiguration translationConfiguration,
            TranslatorFactory translatorFactory, CaptureTranslationService captureTranslation, ILogger<SettingsViewModel> logger)
        {
            DialogService = dialogService;
            Ocr = ocrVm;
            Languages = languagesVm;
            Hotkeys = hotkeysVm;
            SystemConfiguration = systemConfiguration;
            WindowConfiguration = windowConfiguration;
            // Saved size may differ from the offered ones
            TextSizes = new[] { 12, 14, 16, 18, 20, 24, 28, 32 }
                .Append(windowConfiguration.FontSize)
                .Distinct()
                .Order()
                .Select(size => new TextSize(size, size.ToString()))
                .ToArray();
            _translationConfiguration = translationConfiguration;
            _translatorFactory = translatorFactory;
            _logger = logger;
            _translationConfiguration.PropertyChanged += TranslationConfigurationOnPropertyChanged;

            TranslateContinuouslyCommand = new RelayCommand(captureTranslation.TranslateContinuously);
            TranslateRegionCommand = new RelayCommand(captureTranslation.TranslateRegion);
            TestConnectionCommand = new RelayCommand(() => _ = TestConnectionAsync());
            OpenAboutCommand = new RelayCommand(() => _ = DialogService.ShowDialogAsync(new AboutDialogViewModel() { HasUpdates = HasUpdates }));
            ToggleMoreCommand = new RelayCommand(() => IsMoreOpened = !IsMoreOpened);
        }

        public void Dispose()
        {
            _translationConfiguration.PropertyChanged -= TranslationConfigurationOnPropertyChanged;
        }

        private void TranslationConfigurationOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            // The last result is not relevant for changed parameters
            IsConnectionSuccessful = null;
            ConnectionMessage = null;
        }

        private async Task TestConnectionAsync()
        {
            if (IsConnectionTesting)
            {
                return;
            }

            IsConnectionTesting = true;
            IsConnectionSuccessful = null;
            ConnectionMessage = LocalizationManager.GetValue("Str.Settings.Connecting");
            var stopwatch = Stopwatch.StartNew();
            try
            {
                await _translatorFactory.CreateLocalLlmTranslator(_translationConfiguration, false).TestConnectionAsync();
                ConnectionMessage = string.Format(LocalizationManager.GetValue("Str.Settings.Connected"), stopwatch.Elapsed.TotalSeconds);
                IsConnectionSuccessful = true;
            }
            catch (TranslationException ex)
            {
                ConnectionMessage = ex.Message;
                IsConnectionSuccessful = false;
            }
            finally
            {
                IsConnectionTesting = false;
            }
        }
    }
}
