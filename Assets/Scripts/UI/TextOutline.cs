using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SoulBind.UI
{
    /// <summary>
    /// A dark outline for one label, made of 8 plain copies of its text shifted around it, placed just behind
    /// it in the hierarchy. TMP's own outline does nothing on the fonts we build at runtime (their material has
    /// no outline), and a uGUI Outline ignores TMP, so the copies are the only way that shows. The copies are
    /// siblings of the label, so a CanvasGroup fade on the parent fades them along with it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TextOutline : MonoBehaviour
    {
        private const int CopyCount = 8;
        private const string CopyName = "TextOutlineCopy"; // how styling code recognises a copy
        private static readonly Regex Tags = new Regex("<[^>]*>", RegexOptions.Compiled);

        // The 8 directions as unit steps; scaled by the distance so the diagonals reach as far as the sides.
        private static readonly Vector2[] Directions =
        {
            new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(-1f, 1f),
            new Vector2(-1f, 0f), new Vector2(-1f, -1f), new Vector2(0f, -1f), new Vector2(1f, -1f)
        };

        private TMP_Text _source;
        private readonly TextMeshProUGUI[] _copies = new TextMeshProUGUI[CopyCount];
        private Color _color;
        private float _distance;
        private bool _dead; // Remove was called; Destroy only takes effect at the end of the frame

        // What the copies last matched, so LateUpdate can tell when something changed.
        private bool _synced;
        private string _text;
        private TMP_FontAsset _font;
        private float _size, _sizeMin, _sizeMax, _spacing, _alpha;
        private bool _autoSize, _enabled, _maskable;
        private FontStyles _style;
        private TextAlignmentOptions _alignment;
        private TextWrappingModes _wrapping;
        private TextOverflowModes _overflow;
        private Vector2 _anchorMin, _anchorMax, _pivot, _sizeDelta, _anchoredPosition, _rectSize;
        private Vector4 _margin;
        private int _siblingIndex;

        /// <summary>
        /// Gives the label an outline. Calling it again on the same label only updates the colour and distance.
        /// </summary>
        public static TextOutline Add(TMP_Text text, Color color, float distance = 2f)
        {
            if (text == null)
                return null;
            TextOutline outline = text.GetComponent<TextOutline>();
            if (outline == null || outline._dead)
            {
                outline = text.gameObject.AddComponent<TextOutline>();
                outline._source = text;
                outline.BuildCopies();
            }
            outline._color = color;
            outline._distance = distance;
            outline._synced = false; // re-sync with the new colour and distance
            return outline;
        }

        /// <summary>Takes the outline off a label (a button that stopped being a primary one).</summary>
        public static void Remove(TMP_Text text)
        {
            if (text == null)
                return;
            TextOutline outline = text.GetComponent<TextOutline>();
            if (outline == null || outline._dead)
                return;
            outline._dead = true;
            outline.DestroyCopies();
            Destroy(outline);
        }

        /// <summary>True for the dark copies, so styling code can leave them alone.</summary>
        public static bool IsCopy(TMP_Text text) => text != null && text.gameObject.name == CopyName;

        /// <summary>
        /// The real label under a button or panel. Plain GetComponentInChildren would return an outline copy,
        /// since the copies sit before the label in the hierarchy.
        /// </summary>
        public static TMP_Text FindLabel(Component root)
        {
            if (root == null)
                return null;
            Transform parent = root.transform;
            for (int i = 0; i < parent.childCount; i++)
            {
                TMP_Text direct = parent.GetChild(i).GetComponent<TMP_Text>();
                if (direct != null && !IsCopy(direct))
                    return direct;
            }
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                if (!IsCopy(text))
                    return text;
            return null;
        }

        private void BuildCopies()
        {
            Transform parent = _source.transform.parent;
            if (parent == null)
                return;
            for (int i = 0; i < CopyCount; i++)
            {
                var go = new GameObject(CopyName, typeof(RectTransform), typeof(CanvasRenderer));
                go.layer = _source.gameObject.layer;
                go.transform.SetParent(parent, false);
                // A layout group on the parent must not give the copies a row of their own.
                go.AddComponent<LayoutElement>().ignoreLayout = true;
                TextMeshProUGUI copy = go.AddComponent<TextMeshProUGUI>();
                copy.raycastTarget = false;
                copy.richText = false; // plain dark text: the real label carries the colours
                _copies[i] = copy;
            }
            Reorder();
        }

        // Puts the copies directly before the label, so they draw behind it. The label's index is read again
        // for every copy: moving a copy that already sits before the label shifts the label down one, and
        // inserting at the label's old index would then put that copy after it, on top of the text. Once a
        // sibling was inserted ahead of the label (the HUD's SevereGlow is), every copy ended up on top and
        // the number showed as a dark blob.
        private void Reorder()
        {
            Transform label = _source.transform;
            for (int i = 0; i < CopyCount; i++)
            {
                if (_copies[i] == null)
                    continue;
                Transform copy = _copies[i].transform;
                int labelIndex = label.GetSiblingIndex();
                int copyIndex = copy.GetSiblingIndex();
                copy.SetSiblingIndex(copyIndex < labelIndex ? labelIndex - 1 : labelIndex);
            }
            _siblingIndex = label.GetSiblingIndex();
        }

        private void OnEnable() => SetCopiesActive(true);

        private void OnDisable()
        {
            SetCopiesActive(false);
            _synced = false; // whatever changed while hidden is picked up when it shows again
        }

        private void OnDestroy() => DestroyCopies();

        private void SetCopiesActive(bool active)
        {
            for (int i = 0; i < CopyCount; i++)
                if (_copies[i] != null)
                    _copies[i].gameObject.SetActive(active);
        }

        private void DestroyCopies()
        {
            for (int i = 0; i < CopyCount; i++)
            {
                if (_copies[i] != null)
                    Destroy(_copies[i].gameObject);
                _copies[i] = null;
            }
        }

        // Runs after the other scripts changed the label this frame, and does nothing when nothing changed.
        private void LateUpdate()
        {
            if (_source == null || _dead || _copies[0] == null)
                return;
            RectTransform rect = _source.rectTransform;
            if (_synced && !Changed(rect))
                return;
            Sync(rect);
        }

        private bool Changed(RectTransform rect)
        {
            return _source.enabled != _enabled
                || _source.color.a != _alpha
                || _source.fontSize != _size
                || _source.font != _font
                || _source.alignment != _alignment
                || _source.fontStyle != _style
                || _source.textWrappingMode != _wrapping
                || _source.overflowMode != _overflow
                || _source.enableAutoSizing != _autoSize
                || _source.fontSizeMin != _sizeMin
                || _source.fontSizeMax != _sizeMax
                || _source.characterSpacing != _spacing
                || _source.maskable != _maskable
                || _source.margin != _margin
                || rect.anchorMin != _anchorMin
                || rect.anchorMax != _anchorMax
                || rect.pivot != _pivot
                || rect.sizeDelta != _sizeDelta
                || rect.anchoredPosition != _anchoredPosition
                || rect.rect.size != _rectSize
                || _source.transform.GetSiblingIndex() != _siblingIndex
                || !string.Equals(_source.text, _text);
        }

        private void Sync(RectTransform rect)
        {
            if (_source.transform.GetSiblingIndex() != _siblingIndex)
                Reorder();

            _enabled = _source.enabled;
            _alpha = _source.color.a;
            _size = _source.fontSize;
            _font = _source.font;
            _alignment = _source.alignment;
            _style = _source.fontStyle;
            _wrapping = _source.textWrappingMode;
            _overflow = _source.overflowMode;
            _autoSize = _source.enableAutoSizing;
            _sizeMin = _source.fontSizeMin;
            _sizeMax = _source.fontSizeMax;
            _spacing = _source.characterSpacing;
            _maskable = _source.maskable;
            _margin = _source.margin;
            _anchorMin = rect.anchorMin;
            _anchorMax = rect.anchorMax;
            _pivot = rect.pivot;
            _sizeDelta = rect.sizeDelta;
            _anchoredPosition = rect.anchoredPosition;
            _rectSize = rect.rect.size;
            _text = _source.text;
            string plain = Tags.Replace(_text, string.Empty);

            Color tint = _color;
            tint.a *= _alpha;
            for (int i = 0; i < CopyCount; i++)
            {
                TextMeshProUGUI copy = _copies[i];
                if (copy == null)
                    continue;
                copy.enabled = _enabled;
                copy.font = _font;
                copy.fontStyle = _style;
                copy.alignment = _alignment;
                copy.textWrappingMode = _wrapping;
                copy.overflowMode = _overflow;
                copy.enableAutoSizing = _autoSize;
                copy.fontSizeMin = _sizeMin;
                copy.fontSizeMax = _sizeMax;
                copy.fontSize = _size;
                copy.characterSpacing = _spacing;
                copy.maskable = _maskable;
                copy.margin = _margin;
                copy.color = tint;
                copy.text = plain;

                RectTransform copyRect = copy.rectTransform;
                copyRect.anchorMin = _anchorMin;
                copyRect.anchorMax = _anchorMax;
                copyRect.pivot = _pivot;
                copyRect.sizeDelta = _sizeDelta;
                copyRect.anchoredPosition = _anchoredPosition + Directions[i] * _distance;
                copyRect.localScale = rect.localScale;
                copyRect.localRotation = rect.localRotation;
            }
            _synced = true;
        }
    }
}
