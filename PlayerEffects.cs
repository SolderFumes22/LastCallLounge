using System.Collections;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace LastCallLounge
{
    // Things that happen to the LOCAL player. Every effect here is only ever run on the
    // computer of the player it affects; the game then syncs the result to everyone else.
    internal static class PlayerEffects
    {
        internal static PlayerControllerB LocalPlayer => GameNetworkManager.Instance?.localPlayerController;

        internal static bool IsLocal(PlayerControllerB player) => player != null && player == LocalPlayer;

        // ---------- Drunk ----------
        // Copies what the TZP-Inhalant does each frame: push "drunknessInertia" up and flag
        // that drunkness is increasing. The game handles the wobble and wear-off by itself.
        // Field names are looked up by name so a game update renames them -> warning, not crash.
        private static bool warnedDrunkFields;

        internal static IEnumerator GetDrunk(PlayerControllerB player, float strength, float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end && player != null && !player.isPlayerDead)
            {
                var t = Traverse.Create(player);
                var inertia = t.Field("drunknessInertia");
                var increasing = t.Field("increasingDrunknessThisFrame");
                if (!inertia.FieldExists() || !increasing.FieldExists())
                {
                    if (!warnedDrunkFields)
                    {
                        Plugin.Log.LogWarning("Drunk fields not found on PlayerControllerB; drinks won't make you drunk.");
                        warnedDrunkFields = true;
                    }
                    yield break;
                }

                float current = inertia.GetValue<float>();
                inertia.SetValue(Mathf.Clamp(current + Time.deltaTime * strength, 0.1f, 3f));
                increasing.SetValue(true);
                yield return null;
            }
        }

        // ---------- Heal ----------
        internal static void HealFull(PlayerControllerB player)
        {
            if (player == null || player.isPlayerDead) return;
            player.health = 100;
            var t = Traverse.Create(player);
            if (t.Field("criticallyInjured").FieldExists()) t.Field("criticallyInjured").SetValue(false);
            if (t.Field("bleedingHeavily").FieldExists()) t.Field("bleedingHeavily").SetValue(false);
            if (HUDManager.Instance != null)
            {
                Traverse.Create(HUDManager.Instance).Method("UpdateHealthUI", new object[] { 100, false }).GetValue();
            }
        }

        // ---------- Hurt (never lethal) ----------
        internal static void HurtNonLethal(PlayerControllerB player, int amount)
        {
            if (player == null || player.isPlayerDead) return;
            int safe = Mathf.Min(amount, player.health - 1);
            if (safe <= 0) return;
            player.DamagePlayer(safe, true, true, CauseOfDeath.Blast);
        }

        // ---------- Punishment: no sprinting ----------
        // Keeps the stamina bar empty for a while.
        internal static IEnumerator NoSprint(PlayerControllerB player, float seconds)
        {
            float end = Time.time + seconds;
            var meter = Traverse.Create(player).Field("sprintMeter");
            if (!meter.FieldExists())
            {
                Plugin.Log.LogWarning("sprintMeter not found on PlayerControllerB; no-sprint punishment skipped.");
                yield break;
            }
            while (Time.time < end && player != null && !player.isPlayerDead)
            {
                meter.SetValue(0f);
                yield return null;
            }
        }

        // ---------- Punishment: drop what you're holding ----------
        // Uses the game's own "drop item" so it syncs to everyone. Called with its default
        // arguments, looked up at runtime so a game update can't break the build.
        internal static void DropEverything(PlayerControllerB player)
        {
            if (player == null || player.isPlayerDead || player.currentlyHeldObjectServer == null) return;
            MethodInfo drop = AccessTools.Method(typeof(PlayerControllerB), "DiscardHeldObject");
            if (drop == null)
            {
                Plugin.Log.LogWarning("DiscardHeldObject not found; drop punishment skipped.");
                return;
            }
            ParameterInfo[] ps = drop.GetParameters();
            object[] args = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue
                        : (ps[i].ParameterType.IsValueType ? System.Activator.CreateInstance(ps[i].ParameterType) : null);
            }
            drop.Invoke(player, args);
        }

        // ---------- Message on screen ----------
        internal static void Tip(string header, string body, bool warning = false)
        {
            if (HUDManager.Instance != null)
            {
                HUDManager.Instance.DisplayTip(header, body, warning);
            }
        }
    }
}
