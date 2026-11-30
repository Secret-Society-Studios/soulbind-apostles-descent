using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SoulBind.EditorTools
{
    /// <summary>
    /// Many textures are imported as Sprite (Multiple) but hold one sprite. Their sprite fileID is
    /// a generated number that changes if the sprite is re-sliced or renamed, which breaks every
    /// slot pointing at it. Single mode always uses fileID 21300000, so this tool switches such
    /// textures to Single and rewrites the references in text-serialized assets to match.
    ///
    /// Always run the dry run first. Save open scenes before running the real conversion.
    /// </summary>
    public static class ConvertSingleSprites
    {
        const long SingleSpriteFileId = 21300000;
        static readonly string[] RefExtensions = { "*.asset", "*.prefab", "*.unity", "*.mat", "*.anim", "*.controller", "*.spriteatlas" };

        class Entry
        {
            public string path, guid;
            public long oldId;
        }

        [MenuItem("SoulBind/Assets/Convert Single-Sprite Multiples (DRY RUN)")]
        static void DryRun() { Run(false); }

        [MenuItem("SoulBind/Assets/Convert Single-Sprite Multiples")]
        static void Convert()
        {
            if (!EditorUtility.DisplayDialog("Convert Single-Sprite Multiples",
                    "Switches every one-sprite Multiple texture to Single and rewrites references to fileID 21300000.\nSave open scenes first. Run the DRY RUN item beforehand.", "Convert", "Cancel"))
                return;
            Run(true);
        }

        static void Run(bool apply)
        {
            var entries = new List<Entry>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null || importer.textureType != TextureImporterType.Sprite
                    || importer.spriteImportMode != SpriteImportMode.Multiple) continue;

                var sprites = new List<UnityEngine.Object>();
                foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
                    if (o is Sprite) sprites.Add(o);
                if (sprites.Count != 1) continue;

                string g; long id;
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprites[0], out g, out id)) continue;
                entries.Add(new Entry { path = path, guid = guid, oldId = id });
            }

            var files = new List<string>();
            foreach (string ext in RefExtensions)
                files.AddRange(Directory.GetFiles("Assets", ext, SearchOption.AllDirectories));

            var sb = new StringBuilder();
            int refCount = 0;
            var edits = new Dictionary<string, string>();
            foreach (string f in files)
            {
                string text = File.ReadAllText(f);
                string updated = text;
                foreach (Entry e in entries)
                {
                    string from = "fileID: " + e.oldId + ", guid: " + e.guid;
                    if (updated.IndexOf(from, StringComparison.Ordinal) < 0) continue;
                    int count = (updated.Length - updated.Replace(from, "").Length) / from.Length;
                    refCount += count;
                    sb.AppendLine("  " + f.Replace((char)92, '/') + ": " + count + " x " + e.path);
                    updated = updated.Replace(from, "fileID: " + SingleSpriteFileId + ", guid: " + e.guid);
                }
                if (updated != text) edits[f] = updated;
            }

            Debug.Log("[Convert Single-Sprite Multiples] " + (apply ? "APPLY" : "DRY RUN") + ": "
                + entries.Count + " texture(s), " + refCount + " reference(s) in " + edits.Count + " file(s).\n"
                + sb);
            if (!apply) return;

            // Rewrite the text first, then switch the importers, so no asset is ever read while
            // its references point at an id that no longer exists.
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var kv in edits) File.WriteAllText(kv.Key, kv.Value);
                foreach (Entry e in entries)
                {
                    var importer = (TextureImporter)AssetImporter.GetAtPath(e.path);
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Debug.Log("[Convert Single-Sprite Multiples] Done. Run SoulBind > Assets > Validate Library References to check.");
        }
    }
}
