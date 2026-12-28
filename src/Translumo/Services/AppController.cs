using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Hardcodet.Wpf.TaskbarNotification;
using Microsoft.Extensions.DependencyInjection;
using Translumo.Dialog;
using Translumo.HotKeys;
using Translumo.MVVM.ViewModels;
using Translumo.Update;
using RelayCommand = Microsoft.Toolkit.Mvvm.Input.RelayCommand;

namespace Translumo.Services
{
    /// <summary>
    /// The app has no main window, this class connects hotkeys and the tray icon with app actions
    /// </summary>
    public sealed class AppController : IDisposable
    {
        private readonly CaptureTranslationService _captureTranslation;
        private readonly DialogService _dialogService;
        private readonly UpdateManager _updateManager;
        private readonly IdleMemoryTrimmer _memoryTrimmer;
        private readonly IServiceProvider _serviceProvider;

        private TaskbarIcon _trayIcon;
        private bool _hasUpdates;

        public AppController(CaptureTranslationService captureTranslation, HotKeysServiceManager hotKeysManager, DialogService dialogService,
            UpdateManager updateManager, IdleMemoryTrimmer memoryTrimmer, IServiceProvider serviceProvider)
        {
            _captureTranslation = captureTranslation;
            _dialogService = dialogService;
            _updateManager = updateManager;
            _memoryTrimmer = memoryTrimmer;
            _serviceProvider = serviceProvider;

            hotKeysManager.TranslateContinuouslyKeyPressed += (_, _) => _captureTranslation.TranslateContinuously();
            hotKeysManager.TranslateRegionKeyPressed += (_, _) => _captureTranslation.TranslateRegion();
            hotKeysManager.CopyRegionKeyPressed += (_, _) => _captureTranslation.CopyRegion();
            hotKeysManager.SettingVisibilityKeyPressed += (_, _) => ShowHideSettings();
        }

        public async void Start(bool showSettings)
        {
            CreateTrayIcon();
            if (showSettings)
            {
                ShowSettings();
            }

            _memoryTrimmer.Start();
            _hasUpdates = await _updateManager.CheckNewVersionAsync();
        }

        public void ShowSettings()
        {
            if (_dialogService.ActivateWindow<SettingsViewModel>())
            {
                return;
            }

            var scope = _serviceProvider.CreateScope();
            var viewModel = scope.ServiceProvider.GetService<SettingsViewModel>();
            viewModel.HasUpdates = _hasUpdates;
            _ = _dialogService.ShowWindowAsync(viewModel, scope.Dispose);
        }

        public void Dispose()
        {
            _trayIcon?.Dispose();
        }

        private void ShowHideSettings()
        {
            if (!_dialogService.CloseWindow<SettingsViewModel>())
            {
                ShowSettings();
            }
        }

        private void CreateTrayIcon()
        {
            MenuItem CreateItem(string textKey, Action action)
            {
                var item = new MenuItem() { Style = new Style(typeof(MenuItem)), Command = new RelayCommand(action) };
                item.SetResourceReference(HeaderedItemsControl.HeaderProperty, textKey);

                return item;
            }

            var menu = new ContextMenu() { Style = new Style(typeof(ContextMenu)) };
            menu.Items.Add(CreateItem("Str.Settings.TranslateContinuously", _captureTranslation.TranslateContinuously));
            menu.Items.Add(CreateItem("Str.Settings.Region", _captureTranslation.TranslateRegion));
            menu.Items.Add(new Separator() { Style = new Style(typeof(Separator)) });
            menu.Items.Add(CreateItem("Str.Tray.Settings", ShowSettings));
            menu.Items.Add(CreateItem("Str.Tray.Exit", Application.Current.Shutdown));

            _trayIcon = new TaskbarIcon()
            {
                IconSource = new BitmapImage(new Uri("pack://application:,,,/Resources/Icons/favicon.ico")),
                ToolTipText = "Translumo",
                ContextMenu = menu,
                DoubleClickCommand = new RelayCommand(ShowSettings)
            };
        }
    }
}
