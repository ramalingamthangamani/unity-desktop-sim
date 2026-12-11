using UnityEngine;

namespace DeskSimKit.Adapters.Meta
{
    /// <summary>
    /// Makes Meta's <c>OVRInput</c> answer from the simulated controllers, so every
    /// <c>OVRInput.Get</c> in a project — and the Interaction SDK's own controller data source,
    /// which is built on those same calls — sees a trigger pulled at the desk exactly as it
    /// sees one pulled on a controller. Nothing that reads input is changed or even aware.
    ///
    /// <b>HOW.</b> <c>OVRInput</c> keeps one object per controller type in a public list, each
    /// holding the state it last polled from the device plus the state before that. This
    /// bridge writes the simulated state onto the three Touch entries (both, left, right)
    /// straight after the poll. The entries stay the SDK's own, so its button maps — what
    /// "Button.One" means on a left controller — keep doing the translating.
    ///
    /// <b>⚠ WITH NO HEADSET, NOBODY POLLS.</b> <c>OVRManager</c> only initialises once an XR
    /// display exists, and until it has it returns from <c>Update</c> before it reaches
    /// <c>OVRInput.Update()</c>. So at a desk the bridge makes that call itself — once per
    /// frame, and never when <c>OVRManager</c> is doing it: a second poll in one frame copies
    /// "now" over "before" and every <c>GetDown</c>/<c>GetUp</c> in the project goes dead.
    ///
    /// <b>⚠ ONE INPUT PATH ONLY.</b> With <c>USING_INPUT_SYSTEM_PACKAGE</c> defined the SDK
    /// reads its controllers from Input System actions instead and never looks at these
    /// entries. The bridge says so and refuses, rather than writing state nothing reads.
    /// </summary>
    public sealed class OvrInputBridge
    {
        private OVRInput.OVRControllerBase _both, _left, _right;
        private int _lastFrame = int.MinValue;

        /// <summary>The bridge found its entries and is writing.</summary>
        public bool Installed { get; private set; }

        /// <summary>One line for the start-up log: what was found, or why it refused.</summary>
        public string Status { get; private set; } = "not installed";

        public bool Install()
        {
            Installed = false;

#if USING_INPUT_SYSTEM_PACKAGE
            Status = "REFUSED — OVRInput is compiled on its Input System path " +
                     "(USING_INPUT_SYSTEM_PACKAGE), which this bridge does not feed. Controller " +
                     "buttons will not reach OVRInput.";
            Debug.LogWarning("[DeskSim] OVRInput bridge " + Status);
            return false;
#else
            _both = _left = _right = null;

            if (OVRInput.controllers != null)
            {
                foreach (OVRInput.OVRControllerBase controller in OVRInput.controllers)
                {
                    if (controller == null) continue;

                    if (controller.controllerType == OVRInput.Controller.Touch) _both = controller;
                    else if (controller.controllerType == OVRInput.Controller.LTouch) _left = controller;
                    else if (controller.controllerType == OVRInput.Controller.RTouch) _right = controller;
                }
            }

            if (_both == null || _left == null || _right == null)
            {
                Status = "REFUSED — OVRInput's controller list has no Touch / LTouch / RTouch " +
                         "entry to write to. This SDK version keeps its controllers somewhere " +
                         "this bridge does not know.";
                Debug.LogWarning("[DeskSim] OVRInput bridge " + Status);
                return false;
            }

            Installed = true;
            _lastFrame = int.MinValue;
            Status = "OVRInput fed on its OVRPlugin path (" +
                     (OVRManager.OVRManagerinitialized
                         ? "OVRManager polls, the bridge writes after it"
                         : "OVRManager is not initialised without a headset, so the bridge polls") + ")";
            return true;
#endif
        }

        /// <summary>
        /// Present this frame's controllers. <paramref name="frameId"/> guards the poll: a
        /// second call in the same frame rewrites the state but does not poll again.
        /// </summary>
        public void Write(in DeskSimFrame frame, int frameId)
        {
            if (!Installed) return;

            if (frameId != _lastFrame)
            {
                _lastFrame = frameId;

                // Shifts current into previous on every entry, which is what makes GetDown
                // and GetUp work. Left to OVRManager whenever OVRManager is alive.
                if (!OVRManager.OVRManagerinitialized) OVRInput.Update();
            }

            OVRPlugin.ControllerState6 both = Compose(frame.Left, frame.Right, true, true);

            _both.currentState = both;
            _left.currentState = Compose(frame.Left, frame.Right, true, false);
            _right.currentState = Compose(frame.Left, frame.Right, false, true);

            // The poll recomputed both of these from an empty device and left them at None.
            OVRInput.connectedControllerTypes = OVRInput.Controller.Touch;
            OVRInput.activeControllerType = OVRInput.Controller.Touch;
        }

        /// <summary>Let go: no buttons down, no controllers connected, nothing left pressed.</summary>
        public void Remove()
        {
            if (!Installed) return;
            Installed = false;

            var empty = new OVRPlugin.ControllerState6();

            foreach (OVRInput.OVRControllerBase controller in new[] { _both, _left, _right })
            {
                if (controller == null) continue;
                controller.currentState = empty;
                controller.previousState = empty;
            }

            OVRInput.connectedControllerTypes = OVRInput.Controller.None;
            OVRInput.activeControllerType = OVRInput.Controller.None;

            _both = _left = _right = null;
            Status = "not installed";
        }

        /// <summary>
        /// One device state the way OVRPlugin would report it for the Touch pair, a left
        /// controller alone, or a right one alone.
        ///
        /// The trigger and thumbstick BUTTON bits are not something a device sends: the SDK
        /// derives them from the axes inside the poll this write replaces, so they are derived
        /// here the same way, off the same threshold.
        /// </summary>
        private static OVRPlugin.ControllerState6 Compose(in DeskSimHand left, in DeskSimHand right,
                                                          bool includeLeft, bool includeRight)
        {
            var state = new OVRPlugin.ControllerState6();
            float threshold = OVRInput.AXIS_AS_BUTTON_THRESHOLD;
            uint buttons = 0, touches = 0, connected = 0;

            if (includeLeft)
            {
                connected |= (uint)OVRInput.Controller.LTouch;

                state.LIndexTrigger = left.Trigger;
                state.LHandTrigger = left.Grip;
                state.LThumbstick = new OVRPlugin.Vector2f { x = left.Stick.x, y = left.Stick.y };

                if (left.Primary) { buttons |= (uint)OVRInput.RawButton.X; touches |= (uint)OVRInput.RawTouch.X; }
                if (left.Secondary) { buttons |= (uint)OVRInput.RawButton.Y; touches |= (uint)OVRInput.RawTouch.Y; }
                if (left.Menu) buttons |= (uint)OVRInput.RawButton.Start;
                if (left.StickClick) buttons |= (uint)OVRInput.RawButton.LThumbstick;

                if (left.Trigger >= threshold) buttons |= (uint)OVRInput.RawButton.LIndexTrigger;
                if (left.Grip >= threshold) buttons |= (uint)OVRInput.RawButton.LHandTrigger;
                if (left.Stick.y >= threshold) buttons |= (uint)OVRInput.RawButton.LThumbstickUp;
                if (left.Stick.y <= -threshold) buttons |= (uint)OVRInput.RawButton.LThumbstickDown;
                if (left.Stick.x <= -threshold) buttons |= (uint)OVRInput.RawButton.LThumbstickLeft;
                if (left.Stick.x >= threshold) buttons |= (uint)OVRInput.RawButton.LThumbstickRight;

                if (left.Trigger > 0f) touches |= (uint)OVRInput.RawTouch.LIndexTrigger;
                if (left.StickClick || left.Stick.sqrMagnitude > 0f) touches |= (uint)OVRInput.RawTouch.LThumbstick;
            }

            if (includeRight)
            {
                connected |= (uint)OVRInput.Controller.RTouch;

                state.RIndexTrigger = right.Trigger;
                state.RHandTrigger = right.Grip;
                state.RThumbstick = new OVRPlugin.Vector2f { x = right.Stick.x, y = right.Stick.y };

                if (right.Primary) { buttons |= (uint)OVRInput.RawButton.A; touches |= (uint)OVRInput.RawTouch.A; }
                if (right.Secondary) { buttons |= (uint)OVRInput.RawButton.B; touches |= (uint)OVRInput.RawTouch.B; }
                if (right.Menu) buttons |= (uint)OVRInput.RawButton.Start;
                if (right.StickClick) buttons |= (uint)OVRInput.RawButton.RThumbstick;

                if (right.Trigger >= threshold) buttons |= (uint)OVRInput.RawButton.RIndexTrigger;
                if (right.Grip >= threshold) buttons |= (uint)OVRInput.RawButton.RHandTrigger;
                if (right.Stick.y >= threshold) buttons |= (uint)OVRInput.RawButton.RThumbstickUp;
                if (right.Stick.y <= -threshold) buttons |= (uint)OVRInput.RawButton.RThumbstickDown;
                if (right.Stick.x <= -threshold) buttons |= (uint)OVRInput.RawButton.RThumbstickLeft;
                if (right.Stick.x >= threshold) buttons |= (uint)OVRInput.RawButton.RThumbstickRight;

                if (right.Trigger > 0f) touches |= (uint)OVRInput.RawTouch.RIndexTrigger;
                if (right.StickClick || right.Stick.sqrMagnitude > 0f) touches |= (uint)OVRInput.RawTouch.RThumbstick;
            }

            state.ConnectedControllers = connected;
            state.Buttons = buttons;
            state.Touches = touches;
            return state;
        }
    }
}
