using UnityEngine;
using UnityEngine.InputSystem;

namespace OCC
{
    public enum InputMode { Touch, Keyboard, Gamepad }

    /// <summary>
    /// OWNER: input/UX contract. Which input the player is actually using, and hint wording that matches it. The mode follows
    /// the LAST device used (a touch on the HUD, a key, a gamepad stick or button), not the platform: a browser on a laptop
    /// with a touchscreen, or the editor's Game view, can be either. Starts as Touch on phones/tablets and wherever a
    /// touchscreen is present, else Keyboard. All strings are ASCII (WebGL/phone fonts).
    /// Writers: PlayerInputAdapter (keyboard/gamepad activity), the touch widgets (pointer down) through <see cref="NoteTouch"/>.
    /// </summary>
    public static class InputPrompts
    {
        static InputMode mode;
        static bool init;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { init = false; Changed = null; }

        public static event System.Action Changed;

        public static InputMode Mode
        {
            get
            {
                if (!init) { init = true; mode = Application.isMobilePlatform || Touchscreen.current != null ? InputMode.Touch : InputMode.Keyboard; }
                return mode;
            }
        }

        public static bool IsTouch => Mode == InputMode.Touch;

        static void Set(InputMode m)
        {
            if (Mode == m) return;
            mode = m;
            Changed?.Invoke();
        }

        public static void NoteTouch() => Set(InputMode.Touch);
        public static void NoteKeyboard() => Set(InputMode.Keyboard);
        public static void NoteGamepad() => Set(InputMode.Gamepad);

        // ---- wording, one per action ----
        public static string Push => Mode == InputMode.Touch ? "Hold PUSH" : Mode == InputMode.Gamepad ? "Hold RT" : "Hold W or Space";
        public static string Steer => Mode == InputMode.Touch ? "Steer with the stick" : Mode == InputMode.Gamepad ? "Steer with the left stick" : "Steer with A and D";
        public static string Brake => Mode == InputMode.Touch ? "Hold BRAKE" : Mode == InputMode.Gamepad ? "Hold LT" : "Hold S";
        public static string Lean => Mode == InputMode.Touch ? (ControlPrefs.AssistLean ? "Lean is automatic" : "Hold < LEAN or LEAN >")
                                    : Mode == InputMode.Gamepad ? "Hold LB or RB" : "Hold Q or E";
        public static string UseItem => Mode == InputMode.Touch ? "Tap the ITEM button" : Mode == InputMode.Gamepad ? "Press B" : "Press X or Shift";
        public static string Reset => Mode == InputMode.Touch ? "Hold RESET" : Mode == InputMode.Gamepad ? "Press Y" : "Press R";
        public static string Brace => Mode == InputMode.Touch ? "Tap BRACE" : Mode == InputMode.Gamepad ? "Press A" : "Press F";
        public static string Pause => Mode == InputMode.Touch ? "Tap II" : Mode == InputMode.Gamepad ? "Press Start" : "Press Esc";
    }
}
