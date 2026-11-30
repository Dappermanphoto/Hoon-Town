using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoonTown
{
    /// <summary>One car the player owns. Saved with the game.</summary>
    [Serializable]
    public class OwnedCar
    {
        public string uid, model;
        public int slot;
        public CarLook look = new CarLook();
        public string run = "";         // id of the run it is out on, or empty when it is home
        public long runStart, runEnd;   // clock times in milliseconds
        public int invested;            // coins spent on parts, half of which come back when sold
    }

    /// <summary>Everything that is saved between sessions.</summary>
    [Serializable]
    public class SaveData
    {
        public int v = 1;
        public long coins = Catalog.StartCoins;
        public int xp, level = 1;
        public int slots = Catalog.StartSlots, stalls = Catalog.StartStalls;
        public int nextUid = 1;
        public bool started;
        public bool sound = true;
        public int runsDone, served;
        public long earned, spent;
        public List<OwnedCar> cars = new List<OwnedCar>();
    }

    public class LevelUp
    {
        public int level, bonus;
        public List<string> unlocked = new List<string>();
    }

    /// <summary>
    /// The rules: coins, XP, buying, selling, runs, services, saving.
    /// Screens and the 3D world only read from here and call these methods.
    /// A method that can fail returns a message to show the player, or null when it worked.
    /// </summary>
    public static class Game
    {
        public static SaveData S = new SaveData();
        public static event Action Changed;
        const string SaveKey = "hoontown.save.v1";

        /// <summary>Lets tests jump the clock forward without waiting.</summary>
        public static long TimeSkewMs;
        public static long Now { get { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + TimeSkewMs; } }

        // ---------- saving ----------
        public static void Load()
        {
            Changed = null;     // drop listeners left over from an earlier play session
            S = null;
            try
            {
                string json = PlayerPrefs.GetString(SaveKey, "");
                if (!string.IsNullOrEmpty(json)) S = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception e) { Debug.LogWarning("Could not read the save, starting fresh. " + e.Message); }
            if (S == null || S.v != 1) S = new SaveData();
            if (S.cars == null) S.cars = new List<OwnedCar>();
            S.cars.RemoveAll(c => c == null || Catalog.FindCar(c.model) == null);
            for (int i = 0; i < S.cars.Count; i++) { if (S.cars[i].look == null) S.cars[i].look = Catalog.FindCar(S.cars[i].model).def.Clone(); if (S.cars[i].run == null) S.cars[i].run = ""; }
            S.slots = Mathf.Clamp(S.slots, Catalog.StartSlots, Catalog.MaxSlots);
            S.stalls = Mathf.Clamp(S.stalls, Catalog.StartStalls, Catalog.MaxStalls);
            S.level = Mathf.Max(1, S.level);
        }

        public static void Save(bool flush = false)
        {
            try
            {
                PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(S));
                if (flush) PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogWarning("Could not save. " + e.Message); }
        }

        public static void Reset()
        {
            S = new SaveData();
            Save(true);
            Notify();
        }

        static void Notify()
        {
            Save();
            if (Changed != null) Changed();
        }

        // ---------- money and levels ----------
        static List<LevelUp> Earn(long coins, int xp)
        {
            List<LevelUp> ups = new List<LevelUp>();
            S.coins += coins; S.earned += coins; S.xp += xp;
            while (S.xp >= Catalog.XpToNext(S.level))
            {
                S.xp -= Catalog.XpToNext(S.level);
                S.level++;
                LevelUp up = new LevelUp { level = S.level, bonus = Catalog.LevelBonus(S.level), unlocked = Unlocks(S.level) };
                S.coins += up.bonus;
                ups.Add(up);
            }
            return ups;
        }

        static bool Spend(long coins)
        {
            if (S.coins < coins) return false;
            S.coins -= coins; S.spent += coins;
            return true;
        }

        static string Short(long need) { return "You need " + (need - S.coins).ToString("N0") + " more coins."; }

        public static List<string> Unlocks(int level)
        {
            List<string> names = new List<string>();
            foreach (CarSpec c in Catalog.Cars) if (c.level == level) names.Add(c.FullName);
            foreach (Service s in Catalog.Services) if (s.level == level) names.Add(s.name);
            foreach (Run r in Catalog.Runs) if (r.level == level) names.Add(r.name);
            return names;
        }

        // ---------- cars ----------
        public static OwnedCar Car(string uid)
        {
            for (int i = 0; i < S.cars.Count; i++) if (S.cars[i].uid == uid) return S.cars[i];
            return null;
        }

        public static int FreeSlot()
        {
            for (int i = 0; i < S.slots; i++)
            {
                bool taken = false;
                for (int k = 0; k < S.cars.Count; k++) if (S.cars[k].slot == i) { taken = true; break; }
                if (!taken) return i;
            }
            return -1;
        }

        static OwnedCar AddCar(CarSpec spec)
        {
            OwnedCar car = new OwnedCar { uid = "c" + S.nextUid++, model = spec.id, slot = FreeSlot(), look = spec.def.Clone() };
            S.cars.Add(car);
            return car;
        }

        public static OwnedCar PickStarter(string model)
        {
            CarSpec spec = Catalog.FindCar(model);
            if (S.started || spec == null) return null;
            S.started = true;
            OwnedCar car = AddCar(spec);
            Notify();
            return car;
        }

        public static string BuyCar(string model, out OwnedCar car)
        {
            car = null;
            CarSpec spec = Catalog.FindCar(model);
            if (spec == null) return "Unknown car.";
            if (S.level < spec.level) return "Reach level " + spec.level + " to buy this car.";
            if (FreeSlot() < 0) return "Every parking slot is full. Buy another slot or sell a car first.";
            if (!Spend(spec.price)) return Short(spec.price);
            car = AddCar(spec);
            Notify();
            return null;
        }

        public static long SellValue(OwnedCar car) { return Mathf.RoundToInt(Catalog.FindCar(car.model).price * 0.6f + car.invested * 0.5f); }

        public static string SellCar(string uid, out long value)
        {
            value = 0;
            OwnedCar car = Car(uid);
            if (car == null) return "That car is gone.";
            if (S.cars.Count <= 1) return "Keep at least one car.";
            if (car.run != "") return "Wait for the car to come back first.";
            value = SellValue(car);
            S.coins += value;
            S.cars.Remove(car);
            Notify();
            return null;
        }

        // ---------- customizing ----------
        /// <summary>Price of moving a car from its current look to "look". Parts already on the car are free.</summary>
        public static int ChangeCost(OwnedCar car, CarLook look, out int changes)
        {
            int total = 0; changes = 0;
            foreach (PartGroup g in Catalog.Parts)
            {
                if (look.Get(g.key) == car.look.Get(g.key)) continue;
                total += g.Find(look.Get(g.key)).price;
                changes++;
            }
            return total;
        }

        public static string ApplyLook(string uid, CarLook look, out int cost)
        {
            cost = 0;
            OwnedCar car = Car(uid);
            if (car == null) return "That car is gone.";
            int changes;
            cost = ChangeCost(car, look, out changes);
            if (!Spend(cost)) return Short(cost);
            car.look = look.Clone();
            car.invested += cost;
            Notify();
            return null;
        }

        /// <summary>Percent this car earns on top of the base pay, from the parts fitted to it.</summary>
        public static int ModBonus(OwnedCar car) { return Catalog.ModBonus(Catalog.FindCar(car.model), car.look); }

        // ---------- runs (the player's own cars) ----------
        public static int RunPayout(Run run, CarSpec spec, int bonusPercent) { return Mathf.RoundToInt(run.coins * spec.JobMultiplier * (1f + bonusPercent / 100f)); }
        public static int RunXp(Run run, CarSpec spec) { return Mathf.RoundToInt(run.xp * (1f + (spec.tier - 1) * 0.1f)); }
        public static int RunLeft(OwnedCar car) { return car.run == "" ? 0 : Mathf.Max(0, Mathf.CeilToInt((car.runEnd - Now) / 1000f)); }
        public static bool RunDone(OwnedCar car) { return car.run != "" && Now >= car.runEnd; }
        public static float RunProgress(OwnedCar car)
        {
            if (car.run == "") return 0f;
            long span = Math.Max(1L, car.runEnd - car.runStart);
            return Mathf.Clamp01((Now - car.runStart) / (float)span);
        }

        public static string StartRun(string uid, string runId)
        {
            OwnedCar car = Car(uid); Run run = Catalog.FindRun(runId);
            if (car == null || run == null) return "That run is not available.";
            if (car.run != "") return "This car is already out.";
            if (S.level < run.level) return "Reach level " + run.level + " for this run.";
            car.run = run.id; car.runStart = Now; car.runEnd = Now + run.secs * 1000L;
            Notify();
            return null;
        }

        public static bool CollectRun(string uid, out int coins, out int xp, out List<LevelUp> ups)
        {
            coins = 0; xp = 0; ups = null;
            OwnedCar car = Car(uid);
            if (car == null || !RunDone(car)) return false;
            Run run = Catalog.FindRun(car.run); CarSpec spec = Catalog.FindCar(car.model);
            car.run = "";
            if (run == null) { Notify(); return false; }
            coins = RunPayout(run, spec, ModBonus(car)); xp = RunXp(run, spec);
            S.runsDone++;
            ups = Earn(coins, xp);
            Notify();
            return true;
        }

        // ---------- services (customers) ----------
        public static int ServicePayout(Service s, CarSpec customer) { return Mathf.RoundToInt(s.coins * customer.JobMultiplier); }
        public static int ServiceXp(Service s, CarSpec customer) { return Mathf.RoundToInt(s.xp * (1f + (customer.tier - 1) * 0.1f)); }

        public static List<LevelUp> CompleteService(Service s, CarSpec customer, out int coins, out int xp)
        {
            coins = ServicePayout(s, customer); xp = ServiceXp(s, customer);
            S.served++;
            List<LevelUp> ups = Earn(coins, xp);
            Notify();
            return ups;
        }

        // ---------- growing the lot ----------
        public static int NextSlotPrice() { return S.slots >= Catalog.MaxSlots ? -1 : Catalog.SlotPrices[S.slots - Catalog.StartSlots]; }
        public static int NextStallPrice() { return S.stalls >= Catalog.MaxStalls ? -1 : Catalog.StallPrices[S.stalls - Catalog.StartStalls]; }

        public static string BuySlot()
        {
            int price = NextSlotPrice();
            if (price < 0) return "The lot is as big as it gets for now.";
            if (!Spend(price)) return Short(price);
            S.slots++;
            Notify();
            return null;
        }

        public static string BuyStall()
        {
            int price = NextStallPrice();
            if (price < 0) return "Every stall is already open.";
            if (!Spend(price)) return Short(price);
            S.stalls++;
            Notify();
            return null;
        }

        public static void SetSound(bool on) { S.sound = on; Notify(); }

        /// <summary>For testing: hand out coins.</summary>
        public static void Grant(long coins) { S.coins += coins; Notify(); }
    }
}
