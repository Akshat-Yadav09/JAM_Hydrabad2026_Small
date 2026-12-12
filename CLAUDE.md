# CLAUDE.md

Guidance for working in this repository. This is the **base** of a game we are going to improve.

## The game

Carnival is a 3D arcade driving/destruction game. The player smashes props to fill a debris meter, grows
through 5 car levels, keeps fuel topped up with pickups and avoids police cars. Running out of fuel is game
over; filling the level 5 meter loads the ending. A LAN score-attack multiplayer mode sits on top.

Controls are in [README.md](README.md). Not listed there: **M** opens the Wi-Fi lobby, and **L** forces a
level-up (Editor only).

## Project facts

- Unity **2022.3.42f1** with URP 14. Other Editors (6000.x) are installed on this machine; do not open the
  project with them, as that upgrades it.
- Legacy Input Manager (`Input.GetKey` / `GetAxis`, custom axes `Accelerate` and `Reverse`). Player settings
  say "Both" input handlers, but the Input System package is not installed.
- Company `CarnivalStudio`, product `Carnival`. Targets named in code: Windows, macOS, WebGL.
- Git, local only (no remote, no LFS). `.gitignore` leaves out generated folders and IDE files;
  `.gitattributes` turns off line-ending conversion.
- No asmdef or tests for game code. The only tests belong to OpenFracture.

## Scenes and flow

| Build index | Scene | Contents |
|---|---|---|
| 0 | `Assets/Carnival_TitleScreen.unity` | Menu, `CarnivalStartup` |
| 1 | `Assets/Carnival_Gameplay.unity` | Everything playable |
| 2 | `Assets/Carnival_End.unity` | Ending cutscene, returns to 0 |

Code loads scenes **by number** and checks `buildIndex == 1` in several places. Do not reorder the build list.
(Build settings also list two disabled scenes that no longer exist.)

Gameplay scene: `GameManager`, `UltimatePlayerController`, `UI`, `ControlsInfo`,
`PostProcessingGlobalVolume`, the `MAIN LEVEL 1` tile as the start area, plus `EnvironmentManager` and a
bounds controller.

## Architecture

All paths are under `Assets/`.

**Core loop**
- `Scripts/CarnivalGameManager.cs`: singleton holding level (1-5), fuel, debris meter and HUD values.
- `Scripts/CarnivalVehicleSelector.cs`: holds 5 vehicle objects; on level-up swaps the active one, carries
  over velocity, retargets input/camera/police and sets the police count.
- `Scripts/CarnivalVehicleController.cs`: raycast-suspension physics, shared by player and police.
  Tuning is per prefab (`Prefabs/Carnival_0..4.prefab`, `Prefabs/PoliceCars/PoliceLogic.prefab`).
- `Scripts/CarnivalPlayerInput.cs`, `CarnivalCameraController.cs` (settings in `Data/CameraSettings/`).

**Destruction** (`Scripts/DestroyMechanic/`)
- `CarnivalDestroyableSystem`: trigger-based. Has a required level (1-5), a type (Building, Prop,
  TrafficCar, CopCar), intact renderers and a list of pre-fractured `CarnivalDebris`. One level short gives
  partial destruction (after two, the object can be finished off); two or more short just blocks the car.
  Two or more levels above the requirement, the object simply vanishes and still scores, with no fragments.
- `CarnivalDebris`: fragment physics, then attaches to the car. `CarnivalDebrisAttraction` shrinks and
  absorbs it. Meter gain is 0.25 per fragment.
- Required levels: 1 small street props; 2 fences, roadblocks, civilian cars, convenience store; 3 trees,
  billboards, store front; 4 skyscraper (`Shyscraper.prefab`); 5 `Skyscraper_02`.

**World**
- `Scripts/EnvironmentGeneration/CarnivalEnvironmentManager.cs`: endless grid of 220-unit tiles. Prepools
  `MAIN LEVEL 1.prefab` (capped at 25 in code), then falls back to `Modules/MODULE_01.prefab`.
- `CarnivalCivilianSpawner` (spline-following traffic), `CarnivalPatrolSpawner` / `PatrolLogic` /
  `PatrolDamage` (police).

**UI and audio**
- uGUI HUD/pause/game-over in `Prefabs/UI.prefab` (`CarnivalStatusUI`, `CarnivalPauseController`,
  `CarnivalGameOverController`).
- Score HUD, lobby, minimap and rival name tags are **IMGUI `OnGUI`**, built in code.
- `Sound/CarnivalAudioManager.cs`: layered music per level and one-shot SFX (`Prefabs/music_sfx_manager.prefab`).

**Self-bootstrapping objects** (`RuntimeInitializeOnLoadMethod`, in no scene or prefab):
`CarnivalScoreManager`, `CarnivalWifiMultiplayer`, `CarnivalRemotePlayerManager`,
`CarnivalScoreAndMultiplayerUI`, `CarnivalMinimap`, `CarnivalThemeStyler`. A search of scenes will not find
them; they persist across scene loads.

**Multiplayer**: hand-rolled UDP on ports 47777 (discovery) and 47778 (game), pipe-delimited strings.
Host is authoritative for timer and leaderboard but trusts client scores. Only score, position, level and a
map seed are shared; the seed only sets tile rotation. Destruction, traffic and police are local.

## Things that will surprise you

- **Level-up is driven by the music.** A full meter calls `CarnivalAudioManager.RequestCarUpgrade()`, and the
  audio manager calls `GameManager.LeveledUp()` at the next musical transition. Changing music can break
  progression.
- **Thresholds and fuel drain are in code, not the Inspector.** Meter thresholds are
  `{50, 500, 2000, 5000, 10000}` in `CarnivalGameManager`; the `_levelDebreeTresholds` (100-500) still stored
  in `GameManager.prefab` is stale and ignored. Fuel drain per second is 0.2 / 1 / 2 / 3 / 4 by level.
  Start 50, max 100, pickups give 20 (22 where the tile overrides it).
- **Prefab values beat script defaults**, e.g. `policePerLevel` is 3 (script says 1).
- **`CarnivalThemeStyler` replaces materials, lighting, ambient and fog at runtime.** Art changes to vehicles,
  buildings, props or roads may be invisible in Play mode until you change the styler. It matches by object
  and material **names** (`road`, `wheel`, `glass`, `building`, ...), and sets the 60 FPS cap.
- Player hit detection uses the `Player` tag on trigger colliders; police use tag and layer `Police`.
  Relevant layers: `Wheels`, `Ground`, `Debree`, `DestroyLayer`.
- `CarnivalRemotePlayerManager` clones the **first child** of the vehicle selector as the rival car.
- Runtime textures load from `Resources/CarnivalAssets/` by file name.

## Legacy and third-party

- `Scripts/CarController/*`, `CarnivalDriftController`, `CarnivalTestMover`, `CarnivalPatrolNavigation` are
  early prototypes, used only by unused prefabs (`Car`, `Player`) or `Scenes/1.Main.unity`. The live car
  code is `CarnivalVehicleController`.
- `Prefabs/MAIN LEVEL.prefab`, `LEVEL.prefab`, `NonUltimateLEVEL.prefab`, `Player.prefab` and
  `Vehicle.prefab` are not referenced by any scene or prefab.
- `OpenFracture-main/` (MIT) and `UnityTechnologies/` (Particle Pack, about 170 MB) are vendored. Some of
  their assets are used, so check references before deleting anything.
- `Scenes/BlockOutModel/` holds models that shipping prefabs use, despite the name.

## Known issues

Found by reading code and assets; **none reproduced in the Editor yet**. Verify before fixing.

Likely bugs
1. Civilian respawn always spawns the first `Spawnables` entry (compares `GameObject.GetType()`), and dead
   entries and used knots are never released.
2. Wrecked police cars are never removed from `CarnivalPatrolSpawner`'s list, so they still count toward the
   cap and keep running their AI.
3. Fully destroying an object calls `AddExplosionForce` twice per fragment, so fragments are listed twice and
   the debris cap acts like about half its setting.
4. `CarnivalDebris.RemoveOverLimitDebree` can remove the wrong list node when it meets a destroyed entry.
5. `CarnivalBillboardPicker` never picks the last billboard (`Random.Range(0, Count - 1)`).
6. `CarnivalStartup.SwitchSceneFromMainMenu` does nothing in a Linux player build.
7. `CarnivalPauseController.Start` uses `CarnivalAudioManager.Instance`, which is only set in another
   `Start`; execution order is not defined.
8. Recycled map tiles stay smashed, because destroyed props are never restored.
9. Level-up is scheduled with `Invoke` (scaled time) against audio DSP time, so pausing can desync them.

Cleanup
- `CarnivalPlayerInput` checks every `KeyCode` each frame and logs presses; `CarnivalStatusUI` logs on each
  animation frame.
- `CarnivalEnvironmentManager` swallows exceptions with a generic log message.
- Profanity in two log messages (audio manager, environment manager).

## Conventions

- Classes and files use the `Carnival` prefix; one class per file.
- Existing spellings `Debree`, `Treshold`, `Stearing` appear in serialized field and layer names. Renaming a
  serialized field needs `[FormerlySerializedAs]` or prefab values are lost.
- Keep each asset's `.meta` file with it. Prefer changing scenes and prefabs through the Editor over editing
  their YAML by hand.
- The project compiles in 2022.3.42f1 (checked 2026-12-12). Play mode behaviour has not been tested.
