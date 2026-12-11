using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeskSimKit.EditorTools
{
    /// <summary>
    /// The kit's three editor commands: make the profile asset, say what state the kit is in,
    /// and ship the folder to another project.
    ///
    /// None of them is needed for the kit to run — it runs on defaults with no asset at all.
    /// </summary>
    public static class DeskSimKitMenu
    {
        public const string MenuRoot = "Tools/Desk Sim Kit/";
        public const string ProfileFolder = "Assets/Resources";
        public const string ProfilePath = ProfileFolder + "/" + DeskSim.ProfileResource + ".asset";

        private const string RuntimeAssembly = "DeskSimKit";

        /// <summary>The adapter assemblies the kit ships, and what each is for.</summary>
        private static readonly KeyValuePair<string, string>[] Adapters =
        {
            new KeyValuePair<string, string>("DeskSimKit.Adapters.InputSystem", "keyboard + mouse (Unity Input System)"),
            new KeyValuePair<string, string>("DeskSimKit.Adapters.Meta", "rig (Meta XR + Interaction SDK)"),
        };

        [MenuItem(MenuRoot + "Create Profile Asset", false, 20)]
        private static void CreateProfile()
        {
            var existing = AssetDatabase.LoadAssetAtPath<DeskSimProfile>(ProfilePath);
            if (existing != null)
            {
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                Debug.Log("[DeskSim] The profile already exists at " + ProfilePath + " — selected it.", existing);
                return;
            }

            if (!AssetDatabase.IsValidFolder(ProfileFolder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(ProfileFolder)?.Replace('\\', '/'),
                                           Path.GetFileName(ProfileFolder));

            var profile = ScriptableObject.CreateInstance<DeskSimProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            AssetDatabase.SaveAssets();

            Selection.activeObject = profile;
            EditorGUIUtility.PingObject(profile);
            Debug.Log("[DeskSim] Created " + ProfilePath + ". The kit loads it by that name from " +
                      "Resources; with no asset it runs on the same defaults.", profile);
        }

        /// <summary>
        /// One line, so it survives a console that shows only the first: is the kit going to
        /// run, with what, and is anything missing.
        /// </summary>
        [MenuItem(MenuRoot + "Report Status", false, 21)]
        public static void ReportStatus()
        {
            var profile = Resources.Load<DeskSimProfile>(DeskSim.ProfileResource);
            var parts = new List<string>();

            parts.Add(profile != null
                ? "profile: " + AssetDatabase.GetAssetPath(profile) + " (activation " + profile.Activation + ")"
                : "profile: none in Resources, running on defaults (activation Automatic)");

            foreach (KeyValuePair<string, string> adapter in Adapters)
                parts.Add(adapter.Value + ": " + (IsCompiled(adapter.Key) ? "compiled" : "NOT COMPILED — its package is missing, so this half does nothing"));

            if (Application.isPlaying)
            {
                DeskSimHost host = DeskSim.Host;
                parts.Add(host == null
                    ? "playing: the kit did not start"
                    : host.IsEngaged ? "playing: ENGAGED" : "playing: idle — " + host.IdleReason);
            }
            else
            {
                parts.Add("not playing: the kit starts by itself on Play, and engages only when no headset drives the rig");
            }

            Debug.Log("[DeskSim] Status | " + string.Join(" | ", parts));
        }

        [MenuItem(MenuRoot + "Export Package…", false, 40)]
        private static void ExportPackage()
        {
            string folder = PackageFolder();
            if (folder == null)
            {
                Debug.LogError("[DeskSim] Could not find the kit's own folder (no assembly definition " +
                               "named '" + RuntimeAssembly + "'), so there is nothing to export.");
                return;
            }

            string file = EditorUtility.SaveFilePanel("Export Desk Sim Kit", string.Empty,
                                                      "DeskSimKit.unitypackage", "unitypackage");
            if (string.IsNullOrEmpty(file)) return;

            AssetDatabase.ExportPackage(folder, file, ExportPackageOptions.Recurse);
            Debug.Log("[DeskSim] Exported '" + folder + "' to " + file + ". Import it into any project: " +
                      "an adapter whose SDK is absent there is skipped, not broken.");
        }

        /// <summary>
        /// The kit's root, found from its runtime assembly definition rather than assumed —
        /// so the export still ships the right folder after someone has moved it.
        /// </summary>
        public static string PackageFolder()
        {
            foreach (string guid in AssetDatabase.FindAssets(RuntimeAssembly + " t:AssemblyDefinitionAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != RuntimeAssembly) continue;

                // <root>/Runtime/DeskSimKit.asmdef
                string runtime = Path.GetDirectoryName(path);
                return Path.GetDirectoryName(runtime)?.Replace('\\', '/');
            }

            return null;
        }

        private static bool IsCompiled(string assemblyName)
        {
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (assembly.GetName().Name == assemblyName) return true;

            return false;
        }
    }
}
