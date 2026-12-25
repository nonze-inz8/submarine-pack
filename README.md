> **⚠️ AI Disclaimer:** Generative AI was used to assist with creating the 3D models, textures, sounds, and C# codebase for this mod.

# 🌊 Submarine Pack (v2.0.0)

**Author:** NONZE · **Framework:** BepInEx 5.4.x (x64) · **Game:** Nuclear Option

**Submarine Pack** brings full underwater naval warfare to **Nuclear Option** — **5 playable nuclear-powered submarines**, **42 submarine weapons** (including 16 new Fleet Expansion v2 missiles and torpedoes), cold-launched strategic MIRV missiles, the autonomous **2M39 Poseidon** nuclear torpedo, anti-submarine warfare (ASW) ordnance for aircraft and surface ships, passive sonobuoys, realistic stealth/sonar balance, hull breach & flooding damage, countermeasures, and configurable faction AI submarines.

---

## 🆕 What's New in v2.0.0

### New Fleet Expansion v2 Arsenal (+16 Weapons)
- **Russian / PALA (Borei, Akula, Belgorod):**
  - VLS: **R-30M Bulava-U**, **R-39UTTH Bark**, **M-Compact MRBM** (conventional), **3M22M Zircon-M** (hypersonic), **9M730 Burevestnik** (nuclear cruise)
  - Torpedo Tubes: **65-76 Kit (650 mm)**, **UGST Fizik-3**, **VA-111 Shkval-2**, **3M54K Kalibr-PL** (tube-launched sprint cruise missile), **RPK-7 Zapad** (ASW rocket torpedo)
- **Western / BDF (Ohio Mk II, Columbia):**
  - VLS: **UGM-133 Trident III**, **M-Compact MRBM** (conventional), **BGM-109 Block V MST**, **AGM-158C LRASM-SL**
  - Torpedo Tubes: **Mk 48 Mod 8 ADCAP**, **UUM-125 Sea Lance** (ASW rocket torpedo), **Mk 60 Captor-SL**
- Full wing/fin/plane deployment animations from `Fleet_Expansion_v2.blend` (folding wings on `Tomahawk V`, `Burevestnik`, `LRASM-SL`, folding fins on `Calibr-PL`, `Sea Lance`, `Zapad`, sliding planes on `Shkval-2`).

### New BepInEx AI Submarine Config
Edit `BepInEx\config\ddsd.leviathan.cfg` under **`[AISubmarines]`**:
- `Enabled = true` — toggle AI submarine spawning on or off.
- `PerFaction = 2` (`0–6`) — number of AI submarines spawned per faction per match.
- `Loadout = Standard` — non-nuclear preset: `Standard`, `CruiseHeavy`, `AntiShip`, `TorpedoOnly`, `BallisticConventional`, `Random`.

### Gameplay & Bug Fixes
- **HAAWC Mk 54 Glide Torpedo:** fixed sideways orientation (wing saddle now sits on top) and animated folding wings (`Wing_L` / `Wing_R`) during glide descent.
- **Direct Hits on Radar Targets:** disabled stock proxy-fuse and seeker overrides on `FleetRound` missiles and tightened the impact fuse so surface missiles no longer explode mid-air before hitting radar-emitting targets.
- **Air-Dropped Torpedoes & Rocket-Torpedoes:** blocked premature water-surface detonation on `AswRound` and `FleetRound` (`RocketTorpedo`), raised ship `VL-ASROC` launch clearance to `+16 m` with minimum climb before booster jettison, and fixed submarine `91RE1` / `Sea Lance` / `Zapad` splashdown detection.
- **Depth Bombs (`PLAB-250`, `B57 NDB`):** sink cleanly through the water and detonate immediately within `8.5 m` / `10 m` of a submarine hull, or upon hitting the seabed.
- **Passive Sonobuoy (`AN/SSQ-53F`):** floats for **4 minutes**, detects submarines passively within **5–15 km** depending on noise/speed, and gives **zero sonar warning** to the submarine player.
- **Rebalanced Economy:** realistic, differentiated prices across all 42 submarine weapons and 7 ASW munitions.

---

## 🚢 Playable Submarines

Select any submarine from a coastal airbase hangar — the camera automatically previews it out on the water where it will launch.

| Submarine | Role | Length / Beam | Surface / Sub Speed | VLS Cells | Torpedo Tubes |
|---|---|---:|---:|---:|---:|
| **Project 955 Borei** | Multi-role missile sub (SSBN) | 170.0 m / 13.5 m | 15 / 29 kts | 16 (2 banks) | 8 (2 banks) |
| **Project 941 Akula** | Heavy strategic sub (SSBN) | 172.8 m / 23.3 m | 14 / 26 kts | 20 (2 banks) | 6 (2 banks) |
| **SSBN-726 Ohio Mk II** | Heavy missile sub (SSBN) | 170.7 m / 12.8 m | 15 / 25 kts | 24 (3 banks) | 4 (2 banks) |
| **SSBN-826 Columbia** | Next-gen stealth sub (SSBN) | 170.7 m / 13.1 m | 16 / 25 kts | 16 (2 banks) | 4 (2 banks) |
| **Project 09852 Belgorod** | Special-purpose torpedo carrier | 184.0 m / 18.2 m | 13 / 31 kts | — | 6 (2 banks) |

---

## 🎮 Controls

| Action | Key / Input |
|---|---|
| Surface / Dive | **G** (Gear) |
| Rise / Go Deeper (submerged) | **Q** / **E** (also **-** / **=**) |
| Steer Left / Right | **A** / **D** (or Yaw / Roll axis) |
| Throttle | Standard game throttle |
| Switch Countermeasure (ADC / ATT) | Next Countermeasure key |
| Deploy Countermeasure | **Hold Flare** (~1.25 s) |
| Poseidon Camera & Route View | **Y** (enter/exit) · **U** (cycle torpedo) |
| Tactical Map | Standard map key |

---

## 🤫 Stealth, Sonar & Noise Balance

- **Radar:** deep submerged submarines (below 12 m) are invisible to normal radars; at periscope depth (2–12 m) they leave a weak contact; on the surface they show full radar signature.
- **Ship Hull Sonar & Noise:** silent crawl (`0–30%`) ~1.0 km, cruise (`30–70%`) ~1.0–2.5 km, cavitation (`70–100%`) ~2.5–5.0 km, torpedo launch ~6.5 km, missile/SLBM launch ~16 km.
- **Passive Sonobuoys (`AN/SSQ-53F`):** detect quiet subs at ~5 km and loud/fast subs up to **15 km** with no warning to the submarine player.

---

## 📥 Installation

1. Install [BepInEx 5.4.x (x64)](https://github.com/BepInEx/BepInEx/releases) into your Nuclear Option folder.
2. Remove any older `Submarine_pack_v*.dll` from `...\Nuclear Option\BepInEx\plugins\`.
3. Download `Submarine_pack_v2.0.0.dll` from the [Releases](https://github.com/nonze-inz8/submarine-pack/releases/tag/v2.0.0) page.
4. Place `Submarine_pack_v2.0.0.dll` into `...\Nuclear Option\BepInEx\plugins\`.
5. Launch the game.

---

**Created by NONZE** · 💬 **Feedback, bug reports, and suggestions are welcome!**
