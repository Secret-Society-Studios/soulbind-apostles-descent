using System.Collections.Generic;
using System.IO;
using System.Text;
using SoulBind.Managers;
using UnityEditor;
using UnityEngine;

namespace SoulBind.EditorTools
{
    /// <summary>
    /// SoulBind > Rebuild Narrator Library: fills Resources/NarratorLibrary.asset from the recordings in
    /// Assets/Audio/Narrator/Normal and Raspy, using Docs/narrator-takes.csv (voice, file, line id).
    /// A voice with new takes for a line replaces that voice's old clips; a voice without any keeps
    /// what it had until it is re-recorded. Safe to run again: the same CSV gives the same result.
    /// </summary>
    public static class NarratorLibraryTools
    {
        private const string LibraryPath = "Assets/Resources/NarratorLibrary.asset";
        private const string AudioRoot = "Assets/Audio/Narrator/";

        /// <summary>
        /// The folder name for a voice id from the CSV. Spelled out so it still works on a
        /// case-sensitive file system, where "normal" and "Normal" are different folders.
        /// </summary>
        internal static string VoiceFolder(string voice)
        {
            return voice == "normal" ? "Normal" : voice == "raspy" ? "Raspy" : null;
        }

        internal static string ClipPath(string voice, string file)
        {
            return AudioRoot + VoiceFolder(voice) + "/" + file;
        }

        [MenuItem("SoulBind/Rebuild Narrator Library")]
        private static void Rebuild()
        {
            var library = AssetDatabase.LoadAssetAtPath<NarratorLibrary>(LibraryPath);
            if (library == null)
            {
                Debug.LogError("Rebuild Narrator Library: no library at " + LibraryPath);
                return;
            }
            string csvPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "narrator-takes.csv"));
            if (!File.Exists(csvPath))
            {
                Debug.LogError("Rebuild Narrator Library: missing " + csvPath);
                return;
            }

            // New takes: line -> clips, per voice.
            var newNormal = new Dictionary<NarratorLine, List<AudioClip>>();
            var newRaspy = new Dictionary<NarratorLine, List<AudioClip>>();
            var problems = new StringBuilder();
            int rows = 0;

            List<List<string>> table = ParseCsv(File.ReadAllText(csvPath));
            for (int r = 1; r < table.Count; r++) // row 0 is the header
            {
                List<string> row = table[r];
                if (row.Count < 3)
                    continue;
                string voice = row[0].Trim().ToLowerInvariant();
                string file = row[1].Trim();
                string idText = row[2].Trim();
                if (idText.Length == 0)
                    continue; // placeholders without a script line are skipped on purpose

                if (!int.TryParse(idText, out int id) || !NarratorLibrary.TryFromScriptId(id, out NarratorLine line))
                {
                    problems.AppendLine("unknown line id '" + idText + "' for " + file);
                    continue;
                }
                if (voice != "normal" && voice != "raspy")
                {
                    problems.AppendLine("unknown voice '" + voice + "' for " + file);
                    continue;
                }
                string path = ClipPath(voice, file);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null)
                {
                    problems.AppendLine("missing clip " + path);
                    continue;
                }

                Dictionary<NarratorLine, List<AudioClip>> target = voice == "normal" ? newNormal : newRaspy;
                if (!target.TryGetValue(line, out List<AudioClip> clips))
                {
                    clips = new List<AudioClip>();
                    target[line] = clips;
                }
                if (!clips.Contains(clip))
                    clips.Add(clip);
                rows++;
            }

            var so = new SerializedObject(library);
            SerializedProperty list = so.FindProperty("lines");

            // The old entries, by line, so the voices without new takes keep them.
            var oldNormal = new Dictionary<NarratorLine, AudioClip[]>();
            var oldRaspy = new Dictionary<NarratorLine, AudioClip[]>();
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                var line = (NarratorLine)entry.FindPropertyRelative("line").intValue;
                oldNormal[line] = ReadClips(entry.FindPropertyRelative("normal"));
                oldRaspy[line] = ReadClips(entry.FindPropertyRelative("raspy"));
            }

            // One entry for every line, in enum order, so the asset reads the same on every run.
            var summary = new StringBuilder();
            int bothNew = 0, onlyOld = 0, none = 0;
            var lineValues = (NarratorLine[])System.Enum.GetValues(typeof(NarratorLine));
            System.Array.Sort(lineValues, (a, b) => ((int)a).CompareTo((int)b));
            list.arraySize = lineValues.Length;
            for (int i = 0; i < lineValues.Length; i++)
            {
                NarratorLine line = lineValues[i];
                AudioClip[] normal = Pick(newNormal, oldNormal, line, out bool normalNew);
                AudioClip[] raspy = Pick(newRaspy, oldRaspy, line, out bool raspyNew);

                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("line").intValue = (int)line;
                WriteClips(entry.FindPropertyRelative("normal"), normal);
                WriteClips(entry.FindPropertyRelative("raspy"), raspy);

                if (normalNew || raspyNew)
                    bothNew++;
                else if (normal.Length > 0 || raspy.Length > 0)
                {
                    onlyOld++;
                    summary.AppendLine("  old clips only: " + line);
                }
                else
                {
                    none++;
                    summary.AppendLine("  no clip at all: " + line);
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();

            Debug.Log("Rebuild Narrator Library: " + rows + " takes read. Lines with new takes: " + bothNew
                + " (normal " + newNormal.Count + ", raspy " + newRaspy.Count + "). Lines with old clips only: "
                + onlyOld + ". Lines with no clip: " + none + ".\n" + summary);
            if (problems.Length > 0)
                Debug.LogWarning("Rebuild Narrator Library: problems\n" + problems);
        }

        // New takes if this voice has any, otherwise the clips it already had.
        private static AudioClip[] Pick(Dictionary<NarratorLine, List<AudioClip>> fresh,
            Dictionary<NarratorLine, AudioClip[]> old, NarratorLine line, out bool isNew)
        {
            if (fresh.TryGetValue(line, out List<AudioClip> clips) && clips.Count > 0)
            {
                isNew = true;
                return clips.ToArray();
            }
            isNew = false;
            return old.TryGetValue(line, out AudioClip[] before) && before != null ? before : new AudioClip[0];
        }

        private static AudioClip[] ReadClips(SerializedProperty array)
        {
            var clips = new List<AudioClip>();
            for (int i = 0; i < array.arraySize; i++)
            {
                var clip = array.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip;
                if (clip != null)
                    clips.Add(clip);
            }
            return clips.ToArray();
        }

        private static void WriteClips(SerializedProperty array, AudioClip[] clips)
        {
            array.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        }

        // Quoted CSV: values may hold commas, doubled quotes and a leading byte order mark.
        internal static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var value = new StringBuilder();
            bool quoted = false;
            if (text.Length > 0 && text[0] == '﻿')
                text = text.Substring(1);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            value.Append('"');
                            i++;
                        }
                        else
                            quoted = false;
                    }
                    else
                        value.Append(c);
                    continue;
                }
                if (c == '"')
                    quoted = true;
                else if (c == ',')
                {
                    row.Add(value.ToString());
                    value.Clear();
                }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                        i++;
                    row.Add(value.ToString());
                    value.Clear();
                    if (row.Count > 1 || row[0].Length > 0)
                        rows.Add(row);
                    row = new List<string>();
                }
                else
                    value.Append(c);
            }
            if (value.Length > 0 || row.Count > 0)
            {
                row.Add(value.ToString());
                rows.Add(row);
            }
            return rows;
        }
    }
}
