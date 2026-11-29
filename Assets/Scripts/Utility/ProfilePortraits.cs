using System.Collections.Generic;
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

        // Unity keeps statics between Plays when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Cache.Clear();
            _arcana = null;
        }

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

        /// <summary>True when id is one of the listed portraits.</summary>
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
                return IsKnown(id) ? id : DefaultId;
            }
            set
            {
                PlayerPrefs.SetString(SaveKey, IsKnown(value) ? value : DefaultId);
                PlayerPrefs.Save();
            }
        }

        /// <summary>The sprite for an id, cached. An unknown or missing one falls back to the default, then to null.</summary>
        public static Sprite Load(string id)
        {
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
    }
}
