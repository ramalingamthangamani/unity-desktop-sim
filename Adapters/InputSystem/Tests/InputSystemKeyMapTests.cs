using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskSimKit.Adapters.InputSystem.Tests
{
    /// <summary>
    /// The profile binds engine key codes; the Input System has its own key enum, in a
    /// different order. A wrong row in the translation is a control that never fires and says
    /// nothing, so the translation is checked rather than trusted.
    /// </summary>
    public class InputSystemKeyMapTests
    {
        [TestCase(KeyCode.A, Key.A)]
        [TestCase(KeyCode.M, Key.M)]
        [TestCase(KeyCode.Z, Key.Z)]
        [TestCase(KeyCode.Alpha0, Key.Digit0)]
        [TestCase(KeyCode.Alpha1, Key.Digit1)]
        [TestCase(KeyCode.Alpha9, Key.Digit9)]
        [TestCase(KeyCode.Keypad0, Key.Numpad0)]
        [TestCase(KeyCode.Keypad5, Key.Numpad5)]
        [TestCase(KeyCode.Keypad9, Key.Numpad9)]
        [TestCase(KeyCode.F1, Key.F1)]
        [TestCase(KeyCode.F8, Key.F8)]
        [TestCase(KeyCode.F12, Key.F12)]
        [TestCase(KeyCode.Tab, Key.Tab)]
        [TestCase(KeyCode.Slash, Key.Slash)]
        [TestCase(KeyCode.LeftShift, Key.LeftShift)]
        [TestCase(KeyCode.LeftControl, Key.LeftCtrl)]
        [TestCase(KeyCode.Return, Key.Enter)]
        [TestCase(KeyCode.BackQuote, Key.Backquote)]
        public void A_key_code_becomes_the_same_physical_key(KeyCode code, Key expected)
        {
            Assert.AreEqual(expected, InputSystemDeskSimInput.ToKey(code));
        }

        [Test]
        public void A_key_code_with_no_counterpart_is_refused_rather_than_guessed()
        {
            Assert.AreEqual(Key.None, InputSystemDeskSimInput.ToKey(KeyCode.JoystickButton0));
            Assert.AreEqual(Key.None, InputSystemDeskSimInput.ToKey(KeyCode.None));
        }

        [Test]
        public void Every_default_binding_can_be_read_by_this_adapter()
        {
            var bindings = new DeskSimBindings();
            int checkedKeys = 0;

            foreach (FieldInfo field in typeof(DeskSimBindings).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (field.FieldType != typeof(DeskSimBinding)) continue;

                var binding = (DeskSimBinding)field.GetValue(bindings);
                foreach (KeyCode code in new[] { binding.Key, binding.Alternate })
                {
                    if (code == KeyCode.None) continue;
                    checkedKeys++;

                    bool mouse = code >= KeyCode.Mouse0 && code <= KeyCode.Mouse4;
                    Assert.IsTrue(mouse || InputSystemDeskSimInput.ToKey(code) != Key.None,
                        $"The default binding '{field.Name}' uses {code}, which this adapter cannot read — " +
                        "that control would do nothing out of the box.");
                }
            }

            Assert.Greater(checkedKeys, 20, "Found almost no bindings to check; the profile's shape has changed.");
        }
    }
}
