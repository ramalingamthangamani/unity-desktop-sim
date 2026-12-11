using System.Collections.Generic;
using System.Text;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.XR;

namespace DeskSimKit.Adapters.Meta
{
    /// <summary>
    /// Presents the kit's simulated head and hands to a Meta rig (<c>OVRCameraRig</c> with the
    /// Interaction SDK) the way a headset would, so nothing above the device layer can tell.
    ///
    /// <b>ONE STATE, THREE WRITERS</b> — because a Meta project reads a controller in three
    /// places, and a simulator that feeds only one of them half works:
    /// <list type="bullet">
    /// <item><b>The anchors</b> (<c>CenterEyeAnchor</c>, <c>LeftHandAnchor</c>,
    /// <c>RightHandAnchor</c>) — what the camera renders from and what project code reads for
    /// "where is the hand".</item>
    /// <item><b><c>OVRInput</c></b> — every button, trigger and thumbstick read
    /// (<see cref="OvrInputBridge"/>).</item>
    /// <item><b>The Interaction SDK's data sources</b> — where its grab, poke and ray
    /// interactors get their pose (<see cref="IsdkPoseSplice"/>).</item>
    /// </list>
    ///
    /// <b>⚠ THE HEAD IS WRITTEN OFF THE ORIGIN, LIKE A REAL ONE.</b> A floor-level tracking
    /// space puts a real head about 1.65 m up, and a host that lifts its tracking space to
    /// stand a desk user up (because an undriven head sits on the floor) should see this head
    /// as driven and take that lift back off. The eye height is the kit's, in the profile.
    ///
    /// <b>⚠ IT STANDS DOWN FOR ANY XR DISPLAY, NOT JUST A RUNNING ONE.</b> An XR display
    /// subsystem exists from before the first scene when a headset — or Meta's own XR
    /// Simulator — answered at start-up, even in the frames before it reports itself active.
    /// No display at all is the one state that means "nobody is coming".
    ///
    /// Registers itself; nothing is added to the rig or to any scene, and everything it
    /// changes is put back by <see cref="StandDown"/>.
    /// </summary>
    public sealed class MetaDeskSimRig : IDeskSimRig
    {
        private const float SearchInterval = 0.5f;

        private static readonly List<XRDisplaySubsystem> Displays = new List<XRDisplaySubsystem>();

        private readonly OvrInputBridge _input = new OvrInputBridge();
        private readonly IsdkPoseSplice _splice = new IsdkPoseSplice();

        private OVRCameraRig _rig;
        private OVRCameraRig _bound;
        private Camera _camera;
        private float _nextSearch;
        private DeskSimFrame _frame;

        public string Name => "Meta XR (OVRCameraRig + Interaction SDK)";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() => DeskSim.RegisterRig(new MetaDeskSimRig());

        public bool IsReady
        {
            get
            {
                Resolve();
                return _rig != null;
            }
        }

        public bool HeadsetActive
        {
            get
            {
                if (XRSettings.isDeviceActive) return true;

                SubsystemManager.GetSubsystems(Displays);
                return Displays.Count > 0;
            }
        }

        public Camera ViewCamera
        {
            get
            {
                if (_camera != null) return _camera;
                if (_rig == null) return null;

                Transform eye = _rig.centerEyeAnchor;
                _camera = eye != null ? eye.GetComponent<Camera>() : null;
                if (_camera == null) _camera = Camera.main;
                return _camera;
            }
        }

        public Transform TrackingSpace => _rig != null ? _rig.trackingSpace : null;

        public string Engage()
        {
            Resolve();
            if (_rig == null) return "no camera rig — nothing was connected";

            _bound = _rig;

            _input.Install();
            _splice.Install(_rig.transform.root);

            // With a live OVRManager the rig rewrites its anchors every frame, hands to the
            // origin included; this puts ours back the moment it has. With none it never
            // rewrites them and this simply never fires.
            _bound.UpdatedAnchors += OnAnchorsRewritten;

            return "camera rig '" + _rig.name + "' | " + _input.Status + " | " + _splice.Status;
        }

        public void Apply(in DeskSimFrame frame, int frameId)
        {
            if (_bound == null) return;

            _frame = frame;

            _input.Write(frame, frameId);
            WriteAnchors();
            _splice.SetPoses(frame);

            // The rig marks the SDK's sources dirty itself whenever it rewrites its anchors.
            // Without a headset it never does, so nothing downstream would ever see a pose.
            if (!OVRManager.OVRManagerinitialized) _splice.Pump();
        }

        public void StandDown()
        {
            if (_bound != null)
            {
                _bound.UpdatedAnchors -= OnAnchorsRewritten;

                // Back to what an undriven rig looks like, so a host that measures the head
                // to decide whether anything is driving it gets the honest answer again.
                Rest(_bound.centerEyeAnchor);
                Rest(_bound.leftEyeAnchor);
                Rest(_bound.rightEyeAnchor);
                Rest(_bound.leftHandAnchor);
                Rest(_bound.rightHandAnchor);
            }

            _splice.Uninstall();
            _input.Remove();
            _bound = null;
        }

        public string Report()
        {
            var text = new StringBuilder(256);
            text.Append("OVRInput connected: ").Append(OVRInput.GetConnectedControllers());
            text.Append(" | ").Append(_splice.Status);

            if (_bound == null) return text.Append(" | no rig bound").ToString();

            // Which interactors actually came alive is the rig's decision, made by its own
            // active-state gates. Counted here rather than predicted.
            var live = new SortedDictionary<string, int>();
            foreach (MonoBehaviour behaviour in _bound.transform.root.GetComponentsInChildren<MonoBehaviour>(false))
            {
                if (behaviour == null || !behaviour.isActiveAndEnabled || !(behaviour is IInteractor)) continue;

                live.TryGetValue(behaviour.name, out int count);
                live[behaviour.name] = count + 1;
            }

            text.Append(" | live interactors: ");
            if (live.Count == 0)
            {
                text.Append("NONE — the rig's gates did not accept the simulated controllers, so " +
                            "tools cannot be grabbed and panels cannot be pressed through the SDK");
            }
            else
            {
                bool first = true;
                foreach (KeyValuePair<string, int> entry in live)
                {
                    if (!first) text.Append(", ");
                    first = false;
                    text.Append(entry.Key);
                    if (entry.Value > 1) text.Append(" x").Append(entry.Value);
                }
            }

            return text.ToString();
        }

        // ── Internals ───────────────────────────────────────────────────────────

        private void Resolve()
        {
            if (_rig != null && _rig.isActiveAndEnabled) return;

            // Looked for on a timer, not every frame: with no rig in the scene this would
            // otherwise be a full object search per frame for as long as the scene runs.
            if (Time.unscaledTime < _nextSearch) { _rig = null; return; }
            _nextSearch = Time.unscaledTime + SearchInterval;

            _rig = Object.FindFirstObjectByType<OVRCameraRig>();
            _camera = null;
        }

        private void OnAnchorsRewritten(OVRCameraRig rig) => WriteAnchors();

        private void WriteAnchors()
        {
            if (_bound == null) return;

            Write(_bound.centerEyeAnchor, _frame.Head);
            Write(_bound.leftEyeAnchor, _frame.Head);
            Write(_bound.rightEyeAnchor, _frame.Head);
            Write(_bound.leftHandAnchor, _frame.Left.Pose);
            Write(_bound.rightHandAnchor, _frame.Right.Pose);
        }

        private static void Write(Transform anchor, in DeskSimPose pose)
        {
            if (anchor == null) return;
            anchor.localPosition = pose.Position;
            anchor.localRotation = pose.Rotation;
        }

        private static void Rest(Transform anchor)
        {
            if (anchor == null) return;
            anchor.localPosition = Vector3.zero;
            anchor.localRotation = Quaternion.identity;
        }
    }
}
