# ORIGIN (SWE 585 term project)

A first-person puzzle and exploration game made in Unity for the **SWE 585 (Introduction to Game Programming)** term project, Option B.

You wake up in a small room. The room is one of 26 rooms that form a 3×3×3 cube, and the horizontal layers of that cube turn like a Rubik's cube on a fixed rhythm. Find the three key fragments, return to the room where you started, and open the sealed door.

![The finale: cubes pour from the ceiling of the start room](media/finale_A.jpg)

The full documentation (setup, architecture, technical challenges and profiling) is in the **[Wiki](https://github.com/Octopus2sgarden/SWE585-Fall2026/wiki)**.

## Highlights

- 26 rooms in a 3×3×3 cube with a machine in the centre. Top layer turns clockwise, middle counter-clockwise, bottom clockwise, one turn every 18 s. After 12 turns the cube is back where it started.
- Puzzles live in **vertical alignment**: floor hatches and ceiling grates with ladders only open when the room above or below lines up. Rhythm doors (open for 14 s after a given layer turns) and one-way doors add the horizontal challenge.
- Every turn is announced: chimes (1, 2 or 3 for the layer), only that layer's lights flicker, and each floor has its own light colour.
- A solver proves the layout is always solvable: all fragments reachable, 0 soft-lock states, shortest full run 34 moves ([Docs/solvability_report.txt](Docs/solvability_report.txt)).
- Finale: after the third fragment, hundreds of physics cubes pour from the ceiling and the player wades out through them. This scene is the main performance challenge.
- Everything (rooms, lights, materials, paintings, sounds) is generated from code, so no external assets are required. Looks and sounds can still be replaced through the `OriginTheme` asset.

## Quick start

1. Create a new project in Unity Hub with **Unity 6** and the **Universal 3D (URP)** template. (Developed and measured on Unity 6.3 LTS, 6000.3.25f1, on macOS.)
2. Copy `Assets/ORIGIN` (and `Assets/ORIGIN.meta`) from this repository into your project's `Assets/` folder.
3. When Unity has finished compiling, run **ORIGIN → Setup Project (scene, materials, settings)** from the top menu.
4. Press **Play**. Choose "Wake up" to play, or "Watch demo" for a 90 second hands-free tour.

Details and troubleshooting: [Wiki → Getting Started](https://github.com/Octopus2sgarden/SWE585-Fall2026/wiki/ORIGIN-Getting-Started).

## Controls

| Key | Action |
|---|---|
| WASD / arrows | Move (Shift: run) |
| Mouse | Look |
| E / left click | Use (read note, pick up fragment, hatch or ladder, insert fragment) |
| F / right click | Draw a chalk mark on the wall (marks turn with the room) |
| Space | Let go of a ladder |
| Esc / P | Pause and settings |
| F1 | Profiling and debug menu |
| F2 | Live performance overlay |

## Repository layout

```
Assets/ORIGIN/Scripts/Core/       Plain C# logic with no Unity dependency: CubeGrid, Solvability, DefaultLayouts
Assets/ORIGIN/Scripts/Game/       GameManager (state machine), GameEvents, RotationController, GameBootstrap, DemoDirector
Assets/ORIGIN/Scripts/World/      CubeWorld, RoomBuilder, doors, hatches, ladders, FallingCubes, VisibilityCuller, OriginTheme
Assets/ORIGIN/Scripts/Player/     PlayerController, ChalkTool, InputAdapter
Assets/ORIGIN/Scripts/Audio/      ProceduralAudio (all sounds synthesised in code), AudioDirector
Assets/ORIGIN/Scripts/UI/         GameUI (menus, HUD, notes, ending), Settings
Assets/ORIGIN/Scripts/Profiling/  BenchmarkRunner, PerfLogger (CSV), ScriptedCameraPath, DebugMenu (F1)
Assets/ORIGIN/Editor/             ORIGIN menu: project setup, theme tools, solvability check
Tests/                            Core logic tests that run without Unity (dotnet run)
Tools/                            Python scripts that turn profiling CSVs into tables and charts
profiling/                        Raw profiling data (per-frame CSVs and summaries)
Docs/                             Solvability report, asset guide, original Turkish README
Report/                           Final report (performance and technical challenge), charts, screenshots
```

## Tests

```
cd Tests
dotnet run
```

The tests check the rotation maths, that a layer returns after 4 turns, that the exit always faces outward, solvability of the shipped layout, and the cycle of generated 2³/4³/5³ cubes.

## Credits and honesty note

- **Design, rules and puzzle layout, playtesting and tuning, running the profiling experiments and interpreting them:** Seda.
- **Code:** written with AI assistance (Claude, by Anthropic), directed and reviewed by Seda.
- **Inspiration:** the film *Cube* (1997). The idea is changed: there is no death, the layers turn on a fixed rhythm, and the goal is exploration.
- All sounds, textures and paintings are generated procedurally in code. No third-party assets are included.

Course: SWE 585, Introduction to Game Programming, term project (Option B: simple game).
