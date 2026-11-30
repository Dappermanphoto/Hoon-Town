using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoonTown
{
    public enum OwnState { Parked, Leaving, Away, Returning, Ready }
    public enum CustomerState { Arriving, Waiting, Working, Done, Leaving }

    /// <summary>One of the player's cars as it exists in the scene.</summary>
    public class OwnedEntity
    {
        public OwnedCar data;
        public CarSpec spec;
        public CarVisual car;
        public OwnState state;
        public Vehicle vehicle;
        public float spin;          // extra turn while the player drags it on the customize screen
        public bool spinning;
    }

    /// <summary>A passing driver who pulled in for a service.</summary>
    public class Customer
    {
        public int stall;
        public CarSpec spec;
        public CarVisual car;
        public Vehicle vehicle;
        public Service service;
        public CustomerState state;
        public float waited, worked;
        public float lift;
    }

    public enum MarkerKind { Alert, Timer, Coin, BuySlot, BuyStall, Hint }

    /// <summary>A floating marker the UI draws over the 3D scene: a timer wheel, a coin, a request.</summary>
    public struct Marker
    {
        public string id;
        public MarkerKind kind;
        public Vector3 world;
        public float progress;      // 0 to 1 for wheels
        public string text, sub;
        public Color color;
        public Action onTap;
    }

    /// <summary>
    /// Runs the lot: the player's cars in their slots, customers in the stalls, runs and services.
    /// </summary>
    public class Garage
    {
        public readonly Dictionary<string, OwnedEntity> own = new Dictionary<string, OwnedEntity>();
        public readonly Customer[] stalls = new Customer[Catalog.MaxStalls];
        public readonly List<Marker> markers = new List<Marker>();

        // The UI hooks into these.
        public Action<string> onOwnTapped;
        public Action onBuySlot, onBuyStall;
        public Action<Vector3, int, int, List<LevelUp>> onPaid;    // where, coins, xp, level-ups
        public Action<string> onToast;

        readonly TrafficSystem traffic;
        readonly WorldRefs world;
        readonly Transform root;
        float nextCustomer = 4f;
        CarVisual preview;
        int previewSlot = -1;
        public bool showHint = true;

        public Garage(TrafficSystem traffic, WorldRefs world)
        {
            this.traffic = traffic;
            this.world = world;
            root = new GameObject("Lot Cars").transform;
            Sync();
        }

        // ---------- the player's cars ----------
        /// <summary>Make the scene match the save: add missing cars, drop sold ones, refresh looks and locks.</summary>
        public void Sync()
        {
            List<string> gone = new List<string>();
            foreach (KeyValuePair<string, OwnedEntity> kv in own) if (Game.Car(kv.Key) == null) gone.Add(kv.Key);
            foreach (string uid in gone)
            {
                OwnedEntity e = own[uid];
                if (e.vehicle != null) traffic.Remove(e.vehicle, false);
                if (e.car != null) UnityEngine.Object.Destroy(e.car.gameObject);
                own.Remove(uid);
            }
            foreach (OwnedCar data in Game.S.cars)
            {
                OwnedEntity e;
                if (!own.TryGetValue(data.uid, out e))
                {
                    e = new OwnedEntity { data = data, spec = Catalog.FindCar(data.model) };
                    e.car = CarFactory.Create(e.spec, data.look, root);
                    own[data.uid] = e;
                    if (data.run == "") Park(e, OwnState.Parked);
                    else if (Game.RunDone(data)) Park(e, OwnState.Ready);
                    else { e.state = OwnState.Away; e.car.gameObject.SetActive(false); }
                }
                else
                {
                    e.data = data;
                    if (e.car.look == null || e.car.look.Signature() != data.look.Signature()) e.car.Rebuild(data.look);
                }
            }
            for (int i = 0; i < Catalog.MaxSlots; i++) if (world.slotLocked[i] != null) world.slotLocked[i].SetActive(i >= Game.S.slots);
            for (int j = 0; j < Catalog.MaxStalls; j++) if (world.stallLocked[j] != null) world.stallLocked[j].SetActive(j >= Game.S.stalls);
        }

        void Park(OwnedEntity e, OwnState state)
        {
            e.state = state;
            e.vehicle = null;
            e.spin = 0f; e.spinning = false;
            e.car.gameObject.SetActive(true);
            e.car.transform.SetParent(root, false);
            e.car.transform.SetPositionAndRotation(Town.SlotPos(e.data.slot), Town.SlotRot);
        }

        public OwnedEntity Own(string uid)
        {
            OwnedEntity e;
            return uid != null && own.TryGetValue(uid, out e) ? e : null;
        }

        public string SendOnRun(string uid, string runId)
        {
            OwnedEntity e = Own(uid);
            if (e == null) return "That car is gone.";
            if (e.state != OwnState.Parked) return "This car is busy.";
            string err = Game.StartRun(uid, runId);
            if (err != null) return err;
            e.spin = 0f; e.spinning = false;
            e.car.transform.SetPositionAndRotation(Town.SlotPos(e.data.slot), Town.SlotRot);
            e.state = OwnState.Leaving;
            e.vehicle = traffic.Launch(e.car, Town.OwnOut(e.data.slot), false, v =>
            {
                traffic.Remove(v, false);
                e.vehicle = null;
                e.car.gameObject.SetActive(false);
                if (e.state == OwnState.Leaving) e.state = OwnState.Away;
            });
            e.vehicle.cruise = 9f;
            return null;
        }

        void BringHome(OwnedEntity e)
        {
            Route route = Town.OwnIn(e.data.slot);
            if (!traffic.StartClear(route)) return;     // try again next frame
            e.state = OwnState.Returning;
            e.car.gameObject.SetActive(true);
            e.vehicle = traffic.Launch(e.car, route, true, v =>
            {
                traffic.Remove(v, false);
                Park(e, OwnState.Ready);
            });
            e.vehicle.cruise = 9f;
        }

        public void CollectRun(string uid)
        {
            OwnedEntity e = Own(uid);
            if (e == null || e.state != OwnState.Ready) return;
            int coins, xp; List<LevelUp> ups;
            if (!Game.CollectRun(uid, out coins, out xp, out ups)) return;
            e.state = OwnState.Parked;
            if (onPaid != null) onPaid(e.car.transform.position + Vector3.up * 1.6f, coins, xp, ups);
        }

        /// <summary>Turn a parked car on the spot while the player drags on the customize screen.</summary>
        public void Spin(string uid, float degrees)
        {
            OwnedEntity e = Own(uid);
            if (e == null || (e.state != OwnState.Parked && e.state != OwnState.Ready)) return;
            e.spinning = true;
            e.spin += degrees;
            e.car.transform.rotation = Town.SlotRot * Quaternion.Euler(0f, e.spin, 0f);
        }

        public void StopSpin(string uid)
        {
            OwnedEntity e = Own(uid);
            if (e != null) e.spinning = false;
        }

        /// <summary>Show a car from the dealership in the first free slot, before it is bought.</summary>
        public void ShowPreview(CarSpec spec)
        {
            ClearPreview();
            int slot = Game.FreeSlot();
            if (spec == null || slot < 0) return;
            preview = CarFactory.Create(spec, spec.def, root);
            preview.transform.SetPositionAndRotation(Town.SlotPos(slot), Town.SlotRot);
            previewSlot = slot;
        }

        public void ClearPreview()
        {
            if (preview != null) UnityEngine.Object.Destroy(preview.gameObject);
            preview = null; previewSlot = -1;
        }

        public bool HasPreview { get { return preview != null; } }
        public Vector3 PreviewPos { get { return previewSlot >= 0 ? Town.SlotPos(previewSlot) : Vector3.zero; } }

        // ---------- customers ----------
        void TrySpawnCustomer()
        {
            if (!Game.S.started) return;
            int stall = -1;
            for (int j = 0; j < Game.S.stalls; j++) if (stalls[j] == null) { stall = j; break; }
            if (stall < 0) return;
            Route route = Town.CustomerIn(stall);
            if (!traffic.StartClear(route)) { nextCustomer = 1f; return; }

            // Offer one of the three best services the player has unlocked.
            List<Service> open = new List<Service>();
            foreach (Service s in Catalog.Services) if (s.level <= Game.S.level) open.Add(s);
            int from = Mathf.Max(0, open.Count - 3);
            Service service = open[UnityEngine.Random.Range(from, open.Count)];

            CarSpec spec = TrafficSystem.RandomSpec(Mathf.Clamp(1 + Game.S.level / 2, 2, 6));
            Customer c = new Customer { stall = stall, spec = spec, service = service, state = CustomerState.Arriving };
            c.car = CarFactory.Create(spec, TrafficSystem.RandomLook(spec), root);
            c.vehicle = traffic.Launch(c.car, route, true, v =>
            {
                c.state = CustomerState.Waiting;
                c.car.transform.SetPositionAndRotation(Town.StallPos(stall), Town.StallRot);
            });
            c.vehicle.cruise = 9f;
            stalls[stall] = c;
            nextCustomer = UnityEngine.Random.Range(Catalog.CustomerMinGap, Catalog.CustomerMaxGap);
        }

        public void StartService(Customer c)
        {
            if (c == null || c.state != CustomerState.Waiting) return;
            c.state = CustomerState.Working;
            c.worked = 0f;
            if (onToast != null) onToast(c.service.name + " started");
        }

        public void FinishService(Customer c)
        {
            if (c == null || c.state != CustomerState.Done) return;
            int coins, xp;
            List<LevelUp> ups = Game.CompleteService(c.service, c.spec, out coins, out xp);
            if (onPaid != null) onPaid(c.car.transform.position + Vector3.up * 1.6f, coins, xp, ups);
            Leave(c);
        }

        void Leave(Customer c)
        {
            c.state = CustomerState.Leaving;
            c.car.SetLift(0f);
            if (stalls[c.stall] == c) stalls[c.stall] = null;
            Vehicle v = c.vehicle;
            if (v == null) { UnityEngine.Object.Destroy(c.car.gameObject); return; }
            v.route = Town.CustomerOut(c.stall);
            v.d = 0f; v.hint = 0; v.speed = 0f;
            v.parked = false; v.holdAtEnd = false;
            v.cruise = 9f;
            v.onEnd = done => traffic.Remove(done, true);
        }

        // ---------- every frame ----------
        public void Tick(float dt)
        {
            // Customers arriving at random.
            nextCustomer -= dt;
            if (nextCustomer <= 0f) { nextCustomer = 2f; TrySpawnCustomer(); }

            for (int j = 0; j < stalls.Length; j++)
            {
                Customer c = stalls[j];
                if (c == null) continue;
                if (c.state == CustomerState.Waiting)
                {
                    c.waited += dt;
                    if (c.waited > Catalog.CustomerPatience)
                    {
                        if (onToast != null) onToast("A customer got tired of waiting and left");
                        Leave(c);
                    }
                }
                else if (c.state == CustomerState.Working)
                {
                    c.worked += dt;
                    // Up on the lift at the start, back down just before the job is done.
                    float up = Mathf.Clamp01(c.worked / 1.2f), down = Mathf.Clamp01((c.service.secs - c.worked) / 1.2f);
                    c.lift = 0.75f * Mathf.SmoothStep(0f, 1f, Mathf.Min(up, down));
                    c.car.SetLift(c.lift);
                    if (c.worked >= c.service.secs) { c.state = CustomerState.Done; c.car.SetLift(0f); }
                }
            }

            // The player's cars coming back from runs, and easing back straight after being spun.
            foreach (OwnedEntity e in own.Values)
            {
                if (e.state == OwnState.Away && Game.RunDone(e.data)) BringHome(e);
                if (!e.spinning && Mathf.Abs(e.spin) > 0.01f && (e.state == OwnState.Parked || e.state == OwnState.Ready))
                {
                    e.spin = Mathf.Repeat(e.spin + 180f, 360f) - 180f;
                    e.spin = Mathf.MoveTowards(e.spin, 0f, 360f * dt);
                    e.car.transform.rotation = Town.SlotRot * Quaternion.Euler(0f, e.spin, 0f);
                }
            }

            BuildMarkers();
        }

        static string Clock(int secs)
        {
            int h = secs / 3600, m = (secs % 3600) / 60, s = secs % 60;
            return h > 0 ? h + ":" + m.ToString("00") + ":" + s.ToString("00") : m + ":" + s.ToString("00");
        }

        void BuildMarkers()
        {
            markers.Clear();
            for (int j = 0; j < stalls.Length; j++)
            {
                Customer c = stalls[j];
                if (c == null) continue;
                Customer cust = c;
                Vector3 above = Town.StallPos(j) + Vector3.up * (c.spec.H + 1.1f + c.lift);
                if (c.state == CustomerState.Waiting)
                    markers.Add(new Marker { id = "c" + j, kind = MarkerKind.Alert, world = above, progress = 1f - c.waited / Catalog.CustomerPatience,
                        text = c.service.name, sub = Game.ServicePayout(c.service, c.spec).ToString("N0"), color = Mats.Hex(c.service.hex), onTap = () => StartService(cust) });
                else if (c.state == CustomerState.Working)
                    markers.Add(new Marker { id = "c" + j, kind = MarkerKind.Timer, world = above, progress = c.worked / c.service.secs,
                        text = Clock(Mathf.CeilToInt(c.service.secs - c.worked)), sub = c.service.name, color = Mats.Hex(c.service.hex) });
                else if (c.state == CustomerState.Done)
                    markers.Add(new Marker { id = "c" + j, kind = MarkerKind.Coin, world = above, text = "+" + Game.ServicePayout(c.service, c.spec).ToString("N0"), onTap = () => FinishService(cust) });
            }
            bool anyBusy = false;
            foreach (OwnedEntity e in own.Values)
            {
                string uid = e.data.uid;
                Vector3 above = Town.SlotPos(e.data.slot) + Vector3.up * (e.spec.H + 1.1f);
                if (e.state == OwnState.Leaving || e.state == OwnState.Away || e.state == OwnState.Returning)
                {
                    anyBusy = true;
                    Run run = Catalog.FindRun(e.data.run);
                    markers.Add(new Marker { id = "o" + uid, kind = MarkerKind.Timer, world = Town.SlotPos(e.data.slot) + Vector3.up * 1.4f, progress = Game.RunProgress(e.data),
                        text = e.state == OwnState.Returning ? "Back" : Clock(Game.RunLeft(e.data)), sub = run != null ? run.name : "", color = Mats.Hex("#ff5a1f") });
                }
                else if (e.state == OwnState.Ready)
                {
                    anyBusy = true;
                    Run run = Catalog.FindRun(e.data.run);
                    int pay = run != null ? Game.RunPayout(run, e.spec, Game.ModBonus(e.data)) : 0;
                    markers.Add(new Marker { id = "o" + uid, kind = MarkerKind.Coin, world = above, text = "+" + pay.ToString("N0"), onTap = () => CollectRun(uid) });
                }
            }
            if (showHint && Game.S.started && Game.S.runsDone == 0 && Game.S.served == 0 && !anyBusy && Game.S.cars.Count > 0)
            {
                OwnedCar first = Game.S.cars[0];
                markers.Add(new Marker { id = "hint", kind = MarkerKind.Hint, world = Town.SlotPos(first.slot) + Vector3.up * 3.2f, text = "Tap your car to send it on a run" });
            }
            int slotPrice = Game.NextSlotPrice();
            if (slotPrice >= 0)
                markers.Add(new Marker { id = "buyslot", kind = MarkerKind.BuySlot, world = Town.SlotPos(Game.S.slots) + Vector3.up * 0.8f, text = "Slot " + (Game.S.slots + 1), sub = slotPrice.ToString("N0"), onTap = () => { if (onBuySlot != null) onBuySlot(); } });
            int stallPrice = Game.NextStallPrice();
            if (stallPrice >= 0)
                markers.Add(new Marker { id = "buystall", kind = MarkerKind.BuyStall, world = Town.StallPos(Game.S.stalls) + Vector3.up * 0.8f, text = "Stall " + (Game.S.stalls + 1), sub = stallPrice.ToString("N0"), onTap = () => { if (onBuyStall != null) onBuyStall(); } });
        }

        /// <summary>A tap on the 3D scene. Picks whatever car is closest to the finger.</summary>
        public bool HandleTap(Vector2 screen, Camera cam, float reach)
        {
            float best = reach * reach;
            Action act = null;
            for (int j = 0; j < stalls.Length; j++)
            {
                Customer c = stalls[j];
                if (c == null || (c.state != CustomerState.Waiting && c.state != CustomerState.Done)) continue;
                Customer cust = c;
                float d = ScreenDistance(cam, Town.StallPos(j) + Vector3.up * 0.8f, screen);
                if (d < best) { best = d; act = c.state == CustomerState.Waiting ? (Action)(() => StartService(cust)) : () => FinishService(cust); }
            }
            foreach (OwnedEntity e in own.Values)
            {
                if (e.state != OwnState.Parked && e.state != OwnState.Ready) continue;
                string uid = e.data.uid;
                float d = ScreenDistance(cam, Town.SlotPos(e.data.slot) + Vector3.up * 0.8f, screen);
                if (d < best)
                {
                    best = d;
                    if (e.state == OwnState.Ready) act = () => CollectRun(uid);
                    else act = () => { if (onOwnTapped != null) onOwnTapped(uid); };
                }
            }
            if (act == null) return false;
            act();
            return true;
        }

        static float ScreenDistance(Camera cam, Vector3 world, Vector2 screen)
        {
            Vector3 p = cam.WorldToScreenPoint(world);
            float dx = p.x - screen.x, dy = p.y - screen.y;
            return dx * dx + dy * dy;
        }
    }
}
