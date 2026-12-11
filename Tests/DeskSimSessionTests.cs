using NUnit.Framework;
using UnityEngine;

namespace DeskSimKit.Tests
{
    /// <summary>
    /// The rules of the simulator, played one frame at a time with no scene.
    ///
    /// Each test is a thing a person at a desk will do and a thing that must not happen to
    /// them: the hand must be under the cursor, a hand they parked must stay parked, and a
    /// hand that is holding something must never be yanked across the room by a key press.
    /// </summary>
    public class DeskSimSessionTests
    {
        // A square view at 90° makes the ray through (u, v) simply normalize(2u-1, 2v-1, 1).
        private static readonly DeskSimView View = new DeskSimView(90f, 1f);
        private const float Screen = 1000f;
        private const float Dt = 0.02f;

        private DeskSimProfile _profile;
        private DeskSimSession _session;

        [SetUp]
        public void SetUp()
        {
            _profile = ScriptableObject.CreateInstance<DeskSimProfile>();
            _session = new DeskSimSession(_profile);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_profile);
        }

        // ── Head ────────────────────────────────────────────────────────────────

        [Test]
        public void It_starts_standing_at_eye_height_looking_forward()
        {
            DeskSimPose head = _session.Frame.Head;

            Assert.That(head.Position, Is.EqualTo(new Vector3(0f, _profile.EyeHeight, 0f)));
            Assert.That(Quaternion.Angle(head.Rotation, Quaternion.identity), Is.LessThan(0.001f));
            Assert.That(head.Position.sqrMagnitude, Is.GreaterThan(1e-6f),
                "a head on the tracking origin is what an undriven rig looks like");
        }

        [Test]
        public void Walking_goes_where_the_wearer_faces_and_never_into_the_floor()
        {
            // Turn a quarter right and tip the head down, then walk forward for a second.
            DeskSimInput look = Cursor(0.5f, 0.5f);
            look.LookDrag = true;
            look.PointerDelta = new Vector2(90f / _profile.LookDegreesPerPixel, -40f / _profile.LookDegreesPerPixel);
            _session.Tick(look, View, Dt);

            DeskSimInput walk = Cursor(0.5f, 0.5f);
            walk.Move = new Vector2(0f, 1f);
            for (int i = 0; i < 50; i++) _session.Tick(walk, View, Dt);

            Vector3 moved = _session.Frame.Head.Position - new Vector3(0f, _profile.EyeHeight, 0f);

            Assert.That(moved.x, Is.EqualTo(_profile.MoveSpeed).Within(0.01f), "a quarter turn right faces +X");
            Assert.That(moved.y, Is.EqualTo(0f).Within(1e-4f), "looking down must not walk downward");
            Assert.That(moved.z, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void The_head_cannot_tip_past_its_limit()
        {
            DeskSimInput look = Cursor(0.5f, 0.5f);
            look.LookDrag = true;
            look.PointerDelta = new Vector2(0f, -100000f);
            _session.Tick(look, View, Dt);

            Vector3 forward = _session.Frame.Head.Rotation * Vector3.forward;

            Assert.That(Vector3.Angle(forward, Vector3.down), Is.EqualTo(90f - _profile.PitchLimit).Within(0.01f));
        }

        // ── The active hand ─────────────────────────────────────────────────────

        [Test]
        public void The_active_hand_sits_under_the_cursor_at_its_reach()
        {
            _session.Tick(Cursor(0.75f, 0.5f), View, Dt);

            DeskSimFrame frame = _session.Frame;
            Vector3 expected = frame.Head.Position + new Vector3(0.5f, 0f, 1f).normalized * _profile.ReachDefault;

            Assert.That(frame.Active, Is.EqualTo(DeskSimSide.Right));
            Assert.That(frame.Right.Mode, Is.EqualTo(DeskSimHandMode.Driven));
            Assert.That(Vector3.Distance(frame.Right.Pose.Position, expected), Is.LessThan(1e-4f));
            Assert.That(Vector3.Angle(frame.Right.Pose.Rotation * Vector3.forward, new Vector3(0.5f, 0f, 1f)),
                        Is.LessThan(0.01f), "the hand points along the ray it sits on");
        }

        [Test]
        public void The_wheel_moves_the_hand_nearer_and_farther_within_its_limits()
        {
            DeskSimInput away = Cursor(0.5f, 0.5f);
            away.Scroll = 2f;
            _session.Tick(away, View, Dt);

            Assert.That(_session.Frame.Right.Reach,
                        Is.EqualTo(_profile.ReachDefault + 2f * _profile.ReachMetresPerNotch).Within(1e-5f));

            away.Scroll = 1000f;
            _session.Tick(away, View, Dt);
            Assert.That(_session.Frame.Right.Reach, Is.EqualTo(_profile.ReachMax));

            away.Scroll = -1000f;
            _session.Tick(away, View, Dt);
            Assert.That(_session.Frame.Right.Reach, Is.EqualTo(_profile.ReachMin));
        }

        [Test]
        public void Sending_the_hand_to_a_surface_stops_it_just_short()
        {
            DeskSimInput reach = Cursor(0.5f, 0.5f);
            reach.ReachToSurface = true;
            reach.SurfaceDistance = 0.8f;
            _session.Tick(reach, View, Dt);

            Assert.That(_session.Frame.Right.Reach, Is.EqualTo(0.8f - _profile.PalmStandOff).Within(1e-5f));
        }

        [Test]
        public void Asking_for_a_surface_that_is_not_there_changes_nothing()
        {
            DeskSimInput reach = Cursor(0.5f, 0.5f);
            reach.ReachToSurface = true;
            reach.SurfaceDistance = -1f;
            _session.Tick(reach, View, Dt);

            Assert.That(_session.Frame.Right.Reach, Is.EqualTo(_profile.ReachDefault));
        }

        [Test]
        public void Looking_round_leaves_the_hand_where_it_is_in_the_room()
        {
            _session.Tick(Cursor(0.6f, 0.4f), View, Dt);
            DeskSimPose before = _session.Frame.Right.Pose;

            DeskSimInput look = Cursor(0.9f, 0.9f);
            look.LookDrag = true;
            look.PointerDelta = new Vector2(300f, 120f);
            _session.Tick(look, View, Dt);

            Assert.That(Quaternion.Angle(_session.Frame.Head.Rotation, Quaternion.identity), Is.GreaterThan(10f));
            Assert.That(_session.Frame.Right.Pose.Position, Is.EqualTo(before.Position));
            Assert.That(_session.Frame.Right.Mode, Is.EqualTo(DeskSimHandMode.Pinned));
        }

        [Test]
        public void A_cursor_outside_the_view_leaves_the_hand_where_it_is()
        {
            _session.Tick(Cursor(0.6f, 0.4f), View, Dt);
            Vector3 before = _session.Frame.Right.Pose.Position;

            DeskSimInput outside = Cursor(0.1f, 0.1f);
            outside.PointerInside = false;
            _session.Tick(outside, View, Dt);

            Assert.That(_session.Frame.Right.Pose.Position, Is.EqualTo(before));
        }

        [Test]
        public void Turning_the_hand_turns_it_in_place()
        {
            _session.Tick(Cursor(0.5f, 0.5f), View, Dt);
            DeskSimPose before = _session.Frame.Right.Pose;

            DeskSimInput turn = Cursor(0.7f, 0.5f);
            turn.RotateHand = true;
            turn.PointerDelta = new Vector2(100f, 0f);
            _session.Tick(turn, View, Dt);

            DeskSimPose after = _session.Frame.Right.Pose;
            Assert.That(after.Position, Is.EqualTo(before.Position));
            Assert.That(Quaternion.Angle(after.Rotation, before.Rotation),
                        Is.EqualTo(100f * _profile.RotateDegreesPerPixel).Within(0.01f));
        }

        [Test]
        public void A_turned_hand_keeps_its_turn_when_the_cursor_takes_it_again()
        {
            _session.Tick(Cursor(0.5f, 0.5f), View, Dt);

            DeskSimInput turn = Cursor(0.5f, 0.5f);
            turn.RotateHand = true;
            turn.PointerDelta = new Vector2(100f, 0f);
            _session.Tick(turn, View, Dt);
            Quaternion turned = _session.Frame.Right.Pose.Rotation;

            _session.Tick(Cursor(0.5f, 0.5f), View, Dt);

            Assert.That(Quaternion.Angle(_session.Frame.Right.Pose.Rotation, turned), Is.LessThan(0.01f));
        }

        [Test]
        public void Squaring_the_hand_up_points_it_back_along_its_ray()
        {
            _session.Tick(Cursor(0.7f, 0.5f), View, Dt);

            DeskSimInput turn = Cursor(0.7f, 0.5f);
            turn.RotateHand = true;
            turn.PointerDelta = new Vector2(150f, 60f);
            _session.Tick(turn, View, Dt);

            DeskSimInput reset = Cursor(0.7f, 0.5f);
            reset.ResetHandRotation = true;
            _session.Tick(reset, View, Dt);

            DeskSimFrame frame = _session.Frame;
            Vector3 ray = frame.Right.Pose.Position - frame.Head.Position;

            Assert.That(Vector3.Angle(frame.Right.Pose.Rotation * Vector3.forward, ray), Is.LessThan(0.01f));
        }

        // ── Two hands, one mouse ────────────────────────────────────────────────

        [Test]
        public void Switching_hands_leaves_the_first_one_where_it_was_put()
        {
            _session.Tick(Cursor(0.7f, 0.5f), View, Dt);
            Vector3 right = _session.Frame.Right.Pose.Position;

            DeskSimInput swap = Cursor(0.3f, 0.5f);
            swap.SwitchHand = true;
            _session.Tick(swap, View, Dt);

            DeskSimFrame frame = _session.Frame;
            Vector3 leftExpected = frame.Head.Position + new Vector3(-0.4f, 0f, 1f).normalized * _profile.ReachDefault;

            Assert.That(frame.Active, Is.EqualTo(DeskSimSide.Left));
            Assert.That(frame.Right.Pose.Position, Is.EqualTo(right), "the parked hand must not move");
            Assert.That(frame.Right.Mode, Is.EqualTo(DeskSimHandMode.Pinned));
            Assert.That(Vector3.Distance(frame.Left.Pose.Position, leftExpected), Is.LessThan(1e-4f),
                "a free hand goes straight to the cursor");
        }

        [Test]
        public void A_kept_grip_survives_switching_to_the_other_hand()
        {
            PlaceAndKeepGrip(0.7f, 0.5f);

            DeskSimInput swap = Cursor(0.3f, 0.5f);
            swap.SwitchHand = true;
            _session.Tick(swap, View, Dt);
            for (int i = 0; i < 10; i++) _session.Tick(Cursor(0.3f, 0.5f), View, Dt);

            Assert.IsTrue(_session.Frame.Right.GripLatched);
            Assert.That(_session.Frame.Right.Grip, Is.EqualTo(1f));
            Assert.That(_session.Frame.Left.Grip, Is.EqualTo(0f), "the latch belongs to the hand it was set on");
        }

        [Test]
        public void A_squeezing_hand_is_not_snatched_to_the_cursor_when_it_becomes_active()
        {
            // Right hand grips something at (0.7, 0.5) and is left there.
            PlaceAndKeepGrip(0.7f, 0.5f);
            Vector3 held = _session.Frame.Right.Pose.Position;
            Assert.That(Vector3.Distance(held, OnRay(0.7f, 0.5f, _profile.ReachDefault)), Is.LessThan(1e-4f),
                "the hand must actually be where the test says it was put");

            DeskSimInput toLeft = Cursor(0.2f, 0.5f);
            toLeft.SwitchHand = true;
            _session.Tick(toLeft, View, Dt);

            // Back to the right hand with the cursor far from it.
            DeskSimInput toRight = Cursor(0.2f, 0.5f);
            toRight.SwitchHand = true;
            _session.Tick(toRight, View, Dt);
            _session.Tick(Cursor(0.25f, 0.5f), View, Dt);

            Assert.That(_session.Frame.Active, Is.EqualTo(DeskSimSide.Right));
            Assert.That(_session.Frame.Right.Pose.Position, Is.EqualTo(held),
                "switching hands must never drag what a hand is holding");
            Assert.That(_session.Frame.Right.Mode, Is.EqualTo(DeskSimHandMode.Pinned));
        }

        [Test]
        public void A_hand_that_starts_squeezing_while_it_is_not_carried_stays_put()
        {
            // The cursor is outside the view, so nothing is carrying the hand; then it grips.
            DeskSimInput outside = Cursor(0.5f, 0.5f);
            outside.PointerInside = false;
            _session.Tick(outside, View, Dt);
            Vector3 resting = _session.Frame.Right.Pose.Position;

            DeskSimInput grip = Cursor(0.7f, 0.5f);
            grip.Grip = true;
            _session.Tick(grip, View, Dt);

            Assert.That(_session.Frame.Right.Pose.Position, Is.EqualTo(resting),
                "a hand that is already squeezing must be picked up, not teleported");
            Assert.That(_session.Frame.Right.Mode, Is.EqualTo(DeskSimHandMode.Pinned));
        }

        [Test]
        public void A_squeezing_hand_is_picked_up_when_the_cursor_is_brought_onto_it()
        {
            PlaceAndKeepGrip(0.7f, 0.5f);
            Vector3 held = _session.Frame.Right.Pose.Position;
            Assert.That(Vector3.Distance(held, OnRay(0.7f, 0.5f, _profile.ReachDefault)), Is.LessThan(1e-4f));

            DeskSimInput away = Cursor(0.2f, 0.5f);
            away.SwitchHand = true;
            _session.Tick(away, View, Dt);
            away.SwitchHand = true;
            _session.Tick(away, View, Dt);

            // Onto its marker: picked up without moving.
            _session.Tick(Cursor(0.7f, 0.5f), View, Dt);
            Assert.That(_session.Frame.Right.Mode, Is.EqualTo(DeskSimHandMode.Driven));
            Assert.That(Vector3.Distance(_session.Frame.Right.Pose.Position, held), Is.LessThan(1e-4f));

            // And from there it follows.
            _session.Tick(Cursor(0.75f, 0.5f), View, Dt);
            Assert.That(Vector3.Distance(_session.Frame.Right.Pose.Position, held), Is.GreaterThan(0.01f));
        }

        [Test]
        public void A_hand_is_picked_up_at_its_own_depth_and_rotation_after_the_wearer_has_moved()
        {
            PlaceAndKeepGrip(0.6f, 0.5f);
            DeskSimPose held = _session.Frame.Right.Pose;
            Assert.That(Vector3.Distance(held.Position, OnRay(0.6f, 0.5f, _profile.ReachDefault)), Is.LessThan(1e-4f));

            // Park it, step back and to the side, come back to it.
            DeskSimInput swap = Cursor(0.1f, 0.1f);
            swap.SwitchHand = true;
            _session.Tick(swap, View, Dt);

            DeskSimInput walk = Cursor(0.1f, 0.1f);
            walk.Move = new Vector2(-0.6f, -0.8f);
            for (int i = 0; i < 12; i++) _session.Tick(walk, View, Dt);

            swap.SwitchHand = true;
            _session.Tick(swap, View, Dt);

            DeskSimPose head = _session.Frame.Head;
            Assert.IsTrue(DeskSimMath.TryProject(head.InverseTransformPoint(held.Position), View, out Vector2 marker));

            _session.Tick(Cursor(marker.x, marker.y), View, Dt);
            DeskSimHand picked = _session.Frame.Right;

            Assert.That(picked.Mode, Is.EqualTo(DeskSimHandMode.Driven));
            Assert.That(Vector3.Distance(picked.Pose.Position, held.Position), Is.LessThan(1e-3f), "same place");
            Assert.That(Quaternion.Angle(picked.Pose.Rotation, held.Rotation), Is.LessThan(0.05f), "same rotation");
            Assert.That(picked.Reach, Is.EqualTo(Vector3.Distance(head.Position, held.Position)).Within(1e-3f),
                "its reach is now measured from where the wearer stands");
        }

        [Test]
        public void One_key_squeezes_both_triggers_whichever_hand_is_active()
        {
            DeskSimInput both = Cursor(0.5f, 0.5f);
            both.BothTriggers = true;
            for (int i = 0; i < 10; i++) _session.Tick(both, View, Dt);

            Assert.That(_session.Frame.Left.Trigger, Is.EqualTo(1f));
            Assert.That(_session.Frame.Right.Trigger, Is.EqualTo(1f));

            for (int i = 0; i < 10; i++) _session.Tick(Cursor(0.5f, 0.5f), View, Dt);
            Assert.That(_session.Frame.Left.Trigger, Is.EqualTo(0f));
            Assert.That(_session.Frame.Right.Trigger, Is.EqualTo(0f));
        }

        [Test]
        public void A_squeeze_closes_over_time_and_not_in_one_frame()
        {
            DeskSimInput grip = Cursor(0.5f, 0.5f);
            grip.Grip = true;

            _session.Tick(grip, View, Dt);
            float first = _session.Frame.Right.Grip;

            Assert.That(first, Is.GreaterThan(0f));
            Assert.That(first, Is.LessThan(1f), "one frame must not jump a trigger from open to closed");

            for (int i = 0; i < 10; i++) _session.Tick(grip, View, Dt);
            Assert.That(_session.Frame.Right.Grip, Is.EqualTo(1f));
        }

        [Test]
        public void Buttons_and_the_thumbstick_belong_to_the_active_hand_only()
        {
            DeskSimInput press = Cursor(0.5f, 0.5f);
            press.Primary = true;
            press.Menu = true;
            press.Stick = new Vector2(0f, 1f);
            _session.Tick(press, View, Dt);

            DeskSimFrame frame = _session.Frame;
            Assert.IsTrue(frame.Right.Primary);
            Assert.IsTrue(frame.Right.Menu);
            Assert.That(frame.Right.Stick, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.IsFalse(frame.Left.Primary);
            Assert.IsFalse(frame.Left.Menu);
            Assert.That(frame.Left.Stick, Is.EqualTo(Vector2.zero));
        }

        // ── Parked hands ────────────────────────────────────────────────────────

        [Test]
        public void A_resting_hand_rides_along_with_the_wearer()
        {
            _session.Tick(Cursor(0.5f, 0.5f), View, Dt);
            Vector3 offset = _session.Frame.Left.Pose.Position - _session.Frame.Head.Position;

            DeskSimInput walk = Cursor(0.5f, 0.5f);
            walk.Move = new Vector2(0f, 1f);
            for (int i = 0; i < 100; i++) _session.Tick(walk, View, Dt);

            DeskSimFrame frame = _session.Frame;
            Assert.That(frame.Left.Mode, Is.EqualTo(DeskSimHandMode.Following));
            Assert.That(Vector3.Distance(frame.Left.Pose.Position - frame.Head.Position, offset), Is.LessThan(1e-4f));
        }

        [Test]
        public void A_free_hand_left_far_behind_comes_back()
        {
            ParkLeftHandAt(0.4f, 0.5f, latchGrip: false);
            Assert.That(_session.Frame.Left.Mode, Is.EqualTo(DeskSimHandMode.Pinned));

            WalkForward(_profile.LeashMetres + 1f);

            DeskSimFrame frame = _session.Frame;
            Assert.That(frame.Left.Mode, Is.EqualTo(DeskSimHandMode.Following));
            Assert.That(Vector3.Distance(frame.Left.Pose.Position, frame.Head.Position), Is.LessThan(_profile.LeashMetres));
        }

        [Test]
        public void A_holding_hand_left_far_behind_stays_where_it_is()
        {
            ParkLeftHandAt(0.4f, 0.5f, latchGrip: true);
            Vector3 held = _session.Frame.Left.Pose.Position;

            WalkForward(_profile.LeashMetres + 1f);

            Assert.That(_session.Frame.Left.Pose.Position, Is.EqualTo(held),
                "letting go is the user's decision, never the leash's");
            Assert.That(_session.Frame.Left.Mode, Is.EqualTo(DeskSimHandMode.Pinned));
        }

        [Test]
        public void Recalling_lets_go_of_everything_and_brings_both_hands_back()
        {
            ParkLeftHandAt(0.4f, 0.5f, latchGrip: true);

            DeskSimInput recall = Cursor(0.5f, 0.5f);
            recall.PointerInside = false;
            recall.RecallHands = true;
            _session.Tick(recall, View, Dt);
            for (int i = 0; i < 10; i++)
            {
                recall.RecallHands = false;
                _session.Tick(recall, View, Dt);
            }

            DeskSimFrame frame = _session.Frame;
            Assert.IsFalse(frame.Left.GripLatched);
            Assert.That(frame.Left.Grip, Is.EqualTo(0f));
            Assert.That(frame.Left.Mode, Is.EqualTo(DeskSimHandMode.Following));
            Assert.That(Vector3.Distance(frame.Left.Pose.Position, frame.Head.Position), Is.LessThan(0.6f));
            Assert.That(Vector3.Distance(frame.Right.Pose.Position, frame.Head.Position), Is.LessThan(0.6f));
        }

        [Test]
        public void Reset_puts_everything_back_to_the_start()
        {
            ParkLeftHandAt(0.4f, 0.5f, latchGrip: true);
            WalkForward(2f);

            _session.Reset();

            DeskSimFrame frame = _session.Frame;
            Assert.That(frame.Head.Position, Is.EqualTo(new Vector3(0f, _profile.EyeHeight, 0f)));
            Assert.That(frame.Active, Is.EqualTo(DeskSimSide.Right));
            Assert.IsFalse(frame.Left.GripLatched);
        }

        // ── Helpers ─────────────────────────────────────────────────────────────

        private static DeskSimInput Cursor(float u, float v)
        {
            return new DeskSimInput
            {
                ScreenSize = new Vector2(Screen, Screen),
                PointerPixels = new Vector2(u * Screen, v * Screen),
                PointerInside = true,
                SurfaceDistance = -1f,
            };
        }

        /// <summary>
        /// Put the active hand under the cursor, THEN keep its grip. In that order, as a person
        /// does it: a hand that is already squeezing is not carried to the cursor, so latching
        /// on the very first frame would leave it at its rest place.
        /// </summary>
        private void PlaceAndKeepGrip(float u, float v)
        {
            _session.Tick(Cursor(u, v), View, Dt);

            DeskSimInput latch = Cursor(u, v);
            latch.LatchGrip = true;
            _session.Tick(latch, View, Dt);
        }

        /// <summary>Where a hand on the ray through (u, v) sits, for the head as it is now.</summary>
        private Vector3 OnRay(float u, float v, float reach)
        {
            DeskSimPose head = _session.Frame.Head;
            return head.TransformPoint(DeskSimMath.ViewportRay(new Vector2(u, v), View) * reach);
        }

        /// <summary>Make the left hand active, put it somewhere, and switch back to the right.</summary>
        private void ParkLeftHandAt(float u, float v, bool latchGrip)
        {
            DeskSimInput toLeft = Cursor(u, v);
            toLeft.SwitchHand = true;
            _session.Tick(toLeft, View, Dt);

            DeskSimInput place = Cursor(u, v);
            place.LatchGrip = latchGrip;
            _session.Tick(place, View, Dt);

            DeskSimInput toRight = Cursor(0.9f, 0.9f);
            toRight.SwitchHand = true;
            _session.Tick(toRight, View, Dt);
        }

        private void WalkForward(float metres)
        {
            DeskSimInput walk = Cursor(0.9f, 0.9f);
            walk.Move = new Vector2(0f, 1f);

            int frames = Mathf.CeilToInt(metres / (_profile.MoveSpeed * Dt));
            for (int i = 0; i < frames; i++) _session.Tick(walk, View, Dt);
        }
    }
}
