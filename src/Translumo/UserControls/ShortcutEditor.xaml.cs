using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SharpDX.XInput;
using Translumo.HotKeys;
using Translumo.MVVM.Models;
using Translumo.Utils;

namespace Translumo.Controls
{
    /// <summary>
    /// Shows assigned keys and records a new combination, <see cref="HotKeyModel"/> is expected as DataContext
    /// </summary>
    public partial class ShortcutEditor : UserControl
    {
        public static readonly DependencyProperty BeginEditCommandProperty =
            DependencyProperty.Register(nameof(BeginEditCommand), typeof(ICommand), typeof(ShortcutEditor));
        public static readonly DependencyProperty EndEditCommandProperty =
            DependencyProperty.Register(nameof(EndEditCommand), typeof(ICommand), typeof(ShortcutEditor));

        public ICommand BeginEditCommand
        {
            get => (ICommand)GetValue(BeginEditCommandProperty);
            set => SetValue(BeginEditCommandProperty, value);
        }

        public ICommand EndEditCommand
        {
            get => (ICommand)GetValue(EndEditCommandProperty);
            set => SetValue(EndEditCommandProperty, value);
        }

        private HotKeyModel Model => DataContext as HotKeyModel;

        private bool _isEditing;

        public ShortcutEditor()
        {
            InitializeComponent();

            PreviewKeyDown += OnPreviewKeyDown;
            IsKeyboardFocusWithinChanged += (_, e) =>
            {
                if (!(bool)e.NewValue)
                {
                    EndEdit();
                }
            };
            Unloaded += (_, _) => EndEdit();
        }

        private void EditButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_isEditing)
            {
                EndEdit();
                return;
            }

            _isEditing = true;
            ShowPrompt("Str.Settings.PressKeys");
            KeysPanel.Visibility = Visibility.Collapsed;
            PromptText.Visibility = Visibility.Visible;
            BeginEditCommand?.Execute(null);
            this.SubscribeControllerKeyDown(OnControllerKeyDown);
            Focus();
        }

        private void EndEdit()
        {
            if (!_isEditing)
            {
                return;
            }

            _isEditing = false;
            KeysPanel.Visibility = Visibility.Visible;
            PromptText.Visibility = Visibility.Collapsed;
            this.UnsubscribeControllerKeyDown(OnControllerKeyDown);
            EndEditCommand?.Execute(null);
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_isEditing)
            {
                return;
            }

            e.Handled = true;
            var key = e.GetActualKey();
            if (IsModifier(key))
            {
                return;
            }

            var modifiers = e.KeyboardDevice.Modifiers;
            if (modifiers == ModifierKeys.None)
            {
                if (key == Key.Escape)
                {
                    EndEdit();
                    return;
                }

                if (IsTypingKey(key))
                {
                    // Such hotkey would make the key unusable in all other apps
                    ShowPrompt("Str.Settings.ModifierRequired");
                    return;
                }
            }

            Model.GamepadHotKey = new GamepadHotKeyInfo(GamepadKeyCode.None);
            Model.HotKey = new HotKeyInfo(key, (KeyModifier)modifiers);
            EndEdit();
        }

        private void OnControllerKeyDown(object sender, GamepadKeyPressedEventArgs e)
        {
            e.Handled = true;
            Model.GamepadHotKey = new GamepadHotKeyInfo(e.KeyCode);
            EndEdit();
        }

        private void ShowPrompt(string textKey)
        {
            PromptText.SetResourceReference(TextBlock.TextProperty, textKey);
        }

        private static bool IsModifier(Key key)
        {
            return key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
                or Key.LWin or Key.RWin;
        }

        private static bool IsTypingKey(Key key)
        {
            return key is >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9 or >= Key.Left and <= Key.Down
                or Key.Space or Key.Enter or Key.Tab or Key.Back or Key.Delete;
        }
    }
}
