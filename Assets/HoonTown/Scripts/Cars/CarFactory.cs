using System.Collections.Generic;
using UnityEngine;

namespace HoonTown
{
    /// <summary>The visible car in the scene. Knows how to roll its wheels and rise on a lift.</summary>
    public class CarVisual : MonoBehaviour
    {
        public CarSpec spec;
        public CarLook look;
        public Transform rig;           // body and wheels together: this is what a lift raises

        readonly List<Transform> wheels = new List<Transform>();
        readonly List<bool> flipped = new List<bool>();
        float wheelRadius = 0.3f;
        float spin;

        public void ClearWheels(float radius) { wheels.Clear(); flipped.Clear(); wheelRadius = Mathf.Max(0.05f, radius); }
        public void AddWheel(Transform t, bool isFlipped) { wheels.Add(t); flipped.Add(isFlipped); }

        /// <summary>Turn the wheels as if the car just moved this many metres (negative for reverse).</summary>
        public void Roll(float metres)
        {
            spin = Mathf.Repeat(spin + metres / wheelRadius * Mathf.Rad2Deg, 360f);
            for (int i = 0; i < wheels.Count; i++)
            {
                if (wheels[i] == null) continue;
                wheels[i].localRotation = flipped[i]
                    ? Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-spin, 0f, 0f)
                    : Quaternion.Euler(spin, 0f, 0f);
            }
        }

        public void SetLift(float height) { if (rig != null) rig.localPosition = new Vector3(0f, height, 0f); }

        /// <summary>Swap to a new set of parts (also used for live previews while customizing).</summary>
        public void Rebuild(CarLook newLook) { CarFactory.Fill(this, newLook); }
    }

    /// <summary>
    /// Builds a low-poly car out of code. No model files: every car is a side profile pushed out
    /// to its width, plus wheels, glass, lights and add-ons.
    /// Cars are drawn in "profile space" (x along the car, y up, z across) and then mapped
    /// into Unity's layout, where a car's nose points along +Z.
    /// </summary>
    public static class CarFactory
    {
        static readonly Dictionary<string, Mesh> wheelMeshes = new Dictionary<string, Mesh>();
        static Matrix4x4 toUnity;
        static bool ready;

        static void Init()
        {
            if (ready) return;
            ready = true;
            toUnity = Matrix4x4.identity;
            toUnity.SetColumn(0, new Vector4(0f, 0f, 1f, 0f));  // profile x (length) becomes Unity z
            toUnity.SetColumn(1, new Vector4(0f, 1f, 0f, 0f));
            toUnity.SetColumn(2, new Vector4(1f, 0f, 0f, 0f));  // profile z (width) becomes Unity x
            toUnity.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
        }

        class Shape
        {
            public float xf, xr, axF, axR, ra;
            public List<Vector2> hood = new List<Vector2>(), deck = new List<Vector2>();
            public List<Vector2> outline = new List<Vector2>();
            public Vector2 A, B, C, D;      // cabin corners: windshield base, roof front, roof rear, rear window base
        }

        static Shape Measure(CarSpec s)
        {
            Shape sh = new Shape();
            sh.xf = s.L / 2f; sh.xr = -s.L / 2f;
            sh.axF = sh.xf - s.fo; sh.axR = sh.axF - s.wb;
            sh.ra = s.sport ? s.r * 1.1f + 0.015f : s.r * 1.17f + 0.02f;
            Vector2 noseTop = new Vector2(sh.xf - s.rake, s.noseH);
            // The hood gets a gentle crown. On low cars it rises into a fender over the front
            // wheel, so the wheel arch never cuts through the top of the body.
            Vector2 hoodMid = Vector2.Lerp(noseTop, s.cowl, 0.5f); hoodMid.y += 0.03f;
            if (sh.axF < noseTop.x - 0.15f && sh.axF > s.cowl.x + 0.15f)
            {
                float t = (noseTop.x - sh.axF) / (noseTop.x - s.cowl.x);
                float onLine = noseTop.y + (s.cowl.y - noseTop.y) * t;
                hoodMid = new Vector2(sh.axF, Mathf.Max(onLine + 0.03f, s.r + sh.ra + 0.06f));
            }
            sh.hood.Add(noseTop); sh.hood.Add(hoodMid); sh.hood.Add(s.cowl);
            sh.deck.Add(s.deck); sh.deck.Add(s.tail);

            List<Vector2> o = sh.outline;
            o.Add(new Vector2(sh.xf - 0.05f, s.gc)); o.Add(new Vector2(sh.xf, s.gc + 0.1f)); o.Add(new Vector2(sh.xf, s.bumpH));
            o.Add(noseTop); o.Add(hoodMid); o.Add(s.cowl);
            o.Add(s.deck); o.Add(s.tail);
            o.Add(new Vector2(sh.xr, s.tailMid)); o.Add(new Vector2(sh.xr, s.gc + 0.1f)); o.Add(new Vector2(sh.xr + 0.05f, s.gc));
            // Back along the underside, cutting a round arch over each wheel.
            float rise = s.r - s.gc;
            float phi = Mathf.Asin(Mathf.Min(0.99f, rise / sh.ra));
            const int steps = 10;
            float[] axles = { sh.axR, sh.axF };
            for (int a = 0; a < 2; a++)
            {
                for (int k = 0; k <= steps; k++)
                {
                    float ang = (Mathf.PI + phi) - k * (Mathf.PI + 2f * phi) / steps;
                    o.Add(new Vector2(axles[a] + sh.ra * Mathf.Cos(ang), s.r + sh.ra * Mathf.Sin(ang)));
                }
            }
            sh.A = s.cowl; sh.B = new Vector2(s.roofF, s.H - 0.04f); sh.C = new Vector2(s.roofR, s.H - 0.04f); sh.D = s.deck;
            return sh;
        }

        static float TopY(Shape sh, float x, float fallback)
        {
            List<Vector2>[] lines = { sh.hood, sh.deck };
            for (int l = 0; l < 2; l++)
            {
                List<Vector2> line = lines[l];
                for (int i = 0; i < line.Count - 1; i++)
                {
                    Vector2 a = line[i], b = line[i + 1];
                    if (x >= Mathf.Min(a.x, b.x) && x <= Mathf.Max(a.x, b.x) && Mathf.Abs(b.x - a.x) > 1e-5f)
                        return a.y + (b.y - a.y) * (x - a.x) / (b.x - a.x);
                }
            }
            return fallback;
        }

        static List<Vector2> Trim(List<Vector2> line, float atStart, float atEnd)
        {
            List<Vector2> o = new List<Vector2>(line);
            if (o.Count < 2) return o;
            float l0 = Vector2.Distance(o[0], o[1]);
            o[0] = Vector2.Lerp(o[0], o[1], Mathf.Min(0.45f, atStart / Mathf.Max(0.001f, l0)));
            int n = o.Count - 1;
            float l1 = Vector2.Distance(o[n], o[n - 1]);
            o[n] = Vector2.Lerp(o[n], o[n - 1], Mathf.Min(0.45f, atEnd / Mathf.Max(0.001f, l1)));
            return o;
        }

        static Material PaintMaterial(CarLook look)
        {
            Color c = Mats.Hex(Catalog.Paint.Find(look.paint).hex);
            switch (look.finish)
            {
                case "metallic": return Mats.Lit(c, 0.82f, 0.65f);
                case "matte": return Mats.Lit(c, 0.12f, 0f);
                case "chrome": return Mats.Lit(Color.Lerp(c, Color.white, 0.55f), 0.97f, 1f);
                default: return Mats.Lit(c, 0.78f, 0.05f);
            }
        }

        public static CarVisual Create(CarSpec spec, CarLook look, Transform parent = null)
        {
            GameObject go = new GameObject(spec.FullName);
            if (parent != null) go.transform.SetParent(parent, false);
            CarVisual cv = go.AddComponent<CarVisual>();
            cv.spec = spec;
            GameObject rig = new GameObject("Rig");
            rig.transform.SetParent(go.transform, false);
            cv.rig = rig.transform;
            Fill(cv, look);
            return cv;
        }

        public static void Fill(CarVisual cv, CarLook look)
        {
            Init();
            CarSpec s = cv.spec;
            cv.look = look.Clone();

            // Remove the parts from the previous look. Wheel meshes are shared, body meshes are not.
            for (int i = cv.rig.childCount - 1; i >= 0; i--)
            {
                Transform child = cv.rig.GetChild(i);
                if (child.name == "Body")
                {
                    MeshFilter old = child.GetComponent<MeshFilter>();
                    if (old != null && old.sharedMesh != null) Object.Destroy(old.sharedMesh);
                }
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }

            Shape sh = Measure(s);
            MB mb = new MB();
            mb.M = toUnity;
            Material paint = PaintMaterial(look);
            Material dark = Mats.Lit("#17191c", 0.2f, 0.1f);
            int sPaint = mb.Slot(paint);
            int sGlass = mb.Slot(Mats.Lit(Mats.Hex(Catalog.Tint.Find(look.tint).hex), 0.92f, 0.35f));
            int sDark = mb.Slot(dark);
            int sHead = mb.Slot(Mats.Glow(Mats.Hex("#fff3d2"), 1.1f));
            int sTail = mb.Slot(Mats.Glow(Mats.Hex("#c0131c"), 0.9f));
            int sPlate = mb.Slot(Mats.Lit("#e9e6dc", 0.3f, 0f));
            int sChrome = mb.Slot(Mats.Lit("#dfe3e8", 0.92f, 1f));

            // Body: the side profile pushed out to the car's width.
            mb.Prism(sPaint, sh.outline, -s.W / 2f, s.W / 2f);

            // Cabin: a glass block with a painted roof skin and pillars.
            float wc = s.W - 0.26f;
            mb.Prism(sGlass, new List<Vector2> { sh.A, sh.B, sh.C, sh.D }, -wc / 2f, wc / 2f);
            const float roofT = 0.045f;
            mb.Prism(sPaint, new List<Vector2> {
                new Vector2(sh.B.x + 0.05f, sh.B.y - 0.02f), new Vector2(sh.B.x - 0.02f, sh.B.y + roofT),
                new Vector2(sh.C.x + 0.02f, sh.C.y + roofT), new Vector2(sh.C.x - 0.05f, sh.C.y - 0.02f) },
                -(wc + 0.03f) / 2f, (wc + 0.03f) / 2f);
            Vector2[][] slants = { new[] { sh.A, sh.B }, new[] { sh.D, sh.C } };
            for (int side = -1; side <= 1; side += 2)
            {
                for (int e = 0; e < 2; e++)
                {
                    Vector2 p = slants[e][0], q = slants[e][1];
                    float len = Vector2.Distance(p, q);
                    float ang = Mathf.Atan2(q.y - p.y, q.x - p.x) * Mathf.Rad2Deg;
                    mb.BoxR(sPaint, new Vector3((p.x + q.x) / 2f, (p.y + q.y) / 2f, side * (wc / 2f - 0.03f)), new Vector3(len, 0.05f, 0.065f), Quaternion.AngleAxis(ang, Vector3.forward));
                }
                for (int i = 0; i < s.pillars.Length; i++)
                {
                    float x = s.pillars[i];
                    if (x > sh.B.x - 0.15f || x < sh.C.x + 0.15f) continue;
                    float t = Mathf.Abs(sh.D.x - sh.A.x) > 1e-4f ? (x - sh.A.x) / (sh.D.x - sh.A.x) : 0f;
                    float y0 = Mathf.Lerp(sh.A.y, sh.D.y, t), y1 = sh.B.y;
                    mb.Box(sPaint, x, (y0 + y1) / 2f, side * (wc / 2f + 0.006f), 0.08f, y1 - y0, 0.03f);
                }
            }

            // Dark wheel wells and floor, so the gap over each tire reads as shadow.
            float inner = s.W - 2f * (s.tw + 0.1f);
            float[] axles = { sh.axF, sh.axR };
            for (int a = 0; a < 2; a++)
                mb.Cylinder(sDark, new Vector3(axles[a], s.r, -inner / 2f), new Vector3(axles[a], s.r, inner / 2f), sh.ra - 0.012f, sh.ra - 0.012f, 18, true, true);
            mb.Box(sDark, (sh.axF + sh.axR) / 2f, s.gc + 0.1f, 0f, sh.axF - sh.axR, 0.2f, inner);

            // Grille, lights, plate, mirrors.
            float zl = s.W / 2f - 0.3f;
            float lowH = s.bumpH - s.gc - 0.1f;
            mb.Box(sDark, sh.xf - 0.015f, s.gc + 0.1f + lowH * 0.45f, 0f, 0.05f, lowH * 0.5f, s.W * 0.5f);
            bool slim = s.rake > 0.25f || s.lights == "slim";
            float hy = slim ? s.bumpH - 0.05f : (s.bumpH + s.noseH) / 2f + 0.02f;
            float hx = slim ? sh.xf : sh.xf - s.rake * ((hy - s.bumpH) / Mathf.Max(0.01f, s.noseH - s.bumpH));
            float hh = slim ? 0.06f : Mathf.Min(0.13f, (s.noseH - s.bumpH) * 0.5f);
            for (int side = -1; side <= 1; side += 2)
            {
                if (s.lights == "round" && !slim)
                    mb.Cylinder(sHead, new Vector3(hx - 0.04f, hy, side * zl), new Vector3(hx + 0.03f, hy, side * zl), 0.1f, 0.1f, 14, false, true);
                else
                    mb.Box(sHead, hx - 0.012f, hy, side * zl, 0.06f, hh, 0.36f);
                mb.Box(sTail, sh.xr + 0.012f, s.tailMid - 0.09f, side * zl, 0.05f, 0.09f, 0.4f);
                mb.Box(sPaint, s.cowl.x - 0.1f, s.cowl.y + 0.07f, side * (s.W / 2f + 0.045f), 0.1f, 0.07f, 0.15f);
            }
            mb.Box(sPlate, sh.xr - 0.006f, s.gc + 0.26f, 0f, 0.03f, 0.1f, 0.34f);
            if (s.chrome)
            {
                mb.Box(sChrome, sh.xf + 0.03f, s.bumpH - 0.1f, 0f, 0.1f, 0.13f, s.W + 0.06f);
                mb.Box(sChrome, sh.xr - 0.03f, s.gc + 0.24f, 0f, 0.1f, 0.13f, s.W + 0.06f);
            }

            // Door seams and handles.
            float beltY = Mathf.Min(s.cowl.y, s.deck.y) - 0.03f;
            float doorF = s.cowl.x - 0.12f;
            float doorR = (s.pillars.Length > 0 ? s.pillars[0] : (s.roofF + s.roofR) / 2f) - 0.02f;
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * (s.W / 2f + 0.001f);
                mb.Box(sDark, doorF, (beltY + s.gc + 0.22f) / 2f, z, 0.014f, beltY - s.gc - 0.22f, 0.012f);
                mb.Box(sDark, doorR, (beltY + s.gc + 0.22f) / 2f, z, 0.014f, beltY - s.gc - 0.22f, 0.012f);
                mb.Box(sDark, doorR + 0.16f, beltY - 0.1f, z, 0.13f, 0.028f, 0.02f);
            }

            // Pickup bed liner.
            if (s.bed) mb.Box(sDark, (s.deck.x + s.tail.x) / 2f - 0.02f, s.deck.y + 0.001f, 0f, s.deck.x - s.tail.x - 0.3f, 0.02f, s.W - 0.34f);

            // Spoiler: on the roof edge for hatchbacks and vans, on the tail for everything else.
            if (look.spoiler != "none")
            {
                bool onRoof = s.hatch;
                float sx = onRoof ? s.roofR - 0.02f : s.tail.x + 0.16f;
                float sy = onRoof ? s.H + 0.005f : TopY(sh, sx, s.tail.y);
                float sw = (onRoof ? wc : s.W) * 0.88f;
                if (look.spoiler == "lip")
                {
                    mb.Box(sPaint, sx - (onRoof ? 0.06f : 0f), sy + 0.018f, 0f, 0.16f, 0.04f, sw);
                }
                else
                {
                    bool gt = look.spoiler == "gt";
                    float tall = gt ? 0.3f : 0.17f, chord = gt ? 0.3f : 0.24f;
                    float bx = sx - (onRoof ? 0.1f : 0.02f);
                    mb.BoxR(sPaint, new Vector3(bx, sy + tall, 0f), new Vector3(chord, 0.03f, sw + (gt ? 0.1f : 0f)), Quaternion.AngleAxis(-7f, Vector3.forward));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        mb.Box(sDark, bx + 0.02f, sy + tall / 2f, side * sw * 0.3f, 0.05f, tall, 0.03f);
                        if (gt) mb.Box(sPaint, bx, sy + tall + 0.02f, side * (sw / 2f + 0.05f), chord + 0.06f, 0.14f, 0.02f);
                    }
                }
            }

            // Stripes follow the hood, roof and deck.
            if (look.stripe != "none")
            {
                int sStripe = mb.Slot(Mats.Lit(Mats.Hex(Catalog.StripeColor.Find(look.stripeColor).hex), 0.5f, 0f));
                List<float[]> bands = new List<float[]>();
                if (look.stripe == "twin") { bands.Add(new[] { 0.05f, 0.21f }); bands.Add(new[] { -0.21f, -0.05f }); }
                else if (look.stripe == "single") bands.Add(new[] { -0.17f, 0.17f });
                else { bands.Add(new[] { 0.24f, 0.44f }); bands.Add(new[] { 0.48f, 0.52f }); }
                List<List<Vector2>> lines = new List<List<Vector2>>();
                lines.Add(Trim(sh.hood, 0.04f, 0.05f));
                lines.Add(new List<Vector2> { new Vector2(sh.B.x - 0.04f, sh.B.y + roofT), new Vector2(sh.C.x + 0.04f, sh.C.y + roofT) });
                if (!s.bed && Mathf.Abs(s.deck.x - s.tail.x) > 0.3f) lines.Add(Trim(sh.deck, 0.05f, 0.05f));
                const float lift = 0.008f;
                for (int l = 0; l < lines.Count; l++)
                    for (int b = 0; b < bands.Count; b++)
                        for (int i = 0; i < lines[l].Count - 1; i++)
                        {
                            Vector2 p = lines[l][i], q = lines[l][i + 1];
                            mb.Quad(sStripe,
                                new Vector3(p.x, p.y + lift, bands[b][0]), new Vector3(q.x, q.y + lift, bands[b][0]),
                                new Vector3(q.x, q.y + lift, bands[b][1]), new Vector3(p.x, p.y + lift, bands[b][1]), Vector3.up);
                        }
            }

            GameObject body = mb.ToObject("Body", cv.rig);
            // Lowering stops just before the tire would poke through the fender.
            float wheelR = look.wheels == "block" ? s.r * 1.07f : s.r;
            float drop = Catalog.Stance.Find(look.stance).drop;
            if (drop < 0f) drop = Mathf.Max(drop, -(sh.ra - wheelR - 0.012f));
            body.transform.localPosition = new Vector3(0f, drop, 0f);

            // Wheels are separate objects so they can spin, and they stay on the ground when the body is lowered.
            Material tire = Mats.Lit("#121314", 0.08f, 0f);
            PartOption rimC = Catalog.Rim.Find(look.rim);
            Material rim = Mats.Lit(Mats.Hex(rimC.hex), rimC.id == "black" ? 0.45f : 0.8f, 0.85f);
            Mesh wheelMesh = WheelMesh(look.wheels, s.r, s.tw);
            float zw = s.W / 2f - s.tw / 2f - 0.015f;
            cv.ClearWheels(wheelR);
            for (int a = 0; a < 2; a++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject w = new GameObject("Wheel");
                    w.transform.SetParent(cv.rig, false);
                    w.transform.localPosition = new Vector3(side * zw, wheelR, axles[a]);
                    w.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
                    MeshRenderer wr = w.AddComponent<MeshRenderer>();
                    wr.sharedMaterials = new[] { tire, dark, rim };
                    cv.AddWheel(w.transform, side < 0);
                }
            }
            cv.Roll(0f);
        }

        /// <summary>One wheel, shared by every car that uses the same style and size. Outer face points along +X.</summary>
        static Mesh WheelMesh(string style, float r, float tw)
        {
            string key = style + "|" + Mathf.RoundToInt(r * 1000f) + "|" + Mathf.RoundToInt(tw * 1000f);
            Mesh cached;
            if (wheelMeshes.TryGetValue(key, out cached) && cached != null) return cached;

            MB mb = new MB();
            mb.M = toUnity;
            int sTire = mb.Slot(Mats.Lit("#121314", 0.08f, 0f));
            int sDark = mb.Slot(Mats.Lit("#17191c", 0.2f, 0.1f));
            int sRim = mb.Slot(Mats.Lit("#c9ccd1", 0.8f, 0.85f));
            bool big = style == "block";
            float R = big ? r * 1.07f : r, w = big ? tw * 1.12f : tw;
            float rimR = R * (big ? 0.6f : 0.68f);
            const float sh = 0.035f;
            Vector3 fz = Vector3.forward;

            // Tire: two side walls, two rounded shoulders and the tread.
            mb.Ring(sTire, fz * (w / 2f), fz, rimR, R - sh, 24);
            mb.Cylinder(sTire, fz * (w / 2f), fz * (w / 2f - sh), R - sh, R, 24, false, false);
            mb.Cylinder(sTire, fz * (w / 2f - sh), fz * (-w / 2f + sh), R, R, 24, false, false);
            mb.Cylinder(sTire, fz * (-w / 2f + sh), fz * (-w / 2f), R, R - sh, 24, false, false);
            mb.Ring(sTire, fz * (-w / 2f), -fz, rimR, R - sh, 24);
            // Dark barrel behind the spokes.
            mb.Cylinder(sDark, fz * (-w * 0.4f), fz * (w * 0.4f), rimR, rimR, 20, true, true);

            float face = w / 2f - 0.03f;
            switch (style)
            {
                case "five":
                    Spokes(mb, sRim, 5, rimR * 0.8f, rimR * 0.3f, rimR * 0.12f, 0f, face);
                    Hub(mb, sRim, rimR * 0.28f, face); Lip(mb, sRim, rimR * 0.88f, rimR, w);
                    break;
                case "mesh":
                    Spokes(mb, sRim, 12, rimR * 0.78f, rimR * 0.09f, rimR * 0.14f, 0f, face);
                    Hub(mb, sRim, rimR * 0.24f, face); Lip(mb, sRim, rimR * 0.86f, rimR, w);
                    mb.Ring(sRim, fz * (face + 0.02f), fz, rimR * 0.5f, rimR * 0.58f, 20);
                    break;
                case "turbine":
                    Spokes(mb, sRim, 9, rimR * 0.78f, rimR * 0.16f, rimR * 0.14f, 24f, face);
                    Hub(mb, sRim, rimR * 0.3f, face); Lip(mb, sRim, rimR * 0.88f, rimR, w);
                    break;
                case "dish":
                    Lip(mb, sRim, rimR * 0.58f, rimR, w);
                    Spokes(mb, sRim, 5, rimR * 0.5f, rimR * 0.2f, rimR * 0.08f, 0f, face - 0.06f);
                    Hub(mb, sRim, rimR * 0.22f, face - 0.05f);
                    break;
                case "block":
                    Spokes(mb, sRim, 6, rimR * 0.82f, rimR * 0.34f, rimR * 0.1f, 0f, face);
                    Hub(mb, sRim, rimR * 0.34f, face); Lip(mb, sRim, rimR * 0.84f, rimR, w);
                    break;
                default: // steelies
                    mb.Cylinder(sRim, fz * (face - 0.03f), fz * face, rimR * 0.93f, rimR * 0.93f, 20, false, true);
                    Hub(mb, sRim, rimR * 0.36f, face + 0.02f); Lip(mb, sRim, rimR * 0.9f, rimR, w);
                    break;
            }
            Mesh m = mb.Build("Wheel " + key);
            wheelMeshes[key] = m;
            return m;
        }

        static void Hub(MB mb, int slot, float radius, float z)
        {
            mb.Cylinder(slot, Vector3.forward * (z - 0.02f), Vector3.forward * (z + 0.03f), radius, radius, 14, false, true);
        }

        static void Lip(MB mb, int slot, float inner, float rimR, float w)
        {
            mb.Ring(slot, Vector3.forward * (w / 2f - 0.008f), Vector3.forward, inner, rimR + 0.004f, 24);
        }

        static void Spokes(MB mb, int slot, int count, float len, float wid, float inner, float tiltDeg, float z)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * 360f;
                float rad = a * Mathf.Deg2Rad;
                Vector3 center = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * (inner + len / 2f) + Vector3.forward * z;
                mb.BoxR(slot, center, new Vector3(len, wid, 0.035f), Quaternion.AngleAxis(a + tiltDeg, Vector3.forward));
            }
        }
    }
}
