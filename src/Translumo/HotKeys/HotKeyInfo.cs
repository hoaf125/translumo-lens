using System.Collections.Generic;
using System.Windows.Input;

namespace Translumo.HotKeys
{
    public class HotKeyInfo
    {
        public Key Key { get; set; }

        public KeyModifier KeyModifier { get; set; }

        public HotKeyInfo(Key key, KeyModifier keyModifier)
        {
            Key = key;
            KeyModifier = keyModifier;
        }

        public HotKeyInfo()
        {
        }

        public override bool Equals(object obj)
        {
            var anotherHotKey = obj as HotKeyInfo;
            if (anotherHotKey == null)
            {
                return false;
            }

            return this.Key == anotherHotKey.Key && this.KeyModifier == anotherHotKey.KeyModifier;
        }

        public IReadOnlyList<string> GetKeyNames()
        {
            var names = new List<string>();
            foreach (var modifier in new[] { KeyModifier.Ctrl, KeyModifier.Alt, KeyModifier.Shift, KeyModifier.Win })
            {
                if (KeyModifier.HasFlag(modifier))
                {
                    names.Add(modifier.ToString());
                }
            }

            names.Add(Key switch
            {
                Key.Oem3 => "~",
                >= Key.D0 and <= Key.D9 => (Key - Key.D0).ToString(),
                _ => Key.ToString()
            });

            return names;
        }

        public override string ToString()
        {
            var keyStr = Key == Key.Oem3 ? "~" : Key.ToString();
            if (KeyModifier == KeyModifier.None)
            {
                return keyStr;
            }

            return KeyModifier.ToString() + "+" + keyStr;
        }
    }
}
