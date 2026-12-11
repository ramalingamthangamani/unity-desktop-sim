using System.Collections.Generic;
using UnityEngine;

namespace DeskSimKit
{
    /// <summary>
    /// The one loop of the desk simulator: read the desk, advance the session, hand the result
    /// to the rig adapter. It owns WHEN the kit is in charge and nothing about what a rig is.
    ///
    /// <b>⚠ IT RUNS EARLY.</b> Everything that reads the rig — exams, gates, interactors — must
    /// find this frame's head and hands already written, exactly as they would after a device
    /// poll. -90 is after the SDK managers that poll devices (Meta's sits at -100) and before
    /// everything that reads them.
    ///
    /// <b>⚠ IT ENGAGES ONLY AFTER A SETTLE, AND LETS GO AT ONCE.</b> A tethered headset can take
    /// a moment to report in after Play is pressed. Engaging in that window would put simulated
    /// hands under a real wearer, so the rig must have gone <c>SettleSeconds</c> with no headset
    /// first; and the frame a headset does appear, the rig is handed back whole.
    ///
    /// Created by <see cref="DeskSim"/>; never added to a scene.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    [AddComponentMenu("")]
    public sealed class DeskSimHost : MonoBehaviour
    {
        private const float ReportDelaySeconds = 2f;
        private const int MaxSurfaceHits = 32;

        private DeskSimProfile _profile;
        private bool _ownsProfile;
        private IDeskSimInputSource _input;
        private IReadOnlyList<IDeskSimRig> _rigs;
        private IDeskSimRig _rig;
        private DeskSimSession _session;

        private DeskSimInput _raw;
        private bool _switchedOn;
        private float _settled;
        private float _reportAt = -1f;
        private bool _complainedNoInput, _complainedNoRig;
        private readonly RaycastHit[] _surfaceHits = new RaycastHit[MaxSurfaceHits];

        /// <summary>The kit is presenting a simulated headset.</summary>
        public bool IsEngaged { get; private set; }

        /// <summary>Why the kit is not engaged, in a few words. Empty while it is.</summary>
        public string IdleReason { get; private set; } = "starting";

        /// <summary>
        /// A real headset is in charge. The kit is then not merely idle but out of the way:
        /// the HUD draws nothing at all, because the desktop mirror of a headset session is
        /// no place for a line about a tool that is deliberately doing nothing.
        /// </summary>
        public bool HeadsetInCharge { get; private set; }

        /// <summary>The help card is showing.</summary>
        public bool ShowHelp { get; private set; }

        public DeskSimProfile Profile => _profile;
        public DeskSimFrame Frame => _session != null ? _session.Frame : default;
        public DeskSimView View { get; private set; } = DeskSimView.Default;

        /// <summary>The cursor, as last read. For the HUD.</summary>
        public DeskSimInput LastInput => _raw;

        internal void Initialise(DeskSimProfile profile, IDeskSimInputSource input,
                                 IReadOnlyList<IDeskSimRig> rigs)
        {
            if (profile == null)
            {
                // The field initialisers of the profile ARE the defaults; a runtime instance
                // is how they are read without an asset.
                profile = ScriptableObject.CreateInstance<DeskSimProfile>();
                profile.hideFlags = HideFlags.HideAndDontSave;
                _ownsProfile = true;
            }

            _profile = profile;
            _input = input;
            _rigs = rigs;
            _session = new DeskSimSession(profile);
            _switchedOn = profile.Activation == DeskSimActivation.Automatic;
        }

        private void Update()
        {
            if (_profile == null) return;

            // Adapters register after the host is created on some load orders; ask again
            // until one answers rather than deciding once at start-up.
            if (_input == null) _input = DeskSim.RegisteredInput;

            if (_input == null)
            {
                Idle("no input source");
                if (!_complainedNoInput)
                {
                    _complainedNoInput = true;
                    Debug.LogWarning("[DeskSim] No input source is registered, so the desk " +
                                     "simulator cannot read the keyboard or mouse and will not " +
                                     "start. Is an input adapter (DeskSimKit/Adapters) compiled " +
                                     "for this project's input framework?");
                }
                return;
            }

            _raw = default;
            _input.Read(_profile.Bindings, ref _raw);

            if (_raw.ToggleEngaged)
            {
                _switchedOn = !_switchedOn;
                Debug.Log("[DeskSim] Switched " + (_switchedOn ? "ON" : "OFF") + " from the keyboard.");
            }

            if (_raw.ToggleHelp) ShowHelp = !ShowHelp;

            if (!_switchedOn)
            {
                Idle("off — press " + _profile.Bindings.ToggleEngaged + " to take the rig over");
                return;
            }

            IDeskSimRig rig = ResolveRig();
            if (rig == null)
            {
                Idle("no camera rig to drive");
                if (!_complainedNoRig && (_rigs == null || _rigs.Count == 0))
                {
                    _complainedNoRig = true;
                    Debug.LogWarning("[DeskSim] No rig adapter is registered, so there is " +
                                     "nothing to present a simulated headset to. Is a rig " +
                                     "adapter (DeskSimKit/Adapters) compiled for this " +
                                     "project's XR stack?");
                }
                return;
            }

            HeadsetInCharge = rig.HeadsetActive;
            if (HeadsetInCharge)
            {
                Idle("a headset is driving the rig");
                return;
            }

            if (IsEngaged && !ReferenceEquals(rig, _rig))
            {
                // The rig that was being driven is gone and another answered. Let go of the
                // old one properly and earn the new one through the settle like any other.
                Idle("the camera rig changed");
                return;
            }

            if (!IsEngaged)
            {
                _settled += Time.unscaledDeltaTime;
                if (_settled < _profile.SettleSeconds)
                {
                    IdleReason = "waiting to be sure no headset is coming";
                    return;
                }

                Engage(rig);
            }

            Camera camera = _rig.ViewCamera;
            View = camera != null && camera.pixelHeight > 0
                ? new DeskSimView(camera.fieldOfView, camera.aspect)
                : DeskSimView.Default;

            if (_raw.ReachToSurface) _raw.SurfaceDistance = ProbeSurface();

            _session.Tick(_raw, View, Time.unscaledDeltaTime);
            _rig.Apply(_session.Frame, Time.frameCount);

            if (_reportAt > 0f && Time.unscaledTime >= _reportAt)
            {
                _reportAt = -1f;
                Debug.Log("[DeskSim] Rig report | " + _rig.Report());
            }
        }

        private IDeskSimRig ResolveRig()
        {
            // The rig in use keeps the job for as long as it can do it.
            if (_rig != null && _rig.IsReady) return _rig;

            if (_rigs != null)
            {
                for (int i = 0; i < _rigs.Count; i++)
                    if (_rigs[i] != null && _rigs[i].IsReady) return _rigs[i];
            }

            return null;
        }

        private void Engage(IDeskSimRig rig)
        {
            _rig = rig;
            string what = rig.Engage();

            IsEngaged = true;
            IdleReason = string.Empty;
            _reportAt = Time.unscaledTime + ReportDelaySeconds;

            Debug.Log("[DeskSim] ENGAGED — no headset, so the keyboard and mouse now drive the " +
                      "rig | rig: " + rig.Name + " | input: " + _input.Name + " | " + what +
                      " | help: " + _profile.Bindings.ToggleHelp + " | off: " +
                      _profile.Bindings.ToggleEngaged);

            DeskSim.NotifyEngaged(true);
        }

        private void Idle(string reason)
        {
            _settled = 0f;
            IdleReason = reason;
            if (!IsEngaged) return;

            StandDown(reason);
        }

        private void StandDown(string reason)
        {
            IsEngaged = false;
            _reportAt = -1f;

            // The rig may already be gone (a scene unload took it); the adapter copes with that.
            _rig?.StandDown();
            _rig = null;

            Debug.Log("[DeskSim] Stood down and handed the rig back (" + reason + ").");
            DeskSim.NotifyEngaged(false);
        }

        /// <summary>
        /// Distance from the eye to the nearest surface under the cursor, in tracking-space
        /// metres, or -1.
        ///
        /// The rig's own colliders are skipped: the hand being sent sits on this very ray, and
        /// its grab volume would otherwise answer first, every time, with the hand's own
        /// position.
        /// </summary>
        private float ProbeSurface()
        {
            Transform space = _rig.TrackingSpace;
            if (space == null || !_raw.PointerInside) return -1f;

            DeskSimPose head = _session.Head;
            Vector2 cursor = new Vector2(_raw.PointerPixels.x / Mathf.Max(1f, _raw.ScreenSize.x),
                                         _raw.PointerPixels.y / Mathf.Max(1f, _raw.ScreenSize.y));

            Vector3 origin = space.TransformPoint(head.Position);
            Vector3 direction = space.TransformDirection(head.Rotation * DeskSimMath.ViewportRay(cursor, View));
            float scale = Mathf.Max(1e-4f, space.lossyScale.x);

            int count = Physics.RaycastNonAlloc(
                origin, direction, _surfaceHits, (_profile.ReachMax + _profile.PalmStandOff) * scale,
                _profile.SurfaceLayers,
                _profile.SurfaceIncludesTriggers ? QueryTriggerInteraction.Collide
                                                 : QueryTriggerInteraction.Ignore);

            Transform rigRoot = space.root;
            float nearest = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider hit = _surfaceHits[i].collider;
                if (hit == null || hit.transform.IsChildOf(rigRoot)) continue;
                if (_surfaceHits[i].distance < nearest) nearest = _surfaceHits[i].distance;
            }

            return nearest < float.MaxValue ? nearest / scale : -1f;
        }

        private void OnDisable()
        {
            // Covers leaving Play with domain reload disabled as well as a destroyed host:
            // whatever the adapter changed in static SDK state must not outlive the session.
            if (IsEngaged) StandDown("the desk simulator was shut down");
        }

        private void OnDestroy()
        {
            if (_ownsProfile && _profile != null) Destroy(_profile);
        }
    }
}
