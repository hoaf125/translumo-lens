using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using Microsoft.Xaml.Behaviors.Core;
using SharpDX.XInput;
using Translumo.HotKeys;
using Translumo.MVVM.Models;
using Translumo.Utils;
using Translumo.Utils.Extensions;

namespace Translumo.MVVM.ViewModels
{
    public class HotkeysSettingsViewModel
    {
        public HotKeyModel TranslateContinuously { get; }
        public HotKeyModel TranslateRegion { get; }
        public HotKeyModel CopyRegion { get; }
        public HotKeyModel SettingVisibility { get; }

        public ICommand ExitEditModeCommand => new ActionCommand(OnExitEditMode);
        public ICommand EnterEditModeCommand => new ActionCommand(OnEnterEditMode);

        private readonly HotKeyModel[] _models;
        private readonly HotKeysConfiguration _configuration;
        private readonly HotKeysServiceManager _serviceManager;

        public HotkeysSettingsViewModel(HotKeysServiceManager hotKeysServiceManager)
        {
            this._configuration = hotKeysServiceManager.Configuration;
            this._serviceManager = hotKeysServiceManager;

            TranslateContinuously = CreateModel(_configuration.TranslateContinuouslyKey, _configuration.TranslateContinuouslyGamepadKey,
                nameof(_configuration.TranslateContinuouslyKey), nameof(_configuration.TranslateContinuouslyGamepadKey));
            TranslateRegion = CreateModel(_configuration.TranslateRegionKey, _configuration.TranslateRegionGamepadKey,
                nameof(_configuration.TranslateRegionKey), nameof(_configuration.TranslateRegionGamepadKey));
            CopyRegion = CreateModel(_configuration.CopyRegionKey, _configuration.CopyRegionGamepadKey,
                nameof(_configuration.CopyRegionKey), nameof(_configuration.CopyRegionGamepadKey));
            SettingVisibility = CreateModel(_configuration.SettingVisibilityKey, _configuration.SettingVisibilityGamepadKey,
                nameof(_configuration.SettingVisibilityKey), nameof(_configuration.SettingVisibilityGamepadKey));

            _models = new[] { TranslateContinuously, TranslateRegion, CopyRegion, SettingVisibility };
            _models.ForEach(m => m.PropertyChanged += OnPropertyChanged);
            UpdateAvailability();
        }

        private HotKeyModel CreateModel(HotKeyInfo hotKey, GamepadHotKeyInfo gamepadHotKey, string keyName, string gamepadKeyName)
        {
            return new HotKeyModel(hotKey, _serviceManager.GamepadHotkeysEnabled ? gamepadHotKey : new GamepadHotKeyInfo(GamepadKeyCode.None),
                keyName, gamepadKeyName);
        }

        private void UpdateAvailability()
        {
            _models.ForEach(m => m.IsUnavailable = !_serviceManager.IsRegistered(m.ConfigurationPropertyName));
        }

        private void OnExitEditMode()
        {
            _serviceManager.RegisterAll();
            UpdateAvailability();
        }

        private void OnEnterEditMode()
        {
            _serviceManager.UnregisterAll();
        }

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            var model = sender as HotKeyModel;
            if (model == null)
            {
                return;
            }

            if (e.PropertyName == nameof(HotKeyModel.HotKey))
            {
                UpdateTargetHotKey(model);
            }
            else if (e.PropertyName == nameof(HotKeyModel.GamepadHotKey))
            {
                UpdateTargetGamepadHotKey(model);
            }
        }

        private void UpdateTargetHotKey(HotKeyModel model)
        {
            var targetPropInfo = _configuration.GetType().GetProperty(model.ConfigurationPropertyName);
            var sameKeyModel = _models.FirstOrDefault(m => m != model && Equals(m.HotKey, model.HotKey));
            if (sameKeyModel != null)
            {
                _serviceManager.UnregisterHotKey(model.ConfigurationPropertyName);
                sameKeyModel.HotKey = targetPropInfo.GetValue(_configuration) as HotKeyInfo;
            }

            targetPropInfo.SetValue(_configuration, model.HotKey);
        }

        private void UpdateTargetGamepadHotKey(HotKeyModel model)
        {
            var targetPropInfo = _configuration.GetType().GetProperty(model.GamepadConfigurationPropertyName);
            var sameKeyModel = _models.FirstOrDefault(m => m != model && Equals(m.GamepadHotKey, model.GamepadHotKey));
            if (sameKeyModel != null && model.GamepadHotKey?.Key != GamepadKeyCode.None)
            {
                var oldValue = targetPropInfo.GetValue(_configuration) as GamepadHotKeyInfo;
                sameKeyModel.GamepadHotKey = oldValue;
                if (oldValue == null || oldValue.Key == GamepadKeyCode.None)
                {
                    sameKeyModel.HotKey = model.HotKey;
                }
            }

            targetPropInfo.SetValue(_configuration, model.GamepadHotKey);
        }
    }
}
