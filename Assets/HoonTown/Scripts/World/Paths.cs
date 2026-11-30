using System.Collections.Generic;
using UnityEngine;

namespace HoonTown
{
    /// <summary>
    /// Where everything sits. The intersection is at the origin, with one road along X and one
    /// along Z. The player's lot fills the far corner (negative X, negative Z), so traffic passes
    /// in front of it. Traffic drives on the right.
    /// </summary>
    public static class Town
    {
        public const float Road = 4f;           // half the width of each road
        public const float Lane = 1.9f;         // lane centre, measured from the middle of the road
        public const float Walk = 2f;           // sidewalk width
        public const float Far = 78f;           // where traffic appears and disappears
        public const float StopLine = 9f;       // where the first car in line waits at a red light (its centre)

        public const float LotX0 = -28f, LotX1 = -6f, LotZ0 = -27f, LotZ1 = -6f;
        public const float WestLaneX = -25.5f;  // driveway customers and returning cars come in on
        public const float AisleZ = -13.3f;     // lane behind the parked row
        public const float SlotZ = -9f;         // the row where the player's own cars park, nose to the street
        public const float StallX = -16f;       // service stalls, cars facing +X

        public const int EastWest = 0, NorthSouth = 1;

        public static Vector3 SlotPos(int i) { return new Vector3(-22.5f + 3f * i, 0f, SlotZ); }
        public static Quaternion SlotRot { get { return Quaternion.identity; } }
        public static Vector3 StallPos(int j) { return new Vector3(StallX, 0f, -17f - 3.5f * j); }
        public static Quaternion StallRot { get { return Quaternion.Euler(0f, 90f, 0f); } }
        static Vector3 P(float x, float z) { return new Vector3(x, 0f, z); }

        // ---------- routes ----------
        public static Route Through(int which)
        {
            Route r;
            switch (which)
            {
                case 0: r = Route.Build(0f, P(-Far, -Lane), P(Far, -Lane)); r.signal = EastWest; break;      // eastbound
                case 1: r = Route.Build(0f, P(Far, Lane), P(-Far, Lane)); r.signal = EastWest; break;        // westbound
                case 2: r = Route.Build(0f, P(-Lane, Far), P(-Lane, -Far)); r.signal = NorthSouth; break;    // southbound
                default: r = Route.Build(0f, P(Lane, -Far), P(Lane, Far)); r.signal = NorthSouth; break;     // northbound
            }
            r.stopAt = Far - StopLine;
            return r;
        }

        /// <summary>An eastbound car turns into the west driveway and pulls into a service stall.</summary>
        public static Route CustomerIn(int stall)
        {
            Vector3 s = StallPos(stall);
            return Route.Build(2.4f, P(-Far, -Lane), P(WestLaneX, -Lane), P(WestLaneX, s.z), s);
        }

        /// <summary>Out of the stall, across the lot, and right onto the southbound lane.</summary>
        public static Route CustomerOut(int stall)
        {
            Vector3 s = StallPos(stall);
            Route r = Route.Build(2.4f, s, P(-Lane, s.z), P(-Lane, -Far));
            r.yieldAt = r.DistanceNear(P(LotX1 - 0.8f, s.z));
            r.yieldBox = new Rect(-Lane - 1.5f, s.z - 6.5f, 3f, 14f);   // nothing where the car will swing in
            r.yieldFar = new Rect(-Lane - 1.5f, s.z + 7.5f, 3f, 20f);   // and nothing bearing down on that spot
            r.yieldFlow = Vector3.back;
            r.mergeZone = 0;
            return r;
        }

        /// <summary>
        /// One of the player's cars heads out on a run: it backs out of its slot in an arc, tail swinging west,
        /// until it sits in the aisle pointing east, then drives out the side of the lot and turns right.
        /// That street leads away from the lights, so nothing ever queues across the exit.
        /// </summary>
        public static Route OwnOut(int slot)
        {
            Vector3 s = SlotPos(slot);
            const float R = 3f;                             // tight enough to miss the cars parked either side
            float straight = (SlotZ - AisleZ) - R;
            List<Vector3> back = new List<Vector3>();
            back.Add(s);
            Vector3 c = P(s.x - R, SlotZ - straight);
            const int steps = 12;
            for (int k = 0; k <= steps; k++)
            {
                float a = k / (float)steps * Mathf.PI * 0.5f;
                back.Add(c + new Vector3(R * Mathf.Cos(a), 0f, -R * Mathf.Sin(a)));
            }
            Vector3 q = back[back.Count - 1];               // in the aisle, facing east
            Route r = Route.Build(2.4f, q, P(-Lane, AisleZ), P(-Lane, -Far));
            r.Prepend(back);
            r.startBox = new Rect(s.x - R - 5.2f, AisleZ - 2.4f, R + 8.6f, 4.9f);    // the patch of aisle it swings through
            r.yieldAt = r.DistanceNear(P(LotX1 - 0.8f, AisleZ));
            r.yieldBox = new Rect(-Lane - 1.5f, AisleZ - 6.5f, 3f, 14f);
            r.yieldFar = new Rect(-Lane - 1.5f, AisleZ + 7.5f, 3f, 20f);
            r.yieldFlow = Vector3.back;
            r.mergeZone = 0;
            return r;
        }

        /// <summary>Back from a run: in by the west driveway, along the aisle, and nose-out into the slot.</summary>
        public static Route OwnIn(int slot)
        {
            Vector3 s = SlotPos(slot);
            return Route.Build(2.2f, P(-Far, -Lane), P(WestLaneX, -Lane), P(WestLaneX, AisleZ), P(s.x, AisleZ), s);
        }
    }

    /// <summary>A path for a car to follow: straight runs joined by smooth corners.</summary>
    public class Route
    {
        public readonly List<Vector3> pts = new List<Vector3>();
        readonly List<float> cum = new List<float>();
        public float Length;

        public int signal = -1;             // which traffic light this path obeys, or -1
        public float stopAt = -1f;          // distance along the path of that light's stop line
        public float yieldAt = -1f;         // distance where the car gives way before joining a road
        public Rect yieldBox;               // x/z area that must be empty before it goes
        public Rect yieldFar;               // x/z area further up the road: only moving cars there count
        public Vector3 yieldFlow;           // which way that road's traffic runs; cars merely crossing the far area are ignored
        public int mergeZone = -1;          // cars sharing a zone pull out one at a time, longest wait first
        public float reverseUntil;          // the car drives this first stretch backwards (backing out of a parking slot)
        public Rect startBox;               // x/z area that must be empty before the car sets off at all

        /// <summary>Corners between the given points are rounded off by up to "radius" metres.</summary>
        public static Route Build(float radius, params Vector3[] corners)
        {
            Route r = new Route();
            r.pts.Add(corners[0]);
            for (int i = 1; i < corners.Length - 1; i++)
            {
                Vector3 p = corners[i];
                Vector3 toPrev = corners[i - 1] - p, toNext = corners[i + 1] - p;
                float t = Mathf.Min(radius, toPrev.magnitude * 0.45f, toNext.magnitude * 0.45f);
                if (t < 0.05f) { r.pts.Add(p); continue; }
                Vector3 a = p + toPrev.normalized * t, b = p + toNext.normalized * t;
                const int steps = 8;
                for (int k = 0; k <= steps; k++)
                {
                    float u = k / (float)steps;
                    r.pts.Add((1f - u) * (1f - u) * a + 2f * u * (1f - u) * p + u * u * b);
                }
            }
            r.pts.Add(corners[corners.Length - 1]);
            r.Measure();
            return r;
        }

        void Measure()
        {
            float total = 0f;
            cum.Clear();
            cum.Add(0f);
            for (int i = 1; i < pts.Count; i++) { total += Vector3.Distance(pts[i - 1], pts[i]); cum.Add(total); }
            Length = total;
        }

        /// <summary>
        /// Puts a stretch driven in reverse in front of this path. Its last point must be this path's first point:
        /// the car backs along it, stops there, and pulls away forwards.
        /// </summary>
        public void Prepend(List<Vector3> backwards)
        {
            float len = 0f;
            for (int i = 1; i < backwards.Count; i++) len += Vector3.Distance(backwards[i - 1], backwards[i]);
            pts.InsertRange(0, backwards.GetRange(0, backwards.Count - 1));
            Measure();
            reverseUntil = len;
        }

        /// <summary>Position and heading at a distance along the path. "hint" remembers the last segment to keep this cheap.</summary>
        public void Sample(float d, ref int hint, out Vector3 pos, out Vector3 fwd)
        {
            d = Mathf.Clamp(d, 0f, Length);
            int n = pts.Count;
            if (hint < 0 || hint > n - 2) hint = 0;
            while (hint < n - 2 && cum[hint + 1] < d) hint++;
            while (hint > 0 && cum[hint] > d) hint--;
            Vector3 a = pts[hint], b = pts[hint + 1];
            float seg = cum[hint + 1] - cum[hint];
            float u = seg > 1e-5f ? (d - cum[hint]) / seg : 0f;
            pos = Vector3.Lerp(a, b, u);
            Vector3 dir = b - a;
            fwd = dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.forward;
        }

        /// <summary>How far along the path the closest point to "p" is.</summary>
        public float DistanceNear(Vector3 p)
        {
            float best = float.MaxValue, bestD = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i], ab = pts[i + 1] - a;
                float len2 = ab.sqrMagnitude;
                float u = len2 > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
                float dist = (a + ab * u - p).sqrMagnitude;
                if (dist < best) { best = dist; bestD = cum[i] + (cum[i + 1] - cum[i]) * u; }
            }
            return bestD;
        }
    }
}
