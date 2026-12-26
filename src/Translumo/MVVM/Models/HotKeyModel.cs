using System.Collections.Generic;
using SharpDX.XInput;
using Translumo.HotKeys;
using Translumo.Utils;

namespace Translumo.MVVM.Models
{
    public class HotKeyModel : BindableBase
    {
        public HotKeyInfo HotKey
        {
            get => _hotKey;
            set
            {
                SetProperty(ref _hotKey, value);
                OnPropertyChanged(nameof(KeyNames));
            }
        }

        public GamepadHotKeyInfo GamepadHotKey
        {
            get => _gamepadHotKey;
            set
            {
                SetProperty(ref _gamepadHotKey, value);
                OnPropertyChanged(nameof(KeyNames));
            }
        }

        /// <summary>
        /// The combination can't be registered because it is used by another app
        /// </summary>
        public bool IsUnavailable
        {
            get => _isUnavailable;
            set => SetProperty(ref _isUnavailable, value);
        }

        public IReadOnlyList<string> KeyNames => GamepadHotKey.Key != GamepadKeyCode.None
            ? new[] { GamepadHotKey.ToString() }
            : HotKey.GetKeyNames();

        public string ConfigurationPropertyName { get; }
        public string GamepadConfigurationPropertyName { get; }

        private HotKeyInfo _hotKey;
        private GamepadHotKeyInfo _gamepadHotKey;
        private bool _isUnavailable;

        public HotKeyModel(HotKeyInfo hotKey, GamepadHotKeyInfo gamepadHotKey, string configurationName, string gamepadConfigurationPropertyName)
        {
            _hotKey = hotKey;
            _gamepadHotKey = gamepadHotKey;
            GamepadConfigurationPropertyName = gamepadConfigurationPropertyName;
            ConfigurationPropertyName = configurationName;
        }
    }
}
