using SoulBind.Core;
using SoulBind.Managers;
using SoulBind.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kit = SoulBind.UI.UiKit;

namespace SoulBind.UI
{
    /// <summary>
    /// The cutscene around a special card's moment (Sun, Moon, Emperor, World): black bars slide in top and
    /// bottom, the card's name and its caster appear on the lower bar, the camera moves in on the caster, and
    /// the HUD and hands fade out. The moment plays inside it, then everything eases back and the attack follows.
    /// Display only: it never touches the rules. MatchController creates it and drives Begin and End.
    /// </summary>
    public sealed class MatchCutscene : MonoBehaviour
    {
        private const int SortOrder = 300;          // above the HUD layers (100 to 160), under the menus and popups (500+)
        private const float BarShare = 0.12f;       // of the screen height, each
        private const float InSeconds = 0.6f; // user-tuned: 0.45, then 0.8, then a little faster
        private const float TitleFrom = 0.45f;      // the title starts to appear at this share of the bars

        /// <summary>True from Begin until the bars, the camera and the HUD are all back to normal.</summary>
        public static bool Active { get; private set; }

        // Off on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Active = false;

        /// <summary>No eases: Reduce motion or Low graphics. The bars and the camera simply cut.</summary>
        internal static bool Instant => MotionStyle.ReduceMotion || !GraphicsQuality.AnimateUi;

        /// <summary>The bars and the camera are fully in: the moment can start.</summary>
        public bool IsIn => Active && _target >= 1f && _bars >= 1f && CameraSettled;

        /// <summary>Nothing of the cutscene is left on screen and the camera is back.</summary>
        public bool IsOut => !Active;

        private struct Fade
        {
            public CanvasGroup Group;
            public float Original;
        }

        private RectTransform _topBar;
        private RectTransform _bottomBar;
        private CanvasGroup _titleGroup;
        private TMP_Text _title;
        private TMP_Text _caster;
        private GameObject _canvasObject;
        private Fade[] _fades = System.Array.Empty<Fade>();
        private bool _fadesFound;
        private MatchCamera _camera;
        private float _bars;     // 0 = gone, 1 = fully in
        private float _target;   // where the bars are heading

        /// <summary>Builds the (hidden) canvas under parent.</summary>
        public static MatchCutscene Create(Transform parent)
        {
            var go = new GameObject("MatchCutscene", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            MatchCutscene cutscene = go.AddComponent<MatchCutscene>();
            cutscene.Build(go);
            return cutscene;
        }

        private void Build(GameObject root)
        {
            _canvasObject = root;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // same as the HUD
            Kit.OnTop(root, SortOrder); // also the raycaster the blocker below needs

            // Takes every tap while the cutscene plays, so nothing behind it can be pressed.
            RectTransform blocker = Kit.Stretch(Kit.CreateRect("Blocker", root.transform));
            var blockImage = blocker.gameObject.AddComponent<Image>();
            blockImage.color = Color.clear;
            blockImage.raycastTarget = true;

            _topBar = Kit.CreateRect("Top Bar", root.transform);
            _bottomBar = Kit.CreateRect("Bottom Bar", root.transform);
            foreach (RectTransform bar in new[] { _topBar, _bottomBar })
            {
                var image = bar.gameObject.AddComponent<Image>();
                image.color = Color.black;
                image.raycastTarget = false;
            }

            // The title sits on the lower bar: the card's name big, its caster small under it.
            RectTransform titleRoot = Kit.CreateRect("Title", root.transform);
            titleRoot.anchorMin = Vector2.zero;
            titleRoot.anchorMax = new Vector2(1f, BarShare);
            titleRoot.offsetMin = titleRoot.offsetMax = Vector2.zero;
            _titleGroup = titleRoot.gameObject.AddComponent<CanvasGroup>();
            _titleGroup.blocksRaycasts = false;
            _title = Kit.Label(titleRoot, "Card Name", "", 40f, Kit.DisplayHeavy, Kit.Gold);
            _title.textWrappingMode = TextWrappingModes.NoWrap;
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 18f;
            _title.fontSizeMax = 40f;
            Anchor(_title.rectTransform, 0.36f, 0.96f);
            _caster = Kit.Label(titleRoot, "Caster", "", Kit.Readable(18f), Kit.Inter, Kit.Muted);
            _caster.textWrappingMode = TextWrappingModes.NoWrap;
            _caster.overflowMode = TextOverflowModes.Ellipsis;
            Anchor(_caster.rectTransform, 0.04f, 0.38f);

            ApplyBars();
            root.SetActive(false);
        }

        // Fills the width, between two heights of the parent (0 to 1).
        private static void Anchor(RectTransform rect, float bottom, float top)
        {
            rect.anchorMin = new Vector2(0f, bottom);
            rect.anchorMax = new Vector2(1f, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private bool CameraSettled => _camera == null || _camera.IsCutsceneSettled;

        /// <summary>Starts the cutscene on this card's caster. focus is the world point the camera moves in on.</summary>
        public void Begin(ArcanaId card, int casterId, Vector3 focus)
        {
            _title.text = CardCatalog.Get(card).Name.ToUpperInvariant();
            _caster.text = PlayerNames.Get(casterId);
            FindFades();
            Camera main = Camera.main;
            _camera = main != null ? main.GetComponent<MatchCamera>() : null;
            if (_camera != null)
                _camera.BeginCutsceneFocus(focus);

            Active = true;
            _canvasObject.SetActive(true);
            _target = 1f;
            if (Instant)
                _bars = 1f;
            ApplyBars();
        }

        /// <summary>Starts leaving: the bars slide out, the camera eases back and the HUD returns.</summary>
        public void End()
        {
            if (!Active)
                return;
            _target = 0f;
            if (_camera != null)
                _camera.EndCutsceneFocus();
            if (Instant)
                _bars = 0f;
            ApplyBars();
        }

        /// <summary>
        /// Safety reset: gone this frame, camera released at once. For a Strike that ran out of time, the end
        /// of a Strike or a match, so the screen can never stay letterboxed or hidden.
        /// </summary>
        public void ForceOff()
        {
            if (!Active)
                return;
            _target = 0f;
            _bars = 0f;
            if (_camera != null)
                _camera.ResetCutsceneFocus();
            Hide();
        }

        private void Update()
        {
            if (!Active)
                return;
            float seconds = Instant ? 0f : MotionStyle.Seconds(InSeconds);
            float step = seconds > 0f ? Mathf.Min(Time.unscaledDeltaTime, 0.05f) / seconds : 1f;
            _bars = Mathf.MoveTowards(_bars, _target, step);
            ApplyBars();
            // Gone once the bars are out and the camera is back (a missing camera never holds it).
            if (_target <= 0f && _bars <= 0f && CameraSettled)
                Hide();
        }

        // Bars, title and the faded HUD for the current progress.
        private void ApplyBars()
        {
            float eased = MotionStyle.InOut(_bars);
            // Anchors give the 12% bars at any aspect ratio.
            _topBar.anchorMin = new Vector2(0f, 1f - BarShare * eased);
            _topBar.anchorMax = Vector2.one;
            _bottomBar.anchorMin = Vector2.zero;
            _bottomBar.anchorMax = new Vector2(1f, BarShare * eased);
            _topBar.offsetMin = _topBar.offsetMax = Vector2.zero;
            _bottomBar.offsetMin = _bottomBar.offsetMax = Vector2.zero;
            _titleGroup.alpha = Mathf.Clamp01((_bars - TitleFrom) / (1f - TitleFrom));
            for (int i = 0; i < _fades.Length; i++)
            {
                if (_fades[i].Group != null)
                    _fades[i].Group.alpha = _fades[i].Original * (1f - eased);
            }
        }

        private void Hide()
        {
            Active = false;
            RestoreFades();
            if (_canvasObject != null)
                _canvasObject.SetActive(false);
        }

        // The HUD, the hands and both piles fade with CanvasGroups, found once.
        private void FindFades()
        {
            if (_fadesFound)
                return;
            _fadesFound = true;
            var list = new System.Collections.Generic.List<Fade>(4);
            AddFade(list, FindAnyObjectByType<MatchHud>());
            AddFade(list, FindAnyObjectByType<TableHandsView>());
            AddFade(list, FindAnyObjectByType<DrawPileView>());
            AddFade(list, FindAnyObjectByType<DiscardPileView>());
            _fades = list.ToArray();
        }

        private static void AddFade(System.Collections.Generic.List<Fade> list, Component part)
        {
            if (part == null)
                return;
            CanvasGroup group = part.GetComponent<CanvasGroup>();
            if (group == null)
                group = part.gameObject.AddComponent<CanvasGroup>();
            // A part under another part already fades with it, and fading it twice would square the fade.
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Group != null && part.transform.IsChildOf(list[i].Group.transform))
                    return;
            }
            list.Add(new Fade { Group = group, Original = group.alpha });
        }

        private void RestoreFades()
        {
            for (int i = 0; i < _fades.Length; i++)
            {
                if (_fades[i].Group != null)
                    _fades[i].Group.alpha = _fades[i].Original;
            }
        }

        private void OnDisable()
        {
            if (Active)
                ForceOff();
        }

        private void OnDestroy()
        {
            Active = false;
            RestoreFades();
        }
    }
}
