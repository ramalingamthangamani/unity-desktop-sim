using Oculus.Interaction.Input;
using UnityEngine;

namespace DeskSimKit.Adapters.Meta
{
    /// <summary>
    /// The head's twin of <see cref="DeskSimControllerPose"/>: tells the Interaction SDK the
    /// headset is tracked and where it is. With no headset its own source reports an untracked
    /// head at the origin, and everything gated on the head — gaze, hand-facing checks,
    /// distance grabs measured from the eye — reads that as "nobody is wearing this".
    /// </summary>
    [AddComponentMenu("")]
    public sealed class DeskSimHmdPose : DataModifier<HmdDataAsset>
    {
        /// <summary>Head pose in tracking space, set every frame by the rig adapter.</summary>
        public Pose Root = Pose.identity;

        protected override void Apply(HmdDataAsset data)
        {
            data.Root = Root;
            data.IsTracked = true;
            data.FrameId = Time.frameCount;
        }
    }
}
