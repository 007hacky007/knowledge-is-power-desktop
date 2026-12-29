// Button hints for keyboard players. The game shows PS4 pad glyphs (Cross_Button, Circle_Button...)
// on NGUI UITexture and uGUI Image / RawImage. While no gamepad is connected each of
// them is swapped for a keycap naming the mapped key; with a gamepad the original is put back.
// The keycaps are PNGs that pipeline/glyphs.py draws into the Unity project
// (Assets/Port/Resources/KipKeyGlyphs/<glyph name>.png, see pipeline/glyphs.json); no PS4 asset
// is patched. A glyph without a keycap file is left alone.

using System.Collections.Generic;
using UnityEngine;

namespace KipPort
{
    public sealed class PortKeyHints : MonoBehaviour
    {
        public const string ResourceDir = "KipKeyGlyphs/";
        public static bool Enabled = true;

        // glyph name -> keycap resource name (same name when the table in glyphs.json has it)
        static readonly HashSet<string> Names = new HashSet<string>
        {
            "Cross_Button", "Circle_Button", "Square_Button", "Triangle_Button", "Options_Button", "L1_Button", "R1_Button",
        };

        static PortKeyHints s_instance;
        readonly Dictionary<string, Texture2D> m_tex = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, Sprite> m_sprites = new Dictionary<string, Sprite>();
        readonly Dictionary<Object, Object> m_original = new Dictionary<Object, Object>();
        float m_next;
        bool m_keyboard = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Ensure()
        {
            if ((object)s_instance != null || Application.isBatchMode)
                return;
            var go = new GameObject("PortKeyHints") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<PortKeyHints>();
        }

        void OnDestroy()
        {
            if (s_instance == this)
                s_instance = null;
        }

        public static bool GamepadConnected()
        {
            foreach (string n in UnityEngine.Input.GetJoystickNames())
                if (!string.IsNullOrEmpty(n))
                    return true;
            return false;
        }

        void Update()
        {
            if (Time.unscaledTime < m_next)
                return;
            m_next = Time.unscaledTime + 0.2f;
            m_keyboard = Enabled && PortPadKeyboard.Enabled && !GamepadConnected();
            foreach (var t in FindObjectsByType<UITexture>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Texture n = Swap(t, t.mainTexture);
                if (n != t.mainTexture)
                    t.mainTexture = n;
            }
            foreach (var i in FindObjectsByType<UnityEngine.UI.Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Sprite n = Swap(i, i.sprite);
                if (n != i.sprite)
                    i.sprite = n;
            }
            foreach (var r in FindObjectsByType<UnityEngine.UI.RawImage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Texture n = Swap(r, r.texture);
                if (n != r.texture)
                    r.texture = n;
            }
        }

        // Returns what the component should show now.
        T Swap<T>(Object owner, T current) where T : Object
        {
            if (current == null)
                return current;
            m_original.TryGetValue(owner, out Object orig);
            bool isCap = orig != null && current != orig && current.name.StartsWith("KipKeyCap ");
            if (isCap)
                return m_keyboard ? current : (T)orig;
            if (!m_keyboard || !Names.Contains(current.name))
                return current;
            T cap = Cap<T>(current.name);
            if (cap == null)
                return current;
            m_original[owner] = current;
            return cap;
        }

        T Cap<T>(string glyph) where T : Object
        {
            if (!m_tex.TryGetValue(glyph, out Texture2D tex))
            {
                Texture2D src = Resources.Load<Texture2D>(ResourceDir + glyph);
                tex = null;
                if (src != null)
                {
                    // Object.Instantiate fails on a texture that is not readable; copy on the GPU instead
                    tex = new Texture2D(src.width, src.height, src.format, src.mipmapCount > 1);
                    Graphics.CopyTexture(src, tex);
                }
                if (tex != null)
                    tex.name = "KipKeyCap " + glyph;
                m_tex[glyph] = tex;
            }
            if (tex == null)
                return null;
            if (typeof(T) == typeof(Sprite))
            {
                if (!m_sprites.TryGetValue(glyph, out Sprite sp))
                {
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    sp.name = tex.name;
                    m_sprites[glyph] = sp;
                }
                return sp as T;
            }
            return tex as T;
        }
    }
}
