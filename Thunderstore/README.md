# Last Call Lounge

**The Company finally opened a break room. It has a bar. It has a slot machine. Neither is good for you.**

Last Call Lounge adds an after-hours lounge to The Company: a row of **Quota Slots** machines and a **bar** where the crew can drink between sells. Spin your scrap for a better payout, buy the whole crew a round, or get written up for a bad shift.

> **Early version.** The slot machines and the bar have their real models now. A bartender is on the way.

---

## Features

- **Quota Slots**: a 3-reel slot machine that bets the scrap in your hand
- **One machine per player** (or a fixed number, your choice)
- **Unlimited spins** by default
- **Crew-wide results**: some spins hit everyone, not just the spinner
- **Punishments** for really bad spins. None of them can kill you.
- **A bar** with drinks that get you properly drunk (screen sway, wobbly walking)
- **Value cap** so scrap never climbs into game-breaking numbers
- **Shows your bet**: the machine shows what your scrap is worth, and every result shows the before and after
- **Sound effects** for the lever, reels, wins, losses and the bar
- **Fully multiplayer**: every result shows up for every player, and effects land on the right person

---

## Quota Slots

Hold a piece of scrap, look at a machine and press **E**. The reels stop one at a time, and the combo decides what happens to your scrap.

| Reels | Result | What happens |
|---|---|---|
| 🔔🔔🔔 | **Company Bonus** | Scrap **x5** |
| 🪙🪙🪙 | **Cash Out** | Scrap **x3** |
| 🍾🍾🍾 | **Round's On Me** | Scrap **x1.5**, and **the whole crew gets drunk** |
| 🔩🔩🔩 | **Patched Up** | Scrap **x1.5**, and **the whole crew heals to full** |
| 💀💀💀 | **Bad Shift** | Scrap **x0.25**, the crew takes a little damage, **and the spinner gets punished** |
| Any pair | **Pair** | Scrap **x1.5** |
| 💀💀 | **Two Skulls** | Lose half |
| Nothing | **No Dice** | The house takes a 20% cut |

Scrap never drops to 0, and a spin can never push a piece of scrap past the value cap (1,500 by default).

### Punishments

Hit three skulls and the spinner gets one of these:

- **Written Up**: no sprinting for 20 seconds
- **Butterfingers**: you drop whatever you're holding
- **Hangover**: very drunk for a few seconds

---

## The Bar

Walk up to the bar and press **E** to order. You get one of:

- **A cheap beer**: a little tipsy
- **A whiskey**: properly drunk
- **A mystery shot**: could get you wasted, could heal you, could hurt a bit. Nobody knows what's in it.

Each player has a short cooldown between drinks.

---

## Configuration

Settings are in `BepInEx/config/SolderFumes.LastCallLounge.cfg` after you launch the game once.

**The host's settings are the ones that count** for spins, odds and machine count.

| Section | Setting | Default | What it does |
|---|---|---|---|
| Slots | `OneMachinePerPlayer` | `true` | One machine for each player in the lobby |
| Slots | `SlotsCount` | `1` | Number of machines if the setting above is off |
| Slots | `SpinLimit` | `0` | Spins per machine per visit. `0` = unlimited |
| Slots | `SpinSeconds` | `3` | How long the reels take to reveal |
| Slots | `MaxScrapValue` | `1500` | Highest value a spin can give a piece of scrap |
| Slots | `SlotsSpacing` | `1.6` | Gap between machines in meters |
| Reels | `Bell` / `Coin` / `Bottle` / `Bolt` / `Skull` | `1 / 3 / 3 / 3 / 2` | How often each symbol shows up. Bigger = more common |
| Bar | `DrinkCooldownSeconds` | `5` | Wait between drinks, per player |
| Placement | `SlotsPosition` / `BarPosition` | near the counter | Where things spawn at The Company |
| Placement | `SlotsRotation` / `BarRotation` | `90` | Which way they face |
| Sound | `Volume` | `0.8` | Lounge sound volume (your game only) |
| Keys | `ShowPositionKey` | `F8` | Shows your position on screen, for moving things around. `None` turns it off |

### Moving the slots or bar

Stand where you want something to go and press **F8**. Your position shows on screen and in the log. Copy those numbers into `SlotsPosition` or `BarPosition`.

---

## Installation

Use a mod manager (Thunderstore Mod Manager or r2modman), or install by hand:

1. Install [BepInExPack](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/) and [LethalLib](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/).
2. Put the `LastCallLounge` folder (with `LastCallLounge.dll` and the `sounds` folder) in `BepInEx/plugins/`.

**Every player in the lobby needs the mod, on the same version.**

---

## Compatibility

- **Don't run it with another Company gambling or slot machine mod.** They'll spawn on top of each other.
- Mods that rebuild The Company's map may put the machines in odd places. Use F8 and the Placement settings to move them.
- Drinks use the game's own drunk effect (the same one as the TZP-Inhalant), so mods that change the TZP may change how drinks feel.

---

## Credits

- Mod by **SolderFumes**
- Code written with help from Claude (Anthropic)
- Sound effects made with ElevenLabs

Found a bug or have an idea? Let me know on the mod's page.

## AI disclosure
This mod was made with help from an AI assistant (Claude, by Anthropic).
AI was used for code, the icon (Claude), and the sound effects (ElevenLabs). Design, testing,
and tuning were done by me.
