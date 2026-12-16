# CLAUDE.md

Guidance for working in this repository. This is the **base** of a game we are going to improve.

## The game

Carnival is a 3D arcade driving/destruction game. The player smashes props to fill a debris meter, grows
through 5 car levels, keeps fuel topped up with pickups and avoids police cars. Running out of fuel is game
over; filling the level 5 meter loads the ending.

Controls are in [README.md](README.md). Not listed there: **L** forces a
level-up (Editor only).

## Project facts

- Unity **6.7 LTS (6000.7.0f1)** with URP 17, upgraded from 2022.3.42f1 on 2026-12-16. Opening it in an older
  Editor is not supported.
- Legacy Input Manager (`Input.GetKey` / `GetAxis`, custom axes `Accelerate` and `Reverse`). Player settings
  say "Both" input handlers, but the Input System package is not installed.
- Company `CarnivalStudio`, product `Carnival`. Targets named in code: Windows, macOS, WebGL.
- Git, with a GitHub remote `origin` (branch `main`), no LFS. `.gitignore` leaves out generated folders and IDE files;
  `.gitattributes` turns off line-ending conversion.
- No asmdef or tests for game code. The only tests belong to OpenFracture.

## Scenes and flow

| Build index | Scene | Contents |
|---|---|---|
| 0 | `Assets/MainMenu.unity` | Menu (`MainMenuButton`, `GuidePanelController`). The old `Carnival_TitleScreen.unity` is kept, disabled in the build list |
| 1 | `Assets/Carnival_Gameplay.unity` | Everything playable |
| 2 | `Assets/Carnival_End.unity` | Ending cutscene, returns to 0 |

The menu's sky is the `SimpleSky` object (Synty dome and clouds) using `Materials/CarnivalMenuSky.mat`, whose shader
skips the fog and lighting that the theme styler adds.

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
  over velocity and retargets input/camera/police.
- `Scripts/CarnivalVehicleController.cs`: raycast-suspension physics, shared by player and police.
  Tuning is per prefab (`Prefabs/Carnival_0..4.prefab`, `Prefabs/PoliceCars/PoliceLogic.prefab`).
- `Scripts/CarnivalPlayerInput.cs`, `CarnivalCameraController.cs` (settings in `Data/CameraSettings/`). Field of view widens with forward
  speed, per level (`speedFovBoost`, `fovFullSpeedRatio`, `fovWidenTime`, `fovNarrowTime`; a fraction of each car's own top speed).
  Camera following is exact for any frame time (`FollowPosition`/`FollowRotation`); do not go back to
  `Lerp(..., smoothing * deltaTime)`, which made the car jitter when frame times were uneven.

**Pressure on the player** (both made in code for each gameplay scene, via `sceneLoaded`)
- `CarnivalDebrisKnockOff`: police hits (15%) and hard crashes into things the car cannot damage (10%) lower
  the debris meter. A full meter is safe. Uses a `CarnivalCrashSensor` added to the active car.
- `CarnivalCrowdBoredom`: 8 s without scoring (after the first smash) adds `ExtraFuelDrain` on the game manager
  until something is smashed: the drain doubles, or gains 1/s at level 1.

**Wanted level** (`Scripts/CarnivalWantedSystem.cs`, added to the player controller at runtime by the
vehicle selector; add the component to the prefab to tune it)
- Smashing adds heat (reported from `CarnivalScoreManager.RegisterDamage`), giving 0-5 stars. Stars alone set
  the number and speed of police. Heat drops only after police lose sight of the player; being rammed adds none.
- From 3 stars, roadblocks are parked across a road ahead. **Roads have no colliders**, so they are found from
  the civilian traffic splines (`CarnivalCivilianSpawner.AddRoadSegments`).
- Slow next to a police car for 3 s is a bust, which ends the run: the tank is emptied and the game
  over screen shows the busted art instead of "out of fuel".
- To teleport an interpolated rigidbody, set `body.position` as well as the transform, or the move can be undone.

**Impact effects** (`Scripts/CarnivalImpactFeedback.cs`, made in code per gameplay scene; tune the constants)
- Screen shake, a 60 ms freeze on buildings, points at the smash spot and a smash sound that rises with the
  combo. The destroyable and `CarnivalDebrisKnockOff` call it.
- The shake moves cameras only while they render, so camera follow code never sees it.
- Physics callbacks see a lagging `Time.unscaledTime`; the freeze is timed with `Time.realtimeSinceStartup`.

- `Scripts/CarnivalWheelDust.cs`: cube dust from the player's rear wheels, made in code. It sits on layer
  TransparentFX, which the minimap camera does not draw.

**Destruction** (`Scripts/DestroyMechanic/`)
- `CarnivalDestroyableSystem`: trigger-based. Has a required level (1-5), a type (Building, Prop,
  TrafficCar, CopCar), intact renderers and a list of pre-fractured `CarnivalDebris`. One level short gives
  partial destruction (after two, the object can be finished off); two or more short just blocks the car.
  Two or more levels above the requirement, the object simply vanishes and still scores, with no fragments.
- `CarnivalDebris`: fragment physics, then attaches to the car. `CarnivalDebrisAttraction` shrinks and
  absorbs it. Meter gain is 0.25 per fragment.
- Destructibles and debris are **switched off, never `Destroy`ed**, so a recycled map tile can restore them
  (`ResetDestroyable`, `ResetFragment`; `CarnivalFuelPickup.Place`). New per-object damage state must be
  cleared there too.
- Required levels: 1 small street props; 2 fences, roadblocks, civilian cars, convenience store; 3 trees,
  billboards, store front; 4 skyscraper (`Shyscraper.prefab`); 5 `Skyscraper_02`.

**World**
- `Scripts/EnvironmentGeneration/CarnivalEnvironmentManager.cs`: endless grid of 220-unit tiles. Pools
  copies of `MAIN LEVEL 1.prefab` (capped at 25 in code), with `Modules/MODULE_01.prefab` as a fallback.
- A tile is about 19,000 objects (half of them hidden debris) and takes half a second to instantiate whole, so
  `CarnivalBlockBuilder` copies it in parts. The game starts after `_blocksBeforeStart` (4) tiles; the rest are
  built during play. A part that references something in another part of the tile would still point at the
  prefab after copying; only the traffic spawners do (`ReconnectTraffic`).
- **Do not use `FindObjectsOfType` during play**: with the city loaded one call takes over 0.1 s. Police and
  traffic spawners keep a static `All` list instead.
- Fuel: each tile prefab places 21 pickups but only `_fuelCansPerTile` (12) are used, re-dealt when the tile is
  recycled (`ScatterFuel`). The minimap draws `CarnivalFuelPickup.Available`.
- `CarnivalCivilianSpawner` (spline-following traffic), `CarnivalPatrolSpawner` / `PatrolLogic` /
  `PatrolDamage` (police). Wrecked traffic is replaced by a new car of the same type.
- **Police cars cannot be wrecked**: the only destructible on `PoliceLogic.prefab` (child
  `BlackCivilianCar`) is inactive. Enabling it would need spawner work, which does not remove wrecks.

**UI and audio**
- On game over the controller calls `CarnivalAudioManager.StopForGameOver` and `CarnivalGameOverFx.Play`
  (screen effect made in code, on unscaled time).
- uGUI HUD/pause/game-over in `Prefabs/UI.prefab` (`CarnivalStatusUI`, `CarnivalPauseController`,
  `CarnivalGameOverController`).
- The game font is ZeroCool (`Fonts/ZeroCool_Font_1_0/Resources`); code-drawn text takes it from `CarnivalFont`.
- The minimap is **IMGUI `OnGUI`**, built in code. The score HUD is uGUI: `CarnivalScoreUI` fills TextMeshPro texts
  dragged into its Inspector slots; `CarnivalScoreManager` only counts.
- `Sound/CarnivalAudioManager.cs`: layered music per level and one-shot SFX (`Prefabs/music_sfx_manager.prefab`).
  Clip slots on that prefab (engine, menu music, gameplay music, low fuel, button hover/click) are optional.
  A gameplay track plays over the **muted** level music, which still times level-ups. The menu scene gets its
  manager from `Resources/CarnivalMenuAudio.prefab` (a variant, so fill the slots on the base prefab only).

**Self-bootstrapping objects** (`RuntimeInitializeOnLoadMethod`, in no scene or prefab):
`CarnivalScoreManager`, `CarnivalMinimap`, `CarnivalThemeStyler`. A search of scenes will not find
them; they persist across scene loads.

## Things that will surprise you

- **Level-up is driven by the music.** A full meter calls `CarnivalAudioManager.RequestCarUpgrade()`, and the
  audio manager calls `GameManager.LeveledUp()` at the next musical transition (timed on the audio clock; if
  that falls during a pause, on resume). Changing music can break progression.
- **Thresholds and fuel drain are in code, not the Inspector.** Meter thresholds are
  `{50, 500, 2000, 5000, 10000}` in `CarnivalGameManager`; the `_levelDebreeTresholds` (100-500) still stored
  in `GameManager.prefab` is stale and ignored. Fuel drain per second is 0.2 / 1 / 2 / 3 / 4 by level.
  Start 50, max 100, pickups give 20 (22 where the tile overrides it).
- **Prefab values beat script defaults**, e.g. the police `spawnRadius` is 100 (script says 50).
- **`CarnivalThemeStyler` replaces materials, lighting, ambient and fog at runtime.** Art changes to vehicles,
  buildings, props or roads may be invisible in Play mode until you change the styler. It matches by object
  and material **names** (`road`, `wheel`, `glass`, `building`, ...), and sets the 60 FPS cap.
- Player hit detection uses the `Player` tag on trigger colliders; police use tag and layer `Police`.
  Relevant layers: `Wheels`, `Ground`, `Debree`, `DestroyLayer`.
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

Found by reading code; **not reproduced**, so verify before fixing.

- `CarnivalStartup.SwitchSceneFromMainMenu` does nothing in a Linux player build.
- `CarnivalStatusUI` logs on each animation frame.
- `CarnivalEnvironmentManager.UpdateLoop` swallows exceptions with a generic log message.
- Profanity in two log messages (audio manager, environment manager).

## Conventions

- Classes and files use the `Carnival` prefix; one class per file.
- Existing spellings `Debree`, `Treshold`, `Stearing` appear in serialized field and layer names. Renaming a
  serialized field needs `[FormerlySerializedAs]` or prefab values are lost.
- Keep each asset's `.meta` file with it. Prefer changing scenes and prefabs through the Editor over editing
  their YAML by hand.
- The scripts compile in 6000.7.0f1 (checked 2026-12-16), and the user reported that the game works there. Destruction, traffic respawn and tile
  recycling were checked in Play mode by script; nothing has been judged by eye.
