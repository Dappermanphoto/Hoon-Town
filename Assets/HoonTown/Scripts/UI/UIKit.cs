using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HoonTown
{
    /// <summary>Something on screen the player can tap. The game does its own hit-testing, so no EventSystem is needed.</summary>
    public class UIButton
    {
        public RectTransform rt;
        public Action onClick;
        public bool enabled = true;
    }

    /// <summary>Small helpers for building the interface in code: colours, fonts, generated sprites, placement.</summary>
    public static class UIKit
    {
        public static readonly Color Ink = Mats.Hex("#14202b"), Steel = Mats.Hex("#23313b"), Paper = Mats.Hex("#f4efe4"), Card = Mats.Hex("#fbf7ee");
        public static readonly Color Paper2 = Mats.Hex("#e9e2d2"), Signal = Mats.Hex("#ff5a1f"), Coin = Mats.Hex("#f2bd1d"), Ok = Mats.Hex("#2e9b62");
        public static readonly Color Bad = Mats.Hex("#c8261c"), Muted = Mats.Hex("#5a6772"), Mist = Mats.Hex("#b9c4cc");

        public static Font display, body;
        public static Sprite round, circle, ring;
        static bool ready;

        public static void Init()
        {
            if (ready && round != null) return;    // sprites can be gone if Unity kept the scripts loaded between plays
            ready = true;
            display = Resources.Load<Font>("HoonTown/Fonts/SairaCondensed-Bold");
            body = Resources.Load<Font>("HoonTown/Fonts/Saira-Medium");
            if (display == null) display = Font.CreateDynamicFontFromOSFont("Arial", 32);
            if (body == null) body = display;
            round = MakeSprite(64, 18, (x, y) => RoundedBox(x, y, 64f, 16f));
            circle = MakeSprite(96, 0, (x, y) => Mathf.Clamp01(47f - Dist(x, y, 48f)));
            ring = MakeSprite(128, 0, (x, y) => Mathf.Clamp01(63f - Dist(x, y, 64f)) * Mathf.Clamp01(Dist(x, y, 64f) - 44f));
        }

        static float Dist(int x, int y, float c) { float dx = x + 0.5f - c, dy = y + 0.5f - c; return Mathf.Sqrt(dx * dx + dy * dy); }

        static float RoundedBox(int x, int y, float size, float radius)
        {
            float px = Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius), py = Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius);
            float outside = Mathf.Sqrt(Mathf.Max(px, 0f) * Mathf.Max(px, 0f) + Mathf.Max(py, 0f) * Mathf.Max(py, 0f));
            return Mathf.Clamp01(radius - outside + 0.5f);
        }

        static Sprite MakeSprite(int size, int border, Func<int, int, float> alpha)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(alpha(x, y))));
            tex.SetPixels32(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // ---------- building blocks ----------
        public static RectTransform Node(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>A rounded rectangle in one colour.</summary>
        public static Image Plate(Transform parent, Color color, string name = "Plate")
        {
            Image img = Node(name, parent).gameObject.AddComponent<Image>();
            img.sprite = round; img.type = Image.Type.Sliced; img.color = color; img.raycastTarget = false;
            return img;
        }

        public static Image Shape(Transform parent, Sprite sprite, Color color, string name = "Shape")
        {
            Image img = Node(name, parent).gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool heading = true)
        {
            Text t = Node("Label", parent).gameObject.AddComponent<Text>();
            t.font = heading ? display : body;
            t.text = text; t.fontSize = size; t.color = color; t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false; t.supportRichText = false;
            return t;
        }

        /// <summary>A plate with a darker rim, like an enamel sign. Returns the inner face.</summary>
        public static RectTransform Framed(Transform parent, Color face, out RectTransform outer, string name = "Framed")
        {
            Image rim = Plate(parent, Ink, name);
            outer = rim.rectTransform;
            Image inner = Plate(outer, face, "Face");
            Fill(inner.rectTransform, 3f, 3f, 3f, 5f);
            return inner.rectTransform;
        }

        // ---------- placement (canvas units; the canvas is always 720 units tall) ----------
        /// <summary>Position from the parent's top-left corner. y grows downward.</summary>
        public static void Box(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Position from the parent's top-right corner.</summary>
        public static void BoxRight(RectTransform rt, float fromRight, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-fromRight, -y); rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Position from the parent's bottom-left corner.</summary>
        public static void BoxBottom(RectTransform rt, float x, float fromBottom, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f); rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, fromBottom); rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Centred in the parent.</summary>
        public static void Center(RectTransform rt, float w, float h, float dx = 0f, float dy = 0f)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(dx, dy); rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Stretch to the parent, with margins.</summary>
        public static void Fill(RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        /// <summary>A framed, labelled button. Registered in "list" so the UI can hit-test it.</summary>
        public static UIButton Button(Transform parent, List<UIButton> list, string label, Color face, float x, float y, float w, float h, Action onClick, int fontSize = 24, bool enabled = true)
        {
            RectTransform outer;
            RectTransform inner = Framed(parent, enabled ? face : Paper2, out outer, "Button " + label);
            Box(outer, x, y, w, h);
            Text t = Label(inner, label.ToUpperInvariant(), fontSize, enabled ? (face == Bad ? Color.white : Ink) : Muted, TextAnchor.MiddleCenter);
            Fill(t.rectTransform, 6f, 0f, 6f, 0f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIButton b = new UIButton { rt = outer, onClick = onClick, enabled = enabled };
            list.Add(b);
            return b;
        }

        public static string Money(long n) { return n.ToString("N0"); }
    }

    /// <summary>Tiny synthesized sound effects, so there are no audio files to ship.</summary>
    public static class Sfx
    {
        static AudioSource source;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        static AudioClip Tone(string name, float[] freqs, float each, float volume)
        {
            const int rate = 22050;
            int per = Mathf.RoundToInt(each * rate);
            float[] data = new float[per * freqs.Length];
            for (int n = 0; n < freqs.Length; n++)
                for (int i = 0; i < per; i++)
                {
                    float t = i / (float)rate, env = Mathf.Min(1f, i / 200f) * (1f - i / (float)per);
                    data[n * per + i] = Mathf.Sin(2f * Mathf.PI * freqs[n] * t) * env * volume;
                }
            AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static void Play(string name)
        {
            if (!Game.S.sound) return;
            try
            {
                if (source == null)
                {
                    GameObject go = new GameObject("Sfx");
                    source = go.AddComponent<AudioSource>();
                    source.playOnAwake = false; source.spatialBlend = 0f;
                    clips["click"] = Tone("click", new[] { 520f }, 0.04f, 0.15f);
                    clips["coin"] = Tone("coin", new[] { 988f, 1319f }, 0.09f, 0.3f);
                    clips["buy"] = Tone("buy", new[] { 523f, 659f, 784f }, 0.08f, 0.28f);
                    clips["level"] = Tone("level", new[] { 523f, 659f, 784f, 1047f }, 0.12f, 0.3f);
                    clips["nope"] = Tone("nope", new[] { 196f, 165f }, 0.09f, 0.25f);
                }
                AudioClip clip;
                if (clips.TryGetValue(name, out clip)) source.PlayOneShot(clip);
            }
            catch (Exception) { /* sound is optional */ }
        }
    }
}
