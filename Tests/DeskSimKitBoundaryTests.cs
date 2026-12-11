using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DeskSimKit.Tests
{
    /// <summary>
    /// What keeps "copy the folder into the next project" true.
    ///
    /// The runtime must name nothing outside itself and the engine: every other name either
    /// does not exist in the next project — a wall of compile errors on import — or drags a
    /// dependency in behind it. Nothing else would ever notice, because in THIS project every
    /// one of those names resolves.
    ///
    /// The package is found by its assembly definition, not by a path, so the test still guards
    /// it after the folder has been moved.
    /// </summary>
    public class DeskSimKitBoundaryTests
    {
        private static readonly string[] Forbidden =
        {
            // Grab frameworks and device SDKs the next project may not have.
            "Oculus",
            "OVR",
            "Meta.",
            "UnityEngine.XR",
            "Unity.XR",
            "UnityEngine.InputSystem",

            // UI and text packages. The HUD is drawn with the engine's immediate-mode GUI.
            "TMPro",
            "UnityEngine.UI",

            // The editor. A runtime file naming it compiles here and fails the player build.
            "UnityEditor",
            "UNITY_EDITOR",

            // Other packages, and the project this one was first written in.
            "GraspKit",
            "ControllerHandKit",
            "VRKneeSurgery",
            "VRSurgery",
            "SpatialUI",
            "MeshCutSystem",
        };

        [Serializable]
        private class Asmdef
        {
            public string name;
            public string[] references;
            public string[] includePlatforms;
            public string[] defineConstraints;
            public VersionDefine[] versionDefines;
            public bool autoReferenced;
        }

        [Serializable]
        private class VersionDefine
        {
            public string name;
            public string define;
        }

        // ── The runtime ─────────────────────────────────────────────────────────

        [Test]
        public void The_runtime_names_nothing_outside_itself()
        {
            string folder = FolderOf("DeskSimKit");
            string[] files = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories);

            Assert.Greater(files.Length, 5,
                $"Only {files.Length} C# file(s) under '{folder}'. A boundary test that passes " +
                "because it found nothing to check is worse than none.");

            var offenders = new List<string>();

            foreach (string file in files)
            {
                string[] lines = File.ReadAllLines(file);
                bool inBlockComment = false;

                for (int i = 0; i < lines.Length; i++)
                {
                    string code = CodeOnly(lines[i], ref inBlockComment);

                    foreach (string forbidden in Forbidden)
                    {
                        if (code.IndexOf(forbidden, StringComparison.Ordinal) < 0) continue;

                        offenders.Add($"  {file.Replace('\\', '/')}:{i + 1} names " +
                                      $"'{forbidden}': {lines[i].Trim()}");
                    }
                }
            }

            Assert.IsEmpty(offenders,
                "The Grasp Kit runtime has named something outside itself:\n" +
                string.Join("\n", offenders) +
                "\nMove the coupling into Adapters/ and give the runtime an interface to talk " +
                "through. Comments and string literals are not scanned.");
        }

        [Test]
        public void The_runtime_assembly_references_nothing()
        {
            Asmdef runtime = Load("DeskSimKit");

            Assert.IsTrue(runtime.references == null || runtime.references.Length == 0,
                "The runtime references " + string.Join(", ", runtime.references ?? new string[0]) +
                ". Every reference is an assembly that must exist, by that name, in every " +
                "project the kit is dropped into.");

            Assert.IsTrue(runtime.autoReferenced,
                "The runtime is not auto-referenced, so a project's own scripts cannot ask " +
                "DeskSim.IsEngaged without adding a reference first.");
        }

        [Test]
        public void The_scan_does_not_mistake_words_for_code()
        {
            bool block = false;

            Assert.AreEqual("int x = 1; ", CodeOnly("int x = 1; // Oculus", ref block));
            Assert.AreEqual("Log();", CodeOnly("Log(\"OVR \\\" still inside\");", ref block)
                                          .Replace("\"\"", string.Empty));

            Assert.AreEqual("a ", CodeOnly("a /* Oculus", ref block));
            Assert.IsTrue(block);
            Assert.AreEqual(" b", CodeOnly("still Oculus */ b", ref block));
            Assert.IsFalse(block);
        }

        // ── The other assemblies ────────────────────────────────────────────────

        [TestCase("DeskSimKit.Editor")]
        [TestCase("DeskSimKit.Tests")]
        [TestCase("DeskSimKit.Adapters.InputSystem.Tests")]
        [TestCase("DeskSimKit.Adapters.Meta.Tests")]
        public void Editor_assemblies_stay_in_the_editor(string name)
        {
            Asmdef asmdef = Load(name);

            CollectionAssert.Contains(asmdef.includePlatforms ?? new string[0], "Editor",
                $"{name} is not restricted to the Editor. It compiles either way — the failure " +
                "arrives at the player build, as unresolved editor symbols.");
        }

        [TestCase("DeskSimKit.Adapters.InputSystem")]
        [TestCase("DeskSimKit.Adapters.InputSystem.Tests")]
        [TestCase("DeskSimKit.Adapters.Meta")]
        [TestCase("DeskSimKit.Adapters.Meta.Tests")]
        public void An_adapter_is_skipped_where_its_framework_is_missing(string name)
        {
            Asmdef asmdef = Load(name);

            // The test-framework switch is Unity's own and is set by the test runner, not by
            // a package being present; it is not what this rule is about.
            var constraints = new List<string>(asmdef.defineConstraints ?? new string[0]);
            constraints.Remove("UNITY_INCLUDE_TESTS");

            Assert.IsNotEmpty(constraints,
                $"{name} has no define constraint, so in a project without the framework it " +
                "fails to compile instead of being skipped — and takes the project's build " +
                "with it.");

            foreach (string constraint in constraints)
            {
                bool defined = false;
                foreach (VersionDefine define in asmdef.versionDefines ?? new VersionDefine[0])
                    if (define.define == constraint && !string.IsNullOrEmpty(define.name))
                        defined = true;

                // A constraint nothing defines is worse than none: the adapter then never
                // compiles anywhere, silently.
                Assert.IsTrue(defined,
                    $"{name} is constrained on '{constraint}', which none of its own version " +
                    "defines ever sets.");
            }
        }

        [TestCase("DeskSimKit.Tests")]
        [TestCase("DeskSimKit.Adapters.InputSystem.Tests")]
        [TestCase("DeskSimKit.Adapters.Meta.Tests")]
        public void The_tests_are_not_pushed_into_a_project_that_did_not_ask(string name)
        {
            Assert.IsFalse(Load(name).autoReferenced);
        }

        [Test]
        public void The_export_ships_the_folder_the_kit_is_actually_in()
        {
            string folder = DeskSimKit.EditorTools.DeskSimKitMenu.PackageFolder();

            Assert.IsNotNull(folder, "The export could not find the kit's own folder.");
            Assert.AreEqual(Path.GetDirectoryName(PathOf("DeskSimKit"))?.Replace('\\', '/'), folder,
                "The export would ship a different folder from the one the runtime lives in.");
        }

        // ── Finding and reading ─────────────────────────────────────────────────

        private static string PathOf(string assembly)
        {
            foreach (string guid in AssetDatabase.FindAssets(assembly + " t:AssemblyDefinitionAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == assembly) return path;
            }

            Assert.Fail($"No assembly definition named '{assembly}' in the project.");
            return null;
        }

        private static string ResolveDiskPath(string assetPath)
        {
            var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            if (pkg == null) return assetPath;

            string relative = assetPath.Substring(pkg.assetPath.Length).TrimStart('/');
            return string.IsNullOrEmpty(relative)
                ? pkg.resolvedPath.Replace('\\', '/')
                : Path.Combine(pkg.resolvedPath, relative).Replace('\\', '/');
        }

        private static string FolderOf(string assembly)
            => Path.GetDirectoryName(ResolveDiskPath(PathOf(assembly)))?.Replace('\\', '/');

        private static Asmdef Load(string assembly)
        {
            var asmdef = JsonUtility.FromJson<Asmdef>(File.ReadAllText(ResolveDiskPath(PathOf(assembly))));

            Assert.AreEqual(assembly, asmdef.name,
                "The assembly's file name and its declared name have drifted apart.");
            return asmdef;
        }

        private static readonly Regex StringLiteral =
            new Regex("\"(\\\\.|[^\"\\\\])*\"", RegexOptions.Compiled);

        /// <summary>A line with its comments and the insides of its strings removed.</summary>
        private static string CodeOnly(string line, ref bool inBlockComment)
        {
            string text = StringLiteral.Replace(line, "\"\"");
            var code = new System.Text.StringBuilder();

            for (int i = 0; i < text.Length; i++)
            {
                bool pair = i + 1 < text.Length;

                if (inBlockComment)
                {
                    if (pair && text[i] == '*' && text[i + 1] == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }

                    continue;
                }

                if (pair && text[i] == '/' && text[i + 1] == '/') break;

                if (pair && text[i] == '/' && text[i + 1] == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }

                code.Append(text[i]);
            }

            return code.ToString();
        }
    }
}
