# Blue Thunder: source code

Everything written for the Blue Thunder helicopter mod for Nuclear Option. The built mod is the `.nobp` file plus `BlueThunder_Pontoons.dll`.

## What is in here
| Folder | What it does |
|---|---|
| `meshtool` | C# program. Reads the original model (`blue_thunder.obj`), adds the parts built in code (skids, wings, ducts, weapons, cockpit fittings), makes everything light, paints the textures and generates the sounds. Writes the `baked` folder. |
| `unity/Editor` | Unity editor script. Builds the helicopter, its weapons and its cockpit from `baked`, then packs the `.nobp`. |
| `plugin` | The code that runs in the game: flight model, pontoons, whisper mode, pods, screens, lights and moving parts. |
| `tests` | Scenarios for the NO-Agentic-Framework test tool. |
| `scripts` | The commands used to build and test. |

## What you need
- Windows, the .NET 10 SDK, and Unity 6000.3.28f1
- Nuclear Option with BepInEx 5 and Blueprinter (written for game 0.35.3)
- A Unity project with Blueprinter's editor package and its project setup finished. That setup makes the game placeholders on your own PC; no game files are in this zip.
- The original model, `blue_thunder.obj`. It is not in this zip.

## Building
The scripts expect the project in `C:\BlueThunder`, with `tools\meshtool`, `tools\*.sh`, `plugin`, `tests\v21` and `UnityProject\Assets\Editor` below it, and the test tool in `C:\NO-Agentic-Framework`. Put the folders there or change the paths at the top of the scripts.

1. `dotnet build -c Release` in `meshtool`, then `meshtool.dll bake <blue_thunder.obj> <project>\baked`
2. `dotnet build -c Release` in `plugin`. The game folder is set at the top of the `.csproj`.
3. Run the Unity method `BlueThunderBuild.All`. The `.nobp` lands in `next`.

`scripts/build.sh` does all three.

## What still comes from the game
The mod adds a new aircraft and leaves the game's own aircraft alone. A few things have to be the game's:
- **The game's component scripts** (`Aircraft`, `AeroPart`, `RotorShaft`, `TurbineEngine`, `Turret` and so on). Damage, multiplayer, computer pilots, the HUD and the hangar only work with aircraft made of these. The build starts from the game's attack helicopter to get them wired together, then replaces its shapes, textures, sounds, names and numbers.
- **Things every aircraft in the game shares:** pilot figures, HUD icons and fonts, voice warnings, explosion and smoke effects, shaders, and the stock weapons you can hang on the wings.

## Not written for this mod
`unity/Editor/from-the-modding-skill` holds two helper scripts from a Nuclear Option modding guide. Check their terms before you publish this source.
