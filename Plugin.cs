using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace LastCallLounge
{
    [BepInPlugin(GUID, NAME, VERSION)]
    [BepInDependency(LethalLib.Plugin.ModGUID)]   // load after LethalLib
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "SolderFumes.LastCallLounge";
        public const string NAME = "LastCallLounge";
        public const string VERSION = "0.1.2";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;

            // 1. Settings file (BepInEx\config\SolderFumes.LastCallLounge.cfg)
            LoungeConfig.Bind(Config);

            // 2. Registers our network messages (RPCs). Needed because NetcodePatcher runs on this mod.
            InitNetworkRpcs();

            // 3. Build the placeholder boxes and attach the scripts
            ModelSkin.Folder = Path.GetDirectoryName(Info.Location);
            BuildPrefabs();

            // 4. Load sound files from the "sounds" folder next to the DLL
            SoundBank.LoadAll(Path.GetDirectoryName(Info.Location));

            // 5. Turns on the [HarmonyPatch] classes (the spawner)
            new Harmony(GUID).PatchAll();

            Log.LogInfo("LastCallLounge loaded! Quota Slots and the bar are ready.");
        }

        private static void BuildPrefabs()
        {
            // Red slot machine: 1m wide, 2m tall
            GameObject slots = Placeholders.MakeBox("LCL_QuotaSlots", new Vector3(1f, 2f, 1f),
                new Color(0.8f, 0.1f, 0.1f), "Pull the lever : [E]");
            slots.AddComponent<SlotMachine>();
            // Real model from the "models" folder, if it's there (otherwise the red box stays)
            if (ModelSkin.Exists("QuotaSlots")) slots.AddComponent<ModelSkin>().modelName = "QuotaSlots";
            LoungeSpawner.SlotsPrefab = slots;

            // Bar counter: about 3.7m long, waist high
            GameObject bar = Placeholders.MakeBox("LCL_Bar", new Vector3(3.66f, 1.15f, 0.82f),
                new Color(0.4f, 0.25f, 0.1f), "Order a drink : [E]");
            bar.AddComponent<LoungeBar>();
            if (ModelSkin.Exists("Bar")) bar.AddComponent<ModelSkin>().modelName = "Bar";
            LoungeSpawner.BarPrefab = bar;
        }

        private static void InitNetworkRpcs()
        {
            foreach (var type in Assembly.GetExecutingAssembly().GetTypes())
            {
                foreach (var method in type.GetMethods(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                {
                    if (method.GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false).Length > 0)
                    {
                        method.Invoke(null, null);
                    }
                }
            }
        }
    }
}
