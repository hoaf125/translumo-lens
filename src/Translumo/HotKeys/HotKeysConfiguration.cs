using System.Windows.Input;
using SharpDX.XInput;
using Translumo.Utils;

namespace Translumo.HotKeys
{
    public class HotKeysConfiguration : BindableBase
    {
        public static HotKeysConfiguration Default => new HotKeysConfiguration()
        {
            TranslateScreenKey = new HotKeyInfo(Key.T, KeyModifier.Ctrl | KeyModifier.Alt),
            TranslateRegionKey = new HotKeyInfo(Key.Q, KeyModifier.Ctrl),
            SettingVisibilityKey = new HotKeyInfo(Key.G, KeyModifier.Alt),
            TranslateScreenGamepadKey = new GamepadHotKeyInfo(GamepadKeyCode.None),
            TranslateRegionGamepadKey = new GamepadHotKeyInfo(GamepadKeyCode.None),
            SettingVisibilityGamepadKey = new GamepadHotKeyInfo(GamepadKeyCode.None)
        };

        public HotKeyInfo TranslateScreenKey
        {
            get => _translateScreenKey;
            set
            {
                SetProperty(ref _translateScreenKey, value);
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

        public HotKeyInfo SettingVisibilityKey
        {
            get => _settingVisibilityKey;
            set
            {
                SetProperty(ref _settingVisibilityKey, value);
            }
        }

        public GamepadHotKeyInfo TranslateScreenGamepadKey
        {
            get => _translateScreenGamepadKey;
            set
            {
                SetProperty(ref _translateScreenGamepadKey, value);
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

        public GamepadHotKeyInfo SettingVisibilityGamepadKey
        {
            get => _settingVisibilityGamepadKey;
            set
            {
                SetProperty(ref _settingVisibilityGamepadKey, value);
            }
        }

        private HotKeyInfo _translateScreenKey;
        private HotKeyInfo _translateRegionKey;
        private HotKeyInfo _settingVisibilityKey;
        private GamepadHotKeyInfo _translateScreenGamepadKey;
        private GamepadHotKeyInfo _translateRegionGamepadKey;
        private GamepadHotKeyInfo _settingVisibilityGamepadKey;
    }
}
