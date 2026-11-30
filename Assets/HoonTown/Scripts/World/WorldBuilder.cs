using System.Collections.Generic;
using UnityEngine;

namespace HoonTown
{
    /// <summary>Handles to the parts of the town that change while playing.</summary>
    public class WorldRefs
    {
        public Transform root;
        // Traffic light lamps, per group (Town.EastWest, Town.NorthSouth).
        public List<MeshRenderer>[] red = { new List<MeshRenderer>(), new List<MeshRenderer>() };
        public List<MeshRenderer>[] yellow = { new List<MeshRenderer>(), new List<MeshRenderer>() };
        public List<MeshRenderer>[] green = { new List<MeshRenderer>(), new List<MeshRenderer>() };
        public GameObject[] slotLocked = new GameObject[Catalog.MaxSlots];     // hazard stripes on parking not bought yet
        public GameObject[] stallLocked = new GameObject[Catalog.MaxStalls];
        public Transform signAnchor;    // where the name goes on the back wall
    }

    /// <summary>Builds the street corner out of simple shapes: roads, sidewalks, the lot, walls, props and scenery.</summary>
    public static class WorldBuilder
    {
        // A flat block whose top surface sits at "top".
        static void Slab(MB mb, int slot, float x0, float x1, float z0, float z1, float top, float thick)
        {
            mb.Box(slot, (x0 + x1) / 2f, top - thick / 2f, (z0 + z1) / 2f, Mathf.Abs(x1 - x0), thick, Mathf.Abs(z1 - z0));
        }

        // A box standing on the ground.
        static void Block(MB mb, int slot, float x0, float x1, float z0, float z1, float y0, float y1)
        {
            mb.Box(slot, (x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f, Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0));
        }

        public static WorldRefs Build()
        {
            WorldRefs refs = new WorldRefs();
            GameObject rootGo = new GameObject("Town");
            refs.root = rootGo.transform;

            const float E = 95f;                    // how far the ground and roads reach
            float R = Town.Road, W = Town.Walk;
            float X0 = Town.LotX0, X1 = Town.LotX1, Z0 = Town.LotZ0, Z1 = Town.LotZ1;

            // ---------- ground, roads, sidewalks, lot ----------
            MB g = new MB();
            int grass = g.Slot(Mats.Lit("#5d8a58", 0.05f));
            int asphalt = g.Slot(Mats.Lit("#3a3f45", 0.12f));
            int walk = g.Slot(Mats.Lit("#b9b5ab", 0.08f));
            int concrete = g.Slot(Mats.Lit("#a7a297", 0.1f));
            int apron = g.Slot(Mats.Lit("#96918a", 0.1f));
            Slab(g, grass, -E, E, -E, E, -0.02f, 0.5f);
            Slab(g, asphalt, -E, E, -R, R, 0f, 0.3f);
            Slab(g, asphalt, -R, R, -E, E, 0f, 0.3f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    bool lotCorner = sx < 0 && sz < 0;
                    Slab(g, walk, sx * R, sx * (R + W), sz * R, sz * (R + W), 0.14f, 0.4f);   // corner square
                    if (lotCorner)
                    {
                        // The lot's two street fronts are flush driveway aprons, so cars can cross anywhere.
                        Slab(g, apron, X0, X1, -(R + W), -R, 0.02f, 0.3f);
                        Slab(g, apron, -(R + W), -R, Z0, Z1, 0.02f, 0.3f);
                        Slab(g, walk, -E, X0, -(R + W), -R, 0.14f, 0.4f);
                        Slab(g, walk, -(R + W), -R, -E, Z0, 0.14f, 0.4f);
                    }
                    else
                    {
                        Slab(g, walk, sx * (R + W), sx * E, sz * R, sz * (R + W), 0.14f, 0.4f);
                        Slab(g, walk, sx * R, sx * (R + W), sz * (R + W), sz * E, 0.14f, 0.4f);
                    }
                }
            }
            Slab(g, concrete, X0, X1, Z0, Z1, 0.02f, 0.3f);
            g.ToObject("Ground", refs.root, false);

            // ---------- paint ----------
            MB p = new MB();
            int white = p.Slot(Mats.Lit("#e9e6dc", 0.1f));
            int yellow = p.Slot(Mats.Lit("#f2bd1d", 0.1f));
            const float py = 0.012f, pt = 0.012f;
            float box = 6.6f;   // the stop lines sit this far from the middle
            for (int s = -1; s <= 1; s += 2)
            {
                // Double yellow centre lines, stopping short of the intersection.
                for (int k = -1; k <= 1; k += 2)
                {
                    Slab(p, yellow, s * box, s * E, k * 0.14f - 0.05f, k * 0.14f + 0.05f, py, pt);
                    Slab(p, yellow, k * 0.14f - 0.05f, k * 0.14f + 0.05f, s * box, s * E, py, pt);
                }
            }
            // Stop lines, one per approach, across the lane that arrives there.
            Slab(p, white, -box, -box + 0.4f, -R, 0f, py, pt);      // eastbound
            Slab(p, white, box - 0.4f, box, 0f, R, py, pt);         // westbound
            Slab(p, white, -R, 0f, box - 0.4f, box, py, pt);        // southbound
            Slab(p, white, 0f, R, -box, -box + 0.4f, py, pt);       // northbound
            // Crosswalk bars on all four legs.
            for (int s = -1; s <= 1; s += 2)
            {
                for (float t = -R + 0.5f; t < R - 0.4f; t += 1.0f)
                {
                    Slab(p, white, s * 4.3f, s * 6.0f, t, t + 0.5f, py, pt);
                    Slab(p, white, t, t + 0.5f, s * 4.3f, s * 6.0f, py, pt);
                }
            }
            // Parking outlines for the player's cars: open toward the street.
            const float ly = 0.035f;
            for (int i = 0; i < Catalog.MaxSlots; i++)
            {
                Vector3 c = Town.SlotPos(i);
                Slab(p, white, c.x - 1.4f, c.x - 1.3f, c.z - 2.7f, c.z + 2.5f, ly, pt);
                Slab(p, white, c.x + 1.3f, c.x + 1.4f, c.z - 2.7f, c.z + 2.5f, ly, pt);
                Slab(p, white, c.x - 1.4f, c.x + 1.4f, c.z - 2.7f, c.z - 2.6f, ly, pt);
            }
            // Service stalls: yellow boxes.
            for (int j = 0; j < Catalog.MaxStalls; j++)
            {
                Vector3 c = Town.StallPos(j);
                Slab(p, yellow, c.x - 3.3f, c.x + 3.3f, c.z - 1.55f, c.z - 1.43f, ly, pt);
                Slab(p, yellow, c.x - 3.3f, c.x + 3.3f, c.z + 1.43f, c.z + 1.55f, ly, pt);
                Slab(p, yellow, c.x - 3.3f, c.x - 3.18f, c.z - 1.55f, c.z + 1.55f, ly, pt);
                Slab(p, yellow, c.x + 3.18f, c.x + 3.3f, c.z - 1.55f, c.z + 1.55f, ly, pt);
            }
            p.ToObject("Paint", refs.root, false);

            // Hazard stripes that cover parking and stalls the player has not bought yet.
            Material hazard = Mats.Lit("#f2bd1d", 0.1f);
            for (int i = 0; i < Catalog.MaxSlots; i++)
            {
                MB h = new MB(); int hs = h.Slot(hazard);
                Vector3 c = Town.SlotPos(i);
                for (float t = -2.3f; t < 2.3f; t += 0.9f) Slab(h, hs, c.x - 1.2f, c.x + 1.2f, c.z + t, c.z + t + 0.35f, 0.04f, pt);
                refs.slotLocked[i] = h.ToObject("Slot " + (i + 1) + " locked", refs.root, false);
            }
            for (int j = 0; j < Catalog.MaxStalls; j++)
            {
                MB h = new MB(); int hs = h.Slot(hazard);
                Vector3 c = Town.StallPos(j);
                for (float t = -2.9f; t < 2.9f; t += 0.9f) Slab(h, hs, c.x + t, c.x + t + 0.35f, c.z - 1.3f, c.z + 1.3f, 0.04f, pt);
                refs.stallLocked[j] = h.ToObject("Stall " + (j + 1) + " locked", refs.root, false);
            }

            // ---------- lot walls and equipment ----------
            MB b = new MB();
            int teal = b.Slot(Mats.Lit("#2a6f73", 0.15f));
            int orange = b.Slot(Mats.Lit("#ff5a1f", 0.2f));
            int cream = b.Slot(Mats.Lit("#e8e0cd", 0.1f));
            int ink = b.Slot(Mats.Lit("#23313b", 0.2f));
            int steel = b.Slot(Mats.Lit("#5b6068", 0.55f, 0.6f));
            int red = b.Slot(Mats.Lit("#c8261c", 0.5f, 0.2f));
            int wood = b.Slot(Mats.Lit("#8a5a33", 0.15f));
            int rubber = b.Slot(Mats.Lit("#141516", 0.05f));
            int liftBlue = b.Slot(Mats.Lit("#2f5d8a", 0.45f, 0.3f));
            int drumTeal = b.Slot(Mats.Lit("#1f8a8a", 0.45f, 0.3f));
            int drumYellow = b.Slot(Mats.Lit("#f2bd1d", 0.45f, 0.3f));
            // Back wall (south) and west wall: teal wainscot, orange pinstripe, cream above, dark cap.
            float[] bandY = { 0f, 1.15f, 1.24f, 3.34f, 3.44f };
            int[] bandSlot = { teal, orange, cream, ink };
            for (int k = 0; k < 4; k++)
            {
                float grow = k == 3 ? 0.04f : 0f;
                Block(b, bandSlot[k], X0 - 0.3f - grow, X1, Z0 - 0.3f - grow, Z0 + grow, bandY[k], bandY[k + 1]);
                Block(b, bandSlot[k], X0 - 0.3f - grow, X0 + grow, Z0 - 0.3f, Z1, bandY[k], bandY[k + 1]);
            }
            // Sign board on the back wall.
            Block(b, ink, -20.5f, -11.5f, Z0, Z0 + 0.08f, 2.0f, 3.1f);
            Block(b, drumYellow, -20.6f, -11.4f, Z0, Z0 + 0.05f, 1.94f, 3.16f);
            GameObject sign = new GameObject("Sign Anchor");
            sign.transform.SetParent(refs.root, false);
            sign.transform.localPosition = new Vector3(-16f, 2.55f, Z0 + 0.1f);
            refs.signAnchor = sign.transform;

            // Two-post lifts at each stall.
            for (int j = 0; j < Catalog.MaxStalls; j++)
            {
                Vector3 c = Town.StallPos(j);
                for (int s = -1; s <= 1; s += 2)
                {
                    Block(b, liftBlue, c.x - 0.14f, c.x + 0.14f, c.z + s * 1.5f - 0.14f, c.z + s * 1.5f + 0.14f, 0.02f, 2.4f);
                    Block(b, ink, c.x - 0.35f, c.x + 0.35f, c.z + s * 1.5f - 0.3f, c.z + s * 1.5f + 0.3f, 0.02f, 0.08f);
                }
            }
            // Workbench, tool chest, shelves along the back wall.
            float wz = Z0 + 0.55f;
            Block(b, wood, -10.8f, -8.4f, wz - 0.38f, wz + 0.38f, 0.9f, 1.0f);
            Block(b, ink, -10.7f, -10.6f, wz - 0.33f, wz + 0.33f, 0.02f, 0.9f);
            Block(b, ink, -8.6f, -8.5f, wz - 0.33f, wz + 0.33f, 0.02f, 0.9f);
            Block(b, red, -10.4f, -9.9f, wz - 0.17f, wz + 0.17f, 1.0f, 1.26f);
            Block(b, steel, -9.2f, -8.9f, wz - 0.1f, wz + 0.1f, 1.0f, 1.2f);
            Block(b, red, -7.8f, -6.5f, wz - 0.3f, wz + 0.3f, 0.14f, 1.1f);
            Block(b, red, -7.75f, -6.55f, wz - 0.26f, wz + 0.26f, 1.1f, 1.6f);
            for (int k = 0; k < 4; k++) Block(b, ink, -7.73f, -6.57f, wz + 0.3f, wz + 0.32f, 0.36f + k * 0.2f, 0.39f + k * 0.2f);
            // Tire stack and oil drums against the west wall, clear of the driveway.
            for (int k = 0; k < 4; k++)
                b.Cylinder(rubber, new Vector3(X0 + 0.55f, 0.02f + k * 0.26f, -15.2f), new Vector3(X0 + 0.55f, 0.26f + k * 0.26f, -15.2f), 0.4f, 0.4f, 16, true, true);
            b.Cylinder(drumTeal, new Vector3(X0 + 0.5f, 0.02f, -19.6f), new Vector3(X0 + 0.5f, 0.92f, -19.6f), 0.3f, 0.3f, 16, false, true);
            b.Cylinder(drumYellow, new Vector3(X0 + 0.5f, 0.02f, -20.4f), new Vector3(X0 + 0.5f, 0.92f, -20.4f), 0.3f, 0.3f, 16, false, true);
            b.ToObject("Lot", refs.root);

            // ---------- traffic lights ----------
            MB poles = new MB();
            int poleDark = poles.Slot(Mats.Lit("#23313b", 0.3f, 0.3f));
            MB lampShape = new MB();
            lampShape.Box(lampShape.Slot(Mats.Lit("#111111")), Vector3.zero, new Vector3(0.4f, 0.22f, 0.4f));
            Mesh lampMesh = lampShape.Build("Lamp");
            float[,] polePos = { { 5f, -5f }, { -5f, 5f }, { -5f, -5f }, { 5f, 5f } };
            int[] poleGroup = { Town.EastWest, Town.EastWest, Town.NorthSouth, Town.NorthSouth };
            for (int k = 0; k < 4; k++)
            {
                float x = polePos[k, 0], z = polePos[k, 1];
                poles.Cylinder(poleDark, new Vector3(x, 0.14f, z), new Vector3(x, 3.3f, z), 0.09f, 0.09f, 10, false, false);
                Block(poles, poleDark, x - 0.16f, x + 0.16f, z - 0.16f, z + 0.16f, 3.3f, 4.25f);
                List<MeshRenderer>[] sets = { refs.red[poleGroup[k]], refs.yellow[poleGroup[k]], refs.green[poleGroup[k]] };
                for (int l = 0; l < 3; l++)
                {
                    GameObject lamp = new GameObject("Lamp");
                    lamp.transform.SetParent(refs.root, false);
                    lamp.transform.localPosition = new Vector3(x, 4.05f - l * 0.3f, z);
                    lamp.AddComponent<MeshFilter>().sharedMesh = lampMesh;
                    MeshRenderer mr = lamp.AddComponent<MeshRenderer>();
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    sets[l].Add(mr);
                }
            }
            poles.ToObject("Signal Poles", refs.root);

            // ---------- scenery on the other three corners ----------
            MB sc = new MB();
            int brick = sc.Slot(Mats.Lit("#a8563b", 0.08f));
            int shop = sc.Slot(Mats.Lit("#e8e0cd", 0.08f));
            int slate = sc.Slot(Mats.Lit("#4f6470", 0.1f));
            int roof = sc.Slot(Mats.Lit("#2f363d", 0.1f));
            int glass = sc.Slot(Mats.Lit("#6f8794", 0.85f, 0.3f));
            int trunk = sc.Slot(Mats.Lit("#6b4a2f", 0.05f));
            int leaf = sc.Slot(Mats.Lit("#3f7d4a", 0.05f));
            int leaf2 = sc.Slot(Mats.Lit("#4f9458", 0.05f));
            // Far-right corner: two shops facing the road, windows on the sides the camera sees.
            Building(sc, brick, roof, glass, 10f, 22f, -22f, -9f, 5f);
            Building(sc, shop, roof, glass, 25f, 38f, -20f, -9f, 4f);
            // Near-left corner: kept low and set back so it never hides the street.
            Building(sc, slate, roof, glass, -31f, -19f, 9.5f, 19f, 3.8f);
            Building(sc, brick, roof, glass, -15f, -8f, 9.5f, 16f, 3.2f);
            // Trees: a park on the near corner, a few behind the lot walls and down the streets.
            float[,] trees = { { 11f, 11f }, { 17f, 9.5f }, { 10f, 18f }, { 19f, 17f }, { 27f, 11f }, { 13f, 27f }, { 26f, 24f },
                { -31f, -12f }, { -31.5f, -22f }, { -22f, -30.5f }, { -11f, -30.5f }, { -34f, -31f }, { 9f, -30f }, { 44f, -12f }, { -38f, 12f }, { 34f, 10f } };
            for (int k = 0; k < trees.GetLength(0); k++) Tree(sc, trunk, k % 2 == 0 ? leaf : leaf2, trees[k, 0], trees[k, 1], 0.85f + (k % 3) * 0.15f);
            sc.ToObject("Scenery", refs.root);

            return refs;
        }

        static void Building(MB mb, int wall, int roof, int glass, float x0, float x1, float z0, float z1, float h)
        {
            Block(mb, wall, x0, x1, z0, z1, 0f, h);
            Block(mb, roof, x0 - 0.15f, x1 + 0.15f, z0 - 0.15f, z1 + 0.15f, h, h + 0.25f);
            // Windows on the +Z and +X faces, which are the ones turned toward the camera.
            for (float x = x0 + 1.2f; x < x1 - 1.6f; x += 2.6f) Block(mb, glass, x, x + 1.5f, z1, z1 + 0.05f, 1.0f, Mathf.Min(h - 0.6f, 2.6f));
            for (float z = z0 + 1.2f; z < z1 - 1.6f; z += 2.6f) Block(mb, glass, x1, x1 + 0.05f, z, z + 1.5f, 1.0f, Mathf.Min(h - 0.6f, 2.6f));
        }

        static void Tree(MB mb, int trunk, int leaf, float x, float z, float scale)
        {
            mb.Cylinder(trunk, new Vector3(x, 0f, z), new Vector3(x, 1.1f * scale, z), 0.16f * scale, 0.13f * scale, 8, false, false);
            mb.Cylinder(leaf, new Vector3(x, 0.9f * scale, z), new Vector3(x, 2.4f * scale, z), 1.15f * scale, 0.55f * scale, 9, true, false);
            mb.Cylinder(leaf, new Vector3(x, 2.2f * scale, z), new Vector3(x, 3.5f * scale, z), 0.8f * scale, 0f, 9, true, false);
        }
    }
}
