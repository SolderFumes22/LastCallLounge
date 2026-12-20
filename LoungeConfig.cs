using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastCallLounge
{
    // All the knobs live in BepInEx\config\SolderFumes.LastCallLounge.cfg after the first launch.
    // Slot odds and spins only matter on the HOST (the host spins the reels).
    internal static class LoungeConfig
    {
        // Where things spawn at The Company
        internal static ConfigEntry<Vector3> SlotsPosition;
        internal static ConfigEntry<float> SlotsRotation;
        internal static ConfigEntry<Vector3> BarPosition;
        internal static ConfigEntry<float> BarRotation;

        // Slot machine
        internal static ConfigEntry<int> SpinLimit;
        internal static ConfigEntry<bool> OneSlotsPerPlayer;
        internal static ConfigEntry<int> SlotsCount;
        internal static ConfigEntry<float> SlotsSpacing;
        internal static ConfigEntry<float> SpinSeconds;
        internal static ConfigEntry<int> MaxScrapValue;

        // How often each symbol shows up on a reel (bigger number = more common)
        internal static ConfigEntry<int> ReelBell, ReelCoin, ReelBottle, ReelBolt, ReelSkull;

        // Bar
        internal static ConfigEntry<float> DrinkCooldownSeconds;

        // Sound
        internal static ConfigEntry<float> SoundVolume;

        // Keys (change these if another mod already uses them)
        internal static ConfigEntry<Key> PositionKey;
        internal static ConfigEntry<bool> DebugScrapEnabled;
        internal static ConfigEntry<Key> DebugScrapKey;

        internal static void Bind(ConfigFile cfg)
        {
            SlotsPosition = cfg.Bind("Placement", "SlotsPosition", new Vector3(-24f, -2.62f, -10f),
                "Where the slot machine spawns at The Company. Press F8 in game to print your own position.");
            SlotsRotation = cfg.Bind("Placement", "SlotsRotation", 90f, "Which way the slot machine faces (degrees).");
            BarPosition = cfg.Bind("Placement", "BarPosition", new Vector3(-24f, -2.62f, -4f),
                "Where the bar spawns at The Company. Press F8 in game to print your own position.");
            BarRotation = cfg.Bind("Placement", "BarRotation", 90f, "Which way the bar faces (degrees).");

            SpinLimit = cfg.Bind("Slots", "SpinLimit", 0,
                "How many spins each slot machine allows per visit to The Company. 0 = unlimited.");
            OneSlotsPerPlayer = cfg.Bind("Slots", "OneMachinePerPlayer", true,
                "true = spawn one slot machine for every player in the lobby when you land. false = use SlotsCount.");
            SlotsCount = cfg.Bind("Slots", "SlotsCount", 1, "How many slot machines to spawn when OneMachinePerPlayer is false.");
            SlotsSpacing = cfg.Bind("Slots", "SlotsSpacing", 1.6f,
                "Gap between slot machines (meters). They line up side by side starting at SlotsPosition. Use a negative number to line them up the other way.");
            SpinSeconds = cfg.Bind("Slots", "SpinSeconds", 3f, "How long the reels take to reveal.");
            MaxScrapValue = cfg.Bind("Slots", "MaxScrapValue", 1500,
                "A single piece of scrap can never go above this value from spinning. Keeps huge numbers from breaking the game.");

            ReelBell = cfg.Bind("Reels", "Bell", 1, "Rare. Three bells = Company Bonus (x5).");
            ReelCoin = cfg.Bind("Reels", "Coin", 3, "Three coins = Cash out (x3).");
            ReelBottle = cfg.Bind("Reels", "Bottle", 3, "Three bottles = Round's on me (x1.5, whole crew gets drunk).");
            ReelBolt = cfg.Bind("Reels", "Bolt", 3, "Three bolts = Patched up (x1.5, whole crew heals).");
            ReelSkull = cfg.Bind("Reels", "Skull", 2, "Three skulls = Bad shift (x0.25, crew takes a little damage, spinner gets a random punishment). Two skulls = lose half.");

            DrinkCooldownSeconds = cfg.Bind("Bar", "DrinkCooldownSeconds", 5f, "How long each player waits between drinks.");

            SoundVolume = cfg.Bind("Sound", "Volume", 0.8f, "Volume of the slot machine and bar sounds, 0 to 1. Only affects your own game.");

            PositionKey = cfg.Bind("Keys", "ShowPositionKey", Key.F8,
                "Shows your position on screen (for placing the slots and bar). Set to None to turn it off.");
            DebugScrapEnabled = cfg.Bind("Testing", "EnableSpawnScrapKey", false,
                "TESTING ONLY. Lets the HOST press the spawn-scrap key at The Company to drop a random piece of scrap. Leave false for normal play.");
            DebugScrapKey = cfg.Bind("Testing", "SpawnScrapKey", Key.F9, "Key that spawns a piece of scrap when EnableSpawnScrapKey is true.");
        }
    }
}
