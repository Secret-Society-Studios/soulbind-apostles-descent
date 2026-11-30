using System.Collections.Generic;
using SoulBind.Managers;
using UnityEngine;

namespace SoulBind.UI
{
    /// <summary>
    /// The hit polish on the contact point of a Strike: a bright additive slash arc that sweeps across the
    /// target, and a burst of sparks that fly out with gravity. Both are pooled sprite renderers (nothing is
    /// created or destroyed per hit once the pool is warm) and billboard to the camera. TableEffects owns it.
    ///
    /// Timing, on purpose: the arc runs on REAL time, so it sweeps through the hit-stop freeze and the freeze
    /// frame shows a slash. The sparks run on SCALED time, so they hang in the air during the freeze (it slows
    /// time to 0.05) and burst out the moment time resumes. Both are visual only.
    /// </summary>
    public sealed class HitFx : MonoBehaviour
    {
        // Over the pieces and the slash (40, 41), under the name plates (50) so the HP bars stay readable.
        private const int ArcOrder = 42;
        private const int SparkOrder = 43;
        private const int MaxArcs = 6;
        private const int MaxSparks = 48;
        private const float ArcInSeconds = 0.08f;
        private const float ArcOutSeconds = 0.15f;
        private const float SparkGravity = 7f;     // world units per second squared
        private static readonly int[] SparkCount = { 3, 8, 18 }; // small, medium, large
        private static readonly float[] ArcLength = { 0f, 1.5f, 2.1f };

        private sealed class Arc
        {
            public SpriteRenderer Renderer;
            public float Age;          // real seconds
            public float BaseAngle;    // degrees, the arc's long axis on screen
            public float Length;
            public bool Active;
        }

        private sealed class Spark
        {
            public SpriteRenderer Renderer;
            public Vector3 Velocity;
            public Vector3 Down;       // gravity direction (the camera's down)
            public Color Color;
            public float Age;          // scaled seconds
            public float Life;
            public float Size;
            public bool Active;
        }

        private readonly List<Arc> _arcs = new List<Arc>(MaxArcs);
        private readonly List<Spark> _sparks = new List<Spark>(MaxSparks);
        private static Sprite _arcSprite;
        private static Material _additive;
        private static bool _triedMaterial;

        // Domain reload is off: the sprite and material are runtime objects that die with the play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _arcSprite = null;
            _additive = null;
            _triedMaterial = false;
        }

        public static HitFx Create(Transform parent)
        {
            var go = new GameObject("HitFx");
            go.transform.SetParent(parent, false);
            return go.AddComponent<HitFx>();
        }

        /// <summary>
        /// Starts the arc (medium and large only) and the sparks at a world contact point. direction is the
        /// attacker-to-target world direction. Skipped when UI animation is off.
        /// </summary>
        public void Burst(Vector3 contact, Vector3 direction, int tier)
        {
            Camera cam = Camera.main;
            if (cam == null || !GraphicsQuality.AnimateUi)
                return;
            tier = Mathf.Clamp(tier, 0, 2);
            Transform ct = cam.transform;

            // The attack direction as seen on screen, so the effect reads right whatever way the camera is turned.
            var screen = new Vector2(Vector3.Dot(direction, ct.right), Vector3.Dot(direction, ct.up));
            if (screen.sqrMagnitude < 0.0001f)
                screen = Vector2.right;
            screen.Normalize();

            // In front of the pieces, towards the camera.
            Vector3 point = contact - ct.forward * 0.5f;
            if (tier >= 1)
                StartArc(point, ct, screen, ArcLength[tier]);
            StartSparks(point, ct, screen, SparkCount[tier], tier == 2 ? 1.25f : 1f);
        }

        private void StartArc(Vector3 point, Transform cam, Vector2 screen, float length)
        {
            Arc arc = null;
            for (int i = 0; i < _arcs.Count; i++)
            {
                if (!_arcs[i].Active)
                {
                    arc = _arcs[i];
                    break;
                }
            }
            if (arc == null)
            {
                if (_arcs.Count >= MaxArcs)
                    return;
                arc = new Arc { Renderer = MakeRenderer("Arc", ArcOrder, ArcSprite()) };
                _arcs.Add(arc);
            }

            // The cut runs diagonally across the line of attack, like the older red slash.
            var across = new Vector2(-screen.y, screen.x);
            Vector2 axis = (across + screen * 0.6f).normalized;
            arc.BaseAngle = Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg - 90f; // the sprite's long axis is up
            arc.Length = length;
            arc.Age = 0f;
            arc.Active = true;

            // The crescent's belly faces the attacker, as if it were the trail of the blow.
            float rad = arc.BaseAngle * Mathf.Deg2Rad;
            var belly = new Vector2(-Mathf.Cos(rad), -Mathf.Sin(rad));
            arc.Renderer.flipX = Vector2.Dot(belly, screen) > 0f;
            arc.Renderer.transform.position = point;
            arc.Renderer.gameObject.SetActive(true);
            PlaceArc(arc, cam);
        }

        private void StartSparks(Vector3 point, Transform cam, Vector2 screen, int count, float speedScale)
        {
            float forward = Mathf.Atan2(screen.y, screen.x);
            for (int i = 0; i < count; i++)
            {
                Spark spark = null;
                for (int s = 0; s < _sparks.Count; s++)
                {
                    if (!_sparks[s].Active)
                    {
                        spark = _sparks[s];
                        break;
                    }
                }
                if (spark == null)
                {
                    if (_sparks.Count >= MaxSparks)
                        return;
                    spark = new Spark { Renderer = MakeRenderer("Spark", SparkOrder, MotionStyle.Glow) };
                    _sparks.Add(spark);
                }

                // Mostly thrown on past the target (away from the attacker), some in every direction.
                float angle = Random.value < 0.3f
                    ? Random.value * Mathf.PI * 2f
                    : forward + Random.Range(-1.7f, 1.7f);
                float speed = Random.Range(2.2f, 5.2f) * speedScale;
                spark.Velocity = cam.right * (Mathf.Cos(angle) * speed) + cam.up * (Mathf.Sin(angle) * speed);
                spark.Down = -cam.up;
                spark.Color = Color.Lerp(UiKit.GoldBright, UiKit.HitSpark, Random.value);
                spark.Age = 0f;
                spark.Life = Random.Range(0.35f, 0.6f);
                spark.Size = Random.Range(0.07f, 0.13f);
                spark.Active = true;

                Transform t = spark.Renderer.transform;
                t.position = point;
                t.rotation = cam.rotation;
                t.localScale = Vector3.one * spark.Size;
                spark.Renderer.color = spark.Color;
                spark.Renderer.gameObject.SetActive(true);
            }
        }

        private void Update()
        {
            Camera cam = Camera.main;
            float real = Time.unscaledDeltaTime;
            for (int i = 0; i < _arcs.Count; i++)
            {
                Arc arc = _arcs[i];
                if (!arc.Active)
                    continue;
                arc.Age += real;
                if (arc.Age >= ArcInSeconds + ArcOutSeconds || cam == null)
                {
                    arc.Active = false;
                    arc.Renderer.gameObject.SetActive(false); // back to rest, nothing left behind
                    continue;
                }
                PlaceArc(arc, cam.transform);
            }

            // Scaled time on purpose: hit-stop holds the sparks in the air.
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            for (int i = 0; i < _sparks.Count; i++)
            {
                Spark spark = _sparks[i];
                if (!spark.Active)
                    continue;
                spark.Age += dt;
                float k = spark.Age / spark.Life;
                if (k >= 1f)
                {
                    spark.Active = false;
                    spark.Renderer.gameObject.SetActive(false);
                    continue;
                }
                spark.Velocity += spark.Down * (SparkGravity * dt);
                Transform t = spark.Renderer.transform;
                t.position += spark.Velocity * dt;
                t.localScale = Vector3.one * (spark.Size * (1f - 0.6f * k));
                Color c = spark.Color;
                c.a = 1f - k * k; // bright most of the way, then gone
                spark.Renderer.color = c;
            }
        }

        // Sweeps in (grows and rotates to rest) then fades; always set from the age, so it ends exactly at rest.
        private void PlaceArc(Arc arc, Transform cam)
        {
            float age = arc.Age;
            float grow;
            float swing;
            float alpha;
            if (age < ArcInSeconds)
            {
                float k = MotionStyle.Out(age / ArcInSeconds);
                grow = Mathf.Lerp(0.35f, 1f, k);
                swing = Mathf.Lerp(35f, 0f, k);
                alpha = 1f;
            }
            else
            {
                float k = Mathf.Clamp01((age - ArcInSeconds) / ArcOutSeconds);
                grow = 1f + 0.08f * k;
                swing = 0f;
                alpha = (1f - k) * (1f - k);
            }

            // Reduce flashing: a dimmer, gold-only arc instead of a hot white one.
            bool soft = MotionStyle.ReduceFlashing;
            Color color = soft ? UiKit.Gold : Color.Lerp(UiKit.GoldBright, UiKit.HitSpark, 0.7f);
            color.a = alpha * (soft ? 0.45f : 1f);

            Transform t = arc.Renderer.transform;
            t.rotation = cam.rotation * Quaternion.Euler(0f, 0f, arc.BaseAngle + swing);
            t.localScale = new Vector3(arc.Length * 0.45f * grow, arc.Length * grow, 1f);
            arc.Renderer.color = color;
        }

        private SpriteRenderer MakeRenderer(string name, int order, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = order;
            Material material = Additive();
            if (material != null)
                r.sharedMaterial = material; // without it the default alpha-blended sprite still shows
            go.SetActive(false);
            return r;
        }

        // One shared additive material for every arc and spark.
        private static Material Additive()
        {
            if (_additive == null && !_triedMaterial)
            {
                _triedMaterial = true;
                Shader shader = Resources.Load<Shader>("Shaders/SpriteAdditive");
                if (shader != null && shader.isSupported)
                    _additive = new Material(shader) { name = "SpriteAdditive (shared)" };
            }
            return _additive;
        }

        // A white crescent, one unit tall, thick on its left side and tapering to points at the top and bottom.
        private static Sprite ArcSprite()
        {
            if (_arcSprite != null)
                return _arcSprite;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "SlashArc"
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float outer = Mathf.Sqrt(u * u + v * v);                      // inside this: the disc
                    float inner = Mathf.Sqrt((u - 0.55f) * (u - 0.55f) + v * v);  // outside this: the crescent
                    float a = Mathf.Min(Mathf.Clamp01((0.98f - outer) / 0.08f), Mathf.Clamp01((inner - 1f) / 0.08f));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _arcSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            return _arcSprite;
        }
    }
}
