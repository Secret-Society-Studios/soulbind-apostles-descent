using SoulBind.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulBind.UI
{
    internal static class PcControls
    {
        internal enum Action
        {
            MoveEast, MoveNorthEast, MoveNorthWest, MoveWest, MoveSouthWest, MoveSouthEast,
            PanLeft, PanRight, PanUp, PanDown, TurnLeft, TurnRight, Recenter, ZoomIn, ZoomOut,
        }

        private static readonly Key[] Defaults =
        {
            Key.D, Key.E, Key.W, Key.A, Key.Z, Key.X,
            Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow, Key.Q, Key.R, Key.C, Key.Equals, Key.Minus,
        };

        private static Key[] _bindings;

        internal static HexCoord MoveFromScreen(HexCoord origin, int direction, BoardView board, Camera camera)
        {
            if (camera == null || board == null)
                return origin.Neighbor(direction);

            // Match all six directions in the projected board plane so tilt doesn't skew the mapping.
            Vector3 worldCenter = board.transform.position;
            Vector2 center = camera.WorldToScreenPoint(worldCenter);
            Vector3 hexCenter = board.GetWorldPosition(origin);
            System.Span<Vector2> projected = stackalloc Vector2[HexCoord.DirectionCount];
            for (int i = 0; i < projected.Length; i++)
            {
                Vector3 offset = board.GetWorldPosition(origin.Neighbor(i)) - hexCenter;
                projected[i] = ((Vector2)camera.WorldToScreenPoint(worldCenter + offset) - center).normalized;
            }
            int east = 0;
            float closest = float.NegativeInfinity;
            for (int shift = 0; shift < projected.Length; shift++)
            {
                float alignment = 0f;
                for (int i = 0; i < projected.Length; i++)
                {
                    float angle = i * (Mathf.PI / 3f);
                    var desired = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    alignment += Vector2.Dot(projected[(shift + i) % projected.Length], desired);
                }
                if (alignment <= closest)
                    continue;
                closest = alignment;
                east = shift;
            }
            return origin.Neighbor((east + direction) % HexCoord.DirectionCount);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _bindings = null;
        }

        private static string Preference(int index) => "SoulBind.PcKey." + (Action)index;

        internal static Key Binding(Action action)
        {
            if (_bindings == null)
            {
                _bindings = new Key[Defaults.Length];
                for (int i = 0; i < Defaults.Length; i++)
                {
                    Key saved = (Key)PlayerPrefs.GetInt(Preference(i), (int)Defaults[i]);
                    _bindings[i] = CanBind(saved) ? saved : Defaults[i];
                }
            }
            return _bindings[(int)action];
        }

        internal static bool CanBind(Key key) => key > Key.None && key <= Key.F24 && key != Key.Escape
            && key != Key.Enter && key != Key.NumpadEnter && key != Key.Tab && key != Key.Space;

        internal static void Bind(Action action, Key key)
        {
            Key previous = Binding(action);
            if (!CanBind(key) || key == previous)
                return;
            int target = (int)action;
            int other = System.Array.IndexOf(_bindings, key);
            if (other >= 0)
            {
                _bindings[other] = previous;
                PlayerPrefs.SetInt(Preference(other), (int)previous);
            }
            _bindings[target] = key;
            PlayerPrefs.SetInt(Preference(target), (int)key);
            PlayerPrefs.Save();
        }

        internal static bool Pressed(Keyboard keyboard, Action action) => keyboard[Binding(action)].wasPressedThisFrame;
        internal static bool Held(Keyboard keyboard, Action action) => keyboard[Binding(action)].isPressed;

        internal static string Label(Action action)
        {
            Key key = Binding(action);
            return key switch
            {
                Key.LeftArrow => "Left", Key.RightArrow => "Right",
                Key.UpArrow => "Up", Key.DownArrow => "Down",
                _ => Keyboard.current != null ? Keyboard.current[key].displayName : key.ToString(),
            };
        }
    }
}
