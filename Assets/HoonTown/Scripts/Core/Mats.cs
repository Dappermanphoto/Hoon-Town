using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoonTown
{
    /// <summary>
    /// Makes and reuses materials. Works with the Universal Render Pipeline and with the
    /// older built-in renderer, so the same code runs in either kind of project.
    /// </summary>
    public static class Mats
    {
        static Material litBase, glowBase, unlitBase;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        static Shader FindShader(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Shader s = Shader.Find(names[i]);
                if (s != null) return s;
            }
            return Shader.Find("Sprites/Default");
        }

        static void Init()
        {
            if (litBase != null) return;
            bool urp = GraphicsSettings.currentRenderPipeline != null;
            // The editor setup script saves these three as files so phone builds keep the shaders.
            litBase = Resources.Load<Material>("HoonTown/Lit");
            glowBase = Resources.Load<Material>("HoonTown/LitGlow");
            unlitBase = Resources.Load<Material>("HoonTown/Unlit");
            if (litBase == null) litBase = new Material(urp ? FindShader("Universal Render Pipeline/Lit", "Standard") : FindShader("Standard", "Universal Render Pipeline/Lit"));
            if (glowBase == null) { glowBase = new Material(litBase); glowBase.EnableKeyword("_EMISSION"); }
            if (unlitBase == null) unlitBase = new Material(urp ? FindShader("Universal Render Pipeline/Unlit", "Unlit/Color") : FindShader("Unlit/Color", "Universal Render Pipeline/Unlit"));
        }

        public static Color Hex(string hex)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c)) c = Color.white;
            return c;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        static void SetSurface(Material m, float smooth, float metal)
        {
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        }

        static string Key(string kind, Color c, float a, float b)
        {
            Color32 k = c;
            return kind + k.r + "," + k.g + "," + k.b + "," + Mathf.RoundToInt(a * 100f) + "," + Mathf.RoundToInt(b * 100f);
        }

        /// <summary>A normal lit surface. smooth: 0 is chalky, 1 is a mirror. metal: 0 paint, 1 bare metal.</summary>
        public static Material Lit(Color c, float smooth = 0.25f, float metal = 0f)
        {
            Init();
            string key = Key("L", c, smooth, metal);
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(litBase);
            m.name = "Lit " + key;
            SetColor(m, c);
            SetSurface(m, smooth, metal);
            cache[key] = m;
            return m;
        }

        public static Material Lit(string hex, float smooth = 0.25f, float metal = 0f) { return Lit(Hex(hex), smooth, metal); }

        /// <summary>A surface that shines by itself: headlights, tail lights, traffic lights.</summary>
        public static Material Glow(Color c, float strength = 1.2f)
        {
            Init();
            string key = Key("G", c, strength, 0f);
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(glowBase);
            m.name = "Glow " + key;
            SetColor(m, c);
            SetSurface(m, 0.4f, 0f);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * strength);
            cache[key] = m;
            return m;
        }

        /// <summary>A flat colour that ignores lighting: painted lines, markers.</summary>
        public static Material Flat(Color c)
        {
            Init();
            string key = Key("U", c, 0f, 0f);
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(unlitBase);
            m.name = "Flat " + key;
            SetColor(m, c);
            cache[key] = m;
            return m;
        }
    }
}
