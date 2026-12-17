using System.Collections.Generic;
using UnityEngine;

namespace Game.UIWindows
{
    /// <summary>
    /// The HUD: the buttons that open the windows, kept apart from the windows themselves. Every <see cref="HudButton"/>
    /// under it is registered when the HUD wakes up, and a tap on one shows its window; a button made later is registered
    /// with <see cref="Register"/>. The HUD is a window of its own, shown during the game like the other HUD windows.
    /// </summary>
    public sealed class HudUIController : BaseUIWindow
    {
        private readonly List<HudButton> _buttons = new List<HudButton>();

        public IReadOnlyList<HudButton> Buttons => _buttons;

        private void Awake()
        {
            foreach (HudButton button in GetComponentsInChildren<HudButton>(true))
                Register(button);
        }

        /// <summary>From now on a tap on <paramref name="button"/> opens its window.</summary>
        public void Register(HudButton button)
        {
            if (button == null || _buttons.Contains(button))
                return;

            if (button.Window == null)
            {
                Debug.LogError($"[HudUIController] {button.name} opens no window: set its Window.", button);
                return;
            }

            _buttons.Add(button);
            button.Button.onClick.AddListener(() => Open(button.Window));
        }

        /// <summary>Shows <paramref name="window"/>, as a tap on its button does.</summary>
        public void Open(BaseUIWindow window)
        {
            window.Show();
        }

        /// <summary>Fades the buttons that open <paramref name="window"/> in or out.</summary>
        public void SetButtonsShown(BaseUIWindow window, bool isShown)
        {
            foreach (HudButton button in _buttons)
            {
                if (button.Window == window)
                    button.SetShown(isShown);
            }
        }
    }
}
