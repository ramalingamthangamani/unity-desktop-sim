using System.Collections.Generic;
using UnityEngine;

namespace DeskSimKit
{
    /// <summary>
    /// The kit's front door: where adapters register, where the host is created, and where
    /// anything else can ask whether a simulated headset is in charge.
    ///
    /// <b>NOTHING IS AUTHORED IN A SCENE.</b> The host creates itself before the first scene
    /// loads, so the kit works in every scene of every project it is dropped into, and removing
    /// the folder removes it completely — there is no object left behind with a missing script.
    ///
    /// It runs in the editor and in development builds only (unless the profile says
    /// otherwise), does nothing while a headset drives the rig, and with the profile's
    /// activation set to Off creates nothing at all.
    /// </summary>
    public static class DeskSim
    {
        /// <summary>Resources path of the optional profile asset.</summary>
        public const string ProfileResource = "DeskSimProfile";

        private static readonly List<IDeskSimRig> Rigs = new List<IDeskSimRig>();
        private static IDeskSimInputSource _input;

        /// <summary>The running host, or null when the kit did not start.</summary>
        public static DeskSimHost Host { get; private set; }

        /// <summary>The kit is presenting a simulated headset right now.</summary>
        public static bool IsEngaged => Host != null && Host.IsEngaged;

        /// <summary>The simulated head and hands this frame. Meaningful while engaged.</summary>
        public static DeskSimFrame Frame => Host != null ? Host.Frame : default;

        /// <summary>Raised when the kit takes the rig over, and when it hands it back.</summary>
        public static event System.Action<bool> EngagedChanged;

        /// <summary>The rig adapters that have registered, in registration order.</summary>
        public static IReadOnlyList<IDeskSimRig> RegisteredRigs => Rigs;

        public static IDeskSimInputSource RegisteredInput => _input;

        /// <summary>
        /// Offer a rig adapter. Call from a
        /// <c>[RuntimeInitializeOnLoadMethod(AfterAssembliesLoaded)]</c> — later than that and
        /// the host may already have looked.
        /// </summary>
        public static void RegisterRig(IDeskSimRig rig)
        {
            if (rig != null && !Rigs.Contains(rig)) Rigs.Add(rig);
        }

        /// <summary>Offer the input source. The last one registered wins.</summary>
        public static void RegisterInput(IDeskSimInputSource input)
        {
            if (input != null) _input = input;
        }

        internal static void NotifyEngaged(bool engaged) => EngagedChanged?.Invoke(engaged);

        // Adapters register at AfterAssembliesLoaded, which is strictly later than this, so
        // clearing here cannot wipe a registration — and it must be cleared, or entering Play
        // with domain reload disabled would keep last session's adapters and add them again.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Rigs.Clear();
            _input = null;
            Host = null;
            EngagedChanged = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var profile = Resources.Load<DeskSimProfile>(ProfileResource);

            if (profile != null && profile.Activation == DeskSimActivation.Off) return;

            bool development = Application.isEditor || Debug.isDebugBuild;
            if (!development && (profile == null || !profile.AllowInReleaseBuilds)) return;

            var go = new GameObject("[DeskSim]");
            Object.DontDestroyOnLoad(go);

            Host = go.AddComponent<DeskSimHost>();
            Host.Initialise(profile, _input, Rigs);
            go.AddComponent<DeskSimHud>().Bind(Host);
        }
    }
}
