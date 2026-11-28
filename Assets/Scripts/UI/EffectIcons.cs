using UnityEngine;

namespace SoulBind.UI
{
    /// <summary>
    /// Small pixel-art icons for the card effects (sword, heart, cross, arrows, clock), drawn in code so
    /// they need no art slot. White shapes with a dark 1 px outline, made once and cached.
    /// </summary>
    internal static class EffectIcons
    {
        private const int Size = 16;
        private static readonly Color32 OutlineColor = new Color32(20, 14, 30, 255);
        private static readonly Color32 FillColor = new Color32(255, 255, 255, 255);

        // Indexed by ArcanaEffect. The Clock slot is never asked for: The World previews as an attack.
        private static readonly Sprite[] Cache = new Sprite[6];

        // Domain reload is off, so sprites from a previous play session must not linger.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            for (int i = 0; i < Cache.Length; i++)
                Cache[i] = null;
        }

        /// <summary>The icon for an effect, built on first use. 16 x 16 pixels, one world unit tall.</summary>
        internal static Sprite Get(ArcanaEffect effect)
        {
            int index = (int)effect;
            if (index < 0 || index >= Cache.Length)
                return null;
            if (Cache[index] == null)
                Cache[index] = Build(effect);
            return Cache[index];
        }

        // Rows run top to bottom, '#' is a white pixel.
        private static readonly string[] Heart =
        {
            "................",
            "................",
            "..#####..#####..",
            ".##############.",
            ".##############.",
            ".##############.",
            "..############..",
            "...##########...",
            "....########....",
            ".....######.....",
            "......####......",
            ".......##.......",
            "................",
            "................",
            "................",
            "................",
        };

        private static readonly string[] Cross =
        {
            "................",
            "................",
            "......####......",
            "......####......",
            "......####......",
            "......####......",
            "..############..",
            "..############..",
            "..############..",
            "..############..",
            "......####......",
            "......####......",
            "......####......",
            "......####......",
            "................",
            "................",
        };

        private static readonly string[] ArrowUp =
        {
            "................",
            ".......##.......",
            "......####......",
            ".....######.....",
            "....########....",
            "...##########...",
            "..############..",
            "......####......",
            "......####......",
            "......####......",
            "......####......",
            "......####......",
            "......####......",
            "................",
            "................",
            "................",
        };

        // A blade running up and to the right, a cross guard and a short handle.
        private static readonly string[] Sword =
        {
            // Every row must be exactly 16 wide. Blade top right to centre, guard across it, handle and
            // pommel down to the bottom left.
            "................",
            ".............##.",
            "............###.",
            "...........###..",
            "..........###...",
            ".........###....",
            "........###.....",
            "...#...###......",
            "....#.###.......",
            ".....###........",
            "....###.........",
            "...##..#........",
            "..##............",
            ".##.............",
            "................",
            "................",
        };

        private static Sprite Build(ArcanaEffect effect)
        {
            var solid = new bool[Size * Size]; // index = y * Size + x, y = 0 is the bottom row
            switch (effect)
            {
                case ArcanaEffect.Slash: Stamp(solid, Sword, false); break;
                case ArcanaEffect.Heal: Stamp(solid, Heart, false); break;
                case ArcanaEffect.Purify: Stamp(solid, Cross, false); break;
                case ArcanaEffect.Buff: Stamp(solid, ArrowUp, false); break;
                case ArcanaEffect.Debuff: Stamp(solid, ArrowUp, true); break;
                default: Stamp(solid, ArrowUp, false); break; // Buff, and a safe fallback for anything else
            }

            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    int i = y * Size + x;
                    if (solid[i])
                        pixels[i] = FillColor;
                    else if (TouchesSolid(solid, x, y))
                        pixels[i] = OutlineColor;
                    // else stays transparent
                }
            }

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "EffectIcon " + effect
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }

        private static void Stamp(bool[] solid, string[] rows, bool flipVertical)
        {
            for (int row = 0; row < Size; row++)
            {
                string line = rows[row];
                int y = flipVertical ? row : Size - 1 - row;
                for (int x = 0; x < Size && x < line.Length; x++)
                {
                    if (line[x] == '#')
                        solid[y * Size + x] = true;
                }
            }
        }

        private static bool TouchesSolid(bool[] solid, int x, int y)
        {
            return (x > 0 && solid[y * Size + x - 1])
                || (x < Size - 1 && solid[y * Size + x + 1])
                || (y > 0 && solid[(y - 1) * Size + x])
                || (y < Size - 1 && solid[(y + 1) * Size + x]);
        }
    }
}
