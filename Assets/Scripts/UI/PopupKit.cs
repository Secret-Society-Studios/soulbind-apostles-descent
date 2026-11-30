using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    /// <summary>
    /// One builder for modal boxes, so every popup has the same scrim, the same title style, the same
    /// tap-outside-to-close and an optional X. Before this each popup copied about 15 lines and the titles
    /// drifted apart (28, 30 and 32 point, different heights).
    /// </summary>
    public static class PopupKit
    {
        /// <summary>The dimmed cover (inactive callers switch it on and off) and the panel drawn on it.</summary>
        public readonly struct Popup
        {
            public readonly GameObject Cover;
            public readonly RectTransform Panel;

            public Popup(GameObject cover, RectTransform panel)
            {
                Cover = cover;
                Panel = panel;
            }
        }

        /// <summary>Height of the shared title row; content below it starts at TitleBottom.</summary>
        public const float TitleBottom = 70f;

        private const float TitleTop = 22f;
        private const float TitleHeight = 44f;
        private const float CloseSize = 48f;

        /// <summary>
        /// Builds the cover and a panel of the given size, centred on the 1280 x 720 design frame.
        /// The cover is left active; the caller hides it once its contents are built.
        /// </summary>
        /// <param name="onClose">Run by the outside tap and by the X. Null means the popup can't be dismissed that way.</param>
        /// <param name="showClose">Adds an X at the panel's top-right corner (48 design px, a fair thumb target).</param>
        public static Popup Create(RectTransform root, string name, string title, Vector2 size, System.Action onClose,
            bool closeOnOutsideTap = true, bool showClose = false)
        {
            RectTransform cover = Kit.Stretch(Kit.CreateRect(name, root));
            Image dim = cover.gameObject.AddComponent<Image>();
            dim.color = Kit.Scrim;
            if (closeOnOutsideTap)
            {
                Button outside = cover.gameObject.AddComponent<Button>();
                outside.transition = Selectable.Transition.None;
                if (onClose != null)
                    outside.onClick.AddListener(() => onClose());
            }

            RectTransform frame = Kit.CreateFrame(cover, "Frame");
            RectTransform panel = Kit.Box(frame, "Panel", Kit.Panel, Kit.GoldLine, 14f, 2f);
            // Same bevelled frame art as the Settings panel; without art the drawn line stays.
            Kit.UseFrame(panel);
            Kit.At(panel, (1280f - size.x) * 0.5f, (720f - size.y) * 0.5f, size.x, size.y);
            // A click on the panel would bubble up to the cover's Button and close the popup, so the
            // panel takes its own clicks with a Button that does nothing.
            panel.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

            if (!string.IsNullOrEmpty(title))
            {
                TMP_Text label = Kit.Label(panel, "Title", title, 30f, Kit.Display, Kit.Title);
                Kit.At(label.rectTransform, 0f, TitleTop, size.x, TitleHeight);
            }

            if (showClose && onClose != null)
            {
                TMP_Text close = Kit.Button(panel, "Close", "X", Kit.ButtonStyle.Ghost, () => onClose(), 20f, 8f);
                Kit.At((RectTransform)close.transform.parent, size.x - CloseSize - 12f, 12f, CloseSize, CloseSize);
            }
            return new Popup(cover.gameObject, panel);
        }
    }
}
