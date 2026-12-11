using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DeskSimKit
{
    /// <summary>
    /// What the person at the desk needs to see and a headset wearer never would: which hand
    /// the mouse has, where both hands are, what they are squeezing, and the keys.
    ///
    /// Drawn with the engine's immediate-mode GUI on purpose. It needs no canvas, no font
    /// asset, no event system and no UI package, so it works in a project whose own UI is
    /// entirely in world space and answers only to XR pointers — which is every project this
    /// kit is for. It reads the host and writes nothing.
    ///
    /// ⚠ It is the only way to tell a hand that is waiting to be picked up from one that is
    /// being carried: a waiting hand's marker is hollow and says so. Without that, a squeezing
    /// hand that does not follow the cursor reads as a broken simulator.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class DeskSimHud : MonoBehaviour
    {
        private const float Margin = 10f;
        private const float MarkerSize = 18f;

        private static readonly Color LeftColour = new Color(0.35f, 0.75f, 1f);
        private static readonly Color RightColour = new Color(1f, 0.7f, 0.3f);
        private static readonly Color Panel = new Color(0f, 0f, 0f, 0.72f);

        private DeskSimHost _host;
        private Texture2D _white;
        private GUIStyle _line, _small, _card;
        private readonly StringBuilder _text = new StringBuilder(256);
        private List<KeyValuePair<string, string>> _rows;

        internal void Bind(DeskSimHost host) => _host = host;

        private void OnGUI()
        {
            if (_host == null || _host.Profile == null || !_host.Profile.ShowHud) return;
            if (Event.current.type != EventType.Repaint) return;

            EnsureStyles();

            if (!_host.IsEngaged)
            {
                // Under a headset, nothing: its mirror window is not the place for a line
                // about a tool that is deliberately out of the way. Otherwise one quiet line
                // saying why, since "off" and "broken" look the same from the keyboard.
                if (!_host.HeadsetInCharge)
                    DrawLabel(new Rect(Margin, Margin, 560f, 22f), "DESK SIM idle — " + _host.IdleReason, _small);
                return;
            }

            DeskSimFrame frame = _host.Frame;

            DrawStatus(frame);
            DrawMarker(frame, DeskSimSide.Left);
            DrawMarker(frame, DeskSimSide.Right);

            if (_host.ShowHelp) DrawHelp();
        }

        private void DrawStatus(DeskSimFrame frame)
        {
            DeskSimHand hand = frame.Hand(frame.Active);

            _text.Length = 0;
            _text.Append("DESK SIM   ");
            _text.Append(frame.Active == DeskSimSide.Left ? "LEFT" : "RIGHT").Append(" hand");
            _text.Append(hand.Mode == DeskSimHandMode.Driven
                ? "   reach " + hand.Reach.ToString("0.00") + " m"
                : "   WAITING — bring the cursor onto its marker");
            _text.Append("   trigger ").Append(Bar(hand.Trigger, hand.TriggerLatched));
            _text.Append("   grip ").Append(Bar(hand.Grip, hand.GripLatched));
            _text.Append("   help: ").Append(_host.Profile.Bindings.ToggleHelp);

            DrawLabel(new Rect(Margin, Margin, Mathf.Min(Screen.width - 2f * Margin, 900f), 24f),
                      _text.ToString(), _line);
        }

        private static string Bar(float value, bool latched)
        {
            string state = value > 0.99f ? "closed" : value > 0.01f ? "closing" : "open";
            return latched ? state + " (kept)" : state;
        }

        private void DrawMarker(DeskSimFrame frame, DeskSimSide side)
        {
            DeskSimHand hand = frame.Hand(side);
            Vector3 local = frame.Head.InverseTransformPoint(hand.Pose.Position);
            if (!DeskSimMath.TryProject(local, _host.View, out Vector2 onView)) return;

            // Immediate-mode GUI measures down from the top; the view measures up from the bottom.
            float x = onView.x * Screen.width;
            float y = (1f - onView.y) * Screen.height;
            if (x < 0f || y < 0f || x > Screen.width || y > Screen.height) return;

            Color colour = side == DeskSimSide.Left ? LeftColour : RightColour;
            bool active = side == frame.Active;
            bool squeezing = hand.Grip > 0.5f || hand.Trigger > 0.5f;
            float size = active ? MarkerSize : MarkerSize * 0.75f;
            var box = new Rect(x - size * 0.5f, y - size * 0.5f, size, size);

            if (squeezing) Fill(box, colour);
            Outline(box, colour, active ? 2f : 1f);

            _text.Length = 0;
            _text.Append(side == DeskSimSide.Left ? "L" : "R");
            if (hand.Mode == DeskSimHandMode.Pinned) _text.Append(active ? " waiting" : " pinned");
            if (hand.GripLatched || hand.TriggerLatched) _text.Append(" kept");

            GUI.contentColor = colour;
            GUI.Label(new Rect(box.xMax + 4f, box.y - 2f, 160f, 20f), _text.ToString(), _small);
            GUI.contentColor = Color.white;
        }

        private void DrawHelp()
        {
            if (_rows == null)
                _rows = new List<KeyValuePair<string, string>>(_host.Profile.Bindings.Describe());

            const float rowHeight = 20f, labelWidth = 290f, keyWidth = 330f, pad = 12f;
            float width = labelWidth + keyWidth + 2f * pad;
            float height = (_rows.Count + 4) * rowHeight + 2f * pad;
            var card = new Rect(Margin, Margin + 30f, width, height);

            Fill(card, Panel);

            float y = card.y + pad;
            GUI.Label(new Rect(card.x + pad, y, width, rowHeight), "DESK SIM — CONTROLS", _line);
            y += rowHeight * 1.5f;

            foreach (KeyValuePair<string, string> row in _rows)
            {
                GUI.Label(new Rect(card.x + pad, y, labelWidth, rowHeight), row.Key, _card);
                GUI.Label(new Rect(card.x + pad + labelWidth, y, keyWidth, rowHeight), row.Value, _card);
                y += rowHeight;
            }

            y += rowHeight * 0.5f;
            GUI.Label(new Rect(card.x + pad, y, width - 2f * pad, rowHeight * 2f),
                      "A hand you switch away from stays where it is. A squeezing hand is picked " +
                      "up by bringing the cursor onto its marker.", _card);
        }

        // ── Drawing ─────────────────────────────────────────────────────────────

        private void DrawLabel(Rect rect, string text, GUIStyle style)
        {
            Fill(rect, Panel);
            GUI.Label(new Rect(rect.x + 6f, rect.y + 2f, rect.width - 12f, rect.height), text, style);
        }

        private void Fill(Rect rect, Color colour)
        {
            Color previous = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, _white);
            GUI.color = previous;
        }

        private void Outline(Rect rect, Color colour, float thickness)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), colour);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), colour);
            Fill(new Rect(rect.x, rect.y, thickness, rect.height), colour);
            Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), colour);
        }

        private void EnsureStyles()
        {
            if (_white == null)
            {
                _white = new Texture2D(1, 1, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();
            }

            if (_line != null) return;

            _line = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = false };
            _line.normal.textColor = Color.white;

            _small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = false };
            _small.normal.textColor = Color.white;

            _card = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
            _card.normal.textColor = new Color(0.92f, 0.92f, 0.92f);
        }

        private void OnDestroy()
        {
            if (_white != null) Destroy(_white);
        }
    }
}
