using System.Collections.Generic;
using System.IO;
using System.Text;
using SoulBind.Managers;
using UnityEditor;
using UnityEngine;

namespace SoulBind.EditorTools
{
    /// <summary>
    /// SoulBind > Audio > Validate Narrator Library: compares Docs/narrator-takes.csv with
    /// Resources/NarratorLibrary.asset and logs what does not line up. It changes nothing.
    /// </summary>
    public static class NarratorLibraryValidator
    {
        [MenuItem("SoulBind/Audio/Validate Narrator Library")]
        private static void Validate()
        {
            var library = AssetDatabase.LoadAssetAtPath<NarratorLibrary>("Assets/Resources/NarratorLibrary.asset");
            if (library == null)
            {
                Debug.LogError("Validate Narrator Library: no library at Assets/Resources/NarratorLibrary.asset");
                return;
            }
            string csvPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "narrator-takes.csv"));
            if (!File.Exists(csvPath))
            {
                Debug.LogError("Validate Narrator Library: missing " + csvPath);
                return;
            }

            var report = new StringBuilder();

            // 1. CSV rows with a line id whose clip file is missing.
            int rows = 0, missingFiles = 0, badIds = 0;
            var csvClips = new HashSet<AudioClip>();
            List<List<string>> table = NarratorLibraryTools.ParseCsv(File.ReadAllText(csvPath));
            for (int r = 1; r < table.Count; r++)
            {
                List<string> row = table[r];
                if (row.Count < 3 || row[2].Trim().Length == 0)
                    continue;
                rows++;
                string voice = row[0].Trim().ToLowerInvariant();
                string file = row[1].Trim();
                if (!int.TryParse(row[2].Trim(), out int id) || !NarratorLibrary.TryFromScriptId(id, out NarratorLine _))
                {
                    badIds++;
                    report.AppendLine("  unknown line id '" + row[2].Trim() + "' for " + file);
                    continue;
                }
                if (NarratorLibraryTools.VoiceFolder(voice) == null)
                {
                    report.AppendLine("  unknown voice '" + voice + "' for " + file);
                    continue;
                }
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(NarratorLibraryTools.ClipPath(voice, file));
                if (clip == null)
                {
                    missingFiles++;
                    report.AppendLine("  missing clip file: " + NarratorLibraryTools.ClipPath(voice, file));
                }
                else
                    csvClips.Add(clip);
            }

            // 2. Library entries with a missing (null) clip, and 3. lines with no clip in either voice.
            var so = new SerializedObject(library);
            SerializedProperty list = so.FindProperty("lines");
            int emptySlots = 0;
            var covered = new HashSet<int>();
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                int line = entry.FindPropertyRelative("line").intValue;
                foreach (string voice in new[] { "normal", "raspy" })
                {
                    SerializedProperty clips = entry.FindPropertyRelative(voice);
                    for (int c = 0; c < clips.arraySize; c++)
                    {
                        if (clips.GetArrayElementAtIndex(c).objectReferenceValue == null)
                        {
                            emptySlots++;
                            report.AppendLine("  library entry with no clip: " + (NarratorLine)line + " (" + voice + " #" + c + ")");
                        }
                        else
                            covered.Add(line);
                    }
                }
            }

            int silent = 0;
            foreach (NarratorLine line in System.Enum.GetValues(typeof(NarratorLine)))
            {
                if (!covered.Contains((int)line))
                {
                    silent++;
                    report.AppendLine("  line with no clip in either voice: " + line);
                }
            }

            string summary = "Validate Narrator Library: " + rows + " CSV rows with a line id, "
                + missingFiles + " missing clip files, " + badIds + " bad ids, "
                + emptySlots + " empty library slots, " + silent + " lines with no clip in either voice.";
            if (missingFiles + badIds + emptySlots + silent == 0)
                Debug.Log(summary);
            else
                Debug.LogWarning(summary + "\n" + report);
        }
    }
}
