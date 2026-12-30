# HERCULAN Engine — Planning

Living planning document for the engine port: architecture decisions and their rationale. This is a working document, not a spec — update it as decisions change.

Implementation history (what shipped, when, and why) is **not** kept here — it lives in git log and the per-topic docs under `docs/retail/simulation/`, `docs/retail/rendering/` and `docs/retail/formats/`, which are the canonical reference for any given subsystem's reverse-engineering and porting detail.

## Context

Long-term goal: a modern, cross-platform engine capable of running Earthsiege 2 using the original game's data files. The "HercWorks" toolkit is a separate, already-underway toolkit for reading/editing those data files. See the scope assessment in project memory (`project-es2-engine-port-readiness`) for what RE work is and isn't done yet.

## Design principles

### Vanilla by default

All behavior matches the original game exactly by default. The only exceptions are purely cosmetic changes with no gameplay effect (e.g. resolution). Anything that changes behavior in the future — fixing bugs that exist in the original, raising limits, increasing mathematical precision, etc. — will be opt-in via a settings menu.

Controllers are the one exception. Every controller starts in Custom mode, where the player's controller profile binds each axis, button and hat direction straight to a game function. Original mode, where the game's own controls panel says what each control does as retail's does, is chosen per device in the Controller window.


## Settled decisions

- Name: **HERCULAN Engine**, the one name for both games it runs: Earthsiege 2 and, as [Earthsiege 1](#earthsiege-1) sets out, *Metaltech: Earthsiege*. The brand promises each game played faithfully from its own data, not one simulation core under both.

- Language: **C#**, not C++. The deciding factor is that `HercWorks.Core` already represents substantial, hard-won reverse-engineering work (file formats, DBSIM sim math) and is directly reusable from C#. Performance is a non-issue on modern systems.

- Runtime: **Modern .NET (8/9/10+), not Mono.** Mono was the historical answer for cross-platform C# (Xamarin, Unity, old MonoGame) but modern .NET has been natively cross-platform (win-x64/linux-x64/osx-arm64/etc.).

### Rendering

- Start with **OpenGL**, with an eventual goal of also supporting **Vulkan** (user-selectable backend).
- Bindings: **Silk.NET**
- **The 3D view is painted in the original's order by default.** Retail has no depth buffer: it paints the terrain a cell at a time and each cell's objects whole after its ground ([`terrain-drawing.md`](../retail/rendering/terrain-drawing.md)), and a per-pixel depth test visibly differs from that (an impact effect half inside the building it struck, objects cutting through each other). `Render.WorldDrawPass` reproduces the order on the GPU; the per-pixel depth draw stays for the mission editor, whose overlays test against the scene's depth, and for the simulator as the "Per-pixel depth sorting" tweak.
- Don't over-build the GL/Vulkan abstraction layer up front. An abstraction designed against a single backend tends to bake in assumptions (implicit state, no explicit sync) that don't map cleanly to Vulkan. Get OpenGL working concretely first; generalize the render interface when Vulkan support is actually being added and its real requirements are visible.

### Repo & project structure

- **Single repository** — the engine and the HercWorks toolkit share one tree.
- **Engine lives as sibling project(s) to `HercWorks.UI`**, under`Herculan/src/`, added to the existing `HercWorksMDK.sln`. Both the engine and the WinForms UI reference `HercWorks.Core` / `HercWorks.Vol`. `HercWorks.TransferApi` (UI-facing DTOs) is UI-only plumbing; the engine bypasses it and talks to `HercWorks.Core` domain types directly.

### Simulation object architecture

**Traditional OOP / virtual dispatch, matching the original — not ECS.** DBSIM.EXE's simulation objects are built on shared base-object constructors (`SimObjectBase_Constructor`, `00402188`, and its shaped, animated and static variants), which a derived class's constructor runs first, installing its own vtable after. See [`sim-object-layout.md`](../retail/simulation/sim-object-layout.md).

Plan: a `SimObject` abstract base class in the engine with virtual overrides mirroring the discovered vtable shape (Mech, Rocket, Bullet, Flyer, ...), rather than a component/system model.

This decision is scoped to simulation objects specifically. Rendering/scene representation is a separate question and isn't required to follow the same pattern.

### Physics

**Custom, exact match to the original.** Not adopting an off-the-shelf .NET physics library (e.g. BepuPhysics) — the goal is to reproduce DBSIM's actual behavior, which has already been substantially reverse-engineered. The topic docs under [`docs/retail/simulation/`](../retail/simulation/) — locomotion, flight, hit detection, damage — are the porting target for the physics/sim subsystem, not a reference to design against; the shared fixed-point math and the tick timing they build on are in [`dbsim-physics-notes.md`](../retail/simulation/dbsim-physics-notes.md).

### Math

**Custom, exact match to the original** — port the actual fixed-point math toolkit found in DBSIM (Q8/Q10/Q14 fixed multiply, "integrate a rate over one tick," rate-limited "move toward," the sqrt-free fast 3D magnitude approximation) rather than using floating-point `System.Numerics` throughout.
- **Nice-to-have, not required for v1:** architect this behind an abstraction so the engine could later switch to modern floating-point math without a large rewrite. Apply the same caution as the rendering-backend abstraction above — don't design the swap layer in detail before there's a second implementation to validate it against.

### Audio

**OpenAL via Silk.NET.**

### Target platform

Primary development/testing target is **Windows**, but OS-specific code paths should still be abstracted from the start (consistent with the modern-.NET cross-platform decision above and Silk.NET's cross-platform windowing) so Linux/macOS support doesn't require rework later.

### Engine internal architecture

- **Library core + thin front-end host.** Engine subsystems (rendering, scene, etc.) should be built as libraries with no baked-in assumption that there's exactly one game loop consuming them. A separate, minimal host project wires those libraries into an actual real-time game loop.
- Motivation: a possible future mission editor that renders the mission environment in-engine.

## Earthsiege 1

Three questions decide how much of the engine Earthsiege 1 can share with Earthsiege 2 ([the ES1 plan](plan-es1-support.md)). The answers:

- **Compiler.** Symantec C++, not Borland ([`compiler.md`](../es1/formats/compiler.md)). Its objects are byte-packed with the vptr after the subobjects' data, so no ES2 object layout carries over as a layout.
- **The modules both simulators name** (`bullet`, `collide`, `damage`, `debris`, `flyersys`, `mechsys`) share a skeleton, the same functions with the same order of operations, and differ in record and table sizes, instance layouts, features ES2 added to the skeleton, and one change of meaning, a bullet's age ([`shared-modules.md`](../es1/simulation/shared-modules.md)).
- **The fixed-point math.** The hand-written assembly library and its trigonometry tables are ES2's; the fixed-point primitives beneath the simulation round where ES2's truncate ([`fixed-point-math.md`](../es1/simulation/fixed-point-math.md)).

So ES1 does not run on ES2's simulation code with ES1's data swapped in. Common to both are the asset layer, the assembly math library and its tables.

### How the two games share code

**A shared core with one assembly per game**, the shape ScummVM has: one application and one brand over many game engines that share almost no game logic, each in its own folder above a common backend.

- **The core** holds what does not depend on which game is running: the HercWorks readers, `RetailGameDetector` among them, which tells which game an install holds; the 3Space asset classes (`TS*`, `GL*`, `AN*`); the assembly math library and its tables; and the platform, GL, render back end, audio back end, input devices, settings, localization and the menu bar, which a game's own panels join through `IMenuBarPanel`.
- **One assembly per game** holds that game's simulation, cockpit, shell, mission world and static `.DAT` tables. ES2's is `Herculan.Es2`, ES1's `Herculan.Es1`, ported fresh beside it. Host code that wires one game's screens goes with that game, in its `Host/` folder: ES2's launcher, session, options and settings panels, with its install lookup (`GameInstall`) beside them, and ES1's launcher, shell menus and options.
- **One application.** It finds which installs it has been given and runs the chosen game under that game's own title ("HERCULAN — Earthsiege 2", "HERCULAN — Metaltech: Earthsiege"), with the one logo.
- **Each game meets the host through one seam, its game module** (`IGameModule`, `Es2GameModule`, `Es1GameModule`). The module gives the game's identity (the environment variable, folder and remembered-path file its install lookup uses, and the strings its chooser button and install prompt use), parses the command-line flags only that game takes, refuses a common flag it does not support, lists its accessibility settings, opens its install prompt, and runs it. A run returns either its exit code or the game and install to run next (`GameRunResult`). `Herculan.Engine.Host` holds the list of modules and tests no game by name. It keeps only what is the application's own: the flags every game takes, the log, the print-screen files, the window icon, and each game's mission editor turn, which it hands to the game's module because the game's editor references the game's assembly. A third game is one more module in the list.
- **Each game keeps its tweak settings in a file of its own; the accessibility settings are one file both games share.** A game's tweak file holds the core's tweaks beside its own, so a core tweak is set separately in each game, and a game's Tweaks window lists only the tweaks its code reads. Accessibility settings answer the player's needs rather than a game's, so a player who needs the larger font sets it once; each game's Accessibility window lists the settings it honors. The host loads the accessibility file before it looks for an install, since every ImGui window reads it, with every game's settings in it whichever game runs, so a save keeps them all; it loads a game's tweak file once the install says which game runs. The user's choice.

Three rules keep the boundary:

1. **Project references enforce it.** A game assembly references the core and never the other game; the core references neither, so a dependency of asset-layer code (Content, Render, Gl, Platform, the audio back end) on game code is a build error. The core is `Herculan.Engine`; the host and the tests reference both games. The mission editor is split the same way. `Herculan.Engine.Editor` holds what any game's editor needs, references neither game, and never tests which game it is editing: a game's editor passes it what differs. Each game's editor, `Herculan.Es2.Editor` or `Herculan.Es1.Editor`, holds what only that game has and references the shared library and its game's assembly, never the other game's. `Herculan.Engine.Host.Editor` is the editor run on its own and references both ([one editor for two games](editor-design.md#one-editor-for-two-games)).
2. **No game switches in the core.** A difference between the games lives in the game assemblies or behind a seam the core defines, never as a test of which game is running.
3. **The shared-skeleton modules are ported twice.** `bullet`, `collide`, `damage`, `debris`, `flyersys` and `mechsys` keep each game's own layouts, sizes and rounding, so each game gets its own faithful port and the two link to each other's docs. One abstraction over both would break the retail-structure constraint for both games.

Rejected alternatives:

| Alternative | Why not |
|---|---|
| A separate repository for ES1 under the same brand | The HercWorks readers, the RE tooling, the hooks and the doc rules would be duplicated or held together by submodules, and a reader fix made twice ([ES1 plan](plan-es1-support.md#decisions), decision 1) |
| Version branches inside one simulation | The compiler, object layout and fixed-point rounding all differ, so the shared code would fill with version switches |
| ES1's data on ES2's simulation | Not ES1's behaviour; the answers above rule it out |

What crosses the core's seams is designed when ES1 code is ready to port, as [phase 2](plan-es1-support.md#phase-2--the-engine) of the ES1 plan sets out.

## Where missing and divergent behaviour is tracked

[`../../ROADMAP.md`](../../ROADMAP.md) is the single list of what the engine does not implement yet. Behavioural divergences — implemented but wrong — stay in [`../../KNOWN_ISSUES_ES2.md`](../../KNOWN_ISSUES_ES2.md).

How divergences get *found* rather than recorded is [`plan-differential-harness.md`](plan-differential-harness.md): a proposal to run retail and this engine over the same mission and diff their state tick by tick, which reaches the classes of divergence playtesting cannot.
