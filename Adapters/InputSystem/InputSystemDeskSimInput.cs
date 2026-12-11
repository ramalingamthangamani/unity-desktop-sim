using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace DeskSimKit.Adapters.InputSystem
{
    /// <summary>
    /// The desk's keyboard and mouse, read through Unity's Input System package.
    ///
    /// This file is the kit's whole dependency on that package. It registers itself, so a
    /// project that has the package gets a working desk simulator by having this folder; a
    /// project that does not skips the assembly (its define constraint is set by the package's
    /// presence) and supplies its own <see cref="IDeskSimInputSource"/>.
    ///
    /// ⚠ The profile's bindings are engine <c>KeyCode</c>s and this package has its own
    /// <c>Key</c> enum, with different members in a different order. <see cref="ToKey"/> is the
    /// translation, and a <c>KeyCode</c> it cannot place is reported ONCE by name rather than
    /// being read as "never pressed", which is how a binding goes quietly dead.
    /// </summary>
    public sealed class InputSystemDeskSimInput : IDeskSimInputSource
    {
        /// <summary>Wheel units per notch on backends that report the raw Windows figure.</summary>
        private const float RawNotch = 120f;

        private readonly System.Collections.Generic.HashSet<KeyCode> _reported =
            new System.Collections.Generic.HashSet<KeyCode>();

        public string Name => "Unity Input System (keyboard + mouse)";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => DeskSim.RegisterInput(new InputSystemDeskSimInput());

        public void Read(DeskSimBindings b, ref DeskSimInput input)
        {
            Mouse mouse = Mouse.current;

            input.ScreenSize = new Vector2(Screen.width, Screen.height);

            if (mouse != null)
            {
                input.PointerPixels = mouse.position.ReadValue();
                input.PointerDelta = mouse.delta.ReadValue();
                input.Scroll = Notches(mouse.scroll.ReadValue().y);
            }

            input.PointerInside = mouse != null && Application.isFocused &&
                                  input.PointerPixels.x >= 0f && input.PointerPixels.y >= 0f &&
                                  input.PointerPixels.x <= input.ScreenSize.x &&
                                  input.PointerPixels.y <= input.ScreenSize.y;

            input.Move = new Vector2(Axis(b.MoveRight, b.MoveLeft), Axis(b.MoveForward, b.MoveBack));
            input.Rise = Axis(b.MoveUp, b.MoveDown);

            input.LookDrag = Held(b.LookDrag);
            input.RotateHand = Held(b.RotateHand);
            input.ResetHandRotation = Pressed(b.ResetRotation);
            input.SwitchHand = Pressed(b.SwitchHand);

            input.Trigger = Held(b.Trigger);
            input.Grip = Held(b.Grip);
            input.LatchTrigger = Pressed(b.LatchTrigger);
            input.LatchGrip = Pressed(b.LatchGrip);
            input.BothTriggers = Held(b.BothTriggers);
            input.BothGrips = Held(b.BothGrips);

            input.Primary = Held(b.Primary);
            input.Secondary = Held(b.Secondary);
            input.Menu = Held(b.Menu);
            input.StickClick = Held(b.StickClick);
            input.Stick = new Vector2(Axis(b.StickRight, b.StickLeft), Axis(b.StickUp, b.StickDown));

            input.ReachToSurface = Pressed(b.ReachToSurface);
            input.SurfaceDistance = -1f;
            input.RecallHands = Pressed(b.RecallHands);
            input.ToggleHelp = Pressed(b.ToggleHelp);
            input.ToggleEngaged = Pressed(b.ToggleEngaged);
        }

        /// <summary>
        /// Wheel movement in notches. The package reports either about one unit a notch or the
        /// raw 120, depending on its version and its scroll setting; anything large is the raw
        /// figure.
        /// </summary>
        private static float Notches(float raw)
            => Mathf.Abs(raw) >= RawNotch * 0.5f ? raw / RawNotch : raw;

        private float Axis(DeskSimBinding positive, DeskSimBinding negative)
            => (Held(positive) ? 1f : 0f) - (Held(negative) ? 1f : 0f);

        private bool Held(DeskSimBinding binding)
        {
            ButtonControl a = Control(binding.Key), b = Control(binding.Alternate);
            return (a != null && a.isPressed) || (b != null && b.isPressed);
        }

        private bool Pressed(DeskSimBinding binding)
        {
            ButtonControl a = Control(binding.Key), b = Control(binding.Alternate);
            return (a != null && a.wasPressedThisFrame) || (b != null && b.wasPressedThisFrame);
        }

        private ButtonControl Control(KeyCode code)
        {
            if (code == KeyCode.None) return null;

            if (code >= KeyCode.Mouse0 && code <= KeyCode.Mouse6)
            {
                Mouse mouse = Mouse.current;
                if (mouse == null) return null;

                switch (code)
                {
                    case KeyCode.Mouse0: return mouse.leftButton;
                    case KeyCode.Mouse1: return mouse.rightButton;
                    case KeyCode.Mouse2: return mouse.middleButton;
                    case KeyCode.Mouse3: return mouse.backButton;
                    case KeyCode.Mouse4: return mouse.forwardButton;
                }

                return Unsupported(code);
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return null;

            Key key = ToKey(code);
            return key == Key.None ? Unsupported(code) : keyboard[key];
        }

        private ButtonControl Unsupported(KeyCode code)
        {
            if (_reported.Add(code))
            {
                Debug.LogWarning("[DeskSim] The profile binds '" + code + "', which this input " +
                                 "adapter cannot read, so that binding does nothing. Bind a " +
                                 "letter, digit, function, keypad, modifier, arrow or common " +
                                 "punctuation key, or mouse button 0–4.");
            }

            return null;
        }

        /// <summary>The Input System key for an engine key code, or <c>Key.None</c>.</summary>
        public static Key ToKey(KeyCode code)
        {
            if (code >= KeyCode.A && code <= KeyCode.Z) return Key.A + (code - KeyCode.A);
            if (code >= KeyCode.Alpha1 && code <= KeyCode.Alpha9) return Key.Digit1 + (code - KeyCode.Alpha1);
            if (code >= KeyCode.Keypad0 && code <= KeyCode.Keypad9) return Key.Numpad0 + (code - KeyCode.Keypad0);
            if (code >= KeyCode.F1 && code <= KeyCode.F12) return Key.F1 + (code - KeyCode.F1);

            switch (code)
            {
                case KeyCode.Alpha0: return Key.Digit0;
                case KeyCode.Space: return Key.Space;
                case KeyCode.Tab: return Key.Tab;
                case KeyCode.Return: return Key.Enter;
                case KeyCode.KeypadEnter: return Key.NumpadEnter;
                case KeyCode.Escape: return Key.Escape;
                case KeyCode.Backspace: return Key.Backspace;
                case KeyCode.Delete: return Key.Delete;
                case KeyCode.Insert: return Key.Insert;
                case KeyCode.Home: return Key.Home;
                case KeyCode.End: return Key.End;
                case KeyCode.PageUp: return Key.PageUp;
                case KeyCode.PageDown: return Key.PageDown;
                case KeyCode.UpArrow: return Key.UpArrow;
                case KeyCode.DownArrow: return Key.DownArrow;
                case KeyCode.LeftArrow: return Key.LeftArrow;
                case KeyCode.RightArrow: return Key.RightArrow;
                case KeyCode.LeftShift: return Key.LeftShift;
                case KeyCode.RightShift: return Key.RightShift;
                case KeyCode.LeftControl: return Key.LeftCtrl;
                case KeyCode.RightControl: return Key.RightCtrl;
                case KeyCode.LeftAlt: return Key.LeftAlt;
                case KeyCode.RightAlt: return Key.RightAlt;
                case KeyCode.CapsLock: return Key.CapsLock;
                case KeyCode.BackQuote: return Key.Backquote;
                case KeyCode.Minus: return Key.Minus;
                case KeyCode.Equals: return Key.Equals;
                case KeyCode.LeftBracket: return Key.LeftBracket;
                case KeyCode.RightBracket: return Key.RightBracket;
                case KeyCode.Backslash: return Key.Backslash;
                case KeyCode.Semicolon: return Key.Semicolon;
                case KeyCode.Quote: return Key.Quote;
                case KeyCode.Comma: return Key.Comma;
                case KeyCode.Period: return Key.Period;
                case KeyCode.Slash: return Key.Slash;
                case KeyCode.KeypadPlus: return Key.NumpadPlus;
                case KeyCode.KeypadMinus: return Key.NumpadMinus;
                case KeyCode.KeypadMultiply: return Key.NumpadMultiply;
                case KeyCode.KeypadDivide: return Key.NumpadDivide;
                case KeyCode.KeypadPeriod: return Key.NumpadPeriod;
                default: return Key.None;
            }
        }
    }
}
