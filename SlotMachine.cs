using System.Collections;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace LastCallLounge
{
    // The five symbols on each reel. Order matters (the host sends these numbers to everyone).
    internal enum Symbol { Bell, Coin, Bottle, Bolt, Skull }

    // Who a payout's crew effect hits
    internal enum Target { None, Spinner, Everyone }

    // Special things a payout does besides changing the scrap value
    internal enum Effect { None, Drunk, Heal, Hurt }

    internal class Payout
    {
        public string Name;          // big text on screen
        public string Message;       // small text; {0} = spinner's name
        public float Multiplier;     // applied to the scrap value
        public Effect Effect;
        public Target Target;
        public bool Warning;         // red tip instead of yellow
        public bool Punish;          // the spinner also gets a random punishment
    }

    internal class Punishment
    {
        public string Name;
        public string Message;       // {0} = spinner's name
    }

    // "Quota Slots": three reels, the combo decides the payout.
    //
    // THE RULE that keeps multiplayer working:
    //   1. The player who presses E asks the HOST (ServerRpc).
    //   2. The host spins all three reels and tells EVERYONE the symbols (ClientRpc).
    //   3. Each computer plays it out, and only changes its OWN player (drunk, heal, hurt).
    internal class SlotMachine : NetworkBehaviour
    {
        // Every possible payout. Order matters: the host sends the index.
        internal static readonly Payout[] Payouts =
        {
            /* 0 */ new Payout { Name = "COMPANY BONUS",  Message = "{0} rang the bell three times. x5!",            Multiplier = 5f },
            /* 1 */ new Payout { Name = "Cash out",       Message = "{0} hit three coins. x3",                      Multiplier = 3f },
            /* 2 */ new Payout { Name = "Round's on me!", Message = "{0} hit three bottles. Drinks for the crew!",  Multiplier = 1.5f, Effect = Effect.Drunk, Target = Target.Everyone },
            /* 3 */ new Payout { Name = "Patched up",     Message = "{0} hit three bolts. The crew is healed",     Multiplier = 1.5f, Effect = Effect.Heal,  Target = Target.Everyone },
            /* 4 */ new Payout { Name = "Bad shift",      Message = "{0} hit three skulls. Everyone feels it",     Multiplier = 0.25f, Effect = Effect.Hurt, Target = Target.Everyone, Warning = true, Punish = true },
            /* 5 */ new Payout { Name = "Pair",           Message = "{0} got a pair. x1.5",                         Multiplier = 1.5f },
            /* 6 */ new Payout { Name = "Two skulls",     Message = "{0} got two skulls. Lost half",                Multiplier = 0.5f, Warning = true },
            /* 7 */ new Payout { Name = "No dice",        Message = "{0} got nothing. The house takes a cut",       Multiplier = 0.8f },
        };

        // Punishments for the spinner on a really bad spin. None of them kill.
        internal static readonly Punishment[] Punishments =
        {
            /* 0 */ new Punishment { Name = "WRITTEN UP",    Message = "{0} can't sprint for 20 seconds" },
            /* 1 */ new Punishment { Name = "BUTTERFINGERS", Message = "{0} dropped everything they were holding" },
            /* 2 */ new Punishment { Name = "HANGOVER",      Message = "{0} is seeing double" },
        };

        private static readonly string[] SymbolNames = { "BELL", "COIN", "BOTTLE", "BOLT", "SKULL" };

        // Which payout a set of three symbols gives
        internal static int PayoutFor(Symbol a, Symbol b, Symbol c)
        {
            if (a == b && b == c)
            {
                switch (a)
                {
                    case Symbol.Bell: return 0;
                    case Symbol.Coin: return 1;
                    case Symbol.Bottle: return 2;
                    case Symbol.Bolt: return 3;
                    default: return 4; // skulls
                }
            }

            int skulls = (a == Symbol.Skull ? 1 : 0) + (b == Symbol.Skull ? 1 : 0) + (c == Symbol.Skull ? 1 : 0);
            if (skulls == 2) return 6;
            if (a == b || b == c || a == c) return 5;
            return 7;
        }

        private InteractTrigger trigger;
        private bool busy;          // host only: a spin is in progress
        private int spinsLeft;

        private void Awake()
        {
            trigger = GetComponentInChildren<InteractTrigger>();
            display = FloatingDisplay.Create(transform, 2.6f); // just above the 2m-tall machine
        }

        private FloatingDisplay display;
        private bool busyLocal;   // a spin is playing on this computer

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (trigger != null)
            {
                Placeholders.FillEmptyEvents(trigger);
                Placeholders.BorrowHoverIcon(trigger);
                // Hooked up here (not on the prefab) because Unity doesn't copy code-added listeners
                trigger.onInteract.AddListener(OnInteract);
            }

            spinsLeft = LoungeConfig.SpinLimit.Value; // 0 = unlimited
            SetPrompt(true, spinsLeft);
        }

        // Runs on the computer of the player who pressed E
        private void OnInteract(PlayerControllerB player)
        {
            if (!PlayerEffects.IsLocal(player)) return;

            GrabbableObject held = player.currentlyHeldObjectServer;
            if (held == null || held.itemProperties == null || !held.itemProperties.isScrap)
            {
                // Only on this player's screen, on the machine itself (no HUD pop-up)
                if (!busyLocal) display?.Show("Put some scrap on the line first", 2.5f);
                return;
            }

            SpinServerRpc(held.NetworkObject, player.NetworkObject);
        }

        // Runs on the HOST
        [ServerRpc(RequireOwnership = false)]
        private void SpinServerRpc(NetworkObjectReference scrapRef, NetworkObjectReference playerRef)
        {
            if (busy) return;
            bool limited = LoungeConfig.SpinLimit.Value > 0;
            if (limited && spinsLeft <= 0) return;
            if (!scrapRef.TryGet(out NetworkObject scrapObj)) return;
            var scrap = scrapObj.GetComponent<GrabbableObject>();
            if (scrap == null) return;

            busy = true;
            if (limited) spinsLeft--;

            Symbol a = SpinReel(), b = SpinReel(), c = SpinReel();
            int payout = PayoutFor(a, b, c);
            int newValue = NewScrapValue(scrap.scrapValue, Payouts[payout].Multiplier);
            int punishment = Payouts[payout].Punish ? Random.Range(0, Punishments.Length) : -1;
            Plugin.Log.LogInfo($"Spun {a} {b} {c} -> {Payouts[payout].Name}: {scrap.scrapValue} -> {newValue}");

            SpinResultClientRpc(scrapRef, playerRef, (int)a, (int)b, (int)c, payout, scrap.scrapValue, newValue, spinsLeft, punishment);
        }

        // Multiply, but never below 1 and never above the cap in the config.
        // Done in double so very big values can't overflow before the cap kicks in.
        private static int NewScrapValue(int current, float multiplier)
        {
            int cap = Mathf.Max(1, LoungeConfig.MaxScrapValue.Value);
            double raw = (double)current * multiplier;
            if (multiplier >= 1f && current >= cap) return current; // already past the cap: a win never lowers it
            if (raw > cap) return cap;
            if (raw < 1) return 1;
            return (int)System.Math.Round(raw);
        }

        // Each reel picks a symbol using the weights in the config
        private static Symbol SpinReel()
        {
            int[] w =
            {
                Mathf.Max(0, LoungeConfig.ReelBell.Value),
                Mathf.Max(0, LoungeConfig.ReelCoin.Value),
                Mathf.Max(0, LoungeConfig.ReelBottle.Value),
                Mathf.Max(0, LoungeConfig.ReelBolt.Value),
                Mathf.Max(0, LoungeConfig.ReelSkull.Value),
            };
            int total = 0;
            foreach (int x in w) total += x;
            if (total <= 0) return Symbol.Coin;

            int pick = Random.Range(0, total);
            for (int i = 0; i < w.Length; i++)
            {
                pick -= w[i];
                if (pick < 0) return (Symbol)i;
            }
            return Symbol.Coin;
        }

        // Runs on EVERY computer, host included
        [ClientRpc]
        private void SpinResultClientRpc(NetworkObjectReference scrapRef, NetworkObjectReference playerRef,
            int a, int b, int c, int payout, int oldValue, int newValue, int spins, int punishment)
        {
            spinsLeft = spins;
            scrapRef.TryGet(out NetworkObject scrapObj);
            playerRef.TryGet(out NetworkObject playerObj);
            var scrap = scrapObj != null ? scrapObj.GetComponent<GrabbableObject>() : null;
            var spinner = playerObj != null ? playerObj.GetComponent<PlayerControllerB>() : null;

            StartCoroutine(PlaySpin(scrap, spinner, a, b, c, payout, oldValue, newValue, punishment));
        }

        private IEnumerator PlaySpin(GrabbableObject scrap, PlayerControllerB spinner, int a, int b, int c, int payoutIndex, int oldValue, int newValue, int punishment)
        {
            Payout payout = Payouts[payoutIndex];
            string who = spinner != null ? spinner.playerUsername : "Someone";
            float step = Mathf.Max(0.3f, LoungeConfig.SpinSeconds.Value / 3f);

            busyLocal = true;
            SetPrompt(false, spinsLeft);

            Vector3 here = transform.position + Vector3.up;

            // Reveal the reels one at a time on the machine's own display (not everyone's HUD)
            string head = $"{who}  bets {oldValue}";
            SoundBank.Play("lever", here);
            display?.Show($"{head}\n[ ? ]  [ ? ]  [ ? ]", 0f);
            yield return new WaitForSeconds(step);
            SoundBank.Play("reel_stop", here);
            display?.Show($"{head}\n[ {SymbolNames[a]} ]  [ ? ]  [ ? ]", 0f);
            yield return new WaitForSeconds(step);
            SoundBank.Play("reel_stop", here);
            display?.Show($"{head}\n[ {SymbolNames[a]} ]  [ {SymbolNames[b]} ]  [ ? ]", 0f);
            yield return new WaitForSeconds(step);
            SoundBank.Play("reel_stop", here);

            // Result sound: big win, win, or lose
            if (payoutIndex == 0) SoundBank.Play("big_win", here);
            else if (payout.Multiplier > 1f) SoundBank.Play("win", here);
            else SoundBank.Play("lose", here);

            // Scrap value only changes on the computer that runs this, so every computer runs it
            if (scrap != null) scrap.SetScrapValue(newValue);

            string valueColor = newValue > oldValue ? "#66ff66" : (newValue < oldValue ? "#ff5555" : "#ffffff");
            string result = $"<b>{payout.Name}</b>\n[ {SymbolNames[a]} ]  [ {SymbolNames[b]} ]  [ {SymbolNames[c]} ]\n{oldValue}  ->  <color={valueColor}>{newValue}</color>";
            display?.Show(result, 6f);

            // Crew effects: each computer decides if it applies to ITS OWN player
            var me = PlayerEffects.LocalPlayer;
            bool hitsMe = payout.Target == Target.Everyone || (payout.Target == Target.Spinner && me == spinner);

            if (hitsMe)
            {
                switch (payout.Effect)
                {
                    case Effect.Drunk: StartCoroutine(PlayerEffects.GetDrunk(me, 1.2f, 6f)); break;
                    case Effect.Heal: PlayerEffects.HealFull(me); break;
                    case Effect.Hurt: PlayerEffects.HurtNonLethal(me, 15); break;
                }
            }

            // Punishment: everyone sees the message, only the spinner's computer applies it
            if (punishment >= 0 && punishment < Punishments.Length)
            {
                yield return new WaitForSeconds(1.5f);
                Punishment p = Punishments[punishment];
                SoundBank.Play("punish", here);
                display?.Show(result + $"\n<color=#ff5555>{p.Name}</color>", 6f);

                if (spinner != null && me == spinner)
                {
                    switch (punishment)
                    {
                        case 0: StartCoroutine(PlayerEffects.NoSprint(me, 20f)); break;
                        case 1: PlayerEffects.DropEverything(me); break;
                        case 2: StartCoroutine(PlayerEffects.GetDrunk(me, 3f, 8f)); break;
                    }
                }
            }

            busyLocal = false;
            SetPrompt(true, spinsLeft);
            if (IsServer) busy = false;
        }

        // Keep the hover text showing the value of the scrap YOU are holding
        private void Update()
        {
            if (trigger == null || !trigger.interactable) return;
            var me = PlayerEffects.LocalPlayer;
            if (me == null) return;
            trigger.hoverTip = PromptText(me, spinsLeft);
        }

        private static string PromptText(PlayerControllerB me, int spins)
        {
            bool limited = LoungeConfig.SpinLimit.Value > 0;
            string line = limited ? $"Pull the lever : [E]  ({spins} spins left)" : "Pull the lever : [E]";
            GrabbableObject held = me != null ? me.currentlyHeldObjectServer : null;
            if (held != null && held.itemProperties != null && held.itemProperties.isScrap)
                line += $"\nBetting: {held.scrapValue}";
            else
                line += "\nHold scrap to bet it";
            return line;
        }

        // spins: how many are left, or 0 when the machine is unlimited
        private void SetPrompt(bool ready, int spins)
        {
            if (trigger == null) return;
            bool limited = LoungeConfig.SpinLimit.Value > 0;
            if (limited && spins <= 0)
            {
                trigger.interactable = false;
                trigger.disabledHoverTip = "Out of order. Try again next visit";
            }
            else if (!ready)
            {
                trigger.interactable = false;
                trigger.disabledHoverTip = "Spinning...";
            }
            else
            {
                trigger.interactable = true;
                trigger.hoverTip = PromptText(PlayerEffects.LocalPlayer, spins);
            }
        }
    }
}
