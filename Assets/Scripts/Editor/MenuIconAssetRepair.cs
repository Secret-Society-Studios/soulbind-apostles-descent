using System;
using UnityEditor;
using UnityEngine;

namespace SoulBind.Editor
{
    // Resolve actual imported objects rather than assuming a sprite's local file ID.
    [InitializeOnLoad]
    internal static class MenuIconAssetRepair
    {
        private const string VersionKey = "SoulBind.MenuIconAssetRepair.v1";
        private static readonly string[] Fields = {
            "menuAvatarIcon", "menuCollectionIcon", "menuSettingsIcon",
            "gameChatIcon", "gameRecenterIcon", "gameMenuIcon", "gameBanner"
        };
        private static readonly string[] Paths = {
            "MainMenu/Icons/avatar_icon", "MainMenu/Icons/collection_icon", "MainMenu/Icons/settings_icon",
            "InGame/chat_icon", "InGame/re-center_icon", "InGame/menu_icon", "InGame/announcement_banner"
        };

        static MenuIconAssetRepair() { EditorApplication.delayCall += RepairWhenReady; }

        private static void RepairWhenReady()
        {
            if (SessionState.GetBool(VersionKey, false)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += RepairWhenReady;
                return;
            }
            Repair();
        }

        [MenuItem("SoulBind/Repair Menu Icon Assets")]
        public static void Repair()
        {
            var skin = AssetDatabase.LoadAssetAtPath<SoulBind.UI.UiSkin>("Assets/Resources/UiSkin.asset");
            if (skin == null) throw new InvalidOperationException("UiSkin asset is missing.");
            var serialized = new SerializedObject(skin);
            for (int i = 0; i < Paths.Length; i++)
            {
                string path = "Assets/Art/UI/" + Paths[i] + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing icon: " + path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) throw new InvalidOperationException("Icon did not import as Sprite: " + path);
                serialized.FindProperty(Fields[i]).objectReferenceValue = sprite;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
            SessionState.SetBool(VersionKey, true);
            Debug.Log("SoulBind: imported and assigned all 7 menu/icon assets successfully.");
        }
    }
}
