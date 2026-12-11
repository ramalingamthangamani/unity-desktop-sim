using System;
using System.Collections.Generic;
using System.Reflection;
using Oculus.Interaction.Input;
using UnityEngine;

namespace DeskSimKit.Adapters.Meta
{
    /// <summary>
    /// Finds the Interaction SDK's controller and headset data sources in a rig, slips a pose
    /// modifier in behind each, and takes it all out again.
    ///
    /// <b>BY DISCOVERY, NEVER BY AUTHORING.</b> Nothing is added to the rig prefab or to any
    /// scene. At engage it walks the rig once: a component that is a source of controller data
    /// and is not itself a modifier is a root; every modifier reading from that root is
    /// re-pointed at ours, through the SDK's own public re-sourcing calls. That is why a rig
    /// copied into another scene, or a different project's rig, needs nothing done to it.
    ///
    /// <b>⚠ WITH NO HEADSET THE SOURCES ARE NEVER MARKED DIRTY.</b> They are set to update when
    /// the camera rig reports new anchors, and the camera rig reports nothing until its manager
    /// has initialised, which needs a headset. So <see cref="Pump"/> marks them itself, once a
    /// frame, after the new poses are in.
    ///
    /// One consumer is not a modifier: the SDK's controller-driven hand source keeps its
    /// controller source in a private field with no getter. It is found by reflection, and if
    /// a later SDK renames the field the splice says so and carries on without it — the cost is
    /// that the controller-driven hand visuals stay where they were, not that anything breaks.
    /// </summary>
    public sealed class IsdkPoseSplice
    {
        private static readonly FieldInfo HandControllerSource =
            typeof(ControllerHandDataSource).GetField("_controllerSource",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly List<Action> _restores = new List<Action>();
        private readonly List<MonoBehaviour> _roots = new List<MonoBehaviour>();
        private readonly List<string> _notes = new List<string>();

        private GameObject _holder;
        private DeskSimControllerPose _left, _right;
        private DeskSimHmdPose _hmd;
        private int _rewired;

        public bool Installed => _holder != null;

        /// <summary>One line for the start-up log.</summary>
        public string Status
        {
            get
            {
                if (!Installed) return "not installed";

                string text = "ISDK poses spliced: left controller " + (_left != null ? "yes" : "NO") +
                              ", right controller " + (_right != null ? "yes" : "NO") +
                              ", headset " + (_hmd != null ? "yes" : "NO") +
                              ", " + _rewired + " consumer(s) re-pointed";

                return _notes.Count == 0 ? text : text + " — " + string.Join("; ", _notes);
            }
        }

        public void Install(Transform rigRoot)
        {
            Uninstall();

            _holder = new GameObject("[DeskSim] ISDK pose modifiers");
            UnityEngine.Object.DontDestroyOnLoad(_holder);

            // Inactive ones included: this rig keeps whole interactor branches switched off,
            // and a branch that wakes later must already be reading from the splice.
            MonoBehaviour[] all = rigRoot.GetComponentsInChildren<MonoBehaviour>(true);

            foreach (MonoBehaviour behaviour in all)
            {
                if (behaviour == null || !behaviour.isActiveAndEnabled) continue;

                if (behaviour is IDataSource<ControllerDataAsset> controller &&
                    !(behaviour is DataModifier<ControllerDataAsset>))
                {
                    SpliceController(behaviour, controller, all);
                }
                else if (behaviour is IDataSource<HmdDataAsset> hmd &&
                         !(behaviour is DataModifier<HmdDataAsset>))
                {
                    SpliceHmd(behaviour, hmd, all);
                }
            }

            if (_left == null || _right == null)
                _notes.Add("a controller data source was not found, so that hand's interactors will not follow it");
        }

        public void SetPoses(in DeskSimFrame frame)
        {
            if (_left != null) _left.Root = ToPose(frame.Left.Pose);
            if (_right != null) _right.Root = ToPose(frame.Right.Pose);
            if (_hmd != null) _hmd.Root = ToPose(frame.Head);
        }

        /// <summary>Tell the sources their data is stale, which is what cascades the new poses
        /// down to every interactor. Only needed while nothing else is doing it.</summary>
        public void Pump()
        {
            for (int i = 0; i < _roots.Count; i++)
            {
                if (_roots[i] != null && _roots[i] is IDataSource source)
                    source.MarkInputDataRequiresUpdate();
            }
        }

        public void Uninstall()
        {
            // Newest first, so a chain is unwound in the reverse of the order it was built.
            for (int i = _restores.Count - 1; i >= 0; i--)
            {
                try { _restores[i](); }
                catch (Exception e) { Debug.LogException(e); }
            }

            _restores.Clear();
            _roots.Clear();
            _notes.Clear();
            _rewired = 0;
            _left = _right = null;
            _hmd = null;

            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            _holder = null;
        }

        // ── Splicing ────────────────────────────────────────────────────────────

        private void SpliceController(MonoBehaviour behaviour, IDataSource<ControllerDataAsset> source,
                                      MonoBehaviour[] all)
        {
            ControllerDataAsset data = source.GetData();
            if (data == null || data.Config == null)
            {
                _notes.Add("'" + behaviour.name + "' did not say which hand it is and was left alone");
                return;
            }

            bool isLeft = data.Config.Handedness == Handedness.Left;
            if ((isLeft ? _left : _right) != null)
            {
                _notes.Add("more than one " + (isLeft ? "left" : "right") + " controller source; '" +
                           behaviour.name + "' was left alone");
                return;
            }

            DeskSimControllerPose modifier = Create<DeskSimControllerPose, ControllerDataAsset>(
                "Controller pose (" + (isLeft ? "left" : "right") + ")", source);

            if (isLeft) _left = modifier; else _right = modifier;
            _roots.Add(behaviour);

            foreach (MonoBehaviour other in all)
            {
                if (other == null) continue;

                if (other is DataModifier<ControllerDataAsset> consumer)
                    Repoint(consumer, source, modifier);
                else if (other is ControllerHandDataSource hand)
                    RepointHand(hand, behaviour, source, modifier);
            }
        }

        private void SpliceHmd(MonoBehaviour behaviour, IDataSource<HmdDataAsset> source,
                               MonoBehaviour[] all)
        {
            if (_hmd != null)
            {
                _notes.Add("more than one headset source; '" + behaviour.name + "' was left alone");
                return;
            }

            _hmd = Create<DeskSimHmdPose, HmdDataAsset>("Headset pose", source);
            _roots.Add(behaviour);

            foreach (MonoBehaviour other in all)
                if (other is DataModifier<HmdDataAsset> consumer)
                    Repoint(consumer, source, _hmd);
        }

        /// <summary>
        /// A modifier reading from <paramref name="source"/> and updated straight after it.
        /// Built on an inactive object so every injection lands before its <c>Start</c>.
        /// </summary>
        private TModifier Create<TModifier, TData>(string name, IDataSource<TData> source)
            where TModifier : DataModifier<TData>
            where TData : class, ICopyFrom<TData>, new()
        {
            var go = new GameObject(name);
            go.transform.SetParent(_holder.transform, false);
            go.SetActive(false);

            var modifier = go.AddComponent<TModifier>();
            modifier.InjectAllDataModifier(DataSource<TData>.UpdateModeFlags.AfterPreviousStep,
                                           source, source, true);
            go.SetActive(true);
            return modifier;
        }

        private void Repoint<TData>(DataModifier<TData> consumer, IDataSource<TData> from,
                                    IDataSource<TData> to)
            where TData : class, ICopyFrom<TData>, new()
        {
            if (!ReferenceEquals(consumer.ModifyDataFromSource, from)) return;

            Resource(consumer, to);
            _rewired++;

            _restores.Add(() =>
            {
                if (consumer != null) Resource(consumer, from);
            });
        }

        /// <summary>
        /// Point a modifier at a new source. A started one is re-sourced live with the SDK's
        /// own call, which moves its update subscription as well. One that has not started
        /// takes the serialized route, or its <c>Start</c> would put the old source back.
        /// </summary>
        private static void Resource<TData>(DataModifier<TData> consumer, IDataSource<TData> source)
            where TData : class, ICopyFrom<TData>, new()
        {
            if (consumer.Started)
            {
                consumer.ResetSources(source, source, consumer.UpdateMode);
            }
            else
            {
                consumer.InjectModifyDataFromSource(source);
                consumer.InjectUpdateAfter(source);
            }
        }

        private void RepointHand(ControllerHandDataSource hand, MonoBehaviour sourceBehaviour,
                                 IDataSource<ControllerDataAsset> from, IDataSource<ControllerDataAsset> to)
        {
            if (HandControllerSource == null)
            {
                const string note = "this SDK's controller-driven hand source no longer has the field " +
                                    "the splice reads, so controller-driven hand visuals will not follow";
                if (!_notes.Contains(note)) _notes.Add(note);
                return;
            }

            if (!ReferenceEquals(HandControllerSource.GetValue(hand), sourceBehaviour)) return;

            ResourceHand(hand, to);
            _rewired++;

            _restores.Add(() =>
            {
                if (hand != null) ResourceHand(hand, from);
            });
        }

        private static void ResourceHand(ControllerHandDataSource hand, IDataSource<ControllerDataAsset> source)
        {
            // Off while it is re-sourced: its update subscription is dropped on disable and
            // taken again on enable, against whichever source it then has.
            bool wasEnabled = hand.enabled;
            hand.enabled = false;
            hand.InjectControllerSource(source);
            hand.InjectUpdateAfter(source);
            hand.enabled = wasEnabled;
        }

        private static Pose ToPose(DeskSimPose pose) => new Pose(pose.Position, pose.Rotation);
    }
}
