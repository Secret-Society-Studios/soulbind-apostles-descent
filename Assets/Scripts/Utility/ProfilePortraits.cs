using System.Collections.Generic;
using System.IO;
using SoulBind.Core;
using UnityEngine;

namespace SoulBind.Utility
{
    /// <summary>
    /// The profile pictures a player can pick on the main menu, and the one this device has saved.
    /// Cosmetic and local only: it is not sent to other players and the rules never read it.
    /// The sprites live in Resources/ProfilePortraits, one file per id.
    /// </summary>
    public static class ProfilePortraits
    {
        public const string DefaultId = "apostle";
        /// <summary>The player's own uploaded photo. Only this device has the file, so it is never shown to others.</summary>
        public const string CustomId = "custom";
        public const int CustomSize = 256;
        private const string SaveKey = "SoulBind.Portrait";
        private const string Folder = "ProfilePortraits/";

        public readonly struct Entry
        {
            public readonly string Id;
            public readonly string Name;

            public Entry(string id, string name)
            {
                Id = id;
                Name = name;
            }
        }

        public static readonly Entry[] Apostles =
        {
            new Entry("apostle", "Apostle"),
            new Entry("apostle_red", "Red Apostle"),
            new Entry("apostle_blue", "Blue Apostle"),
            new Entry("apostle_green", "Green Apostle"),
            new Entry("apostle_gold", "Gold Apostle"),
            new Entry("apostle_violet", "Violet Apostle"),
            new Entry("apostle_orange", "Orange Apostle"),
            new Entry("apostle_corrupted", "Corrupted"),
            new Entry("apostle_severe", "Severe"),
        };

        // In ArcanaId order, so index i is the card (ArcanaId)i and its name comes from the catalog.
        private static readonly string[] ArcanaIds =
        {
            "card_the_fool", "card_the_magician", "card_high_priestess", "card_empress", "card_the_emperor",
            "card_the_hierophant", "card_the_lovers", "card_the_chariot", "card_strength", "card_hermit",
            "card_wheel_of_fortune", "card_justice", "card_hanged_man", "card_death", "card_temperance",
            "card_devil", "card_the_tower", "card_the_star", "card_moon", "card_the_sun",
            "card_judgement", "card_the_world",
        };

        private static Entry[] _arcana;
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static Sprite _customSprite; // the saved photo
        private static Sprite _draftSprite;  // an upload that is not saved yet

        // Unity keeps statics between Plays when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Cache.Clear();
            _arcana = null;
            _customSprite = null;
            _draftSprite = null;
        }

        // Saved photo and the not-yet-saved upload. The draft has its own file so Cancel can leave the saved one alone.
        private static string CustomPath => Path.Combine(Application.persistentDataPath, "profile_custom.png");
        private static string DraftPath => Path.Combine(Application.persistentDataPath, "profile_custom_draft.png");

        /// <summary>True when a saved photo file exists on this device.</summary>
        public static bool HasCustom => File.Exists(CustomPath);

        /// <summary>True when an upload is waiting for Save.</summary>
        public static bool HasDraft => File.Exists(DraftPath);

        /// <summary>The Arcana portraits, named after their cards. Built on first use (the catalog is code, not Unity).</summary>
        public static Entry[] Arcana
        {
            get
            {
                if (_arcana == null)
                {
                    var list = new Entry[ArcanaIds.Length];
                    for (int i = 0; i < list.Length; i++)
                        list[i] = new Entry(ArcanaIds[i], CardCatalog.Get((ArcanaId)i).Name);
                    _arcana = list;
                }
                return _arcana;
            }
        }

        /// <summary>True when id is a built-in portrait. "custom" is not: only its owner has the file.</summary>
        public static bool IsKnown(string id)
        {
            if (string.IsNullOrEmpty(id))
                return false;
            foreach (Entry entry in Apostles)
                if (entry.Id == id)
                    return true;
            foreach (Entry entry in Arcana)
                if (entry.Id == id)
                    return true;
            return false;
        }

        /// <summary>The display name for an id, or the default's name when it is unknown.</summary>
        public static string NameOf(string id)
        {
            if (id == CustomId)
                return "Your photo";
            foreach (Entry entry in Apostles)
                if (entry.Id == id)
                    return entry.Name;
            foreach (Entry entry in Arcana)
                if (entry.Id == id)
                    return entry.Name;
            return Apostles[0].Name;
        }

        /// <summary>The saved portrait id. An id that was removed since it was saved falls back to the default.</summary>
        public static string Selected
        {
            get
            {
                string id = PlayerPrefs.GetString(SaveKey, DefaultId);
                if (id == CustomId)
                    return HasCustom ? CustomId : DefaultId; // file lost: fall back like a removed id
                return IsKnown(id) ? id : DefaultId;
            }
            set
            {
                bool ok = IsKnown(value) || (value == CustomId && HasCustom);
                PlayerPrefs.SetString(SaveKey, ok ? value : DefaultId);
                PlayerPrefs.Save();
            }
        }

        /// <summary>The sprite for an id, cached. An unknown or missing one falls back to the default, then to null.</summary>
        public static Sprite Load(string id)
        {
            if (id == CustomId)
            {
                Sprite own = LoadCustom(false);
                return own != null ? own : Load(DefaultId);
            }
            if (!IsKnown(id))
                id = DefaultId;
            if (Cache.TryGetValue(id, out Sprite cached) && cached != null)
                return cached;
            Sprite sprite = Resources.Load<Sprite>(Folder + id);
            if (sprite == null && id != DefaultId)
                sprite = Resources.Load<Sprite>(Folder + DefaultId);
            if (sprite != null)
                Cache[id] = sprite; // a miss is not cached, so a file added later is still found
            return sprite;
        }

        // ---------- Custom photo ----------

        /// <summary>
        /// The photo sprite, cached. With draft set, an upload waiting for Save is used first, then the saved one.
        /// Null if there is no readable file (callers then fall back to the default portrait).
        /// </summary>
        public static Sprite LoadCustom(bool draft)
        {
            if (draft && HasDraft)
            {
                if (_draftSprite == null)
                    _draftSprite = ReadSprite(DraftPath);
                if (_draftSprite != null)
                    return _draftSprite;
            }
            if (_customSprite == null)
                _customSprite = ReadSprite(CustomPath);
            return _customSprite;
        }

        /// <summary>
        /// Turns the picked file into a 256 px square and stores it as the draft, leaving the saved photo alone.
        /// Returns false (draft unchanged) if the file cannot be read as an image.
        /// </summary>
        public static bool StageCustom(string sourcePath)
        {
            Texture2D square = ImagePicker.LoadSquare(sourcePath, CustomSize);
            if (square == null)
                return false;
            try
            {
                File.WriteAllBytes(DraftPath, square.EncodeToPNG());
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Profile picture could not be stored: " + e.Message);
                return false;
            }
            finally
            {
                Object.Destroy(square);
            }
            Release(ref _draftSprite); // the next LoadCustom(true) reads the new file
            return true;
        }

        /// <summary>Makes the draft the saved photo. Does nothing when there is no draft.</summary>
        public static void CommitCustom()
        {
            if (!HasDraft)
                return;
            try
            {
                File.Copy(DraftPath, CustomPath, true);
                File.Delete(DraftPath);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Profile picture could not be saved: " + e.Message);
                return;
            }
            Release(ref _draftSprite);
            Release(ref _customSprite); // so the new photo is read, not the old sprite
        }

        /// <summary>Drops an upload that was not saved. The saved photo stays.</summary>
        public static void DiscardDraft()
        {
            Release(ref _draftSprite);
            try
            {
                if (File.Exists(DraftPath))
                    File.Delete(DraftPath);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Profile picture draft could not be removed: " + e.Message);
            }
        }

        private static Sprite ReadSprite(string path)
        {
            if (!File.Exists(path))
                return null;
            try
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(File.ReadAllBytes(path), false))
                {
                    Object.Destroy(texture);
                    return null;
                }
                texture.filterMode = FilterMode.Bilinear;
                return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 100f);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Profile picture could not be read: " + e.Message);
                return null;
            }
        }

        // A sprite made at runtime owns its texture, so both go, or repeated uploads would leak memory.
        private static void Release(ref Sprite sprite)
        {
            if (sprite != null)
            {
                Texture2D texture = sprite.texture;
                Object.Destroy(sprite);
                Object.Destroy(texture);
            }
            sprite = null;
        }
    }
}
