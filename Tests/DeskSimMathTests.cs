using NUnit.Framework;
using UnityEngine;

namespace DeskSimKit.Tests
{
    /// <summary>
    /// The cursor-to-hand geometry, proved without a camera. If these hold, a hand drawn under
    /// the cursor is under the cursor; if they drift, it is somewhere near it, which is the
    /// kind of error nobody reports and everybody works around.
    /// </summary>
    public class DeskSimMathTests
    {
        private static readonly DeskSimView Square90 = new DeskSimView(90f, 1f);
        private static readonly DeskSimView Wide60 = new DeskSimView(60f, 16f / 9f);

        [Test]
        public void The_middle_of_the_view_is_straight_ahead()
        {
            Vector3 ray = DeskSimMath.ViewportRay(new Vector2(0.5f, 0.5f), Wide60);

            Assert.That(Vector3.Angle(ray, Vector3.forward), Is.LessThan(0.001f));
        }

        [Test]
        public void The_top_edge_is_half_the_field_of_view_up()
        {
            Vector3 ray = DeskSimMath.ViewportRay(new Vector2(0.5f, 1f), Wide60);

            Assert.That(Vector3.Angle(ray, Vector3.forward), Is.EqualTo(30f).Within(0.01f));
            Assert.That(ray.y, Is.GreaterThan(0f), "up the view must be up in the head's frame");
        }

        [Test]
        public void The_right_edge_is_to_the_right_and_wider_than_the_top_is_high()
        {
            Vector3 ray = DeskSimMath.ViewportRay(new Vector2(1f, 0.5f), Wide60);

            Assert.That(ray.x, Is.GreaterThan(0f));
            Assert.That(Vector3.Angle(ray, Vector3.forward), Is.GreaterThan(30f),
                "a wide view reaches further sideways than it does upward");
        }

        [Test]
        public void A_ray_is_always_unit_length()
        {
            Assert.That(DeskSimMath.ViewportRay(new Vector2(0.93f, 0.07f), Wide60).magnitude,
                        Is.EqualTo(1f).Within(1e-5f));
        }

        [TestCase(0.5f, 0.5f, 0.4f)]
        [TestCase(0.1f, 0.9f, 1.3f)]
        [TestCase(0.85f, 0.2f, 0.15f)]
        public void A_point_on_a_ray_projects_back_to_where_the_ray_came_from(float u, float v, float distance)
        {
            var viewport = new Vector2(u, v);
            Vector3 point = DeskSimMath.ViewportRay(viewport, Wide60) * distance;

            Assert.IsTrue(DeskSimMath.TryProject(point, Wide60, out Vector2 back));
            Assert.That(back.x, Is.EqualTo(u).Within(1e-4f));
            Assert.That(back.y, Is.EqualTo(v).Within(1e-4f));
        }

        [Test]
        public void A_point_behind_the_eye_has_no_place_on_the_view()
        {
            Assert.IsFalse(DeskSimMath.TryProject(new Vector3(0.1f, 0f, -0.5f), Square90, out _));
            Assert.IsFalse(DeskSimMath.TryProject(Vector3.zero, Square90, out _));
        }

        [Test]
        public void Aiming_puts_the_hands_forward_on_the_ray()
        {
            Vector3 ray = DeskSimMath.ViewportRay(new Vector2(0.8f, 0.3f), Wide60);

            Vector3 forward = DeskSimMath.AimRotation(ray) * Vector3.forward;

            Assert.That(Vector3.Angle(forward, ray), Is.LessThan(0.01f));
        }

        [Test]
        public void Aiming_straight_up_still_gives_a_real_rotation()
        {
            Quaternion up = DeskSimMath.AimRotation(Vector3.up);

            Assert.IsFalse(float.IsNaN(up.x) || float.IsNaN(up.w));
            Assert.That(Vector3.Angle(up * Vector3.forward, Vector3.up), Is.LessThan(0.01f));
        }

        [Test]
        public void Positive_pitch_looks_down()
        {
            Vector3 forward = DeskSimMath.HeadRotation(0f, 30f) * Vector3.forward;

            Assert.That(forward.y, Is.LessThan(0f));
        }

        [Test]
        public void A_squeeze_takes_its_whole_time_and_never_overshoots()
        {
            float value = 0f;

            value = DeskSimMath.Approach(value, 1f, 0.02f, 0.08f);
            Assert.That(value, Is.EqualTo(0.25f).Within(1e-5f));

            for (int i = 0; i < 10; i++) value = DeskSimMath.Approach(value, 1f, 0.02f, 0.08f);
            Assert.That(value, Is.EqualTo(1f));
        }

        [Test]
        public void A_squeeze_with_no_time_is_instant()
        {
            Assert.That(DeskSimMath.Approach(0f, 1f, 0.02f, 0f), Is.EqualTo(1f));
        }

        [TestCase(190f, -170f)]
        [TestCase(-190f, 170f)]
        [TestCase(45f, 45f)]
        public void A_heading_folds_into_half_a_turn_either_way(float degrees, float expected)
        {
            Assert.That(DeskSimMath.WrapDegrees(degrees), Is.EqualTo(expected).Within(1e-3f));
        }
    }
}
