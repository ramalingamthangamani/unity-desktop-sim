using System;
using UnityEngine;

namespace DeskSimKit
{
    /// <summary>Which hand. The value doubles as an array index.</summary>
    public enum DeskSimSide
    {
        Left = 0,
        Right = 1,
    }

    /// <summary>When the kit may take the rig over.</summary>
    public enum DeskSimActivation
    {
        /// <summary>Engage by itself whenever no headset is driving the rig.</summary>
        Automatic = 0,

        /// <summary>Stay off until the engage key is pressed.</summary>
        Manual = 1,

        /// <summary>Never start. Nothing is created at all.</summary>
        Off = 2,
    }

    /// <summary>What is deciding where a simulated hand is.</summary>
    public enum DeskSimHandMode
    {
        /// <summary>Rides at its rest place beside the wearer, coming along as they walk.</summary>
        Following = 0,

        /// <summary>Stays where it was left in the room.</summary>
        Pinned = 1,

        /// <summary>Under the cursor.</summary>
        Driven = 2,
    }

    /// <summary>
    /// A position and a rotation, in whatever space the holder says — for everything this kit
    /// publishes, the rig's TRACKING space, which is the space a real headset reports in.
    ///
    /// The engine's own <c>Pose</c> would do, but its maths lives in an extension class in a
    /// different module on some Unity versions; six lines here keep the runtime free of that.
    /// </summary>
    [Serializable]
    public struct DeskSimPose
    {
        public Vector3 Position;
        public Quaternion Rotation;

        public DeskSimPose(Vector3 position, Quaternion rotation)
        {
            Position = position;
            Rotation = rotation;
        }

        public static DeskSimPose Identity => new DeskSimPose(Vector3.zero, Quaternion.identity);

        /// <summary>A point given in this pose's frame, in the frame this pose is given in.</summary>
        public Vector3 TransformPoint(Vector3 local) => Position + Rotation * local;

        /// <summary>The reverse of <see cref="TransformPoint"/>.</summary>
        public Vector3 InverseTransformPoint(Vector3 point)
            => Quaternion.Inverse(Rotation) * (point - Position);
    }

    /// <summary>One simulated controller, as a rig adapter should present it this frame.</summary>
    public struct DeskSimHand
    {
        /// <summary>Controller pose in tracking space.</summary>
        public DeskSimPose Pose;

        /// <summary>Index trigger, 0..1. Ramped, never stepped — see the profile's squeeze time.</summary>
        public float Trigger;

        /// <summary>Hand (grip) trigger, 0..1.</summary>
        public float Grip;

        /// <summary>A on the right controller, X on the left.</summary>
        public bool Primary;

        /// <summary>B on the right controller, Y on the left.</summary>
        public bool Secondary;

        /// <summary>The menu / Start button.</summary>
        public bool Menu;

        public bool StickClick;
        public Vector2 Stick;

        /// <summary>What is placing the hand. Presentation only; an adapter may ignore it.</summary>
        public DeskSimHandMode Mode;

        public bool TriggerLatched;
        public bool GripLatched;

        /// <summary>Distance from the eye, in metres, at which the cursor carries this hand.</summary>
        public float Reach;
    }

    /// <summary>Everything a rig adapter needs for one frame: one head, two hands.</summary>
    public struct DeskSimFrame
    {
        /// <summary>Head pose in tracking space.</summary>
        public DeskSimPose Head;

        public DeskSimHand Left;
        public DeskSimHand Right;

        /// <summary>The hand the cursor is driving.</summary>
        public DeskSimSide Active;

        public DeskSimHand Hand(DeskSimSide side) => side == DeskSimSide.Left ? Left : Right;
    }

    /// <summary>
    /// The two numbers that turn a point on the screen into a direction out of the eye. Read off
    /// the camera that draws the view, so the hand sits under the cursor that is actually drawn.
    /// </summary>
    public struct DeskSimView
    {
        /// <summary>Vertical field of view in degrees.</summary>
        public float FovY;

        /// <summary>Width over height.</summary>
        public float Aspect;

        public DeskSimView(float fovY, float aspect)
        {
            FovY = fovY;
            Aspect = aspect;
        }

        public static DeskSimView Default => new DeskSimView(60f, 16f / 9f);
    }

    /// <summary>
    /// One frame of what the person at the desk did, already translated out of keys and buttons.
    ///
    /// This is the whole seam between the kit and an input framework: an input source fills it
    /// from the profile's bindings, and <see cref="DeskSimSession"/> never learns what a key is.
    /// "Held" fields are true for as long as the control is down; "pressed" fields are true on
    /// the one frame it went down.
    /// </summary>
    public struct DeskSimInput
    {
        /// <summary>Cursor position in pixels, origin bottom-left.</summary>
        public Vector2 PointerPixels;

        /// <summary>Cursor movement this frame in pixels. Up is positive Y.</summary>
        public Vector2 PointerDelta;

        /// <summary>Size of the view the cursor is measured in, in pixels.</summary>
        public Vector2 ScreenSize;

        /// <summary>The cursor is over the view and the application has focus.</summary>
        public bool PointerInside;

        /// <summary>Wheel movement in notches. Positive is away from the user.</summary>
        public float Scroll;

        /// <summary>Walking: X is strafe right, Y is forward. Each -1..1.</summary>
        public Vector2 Move;

        /// <summary>Head up (+1) or down (-1).</summary>
        public float Rise;

        /// <summary>Held: cursor movement turns the head instead of moving the hand.</summary>
        public bool LookDrag;

        /// <summary>Held: cursor movement turns the active hand where it is.</summary>
        public bool RotateHand;

        /// <summary>Pressed: square the active hand back up with its aim.</summary>
        public bool ResetHandRotation;

        /// <summary>Pressed: the other hand becomes the active one.</summary>
        public bool SwitchHand;

        /// <summary>Held: the active hand's index trigger.</summary>
        public bool Trigger;

        /// <summary>Held: the active hand's grip.</summary>
        public bool Grip;

        /// <summary>Pressed: toggle the active hand's index trigger staying squeezed.</summary>
        public bool LatchTrigger;

        /// <summary>Pressed: toggle the active hand's grip staying squeezed.</summary>
        public bool LatchGrip;

        /// <summary>Held: both index triggers, whichever hand is active.</summary>
        public bool BothTriggers;

        /// <summary>Held: both grips, whichever hand is active.</summary>
        public bool BothGrips;

        public bool Primary;
        public bool Secondary;
        public bool Menu;
        public bool StickClick;
        public Vector2 Stick;

        /// <summary>Pressed: send the active hand to whatever surface is under the cursor.</summary>
        public bool ReachToSurface;

        /// <summary>
        /// Distance in metres from the eye to the surface under the cursor, or a negative number
        /// when there is none. Filled by the host on the frame <see cref="ReachToSurface"/> is
        /// pressed — the session is pure and cannot ask the physics scene itself.
        /// </summary>
        public float SurfaceDistance;

        /// <summary>Pressed: let go of everything and bring both hands back.</summary>
        public bool RecallHands;

        public bool ToggleHelp;
        public bool ToggleEngaged;
    }
}
