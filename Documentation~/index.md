# Desk Sim Kit

[![Unity 6](https://img.shields.io/badge/Unity-6000.0-000000?logo=unity&logoColor=white)](https://unity.com/releases/editor/archive)
[![UPM](https://img.shields.io/badge/UPM-com.ram.desk--sim--kit-2563eb)](package.json)
[![License: MIT](https://img.shields.io/badge/License-MIT-22c55e.svg)](LICENSE.md)
[![GitHub release](https://img.shields.io/github/v/release/ramalingamthangamani/unity-desktop-sim?label=release)](https://github.com/ramalingamthangamani/unity-desktop-sim/releases)

> **Desktop Sim (Desk Sim Kit)** — test a VR project in the Unity editor with no headset, using keyboard and mouse as a simulated head and two tracked controllers.


Test a VR project in the editor with **no headset connected**: the keyboard and mouse drive
the head and both controllers, and the project cannot tell the difference.

It is a standalone Unity package (`com.ram.desk-sim-kit`). Nothing under `Runtime/` names an XR
SDK or input framework.

## Install

Package Manager ▸ **Add package from git URL** (or **Add package from disk…** pointing at `package.json`), or add to `Packages/manifest.json`:

```json
"com.ram.desk-sim-kit": "https://github.com/ramalingamthangamani/unity-desktop-sim.git#v1.0.0"
```

You can also copy the package folder into `Assets/` or export a `.unitypackage` via **Tools ▸ Desk Sim Kit ▸ Export Package…**.

## What it does

With no headset, a VR rig has a head on the floor, hands at the origin and every button
released. Each project then grows its own desk shortcuts (a SPACE key here, a skip key there),
and whatever has no shortcut cannot be tested at a desk at all.

The kit takes the other route: it **stands in for the device**. It writes a simulated head and
two simulated controllers into the same places a headset writes them, so everything above the
device layer runs unchanged: project code that reads the hand anchors, every `OVRInput` button,
trigger and thumbstick read, and the Interaction SDK's own grab, poke and ray interactors.

- Nothing is added to a scene or to the rig. The kit creates itself on Play.
- It engages only when no headset is driving the rig, and stands down the moment one is.
- It runs in the editor and in development builds only.
- Everything it changes at engage it puts back at stand-down.

## Controls

Press **/** in Play mode for this list on screen. Every key is a field on the profile.

| Do this | With |
|---|---|
| Walk | `W` forward, `X` back, `A` left, `D` right |
| Head up / down | `E` / `Q` |
| Look | hold **middle mouse** or **Left Shift**, move the mouse |
| Move the active hand | the mouse; it sits under the cursor |
| Hand nearer / farther | mouse wheel |
| Hand to the surface under the cursor | `F` |
| Switch hand | `Tab` |
| Index trigger | left mouse |
| Grip | right mouse |
| Keep trigger / grip squeezed | `T` / `G` |
| Both triggers / both grips | `B` / `N` |
| Turn the hand | hold `Z`, move the mouse; the wheel rolls it |
| Square the hand up again | `C` |
| Let go and recall both hands | `H` |
| A or X / B or Y button | `J` / `K` |
| Menu / thumbstick click | `M` / `L` |
| Thumbstick | keypad `8` `2` `4` `6` |
| Desk sim on / off | `F8` |

Walking is on `W A X D` (a diamond around `S`) on purpose. Projects built from the template
this kit came from already use `S`, `R`, `V`, Enter, Space, the arrows and the digits for their
own development keys, and the kit's defaults stay clear of all of them.

### Two hands, one mouse

Nearly everything worth testing in VR is two-handed, so these three rules matter:

1. **A hand you are not driving stays where it is in the room.** Put the left hand on the
   patient's heel, press `Tab`, and it stays on the heel while the mouse moves the right hand.
2. **`G` keeps a grip squeezed** after you switch away. Grip, `G`, `Tab` is a two-handed hold.
3. **A squeezing hand is never snatched to the cursor.** When you switch back to a hand that is
   holding something, it waits (its marker says *waiting*) until you bring the cursor onto it.
   Otherwise switching hands would drag whatever it holds across the room.

A free hand left more than a metre behind comes back to your side by itself.

## Using it in another project

1. Copy the `DeskSimKit` folder into `Assets/` (or use **Tools ▸ Desk Sim Kit ▸ Export
   Package…** here and import the package there).
2. Press Play with no headset connected. The console says `[DeskSim] ENGAGED` and lists what
   it connected.

That is all, for a project on Meta XR SDK with the Unity Input System. Optional:

- **Tools ▸ Desk Sim Kit ▸ Create Profile Asset** makes `Assets/Resources/DeskSimProfile.asset`,
  where every speed, distance and key can be changed, and where `Activation` can be set to
  `Manual` (waits for `F8`) or `Off` (creates nothing).
- **Tools ▸ Desk Sim Kit ▸ Report Status** says in one line whether the kit will run and
  whether both adapters compiled.
- Code can ask `DeskSim.IsEngaged`, or subscribe to `DeskSim.EngagedChanged`.

## How it is built

```
DeskSimKit/
  Runtime/                 no references; names no XR SDK and no input framework
    DeskSimSession           the rules: one head, two hands, one frame at a time (pure)
    DeskSimMath              cursor <-> ray geometry (pure)
    DeskSimProfile           every tunable and every key (ScriptableObject)
    DeskSimHost / DeskSim    the loop, and when the kit may be in charge
    DeskSimHud               status line, hand markers, help card
    IDeskSimInputSource      seam: where keys and mouse come from
    IDeskSimRig              seam: a rig that can be driven
  Adapters/
    InputSystem/           keyboard + mouse through the Unity Input System
    Meta/                  OVRCameraRig + OVRInput + Interaction SDK
  Editor/                  menu items
  Tests/                   rules, geometry, and the package boundary
```

The runtime knows nothing about Meta or about the Input System. Each adapter is its own
assembly with a define constraint set by its package being installed, so in a project without
that package the adapter is skipped instead of failing to compile. Adapters register
themselves; nothing has to be wired.

### The Meta adapter: one state, three writers

A Meta project reads a controller in three places, and a simulator that feeds only one of
them half works.

| Reader | How the kit feeds it |
|---|---|
| Hand and eye anchors under `OVRCameraRig` | written directly each frame, and again whenever the rig rewrites them |
| `OVRInput` (buttons, triggers, sticks) | the simulated state is written onto `OVRInput`'s own Touch controller entries, straight after the device poll |
| Interaction SDK interactors (pose) | a pose modifier is spliced in behind the SDK's controller and headset data sources at runtime, through the SDK's own re-sourcing calls |

Three facts about the SDK that the adapter is built around:

- **With no headset, `OVRManager` never initialises**, so it never calls `OVRInput.Update()`
  and the camera rig never reports new anchors. The adapter makes that one call itself and
  marks the SDK's data sources dirty itself, and stops doing both the moment `OVRManager` is
  alive.
- **`OVRInput.Update()` must run once a frame.** A second call copies "now" over "before" and
  every `GetDown` / `GetUp` goes dead.
- **`OVRInput` has two input paths.** The kit feeds the OVRPlugin one. If a project defines
  `USING_INPUT_SYSTEM_PACKAGE`, the SDK reads controllers from Input System actions instead,
  and the adapter says so in the console and leaves buttons alone rather than writing state
  nothing reads.

The simulated head is written off the tracking origin at eye height, as a real one is. A host
that lifts its tracking space to stand a desk user up will see the head as driven and take
that lift back off; its log may then say a headset became active. That is the kit.

### Writing an adapter for another stack

Implement `IDeskSimRig` (present one head and two hands to your rig; report whether a real
headset is active) or `IDeskSimInputSource` (fill one `DeskSimInput` from the profile's
bindings), and register it:

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
private static void Register() => DeskSim.RegisterRig(new MyRig());
```

Put it in its own assembly under `Adapters/` with a define constraint on its package. The
boundary test in `Tests/` fails the build if the runtime ever names an SDK directly.

## What it does not do

- **It is not a headset.** It tests logic, flow, reach and input. It does not test comfort,
  stereo rendering, performance on device, or anything that depends on tracked fingers.
- **It presents controllers, not tracked hands.** A rig that gates some interactors on real
  hand tracking will run its controller branch at a desk. Two seconds after engaging, the
  console prints `[DeskSim] Rig report` with the interactors that actually came alive; read
  that rather than assuming.
- **`OVRInput`'s pose calls still answer as if no device were there.** The bridge feeds buttons,
  triggers, thumbsticks and "is it connected". `GetLocalControllerPosition` / `Rotation`,
  `GetControllerPositionTracked` / `OrientationTracked`, the velocity calls and vibration go to
  the device layer and cannot be fed from outside. Code that wants a hand's pose should read
  the hand anchor (or the Interaction SDK's controller), both of which the kit does drive.
- **A desk pass and a headset pass can take different routes through a rig** for that reason.
  A step that passes at the desk still needs one pass in the headset before it ships.
- **Meta's own XR Simulator is the higher-fidelity tool** when it is available: it replaces
  the OpenXR runtime, so even the device layer is real. The kit stands down by itself under
  it. Use the kit for the everyday loop, where a second runtime is more than the job needs.

## Tests

`DeskSimKit.Tests` (rules, geometry, package boundary), `DeskSimKit.Adapters.InputSystem.Tests`
(key translation) and `DeskSimKit.Adapters.Meta.Tests` (`OVRInput` bridge, asked through the
public `OVRInput` API). All EditMode. The splice into the Interaction SDK's data sources and
the anchor writes need a running rig and are not covered by a test.

---

## Requirements

- Unity **6000.0** (Unity 6) or newer
- No headset required - that is the point
- Input System and Meta XR SDK are optional - their adapters auto-enable when installed

## Documentation

- [Documentation~/index.md](Documentation~/index.md) - full package guide
- [CHANGELOG.md](CHANGELOG.md) - release history
- [LICENSE.md](LICENSE.md) - MIT license

## Contributing

Issues and pull requests are welcome. For larger changes, please open an issue first so the approach can be discussed.

## Contributors

Built and maintained with:

- [Charan B](https://github.com/Charanbtech)
- [Prabakaran R](https://github.com/praba-gits)
- [Surya](https://github.com/Surya507)

## License

MIT License — Copyright (c) 2026 VR Knee Surgery. See [LICENSE.md](LICENSE.md).
