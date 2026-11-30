using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoonTown
{
    /// <summary>A car that is being driven along a route.</summary>
    public class Vehicle
    {
        public CarVisual car;
        public Route route;
        public float d;                 // distance travelled along the route
        public float speed, cruise = 10f;
        public int hint;
        public bool holdAtEnd;          // brake to a stop at the end of the route
        public bool parked;             // stopped for good, stays as an obstacle
        public bool ambient;            // background traffic, removed when it leaves or jams
        public Vector3 pos, fwd = Vector3.forward;
        public Action<Vehicle> onEnd;
        public float stuck;
    }

    /// <summary>Background traffic, the traffic lights, and the driving rules every moving car follows.</summary>
    public class TrafficSystem
    {
        public readonly List<Vehicle> vehicles = new List<Vehicle>();
        public int maxAmbient = 12;

        readonly WorldRefs world;
        readonly Transform root;
        readonly Route[] through = new Route[4];
        readonly float[] nextSpawn = new float[4];
        static readonly float[] phaseLength = { 9f, 2f, 1.3f, 9f, 2f, 1.3f };
        int phase;
        float phaseTime;
        readonly Vehicle[] zoneOwner = new Vehicle[1];  // who is pulling out of the lot onto the street right now
        readonly Vehicle[] zoneFirst = new Vehicle[1];  // who has waited longest to pull out: they go next
        Vehicle backingOut;                             // one car at a time backs out of the parked row  // who is pulling out of each side of the lot right now
        readonly Material redOn, redOff, yellowOn, yellowOff, greenOn, greenOff;

        public TrafficSystem(WorldRefs world)
        {
            this.world = world;
            root = new GameObject("Traffic").transform;
            for (int i = 0; i < 4; i++) { through[i] = Town.Through(i); nextSpawn[i] = UnityEngine.Random.Range(0.5f, 4f); }
            redOn = Mats.Glow(Mats.Hex("#ff3b30"), 1.6f); redOff = Mats.Lit("#3d1512", 0.3f);
            yellowOn = Mats.Glow(Mats.Hex("#ffcc00"), 1.6f); yellowOff = Mats.Lit("#3d3208", 0.3f);
            greenOn = Mats.Glow(Mats.Hex("#34c759"), 1.6f); greenOff = Mats.Lit("#0f3319", 0.3f);
            ApplyLamps();
            // Start with a few cars already on the road, away from the intersection.
            for (int i = 0; i < 4; i++)
            {
                AddAmbient(through[i], UnityEngine.Random.Range(8f, Town.Far - 22f));
                AddAmbient(through[i], UnityEngine.Random.Range(Town.Far + 14f, Town.Far * 2f - 12f));
            }
        }

        // ---------- traffic lights ----------
        /// <summary>0 green, 1 yellow, 2 red.</summary>
        public int SignalState(int group)
        {
            if (group == Town.EastWest) return phase == 0 ? 0 : phase == 1 ? 1 : 2;
            return phase == 3 ? 0 : phase == 4 ? 1 : 2;
        }

        void ApplyLamps()
        {
            for (int g = 0; g < 2; g++)
            {
                int st = SignalState(g);
                foreach (MeshRenderer r in world.red[g]) r.sharedMaterial = st == 2 ? redOn : redOff;
                foreach (MeshRenderer r in world.yellow[g]) r.sharedMaterial = st == 1 ? yellowOn : yellowOff;
                foreach (MeshRenderer r in world.green[g]) r.sharedMaterial = st == 0 ? greenOn : greenOff;
            }
        }

        // ---------- cars ----------
        /// <summary>Starts driving a car along a route.</summary>
        public Vehicle Launch(CarVisual car, Route route, bool holdAtEnd, Action<Vehicle> onEnd, float startAt = 0f)
        {
            Vehicle v = new Vehicle { car = car, route = route, holdAtEnd = holdAtEnd, onEnd = onEnd, d = startAt };
            route.Sample(v.d, ref v.hint, out v.pos, out v.fwd);
            car.transform.SetParent(root, false);
            car.transform.SetPositionAndRotation(v.pos, Facing(v));
            vehicles.Add(v);
            return v;
        }

        /// <summary>Which way the car points: along its path, or the other way while it is backing up.</summary>
        static Quaternion Facing(Vehicle v)
        {
            return Quaternion.LookRotation(v.d < v.route.reverseUntil ? -v.fwd : v.fwd, Vector3.up);
        }

        public void Remove(Vehicle v, bool destroyCar)
        {
            vehicles.Remove(v);
            if (backingOut == v) backingOut = null;
            for (int z = 0; z < zoneOwner.Length; z++) if (zoneOwner[z] == v) zoneOwner[z] = null;
            if (destroyCar && v.car != null) UnityEngine.Object.Destroy(v.car.gameObject);
        }

        /// <summary>True when nothing is sitting near the start of a route.</summary>
        public bool StartClear(Route r, float radius = 11f)
        {
            Vector3 start = r.pts[0];
            for (int i = 0; i < vehicles.Count; i++)
                if ((vehicles[i].pos - start).sqrMagnitude < radius * radius) return false;
            return true;
        }

        /// <summary>A random car in a random colour, for background traffic and customers.</summary>
        public static CarSpec RandomSpec(int maxTier)
        {
            CarSpec pick = Catalog.Cars[0];
            float best = -1f;
            foreach (CarSpec c in Catalog.Cars)
            {
                if (c.tier > maxTier) continue;
                float roll = UnityEngine.Random.value / c.tier;    // cheaper cars are more common
                if (roll > best) { best = roll; pick = c; }
            }
            return pick;
        }

        public static CarLook RandomLook(CarSpec spec)
        {
            CarLook look = spec.def.Clone();
            look.paint = Catalog.Paint.list[UnityEngine.Random.Range(0, Catalog.Paint.list.Count)].id;
            if (UnityEngine.Random.value < 0.25f) look.wheels = "five";
            if (UnityEngine.Random.value < 0.12f) look.tint = "smoke";
            return look;
        }

        void AddAmbient(Route route, float startAt)
        {
            CarSpec spec = RandomSpec(6);
            CarVisual car = CarFactory.Create(spec, RandomLook(spec), root);
            Vehicle v = Launch(car, route, false, done => Remove(done, true), startAt);
            v.ambient = true;
            v.cruise = UnityEngine.Random.Range(8.5f, 11f);
            v.speed = v.cruise;
        }

        int AmbientCount()
        {
            int n = 0;
            for (int i = 0; i < vehicles.Count; i++) if (vehicles[i].ambient) n++;
            return n;
        }

        static float StopSpeed(float gap) { return gap <= 0.03f ? 0f : Mathf.Sqrt(2f * 4.5f * gap); }

        bool BoxBusy(Rect box, Vehicle self, float minSpeed, Vector3 flow = default(Vector3))
        {
            if (box.width <= 0f) return false;
            for (int i = 0; i < vehicles.Count; i++)
            {
                Vehicle o = vehicles[i];
                if (o == self || o.parked || o.speed < minSpeed) continue;
                if (flow != Vector3.zero && Vector3.Dot(o.fwd, flow) < 0.5f) continue;
                if (box.Contains(new Vector2(o.pos.x, o.pos.z))) return true;
            }
            return false;
        }

        public void Tick(float dt)
        {
            // Lights.
            phaseTime += dt;
            if (phaseTime >= phaseLength[phase]) { phaseTime = 0f; phase = (phase + 1) % phaseLength.Length; ApplyLamps(); }

            // New background cars at random intervals.
            for (int i = 0; i < 4; i++)
            {
                nextSpawn[i] -= dt;
                if (nextSpawn[i] > 0f) continue;
                if (AmbientCount() < maxAmbient && StartClear(through[i])) { AddAmbient(through[i], 0f); nextSpawn[i] = UnityEngine.Random.Range(3.5f, 9.5f); }
                else nextSpawn[i] = 1f;
            }

            // Cars leaving the lot go one at a time, and whoever has waited longest goes next.
            zoneFirst[0] = null;
            for (int i = 0; i < vehicles.Count; i++)
            {
                Vehicle w = vehicles[i];
                Route wr = w.route;
                if (wr.mergeZone < 0 || w.parked) continue;
                bool waiting = w.d < wr.yieldAt && wr.yieldAt - w.d < 1.5f && w.stuck > 1.5f;
                if (waiting && (zoneFirst[wr.mergeZone] == null || w.stuck > zoneFirst[wr.mergeZone].stuck)) zoneFirst[wr.mergeZone] = w;
            }
            if (backingOut != null && backingOut.d > backingOut.route.reverseUntil + 3f) backingOut = null;

            for (int i = vehicles.Count - 1; i >= 0; i--)
            {
                if (i >= vehicles.Count) continue;      // a callback may have removed more than one
                Step(vehicles[i], dt);
            }
        }

        void Step(Vehicle v, float dt)
        {
            if (v.parked || v.car == null) return;
            Route r = v.route;
            float target = v.cruise;

            // Ease off for a corner coming up, and keep to walking pace inside the lot.
            Vector3 aheadPos, aheadFwd; int h2 = v.hint;
            r.Sample(v.d + 4f, ref h2, out aheadPos, out aheadFwd);
            float turn = Vector3.Angle(v.fwd, aheadFwd);
            if (turn > 4f) target = Mathf.Min(target, Mathf.Lerp(v.cruise, 3.2f, Mathf.Clamp01(turn / 40f)));
            if (v.pos.x < Town.LotX1 + 0.5f && v.pos.z < Town.LotZ1 + 0.5f) target = Mathf.Min(target, 4.2f);

            if (v.holdAtEnd) target = Mathf.Min(target, StopSpeed(r.Length - v.d));

            // Backing out of a parking slot: wait for the aisle to be clear, one car at a time, then ease
            // back to the point where the car stops and pulls away forwards.
            bool reversing = v.d < r.reverseUntil;
            if (reversing)
            {
                if (v.d < 0.3f && backingOut != v)
                {
                    // Nothing in the patch, and nothing rolling towards it that would not stop in time.
                    Rect wide = new Rect(r.startBox.x - 5.5f, r.startBox.y - 5.5f, r.startBox.width + 11f, r.startBox.height + 11f);
                    if (backingOut == null && !BoxBusy(r.startBox, v, 0f) && !BoxBusy(wide, v, 0.2f)) backingOut = v;
                    else target = 0f;
                }
                target = Mathf.Min(target, 2.4f, StopSpeed((r.reverseUntil - v.d) * 0.5f) + 0.35f);
            }

            // Red and yellow lights.
            if (r.signal >= 0 && r.stopAt >= 0f && v.d < r.stopAt)
            {
                int st = SignalState(r.signal);
                float gap = r.stopAt - v.d;
                if (st == 2 || (st == 1 && gap > 6f)) target = Mathf.Min(target, StopSpeed(gap));
            }

            // Give way before joining a road.
            if (r.yieldAt >= 0f && v.d < r.yieldAt)
            {
                float gap = r.yieldAt - v.d;
                if (gap < 7f)
                {
                    bool wait = BoxBusy(r.yieldBox, v, 0f) || BoxBusy(r.yieldFar, v, 2f, r.yieldFlow);
                    if (r.mergeZone >= 0 && zoneOwner[r.mergeZone] != v)
                    {
                        // One at a time, and whoever has waited longest goes first.
                        if (zoneOwner[r.mergeZone] != null) wait = true;
                        if (zoneFirst[r.mergeZone] != null && zoneFirst[r.mergeZone] != v) wait = true;
                    }
                    if (wait) target = Mathf.Min(target, StopSpeed(gap));
                    else if (r.mergeZone >= 0 && gap < 1.5f) zoneOwner[r.mergeZone] = v;    // going: nobody else pulls out until this one is clear
                }
            }
            if (r.mergeZone >= 0 && zoneOwner[r.mergeZone] == v && v.d > r.yieldAt + 9f) zoneOwner[r.mergeZone] = null;

            // Keep a gap to whatever is ahead. "Ahead" means on this car's own path, checked a metre
            // at a time, so a car waiting beside the road or parked next to the path does not count.
            // A car that is backing out has checked its patch of aisle is empty and owns it until it has
            // pulled away, so it looks at nothing, and everyone else treats that patch as blocked.
            if (!reversing)
            {
                bool keepOut = false;
                Rect patch = default(Rect);
                if (backingOut != null && backingOut != v)
                {
                    patch = backingOut.route.startBox;
                    Rect core = new Rect(patch.x + 1f, patch.y + 1f, patch.width - 2f, patch.height - 2f);
                    keepOut = !core.Contains(new Vector2(v.pos.x, v.pos.z));
                }
                int look = v.hint;
                for (float ahead = 2f; ahead <= 13f; ahead += 1f)
                {
                    if (v.d + ahead > r.Length + 3f) break;
                    Vector3 spot, unused;
                    r.Sample(v.d + ahead, ref look, out spot, out unused);
                    bool blocked = keepOut && patch.Contains(new Vector2(spot.x, spot.z));
                    for (int i = 0; i < vehicles.Count && !blocked; i++)
                    {
                        Vehicle o = vehicles[i];
                        if (o == v) continue;
                        if ((o.pos - spot).sqrMagnitude < 1.45f * 1.45f) blocked = true;
                    }
                    if (blocked) { target = Mathf.Min(target, StopSpeed(ahead - 4.4f)); break; }
                }
            }

            v.speed = Mathf.MoveTowards(v.speed, target, (target < v.speed ? 10f : 3.4f) * dt);
            float step = v.speed * dt;
            if (reversing && v.d + step >= r.reverseUntil)
            {
                // Rolled back as far as it goes: stop dead, then pull away forwards next frame.
                step = r.reverseUntil - v.d + 0.001f;
                v.speed = 0f;
            }
            v.d += step;
            v.car.Roll(reversing ? -step : step);
            r.Sample(v.d, ref v.hint, out v.pos, out v.fwd);
            v.car.transform.SetPositionAndRotation(v.pos, Facing(v));

            // Background cars that sit jammed for a long time are quietly taken away.
            v.stuck = v.speed < 0.05f ? v.stuck + dt : 0f;
            if (v.ambient && v.stuck > 45f) { Remove(v, true); return; }

            bool atEnd = v.holdAtEnd ? (r.Length - v.d < 0.06f) : (v.d >= r.Length);
            if (atEnd)
            {
                if (v.holdAtEnd) { v.d = r.Length; v.speed = 0f; v.parked = true; }
                Action<Vehicle> done = v.onEnd;
                v.onEnd = null;
                if (done != null) done(v);
            }
        }
    }
}
