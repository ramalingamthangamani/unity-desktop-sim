using UnityEngine;

namespace DeskSimKit
{
    /// <summary>
    /// The geometry of "the hand is under the cursor", as pure functions.
    ///
    /// Kept apart from the session and free of every scene object so it can be proved without
    /// a camera: a point on the view is a direction out of the eye, and a point in front of the
    /// eye is a point on the view. Everything is in the HEAD's frame — +Z out of the face.
    /// </summary>
    public static class DeskSimMath
    {
        /// <summary>Nearer than this to the eye plane, a point has no place on the view.</summary>
        public const float NearPlane = 0.02f;

        /// <summary>
        /// The direction out of the eye through a point on the view. <paramref name="viewport"/>
        /// is 0..1 across and up, origin bottom-left. Unit length.
        /// </summary>
        public static Vector3 ViewportRay(Vector2 viewport, DeskSimView view)
        {
            float tan = Mathf.Tan(0.5f * view.FovY * Mathf.Deg2Rad);

            return new Vector3((2f * viewport.x - 1f) * tan * view.Aspect,
                               (2f * viewport.y - 1f) * tan,
                               1f).normalized;
        }

        /// <summary>
        /// Where a point given in the head's frame lands on the view. False when it is behind
        /// the eye, where it has no place on the view at all.
        /// </summary>
        public static bool TryProject(Vector3 headLocal, DeskSimView view, out Vector2 viewport)
        {
            viewport = new Vector2(0.5f, 0.5f);
            if (headLocal.z < NearPlane) return false;

            float tan = Mathf.Tan(0.5f * view.FovY * Mathf.Deg2Rad);
            if (tan <= 0f || view.Aspect <= 0f) return false;

            viewport = new Vector2(0.5f + 0.5f * (headLocal.x / headLocal.z) / (tan * view.Aspect),
                                   0.5f + 0.5f * (headLocal.y / headLocal.z) / tan);
            return true;
        }

        /// <summary>Head rotation from a heading and an elevation. Positive pitch looks DOWN.</summary>
        public static Quaternion HeadRotation(float yawDegrees, float pitchDegrees)
            => Quaternion.Euler(pitchDegrees, yawDegrees, 0f);

        /// <summary>
        /// A hand squared up along a direction: its forward on the ray, its up as near the
        /// head's up as the ray allows. Straight up or down has no such answer, so the head's
        /// forward stands in for "up" there rather than letting the hand spin.
        /// </summary>
        public static Quaternion AimRotation(Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-8f) return Quaternion.identity;

            Vector3 up = Mathf.Abs(Vector3.Dot(direction.normalized, Vector3.up)) > 0.999f
                ? Vector3.forward
                : Vector3.up;

            return Quaternion.LookRotation(direction, up);
        }

        /// <summary>
        /// Move a 0..1 control toward its target so the whole travel takes
        /// <paramref name="seconds"/>. A trigger that jumps from 0 to 1 in one frame skips every
        /// threshold in between, which is not what a finger does.
        /// </summary>
        public static float Approach(float value, float target, float deltaTime, float seconds)
        {
            if (seconds <= 0f) return target;
            return Mathf.MoveTowards(value, target, deltaTime / seconds);
        }

        /// <summary>A heading folded into -180..180.</summary>
        public static float WrapDegrees(float degrees) => Mathf.Repeat(degrees + 180f, 360f) - 180f;
    }
}
