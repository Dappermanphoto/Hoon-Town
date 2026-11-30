using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace HoonTown
{
    /// <summary>
    /// Starts the game. Nothing needs to be placed in a scene by hand: when Play is pressed,
    /// this builds the town, the cars, the camera and the interface from code.
    /// </summary>
    public class HoonTownApp : MonoBehaviour
    {
        public static HoonTownApp I;

        public WorldRefs world;
        public TrafficSystem traffic;
        public Garage garage;
        public CameraRig rig;
        public GameUI ui;

        Vector2 lastPos;
        float dragged;
        bool pressOnWorld;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            GameObject go = new GameObject("Hoon Town");
            DontDestroyOnLoad(go);
            go.AddComponent<HoonTownApp>();
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Game.Load();
            SetupLighting();
            world = WorldBuilder.Build();
            traffic = new TrafficSystem(world);
            garage = new Garage(traffic, world);
            rig = new CameraRig();
            ui = new GameUI(garage, rig);
            BuildSign();
        }

        void SetupLighting()
        {
            // Replace the template scene's light with one set up for this view.
            GameObject old = GameObject.Find("Directional Light");
            if (old != null) old.SetActive(false);
            GameObject sunGo = new GameObject("Sun");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Mats.Hex("#fff1dc");
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.6f;
            sunGo.transform.rotation = Quaternion.Euler(52f, 142f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Mats.Hex("#c9d3dc");
            RenderSettings.ambientEquatorColor = Mats.Hex("#a9a59c");
            RenderSettings.ambientGroundColor = Mats.Hex("#5f5d58");

            // The camera sits far back, so shadows need a long reach. The setting lives on the
            // render pipeline asset when the project uses the Universal Render Pipeline.
            QualitySettings.shadowDistance = 170f;
            try
            {
                RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
                if (pipeline != null)
                {
                    System.Reflection.PropertyInfo reach = pipeline.GetType().GetProperty("shadowDistance");
                    if (reach != null && reach.CanWrite) reach.SetValue(pipeline, 170f, null);
                }
            }
            catch (Exception) { /* shadows are a nicety */ }
        }

        /// <summary>The name on the back wall.</summary>
        void BuildSign()
        {
            if (world.signAnchor == null) return;
            GameObject go = new GameObject("Sign Text", typeof(RectTransform));
            go.transform.SetParent(world.signAnchor, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(880f, 110f);
            rt.localScale = Vector3.one * 0.01f;
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f);  // a canvas faces backwards by default
            Text text = UIKit.Label(rt, Catalog.Title.ToUpperInvariant(), 92, UIKit.Paper, TextAnchor.MiddleCenter);
            UIKit.Fill(text.rectTransform);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            PointerInput.Tick();
            ui.Tick(dt);
            WorldInput();
            traffic.Tick(dt);
            garage.Tick(dt);
            rig.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            ui.LateTick(dt);
        }

        /// <summary>Touches that did not land on the interface: drag to pan or spin, pinch to zoom, tap to pick a car.</summary>
        void WorldInput()
        {
            Vector2 pos = PointerInput.Position;
            if (PointerInput.Pinching)
            {
                if (!ui.AnythingOpen) rig.Zoom(PointerInput.PinchRatio);
                dragged = 9999f;
                lastPos = pos;
                return;
            }
            if (Mathf.Abs(PointerInput.Scroll) > 0.01f && !ui.AnythingOpen) rig.Zoom(PointerInput.Scroll > 0f ? 0.9f : 1.1f);

            if (PointerInput.Down) { pressOnWorld = !ui.PointerOnUI; lastPos = pos; dragged = 0f; }
            if (!pressOnWorld) return;

            float slop = 14f * Screen.height / 720f;
            if (PointerInput.Held)
            {
                Vector2 delta = pos - lastPos;
                lastPos = pos;
                dragged += delta.magnitude;
                if (dragged > slop)
                {
                    if (ui.Customizing) garage.Spin(ui.FocusUid, -delta.x * 0.45f);
                    else if (!ui.AnythingOpen) rig.Pan(delta);
                }
            }
            if (PointerInput.Up)
            {
                pressOnWorld = false;
                if (ui.Customizing) { garage.StopSpin(ui.FocusUid); return; }
                if (dragged > slop) return;
                bool hit = garage.HandleTap(pos, rig.cam, 78f * Screen.height / 720f);
                if (!hit && ui.AnythingOpen) ui.Back();
            }
        }

        void OnApplicationPause(bool paused) { if (paused) Game.Save(true); }
        void OnApplicationQuit() { Game.Save(true); }
    }
}
