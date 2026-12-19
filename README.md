# Shadow of the Watchers

> An ancient-apocalyptic, browser-based real-time strategy game. Command one of three asymmetric factions across a mythic, pre-flood wasteland — build an economy, raise an army, and shatter your enemy before they shatter you.

[![Deploy](https://github.com/atxgreene/Ugh-Guys-/actions/workflows/deploy.yml/badge.svg)](https://github.com/atxgreene/Ugh-Guys-/actions/workflows/deploy.yml)
![Three.js](https://img.shields.io/badge/Three.js-r165-000000?logo=three.js&logoColor=white)
![Vite](https://img.shields.io/badge/Vite-5-646CFF?logo=vite&logoColor=white)
![License: CC0-1.0](https://img.shields.io/badge/License-CC0%201.0-lightgrey.svg)
![Assets](https://img.shields.io/badge/assets-100%25%20procedural-orange)

**[▶ Play it in your browser](https://atxgreene.github.io/Ugh-Guys-/)**

---

## Overview

Shadow of the Watchers is a complete, StarCraft-style RTS built from scratch with **Three.js** and **Vite** — set in a mythic, pre-flood world of fallen Watchers, giant clans, and bronze-age city-states. There is no game engine, no external art, no audio files, and no copyrighted IP — only the genre's bones: a worker economy, fog of war, tech trees, asymmetric factions, and an AI that comes for your base. Every model, every sound, and the entire map are generated procedurally in code.

## The Three Factions

Each faction is genuinely asymmetric — different units, buildings, upgrade trees, costs, and a distinct path to victory.

| Faction | Identity | Plays toward |
| --- | --- | --- |
| **The Covenant Cities** | Priest-king city-states | Balanced economy, defense, and counters |
| **The Watcher Remnant** | Disciples of the fallen Watchers | Elite units and forbidden tech |
| **The Nephilim Clans** | Giant-blooded raiders | Brutal melee and base-breaking |

## Faction rites

Press **G** or select your main hall. Every rite grants 60 grain, 35 favor and 35% faster gathering for 10 seconds. Rites recharge in 50 seconds.

| Faction | Rite | Additional effect |
| --- | --- | --- |
| Covenant | Stone Oath | Restores up to 80 HP to each completed building |
| Watchers | Read the Stars | Grants 15 Forbidden Knowledge |
| Nephilim | War Drums | Trains units 50% faster for 10 seconds. Research speed stays unchanged. |

## The Chronicle of the Fields

The campaign has seven acts. A completed Act V unlocks **Salt on the Tablets**. Defend the Watcher Archive and finish Elder Script within seven minutes. Each wave you defeat returns a tablet worth 15 knowledge.

In **The Last Dry Hill**, the Nephilim have 150 seconds to prepare for the Titan. Its death starts a 45-second countdown to Leviathan. Keep the Clan Hearth standing through both fights.

Replays record the campaign mission ID. Use the same game build for recording and playback because AI and simulation changes can affect older recordings.

Each act opens with a nine-second camera sequence and chapter text. Select **Begin mission** or press a key to skip it. Mission timers, orders, and the economy wait until the opening ends. Reduced-motion preferences keep the camera stationary.

## Legendary hero paths

Heroes earn experience from their kills and allied kills within 22 world units. Summoned victims grant no experience. At level 3, select a hero and choose one permanent path. Level 5 unlocks that path's mastery automatically.

| Hero | Paths | Level 5 mastery |
| --- | --- | --- |
| Nimrod | Warden (+3 armor) / Judge (+18% damage) | Warden reduces Judgment's cooldown by 25%; Judge adds 2 to its radius |
| The Fallen | Oracle (25% shorter Void Rend cooldown) / Harbinger (+18% damage) | Oracle adds 1 second of stun; Harbinger adds 2 to its radius |
| Og | Ancient (+3 armor) / Destroyer (+18% damage) | Ancient heals Og for up to 120 HP when casting; Destroyer adds 2 to the ability radius |

Rank, experience, and path choices survive save/load. Progress belongs to that hero's life in the current match. A newly trained hero starts at level 1.

## Features

- **Asymmetric 3-faction design** — unique rosters, buildings, and balance per faction
- **Full economy & production** — resource gathering, build queues, tech upgrades, supply
- **A* pathfinding** with line-of-sight smoothing and soft, physics-based unit separation
- **Fog of war** — persistent discovery with real-time visibility and minimap integration
- **Procedural terrain** — deterministic noise, flattened base sites, a central ridge with passes, and mountainous borders
- **Reactive AI opponent** — manages workers, follows build orders, scouts, defends, and escalates attacks
- **Procedural low-poly models** with emissive accents for faction identity
- **Distinct faction architecture** — terraced Covenant sanctuaries, split Watcher spires with suspended stars, and Nephilim rib-cage hearths, batched by material to limit draw calls
- **Faction gallery** — menu portraits rendered from the actual buildings and heroes
- **Synth audio** — UI and combat sounds generated live via the WebAudio API (zero audio files)
- **Neutral guard posts** — leashed units that defend resource nodes, then return home

## Controls

| Input | Action |
| --- | --- |
| **Left-click** | Select a unit or building |
| **Left-click + drag** | Box-select your units (prefers soldiers over workers) |
| **Right-click** | Move / gather / attack / set rally / resume construction |
| **WASD**, **arrow keys**, or **screen edge** | Pan the camera |
| **Z / C** or **middle-drag** | Rotate the camera |
| **Mouse wheel** | Zoom |
| **G** | Invoke your faction rite |
| **Q** | Cast all ready abilities in the selection |
| **Click or tap an ability** | Cast just that skill with every ready unit. The button shows how many are ready or the next cooldown. |
| **F** | Attack-move |
| **X** | Stop |
| **B** | Build menu (workers) · **Esc** cancels |
| **H** | Center on your base |
| **Ctrl + number** | Assign a control group · **number** recalls it |

Right-click the minimap to order moves; left-click/drag it to pan the camera.

## Run locally

The new [Unity native prototype](native/README.md) lives in `native/unity`. Its C# gameplay core is tested separately; Unity import and a Windows player build still need verification with an activated Editor. The commands below run the browser game.

```bash
git clone https://github.com/atxgreene/Ugh-Guys-.git
cd Ugh-Guys-
npm install
npm run dev      # Vite prints a local URL to open
```

Build a production bundle:

```bash
npm run build    # outputs static files to dist/
npm run preview  # serve the built bundle locally
```

The build output in `dist/` is plain static files, so it also deploys to Vercel, Netlify, or any static host.

## Project structure

| Path | Responsibility |
| --- | --- |
| `src/main.js` | Main menu, faction selection, game lifecycle |
| `src/game.js` | Core engine — entities, combat, economy, production, win/loss |
| `src/data.js` | Faction definitions: units, buildings, upgrade trees |
| `src/models.js` | Procedural low-poly meshes |
| `src/portraits.js` | Cached faction portraits rendered from game models |
| `src/heroes.js` | Hero experience thresholds, paths, and mastery effects |
| `src/chapters.js` | Campaign opening text and presentation duration |
| `src/terrain.js` | Procedural map generation |
| `src/pathfinding.js` | A* pathfinding + line-of-sight smoothing |
| `src/controls.js` | Camera rig, selection, orders, placement |
| `src/ai.js` | Enemy AI — economy, army, scouting, attack waves |
| `src/ui.js` | HUD, minimap, selection panels, command buttons |
| `src/audio.js` | WebAudio synth |

## Deployment

Every push to `main` triggers the [GitHub Actions workflow](.github/workflows/deploy.yml), which builds the Vite bundle and publishes it to GitHub Pages at **https://atxgreene.github.io/Ugh-Guys-/**.

## License

Released under the [CC0-1.0](LICENSE) license — public domain. Do anything you like with it.
