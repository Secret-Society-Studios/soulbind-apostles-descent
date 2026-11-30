using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SoulBind.EditorTools
{
    /// <summary>
    /// Finds asset references in the Resources libraries (UiSkin, CardArtLibrary, SoundLibrary ...)
    /// whose GUID has no .meta under Assets/ or Packages/. A dangling GUID loads as a null slot,
    /// so the game silently falls back to drawn shapes and nobody notices. Also runs as a build
    /// warning so a broken slot shows up before a release.
    /// </summary>
    public class ValidateLibraryReferences : IPreprocessBuildWithReport
    {
        static readonly Regex GuidRef = new Regex("guid: ([0-9a-f]{32})", RegexOptions.Compiled);

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            Run();
        }

        [MenuItem("SoulBind/Assets/Validate Library References")]
        static void Menu()
        {
            int n = Run();
            Debug.Log(n == 0
                ? "[Validate Library References] No dangling GUIDs in Assets/Resources/*.asset."
                : "[Validate Library References] " + n + " dangling reference(s), see warnings above.");
        }

        static int Run()
        {
            if (!Directory.Exists("Assets/Resources")) return 0;

            var known = new HashSet<string>();
            foreach (string root in new[] { "Assets", "Packages" })
            {
                if (!Directory.Exists(root)) continue;
                foreach (string meta in Directory.EnumerateFiles(root, "*.meta", SearchOption.AllDirectories))
                {
                    // The first "guid:" line of a .meta is the asset's own GUID.
                    foreach (string line in File.ReadLines(meta))
                    {
                        if (line.StartsWith("guid: "))
                        {
                            known.Add(line.Substring(6).Trim());
                            break;
                        }
                    }
                }
            }
            // Built-in Unity resources use these fixed GUIDs.
            known.Add("0000000000000000f000000000000000");
            known.Add("0000000000000000e000000000000000");

            int bad = 0;
            foreach (string file in Directory.EnumerateFiles("Assets/Resources", "*.asset", SearchOption.TopDirectoryOnly))
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    foreach (Match m in GuidRef.Matches(lines[i]))
                    {
                        if (known.Contains(m.Groups[1].Value)) continue;
                        bad++;
                        Debug.LogWarning("[Validate Library References] " + file.Replace((char)92, '/')
                            + " line " + (i + 1) + ": GUID " + m.Groups[1].Value
                            + " has no asset. Line: " + lines[i].Trim());
                    }
                }
            }
            return bad;
        }
    }
}
