using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SoulBind.EditorTools
{
    /// <summary>
    /// Import rules kept in code, so every machine and every fresh clone gets the same audio and
    /// texture memory budget without anybody running a menu.
    ///
    /// Bump <see cref="Version"/> whenever a rule changes. Unity then reimports every asset this
    /// postprocessor handles the next time the Editor regains focus.
    ///
    /// The rules only change the importer in memory during the import (no SaveAndReimport), so
    /// they cannot cause a reimport loop. They touch nothing outside Assets/Audio and Assets/Art.
    /// </summary>
    public class ImportRules : AssetPostprocessor
    {
        // Bumped from the previous value of 0 so the first run reimports everything once.
        const int Version = 4; // 4: app icons no mipmaps, Spawn frames ASTC on Android. 3: rock diffuse = Default texture with mips, tiles Point, card fronts trilinear+mips

        public override uint GetVersion() { return (uint)Version; }

        // ------------------------------------------------------------------ audio

        const string AudioRoot = "Assets/Audio/";
        const string MusicFolder = "Assets/Audio/Music/";
        const string NarratorFolder = "Assets/Audio/Narrator/";

        // Music: long tracks stream from disk so they cost almost no RAM. Stereo stays, it is the
        // one place players notice.
        const float MusicQuality = 0.7f;

        // A music file under this size is a short loop. Streaming a short loop can leave a tiny
        // gap at the loop point and costs a disk read for little gain, so it stays in memory
        // (compressed, a few hundred KB).
        const long MusicStreamMinBytes = 5L * 1024 * 1024;

        // Narrator: speech does not need stereo or 48 kHz. Mono 32 kHz at quality 0.5 is
        // transparent for a voice and roughly a quarter of the decoded size.
        const float NarratorQuality = 0.5f;
        const uint NarratorSampleRate = 32000;

        // SFX: we cannot read a clip's length during preprocess, so the file size stands in for
        // it. Small files are short one-shots (decode once, play with no latency). Bigger files
        // stay compressed in memory.
        const long SfxDecompressMaxBytes = 200L * 1024;
        const float SfxQuality = 0.7f;

        const string AndroidPlatform = "Android";

        void OnPreprocessAudio()
        {
            string path = assetPath;
            if (!path.StartsWith(AudioRoot, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (AudioImporter)assetImporter;
            long bytes = FileSize(path);

            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;

            if (path.StartsWith(MusicFolder, StringComparison.OrdinalIgnoreCase))
            {
                importer.forceToMono = false;
                s.quality = MusicQuality;
                s.loadType = bytes >= MusicStreamMinBytes
                    ? AudioClipLoadType.Streaming
                    : AudioClipLoadType.CompressedInMemory;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            }
            else if (path.StartsWith(NarratorFolder, StringComparison.OrdinalIgnoreCase))
            {
                importer.forceToMono = true;
                s.quality = NarratorQuality;
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                s.sampleRateOverride = NarratorSampleRate;
            }
            else
            {
                importer.forceToMono = true;
                s.quality = SfxQuality;
                s.loadType = bytes <= SfxDecompressMaxBytes
                    ? AudioClipLoadType.DecompressOnLoad
                    : AudioClipLoadType.CompressedInMemory;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            }

            importer.defaultSampleSettings = s;
            // Same settings for Android, written as an explicit override so the intent is visible
            // in the .meta and the main target never silently differs from the default.
            importer.SetOverrideSampleSettings(AndroidPlatform, s);
        }

        static long FileSize(string assetPath)
        {
            try
            {
                var fi = new FileInfo(assetPath);
                return fi.Exists ? fi.Length : 0;
            }
            catch (Exception) { return 0; }
        }

        // ---------------------------------------------------------------- textures

        // Compression for large painted art. ASTC 6x6 is about 3.6 bits per pixel and is
        // supported by every Android 8+ GPU we target (min API 26).
        const TextureImporterFormat AndroidFormat = TextureImporterFormat.ASTC_6x6;

        // Pixel art this small stays uncompressed: block compression smears single-pixel
        // detail, and the memory is tiny anyway.
        const int PixelArtMaxSourceSize = 128;

        // Android Max Size per group. Every value is larger than the size the art is ever
        // drawn at on a phone, so nothing visibly softens.
        const int CardMaxSize = 1024;      // card fronts are drawn at about 280 px tall
        const int MenuBackgroundMaxSize = 2048; // blurred and dimmed, so ASTC artifacts never show
        const int WorldMaxSize = 1024;     // rocks, map and models (painted, so ASTC is fine)
        const int TileMaxSize = 512;       // special tiles: pixel art, uncompressed (see below)
        const int PortraitMaxSize = 256;
        const string TilesFolder = "Assets/Art/Tilesets/";

        // The spawn effect frames are soft glows (thousands of colours in the middle frames), so
        // ASTC suits them. The aura, death and clock strips are real pixel art (10 to 70 colours,
        // most pixels equal their neighbour), so they stay uncompressed: see Docs/TechPlan.md.
        const string SpawnFolder = "Assets/Art/Animations/Spawn/";
        const int SpawnMaxSize = 1024;     // frames are 300x720, so this never downsizes them

        // Launcher icons are only source art for the Player Settings icon, never drawn in game.
        const string IconFolder = "Assets/Art/Icon/";

        const string CardsFolder = "Assets/Art/Sprites/Cards/";
        const string MenuBackgroundFile = "Assets/Art/UI/MainMenu/menu_background.png";
        const string PortraitsFolder = "Assets/Art/Sprites/UI/Portraits/";
        static readonly string[] WorldFolders =
        {
            "Assets/Art/Tilesets/",
            "Assets/Art/Map/",
            "Assets/Art/Models/",
        };

        const string RockTexturesFolder = "Assets/Art/Map/Edgeborder/textures/";
        const string CardFrontsFolder = "Assets/Art/Sprites/Cards/Fronts/";

        void OnPreprocessTexture()
        {
            ApplyGeneralRules();
            int maxSize = AndroidMaxSizeFor(assetPath);
            if (maxSize <= 0) return;

            var importer = (TextureImporter)assetImporter;

            // Read the source size from the PNG header (the importer API for it is internal).
            int w, h;
            PngSize(assetPath, out w, out h);

            // Only the Android block is changed. The Default and Standalone settings, the
            // sprite mode, pivot and filter are left exactly as the artist set them.
            TextureImporterPlatformSettings ts = importer.GetPlatformTextureSettings(AndroidPlatform);
            ts.name = AndroidPlatform;
            ts.overridden = true;

            if (assetPath.StartsWith(TilesFolder, StringComparison.OrdinalIgnoreCase))
            {
                // The special tiles are upscaled pixel art (nearly every pixel equals its neighbour).
                // Block compression would smear their hard edges, so they stay uncompressed and are
                // only capped in size: they are drawn far smaller than 512 px on a phone.
                ts.maxTextureSize = TileMaxSize;
                ts.format = TextureImporterFormat.RGBA32;
                ts.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (w > 0 && h > 0 && w <= PixelArtMaxSourceSize && h <= PixelArtMaxSourceSize)
            {
                ts.maxTextureSize = Mathf.Max(PixelArtMaxSourceSize, ts.maxTextureSize);
                ts.format = TextureImporterFormat.RGBA32;
                ts.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else
            {
                ts.maxTextureSize = maxSize;
                ts.format = AndroidFormat;
                ts.textureCompression = TextureImporterCompression.Compressed;
                ts.compressionQuality = 50;
            }

            importer.SetPlatformTextureSettings(ts);
        }

        /// <summary>Importer-wide rules (not per platform): type, filter and mipmaps.</summary>
        void ApplyGeneralRules()
        {
            var importer = (TextureImporter)assetImporter;
            string path = assetPath;

            if (path.StartsWith(RockTexturesFolder, StringComparison.OrdinalIgnoreCase))
            {
                // Materials sample these as 3D textures. Sprite type has no mipmaps, so rocks
                // shimmer at a distance, and nothing in the project uses them as sprites.
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
            }
            else if (path.StartsWith(IconFolder, StringComparison.OrdinalIgnoreCase))
            {
                // Mipmaps only cost memory here: nothing draws these icons at a distance.
                importer.mipmapEnabled = false;
            }
            else if (path.StartsWith(TilesFolder, StringComparison.OrdinalIgnoreCase))
            {
                // Upscaled pixel art: keep hard edges.
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
            }
            else if (path.StartsWith(CardFrontsFolder, StringComparison.OrdinalIgnoreCase))
            {
                // Painted card art shrinks a lot in the hand, so every front gets the same
                // trilinear + mipmap setup (three cards used to differ).
                importer.filterMode = FilterMode.Trilinear;
                importer.mipmapEnabled = true;
            }
        }

        static void PngSize(string path, out int w, out int h)
        {
            w = 0; h = 0;
            try
            {
                using (var fs = File.OpenRead(path))
                {
                    var b = new byte[24];
                    if (fs.Read(b, 0, 24) < 24 || b[1] != (byte)'P' || b[2] != (byte)'N' || b[3] != (byte)'G') return;
                    w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
                    h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
                }
            }
            catch (Exception) { /* unknown size: treated as large art */ }
        }

        /// <summary>Android Max Size for a path, or 0 when no rule covers it.</summary>
        static int AndroidMaxSizeFor(string path)
        {
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                && !path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) return 0;

            if (path.StartsWith(CardsFolder, StringComparison.OrdinalIgnoreCase)) return CardMaxSize;
            if (path.StartsWith(SpawnFolder, StringComparison.OrdinalIgnoreCase)) return SpawnMaxSize;
            if (string.Equals(path, MenuBackgroundFile, StringComparison.OrdinalIgnoreCase)) return MenuBackgroundMaxSize;
            if (path.StartsWith(PortraitsFolder, StringComparison.OrdinalIgnoreCase)) return PortraitMaxSize;
            foreach (string folder in WorldFolders)
                if (path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) return WorldMaxSize;
            return 0;
        }

        // -------------------------------------------------------------------- menu

        // Manual fallback. Normally the version bump above is enough.
        [MenuItem("SoulBind/Assets/Reapply Import Rules")]
        static void ReapplyImportRules()
        {
            const ImportAssetOptions options = ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate;
            AssetDatabase.StartAssetEditing();
            try
            {
                AssetDatabase.ImportAsset("Assets/Audio", options);
                AssetDatabase.ImportAsset("Assets/Art", options);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[ImportRules] Reimported Assets/Audio and Assets/Art.");
        }
    }
}
