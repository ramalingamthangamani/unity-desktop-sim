using UnityEngine;

namespace DeskSimKit
{
    /// <summary>
    /// Where the desk's keys and mouse come from.
    ///
    /// The kit names no input framework. An adapter assembly implements this over whichever one
    /// the project uses and registers it with <see cref="DeskSim.RegisterInput"/>; the bindings
    /// it is handed are engine <c>KeyCode</c>s, so the profile is the same asset under any of
    /// them.
    /// </summary>
    public interface IDeskSimInputSource
    {
        /// <summary>Name for the start-up line, e.g. "Unity Input System".</summary>
        string Name { get; }

        /// <summary>
        /// Fill <paramref name="input"/> for this frame. Called once per frame, before anything
        /// else in the kit runs, whether or not the kit is engaged — the engage key itself
        /// arrives through here.
        /// </summary>
        void Read(DeskSimBindings bindings, ref DeskSimInput input);
    }

    /// <summary>
    /// A camera rig the kit can drive in place of a headset.
    ///
    /// One implementation per XR stack, living in an adapter assembly and registered with
    /// <see cref="DeskSim.RegisterRig"/>. It is the ONLY thing that knows what a head anchor, a
    /// controller state or an interactor is; the kit hands it one head and two hands a frame.
    ///
    /// ⚠ An adapter must present the simulated state the way a real device would — through
    /// the same anchors and the same input calls the project already reads — and must author
    /// nothing into the rig. Whatever it changes at <see cref="Engage"/> it puts back at
    /// <see cref="StandDown"/>, so a session that ends leaves no trace of it.
    /// </summary>
    public interface IDeskSimRig
    {
        /// <summary>Name for the start-up line, e.g. "Meta XR (OVRCameraRig)".</summary>
        string Name { get; }

        /// <summary>
        /// A rig this adapter can drive exists right now. Asked every frame; the adapter
        /// re-finds the rig itself when a scene change replaces it.
        /// </summary>
        bool IsReady { get; }

        /// <summary>
        /// A real headset is, or is about to be, driving the rig. The kit never engages while
        /// this is true and stands down the moment it becomes true.
        /// </summary>
        bool HeadsetActive { get; }

        /// <summary>The camera that draws the desk view. Its field of view places the hand
        /// under the cursor. May be null; the kit then assumes a default view.</summary>
        Camera ViewCamera { get; }

        /// <summary>The transform every pose in a <see cref="DeskSimFrame"/> is local to.</summary>
        Transform TrackingSpace { get; }

        /// <summary>Take the rig over. Returns one line saying what was connected, for the log.</summary>
        string Engage();

        /// <summary>
        /// Present this frame. Called once per frame while engaged, early, before the rig's own
        /// readers run. <paramref name="frameId"/> is the frame count, so an adapter can tell a
        /// second call in one frame from the first.
        /// </summary>
        void Apply(in DeskSimFrame frame, int frameId);

        /// <summary>Hand the rig back exactly as it was found.</summary>
        void StandDown();

        /// <summary>One line on what the rig is doing with the simulated hands right now —
        /// which interactors came alive, what is connected. Measured, never predicted.</summary>
        string Report();
    }
}
