using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HoonTown
{
    /// <summary>
    /// Everything drawn over the 3D scene: level and coins, timer wheels and other floating markers,
    /// the side panel (car, customize, dealership, menu), pop-up dialogs and toasts.
    /// Laid out for a phone held sideways; the canvas is always 720 units tall.
    /// </summary>
    public class GameUI
    {
        const float PanelW = 440f;

        readonly Garage garage;
        readonly CameraRig rig;
        readonly RectTransform root, markerLayer, hudLayer, panelLayer, floatLayer, toastLayer, dialogLayer;
        readonly List<UIButton> hudButtons = new List<UIButton>(), panelButtons = new List<UIButton>();
        readonly List<UIButton> dialogButtons = new List<UIButton>(), markerButtons = new List<UIButton>();

        // What the side panel is showing.
        string panel;                   // null, "car", "custom", "dealer" or "menu"
        string uid;                     // the car the panel is about
        CarLook draft;                  // the look being tried on the customize screen
        string tab = "paint";
        int dealerPage;
        string dealerPick;
        bool dialogOpen, dialogLocked;
        RectTransform panelOuter;

        // Pointer tracking.
        UIButton pressed;
        public bool PointerOnUI { get; private set; }

        // HUD pieces that change.
        Text levelText, xpText, coinText;
        RectTransform xpFill;
        RectTransform dock;
        bool dirty = true;
        int lastW, lastH;

        class MarkerView { public RectTransform rt; public MarkerKind kind; public Text text, sub; public Image fill; public bool seen; }
        readonly Dictionary<string, MarkerView> views = new Dictionary<string, MarkerView>();
        class Floater { public RectTransform rt; public float age, life; public Vector2 from; public bool rises; }
        readonly List<Floater> floaters = new List<Floater>();

        public bool Customizing { get { return panel == "custom"; } }
        public string FocusUid { get { return panel == "car" || panel == "custom" ? uid : null; } }
        public bool AnythingOpen { get { return panel != null || dialogOpen; } }

        static float Scale { get { return Mathf.Max(0.1f, Screen.height / 720f); } }
        static float CanvasW { get { return Screen.width / Scale; } }
        float PanelShare { get { return (PanelW + 26f) / Mathf.Max(600f, CanvasW); } }

        public GameUI(Garage garage, CameraRig rig)
        {
            this.garage = garage; this.rig = rig;
            UIKit.Init();
            GameObject go = new GameObject("Hoon Town UI", typeof(RectTransform));
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;     // always 720 units tall, however wide the phone is
            root = go.GetComponent<RectTransform>();
            markerLayer = Layer("Markers"); hudLayer = Layer("HUD"); panelLayer = Layer("Panel");
            floatLayer = Layer("Floaters"); toastLayer = Layer("Toasts"); dialogLayer = Layer("Dialog");

            garage.onOwnTapped = OpenCar;
            garage.onBuySlot = ConfirmSlot;
            garage.onBuyStall = ConfirmStall;
            garage.onToast = text => Toast(text, false);
            garage.onPaid = Paid;
            Game.Changed += () => dirty = true;

            BuildHud();
            if (!Game.S.started) ShowStarter();
        }

        RectTransform Layer(string name)
        {
            RectTransform rt = UIKit.Node(name, root);
            UIKit.Fill(rt);
            return rt;
        }

        // ---------- safe area ----------
        float SafeL { get { return Screen.safeArea.xMin / Scale; } }
        float SafeR { get { return (Screen.width - Screen.safeArea.xMax) / Scale; } }
        float SafeT { get { return (Screen.height - Screen.safeArea.yMax) / Scale; } }
        float SafeB { get { return Screen.safeArea.yMin / Scale; } }

        // ---------- HUD ----------
        void BuildHud()
        {
            UIKit.Clear(hudLayer);
            hudButtons.Clear();
            RectTransform outer;

            // Level and XP, top left.
            RectTransform lvl = UIKit.Framed(hudLayer, UIKit.Steel, out outer, "Level");
            UIKit.Box(outer, SafeL + 12f, SafeT + 10f, 240f, 62f);
            Text lv = UIKit.Label(lvl, "LV", 14, UIKit.Mist, TextAnchor.MiddleCenter); UIKit.Box(lv.rectTransform, 6f, 4f, 48f, 16f);
            levelText = UIKit.Label(lvl, "1", 34, UIKit.Paper, TextAnchor.MiddleCenter); UIKit.Box(levelText.rectTransform, 6f, 16f, 48f, 38f);
            Image bar = UIKit.Plate(lvl, UIKit.Ink, "XP bar"); UIKit.Box(bar.rectTransform, 62f, 12f, 160f, 12f);
            Image fill = UIKit.Plate(bar.rectTransform, UIKit.Signal, "XP fill"); xpFill = fill.rectTransform;
            xpText = UIKit.Label(lvl, "", 16, UIKit.Mist); UIKit.Box(xpText.rectTransform, 62f, 28f, 164f, 22f);

            // Coins and menu, top right.
            RectTransform coins = UIKit.Framed(hudLayer, UIKit.Steel, out outer, "Coins");
            UIKit.BoxRight(outer, SafeR + 74f, SafeT + 10f, 196f, 54f);
            Image dot = UIKit.Shape(coins, UIKit.circle, UIKit.Coin, "Coin"); UIKit.Box(dot.rectTransform, 12f, 10f, 28f, 28f);
            coinText = UIKit.Label(coins, "0", 30, UIKit.Paper, TextAnchor.MiddleRight); UIKit.Fill(coinText.rectTransform, 46f, 0f, 14f, 4f);
            coinText.horizontalOverflow = HorizontalWrapMode.Overflow;

            RectTransform menu = UIKit.Framed(hudLayer, UIKit.Steel, out outer, "Menu");
            UIKit.BoxRight(outer, SafeR + 12f, SafeT + 10f, 54f, 54f);
            for (int i = 0; i < 3; i++) { Image line = UIKit.Plate(menu, UIKit.Paper, "Bar"); UIKit.Box(line.rectTransform, 12f, 12f + i * 9f, 24f, 4f); }
            hudButtons.Add(new UIButton { rt = outer, onClick = () => { Sfx.Play("click"); OpenPanel("menu"); } });

            // Dealership button, bottom left.
            dock = UIKit.Node("Dock", hudLayer);
            UIKit.BoxBottom(dock, SafeL + 14f, SafeB + 14f, 250f, 62f);
            UIKit.Button(dock, hudButtons, "Dealership", UIKit.Signal, 0f, 0f, 250f, 62f, () => { Sfx.Play("click"); OpenPanel("dealer"); }, 28);
            RefreshHud();
        }

        void RefreshHud()
        {
            SaveData s = Game.S;
            int need = Catalog.XpToNext(s.level);
            levelText.text = s.level.ToString();
            xpText.text = s.xp.ToString("N0") + " / " + need.ToString("N0") + " XP";
            coinText.text = UIKit.Money(s.coins);
            float frac = Mathf.Clamp01(s.xp / (float)Mathf.Max(1, need));
            xpFill.anchorMin = new Vector2(0f, 0f); xpFill.anchorMax = new Vector2(Mathf.Max(0.04f, frac), 1f);
            xpFill.offsetMin = Vector2.zero; xpFill.offsetMax = Vector2.zero;
            dock.gameObject.SetActive(panel == null);
        }

        // ---------- side panel ----------
        void OpenPanel(string kind)
        {
            LeavePanel();
            panel = kind;
            if (kind == "dealer") { dealerPick = null; dealerPage = 0; }
            RebuildPanel();
            RefreshHud();
        }

        public void OpenCar(string carUid)
        {
            OwnedEntity e = garage.Own(carUid);
            if (e == null || dialogOpen || Customizing) return;
            Sfx.Play("click");
            LeavePanel();
            panel = "car"; uid = carUid;
            rig.Focus(Town.SlotPos(e.data.slot) + Vector3.up * 0.7f, 5.4f, PanelShare);
            RebuildPanel();
            RefreshHud();
        }

        /// <summary>Undo anything the open panel was previewing.</summary>
        void LeavePanel()
        {
            if (panel == "custom")
            {
                OwnedEntity e = garage.Own(uid);
                if (e != null) { e.car.Rebuild(e.data.look); garage.StopSpin(uid); }
            }
            garage.ClearPreview();
        }

        public void ClosePanel()
        {
            LeavePanel();
            panel = null; uid = null; draft = null;
            rig.Home();
            RebuildPanel();
            RefreshHud();
        }

        RectTransform Row(RectTransform parent, float y, float h, Color face, Action onClick, bool enabled = true, float x = 18f, float w = PanelW - 42f)
        {
            RectTransform outer;
            RectTransform inner = UIKit.Framed(parent, enabled ? face : UIKit.Paper2, out outer, "Row");
            UIKit.Box(outer, x, y, w, h);
            if (onClick != null) panelButtons.Add(new UIButton { rt = outer, onClick = onClick, enabled = enabled });
            return inner;
        }

        static Text Put(RectTransform parent, string text, int size, Color color, float x, float y, float w, float h, TextAnchor anchor = TextAnchor.MiddleLeft, bool heading = true)
        {
            Text t = UIKit.Label(parent, text, size, color, anchor, heading);
            UIKit.Box(t.rectTransform, x, y, w, h);
            return t;
        }

        void RebuildPanel()
        {
            UIKit.Clear(panelLayer);
            panelButtons.Clear();
            panelOuter = null;
            if (panel == null) return;
            if ((panel == "car" || panel == "custom") && garage.Own(uid) == null) { panel = null; rig.Home(); return; }

            float top = SafeT + 78f, height = 720f - top - SafeB - 12f;
            RectTransform face = UIKit.Framed(panelLayer, UIKit.Paper, out panelOuter, "Panel");
            UIKit.BoxRight(panelOuter, SafeR + 12f, top, PanelW, height);
            UIKit.Button(face, panelButtons, "X", UIKit.Card, PanelW - 66f, 12f, 46f, 46f, () => { Sfx.Play("click"); Back(); }, 24);

            switch (panel)
            {
                case "car": BuildCar(face); break;
                case "custom": BuildCustom(face, height); break;
                case "dealer": BuildDealer(face, height); break;
                default: BuildMenu(face); break;
            }
        }

        static void Header(RectTransform face, string eyebrow, string title)
        {
            Put(face, eyebrow.ToUpperInvariant(), 15, UIKit.Muted, 20f, 12f, PanelW - 100f, 20f).horizontalOverflow = HorizontalWrapMode.Overflow;
            Put(face, title.ToUpperInvariant(), 36, UIKit.Ink, 20f, 30f, PanelW - 100f, 42f).horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        static string Span(int secs) { return secs < 60 ? secs + " sec" : secs < 3600 ? Mathf.RoundToInt(secs / 60f) + " min" : (secs / 3600f).ToString("0.#") + " hr"; }

        void BuildCar(RectTransform face)
        {
            OwnedEntity e = garage.Own(uid);
            CarSpec spec = e.spec;
            int bonus = Game.ModBonus(e.data);
            Header(face, spec.maker + " · " + spec.cls, spec.name);
            Put(face, "Parts bonus: +" + bonus + "% on every run", 20, bonus > 0 ? UIKit.Ok : UIKit.Steel, 20f, 80f, PanelW - 44f, 26f);
            Put(face, "This model earns x" + spec.JobMultiplier.ToString("0.0") + " base pay. Customize it to earn more.", 15, UIKit.Muted, 20f, 106f, PanelW - 44f, 22f, TextAnchor.MiddleLeft, false);
            Put(face, "SEND ON A RUN", 15, UIKit.Muted, 20f, 138f, 300f, 20f);
            float y = 162f;
            foreach (Run run in Catalog.Runs)
            {
                Run r = run;
                bool locked = Game.S.level < r.level;
                RectTransform row = Row(face, y, 50f, UIKit.Card, () => StartRun(r.id), !locked);
                Put(row, r.name.ToUpperInvariant(), 22, locked ? UIKit.Muted : UIKit.Ink, 12f, 0f, 170f, 42f);
                Put(row, Span(r.secs), 16, UIKit.Muted, 176f, 0f, 70f, 42f, TextAnchor.MiddleLeft, false);
                if (locked) Put(row, "LEVEL " + r.level, 17, UIKit.Muted, 250f, 0f, 132f, 42f, TextAnchor.MiddleRight);
                else
                {
                    Put(row, UIKit.Money(Game.RunPayout(r, spec, bonus)), 24, UIKit.Ink, 250f, 0f, 132f, 26f, TextAnchor.MiddleRight);
                    Put(row, Game.RunXp(r, spec) + " XP", 13, UIKit.Muted, 250f, 23f, 132f, 18f, TextAnchor.MiddleRight, false);
                }
                y += 56f;
            }
            y += 8f;
            UIKit.Button(face, panelButtons, "Customize", UIKit.Signal, 18f, y, 196f, 54f, OpenCustom, 24);
            UIKit.Button(face, panelButtons, "Sell " + UIKit.Money(Game.SellValue(e.data)), UIKit.Card, 222f, y, 196f, 54f, ConfirmSell, 22);
        }

        void StartRun(string runId)
        {
            string err = garage.SendOnRun(uid, runId);
            if (err != null) { Nope(err); return; }
            Sfx.Play("buy");
            ClosePanel();
        }

        void OpenCustom()
        {
            OwnedEntity e = garage.Own(uid);
            if (e == null || e.state != OwnState.Parked) { Nope("Wait until the car is home."); return; }
            Sfx.Play("click");
            panel = "custom"; draft = e.data.look.Clone(); tab = "paint";
            rig.Focus(Town.SlotPos(e.data.slot) + Vector3.up * 0.6f, 3.9f, PanelShare);
            RebuildPanel();
        }

        void BuildCustom(RectTransform face, float height)
        {
            OwnedEntity e = garage.Own(uid);
            Header(face, e.spec.FullName + " · drag the car to spin it", "Customize");
            // Tabs, three across.
            for (int i = 0; i < Catalog.Parts.Length; i++)
            {
                PartGroup g = Catalog.Parts[i];
                bool on = g.key == tab, changed = draft.Get(g.key) != e.data.look.Get(g.key);
                RectTransform row = Row(face, 82f + (i / 3) * 44f, 40f, on ? UIKit.Ink : UIKit.Card, () => { Sfx.Play("click"); tab = g.key; RebuildPanel(); }, true, 18f + (i % 3) * 134f, 130f);
                Put(row, g.label.ToUpperInvariant() + (changed ? " *" : ""), 16, on ? UIKit.Paper : UIKit.Ink, 0f, 0f, 124f, 32f, TextAnchor.MiddleCenter);
            }
            PartGroup group = Array.Find(Catalog.Parts, x => x.key == tab) ?? Catalog.Paint;
            string current = draft.Get(group.key), fitted = e.data.look.Get(group.key);
            float y0 = 222f;
            if (group.key == "stripeColor" && draft.stripe == "none")
            {
                Put(face, "Pick a stripe style first, then choose its colour here.", 17, UIKit.Steel, 20f, y0, PanelW - 44f, 48f, TextAnchor.UpperLeft, false);
            }
            else if (group.swatch)
            {
                for (int i = 0; i < group.list.Count; i++)
                {
                    PartOption o = group.list[i];
                    float x = 22f + (i % 7) * 57f, y = y0 + (i / 7) * 57f;
                    if (o.id == current) { Image halo = UIKit.Shape(face, UIKit.circle, UIKit.Signal, "Halo"); UIKit.Box(halo.rectTransform, x - 5f, y - 5f, 58f, 58f); }
                    Image rim = UIKit.Shape(face, UIKit.circle, UIKit.Ink, "Swatch"); UIKit.Box(rim.rectTransform, x, y, 48f, 48f);
                    Image dot = UIKit.Shape(rim.rectTransform, UIKit.circle, Mats.Hex(o.hex), "Colour"); UIKit.Fill(dot.rectTransform, 3f, 3f, 3f, 3f);
                    if (o.id == fitted) { Image tick = UIKit.Shape(rim.rectTransform, UIKit.circle, UIKit.Paper, "Fitted"); UIKit.Center(tick.rectTransform, 12f, 12f); }
                    panelButtons.Add(new UIButton { rt = rim.rectTransform, onClick = () => Choose(o.id) });
                }
                PartOption sel = group.Find(current);
                float ly = y0 + ((group.list.Count - 1) / 7 + 1) * 57f + 4f;
                Put(face, sel.name, 20, UIKit.Ink, 20f, ly, 250f, 26f);
                Put(face, OptionTag(sel, sel.id == fitted, e.spec.def.Get(group.key) == sel.id), 17, UIKit.Steel, 200f, ly, PanelW - 222f, 26f, TextAnchor.MiddleRight);
            }
            else
            {
                for (int i = 0; i < group.list.Count; i++)
                {
                    PartOption o = group.list[i];
                    bool on = o.id == current;
                    RectTransform row = Row(face, y0 + (i / 2) * 68f, 62f, on ? UIKit.Ink : UIKit.Card, () => Choose(o.id), true, 18f + (i % 2) * 202f, 196f);
                    Put(row, o.name.ToUpperInvariant(), 19, on ? UIKit.Paper : UIKit.Ink, 10f, 2f, 176f, 26f).horizontalOverflow = HorizontalWrapMode.Overflow;
                    Put(row, OptionTag(o, o.id == fitted, e.spec.def.Get(group.key) == o.id), 15, on ? UIKit.Mist : UIKit.Muted, 10f, 27f, 176f, 22f, TextAnchor.MiddleLeft, false);
                }
            }

            // Footer: what it costs and what it does to earnings.
            int changes, cost = Game.ChangeCost(e.data, draft, out changes);
            int before = Game.ModBonus(e.data), after = Catalog.ModBonus(e.spec, draft);
            float fy = height - 150f;
            Put(face, "Parts bonus  +" + before + "%" + (after != before ? "  >  +" + after + "%" : ""), 20, after > before ? UIKit.Ok : UIKit.Steel, 20f, fy, PanelW - 44f, 26f);
            Put(face, changes == 0 ? "No changes yet" : changes + (changes == 1 ? " change" : " changes") + " · " + UIKit.Money(cost) + " coins", 17, UIKit.Muted, 20f, fy + 26f, PanelW - 44f, 24f, TextAnchor.MiddleLeft, false);
            long shortBy = cost - Game.S.coins;
            UIKit.Button(face, panelButtons, "Undo", UIKit.Card, 18f, fy + 58f, 120f, 54f, () => { Sfx.Play("click"); draft = e.data.look.Clone(); e.car.Rebuild(draft); RebuildPanel(); }, 22, changes > 0);
            UIKit.Button(face, panelButtons, shortBy > 0 && changes > 0 ? "Need " + UIKit.Money(shortBy) + " more" : "Apply", UIKit.Signal, 146f, fy + 58f, 272f, 54f, ApplyLook, 22, changes > 0 && shortBy <= 0);
        }

        static string OptionTag(PartOption o, bool fitted, bool factory)
        {
            string bonus = factory || o.bonus == 0 ? "" : "  +" + o.bonus + "% pay";
            if (fitted) return "On the car" + bonus;
            return (o.price > 0 ? UIKit.Money(o.price) + " coins" : "Free") + bonus;
        }

        void Choose(string optionId)
        {
            OwnedEntity e = garage.Own(uid);
            if (e == null) return;
            Sfx.Play("click");
            draft.Set(tab, optionId);
            if (tab == "stripeColor" && draft.stripe == "none") draft.stripe = "twin";
            e.car.Rebuild(draft);
            RebuildPanel();
        }

        void ApplyLook()
        {
            int cost;
            string err = Game.ApplyLook(uid, draft, out cost);
            if (err != null) { Nope(err); return; }
            Sfx.Play("buy");
            Toast(cost > 0 ? "Fitted. " + UIKit.Money(cost) + " coins spent" : "Fitted.", false);
            garage.StopSpin(uid);
            panel = "car"; draft = null;
            OwnedEntity e = garage.Own(uid);
            if (e != null) rig.Focus(Town.SlotPos(e.data.slot) + Vector3.up * 0.7f, 5.4f, PanelShare);
            RebuildPanel();
        }

        void ConfirmSell()
        {
            OwnedEntity e = garage.Own(uid);
            if (e == null) return;
            string carUid = uid;
            Confirm("Sell the " + e.spec.name + "?", "You get " + UIKit.Money(Game.SellValue(e.data)) + " coins. The car and everything fitted to it are gone for good.", "Sell", true, () =>
            {
                long value;
                string err = Game.SellCar(carUid, out value);
                if (err != null) { Nope(err); return; }
                Sfx.Play("buy");
                ClosePanel();
                Toast("Sold for " + UIKit.Money(value) + " coins", false);
            });
        }

        void BuildDealer(RectTransform face, float height)
        {
            SaveData s = Game.S;
            int used = s.cars.Count;
            Header(face, used + " of " + s.slots + " parking slots in use", "Dealership");
            const int perPage = 5;
            int pages = Mathf.Max(1, Mathf.CeilToInt(Catalog.Cars.Count / (float)perPage));
            dealerPage = Mathf.Clamp(dealerPage, 0, pages - 1);
            float y = 82f;
            for (int i = dealerPage * perPage; i < Mathf.Min(Catalog.Cars.Count, (dealerPage + 1) * perPage); i++)
            {
                CarSpec c = Catalog.Cars[i];
                bool locked = s.level < c.level, on = c.id == dealerPick;
                RectTransform row = Row(face, y, 60f, on ? UIKit.Ink : UIKit.Card, () => PickDealer(c.id));
                Put(row, c.name.ToUpperInvariant(), 24, on ? UIKit.Paper : locked ? UIKit.Muted : UIKit.Ink, 12f, 2f, 230f, 28f).horizontalOverflow = HorizontalWrapMode.Overflow;
                Put(row, c.maker + " · " + c.cls, 14, on ? UIKit.Mist : UIKit.Muted, 12f, 29f, 250f, 20f, TextAnchor.MiddleLeft, false).horizontalOverflow = HorizontalWrapMode.Overflow;
                Put(row, locked ? "LEVEL " + c.level : UIKit.Money(c.price), 22, on ? UIKit.Coin : locked ? UIKit.Muted : UIKit.Ink, 250f, 0f, 132f, 52f, TextAnchor.MiddleRight);
                y += 66f;
            }
            float py = 82f + perPage * 66f + 2f;
            UIKit.Button(face, panelButtons, "<", UIKit.Card, 18f, py, 70f, 44f, () => { Sfx.Play("click"); dealerPage--; RebuildPanel(); }, 24, dealerPage > 0);
            Put(face, "PAGE " + (dealerPage + 1) + " OF " + pages, 16, UIKit.Muted, 96f, py, PanelW - 216f, 40f, TextAnchor.MiddleCenter);
            UIKit.Button(face, panelButtons, ">", UIKit.Card, PanelW - 114f, py, 70f, 44f, () => { Sfx.Play("click"); dealerPage++; RebuildPanel(); }, 24, dealerPage < pages - 1);

            float fy = height - 106f;
            CarSpec pick = Catalog.FindCar(dealerPick);
            if (pick == null)
            {
                Put(face, "Tap a car to see it in your lot.", 17, UIKit.Steel, 20f, fy, PanelW - 44f, 44f, TextAnchor.UpperLeft, false);
                return;
            }
            int pct = Mathf.RoundToInt((pick.JobMultiplier - 1f) * 100f);
            Put(face, pct > 0 ? "Runs pay " + pct + "% more in this car" : "Standard pay on runs", 16, UIKit.Muted, 20f, fy - 22f, PanelW - 44f, 22f, TextAnchor.MiddleLeft, false);
            string label; bool can = false;
            if (s.level < pick.level) label = "Reach level " + pick.level;
            else if (Game.FreeSlot() < 0) label = "No free parking slot";
            else if (s.coins < pick.price) label = "Need " + UIKit.Money(pick.price - s.coins) + " more";
            else { label = "Buy for " + UIKit.Money(pick.price); can = true; }
            UIKit.Button(face, panelButtons, label, UIKit.Signal, 18f, fy + 6f, PanelW - 42f, 56f, BuyPick, 24, can);
        }

        void PickDealer(string model)
        {
            Sfx.Play("click");
            dealerPick = model;
            garage.ShowPreview(Catalog.FindCar(model));
            if (garage.HasPreview) rig.Focus(garage.PreviewPos + Vector3.up * 0.7f, 5.4f, PanelShare);
            else rig.Home();
            RebuildPanel();
        }

        void BuyPick()
        {
            OwnedCar car;
            string err = Game.BuyCar(dealerPick, out car);
            if (err != null) { Nope(err); return; }
            Sfx.Play("buy");
            garage.ClearPreview();
            garage.Sync();
            Toast("The " + Catalog.FindCar(car.model).name + " is in slot " + (car.slot + 1), false);
            panel = null;
            OpenCar(car.uid);
        }

        void BuildMenu(RectTransform face)
        {
            SaveData s = Game.S;
            Header(face, Catalog.Title + " · version " + Catalog.Version, "Menu");
            RectTransform row = Row(face, 90f, 56f, UIKit.Card, () => { Game.SetSound(!Game.S.sound); Sfx.Play("click"); RebuildPanel(); });
            Put(row, "SOUND", 22, UIKit.Ink, 12f, 0f, 200f, 48f);
            Put(row, s.sound ? "ON" : "OFF", 22, s.sound ? UIKit.Ok : UIKit.Muted, 250f, 0f, 132f, 48f, TextAnchor.MiddleRight);
            Put(face, "Customers served: " + s.served.ToString("N0"), 18, UIKit.Steel, 20f, 162f, PanelW - 44f, 24f, TextAnchor.MiddleLeft, false);
            Put(face, "Runs finished: " + s.runsDone.ToString("N0"), 18, UIKit.Steel, 20f, 188f, PanelW - 44f, 24f, TextAnchor.MiddleLeft, false);
            Put(face, "Coins earned: " + UIKit.Money(s.earned), 18, UIKit.Steel, 20f, 214f, PanelW - 44f, 24f, TextAnchor.MiddleLeft, false);
            UIKit.Button(face, panelButtons, "Start over", UIKit.Card, 18f, 260f, PanelW - 42f, 50f, () =>
                Confirm("Start over?", "This wipes your cars, coins and level on this device. It cannot be undone.", "Wipe and restart", true, () =>
                {
                    ClosePanel();
                    Game.Reset();
                    garage.Sync();
                    ShowStarter();
                }), 20);
            Put(face, "Made by @SlowCD7. Every car in this game is an invented design.", 14, UIKit.Muted, 20f, 326f, PanelW - 44f, 44f, TextAnchor.UpperLeft, false);
        }

        // ---------- dialogs ----------
        RectTransform OpenDialog(float w, float h, bool locked)
        {
            UIKit.Clear(dialogLayer);
            dialogButtons.Clear();
            dialogOpen = true; dialogLocked = locked;
            Image scrim = UIKit.Plate(dialogLayer, new Color(0.08f, 0.125f, 0.17f, 0.66f), "Scrim");
            scrim.sprite = null; scrim.type = Image.Type.Simple;
            UIKit.Fill(scrim.rectTransform);
            RectTransform outer;
            RectTransform face = UIKit.Framed(dialogLayer, UIKit.Paper, out outer, "Dialog");
            UIKit.Center(outer, w, h);
            return face;
        }

        void CloseDialog()
        {
            UIKit.Clear(dialogLayer);
            dialogButtons.Clear();
            dialogOpen = false; dialogLocked = false;
        }

        void Confirm(string title, string bodyText, string okLabel, bool danger, Action onOk)
        {
            RectTransform face = OpenDialog(520f, 250f, false);
            Put(face, title.ToUpperInvariant(), 34, UIKit.Ink, 24f, 16f, 466f, 44f);
            Put(face, bodyText, 18, UIKit.Steel, 24f, 66f, 466f, 90f, TextAnchor.UpperLeft, false);
            UIKit.Button(face, dialogButtons, "Cancel", UIKit.Card, 24f, 168f, 226f, 56f, () => { Sfx.Play("click"); CloseDialog(); });
            UIKit.Button(face, dialogButtons, okLabel, danger ? UIKit.Bad : UIKit.Signal, 264f, 168f, 226f, 56f, () => { CloseDialog(); onOk(); }, 22);
        }

        void ConfirmSlot()
        {
            int price = Game.NextSlotPrice();
            if (price < 0 || dialogOpen) return;
            Sfx.Play("click");
            if (Game.S.coins < price) { Nope("Parking slot " + (Game.S.slots + 1) + " costs " + UIKit.Money(price) + " coins."); return; }
            Confirm("Open slot " + (Game.S.slots + 1) + "?", "One more parking slot means one more car out earning. It costs " + UIKit.Money(price) + " coins.", "Buy slot", false, () =>
            {
                string err = Game.BuySlot();
                if (err != null) { Nope(err); return; }
                Sfx.Play("buy"); garage.Sync(); Toast("Slot " + Game.S.slots + " is open", false);
            });
        }

        void ConfirmStall()
        {
            int price = Game.NextStallPrice();
            if (price < 0 || dialogOpen) return;
            Sfx.Play("click");
            if (Game.S.coins < price) { Nope("Service stall " + (Game.S.stalls + 1) + " costs " + UIKit.Money(price) + " coins."); return; }
            Confirm("Open stall " + (Game.S.stalls + 1) + "?", "Another service stall lets you work on two customers at once. It costs " + UIKit.Money(price) + " coins.", "Buy stall", false, () =>
            {
                string err = Game.BuyStall();
                if (err != null) { Nope(err); return; }
                Sfx.Play("buy"); garage.Sync(); Toast("Stall " + Game.S.stalls + " is open", false);
            });
        }

        public void ShowStarter()
        {
            RectTransform face = OpenDialog(700f, 330f, true);
            Put(face, "WELCOME TO " + Catalog.Title.ToUpperInvariant(), 15, UIKit.Muted, 24f, 14f, 640f, 20f);
            Put(face, "PICK YOUR FIRST CAR", 36, UIKit.Ink, 24f, 34f, 640f, 44f);
            Put(face, "It is free. Send it on runs, serve the customers who pull in, then spend the coins on parts. Every part makes the car earn more.", 17, UIKit.Steel, 24f, 84f, 640f, 60f, TextAnchor.UpperLeft, false);
            int i = 0;
            foreach (CarSpec spec in Catalog.Cars)
            {
                if (!spec.starter || i >= 3) continue;
                CarSpec c = spec;
                RectTransform outer;
                RectTransform card = UIKit.Framed(face, UIKit.Card, out outer, "Starter");
                UIKit.Box(outer, 24f + i * 218f, 160f, 208f, 130f);
                Image dot = UIKit.Shape(card, UIKit.circle, Mats.Hex(Catalog.Paint.Find(c.def.paint).hex), "Colour"); UIKit.Box(dot.rectTransform, 12f, 12f, 26f, 26f);
                Put(card, c.name.ToUpperInvariant(), 30, UIKit.Ink, 12f, 44f, 184f, 36f);
                Put(card, c.maker + " · " + c.cls, 14, UIKit.Muted, 12f, 82f, 184f, 22f, TextAnchor.MiddleLeft, false);
                dialogButtons.Add(new UIButton { rt = outer, onClick = () =>
                {
                    CloseDialog();
                    Game.PickStarter(c.id);
                    garage.Sync();
                    Sfx.Play("buy");
                    Toast("The " + c.name + " is yours", false);
                } });
                i++;
            }
        }

        void ShowLevelUps(List<LevelUp> ups)
        {
            if (ups == null || ups.Count == 0) return;
            int bonus = 0; List<string> unlocked = new List<string>();
            foreach (LevelUp u in ups) { bonus += u.bonus; unlocked.AddRange(u.unlocked); }
            Sfx.Play("level");
            RectTransform face = OpenDialog(480f, 300f, false);
            Put(face, "LEVEL UP", 15, UIKit.Muted, 24f, 14f, 426f, 20f, TextAnchor.MiddleCenter);
            Put(face, "LEVEL " + ups[ups.Count - 1].level, 60, UIKit.Signal, 24f, 34f, 426f, 70f, TextAnchor.MiddleCenter);
            Put(face, "Bonus: " + UIKit.Money(bonus) + " coins", 20, UIKit.Ink, 24f, 108f, 426f, 28f, TextAnchor.MiddleCenter);
            if (unlocked.Count > 0) Put(face, "Now available: " + string.Join(", ", unlocked.ToArray()), 16, UIKit.Steel, 24f, 140f, 426f, 60f, TextAnchor.UpperCenter, false);
            UIKit.Button(face, dialogButtons, "Keep going", UIKit.Signal, 24f, 216f, 426f, 56f, () => { Sfx.Play("click"); CloseDialog(); });
        }

        // ---------- toasts and floating pay ----------
        public void Toast(string text, bool bad)
        {
            RectTransform outer;
            RectTransform face = UIKit.Framed(toastLayer, bad ? UIKit.Bad : UIKit.Ink, out outer, "Toast");
            float w = Mathf.Min(CanvasW - 40f, 60f + text.Length * 9.5f);
            outer.anchorMin = outer.anchorMax = new Vector2(0.5f, 1f); outer.pivot = new Vector2(0.5f, 1f);
            outer.sizeDelta = new Vector2(w, 44f);
            Text t = UIKit.Label(face, text, 18, bad ? Color.white : UIKit.Paper, TextAnchor.MiddleCenter, false);
            UIKit.Fill(t.rectTransform, 10f, 0f, 10f, 2f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            floaters.Add(new Floater { rt = outer, life = 2.6f, from = new Vector2(0f, -(SafeT + 84f)), rises = false });
            LayoutToasts();
        }

        void LayoutToasts()
        {
            int n = 0;
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                if (floaters[i].rises) continue;
                floaters[i].rt.anchoredPosition = floaters[i].from + new Vector2(0f, -n * 50f);
                n++;
            }
        }

        void Nope(string why) { Sfx.Play("nope"); Toast(why, true); }

        void Paid(Vector3 world, int coins, int xp, List<LevelUp> ups)
        {
            Sfx.Play("coin");
            Text t = UIKit.Label(floatLayer, "+" + UIKit.Money(coins), 34, UIKit.Coin, TextAnchor.MiddleCenter);
            RectTransform rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0f); rt.sizeDelta = new Vector2(220f, 44f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            floaters.Add(new Floater { rt = rt, life = 1.2f, from = rig.ToScreen(world) / Scale, rises = true });
            ShowLevelUps(ups);
        }

        // ---------- markers over the 3D scene ----------
        MarkerView MakeView(Marker m)
        {
            MarkerView v = new MarkerView { kind = m.kind };
            RectTransform outer;
            v.rt = UIKit.Node("Marker " + m.id, markerLayer);
            v.rt.anchorMin = v.rt.anchorMax = Vector2.zero; v.rt.pivot = new Vector2(0.5f, 0f);
            switch (m.kind)
            {
                case MarkerKind.Timer:
                {
                    v.rt.sizeDelta = new Vector2(124f, 104f);
                    Image disc = UIKit.Shape(v.rt, UIKit.circle, UIKit.Ink, "Disc"); UIKit.Box(disc.rectTransform, 24f, 0f, 76f, 76f);
                    Image face = UIKit.Shape(disc.rectTransform, UIKit.circle, UIKit.Steel, "Face"); UIKit.Fill(face.rectTransform, 3f, 3f, 3f, 3f);
                    v.fill = UIKit.Shape(disc.rectTransform, UIKit.ring, m.color, "Wheel"); UIKit.Fill(v.fill.rectTransform, 5f, 5f, 5f, 5f);
                    v.fill.type = Image.Type.Filled; v.fill.fillMethod = Image.FillMethod.Radial360; v.fill.fillOrigin = 2; v.fill.fillClockwise = true;
                    v.text = UIKit.Label(disc.rectTransform, "", 19, UIKit.Paper, TextAnchor.MiddleCenter); UIKit.Fill(v.text.rectTransform);
                    v.text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    Image tag = UIKit.Plate(v.rt, UIKit.Ink, "Tag"); UIKit.Box(tag.rectTransform, 0f, 80f, 124f, 24f);
                    v.sub = UIKit.Label(tag.rectTransform, "", 14, UIKit.Paper, TextAnchor.MiddleCenter); UIKit.Fill(v.sub.rectTransform);
                    v.sub.horizontalOverflow = HorizontalWrapMode.Overflow;
                    break;
                }
                case MarkerKind.Alert:
                {
                    v.rt.sizeDelta = new Vector2(196f, 62f);
                    RectTransform face = UIKit.Framed(v.rt, UIKit.Card, out outer, "Bubble"); UIKit.Fill(outer);
                    Image badge = UIKit.Shape(face, UIKit.circle, m.color, "Badge"); UIKit.Box(badge.rectTransform, 8f, 8f, 38f, 38f);
                    Text bang = UIKit.Label(badge.rectTransform, "!", 28, Color.white, TextAnchor.MiddleCenter); UIKit.Fill(bang.rectTransform);
                    v.text = UIKit.Label(face, "", 19, UIKit.Ink); UIKit.Box(v.text.rectTransform, 54f, 4f, 134f, 24f); v.text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    v.sub = UIKit.Label(face, "", 16, UIKit.Muted); UIKit.Box(v.sub.rectTransform, 54f, 26f, 134f, 22f);
                    Image track = UIKit.Plate(face, UIKit.Paper2, "Patience"); UIKit.Box(track.rectTransform, 54f, 46f, 128f, 5f);
                    v.fill = UIKit.Plate(track.rectTransform, UIKit.Signal, "Left");
                    break;
                }
                case MarkerKind.Coin:
                {
                    v.rt.sizeDelta = new Vector2(132f, 54f);
                    RectTransform face = UIKit.Framed(v.rt, UIKit.Coin, out outer, "Pay"); UIKit.Fill(outer);
                    v.text = UIKit.Label(face, "", 28, UIKit.Ink, TextAnchor.MiddleCenter); UIKit.Fill(v.text.rectTransform);
                    v.text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    break;
                }
                case MarkerKind.Hint:
                {
                    v.rt.sizeDelta = new Vector2(340f, 46f);
                    RectTransform face = UIKit.Framed(v.rt, UIKit.Paper, out outer, "Hint"); UIKit.Fill(outer);
                    v.text = UIKit.Label(face, "", 19, UIKit.Ink, TextAnchor.MiddleCenter); UIKit.Fill(v.text.rectTransform);
                    v.text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    break;
                }
                default:    // buy a slot or a stall
                {
                    v.rt.sizeDelta = new Vector2(190f, 46f);
                    RectTransform face = UIKit.Framed(v.rt, UIKit.Paper, out outer, "Buy"); UIKit.Fill(outer);
                    v.text = UIKit.Label(face, "", 19, UIKit.Ink, TextAnchor.MiddleCenter); UIKit.Fill(v.text.rectTransform);
                    v.text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    break;
                }
            }
            return v;
        }

        void UpdateMarkers()
        {
            markerButtons.Clear();
            foreach (MarkerView v in views.Values) v.seen = false;
            bool hide = Customizing;
            foreach (Marker m in garage.markers)
            {
                if (hide) break;
                if (panel != null && (m.kind == MarkerKind.BuySlot || m.kind == MarkerKind.BuyStall || m.kind == MarkerKind.Hint)) continue;
                MarkerView v;
                if (!views.TryGetValue(m.id, out v) || v.kind != m.kind)
                {
                    if (v != null) UnityEngine.Object.Destroy(v.rt.gameObject);
                    v = MakeView(m);
                    views[m.id] = v;
                }
                v.seen = true;
                Vector2 at = rig.ToScreen(m.world) / Scale;
                switch (m.kind)
                {
                    case MarkerKind.Timer:
                        v.fill.fillAmount = Mathf.Clamp01(m.progress); v.text.text = m.text; v.sub.text = (m.sub ?? "").ToUpperInvariant();
                        break;
                    case MarkerKind.Alert:
                        v.text.text = m.text.ToUpperInvariant(); v.sub.text = "Pays " + m.sub + "  ·  tap to start";
                        v.fill.rectTransform.anchorMin = Vector2.zero; v.fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(m.progress), 1f);
                        v.fill.rectTransform.offsetMin = Vector2.zero; v.fill.rectTransform.offsetMax = Vector2.zero;
                        break;
                    case MarkerKind.Coin:
                        v.text.text = m.text; at.y += Mathf.Sin(Time.unscaledTime * 5f) * 4f;
                        break;
                    case MarkerKind.Hint:
                        v.text.text = m.text.ToUpperInvariant(); at.y += Mathf.Sin(Time.unscaledTime * 4f) * 3f;
                        break;
                    default:
                        v.text.text = "+ " + m.text.ToUpperInvariant() + "  ·  " + m.sub;
                        break;
                }
                v.rt.anchoredPosition = at;
                if (m.onTap != null) markerButtons.Add(new UIButton { rt = v.rt, onClick = m.onTap });
            }
            List<string> dead = null;
            foreach (KeyValuePair<string, MarkerView> kv in views)
                if (!kv.Value.seen) { if (dead == null) dead = new List<string>(); dead.Add(kv.Key); }
            if (dead != null) foreach (string id in dead) { UnityEngine.Object.Destroy(views[id].rt.gameObject); views.Remove(id); }
        }

        // ---------- every frame ----------
        static bool Hit(UIButton b, Vector2 screen)
        {
            return b.rt != null && b.rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(b.rt, screen, null);
        }

        UIButton Find(Vector2 screen)
        {
            if (dialogOpen)
            {
                for (int i = dialogButtons.Count - 1; i >= 0; i--) if (Hit(dialogButtons[i], screen)) return dialogButtons[i];
                return null;
            }
            for (int i = panelButtons.Count - 1; i >= 0; i--) if (Hit(panelButtons[i], screen)) return panelButtons[i];
            if (panelOuter != null && RectTransformUtility.RectangleContainsScreenPoint(panelOuter, screen, null)) return null;
            for (int i = hudButtons.Count - 1; i >= 0; i--) if (Hit(hudButtons[i], screen)) return hudButtons[i];
            for (int i = markerButtons.Count - 1; i >= 0; i--) if (Hit(markerButtons[i], screen)) return markerButtons[i];
            return null;
        }

        bool Covers(Vector2 screen)
        {
            if (dialogOpen) return true;
            return panelOuter != null && RectTransformUtility.RectangleContainsScreenPoint(panelOuter, screen, null);
        }

        /// <summary>Android back button or Escape. Returns false when there was nothing to close.</summary>
        public bool Back()
        {
            if (dialogOpen) { if (!dialogLocked) CloseDialog(); return true; }
            if (panel == "custom") { LeavePanel(); panel = "car"; draft = null; OpenCarQuiet(); return true; }
            if (panel != null) { ClosePanel(); return true; }
            return false;
        }

        void OpenCarQuiet()
        {
            OwnedEntity e = garage.Own(uid);
            if (e == null) { ClosePanel(); return; }
            rig.Focus(Town.SlotPos(e.data.slot) + Vector3.up * 0.7f, 5.4f, PanelShare);
            RebuildPanel();
        }

        /// <summary>Handle taps on the interface. Call before the 3D world looks at the pointer.</summary>
        public void Tick(float dt)
        {
            if (Screen.width != lastW || Screen.height != lastH)
            {
                lastW = Screen.width; lastH = Screen.height;
                BuildHud(); RebuildPanel();
            }
            if (dirty)
            {
                dirty = false;
                garage.Sync();
                RefreshHud();
                if (panel != null) RebuildPanel();
            }
            if (PointerInput.Back) Back();

            Vector2 pos = PointerInput.Position;
            if (PointerInput.Down)
            {
                pressed = Find(pos);
                PointerOnUI = pressed != null || Covers(pos);
            }
            if (PointerInput.Up)
            {
                UIButton was = pressed;
                pressed = null;
                if (was != null && was.enabled && Hit(was, pos) && was.onClick != null) was.onClick();
            }
            if (!PointerInput.Held && !PointerInput.Up) PointerOnUI = false;
        }

        /// <summary>Move markers and floating text. Call after the camera has moved.</summary>
        public void LateTick(float dt)
        {
            UpdateMarkers();
            bool removed = false;
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                Floater f = floaters[i];
                f.age += dt;
                if (f.age >= f.life) { UnityEngine.Object.Destroy(f.rt.gameObject); floaters.RemoveAt(i); removed = true; continue; }
                if (f.rises) f.rt.anchoredPosition = f.from + new Vector2(0f, 70f * (f.age / f.life));
            }
            if (removed) LayoutToasts();
        }
    }
}
