using NUnit.Framework;
using UnityEngine;

namespace DeskSimKit.Adapters.Meta.Tests
{
    /// <summary>
    /// The half of the Meta adapter that can be proved without pressing Play: that a control
    /// squeezed at the desk comes out of <c>OVRInput</c>, by the same calls project code makes,
    /// as if a controller had been squeezed.
    ///
    /// The editor here is in the same state a desk session is — no headset, so
    /// <c>OVRManager</c> has not initialised and nothing is polling <c>OVRInput</c> — which is
    /// exactly the path the bridge has to carry by itself. Every test asks through the public
    /// <c>OVRInput</c> API and never looks at what the bridge wrote.
    /// </summary>
    public class OvrInputBridgeTests
    {
        private OvrInputBridge _bridge;
        private int _frame;

        [SetUp]
        public void SetUp()
        {
            _bridge = new OvrInputBridge();

            if (!_bridge.Install())
                Assert.Ignore("The bridge refused to install here: " + _bridge.Status);

            _frame = 1000;
        }

        [TearDown]
        public void TearDown()
        {
            // OVRInput's state is static. Left written, it would report held buttons to every
            // test — and every editor tool — that runs after this one.
            _bridge.Remove();
        }

        [Test]
        public void Both_controllers_report_connected()
        {
            Write(new DeskSimFrame());

            Assert.IsTrue(OVRInput.IsControllerConnected(OVRInput.Controller.LTouch));
            Assert.IsTrue(OVRInput.IsControllerConnected(OVRInput.Controller.RTouch));
            Assert.AreEqual(OVRInput.Controller.Touch,
                            OVRInput.GetConnectedControllers() & OVRInput.Controller.Touch);
        }

        [Test]
        public void A_squeezed_right_trigger_reads_as_squeezed_on_the_right_only()
        {
            var frame = new DeskSimFrame();
            frame.Right.Trigger = 1f;
            Write(frame);

            Assert.That(OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, OVRInput.Controller.RTouch),
                        Is.GreaterThan(0.99f));
            Assert.IsTrue(OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch),
                          "a trigger past half-way must also read as the trigger BUTTON");

            Assert.That(OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, OVRInput.Controller.LTouch),
                        Is.LessThan(0.01f));
            Assert.IsFalse(OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch));
        }

        [Test]
        public void On_the_pair_the_left_is_primary_and_the_right_is_secondary()
        {
            var frame = new DeskSimFrame();
            frame.Left.Grip = 1f;
            frame.Right.Trigger = 1f;
            Write(frame);

            Assert.That(OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, OVRInput.Controller.Touch),
                        Is.GreaterThan(0.99f));
            Assert.That(OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger, OVRInput.Controller.Touch),
                        Is.GreaterThan(0.99f));
            Assert.That(OVRInput.Get(OVRInput.Axis1D.SecondaryHandTrigger, OVRInput.Controller.Touch),
                        Is.LessThan(0.01f));
        }

        [Test]
        public void A_press_is_down_for_exactly_one_frame_and_up_for_exactly_one()
        {
            var open = new DeskSimFrame();
            var closed = new DeskSimFrame();
            closed.Left.Grip = 1f;

            Write(open);
            Assert.IsFalse(OVRInput.GetDown(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.LTouch));

            Write(closed);
            Assert.IsTrue(OVRInput.GetDown(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.LTouch),
                          "the frame it closes");

            Write(closed);
            Assert.IsFalse(OVRInput.GetDown(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.LTouch),
                           "still held is not pressed again");
            Assert.IsTrue(OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.LTouch));

            Write(open);
            Assert.IsTrue(OVRInput.GetUp(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.LTouch),
                          "the frame it opens");
        }

        [Test]
        public void Writing_twice_in_one_frame_does_not_swallow_the_press()
        {
            var closed = new DeskSimFrame();
            closed.Right.Grip = 1f;

            Write(new DeskSimFrame());

            _frame++;
            _bridge.Write(closed, _frame);
            _bridge.Write(closed, _frame);

            Assert.IsTrue(OVRInput.GetDown(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.RTouch),
                "a second poll in the same frame would have copied 'now' over 'before' and lost this");
        }

        [Test]
        public void The_face_buttons_land_on_the_right_letters()
        {
            var frame = new DeskSimFrame();
            frame.Right.Primary = true;
            frame.Left.Secondary = true;
            Write(frame);

            Assert.IsTrue(OVRInput.Get(OVRInput.RawButton.A), "right primary is A");
            Assert.IsTrue(OVRInput.Get(OVRInput.RawButton.Y), "left secondary is Y");
            Assert.IsFalse(OVRInput.Get(OVRInput.RawButton.B));
            Assert.IsFalse(OVRInput.Get(OVRInput.RawButton.X));

            Assert.IsTrue(OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.RTouch));
            Assert.IsTrue(OVRInput.Get(OVRInput.Button.Two, OVRInput.Controller.LTouch));
        }

        [Test]
        public void The_thumbstick_reads_as_an_axis_and_as_a_direction()
        {
            var frame = new DeskSimFrame();
            frame.Right.Stick = new Vector2(0f, 1f);
            Write(frame);

            Vector2 stick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.RTouch);

            Assert.That(stick.y, Is.GreaterThan(0.9f));
            Assert.IsTrue(OVRInput.Get(OVRInput.RawButton.RThumbstickUp));
        }

        [Test]
        public void Removing_the_bridge_leaves_nothing_held_and_nothing_connected()
        {
            var frame = new DeskSimFrame();
            frame.Left.Trigger = 1f;
            frame.Right.Grip = 1f;
            frame.Right.Primary = true;
            Write(frame);

            _bridge.Remove();

            Assert.AreEqual(OVRInput.Controller.None, OVRInput.GetConnectedControllers());
            Assert.IsFalse(OVRInput.Get(OVRInput.RawButton.A));
            Assert.That(OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, OVRInput.Controller.LTouch),
                        Is.LessThan(0.01f));
            Assert.IsFalse(OVRInput.GetUp(OVRInput.RawButton.A),
                           "standing down must not read as a button being released");
        }

        private void Write(DeskSimFrame frame)
        {
            _frame++;
            _bridge.Write(frame, _frame);
        }
    }
}
