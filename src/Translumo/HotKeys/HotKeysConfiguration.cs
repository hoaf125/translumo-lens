using System.Windows.Input;
using SharpDX.XInput;
using Translumo.Utils;

namespace Translumo.HotKeys
{
    public class HotKeysConfiguration : BindableBase
    {
        public static HotKeysConfiguration Default => new HotKeysConfiguration()
        {
            TranslateContinuouslyKey = new HotKeyInfo(Key.T, KeyModifier.Ctrl | KeyModifier.Alt),
            TranslateRegionKey = new HotKeyInfo(Key.Q, KeyModifier.Ctrl),
            CopyRegionKey = new HotKeyInfo(Key.C, KeyModifier.Ctrl | KeyModifier.Alt),
            SettingVisibilityKey = new HotKeyInfo(Key.G, KeyModifier.Alt),
            TranslateContinuouslyGamepadKey = new GamepadHotKeyInfo(GamepadKeyCode.None),
            TranslateRegionGamepadKey = new GamepadHotKeyInfo(GamepadKeyCode.None),
            CopyRegionGamepadKey = new GamepadHotKeyInfo(GamepadKeyCode.None),
            SettingVisibilityGamepadKey = new GamepadHotKeyInfo(GamepadKeyCode.None)
        };

        public HotKeyInfo TranslateContinuouslyKey
        {
            get => _translateContinuouslyKey;
            set
            {
                SetProperty(ref _translateContinuouslyKey, value);
            }
        }

        public HotKeyInfo TranslateRegionKey
        {
            get => _translateRegionKey;
            set
            {
                SetProperty(ref _translateRegionKey, value);
            }
        }

        public HotKeyInfo CopyRegionKey
        {
            get => _copyRegionKey;
            set
            {
                SetProperty(ref _copyRegionKey, value);
            }
        }

        public HotKeyInfo SettingVisibilityKey
        {
            get => _settingVisibilityKey;
            set
            {
                SetProperty(ref _settingVisibilityKey, value);
            }
        }

        public GamepadHotKeyInfo TranslateContinuouslyGamepadKey
        {
            get => _translateContinuouslyGamepadKey;
            set
            {
                SetProperty(ref _translateContinuouslyGamepadKey, value);
            }
        }

        public GamepadHotKeyInfo TranslateRegionGamepadKey
        {
            get => _translateRegionGamepadKey;
            set
            {
                SetProperty(ref _translateRegionGamepadKey, value);
            }
        }

        public GamepadHotKeyInfo CopyRegionGamepadKey
        {
            get => _copyRegionGamepadKey;
            set
            {
                SetProperty(ref _copyRegionGamepadKey, value);
            }
        }

        public GamepadHotKeyInfo SettingVisibilityGamepadKey
        {
            get => _settingVisibilityGamepadKey;
            set
            {
                SetProperty(ref _settingVisibilityGamepadKey, value);
            }
        }

        private HotKeyInfo _translateContinuouslyKey;
        private HotKeyInfo _translateRegionKey;
        private HotKeyInfo _copyRegionKey;
        private HotKeyInfo _settingVisibilityKey;
        private GamepadHotKeyInfo _translateContinuouslyGamepadKey;
        private GamepadHotKeyInfo _translateRegionGamepadKey;
        private GamepadHotKeyInfo _copyRegionGamepadKey;
        private GamepadHotKeyInfo _settingVisibilityGamepadKey;
    }
}
