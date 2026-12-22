# DBSIM.EXE — the camera and the views

ES1's simulator places its view through ES2's camera object with fewer modes: a free camera, an orbit around an object, and a camera riding an object's eye, with no chase view and no lock ([ES2's external views](../../retail/simulation/external-views.md)), and moves the main camera between the cockpit, the player's HERC and the squad as ES2's chain of views does ([the views](#the-views--viewchain_apply-0005894c)). Addresses are `ES1DBSIM` image addresses ([the X-32 executable](../formats/x32-executable.md#the-image)); ES2's are DBSIM's.

## The camera

The camera module is `000003ac`–`00000ac0`, ES2's `Cam_*` family function for function:

| ES1 | ES2 | Difference |
|---|---|---|
| `Camera_IsMountedOn` (`000003ac`) | `Cam_IsAttachedTo` (`00401078`) | |
| `Cam_AttachOrbit` (`000003d0`) | `Cam_AttachOrbit` (`0040109c`) | no lock test |
| `Cam_AttachEye` (`00000454`) | `Cam_AttachEye` (`0040111c`) | no lock test |
| `Cam_SetMode` (`00000480`) | `Cam_SetMode` (`00401148`) | modes 0–2; any other value is ignored |
| `Cam_Update` (`000004b8`) | `Cam_Update` (`004011a0`) | below |
| `Cam_ApproachRate` (`000009b8`), `Cam_ApproachZoom` (`000009e0`) | `Cam_ApproachRate`, `Cam_ApproachZoom` | the same constants: `Q8(0x800, axis)` at step `0xc0`, `Q8(0x400, axis)` at step `0x50` |
| `Cam_Steer` (`00000a04`) | `Cam_Steer` (`00401c74`) | no lock test; [ES2's table](../../retail/simulation/external-views.md#steering-the-camera--cam_steer) holds for modes 0 and 1 |

The functions are callee-cleaned, their arguments in stack order the reverse of ES2's after the camera: `Cam_AttachOrbit(camera, centre, object)`, `Cam_AttachEye(camera, eye, object)`, `Cam_Steer(camera, trigger, throttle, steer)`, `Cam_ApproachRate(axis, rate)`. [The player's controls](main-loop.md#the-players-controls--sim_pollplayerinput-0005a0c0) say which input axis is which.

The camera's fields from `+0x22` on are ES2's: distance `+0x22`, zoom rate or speed `+0x24`, orbit pitch, roll and heading `+0x26`–`+0x2a`, their rates `+0x2c`–`+0x30`, the object `+0x32`, the mode `+0x36`, the orbit centre `+0x38`, the eye `+0x3e`, and the rotation added to the attached view `+0x44`–`+0x48`. The position is at `+0x00` and the view's euler triple (pitch, roll, heading) at `+0x0c`, where ES2's are at `+0x04` and `+0x10`. The object is `0x4a` bytes, so it has no lock at `+0x4a`.

`Sim_Main` (`00059350`) calls `Cam_Update` once a frame on the main camera `000b5b8a`. While the preferences panel is up, `PreferencesPanel_Raise` (`00057820`) keeps the main camera in orbit round the player's machine, turned a step each pass of the panel's loop ([raising the panel](preferences.md#raising-the-panel--preferencespanel_raise-00057820)). `es2_xref.py` finds `Cam_Steer` called from `Sim_PollPlayerInput` and from `PreferencesPanel_OrbitViewHook` (`000577f8`), the panel's draw hook, and `Cam_Update` from `Sim_Main`, `Sim_StartMission`, `PreferencesPanel_Raise`, `PreferencesPanel_OrbitViewHook` and `LiftStart_Rise` (`00057ffc`), which places the main camera on the player's machine once a pass while it raises the machine's height ([the ride](lift-start.md#the-ride--liftstart_rise-00057ffc)).

### `Cam_Update`

The ground is flat at height 0, so where ES2 tests the terrain height plus `0x226`, ES1 tests 100.

**Mode 0, free.** As ES2's: the pitch, roll and heading take their rates, the pitch clamped to ±`0x3000` with its rate zeroed, and the position moves by the view's rotation of `(0, speed, 0)`. Its height is then raised to at least 100.

**Mode 1, orbit.**

```
distance = clamp(distance + zoomRate, 2500, 30000)
heading += headingRate;  pitch += pitchRate;  roll += rollRate
if |pitch| > 0x3000:  pitch = ±0x3000, pitchRate = 0
view = (pitch, roll, heading + object's int16 +0x0a)
eye  = objectFrame · centre + rotate(view, (0, -distance, 0))
if eye.z < 100:
    if zoomRate < 1:  restore the position, view and all three orbit angles the call began with; return
                      -- the clamped distance and a zeroed pitch rate stay
    pitch = Math_AsinBam((centre.z - 100) · 0x4000 / distance)    -- in the view and in +0x26
    recompute eye
```

The object's frame is `Context_GetTransform` of its `+6` block, and `centre.z` is the centre's height after that frame. So zooming in or holding still against the ground leaves the camera where it was, and zooming out tilts the orbit so the eye sits at height 100.

**Mode 2, attached.** As ES2's, through the object's vtable (at its `+2`) slot `+0x28`, where ES2's is `+0x24`; with no node, the object's frame and its own euler triple at `+6`.

## The views — `ViewChain_Apply` (`0005894c`)

No arguments; ES2's ([moving between views](../../retail/simulation/external-views.md#moving-between-views--viewchain_apply)), on the view manager's step flag `+0x18` (`CockpitViewManagerPublished`), which `CockpitView_ProcessViewCommand` sets when it stages a command and `CockpitView_StepViewTransition` clears ([switching views](cockpit-views.md#cockpitview_processviewcommand-000226f0)). `ViewChain_CameraControlPreferred` is `000b5bb8`, 1 from `Main_StaticInit`. Against ES2's, it has no view 4, ES1 having no chase view; view 2 views the player alone, ES1 having no `Ctrl+F`; and it sets the camera's mode with no lock test, the camera having no lock ([the camera](#the-camera)). In full:

1. **No change staged** (`+0x18` clear): in view 3 (`ViewChain_View`) with `ViewChain_Viewed` the player (`LocalPlayerMech`), `InputDrivesCamera` = `ViewChain_CameraControlPreferred`.
2. **A change staged**, with `ViewChain_PendingView` not `ViewChain_View`: `ViewChain_View` = the pending view, and then for view 1 the main camera's (`ViewObjectPtr`) mode `+0x36` = 0 and `InputDrivesCamera` = `ViewChain_CameraControlPreferred`; for view 2 `ViewChain_ViewObject`(`LocalPlayerMech`), mode 2 and `InputDrivesCamera` = 0; for view 3 `ViewChain_ViewObject`(`ViewChain_Chosen`), mode 1 and `ViewChain_CaptionFrames` = 2. A change staged with the pending view already current does nothing here.
3. **After either**, when `ViewChain_CaptionFrames` is not 0, `ViewChain_DrawCaption` and 1 off the count, so a count of 2 draws the caption on this tick and the next.

**`ViewChain_ViewObject` (`00058a44`)**, (object), is ES2's ([one camera per squadmate](../../retail/simulation/external-views.md#one-camera-per-squadmate--viewchain_viewobject)) on the squad cameras (`000bda9e`, their count the player's group's `+0x12`) and the spare `ViewChain_SpareCamera` (`000b5d38`). It builds the spare on its first call (the guard `000b5d34`): `TSCamera_CtorDefault`, the vtable `00096c5a` at `+0x12`, and `+0x32`, `+0x36`, `+0x44`, `+0x46` and `+0x48` zeroed. It walks the squad cameras in order and stops at the first that either already follows the object (`+0x32`) or follows none: one on the object becomes the main camera (`ViewObjectPtr`) with its mode `+0x36` set to 1; a free one is first made a copy of the main camera with `TSCamera_CopyFrom`, then becomes the main camera and is attached with `Cam_AttachTo`(object). A camera on the object after a free one in the array is not reached. With no camera found it does the same to the spare as to a free one. Then `ViewChain_Viewed` = the object, and `InputDrivesCamera` = 1 for an object other than the player and `ViewChain_CameraControlPreferred` for the player. `ViewChain_Apply`'s two calls enter it through the three `NOP`s at `00058a41`.

**`TSCamera_CopyFrom` (`00057af8`)**, (camera, from), copies every field but the vptr `+0x12`–`+0x15`, where ES2's `ViewChain_ViewObject` copies the fields inline: `TSCamera_CopyBaseFields` (`00057bb4`)(camera, from), entered through its padding `00057bb3`, which runs `TSCamera_CopyPose` (`00057be0`)(camera, from) on the position and the view's euler triple `+0`–`+0x11` and then copies the three dwords `+0x16`, `+0x1a` and `+0x1e`; then the fields `+0x22` to `+0x49` one by one, the object `+0x32` and the mode `+0x36` among them.

**`ViewChain_DrawCaption` (`00058b68`)** is ES2's caption ([what the external view shows](../../retail/simulation/external-views.md#what-the-external-view-shows)) on a 320 × 200 screen with no shift for wider modes. The font is `dfn\green6x8`, the dword `000bd556` that `Widget_LoadStylesAndFonts` fills sixth ([the loads](../formats/styles-dat.md#the-loads)), and *h* its height (`+10`). The band's top row is halfway between the bottom of `ExternalView_GetRect`'s rect (`+0xc`) and row 199, less *h* / 2, and at most 198 − *h*; the band {0, top, 319, top + *h*} is filled with the brush {0, `0x3f`}, with the installed render context's (`000bdbda`) clip mode `+0x208` and translation `+0x20c` at 0 and put back after. `HudFont_DrawString` (`00069e38`) draws two runs with the pen on the band's bottom row, top + *h*:

| x | Text |
|---|---|
| 50, the word `00096c3c` | `VIEW: ` and the name of the main camera's object `+0x32`: `YOU` for the player, `Squad_PilotName` for a squadmate (`Squad_IndexOf` not −1), the empty string `00096d19` for any other |
| 215, the word `00096c3e` | `CONTROL: ` and `CAMERA` while `InputDrivesCamera` is set, `HERC` while it is clear |

The strings are `STRINGS0`'s, the pointers `000bd4c4`[0] to [3] (group 32) and `000bd3e0` (group 14) ([the groups](../formats/str-strings.md#the-groups)). `es2_xref.py` also finds two calls of it from `00057820`.

**`ViewChain_ToggleCameraControl` (`00059dbc`)**, frameless, from `Tab` and `Enter` in the outside view ([commands](main-loop.md#commands--sim_dispatchcommand-00059df8)): flips `ViewChain_CameraControlPreferred` (`000b5bb8`) between 0 and 1, and sets `ViewChain_CaptionFrames` to 2 when the camera's object `+0x32` is the player.

## The expansion's views

**The expansion's `ViewChain_Apply` (`ES1XDBSIM 0005ea18`) has ES2's word for riding the chosen object, but nothing found sets it.** For pending view 2 it passes `ViewChain_ViewObject` the object `ViewChain_Chosen` (`000bd620`) while the word `ViewChain_FollowChosen` (`000bd638`) is not 0, and `LocalPlayerMech` otherwise, as ES2's passes the chosen object while `ViewChain_FollowChosen` is set ([the chain of views](../../retail/simulation/external-views.md#the-chain-of-views)); the rest is the base game's. `es2_xref.py --binary ES1XDBSIM` finds two references to `000bd638`: this read, and a store of 0 at `00060193`, the case for `V` (`0x2f`) of the expansion's [`Sim_DispatchCommand`](main-loop.md#the-expansions-commands) (`00060108`), as ES2's `V` clears its word ([Open](#open)).

### The expansion's caption

**The expansion's `ViewChain_DrawCaption` (`ES1XDBSIM 0005ec48`) fills an empty first run where the base game's draws it.** When `VIEW: ` and the name make an empty string, it fills {50, *b* − *h*, 100, *b*} with the brush {0, `0x3f`}, *b* being the band's bottom row and *h* the font's height: columns 50 to 100 of the band, which is already that color. The rest is the base game's.

## Open

- **Open:** what the main camera's `+0x12`–`+0x21` hold. In a camera built on `TSCamera_Ctor` (`0005b99c`), `+0x12` is `TSContext`'s vptr ([object layout](../formats/compiler.md#object-layout)) and `+0x16`, `+0x1a` and `+0x1e` hold three of the constructor's arguments, which for the missile camera are its viewport, 7 and `0x80` in that order ([the missile camera](mfd-missile-camera.md#the-viewport-and-the-camera)); `Sim_StartMission` builds `000b5b8a` with `TSCamera_Ctor`(camera, (0, 0, 0), (0, −6000, 0), `0x100`, 8, the render context `000b5b6e`) ([the mission start](main-loop.md#the-mission-start--sim_startmission-0005a9dc), step 12), and which of those land at `+0x16`–`+0x1e` is not read.
- **Open:** what sets the expansion's word `000bd638` other than 0, so that view 2 rides the object `000bd620` ([the expansion's views](#the-expansions-views)); `es2_xref.py` finds no such store, and no key of the expansion's command handler is ES2's `Ctrl+F`.
