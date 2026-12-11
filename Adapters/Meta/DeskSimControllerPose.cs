using Oculus.Interaction.Input;
using UnityEngine;

namespace DeskSimKit.Adapters.Meta
{
    /// <summary>
    /// Puts the simulated controller's POSE into the Interaction SDK's controller data, which
    /// is the one thing the input bridge cannot reach.
    ///
    /// The SDK's own source builds its data from <c>OVRInput</c>: connection and buttons come
    /// through the bridge untouched, but the pose is read from the device layer, which with no
    /// headset answers zero. Left alone, every interactor would sit at the tracking origin
    /// while the hand anchors moved. This is a data modifier in the SDK's own sense — the same
    /// mechanism its hand filter uses — spliced in behind that source at runtime and taken out
    /// again on stand-down. It is created by <see cref="IsdkPoseSplice"/>, never authored.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class DeskSimControllerPose : DataModifier<ControllerDataAsset>
    {
        /// <summary>Controller pose in tracking space, set every frame by the rig adapter.</summary>
        public Pose Root = Pose.identity;

        protected override void Apply(ControllerDataAsset data)
        {
            // The pointer is authored against the controller model, so it is carried across
            // as an offset from the root rather than recomputed: whichever controller the SDK
            // decided this is, its own pointer geometry survives.
            Pose pointerLocal = Pose.identity;
            if (data.IsConnected)
            {
                Quaternion inverse = Quaternion.Inverse(data.RootPose.rotation);
                pointerLocal = new Pose(inverse * (data.PointerPose.position - data.RootPose.position),
                                        inverse * data.PointerPose.rotation);
            }

            data.IsDataValid = true;
            data.IsConnected = true;
            data.IsTracked = true;

            data.RootPose = Root;
            data.RootPoseOrigin = PoseOrigin.RawTrackedPose;

            data.PointerPose = new Pose(Root.position + Root.rotation * pointerLocal.position,
                                        Root.rotation * pointerLocal.rotation);
            data.PointerPoseOrigin = PoseOrigin.RawTrackedPose;
        }
    }
}
