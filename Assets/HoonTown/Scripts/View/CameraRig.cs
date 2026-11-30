using UnityEngine;

namespace HoonTown
{
    /// <summary>
    /// The camera: a fixed three-quarter view from above with no perspective, like a model on a table.
    /// It can zoom, pan, and glide over to one car.
    /// </summary>
    public class CameraRig
    {
        public readonly Camera cam;
        readonly Vector3 dir;           // from the scene toward the camera
        readonly Vector3 right, up;     // the screen's sideways and upward directions, in the world
        const float Distance = 110f;

        Vector3 target, goal, home;
        float size, sizeGoal, homeSize;
        float inset, insetGoal;         // share of the screen width covered by a side panel
        float lastAspect;

        public CameraRig()
        {
            cam = Camera.main;
            if (cam == null)
            {
                GameObject go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Mats.Hex("#1b2b36");
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 400f;

            const float azimuth = 45f * Mathf.Deg2Rad, pitch = 33f * Mathf.Deg2Rad;
            dir = new Vector3(Mathf.Cos(pitch) * Mathf.Sin(azimuth), Mathf.Sin(pitch), Mathf.Cos(pitch) * Mathf.Cos(azimuth)).normalized;
            Vector3 forward = -dir;
            right = Vector3.Cross(Vector3.up, forward).normalized;
            up = Vector3.Cross(forward, right).normalized;
            cam.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

            FitHome();
            target = goal = home; size = sizeGoal = homeSize;
            Apply();
        }

        /// <summary>Work out the view that shows the whole lot and the intersection.</summary>
        void FitHome()
        {
            float aspect = Mathf.Max(0.3f, cam.aspect);
            lastAspect = aspect;
            float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            float[] xs = { Town.LotX0 - 0.5f, 5.5f }, zs = { Town.LotZ0 - 0.5f, 5.5f }, ys = { 0f, 3.6f };
            foreach (float x in xs) foreach (float y in ys) foreach (float z in zs)
            {
                Vector3 p = new Vector3(x, y, z);
                float u = Vector3.Dot(p, right), v = Vector3.Dot(p, up);
                u0 = Mathf.Min(u0, u); u1 = Mathf.Max(u1, u); v0 = Mathf.Min(v0, v); v1 = Mathf.Max(v1, v);
            }
            homeSize = Mathf.Max((v1 - v0) / 2f, (u1 - u0) / 2f / aspect) * 1.02f;
            home = right * ((u0 + u1) / 2f) + up * ((v0 + v1) / 2f);
        }

        public bool Zoomed { get { return sizeGoal < homeSize * 0.98f; } }
        public float UnitsPerPixel { get { return 2f * size / Mathf.Max(1, Screen.height); } }

        public void Home() { goal = home; sizeGoal = homeSize; insetGoal = 0f; }

        /// <summary>Glide to one spot. "viewSize" is half the height of the view in metres.</summary>
        public void Focus(Vector3 world, float viewSize, float panelShare)
        {
            goal = world; sizeGoal = viewSize; insetGoal = panelShare;
        }

        public void Zoom(float ratio)
        {
            sizeGoal = Mathf.Clamp(sizeGoal * ratio, homeSize * 0.28f, homeSize);
            if (sizeGoal >= homeSize * 0.995f) goal = home;
            ClampGoal();
        }

        public void Pan(Vector2 pixels)
        {
            if (!Zoomed) return;
            goal -= (right * pixels.x + up * pixels.y) * UnitsPerPixel;
            ClampGoal();
        }

        void ClampGoal()
        {
            Vector3 off = goal - home;
            off -= dir * Vector3.Dot(off, dir);     // only the on-screen part matters
            float max = (homeSize - sizeGoal) * 1.7f + 0.5f;
            if (off.magnitude > max) off = off.normalized * max;
            goal = home + off;
        }

        public void Tick(float dt)
        {
            if (Mathf.Abs(cam.aspect - lastAspect) > 0.01f)
            {
                bool wasHome = !Zoomed && insetGoal == 0f;
                FitHome();
                if (wasHome) { goal = home; sizeGoal = homeSize; }
                sizeGoal = Mathf.Min(sizeGoal, homeSize);
            }
            float k = 1f - Mathf.Exp(-dt * 9f);
            target = Vector3.Lerp(target, goal, k);
            size = Mathf.Lerp(size, sizeGoal, k);
            inset = Mathf.Lerp(inset, insetGoal, k);
            Apply();
        }

        void Apply()
        {
            cam.orthographicSize = size;
            // Slide the view sideways so the subject sits in the part of the screen a panel leaves free.
            Vector3 shifted = target + right * (size * Mathf.Max(0.3f, cam.aspect) * inset);
            cam.transform.position = shifted + dir * Distance;
        }

        public Vector2 ToScreen(Vector3 world)
        {
            Vector3 p = cam.WorldToScreenPoint(world);
            return new Vector2(p.x, p.y);
        }
    }
}
