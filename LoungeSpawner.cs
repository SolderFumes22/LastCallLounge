using System.Collections.Generic;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace LastCallLounge
{
    // Puts the slot machine and bar at The Company when you land, and removes them when you leave.
    // Only the HOST spawns things; the game sends them to everyone else automatically.
    [HarmonyPatch(typeof(RoundManager))]
    internal static class LoungeSpawner
    {
        // The Company is found by its MAP (scene) name, not its level number.
        // Level numbers can shift in modded packs with extra moons; the scene name doesn't.
        private const string CompanySceneName = "CompanyBuilding";

        private static bool IsCompany(SelectableLevel level)
        {
            return level != null && level.sceneName == CompanySceneName;
        }

        internal static GameObject SlotsPrefab;
        internal static GameObject BarPrefab;

        private static readonly List<NetworkObject> spawned = new List<NetworkObject>();

        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        // Runs when a level starts loading
        [HarmonyPatch("LoadNewLevelWait")]
        [HarmonyPrefix]
        private static void OnLevelLoading(RoundManager __instance)
        {
            if (!IsHost) return;
            DespawnAll();

            var level = __instance.currentLevel;
            bool company = IsCompany(level);
            Plugin.Log.LogInfo($"Level loading: {level?.PlanetName} (scene {level?.sceneName}, id {level?.levelID}) -> lounge {(company ? "ON" : "off")}");
            if (!company) return;

            SpawnSlotsRow();
            Spawn(BarPrefab, LoungeConfig.BarPosition.Value, LoungeConfig.BarRotation.Value);
        }

        // Runs when the ship leaves
        [HarmonyPatch("DespawnPropsAtEndOfRound")]
        [HarmonyPostfix]
        private static void OnRoundEnd()
        {
            if (!IsHost) return;
            DespawnAll();
        }

        // One machine per player (or a fixed number), lined up side by side
        private static void SpawnSlotsRow()
        {
            int count = LoungeConfig.OneSlotsPerPlayer.Value
                ? NetworkManager.Singleton.ConnectedClientsIds.Count
                : LoungeConfig.SlotsCount.Value;
            count = Mathf.Clamp(count, 1, 32);

            float yaw = LoungeConfig.SlotsRotation.Value;
            Vector3 sideways = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            for (int i = 0; i < count; i++)
            {
                Vector3 pos = LoungeConfig.SlotsPosition.Value + sideways * (LoungeConfig.SlotsSpacing.Value * i);
                Spawn(SlotsPrefab, pos, yaw);
            }
        }

        private static void Spawn(GameObject prefab, Vector3 position, float yaw)
        {
            if (prefab == null) return;
            GameObject obj = Object.Instantiate(prefab, position, Quaternion.Euler(0f, yaw, 0f));
            var netObj = obj.GetComponent<NetworkObject>();
            netObj.Spawn(true); // true = clean it up automatically if the lobby closes
            spawned.Add(netObj);
            Plugin.Log.LogInfo($"Spawned {prefab.name} at {position}");
        }

        internal static void DespawnAll()
        {
            foreach (var netObj in spawned)
            {
                if (netObj != null && netObj.IsSpawned) netObj.Despawn(true);
            }
            spawned.Clear();
        }
    }

    // Extra safety: also clear the lounge the moment the ship takes off
    [HarmonyPatch(typeof(StartOfRound))]
    internal static class LoungeShipLeave
    {
        [HarmonyPatch("ShipLeave")]
        [HarmonyPostfix]
        private static void OnShipLeave()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
            LoungeSpawner.DespawnAll();
        }
    }
}
