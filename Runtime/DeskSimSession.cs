using UnityEngine;

namespace DeskSimKit
{
    /// <summary>
    /// The rules of the desk simulator, with no scene, no device and no clock of its own: feed
    /// it one <see cref="DeskSimInput"/> per frame and read back one <see cref="DeskSimFrame"/>.
    ///
    /// <b>THE MODEL.</b> A head that walks and turns inside the rig's tracking space, exactly
    /// where a headset would report it, and two hands. One hand is ACTIVE and sits under the
    /// cursor, on the ray out of the eye, at a distance the wheel sets. The other is wherever
    /// it was left.
    ///
    /// <b>⚠ A HAND THAT IS NOT BEING DRIVEN STAYS WHERE IT IS IN THE ROOM.</b> One mouse has to
    /// stand in for two hands, and nearly everything worth testing in VR is two-handed: steady
    /// with one, act with the other. So a hand you switch away from is PINNED, squeeze and all,
    /// and stays pinned while the head looks round — which is also what a real hand does.
    ///
    /// <b>⚠ A SQUEEZING HAND IS NEVER SNATCHED TO THE CURSOR.</b> Switching back to a hand that
    /// is holding something would otherwise drag that thing across the room to wherever the
    /// cursor happens to be. A squeezing hand waits until the cursor is brought onto it, and is
    /// then picked up at its own depth and its own rotation. A free hand has nothing to yank,
    /// so it simply goes to the cursor.
    ///
    /// A free hand left far behind comes back to its rest place and rides along with the
    /// wearer (<see cref="DeskSimHandMode.Following"/>), so walking across a room does not
    /// leave a hand at the door.
    /// </summary>
    public sealed class DeskSimSession
    {
        private sealed class HandModel
        {
            public DeskSimPose Pose = DeskSimPose.Identity;
            public DeskSimHandMode Mode = DeskSimHandMode.Following;

            /// <summary>The cursor is carrying it. Only ever true for the active hand.</summary>
            public bool Attached;

            public float Reach;

            /// <summary>Rotation on top of the aim, in the hand's own frame.</summary>
            public Quaternion Turn = Quaternion.identity;

            public bool TriggerLatched, GripLatched;
            public bool TriggerHeld, GripHeld;
            public float Trigger, Grip;

            public bool Primary, Secondary, Menu, StickClick;
            public Vector2 Stick;

            public bool Holding => TriggerLatched || GripLatched || TriggerHeld || GripHeld;
        }

        private readonly DeskSimProfile _profile;
        private readonly HandModel _left = new HandModel();
        private readonly HandModel _right = new HandModel();

        private Vector3 _headPosition;
        private float _yaw, _pitch;
        private DeskSimSide _active;

        public DeskSimSession(DeskSimProfile profile)
        {
            _profile = profile;
            Reset();
        }

        /// <summary>What a rig adapter should present. Rebuilt by every <see cref="Tick"/>.</summary>
        public DeskSimFrame Frame { get; private set; }

        public DeskSimSide ActiveSide => _active;

        /// <summary>Head pose in tracking space.</summary>
        public DeskSimPose Head
            => new DeskSimPose(_headPosition, DeskSimMath.HeadRotation(_yaw, _pitch));

        /// <summary>
        /// Stand the wearer back at the tracking origin, looking forward, with both hands free
        /// and at rest and the right one active.
        /// </summary>
        public void Reset()
        {
            _headPosition = new Vector3(0f, _profile.EyeHeight, 0f);
            _yaw = 0f;
            _pitch = 0f;
            _active = DeskSimSide.Right;

            ResetHand(_left, DeskSimSide.Left);
            ResetHand(_right, DeskSimSide.Right);

            _right.Mode = DeskSimHandMode.Driven;
            Frame = Build();
        }

        /// <summary>
        /// Put the head somewhere outright, in tracking space — for a host that wants the desk
        /// view to start where the rig already is rather than at the origin.
        /// </summary>
        public void PlaceHead(Vector3 position, float yawDegrees)
        {
            _headPosition = position;
            _yaw = DeskSimMath.WrapDegrees(yawDegrees);
            _pitch = 0f;

            if (_left.Mode == DeskSimHandMode.Following) _left.Pose = RestPose(DeskSimSide.Left);
            if (_right.Mode == DeskSimHandMode.Following) _right.Pose = RestPose(DeskSimSide.Right);
            Frame = Build();
        }

        /// <summary>Advance one frame.</summary>
        public void Tick(in DeskSimInput input, in DeskSimView view, float deltaTime)
        {
            deltaTime = Mathf.Max(0f, deltaTime);

            if (input.RecallHands) Recall();
            if (input.SwitchHand) Switch();

            TickHead(input, deltaTime);
            DeskSimPose head = Head;

            TickHand(_left, DeskSimSide.Left, input, view, head, deltaTime);
            TickHand(_right, DeskSimSide.Right, input, view, head, deltaTime);

            Frame = Build();
        }

        // ── Head ────────────────────────────────────────────────────────────────

        private void TickHead(in DeskSimInput input, float deltaTime)
        {
            if (input.LookDrag)
            {
                _yaw = DeskSimMath.WrapDegrees(_yaw + input.PointerDelta.x * _profile.LookDegreesPerPixel);

                // Mouse up is positive Y and should look UP, which is negative pitch.
                _pitch = Mathf.Clamp(_pitch - input.PointerDelta.y * _profile.LookDegreesPerPixel,
                                     -_profile.PitchLimit, _profile.PitchLimit);
            }

            // Walking follows the heading only. Looking at the floor must not walk into it.
            Vector3 walk = new Vector3(input.Move.x, 0f, input.Move.y);
            if (walk.sqrMagnitude > 1f) walk.Normalize();

            Vector3 step = Quaternion.Euler(0f, _yaw, 0f) * walk + Vector3.up * Mathf.Clamp(input.Rise, -1f, 1f);
            _headPosition += step * (_profile.MoveSpeed * deltaTime);
        }

        // ── Hands ───────────────────────────────────────────────────────────────

        private void TickHand(HandModel hand, DeskSimSide side, in DeskSimInput input,
                              in DeskSimView view, in DeskSimPose head, float deltaTime)
        {
            bool active = side == _active;

            // Squeeze first: whether the hand is HOLDING decides how it may be moved below.
            hand.TriggerHeld = (active && input.Trigger) || input.BothTriggers;
            hand.GripHeld = (active && input.Grip) || input.BothGrips;

            if (active)
            {
                if (input.LatchTrigger) hand.TriggerLatched = !hand.TriggerLatched;
                if (input.LatchGrip) hand.GripLatched = !hand.GripLatched;
            }

            hand.Trigger = DeskSimMath.Approach(hand.Trigger,
                hand.TriggerHeld || hand.TriggerLatched ? 1f : 0f, deltaTime, _profile.SqueezeSeconds);
            hand.Grip = DeskSimMath.Approach(hand.Grip,
                hand.GripHeld || hand.GripLatched ? 1f : 0f, deltaTime, _profile.SqueezeSeconds);

            hand.Primary = active && input.Primary;
            hand.Secondary = active && input.Secondary;
            hand.Menu = active && input.Menu;
            hand.StickClick = active && input.StickClick;
            hand.Stick = active ? Vector2.ClampMagnitude(input.Stick, 1f) : Vector2.zero;

            if (!active)
            {
                TickParked(hand, side, head);
                return;
            }

            TickActive(hand, input, view, head);
        }

        private void TickParked(HandModel hand, DeskSimSide side, in DeskSimPose head)
        {
            hand.Attached = false;

            // A free hand does not stay behind when its owner walks off. A holding one does:
            // it is holding something, and letting go is the user's decision, never the leash's.
            if (hand.Mode == DeskSimHandMode.Pinned && !hand.Holding &&
                Vector3.Distance(hand.Pose.Position, head.Position) > _profile.LeashMetres)
            {
                hand.Mode = DeskSimHandMode.Following;
            }

            if (hand.Mode == DeskSimHandMode.Following) hand.Pose = RestPose(side);
        }

        private void TickActive(HandModel hand, in DeskSimInput input, in DeskSimView view,
                                in DeskSimPose head)
        {
            hand.Mode = DeskSimHandMode.Driven;

            if (input.RotateHand)
            {
                // Turned in the hand's own frame, so "mouse right" always swings the hand to
                // ITS right whichever way it already points. Applied to the pose as well as
                // the stored turn, so the hand turns where it is rather than on re-attach.
                float k = _profile.RotateDegreesPerPixel;
                Quaternion delta = Quaternion.Euler(-input.PointerDelta.y * k,
                                                    input.PointerDelta.x * k,
                                                    -input.Scroll * _profile.RollDegreesPerNotch);
                hand.Turn *= delta;
                hand.Pose.Rotation *= delta;
            }
            else if (!Mathf.Approximately(input.Scroll, 0f))
            {
                hand.Reach = ClampReach(hand.Reach + input.Scroll * _profile.ReachMetresPerNotch);
            }

            if (input.ReachToSurface && input.SurfaceDistance > 0f)
                hand.Reach = ClampReach(input.SurfaceDistance - _profile.PalmStandOff);

            if (input.ResetHandRotation)
            {
                hand.Turn = Quaternion.identity;

                Vector3 toHand = head.InverseTransformPoint(hand.Pose.Position);
                hand.Pose.Rotation = head.Rotation * DeskSimMath.AimRotation(toHand);
            }

            bool cursorDrives = input.PointerInside && !input.LookDrag && !input.RotateHand;
            if (!cursorDrives)
            {
                // Not driven: it stays where it is in the room. It has to be picked up again.
                hand.Attached = false;
                return;
            }

            Vector2 cursor = new Vector2(input.PointerPixels.x / Mathf.Max(1f, input.ScreenSize.x),
                                         input.PointerPixels.y / Mathf.Max(1f, input.ScreenSize.y));
            Vector3 ray = DeskSimMath.ViewportRay(cursor, view);

            if (!hand.Attached) TryAttach(hand, input, view, head, cursor, ray);
            if (!hand.Attached) return;

            hand.Pose = new DeskSimPose(head.TransformPoint(ray * hand.Reach),
                                        head.Rotation * DeskSimMath.AimRotation(ray) * hand.Turn);
        }

        private void TryAttach(HandModel hand, in DeskSimInput input, in DeskSimView view,
                               in DeskSimPose head, Vector2 cursor, Vector3 ray)
        {
            if (!hand.Holding)
            {
                // Nothing in it to yank: it goes to the cursor.
                hand.Attached = true;
                return;
            }

            Vector3 local = head.InverseTransformPoint(hand.Pose.Position);
            if (!DeskSimMath.TryProject(local, view, out Vector2 onView)) return;

            Vector2 pixels = Vector2.Scale(onView - cursor, input.ScreenSize);
            if (pixels.magnitude > _profile.PickupRadiusPixels) return;

            // Picked up as it is: same depth, same rotation in the room. Only the few pixels
            // between cursor and hand are closed, which is the tolerance being asked for.
            hand.Attached = true;
            hand.Reach = ClampReach(local.magnitude);
            hand.Turn = Quaternion.Inverse(head.Rotation * DeskSimMath.AimRotation(ray)) * hand.Pose.Rotation;
        }

        private void Switch()
        {
            HandModel old = Model(_active);
            old.Mode = DeskSimHandMode.Pinned;
            old.Attached = false;

            _active = _active == DeskSimSide.Left ? DeskSimSide.Right : DeskSimSide.Left;

            HandModel now = Model(_active);
            now.Mode = DeskSimHandMode.Driven;
            now.Attached = false;
        }

        /// <summary>Open both hands and bring them back to the wearer.</summary>
        private void Recall()
        {
            ResetHand(_left, DeskSimSide.Left);
            ResetHand(_right, DeskSimSide.Right);
            Model(_active).Mode = DeskSimHandMode.Driven;
        }

        private void ResetHand(HandModel hand, DeskSimSide side)
        {
            hand.Mode = DeskSimHandMode.Following;
            hand.Attached = false;
            hand.Reach = ClampReach(_profile.ReachDefault);
            hand.Turn = Quaternion.identity;
            hand.TriggerLatched = hand.GripLatched = false;
            hand.Pose = RestPose(side);
        }

        /// <summary>
        /// The rest place beside the wearer. Framed on the HEADING alone, never the pitch, or
        /// looking down at the patient would swing both resting hands into their chest.
        /// </summary>
        private DeskSimPose RestPose(DeskSimSide side)
        {
            Quaternion heading = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 offset = _profile.RestOffset;
            if (side == DeskSimSide.Left) offset.x = -offset.x;

            return new DeskSimPose(_headPosition + heading * offset, heading);
        }

        private float ClampReach(float reach)
            => Mathf.Clamp(reach, _profile.ReachMin, _profile.ReachMax);

        private HandModel Model(DeskSimSide side) => side == DeskSimSide.Left ? _left : _right;

        private DeskSimFrame Build()
        {
            return new DeskSimFrame
            {
                Head = Head,
                Left = Snapshot(_left, DeskSimSide.Left),
                Right = Snapshot(_right, DeskSimSide.Right),
                Active = _active,
            };
        }

        private DeskSimHand Snapshot(HandModel hand, DeskSimSide side)
        {
            // An active hand waiting to be picked up is, for anyone looking, pinned.
            DeskSimHandMode mode = hand.Mode;
            if (side == _active) mode = hand.Attached ? DeskSimHandMode.Driven : DeskSimHandMode.Pinned;

            return new DeskSimHand
            {
                Pose = hand.Pose,
                Trigger = hand.Trigger,
                Grip = hand.Grip,
                Primary = hand.Primary,
                Secondary = hand.Secondary,
                Menu = hand.Menu,
                StickClick = hand.StickClick,
                Stick = hand.Stick,
                Mode = mode,
                TriggerLatched = hand.TriggerLatched,
                GripLatched = hand.GripLatched,
                Reach = hand.Reach,
            };
        }
    }
}
