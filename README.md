> **⚠️ AI Disclaimer:** Generative AI was used to assist with creating the 3D models, textures, sounds, and C# codebase for this mod.

# 🌊 Submarine Pack (v1.0.0)

**Author:** NONZE · **Framework:** BepInEx 5.4.x (x64) · **Game:** Nuclear Option

**Submarine Pack** brings full underwater naval warfare to **Nuclear Option** — **5 playable nuclear-powered submarines**, torpedoes, cruise missiles, supersonic anti-ship missiles, cold-launched strategic MIRV missiles, the autonomous **2M39 Poseidon** nuclear torpedo, anti-submarine warfare (ASW) ordnance for aircraft and surface ships, realistic stealth/sonar balance, hull breach & flooding damage, countermeasures, and faction-controlled AI submarines.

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

## 🚀 Weapons & Countermeasures

### Torpedoes (fired underwater)
- **UGST Fizik-2**, **Mk 48 ADCAP**, **53-65K**, **Spearfish**, **DM2A4 Seehecht**, **Mk 54 Mako** — wire/homing torpedoes with smart shoreline and bridge avoidance.
- **VA-111 Shkval** — high-speed supercavitating rocket torpedo.
- **91RE1** — rocket-boosted anti-submarine torpedo.
- **2M39 Poseidon** *(Belgorod)* — autonomous long-range nuclear torpedo with its own camera view, speed/depth control, hold mode, and automatic deep-water route planning around islands.

### Cruise, Anti-Ship & Hypersonic Missiles (surface launch)
- **3M14 Kalibr**, **3M54 Kalibr-NK**, **BGM-109 Tomahawk**, **UGM-84 Harpoon**
- **P-800 Oniks** (supersonic anti-ship) & **3M22 Zircon** (hypersonic)

### Strategic MIRV Ballistic Missiles (underwater cold launch up to 55 m or surface)
- **R-30 Bulava**, **R-29RMU2 Sineva**, **R-39 Sturgeon**, **Trident II D5 / D5LE**, **M51.3**
- **Orion N** (nuclear) & **Ladoga C** (conventional) — split into multiple independent warheads in mid-flight. Nuclear variants unlock with nuclear escalation.

### Anti-Submarine Warfare (ASW) for Aircraft & Ships
- **Aircraft ordnance:** **PLAB-250** depth bombs (x1 / x2 / x4), **B57** nuclear depth bomb, **Mk 54 Mako** air-dropped torpedo, **APR-3M Orlan** rocket torpedo, **HAAWC Mk 54** glide torpedo, and **AN/SSQ-53F** sonobuoys.
- **Surface ships:** upgraded with **RUM-139 VL-ASROC** rocket-launched torpedoes, smarter torpedo gun defense, and water-penetrating cannon rounds.

### Submarine Defenses & Damage
- **Acoustic Decoys (ADC)** — distract incoming torpedoes away from the hull.
- **Anti-Torpedo Torpedoes (ATT)** — intercept incoming torpedoes head-on.
- **Hull Breaches & Flooding** — nearby depth charges and hits leave cracks, rising bubble streams, progressive flooding, list/trim, and speed loss.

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

Submarines are quiet, not invincible:
- **Radar:** deep submerged submarines (below 12 m) are invisible to normal radars; at periscope depth (2–12 m) they leave a weak contact; on the surface they show full radar signature.
- **Ship Hull Sonar & Noise:**
  - Silent crawl (`0–30%` throttle) — detectable within **~1.0 km**
  - Cruise (`30–70%` throttle) — **~1.0–2.5 km**
  - Full speed / cavitation (`70–100%` throttle) — **~2.5–5.0 km**
  - Hull breaches & flooding add **+1.5–2.5 km**
  - Torpedo launch — heard at **~6.5 km** for 22 s
  - Missile / SLBM launch — heard at **~16 km** for 40 s + brief firing-point reveal
- **Sonobuoys (`AN/SSQ-53F`):** detect quiet subs at ~3.5 km and noisy/firing subs up to ~8 km.
- Your submarine HUD displays live **NOISE %**, current sonar detection range, and a **STEALTH / SONAR DETECTED / SURFACED** badge.

---

## 🤖 AI Submarines

- Each match spawns **2 AI submarines per faction once** (no respawns), equipped with conventional cruise missiles, anti-ship missiles, and torpedoes.
- Faction AI subs spawn at different coastal bases separated from enemy submarines, navigate along the map's sea lanes, patrol underwater, ambush ships within torpedo range (~9.5 km), surface to launch tactical missile salvos (~8–28 km), dive immediately afterward, ignore neutral objects, and evade incoming torpedoes with decoys and anti-torpedo rounds.

---

## 📄 Full Documentation

A complete **English PDF manual** covering controls, submarine specifications, full weapons catalog, stealth/sonar mechanics, and AI behavior is included in [`docs/Submarine_pack_v1.0.0_Documentation.pdf`](docs/Submarine_pack_v1.0.0_Documentation.pdf).

---

## 📥 Installation

1. Install [BepInEx 5.4.x (x64)](https://github.com/BepInEx/BepInEx/releases) into your Nuclear Option folder.
2. Download `Submarine_pack_v1.0.0.dll` from the [Releases](https://github.com/nonze-inz8/submarine-pack/releases/tag/v1.0.0) page.
3. Place `Submarine_pack_v1.0.0.dll` into `...\Nuclear Option\BepInEx\plugins\`.
4. Launch the game.

---

**Created by NONZE** · 💬 **Feedback, bug reports, and suggestions are welcome!**
