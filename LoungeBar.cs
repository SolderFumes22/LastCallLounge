using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastCallLounge
{
    internal class Drink
    {
        public string Name;
        public float Strength;   // how fast you get drunk
        public float Seconds;    // how long it keeps hitting
        public bool Mystery;     // random surprise instead
    }

    // Same rule as the slot machine: ask the host, host tells everyone, each computer only touches its own player.
    internal class LoungeBar : NetworkBehaviour
    {
        internal static readonly List<Drink> Drinks = new List<Drink>
        {
            new Drink { Name = "a cheap beer",     Strength = 0.6f, Seconds = 4f },
            new Drink { Name = "a whiskey",        Strength = 1.2f, Seconds = 5f },
            new Drink { Name = "a mystery shot",   Mystery = true },
        };

        private InteractTrigger trigger;
        private readonly Dictionary<ulong, float> nextDrinkTime = new Dictionary<ulong, float>(); // host only

        private void Awake()
        {
            trigger = GetComponentInChildren<InteractTrigger>();
            display = FloatingDisplay.Create(transform, 1.7f); // just above the counter
        }

        private FloatingDisplay display;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (trigger != null)
            {
                Placeholders.FillEmptyEvents(trigger);
                Placeholders.BorrowHoverIcon(trigger);
                trigger.onInteract.AddListener(OnInteract);
                trigger.hoverTip = "Order a drink : [E]";
            }
        }

        // Keyboard helpers (keys are set in the config):
        //   ShowPositionKey (F8)  - shows your position, for placing the slots and bar
        //   SpawnScrapKey   (F9)  - TESTING ONLY, host only, drops a random piece of scrap
        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            var me = PlayerEffects.LocalPlayer;
            if (me == null) return;

            if (Pressed(kb, LoungeConfig.PositionKey.Value))
            {
                Vector3 p = me.transform.position;
                float yaw = me.transform.eulerAngles.y;
                string text = $"x {p.x:F2}  y {p.y:F2}  z {p.z:F2}  facing {yaw:F0}";
                Plugin.Log.LogInfo($"[Position] {text}");
                PlayerEffects.Tip("Your position", text);
            }

            if (LoungeConfig.DebugScrapEnabled.Value && IsServer && Pressed(kb, LoungeConfig.DebugScrapKey.Value))
            {
                SpawnTestScrap(me.transform.position + me.transform.forward * 1.5f + Vector3.up * 0.5f);
            }
        }

        private static bool Pressed(Keyboard kb, Key key)
        {
            if (key == Key.None) return false;
            var control = kb[key];
            return control != null && control.wasPressedThisFrame;
        }

        // ---------- Testing: spawn scrap (host only) ----------
        private void SpawnTestScrap(Vector3 position)
        {
            var items = StartOfRound.Instance?.allItemsList?.itemsList;
            if (items == null) return;

            var scrapTypes = new List<Item>();
            foreach (var item in items)
            {
                if (item != null && item.isScrap && item.spawnPrefab != null) scrapTypes.Add(item);
            }
            if (scrapTypes.Count == 0) return;

            Item pick = scrapTypes[Random.Range(0, scrapTypes.Count)];
            GameObject obj = Instantiate(pick.spawnPrefab, position, Quaternion.identity);
            var grabbable = obj.GetComponent<GrabbableObject>();
            var netObj = obj.GetComponent<NetworkObject>();
            if (grabbable == null || netObj == null)
            {
                Destroy(obj);
                return;
            }

            grabbable.fallTime = 0f;
            netObj.Spawn();

            int value = Random.Range(30, 120);
            SetTestScrapValueClientRpc(netObj, value);
            Plugin.Log.LogInfo($"[Testing] Spawned {pick.itemName} worth {value}");
        }

        // Scrap value only changes on the computer that runs it, so tell everyone
        [ClientRpc]
        private void SetTestScrapValueClientRpc(NetworkObjectReference scrapRef, int value)
        {
            if (!scrapRef.TryGet(out NetworkObject obj)) return;
            var grabbable = obj.GetComponent<GrabbableObject>();
            if (grabbable != null) grabbable.SetScrapValue(value);
        }

        private void OnInteract(PlayerControllerB player)
        {
            if (!PlayerEffects.IsLocal(player)) return;
            DrinkServerRpc(player.NetworkObject);
        }

        [ServerRpc(RequireOwnership = false)]
        private void DrinkServerRpc(NetworkObjectReference playerRef, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (nextDrinkTime.TryGetValue(sender, out float next) && Time.time < next) return;
            nextDrinkTime[sender] = Time.time + LoungeConfig.DrinkCooldownSeconds.Value;

            int drink = Random.Range(0, Drinks.Count);
            int surprise = Random.Range(0, 3); // only used by the mystery shot
            DrinkClientRpc(playerRef, drink, surprise);
        }

        private System.Collections.IEnumerator GulpLater(PlayerControllerB drinker)
        {
            yield return new WaitForSeconds(1.5f);
            if (drinker != null) SoundBank.Play("gulp", drinker.transform.position + Vector3.up * 1.5f);
        }

        [ClientRpc]
        private void DrinkClientRpc(NetworkObjectReference playerRef, int drinkIndex, int surprise)
        {
            if (!playerRef.TryGet(out NetworkObject playerObj)) return;
            var drinker = playerObj.GetComponent<PlayerControllerB>();
            if (drinker == null) return;

            Drink drink = Drinks[drinkIndex];
            string line = $"{drinker.playerUsername} downs {drink.Name}";
            if (drink.Mystery)
            {
                string[] surprises = { "<color=#ff5555>...it was VERY strong</color>", "<color=#66ff66>...and feels great</color>", "<color=#ff5555>...that was NOT a drink</color>" };
                line += "\n" + surprises[Mathf.Clamp(surprise, 0, surprises.Length - 1)];
            }
            display?.Show(line, 4f);
            SoundBank.Play("pour", transform.position + Vector3.up);
            StartCoroutine(GulpLater(drinker));

            if (!PlayerEffects.IsLocal(drinker)) return;   // everything below only happens to the drinker

            if (!drink.Mystery)
            {
                StartCoroutine(PlayerEffects.GetDrunk(drinker, drink.Strength, drink.Seconds));
                return;
            }

            switch (surprise)
            {
                case 0:
                    StartCoroutine(PlayerEffects.GetDrunk(drinker, 2.5f, 8f));
                    break;
                case 1:
                    PlayerEffects.HealFull(drinker);
                    break;
                default:
                    PlayerEffects.HurtNonLethal(drinker, 15);
                    break;
            }
        }
    }
}
