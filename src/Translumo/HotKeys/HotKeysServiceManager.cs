using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using SharpDX.XInput;
using Translumo.Services;
using Translumo.Utils.Extensions;

namespace Translumo.HotKeys
{
    public class HotKeysServiceManager
    {
        public event EventHandler TranslateContinuouslyKeyPressed;
        public event EventHandler TranslateRegionKeyPressed;
        public event EventHandler CopyRegionKeyPressed;
        public event EventHandler SettingVisibilityKeyPressed;

        public HotKeysConfiguration Configuration { get; }
        public bool GamepadHotkeysEnabled { get; }

        private readonly IControllerInputProvider _controllerInputProvider;
        private readonly IDictionary<string, HotKey> _registeredHotKeys;
        private readonly IDictionary<string, GamepadHotKey> _registeredGamepadHotKeys;
        private readonly IEnumerable<(string keyActionName, string gamepadActionName)> _keyNamesLink;

        public HotKeysServiceManager(HotKeysConfiguration configuration, IControllerInputProvider controllerInputProvider, IControllerService controllerService)
        {
            this._registeredHotKeys = InitializeHotKeys(configuration);
            this._registeredGamepadHotKeys = new Dictionary<string, GamepadHotKey>();
            this._controllerInputProvider = controllerInputProvider;
            this.Configuration = configuration;
            this.GamepadHotkeysEnabled = controllerService.TryChangeListenState(true);
            this._keyNamesLink = new[]
            {
                (nameof(configuration.TranslateContinuouslyKey), nameof(configuration.TranslateContinuouslyGamepadKey)),
                (nameof(configuration.TranslateRegionKey), nameof(configuration.TranslateRegionGamepadKey)),
                (nameof(configuration.CopyRegionKey), nameof(configuration.CopyRegionGamepadKey)),
                (nameof(configuration.SettingVisibilityKey), nameof(configuration.SettingVisibilityGamepadKey)),
            };

            if (GamepadHotkeysEnabled)
            {
                this._registeredGamepadHotKeys = InitializeGamepadHotKeys(configuration);
                _registeredGamepadHotKeys.ForEach(key =>
                {
                    RegisterHotKey(key.Key);
                    SuspendAssociativeHotKey(key.Key);
                });
            }

            this.Configuration.PropertyChanged += ConfigurationOnPropertyChanged;
        }

        public void RegisterAll()
        {
            _registeredHotKeys.ForEach(key => RegisterHotKey(key.Key));
            if (GamepadHotkeysEnabled)
            {
                _registeredGamepadHotKeys.ForEach(key => RegisterHotKey(key.Key));
            }
        }

        public void UnregisterAll()
        {
            _registeredHotKeys.ForEach(key => UnregisterHotKey(key.Key));
            if (GamepadHotkeysEnabled)
            {
                _registeredGamepadHotKeys.ForEach(key => UnregisterHotKey(key.Key));
            }
        }

        public void UnregisterHotKey(string keyActionName)
        {
            if (_registeredHotKeys.ContainsKey(keyActionName))
            {
                _registeredHotKeys[keyActionName].Unregister();
            }
            else if (_registeredGamepadHotKeys.ContainsKey(keyActionName))
            {
                _controllerInputProvider.UnregisterHotKey(_registeredGamepadHotKeys[keyActionName]);
            }
        }

        public void RegisterHotKey(string keyActionName)
        {
            if (_registeredHotKeys.ContainsKey(keyActionName))
            {
                _registeredHotKeys[keyActionName].Register();
            }
            else if (_registeredGamepadHotKeys.ContainsKey(keyActionName))
            {
                _controllerInputProvider.RegisterHotKey(_registeredGamepadHotKeys[keyActionName]);
            }
        }

        /// <returns>False if the hotkey can't be used, usually because another app has already taken it</returns>
        public bool IsRegistered(string keyActionName)
        {
            return _registeredHotKeys[keyActionName].Registered || _registeredHotKeys[keyActionName].Suspended;
        }

        private void ConfigurationOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!string.IsNullOrEmpty(e.PropertyName))
            {
                var newValueProperty = typeof(HotKeysConfiguration).GetProperty(e.PropertyName);
                if (_registeredHotKeys.ContainsKey(e.PropertyName))
                {
                    var newValue = newValueProperty.GetValue(Configuration) as HotKeyInfo;

                    var gamepadKeyActionName = GetAssociativeGamepadHotKey(e.PropertyName);
                    var forceSuspend = !_registeredGamepadHotKeys.ContainsKey(gamepadKeyActionName)  || _registeredGamepadHotKeys[gamepadKeyActionName].KeyCode == GamepadKeyCode.None;
                    _registeredHotKeys[e.PropertyName].Reassign(newValue.Key, newValue.KeyModifier, forceSuspend);
                }
                else if (_registeredGamepadHotKeys.ContainsKey(e.PropertyName))
                {
                    var newValue = newValueProperty.GetValue(Configuration) as GamepadHotKeyInfo;
                    _registeredGamepadHotKeys[e.PropertyName].KeyCode = newValue.Key;
                    _controllerInputProvider.ReassignHotKey(_registeredGamepadHotKeys[e.PropertyName]);
                    SuspendAssociativeHotKey(e.PropertyName);
                }
            }
        }

        private void SuspendAssociativeHotKey(string gamepadKeyActionName)
        {
            if (_registeredGamepadHotKeys[gamepadKeyActionName].KeyCode == GamepadKeyCode.None)
            {
                return;
            }

            var hotkeyActionName = GetAssociativeHotKey(gamepadKeyActionName);
            if (_registeredHotKeys.ContainsKey(hotkeyActionName))
            {
                _registeredHotKeys[hotkeyActionName].Suspend();
            }
        }

        private string GetAssociativeHotKey(string gamepadKeyActionName)
        {
            return _keyNamesLink.First(name => name.gamepadActionName == gamepadKeyActionName)
                .keyActionName;
        }

        private string GetAssociativeGamepadHotKey(string keyActionName)
        {
            return _keyNamesLink.First(name => name.keyActionName == keyActionName)
                .gamepadActionName;
        }

        private void OnTranslateContinuouslyPressed()
        {
            TranslateContinuouslyKeyPressed?.Invoke(this, EventArgs.Empty);
        }

        private void OnTranslateRegionPressed()
        {
            TranslateRegionKeyPressed?.Invoke(this, EventArgs.Empty);
        }

        private void OnCopyRegionPressed()
        {
            CopyRegionKeyPressed?.Invoke(this, EventArgs.Empty);
        }

        private void OnSettingVisibilityPressed()
        {
            SettingVisibilityKeyPressed?.Invoke(this, EventArgs.Empty);
        }

        private IDictionary<string, HotKey> InitializeHotKeys(HotKeysConfiguration configuration)
        {
            return new Dictionary<string, HotKey>()
            {
                {
                    nameof(configuration.TranslateContinuouslyKey), new HotKey(configuration.TranslateContinuouslyKey.Key,
                        configuration.TranslateContinuouslyKey.KeyModifier, OnTranslateContinuouslyPressed)
                },
                {
                    nameof(configuration.TranslateRegionKey), new HotKey(configuration.TranslateRegionKey.Key,
                        configuration.TranslateRegionKey.KeyModifier, OnTranslateRegionPressed)
                },
                {
                    nameof(configuration.CopyRegionKey), new HotKey(configuration.CopyRegionKey.Key,
                        configuration.CopyRegionKey.KeyModifier, OnCopyRegionPressed)
                },
                {
                    nameof(configuration.SettingVisibilityKey), new HotKey(configuration.SettingVisibilityKey.Key,
                        configuration.SettingVisibilityKey.KeyModifier, OnSettingVisibilityPressed)
                }
            };
        }

        private IDictionary<string, GamepadHotKey> InitializeGamepadHotKeys(HotKeysConfiguration configuration)
        {
            return new Dictionary<string, GamepadHotKey>()
            {
                { nameof(configuration.TranslateContinuouslyGamepadKey), new GamepadHotKey(configuration.TranslateContinuouslyGamepadKey.Key, OnTranslateContinuouslyPressed) },
                { nameof(configuration.TranslateRegionGamepadKey), new GamepadHotKey(configuration.TranslateRegionGamepadKey.Key, OnTranslateRegionPressed) },
                { nameof(configuration.CopyRegionGamepadKey), new GamepadHotKey(configuration.CopyRegionGamepadKey.Key, OnCopyRegionPressed) },
                { nameof(configuration.SettingVisibilityGamepadKey), new GamepadHotKey(configuration.SettingVisibilityGamepadKey.Key, OnSettingVisibilityPressed) }
            };
        }
    }
}
