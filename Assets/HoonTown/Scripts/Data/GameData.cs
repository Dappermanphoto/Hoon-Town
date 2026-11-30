using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoonTown
{
    // Game data: every number and name a designer might want to tune lives in this file.
    // All makers and model names are invented placeholders. Check them for trademark
    // conflicts before a public release.

    /// <summary>One choice for one part of a car: a paint colour, a wheel style and so on.</summary>
    public class PartOption
    {
        public string id, name, note, hex;
        public int price;       // coins to fit it
        public int bonus;       // percent added to what the car earns while this is fitted
        public float drop;      // ride height change, used by stances only

        public PartOption(string id, string name, int price, int bonus, string hex = null, string note = null, float drop = 0f)
        {
            this.id = id; this.name = name; this.price = price; this.bonus = bonus; this.hex = hex; this.note = note; this.drop = drop;
        }
    }

    /// <summary>A group of options shown as one tab on the customize screen.</summary>
    public class PartGroup
    {
        public string key, label;
        public bool swatch;     // true: shown as colour dots. false: shown as named cards
        public List<PartOption> list;

        public PartGroup(string key, string label, bool swatch, List<PartOption> list)
        {
            this.key = key; this.label = label; this.swatch = swatch; this.list = list;
        }

        public PartOption Find(string id)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].id == id) return list[i];
            return list[0];
        }
    }

    /// <summary>What is fitted to one car. Saved with the game.</summary>
    [Serializable]
    public class CarLook
    {
        public string paint = "white", finish = "gloss", wheels = "steel", rim = "silver";
        public string stripe = "none", stripeColor = "white", spoiler = "none", tint = "clear", stance = "stock";

        public CarLook Clone() { return (CarLook)MemberwiseClone(); }

        public string Get(string key)
        {
            switch (key)
            {
                case "paint": return paint;
                case "finish": return finish;
                case "wheels": return wheels;
                case "rim": return rim;
                case "stripe": return stripe;
                case "stripeColor": return stripeColor;
                case "spoiler": return spoiler;
                case "tint": return tint;
                case "stance": return stance;
            }
            return "";
        }

        public void Set(string key, string value)
        {
            switch (key)
            {
                case "paint": paint = value; break;
                case "finish": finish = value; break;
                case "wheels": wheels = value; break;
                case "rim": rim = value; break;
                case "stripe": stripe = value; break;
                case "stripeColor": stripeColor = value; break;
                case "spoiler": spoiler = value; break;
                case "tint": tint = value; break;
                case "stance": stance = value; break;
            }
        }

        public string Signature() { return paint + "|" + finish + "|" + wheels + "|" + rim + "|" + stripe + "|" + stripeColor + "|" + spoiler + "|" + tint + "|" + stance; }
    }

    /// <summary>
    /// The shape of one car model, as a handful of measurements in metres.
    /// x runs along the car with the nose at +L/2, y is up.
    /// </summary>
    public class CarSpec
    {
        public string id, maker, name, cls;
        public int tier, price, level;
        public float L, W, H;          // overall length, width, height
        public float gc;               // ground clearance
        public float r, tw;            // wheel radius and tire width
        public float wb, fo;           // wheelbase and front overhang (nose to front axle)
        public float bumpH, noseH;     // top of the bumper and the leading edge of the hood
        public float rake;             // how far the hood edge sits behind the bumper (0 is a flat nose)
        public Vector2 cowl;           // where the windshield meets the hood
        public float roofF, roofR;     // x of the front and rear edges of the roof
        public Vector2 deck;           // where the rear window meets the body
        public Vector2 tail;           // top rear corner of the body
        public float tailMid;          // height where the tail turns vertical
        public float[] pillars = new float[0];  // x positions of the pillars between side windows
        public bool hatch, bed, sport, chrome;  // roof spoiler mount, pickup bed, tight wheel arches, chrome bumpers
        public string lights = "rect";          // rect, round or slim
        public CarLook def = new CarLook();     // how it leaves the dealership
        public bool starter;

        public string FullName { get { return maker + " " + name; } }
        public float JobMultiplier { get { return 1f + (tier - 1) * 0.2f; } }
    }

    /// <summary>Work a passing customer can stop in for. The player taps to start it.</summary>
    public class Service
    {
        public string id, name; public int secs, coins, xp, level; public string hex;
        public Service(string id, string name, int secs, int coins, int xp, int level, string hex)
        { this.id = id; this.name = name; this.secs = secs; this.coins = coins; this.xp = xp; this.level = level; this.hex = hex; }
    }

    /// <summary>A trip the player's own cars can be sent on. Takes real time, even while the game is closed.</summary>
    public class Run
    {
        public string id, name; public int secs, coins, xp, level;
        public Run(string id, string name, int secs, int coins, int xp, int level)
        { this.id = id; this.name = name; this.secs = secs; this.coins = coins; this.xp = xp; this.level = level; }
    }

    public static class Catalog
    {
        public const string Title = "Hoon Town";
        public const string Version = "0.2.0";

        public const int StartCoins = 500;
        public const int StartSlots = 2, MaxSlots = 6;      // parking for the player's own cars
        public const int StartStalls = 1, MaxStalls = 3;    // service stalls for customers
        public static readonly int[] SlotPrices = { 1000, 3000, 8000, 20000 };   // slots 3, 4, 5, 6
        public static readonly int[] StallPrices = { 1500, 9000 };                // stalls 2, 3

        public const float CustomerPatience = 35f;          // seconds a customer waits to be started
        public const float CustomerMinGap = 6f, CustomerMaxGap = 16f;   // seconds between customers turning in

        public static int XpToNext(int level) { return Mathf.RoundToInt(40f * Mathf.Pow(level, 1.7f) / 10f) * 10; }
        public static int LevelBonus(int level) { return level * 100; }

        // ---------- parts ----------
        public static readonly PartGroup Paint = new PartGroup("paint", "Paint", true, new List<PartOption> {
            new PartOption("white", "Chalk White", 80, 1, "#f1efe9"),
            new PartOption("silver", "Dime Silver", 80, 1, "#b9bec4"),
            new PartOption("graphite", "Graphite", 80, 1, "#4a4f57"),
            new PartOption("black", "Pitch Black", 80, 1, "#15171a"),
            new PartOption("red", "Brake Light Red", 120, 2, "#c8261c"),
            new PartOption("orange", "Cone Orange", 120, 2, "#f0641e"),
            new PartOption("yellow", "Taxi Yellow", 120, 2, "#f2bd1d"),
            new PartOption("lime", "Antifreeze", 160, 2, "#9fce2b"),
            new PartOption("green", "Racing Green", 160, 2, "#1f5a3c"),
            new PartOption("teal", "Shop Teal", 160, 2, "#1f8a8a"),
            new PartOption("sky", "Sky Blue", 160, 2, "#58aee0"),
            new PartOption("blue", "Deep Blue", 160, 2, "#1d3f9a"),
            new PartOption("purple", "Midnight Plum", 220, 3, "#5a2a82"),
            new PartOption("pink", "Bubblegum", 220, 3, "#ee6fa6"),
            new PartOption("maroon", "Oxblood", 220, 3, "#6b1722"),
            new PartOption("sand", "Desert Sand", 220, 3, "#c9a877"),
            new PartOption("copper", "Burnt Copper", 300, 4, "#a8542a"),
            new PartOption("mint", "Mint", 300, 4, "#a7e0c8"),
        });

        public static readonly PartGroup Finish = new PartGroup("finish", "Finish", false, new List<PartOption> {
            new PartOption("gloss", "Gloss", 0, 0, null, "Clear coat shine"),
            new PartOption("metallic", "Metallic", 350, 3, null, "Flake under clear coat"),
            new PartOption("matte", "Matte", 500, 4, null, "Flat, no reflections"),
            new PartOption("chrome", "Chrome", 2500, 10, null, "Mirror finish"),
        });

        public static readonly PartGroup Wheels = new PartGroup("wheels", "Wheels", false, new List<PartOption> {
            new PartOption("steel", "Steelies", 0, 0, null, "Plain steel with a hub cap"),
            new PartOption("five", "Five Spoke", 300, 3, null, "Clean and classic"),
            new PartOption("mesh", "Mesh", 550, 5, null, "Twelve thin spokes"),
            new PartOption("turbine", "Turbine", 800, 7, null, "Swept blades"),
            new PartOption("dish", "Deep Dish", 1100, 9, null, "Wide polished lip"),
            new PartOption("block", "Trail Block", 900, 6, null, "Chunky, with taller tires"),
        });

        public static readonly PartGroup Rim = new PartGroup("rim", "Rim color", true, new List<PartOption> {
            new PartOption("silver", "Silver", 0, 0, "#c9ccd1"),
            new PartOption("black", "Satin Black", 120, 1, "#1c1d20"),
            new PartOption("gunmetal", "Gunmetal", 120, 1, "#5b6068"),
            new PartOption("white", "White", 150, 1, "#f2f2ee"),
            new PartOption("gold", "Gold", 250, 2, "#c9a03a"),
            new PartOption("bronze", "Bronze", 250, 2, "#8a5a33"),
            new PartOption("red", "Red", 250, 2, "#c4261d"),
        });

        public static readonly PartGroup Stripe = new PartGroup("stripe", "Stripes", false, new List<PartOption> {
            new PartOption("none", "No stripes", 0, 0),
            new PartOption("twin", "Twin stripes", 200, 3),
            new PartOption("single", "Wide stripe", 200, 3),
            new PartOption("offset", "Offset stripe", 260, 4),
        });

        public static readonly PartGroup StripeColor = new PartGroup("stripeColor", "Stripe color", true, new List<PartOption> {
            new PartOption("white", "White", 0, 0, "#f4f2ec"),
            new PartOption("black", "Black", 0, 0, "#141518"),
            new PartOption("red", "Red", 0, 0, "#c8261c"),
            new PartOption("yellow", "Yellow", 0, 0, "#f2bd1d"),
            new PartOption("blue", "Blue", 0, 0, "#2456c4"),
            new PartOption("orange", "Orange", 0, 0, "#f0641e"),
        });

        public static readonly PartGroup Spoiler = new PartGroup("spoiler", "Spoiler", false, new List<PartOption> {
            new PartOption("none", "No spoiler", 0, 0),
            new PartOption("lip", "Lip", 250, 2, null, "Subtle trunk lip"),
            new PartOption("wing", "Wing", 600, 5, null, "Raised blade"),
            new PartOption("gt", "GT Wing", 1200, 8, null, "Tall, with end plates"),
        });

        public static readonly PartGroup Tint = new PartGroup("tint", "Tint", true, new List<PartOption> {
            new PartOption("clear", "Factory glass", 0, 0, "#6f8794"),
            new PartOption("smoke", "Smoke", 150, 1, "#39454d"),
            new PartOption("dark", "Dark", 250, 2, "#1b2126"),
            new PartOption("limo", "Limo", 400, 3, "#08090b"),
        });

        public static readonly PartGroup Stance = new PartGroup("stance", "Stance", false, new List<PartOption> {
            new PartOption("stock", "Stock height", 0, 0),
            new PartOption("lowered", "Lowered", 300, 3, null, null, -0.04f),
            new PartOption("slammed", "Slammed", 700, 6, null, null, -0.07f),
            new PartOption("lifted", "Lifted", 500, 4, null, null, 0.09f),
        });

        /// <summary>Everything a player can change, in the order the tabs appear.</summary>
        public static readonly PartGroup[] Parts = { Paint, Finish, Wheels, Rim, Stripe, StripeColor, Spoiler, Tint, Stance };

        // ---------- customer services ----------
        public static readonly List<Service> Services = new List<Service> {
            new Service("wash", "Quick wash", 8, 20, 3, 1, "#58aee0"),
            new Service("oil", "Oil change", 15, 45, 6, 1, "#f2bd1d"),
            new Service("tires", "Tire rotation", 25, 80, 10, 2, "#4a4f57"),
            new Service("brakes", "Brake job", 40, 140, 16, 3, "#c8261c"),
            new Service("tune", "Tune-up", 60, 230, 24, 4, "#ff5a1f"),
            new Service("detail", "Full detail", 90, 360, 34, 5, "#2e9b62"),
        };

        // ---------- runs for the player's own cars ----------
        public static readonly List<Run> Runs = new List<Run> {
            new Run("parts", "Parts run", 60, 60, 8, 1),
            new Run("delivery", "Delivery", 300, 220, 25, 2),
            new Run("meet", "Car meet", 900, 520, 55, 3),
            new Run("trip", "Road trip", 3600, 1500, 130, 4),
            new Run("show", "Show weekend", 4 * 3600, 4200, 320, 6),
        };

        public static Service FindService(string id) { for (int i = 0; i < Services.Count; i++) if (Services[i].id == id) return Services[i]; return Services[0]; }
        public static Run FindRun(string id) { for (int i = 0; i < Runs.Count; i++) if (Runs[i].id == id) return Runs[i]; return null; }

        // ---------- cars ----------
        static CarLook Look(string paint, string wheels = "steel", string rim = "silver", string stripe = "none", string stripeColor = "white", string spoiler = "none")
        {
            CarLook l = new CarLook();
            l.paint = paint; l.wheels = wheels; l.rim = rim; l.stripe = stripe; l.stripeColor = stripeColor; l.spoiler = spoiler;
            return l;
        }

        public static readonly List<CarSpec> Cars = new List<CarSpec> {
            new CarSpec { id = "pip", maker = "Brixby", name = "Pip", cls = "City car", tier = 1, price = 1200, level = 1, starter = true,
                L = 3.3f, W = 1.56f, H = 1.5f, gc = 0.17f, r = 0.28f, tw = 0.2f, wb = 2.3f, fo = 0.52f,
                bumpH = 0.46f, noseH = 0.8f, rake = 0.1f, cowl = new Vector2(0.74f, 0.93f), roofF = 0.3f, roofR = -1.22f,
                deck = new Vector2(-1.5f, 0.96f), tail = new Vector2(-1.57f, 0.93f), tailMid = 0.62f, pillars = new[] { -0.42f }, hatch = true,
                def = Look("yellow") },
            new CarSpec { id = "larch", maker = "Halden", name = "Larch", cls = "Compact sedan", tier = 1, price = 1500, level = 1, starter = true,
                L = 4.3f, W = 1.72f, H = 1.4f, gc = 0.16f, r = 0.31f, tw = 0.21f, wb = 2.6f, fo = 0.85f,
                bumpH = 0.43f, noseH = 0.71f, rake = 0.14f, cowl = new Vector2(0.86f, 0.9f), roofF = 0.32f, roofR = -0.78f,
                deck = new Vector2(-1.42f, 0.92f), tail = new Vector2(-2.06f, 0.88f), tailMid = 0.6f, pillars = new[] { -0.2f },
                def = Look("sky") },
            // Square compact pickup, in the spirit of the small American trucks of the 90s.
            new CarSpec { id = "mule", maker = "Ironwood", name = "Mule", cls = "Compact pickup", tier = 1, price = 1800, level = 1, starter = true,
                L = 4.8f, W = 1.73f, H = 1.6f, gc = 0.24f, r = 0.35f, tw = 0.23f, wb = 2.75f, fo = 0.88f,
                bumpH = 0.6f, noseH = 0.96f, rake = 0.12f, cowl = new Vector2(1.1f, 1.06f), roofF = 0.72f, roofR = -0.2f,
                deck = new Vector2(-0.36f, 1.03f), tail = new Vector2(-2.35f, 1.0f), tailMid = 0.7f, bed = true,
                def = Look("red") },
            // Little 70s mini truck: round lights, chrome bumpers, short cab.
            new CarSpec { id = "burro", maker = "Ridgeway", name = "Burro", cls = "Mini truck", tier = 2, price = 2600, level = 2,
                L = 4.42f, W = 1.6f, H = 1.58f, gc = 0.24f, r = 0.32f, tw = 0.19f, wb = 2.6f, fo = 0.75f,
                bumpH = 0.6f, noseH = 0.98f, rake = 0.05f, cowl = new Vector2(1.2f, 1.04f), roofF = 0.9f, roofR = 0.16f,
                deck = new Vector2(0.02f, 1.02f), tail = new Vector2(-2.16f, 1.0f), tailMid = 0.7f, bed = true, lights = "round", chrome = true,
                def = Look("orange") },
            new CarSpec { id = "loaf", maker = "Brixby", name = "Loaf", cls = "Microvan", tier = 2, price = 2800, level = 2,
                L = 3.6f, W = 1.6f, H = 1.82f, gc = 0.18f, r = 0.28f, tw = 0.2f, wb = 2.4f, fo = 0.48f,
                bumpH = 0.5f, noseH = 0.98f, rake = 0.05f, cowl = new Vector2(1.6f, 1.02f), roofF = 1.18f, roofR = -1.68f,
                deck = new Vector2(-1.75f, 1.02f), tail = new Vector2(-1.78f, 0.99f), tailMid = 0.66f, pillars = new[] { 0.45f, -0.75f }, hatch = true, lights = "round",
                def = Look("mint") },
            new CarSpec { id = "tern", maker = "Halden", name = "Tern", cls = "Hot hatch", tier = 2, price = 4200, level = 3,
                L = 4.0f, W = 1.76f, H = 1.42f, gc = 0.14f, r = 0.32f, tw = 0.23f, wb = 2.55f, fo = 0.8f,
                bumpH = 0.42f, noseH = 0.72f, rake = 0.15f, cowl = new Vector2(0.8f, 0.92f), roofF = 0.26f, roofR = -1.18f,
                deck = new Vector2(-1.76f, 0.98f), tail = new Vector2(-1.89f, 0.94f), tailMid = 0.62f, pillars = new[] { -0.4f }, hatch = true,
                def = Look("orange", "five") },
            // 90s wedge coupe with hidden pop-up lights and a long glass hatch.
            new CarSpec { id = "onyx", maker = "Kuroda", name = "Onyx", cls = "Pop-up coupe", tier = 3, price = 5200, level = 3,
                L = 4.52f, W = 1.69f, H = 1.29f, gc = 0.14f, r = 0.31f, tw = 0.22f, wb = 2.47f, fo = 0.95f, sport = true,
                bumpH = 0.43f, noseH = 0.6f, rake = 0.3f, cowl = new Vector2(0.75f, 0.86f), roofF = 0.2f, roofR = -0.5f,
                deck = new Vector2(-1.75f, 0.9f), tail = new Vector2(-2.2f, 0.86f), tailMid = 0.58f, pillars = new[] { -0.42f }, lights = "slim",
                def = Look("white", "mesh") },
            new CarSpec { id = "fjell", maker = "Nordvik", name = "Fjell", cls = "SUV", tier = 3, price = 7500, level = 4,
                L = 4.6f, W = 1.86f, H = 1.75f, gc = 0.27f, r = 0.37f, tw = 0.25f, wb = 2.75f, fo = 0.85f,
                bumpH = 0.64f, noseH = 1.03f, rake = 0.08f, cowl = new Vector2(1.0f, 1.15f), roofF = 0.46f, roofR = -1.72f,
                deck = new Vector2(-2.14f, 1.18f), tail = new Vector2(-2.22f, 1.14f), tailMid = 0.8f, pillars = new[] { -0.3f, -1.25f }, hatch = true,
                def = Look("green", "five") },
            // 2000s fastback: long hood, arched roof, short tail.
            new CarSpec { id = "hayate", maker = "Kuroda", name = "Hayate", cls = "Fastback coupe", tier = 4, price = 12000, level = 5,
                L = 4.31f, W = 1.82f, H = 1.32f, gc = 0.13f, r = 0.34f, tw = 0.27f, wb = 2.65f, fo = 0.86f, sport = true,
                bumpH = 0.46f, noseH = 0.7f, rake = 0.2f, cowl = new Vector2(0.6f, 0.93f), roofF = 0.02f, roofR = -0.5f,
                deck = new Vector2(-1.6f, 0.98f), tail = new Vector2(-2.09f, 0.9f), tailMid = 0.62f, pillars = new[] { -0.52f },
                def = Look("silver", "five") },
            new CarSpec { id = "rampart", maker = "Marlowe", name = "Rampart", cls = "Muscle coupe", tier = 4, price = 14000, level = 5,
                L = 4.85f, W = 1.9f, H = 1.33f, gc = 0.15f, r = 0.35f, tw = 0.27f, wb = 2.85f, fo = 0.9f,
                bumpH = 0.46f, noseH = 0.75f, rake = 0.06f, cowl = new Vector2(0.56f, 0.9f), roofF = 0.02f, roofR = -0.86f,
                deck = new Vector2(-1.66f, 0.92f), tail = new Vector2(-2.34f, 0.86f), tailMid = 0.6f, pillars = new[] { -0.72f }, chrome = true,
                def = Look("black", "five", "silver", "twin", "white") },
            // Long-nose American sports car: cabin set far back, big rear glass.
            new CarSpec { id = "tradewind", maker = "Marlowe", name = "Tradewind", cls = "Long-nose sports car", tier = 5, price = 22000, level = 6,
                L = 4.48f, W = 1.8f, H = 1.19f, gc = 0.12f, r = 0.33f, tw = 0.28f, wb = 2.5f, fo = 0.94f, sport = true,
                bumpH = 0.37f, noseH = 0.52f, rake = 0.4f, cowl = new Vector2(0.32f, 0.83f), roofF = -0.2f, roofR = -0.72f,
                deck = new Vector2(-1.45f, 0.87f), tail = new Vector2(-2.12f, 0.84f), tailMid = 0.6f, lights = "slim",
                def = Look("red", "turbine") },
            new CarSpec { id = "falena", maker = "Tessaro", name = "Falena", cls = "Sports coupe", tier = 5, price = 26000, level = 7,
                L = 4.3f, W = 1.84f, H = 1.22f, gc = 0.12f, r = 0.33f, tw = 0.26f, wb = 2.5f, fo = 0.9f, sport = true,
                bumpH = 0.38f, noseH = 0.6f, rake = 0.3f, cowl = new Vector2(0.6f, 0.84f), roofF = 0.06f, roofR = -0.56f,
                deck = new Vector2(-1.34f, 0.87f), tail = new Vector2(-2.03f, 0.82f), tailMid = 0.56f, pillars = new[] { -0.5f },
                def = Look("blue", "turbine", "gunmetal") },
            new CarSpec { id = "strale", maker = "Tessaro", name = "Strale", cls = "Supercar", tier = 6, price = 60000, level = 8,
                L = 4.5f, W = 1.98f, H = 1.13f, gc = 0.11f, r = 0.33f, tw = 0.3f, wb = 2.65f, fo = 0.85f, sport = true,
                bumpH = 0.31f, noseH = 0.5f, rake = 0.42f, cowl = new Vector2(0.9f, 0.8f), roofF = 0.3f, roofR = -0.46f,
                deck = new Vector2(-1.18f, 0.88f), tail = new Vector2(-2.16f, 0.9f), tailMid = 0.58f, lights = "slim",
                def = Look("lime", "dish", "black", "none", "white", "wing") },
        };

        public static CarSpec FindCar(string id)
        {
            for (int i = 0; i < Cars.Count; i++) if (Cars[i].id == id) return Cars[i];
            return null;
        }

        /// <summary>Percent added to a car's earnings by everything fitted that it did not leave the dealership with.</summary>
        public static int ModBonus(CarSpec spec, CarLook look)
        {
            int total = 0;
            for (int i = 0; i < Parts.Length; i++)
            {
                PartGroup g = Parts[i];
                string now = look.Get(g.key);
                if (now == spec.def.Get(g.key)) continue;
                if (g.key == "stripeColor" && look.stripe == "none") continue;
                total += g.Find(now).bonus;
            }
            return total;
        }
    }
}
