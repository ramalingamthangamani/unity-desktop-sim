using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeskSimKit
{
    /// <summary>
    /// One action's keys: a main one and an optional second. <c>KeyCode</c> is the engine's own
    /// enum and covers mouse buttons too, so a binding names no input framework — the input
    /// source is the only thing that knows how to ask whether one is down.
    /// </summary>
    [Serializable]
    public struct DeskSimBinding
    {
        public KeyCode Key;
        public KeyCode Alternate;

        public DeskSimBinding(KeyCode key, KeyCode alternate = KeyCode.None)
        {
            Key = key;
            Alternate = alternate;
        }

        public override string ToString()
        {
            if (Key == KeyCode.None && Alternate == KeyCode.None) return "unbound";
            if (Alternate == KeyCode.None) return Name(Key);
            if (Key == KeyCode.None) return Name(Alternate);
            return Name(Key) + " / " + Name(Alternate);
        }

        private static string Name(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.Mouse0: return "Left mouse";
                case KeyCode.Mouse1: return "Right mouse";
                case KeyCode.Mouse2: return "Middle mouse";
                default: return key.ToString();
            }
        }
    }

    /// <summary>
    /// Every control the kit reads, as data.
    ///
    /// ⚠ THE DEFAULTS LEAVE A HOST'S OWN DESK KEYS ALONE. Projects built from the template this
    /// kit was written in already use Enter, Space, the arrow keys, the digits, Backspace, R, S
    /// and V for their own development shortcuts — which is why walking is on W A X D (a
    /// diamond around the unbound S) rather than W A S D, and why nothing here needs Ctrl,
    /// which the Unity editor keeps for itself even while the game view has focus.
    /// </summary>
    [Serializable]
    public class DeskSimBindings
    {
        [Header("Walk")]
        public DeskSimBinding MoveForward = new DeskSimBinding(KeyCode.W);
        public DeskSimBinding MoveBack = new DeskSimBinding(KeyCode.X);
        public DeskSimBinding MoveLeft = new DeskSimBinding(KeyCode.A);
        public DeskSimBinding MoveRight = new DeskSimBinding(KeyCode.D);
        public DeskSimBinding MoveUp = new DeskSimBinding(KeyCode.E);
        public DeskSimBinding MoveDown = new DeskSimBinding(KeyCode.Q);

        [Header("Look")]
        [Tooltip("Held: moving the mouse turns the head. The active hand stays where it is in " +
                 "the room meanwhile, as a real hand does when its owner looks round.")]
        public DeskSimBinding LookDrag = new DeskSimBinding(KeyCode.Mouse2, KeyCode.LeftShift);

        [Header("Hands")]
        public DeskSimBinding SwitchHand = new DeskSimBinding(KeyCode.Tab);
        public DeskSimBinding Trigger = new DeskSimBinding(KeyCode.Mouse0);
        public DeskSimBinding Grip = new DeskSimBinding(KeyCode.Mouse1);

        [Tooltip("Toggles the active hand's index trigger staying squeezed, so it survives a " +
                 "switch to the other hand.")]
        public DeskSimBinding LatchTrigger = new DeskSimBinding(KeyCode.T);

        [Tooltip("Toggles the active hand's grip staying squeezed. This is how a two-handed " +
                 "hold is made with one mouse: grip, latch, switch hands.")]
        public DeskSimBinding LatchGrip = new DeskSimBinding(KeyCode.G);

        public DeskSimBinding BothTriggers = new DeskSimBinding(KeyCode.B);
        public DeskSimBinding BothGrips = new DeskSimBinding(KeyCode.N);

        [Tooltip("Sends the active hand to the surface under the cursor.")]
        public DeskSimBinding ReachToSurface = new DeskSimBinding(KeyCode.F);

        [Tooltip("Held: moving the mouse turns the active hand where it is; the wheel rolls it.")]
        public DeskSimBinding RotateHand = new DeskSimBinding(KeyCode.Z);

        public DeskSimBinding ResetRotation = new DeskSimBinding(KeyCode.C);

        [Tooltip("Lets go of everything and brings both hands back in front of the wearer.")]
        public DeskSimBinding RecallHands = new DeskSimBinding(KeyCode.H);

        [Header("Controller buttons (active hand)")]
        [Tooltip("A on the right controller, X on the left.")]
        public DeskSimBinding Primary = new DeskSimBinding(KeyCode.J);

        [Tooltip("B on the right controller, Y on the left.")]
        public DeskSimBinding Secondary = new DeskSimBinding(KeyCode.K);

        public DeskSimBinding Menu = new DeskSimBinding(KeyCode.M);
        public DeskSimBinding StickClick = new DeskSimBinding(KeyCode.L);
        public DeskSimBinding StickUp = new DeskSimBinding(KeyCode.Keypad8);
        public DeskSimBinding StickDown = new DeskSimBinding(KeyCode.Keypad2);
        public DeskSimBinding StickLeft = new DeskSimBinding(KeyCode.Keypad4);
        public DeskSimBinding StickRight = new DeskSimBinding(KeyCode.Keypad6);

        [Header("Kit")]
        public DeskSimBinding ToggleHelp = new DeskSimBinding(KeyCode.Slash);
        public DeskSimBinding ToggleEngaged = new DeskSimBinding(KeyCode.F8);

        /// <summary>
        /// Every control with the words the help card shows for it, in the order it shows them:
        /// what it does, then the keys that do it. One list, so a control cannot exist without
        /// appearing on the card.
        /// </summary>
        public IEnumerable<KeyValuePair<string, string>> Describe()
        {
            yield return Row("Walk forward / back", Keys(MoveForward, MoveBack));
            yield return Row("Walk left / right", Keys(MoveLeft, MoveRight));
            yield return Row("Head up / down", Keys(MoveUp, MoveDown));
            yield return Row("Look", "hold " + LookDrag + ", move mouse");
            yield return Row("Move the active hand", "Mouse");
            yield return Row("Hand nearer / farther", "Mouse wheel");
            yield return Row("Hand to the surface under the cursor", Keys(ReachToSurface));
            yield return Row("Switch hand", Keys(SwitchHand));
            yield return Row("Index trigger", Keys(Trigger));
            yield return Row("Grip", Keys(Grip));
            yield return Row("Keep trigger / grip squeezed", Keys(LatchTrigger, LatchGrip));
            yield return Row("Both triggers / both grips", Keys(BothTriggers, BothGrips));
            yield return Row("Turn the hand", "hold " + RotateHand + ", move mouse, wheel rolls");
            yield return Row("Square the hand up again", Keys(ResetRotation));
            yield return Row("Let go and recall both hands", Keys(RecallHands));
            yield return Row("A or X  /  B or Y button", Keys(Primary, Secondary));
            yield return Row("Menu  /  thumbstick click", Keys(Menu, StickClick));
            yield return Row("Thumbstick", Keys(StickUp, StickDown, StickLeft, StickRight));
            yield return Row("This card", Keys(ToggleHelp));
            yield return Row("Desk sim on / off", Keys(ToggleEngaged));
        }

        private static KeyValuePair<string, string> Row(string label, string keys)
            => new KeyValuePair<string, string>(label, keys);

        private static string Keys(params DeskSimBinding[] bindings)
        {
            var names = new List<string>(bindings.Length);
            foreach (DeskSimBinding binding in bindings) names.Add(binding.ToString());
            return string.Join("   ", names);
        }
    }

    /// <summary>
    /// Every tunable of the desk simulator, and the one switch that decides whether it runs.
    ///
    /// Put an asset of this type at <c>Resources/DeskSimProfile</c> to change anything. With no
    /// asset the kit runs on a runtime instance, so the field initialisers below ARE the
    /// defaults — there is no second copy of them to drift.
    /// </summary>
    [CreateAssetMenu(menuName = "Desk Sim Kit/Profile", fileName = "DeskSimProfile")]
    public sealed class DeskSimProfile : ScriptableObject
    {
        [Header("When it runs")]
        [Tooltip("Automatic: takes the rig over whenever no headset is driving it.\n" +
                 "Manual: waits for the engage key.\nOff: nothing is created at all.")]
        public DeskSimActivation Activation = DeskSimActivation.Automatic;

        [Tooltip("How long the rig must have gone without a headset before the kit engages. A " +
                 "tethered headset can take a few frames to report in; engaging inside that " +
                 "window would put simulated hands under a real wearer.")]
        [Min(0f)] public float SettleSeconds = 0.5f;

        [Tooltip("Also run in a release player build. Off by design: the kit runs in the editor " +
                 "and in development builds, and a shipped build should have no keyboard path " +
                 "into the hands.")]
        public bool AllowInReleaseBuilds;

        [Tooltip("Draw the status line, the hand markers and the help card.")]
        public bool ShowHud = true;

        [Header("Head")]
        [Tooltip("Height of the simulated eye above the floor, in metres.")]
        [Range(0.5f, 2.2f)] public float EyeHeight = 1.65f;

        [Tooltip("Walking speed in metres per second.")]
        [Min(0.05f)] public float MoveSpeed = 1.2f;

        [Tooltip("Degrees the head turns per pixel of mouse movement while looking.")]
        [Min(0.01f)] public float LookDegreesPerPixel = 0.15f;

        [Tooltip("How far the head can tip up or down, in degrees.")]
        [Range(10f, 89f)] public float PitchLimit = 85f;

        [Header("Hands")]
        [Tooltip("Distance from the eye at which the cursor carries a hand, to start with.")]
        [Min(0.05f)] public float ReachDefault = 0.45f;

        [Min(0.02f)] public float ReachMin = 0.1f;
        [Min(0.1f)] public float ReachMax = 2f;

        [Tooltip("Metres the hand moves per wheel notch.")]
        [Min(0.001f)] public float ReachMetresPerNotch = 0.03f;

        [Tooltip("How far short of a surface the hand stops when sent to it, so the controller " +
                 "origin ends up at the surface rather than inside it.")]
        [Min(0f)] public float PalmStandOff = 0.02f;

        [Tooltip("Degrees the hand turns per pixel of mouse movement while turning it.")]
        [Min(0.01f)] public float RotateDegreesPerPixel = 0.3f;

        [Tooltip("Degrees the hand rolls per wheel notch while turning it.")]
        [Min(0.1f)] public float RollDegreesPerNotch = 10f;

        [Tooltip("A hand that is SQUEEZING is not snatched to the cursor when it becomes the " +
                 "active one: it waits where it is until the cursor is brought within this many " +
                 "pixels of it. Otherwise switching hands would yank whatever it holds.")]
        [Min(4f)] public float PickupRadiusPixels = 48f;

        [Tooltip("A free hand left behind farther than this from the head comes back to its rest " +
                 "place and rides along. A squeezing hand never does — it is holding something.")]
        [Min(0.2f)] public float LeashMetres = 1f;

        [Tooltip("Where the right hand rests, relative to the head and facing the way the wearer " +
                 "faces. The left hand mirrors it.")]
        public Vector3 RestOffset = new Vector3(0.2f, -0.35f, 0.3f);

        [Tooltip("Seconds a trigger takes to travel from open to closed. Never zero in practice: " +
                 "a trigger that jumps to 1 in a single frame skips every threshold on the way.")]
        [Range(0f, 0.5f)] public float SqueezeSeconds = 0.08f;

        [Header("Reach to surface")]
        [Tooltip("Layers the reach-to-surface ray can land on.")]
        public LayerMask SurfaceLayers = ~0;

        [Tooltip("Let the ray land on trigger colliders as well. On, because instruments are " +
                 "often trigger-only volumes and those are exactly what a hand is sent to.")]
        public bool SurfaceIncludesTriggers = true;

        [Header("Controls")]
        public DeskSimBindings Bindings = new DeskSimBindings();

        private void OnValidate()
        {
            if (ReachMax < ReachMin) ReachMax = ReachMin;
            ReachDefault = Mathf.Clamp(ReachDefault, ReachMin, ReachMax);
            if (Bindings == null) Bindings = new DeskSimBindings();
        }
    }
}
