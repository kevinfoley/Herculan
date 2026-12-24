# DBSIM.EXE — the HERC: construction, movement, damage and its systems

**ES1's HERC is ES2's mech object: the same functions build it, walk it, aim its turret, take its hits and run its systems each tick, in the same order, on ES1's fields.** What a player would see differently:

- it moves on flat ground, by ES1's own rules for its speed, its turning and its legs' pace ([movement](mech-locomotion.md));
- it takes hits by its own rules: a blast skips its shields, only the cockpits or the pilot kill it, a disabled player's HERC turns to face its turret, and every hit that lands throws debris ([hits and damage](mech-damage.md));
- its reactor recharges the energy pool more slowly than ES2's and holds more of it back from the weapons ([its systems](mech-systems.md));
- the turret has no snap-to-target, where the expansion's has ES2's ([the expansion's turret](#the-expansions-turret)), and the servo sound its helpers test for plays;
- a missile fired at it steers at the component nearest its launch pitch, whatever that component's bearing, where ES2's picks by pitch and bearing together ([small functions](#small-functions)).

Addresses are `ES1DBSIM` image addresses ([the X-32 executable](../formats/x32-executable.md#the-image)); ES2's are DBSIM's. Every function here removes its own arguments, so argument lists are in stack order, the machine first and the other arguments in the reverse of ES2's order ([calling conventions](../formats/compiler.md#calling-conventions)).

## Where the object file starts and ends

The code is `00010d60`–`00015e3f`. It opens with the run of `ConfigPart`'s copies that starts each object file carrying one ([module copies](../formats/compiler.md#vtables)), after the one zero byte that ends [the squad condition's file](damage-readouts.md#where-the-object-file-starts-and-ends): `HeapPtr_DtorMechCopy` (`00010d60`), to which `es2_xref.py` finds no branch or stored pointer; `ConfigPart_DtorMechCopy` (`00010d88`), slot `+0x1c` of `0009192a`; `ConfigPart_GetClassTagMechCopy` (`00010dc7`); and `TSPartBase_DtorMechCopy` (`00010dd0`), slot `+0x1c` of `0009195e`. Two frameless functions with no Ghidra function follow, `Mech_FlushDeletes` (`00010dfc`) and `Mech_ResetMissionGlobals` (`00010e10`), the two the static initializer registers.

The static initializer and the exit routine close it ([where object files meet](../formats/compiler.md#where-object-files-meet-in-the-code)), both frameless:

- **`Mech_RegisterSubsystem` (`00015dfc`)**, the static constructor table's entry `000adbfc`: `RegisterSubsystemLoader` (`00000ac4`)(2, `Mech_ResetMissionGlobals`) and (5, `Mech_FlushDeletes`), then zeroes the word `000af6f4` and `g_MechPool` (`000af68c`). ES2's (`0041bc5c`) registers the same pair at the same phases ([only the short-lived classes are recycled](../../retail/simulation/sim-object-layout.md#only-the-short-lived-classes-are-recycled)) and builds the player's line-of-fire array where ES1's zeroes `000af6f4`.
- **`Mech_StaticDtor` (`00015e28`)**, the exit table's entry `000adca4`: `Mem_Delete` (`000015f8`) of `g_MechPool` when it is set.

Its `RET` at `00015e3c` is followed by three zero bytes and the next run at `00015e40`. No assert in the file names a source path. Its functions are ES2's from `Mech_FlushDeletes` (`0041544c`) to `Mech_SquadOrderLineIndex` (`0041bac8`), in ES2's order, less the functions [the comparison](#what-es2s-file-has-that-this-one-lacks) names, with the class copies after `Mech_Constructor` and `Mech_IsLocallyPiloted` (`000157dc`) added.

## The classes

`Mech_Constructor` stores the table `00091a6a`, the object base's, then the HERC's `MechVtable` (`00091ae6`); `Mech_Dtor` stores `00091ae6`, `00091a6a` and `00091b86` in turn before `AnimObj_Dtor` (`00001f98`)(machine, 0), where ES2's `Mech_Dtor` (`00427127`) counts three class levels and calls `AnimObj_Dtor`. So `00091a6a` is `ACTOR`'s place and `00091b86` `DET_ANIM_OBJ`'s ([two hierarchies, one root](../../retail/simulation/sim-object-layout.md#two-hierarchies-one-root), [the 3Space object classes](object-classes.md)). The file also holds its own copies of `TS_OBJ`'s (`00091ba6`), `MAT_OBJ`'s (`00091bc6`) and `DRAWABLE`'s (`00091be6`) tables for its shadow class, `00091b66`, [below](#the-shadows).

### The HERC's table

Each slot is ES2's at the slot 4 bytes lower ([vtables](../formats/compiler.md#vtables)), up to `+0x6c`:

| Slot | ES1 | ES2 |
|---|---|---|
| `+0x04` | `Mech_Draw` (`00012ac4`) | `+0x00` `Mech_Draw` |
| `+0x08` | `TSObj_GetPositionMechCopy` (`0001185c`), returns the machine + `0x20` | `+0x04` `SimObject_GetPosition` |
| `+0x0c` | `Mech_Dtor` (`00011920`) | `+0x08` `Mech_Dtor` |
| `+0x10` | `TSObj_ReturnZeroMechCopy` (`00011892`) | `+0x0c` `Stub_ReturnZero` |
| `+0x14` | `TSObj_GetRadiusMechCopy` (`0001189c`) | `+0x10` `SimObject_GetShapeRadius` |
| `+0x18`, `+0x1c`, `+0x20` | `Behaviour_DispatchMove`, `Behaviour_DispatchThink`, `Behaviour_DispatchReassess` (`000112b8`, `000112e0`, `00011308`) | `+0x14`–`+0x1c` |
| `+0x24` | `Mech_DirectFireHitTest` (`00013b44`) | `+0x20` |
| `+0x28` | `Mech_GetAimNodeTransform` (`00013204`) | `+0x24` |
| `+0x2c` | `Mech_ReceiveSquadOrder` (`0001a1cc`), outside the file ([receiving a squad order](ai-squadmates.md#receiving-a-squad-order--mech_receivesquadorder-0001a1cc)) | `+0x28` |
| `+0x30` | `Mech_HandleCommand` (`00011050`) | `+0x2c` |
| `+0x34`–`+0x44` | `Mech_GetAimPoint`, `Mech_GetShieldByHeading`, `Mech_GetSpeed`, `Mech_GetTorsoTwistAngle`, `Mech_GetOverallDamage` | `+0x30`–`+0x40` |
| `+0x48`, `+0x4c` | `SimObject_BearingInSensorArc` (`0000d738`), `Mech_AiEnemySighted` (`0000e760`) | `+0x44`, `+0x48` |
| `+0x50`, `+0x54` | `Mech_CompareCombatRating` (`00016968`), `Mech_AiOnTakingFire` (`00019338`), [the AI's](mech-ai.md) | `+0x4c`, `+0x50` |
| `+0x58`, `+0x5c` | `Mech_ComponentNearestAim` (`00015884`, [small functions](#small-functions)), `Mech_ComponentPosition` (`00015990`) | `+0x54`, `+0x58` |
| `+0x60`, `+0x64` | `Mech_GetBodyRadius` (`00010ec8`), `Mech_CreditNeutralisedTarget` (`00010f2c`) | `+0x5c`, `+0x60` |
| `+0x68` | `Mech_AiOnLineOfFireBlocked` (`00017a80`), [the AI's](mech-ai.md#skirting) | `+0x64` |
| `+0x6c` | `SimObject_SetRunIntoMechCopy` (`000118e4`), sets `+0xab` | `+0x68` `SimObject_SetRunInto` |
| `+0x70` | `SimObject_MissileLockState_AlwaysMechCopy` (`000118fa`), `MOV AX,1`, `RET 8` | `+0x6c` `Mech_MissileLockState` |
| `+0x74` | `Mech_MissileLockState` (`00011960`) | — |

The table ends at `+0x74`, followed by two zero dwords and `00091b66`. ES2's slots `+0x70` to `+0x84` (the blast, the damage write, the formation offset, the collision radius and the targeting pod's two component queries) have no slot: ES1 calls its blast, damage write and formation offset directly, where the expansion's table adds the three ([the expansion's table](#the-expansions-table)). The one call through slot `+0x70` a grep of the disassembly finds is at `000077ea`, in `Rocket_Fire` (`00007748`), which passes the firing machine and a missile subtype where ES2's `Rocket_Fire` asks `Mech_MissileLockState` ([the lock state](../../retail/simulation/missile-lock.md#manager0x0a-is-the-lock-state-not-an-ammunition-count)); on a HERC that slot answers 1, and the lock reader sits at `+0x74` ([Open](#open)).

### The other tables

| Table | `+0x04` | `+0x08` | `+0x0c` | `+0x10` | `+0x14` |
|---|---|---|---|---|---|
| `00091a6a`, `ACTOR`'s place | `Shape_DrawAtDetailLevel` (`00002b30`) | `TSObj_GetPositionMechCopy` | `SimObject_DtorMechCopy` (`00011870`) | `TSObj_ReturnZeroMechCopy` | `TSObj_GetRadiusMechCopy`; then to `+0x70` [the object base's slots](sim-object-base.md#the-base-classs-own-functions), 0 at `+0x1c`–`+0x24` and `+0x44`, and this file's `SimObject_SetRunIntoMechCopy` and `SimObject_MissileLockState_AlwaysMechCopy` at `+0x6c` and `+0x70` |
| `00091b86`, `DET_ANIM_OBJ`'s place | `Shape_DrawAtDetailLevel` | the same | `DetAnimObj_DtorMechCopy` (`00011a0c`) | the same | the same |
| `00091b66`, the shadows | `FlatObj_DrawMechCopy` (`00011988`) | the same | `FlatObj_DtorMechCopy` (`000119b8`) | the same | the same |
| `00091ba6`, `TS_OBJ`'s | `TSObj_RenderMechCopy` (`00011a38`) | the same | `TSObj_DtorMechCopy` (`00011a58`) | the same, at `00011894` | the same |
| `00091bc6`, `MAT_OBJ`'s | `SimObject_InstallModelTransform` (`00001854`) | `MatObj_GetPositionMechCopy` (`00011aa0`) | `MatObj_DtorMechCopy` (`00011ab4`) | at `00011894` | `Drawable_GetRadiusMechCopy` (`00011ade`) |
| `00091be6`, `DRAWABLE`'s | 0 | 0 | `Drawable_DtorMechCopy` (`00011ae8`) | at `00011894` | `Drawable_GetRadiusMechCopy` |

The destructors, each (object, flags) and acting only on a non-null object: `SimObject_DtorMechCopy` stores `00091a6a` and `00091b86` and calls `AnimObj_Dtor`(object, 0), and frees nothing whatever the flags; `DetAnimObj_DtorMechCopy` stores `00091b86`, calls `AnimObj_Dtor`(object, 0) and `Mem_Delete`s the object on flags bit 0; `TSObj_DtorMechCopy` stores `00091ba6`, destroys the shape instance at `+0x2e` through its slot `+0x1c` with 3, stores `00091bc6` and `00091be6`, and deletes on bit 0; `MatObj_DtorMechCopy` stores `00091bc6` and `00091be6` and deletes on bit 0; `Drawable_DtorMechCopy` stores `00091be6` and frees nothing. `Mech_Dtor` queues the machine on `g_MechDeleteQueue` (`000af690`) with `ObjectPool_QueueForDelete` on bit 0, where ES2's takes it off the live object list. The getters and `TSObj_RenderMechCopy` are the code of `TSObj_GetPosition`, `TSObj_GetRadius`, `TSObj_ReturnZero`, `TSObj_Render`, `MatObj_GetPosition` and `Drawable_GetRadiusCopy`.

### The expansion's table

**The expansion's HERC table, `MechVtable` (`ES1XDBSIM 00098662`), adds ES2's blast, damage write and formation offset at `+0x74`, `+0x78` and `+0x7c`, and the expansion's HERC code calls those three through them where the base game's calls them directly.** They hold the HERC's own: `Mech_ApplyExplosiveDamage` (`00015898`) through its padding `00015895`, `Mech_ComponentDamageWrite` (`00015084`) and `Mech_ApplyFormationOffset` (`00014cf0`, the base game's) through its padding `00014cee`; `es2_xref.py` finds the hit test (`000159b0`) and the kill credit (`00012b2c`) stored in this table alone, so their calls through these slots reach those three. `Mech_ApplyStartingCondition` (`00014d40`) and `Mech_SpreadImpactDamage` (`00014e9c`) write through `+0x78`, `Mech_AttachToGroup` (`00014f58`) offsets through `+0x7c`, and `Mech_ApplyOutnumberedDamage` (`00017abc`) counts a base by its type record's `+0x42`, the expansion's place for `+0x34` ([the expansion's structures](structures.md#the-expansions-structures)); each is otherwise the base game's. Addresses in this paragraph are `ES1XDBSIM`'s.

## The fields

The fields the object base and the mission groups share are in [the object fields](mission-groups.md#the-object-fields). The HERC's own, as this file uses them:

| ES1 | ES2 | Field |
|---|---|---|
| `+0x8d` | `+0x93` | the throttle changed, so the cockpit's gauge follows |
| `+0x8e` | `+0x94` | skip the combat-rating update; a hit that reaches the shields clears it |
| `+0x90` | `+0x96` | the radar, on or off |
| `+0x95`, `+0x96`, `+0x97` | `+0x9b`, `+0x9c`, `+0x9d` | the lock lamp, the ECM spoof, the target just changed |
| `+0x9b` | `+0xa1` | jamming |
| `+0x9d` | `+0xa3` | the player's machine |
| `+0x9f` | `+0xa5` | disarmed |
| `+0xa2`, `+0xa3` | `+0xa8`, `+0xa9` | the two leg grades, which cut speed ([the speed](mech-locomotion.md#the-speed)) |
| `+0xa4`, `+0xa5` | `+0xaa`, `+0xab` | the two reactor grades |
| `+0xa8` | `+0xae` | the unstick direction |
| `+0xaa` | `+0xb0` | the shields message has been posted |
| `+0xab` | `+0xb1` | something ran into it |
| `+0xae` | `+0xb4` | collapsed |
| `+0x15c`, `+0x15e` | `+0x1a2`, `+0x1a4` | how many objects hold it as their target; its own target |
| `+0x162` | `+0x1a8` | the target class, 0 for a HERC |
| `+0x16c`, `+0x170` | `+0x1b2`, `+0x1b6` | the two actions; the second fires when it goes out of the fight |
| `+0x18c`, `+0x190` | `+0x1f6`, `+0x1fa` | the `.COL` model and the `.DMG` table |
| `+0x1b8` | `+0x222` | the shields ([the shields](shields-and-behaviour-states.md#the-shields)) |
| `+0x1c0`, `+0x1c4`, `+0x1c8` | `+0x22c`, `+0x230`, `+0x234` | the locomotion, twist and pitch threads |
| `+0x1cc`, `+0x1d0` | `+0x238`, `+0x23c` | the shadows and their count |
| `+0x1d2` | `+0x23e` | the standing squad order |
| `+0x1e8` | `+0x254` | the unstick side, ±5000 |
| `+0x1ee`, `+0x1f1`, `+0x1f4`, `+0x1fa` | `+0x258`, `+0x25b`, `+0x25e`, `+0x264` | the lock countdowns of missile subtypes 0, 1, 2 and 4, five 3-byte records from `+0x1ee` |
| `+0x1fd`, `+0x200` | `+0x267`, `+0x26a` | the ECM roll and radar silence countdowns |
| `+0x203`, `+0x208`, `+0x20d`, `+0x212` | `+0x26d`, `+0x272`, `+0x277`, `+0x27c` | the four long countdowns: unstick, retarget, friendly-fire complaint, under fire |
| `+0x217`, `+0x21b`, `+0x21e` | `+0x281`, `+0x285`, `+0x288` | the damage from the player's side, the damage window, the damage taken |
| `+0x222`, `+0x224`, `+0x226`, `+0x228` | `+0x28c`, `+0x28e`, `+0x290`, `+0x292` | turn rate, speed, throttle, energy pool |
| `+0x22a`, `+0x22c`, `+0x22e`, `+0x230` | `+0x294`, `+0x296`, `+0x298`, `+0x29a` | twist rate, pitch rate, twist, pitch |
| `+0x236` | `+0x2a0` | the playback rate || `+0x24a`–`+0x24e` | `+0x2b4`–`+0x2b8` | the footfall latches, `+0x24e` the death sequence's ([footfalls](mech-locomotion.md#shadows-and-footfalls--mech_placelegsonground-000144dc)) |

## Construction

**`Mech_Constructor` (`00011330`)**, (machine, type), ES2's (`00415bb0`, [where the base ends](../../retail/simulation/sim-object-layout.md#where-the-base-ends--0x1f2)):

1. takes the machine from `g_MechPool` when it is null, returning 0 when that gives none, and runs `SimObjectBase_ConstructWithDetailTable` (`00002ac8`, [the constructors](object-classes.md#the-constructors))(machine, the type record's `+0xc6`, its LOD table);
2. stores `00091a6a`, the target class `0xffff`, `+0x92` and `+0xa1` set ([the command screen's mark](sim-object-base.md#the-live-object-list), [the scanner's](mfd-scanner.md#the-contacts)), `ObjectList_Add` (`0000db10`), both actions 0 and `+0x174`, the out-of-action report's flag number, `0xffff` (`0001142a`), leaving the operation `+0x176`, which the report reads only for a flag number that is not negative ([the out-of-action report](sim-object-base.md#the-out-of-action-report--mech_reportoutofaction-0000d77c));
3. `Component_AllocDamageArrays` (`00009b8c`)(`+0x19c`, `0x15`, `0x1c`), the damage header with 21 internals and 28 components where ES2's has 22 and 29 ([the damage header](../formats/dmg-damage-file.md#the-damage-header));
4. the five lock countdowns at `+0x1ee` through `__vec_ctor` with `MechLockTimer_ElementCtor` (`00011904`), which allocates 3 bytes when given none;
5. stores `MechVtable`, the word 7 at `+0`, the type record (`0x1c4` bytes) at `+0x188`; zeroes the turn rate, speed, throttle, twist and pitch rates and angles; sets the energy pool to 10000; the target class 0;
6. `Shield_Init` (`0000fabc`)(`+0x1b8`, the record's `+0xc0`);
7. the locomotion thread on the record's `+0x12` at `+0x1c0` through `ShapeInst_AddThread` (`00001f48`, [threads](object-classes.md#animation-threads-and-root-motion)), where ES2's skips a negative sequence; the machine marked worth no salvage (`+0xad`) when the record's `+0x54` is 0; the word `+6` zeroed in the two entries the record's `+0x12` and `+0x14` index in the pointer array at `+6` of the shape's `+0x2a`, as ES2's does; and the twist and pitch threads at `+0x1c4` and `+0x1c8` for a sequence that is not negative ([three threads per machine](../../retail/simulation/torso-aim.md#three-threads-per-machine));
8. one shadow per byte of the record's list at `+0x72` up to the first negative one ([the shadows](#the-shadows));
9. the behavior state `deciding`, or `player` when `+0x9d` is set ([the HERC's state table](shields-and-behaviour-states.md#the-hercs-state-table)); the second pass sets the player's `+0x9d` only after this constructor returns ([the second pass](../formats/script-dat.md#the-second-pass)), so the player's machine, whose slot holds 0 there (below), is built in `deciding` and takes `player` from `deciding`'s reassess, `Mech_AiSelectBehaviour`, on its first tick;
10. loads `dmg\<name>` into `+0x190` with `Damage_LoadMechDmgFile` (`00009a2c`) and `col\<name>` into `+0x18c` with `Collision_RegisterObject` (`00009580`), the name being `g_MechTypeNames` (`000bc440`) at the record's `+0x6c`, and binds them with `Component_LinkMaxRefData` (`00009c28`)(`+0x19c`, model, table, machine);
11. clears the footfall latches `+0x24a`–`+0x24d` and sets `+0x24e`.

**A new machine's other fields are 0, its radar off among them.** The first pass makes `g_MechPool` each mission with `Pool_Init` ([reading](../formats/script-dat.md#reading), step 6), which takes the slots' block from `Mem_New` and does not clear it, where ES2's `Pool_Init` (`004719cc`) does; through a mission's load the heap is on, so `Mem_New` allocates with `Memory_Alloc`, which zero-fills the payload ([the heap](memory.md#the-heap)). `Pool_LinkFreeList` keeps its links in the 8 bytes before each slot and `Pool_Alloc` leaves the rest as it was, so a slot the second pass takes fresh from the block holds zeros, and a field the construction does not write is 0 when `Mech_Constructor` returns: `+0x9d` when step 9 tests it, and the radar `+0x90`. The writes of 1 to an object's `+0x90` that `es2_fieldscan.py --binary ES1DBSIM 90 --writes-only` finds are `Mech_ToggleRadarMode`'s flip, the AI's (`Ai_UpdateWeaponsFree`, `Mech_AiCombatReassess`, `Mech_BehaviourTravelThink`, `Mech_BehaviourGuardThink`, `Ai_ChooseWeapon`), `Mech_DirectFireHitTest`'s for an AI machine, the structure builder `Base_Construct` (`00003cbc`)'s and `Mech_ReceiveSquadOrder`'s for verb 4, whose two senders found by a grep of the disassembly both skip the cockpit's machine ([receiving a squad order](ai-squadmates.md#receiving-a-squad-order--mech_receivesquadorder-0001a1cc)) ([Open](#open)).

`es2_xref.py` finds one call, from `DBSim_SpawnMissionObjects` (`0001e638`, [the second pass](../formats/script-dat.md#the-second-pass)).

**`Mech_ConfigureLoadout` (`00012c00`)**, (machine, ammunition types, weapon fit), from a block-6 record's `0x46` and `0x2a` or a `data\player.mec` entry's `+0x20` and `+8`: ES2's ([the join](../../retail/simulation/weapon-mounts.md), [a fitted weapon replaces its mount's piece](../../retail/formats/dmg-damage-file.md#a-fitted-weapon-replaces-its-mounts-piece)) up to the occupancy flags. It builds the manager at `+0x198` ([the manager](weapon-mounts.md#the-manager)), runs `SimObject_ApplyRootMotionIfEnabled` (`0000215c`)(machine, 0), and for each fitted mount stamps the hardpoint's node onto the model through the shape's slot `+0x24` and `Shape_StampTransformId`, then puts the template's spheres, piece and internal maximum into the machine's model and table with `Collision_ReplaceClusters` (`000096e8`), `HercPiece_ReplacePieces` (`00009ad4`) and `HercPiece_SetInternalMaxima` (`000099e4`), and binds the anchors with `Collision_CollectComponentAnchors` (`000092e4`) and `HercPiece_BindComponentAnchors` (`00009b28`), each ES2's ([the loadout's join](../formats/dmg-damage-file.md#the-loadouts-join)). It clears the occupancy flag of each of the 28 components whose piece lists no internal. ES2's then files the pods and sizes the shields and the reactor; ES1's stops there. `es2_xref.py` finds one call, from `DBSim_SpawnMissionObjects`, and three dword occurrences of the address in data, at `00096bcb`, `00096be3` and `000ad900` ([Open](#open)).

**`Shape_StampTransformId` (`00012b58`)**, (node id, part): ES2's (`00417530`, [the hardpoint's node](../../retail/simulation/weapon-mounts.md)), the class tag read through slot `+4` where ES2's reads slot 0, and dispatched by `REPNE SCASD` over the ten dwords at `00091c04` with their targets after them. Its tags are ES2's and `0x1e0003` and `0x1e0005`, which return, as a tag it does not list does.

**`Mech_ApplyStartingCondition` (`00012f20`)**, (machine, condition), from a block-6 record's `0x60`: ES2's ([starting condition](../../retail/simulation/component-damage.md#starting-condition--mech_applystartingcondition-004178e8)), writing through `Mech_ComponentDamageWrite` directly. **`Mech_SpreadImpactDamage` (`00013078`)**, (machine, odds, damage): ES2's ([spread impact damage](../../retail/simulation/component-damage.md#spread-impact-damage--mech_spreadimpactdamage-00417a04)) over 28 components, the armor from `Component_TotalArmor` (`0000a24c`) ([the readings](component-damage.md#the-readings)). `es2_xref.py` finds three calls: the landing in `Mech_LocomotionTick`, `Mech_ApplyStartingCondition` and `Mech_ApplyOutnumberedDamage`.

**`Mech_AttachToGroup` (`00013124`)**, (machine, member slot, group), from `DBSim_BuildGroupRecord` ([the group record](mission-groups.md#the-group-record)), with the slot the member's ref's place among the group's eight: stores the group at `+0x3f` and the slot at `+0x43`; when the rotation holds the sentinel (`+6` is −32768) it becomes (0, 0, the group's heading `+0xc`) with `+0x2c` cleared; and when the position's Z is negative, which the sentinel's −1 is, the position becomes the group's point `+0x20`, or with none the waypoint `Route_WaypointAt` gives for the group's route cursor, its Z raised by the record's `+0x16`, moved by `Mech_ApplyFormationOffset` (`00012ed0`, [formation offsets](../formats/formations-dat.md)). ES2's (`00417aa8`) tests Z for −32768, takes the ground height and lifts a flyer.

### The subsystem

- **`Mech_ResetMissionGlobals` (`00010e10`)**, phase 2: `Mech_DrawEnabled` (`000bc428`) = 1, and the developer keys' steps `DevKeys_MoveStep` (`000af6f6`) and `DevKeys_TurnStep` (`000af6f8`) from the words `00091996` and `000919aa`, both 2000. ES2's (`00415464`).
- **`Mech_FlushDeletes` (`00010dfc`)**, phase 5: `ObjectPool_FlushDeleteQueue` (`00063784`)(`g_MechDeleteQueue`, `g_MechPool`). ES2's (`0041544c`).

## The shadows

**A HERC's shadows are drawn flat at height 0, the ground's level in ES1, where ES2's lie on the terrain.** The constructor builds each from the pool `FlatObj_LoadResources` (`00006cf8`) makes, `g_FlatObjPool` (`000af044`), with `TSObj_Ctor` (`00001b04`) on the root of the flat shape set (`g_FlatShapes`, `000bc1d8`) the list's byte names, the table `00091b66`, and Z −100000. It tests the allocation only around the construction, as ES2's spawners do ([the class](../../retail/simulation/ground-shapes.md#the-class)): with the pool's 150 elements in use it keeps the null in the shadow list `+0x1cc` and writes the Z through it. `Mech_PlaceLegsOnGround` moves them ([shadows and footfalls](mech-locomotion.md#shadows-and-footfalls--mech_placelegsonground-000144dc)), as ES2's does ([a HERC's shadows](../../retail/simulation/ground-shapes.md#a-hercs-shadows)).

- **`FlatObj_DrawMechCopy` (`00011988`)**, (shadow): sets the shadow's Z (`+0x28`) to 0, `SimObject_InstallModelTransform`, and draws the shape instance at `+0x2e` through its slot `+0x20`. ES2's `FlatObj_Draw` (`0040991c`) conforms the shadow to the terrain first.
- **`FlatObj_DtorMechCopy` (`000119b8`)**, (shadow, flags): stores `00091b66` and `00091ba6`, destroys the shape instance through its slot `+0x1c` with 3, stores `00091bc6` and `00091be6`, and on flags bit 0 queues the shadow on `g_FlatObjDeleteQueue` (`000af048`) with `ObjectPool_QueueForDelete`.

## Movement

The throttle, the control law and gait machine, obstacle avoidance, the move and its root motion, collision and the footfalls, this file's `Mech_ApplyThrottleInput`, `Mech_AiObstacleAvoidance`, `Mech_LocomotionTick`, `Mech_IntegrateMotion`, `Mech_CollisionTest`, `Mech_PlaceLegsOnGround` and `Mech_MovementTick`, are [the HERC's movement](mech-locomotion.md).

## The turret

**`Mech_TorsoTwistTick` (`000149ac`)**, (machine, axis), and **`Mech_TorsoPitchTick` (`00014ba0`)**, (machine, range, axis), are ES2's ticks ([the tick](../../retail/simulation/torso-aim.md#the-tick)) on `+0x22a`/`+0x22e` with the thread `+0x1c4`, and `+0x22c`/`+0x230` with `+0x1c8`, without the snap-to-target: neither takes a target or the flag. The pitch tick does ES2's gun convergence itself ([gun convergence](../../retail/simulation/weapon-firing.md#gun-convergence--mech_convergegunsonrange-0041a74c)) with no gates: for each mount, the range 0 clears `+0x24`–`+0x29`, otherwise `Math_EulerToward` from the mount's `WeaponMount_MuzzleOffset` less the record's `+0x66` in Z to (0, range, 0) fills them. `es2_xref.py` finds three calls of each, from `Mech_CenterTorsoTick` (`000186f8`), `Cockpit_TargetAnglesFromCameraBone` (`00018b78`) ([the AI's weapons](ai-weapons.md)) and `0005a0c0`.

**`Mech_TorsoTwistServoSound` (`00014afc`)** and **`Mech_TorsoPitchServoSound` (`00014dc4`)**, (machine, axis), run at the end of each tick for the player's machine, test what ES2's helpers test ([the servo-sound helpers](../../retail/simulation/torso-aim.md#the-servo-sound-helpers)) and act on it: with the latch clear, the axis past `0xc0` and the angle moved since the last call, they play sound `0x21` and set the latch when `Sound_IsPlaying`(`0x21`) (`0004e05c`, [playing a row](sound-catalog.md#playing-a-row)) answers 0, and do neither while `0x21` plays, as when the other axis's helper started it; with the latch set and the axis 0 or the angle still, they stop `0x21` and clear it. Their latches and last angles are `00091c54`/`00091c56` and `00091c58`/`00091c5a`.

### The expansion's turret

**The expansion's turret stops exactly on centre and on the point it tracks, as ES2's does.** Addresses in this section are `ES1XDBSIM`'s. Its **`Mech_TorsoTwistTick` (`000168c0`)**, (machine, snap, target, axis), and **`Mech_TorsoPitchTick` (`00016b04`)**, (machine, snap, target, range, axis), are the base game's with ES2's snap-to-target ([snap-to-target](../../retail/simulation/torso-aim.md#snap-to-target)) after the clamp and before the seek: with the snap not 0, an angle that has crossed the target becomes the target and its rate 0. The test is strict on both sides, (`int16`)(new − target) above 0 with (`int16`)(old − target) below 0 or the other way about, where ES2's takes a new angle equal to the target too, so an angle that comes to rest exactly on the target keeps its rate. **`Mech_CenterTorsoTick` (`0001a7b0`)** passes the snap 1 and the target 0 to both, as ES2's does; `Cockpit_TargetAnglesFromCameraBone` (`0001ac40`) the snap 1 and the angles it aims for ([the expansion's fire decision](ai-weapons.md#the-expansions-fire-decision)); and the player's input poll `Sim_PollPlayerInput` (`00060450`) the snap 0.

**Its pose still moves in whole animation ticks.** Both ticks seek with the base game's statements: the angle shifted right by 2 goes to `AnimThread_SeekToPosition` (`00069b2c`), which rounds it to the nearest tick of the sequence with `Math_Q14Multiply` (`000663b0`) and keeps no remainder ([a seek's rounding](../rendering/dts-node-posing.md#differences-from-es2)), so a turret aimed slowly steps as the base game's does.

## Hits and damage

The hit test, the blast, the damage write and what the attacker is told, this file's `Mech_DirectFireHitTest`, `Mech_ApplyExplosiveDamage`, `Mech_ComponentDamageWrite` and `Mech_CreditNeutralisedTarget`, are [the HERC's hits and damage](mech-damage.md).

## The systems

The per-tick systems update, with its energy, countdowns, ECM and missile lock, and the lock tone, this file's `Mech_PerTickSystemsUpdate` and `Mech_LockTonePlay`, are [the HERC's systems](mech-systems.md).

## The cockpit

**`Player_PerFrameCockpitUpdate` (`000155a8`)**, (machine), from `Sim_RenderFrame` (`00059c08`) and `Sim_StartMission` (`0005a9dc`), ES2's (`0041b130`) with the target's selection coming from the gunsight:

1. the energy meter at the cockpit's `+0x1e1` through `EnergyMeter_SetValue` (`00039b78`, [the energy meter](cockpit-energy-shields.md)) with (pool << 10) / 10000 in `000af6fc`; `Shield_BalanceInputRead` (`0000fbb4`); `WeaponMounts_PerFrameUpdate` (`0000cf78`, [the per-frame pass](weapon-mounts.md#the-per-frame-pass--weaponmounts_perframeupdate-0000cf78)) with the distance to the target, always from the machine, where ES2's measures from the viewed object in the external view;
2. the throttle exchange with the gauge at `+0x1ed` through `ThrottleGauge_GetValues` (`0003b250`) and `ThrottleGauge_SetValues` (`0003b200`) ([the exchange](cockpit-throttle-gauge.md#the-exchange-with-the-throttle)), ES2's less the flyer's throttle;
3. the gunsight's state block (`Gunsight_GetStateBlock` at `+0x1f1`, [the gunsight](cockpit-gunsight-hud.md)): the pitch at offset 4, and unless the machine is immobilized the heading and the twist at 0 and 2. When the block's target, the dword at offset 6, is not the machine's `+0x15e`, it clears `+0x95`, takes 1 from the old target's holders' count `+0x15c` when there is an old target, makes the block's the machine's target, adds 1 to its count when it is not null, and sets `+0x97`, and when the new target is none and TRACK's latch (manager `+0x14`) is set, sets `g_CenterTurretMode` (`000b5ba4`) at once. ES2's takes the selection from the cockpit, resets the Targeting Pod's lock and waits `0x1194` before centering;
4. the lamp `+0x95` at offset `0x25`, and `Gunsight_SetValues`. ES2's then resolves the target's aim point for the cockpit's target block; ES1's does not.

### The expansion's cockpit update

**`Player_PerFrameCockpitUpdate` (`ES1XDBSIM 000175dc`)** is the base game's but for step 1's distance: with the spectator flag `Sim_SpectatorFlag` (`0009ded8`) set and the machine `LocalPlayerMech` (`000bd5ea`), it is measured from the watched object `000c565e` rather than from the machine, ES2's test of the viewed object ([the expansion's mounts](weapon-mount-classes.md#the-expansions-mounts)).

**`Mech_HandleCommand` (`00011050`)**, slot `+0x30`, (machine, code): offers the code to `WeaponMounts_HandleCommand` (`0000d4b4`) with the manager of `PlayerMech` (`000bc42a`) first, returning 1 when it takes it; otherwise it finds the code among the 19 dwords at `000919d0` by `REPNE SCASD`, returns 0 for any other, and returns 1 after:

| Code | Action |
|---|---|
| `0x4c` | `PlayerMech`'s throttle zeroed and `+0x8d` set |
| `0x619` | `Mech_ApplyOutnumberedDamage`(`PlayerMech`) |
| `0x602`–`0x60a` | the move and turn steps from the `int16` tables at `00091990` and `000919a4`, read as `00090d8c` and `00090da0` plus twice the code |
| `0x24d`, `0x24b`, `0x248`, `0x250` | the machine moved by the move step along +X, −X, +Y and −Y of its own frame |
| `0x44b`, `0x44d` | the heading turned by ± the turn step, `+0x2c` cleared |
| `0x1a`, `0x1b` | `Shield_BalanceAdjust` (`0000fae4`)(`PlayerMech` `+0x1b8`, the code is `0x1b`) |

ES2's ([the developer keys](../../retail/command-line.md#-sprunknown-the-developer-keys)) gates the movement and step codes on the developer keys' switch, presses the shield gauge's child for `0x1a`/`0x1b` ([the shield-balance rocker](../../retail/simulation/cockpit-input.md#8-worked-example-the-shield-balance-rocker)), and has no `0x619`.

**`Mech_ToggleRadarMode` (`000157f4`)**, (machine): flips the radar `+0x90` when the machine's `+0x9d` is set, the locally piloted machine, and then, flipped or not, plays `0x1b` with the radar off or `0x1a` with it on. ES2's (`0041b468`) also posts the radar message. `es2_xref.py` finds two calls, `CockpitWidgets_HandleCommand`'s `R` ([the panel's keys](cockpit-panel.md)) and `MfdButton_OnClick` (`0003a46c`), the MFD's `MODE` button on the SCANNER screen ([the display's clicks and keys](mfd-display.md#clicks-and-keys)).

## Small functions

- **`Mech_GetTorsoTwistAngle` (`00010e34`)** returns `+0x22e`; **`Mech_GetSpeed` (`00010e48`)** Q10(2000, `+0x224`), with no flyer branch; **`Mech_GetShieldByHeading` (`00010e6c`)**, (machine, bearing), the front `+0x1b8` within ±`0x4000` and the rear `+0x1ba` otherwise; **`Mech_GetOverallDamage` (`00010eb0`)** `Component_ReadOverallDamage` (`0000a07c`) of `+0x19c`; **`Mech_GetBodyRadius` (`00010ec8`)** the record's `+0x70`; **`Mech_GetAimPoint` (`00010ee0`)**, (machine, orbit, eye), ES2's two triples from the record's `+0x64`–`+0x6a`. Each is ES2's.
- **`Behaviour_DispatchMove`, `Behaviour_DispatchThink` and `Behaviour_DispatchReassess` (`000112b8`, `000112e0`, `00011308`)** call the move `+0x1c`, think `+0x18` and reassess `+0x20` pointer of the descriptor at `+0x47` with the machine, or answer 0 for a null one, where ES2's call member-function triples.
- **`Mech_MissileLockState` (`00011960`)**, (machine, subtype): the manager's `int16` at `+6` + 2 × subtype, ES2's at `+0xa`.
- **`Mech_GetAimNodeTransform` (`00013204`)**: the 32-byte entry of the shape instance's node array (`+0x16`) at the node index (`+4`) of the record's `+0xc` part, found through the shape's slot `+0x24`, or 0 when the shape has no such part, where ES2's (`00417b98`) answers its fallback transform, as it does for a negative index.
- **`Mech_Draw` (`00012ac4`)**: while `Mech_DrawEnabled` is set, `Mech_SpliceHardpointShapes` (`00002654`)(the root's `CONNECT_INFO` entry, the record's `+0xd4` parts, the manager) for each of the record's roots (`+0xce`, `+0xd2`, [the type record in memory](../formats/chassis-dat.md#the-type-record-in-memory)), then `Shape_DrawAtDetailLevel` (`00002b30`)(machine), ES2's ([drawing](object-classes.md#drawing)).
- **`Mech_ComponentNearestAim` (`00015884`)**, slot `+0x58`, (machine, pose), the pose a missile's angles `+6` ([launching](rockets.md#launching--rocket_fire-00007748)): **a HERC's missile steers at the component nearest its launch pitch, whatever the component's bearing**, where ES2's weighs the pitch and the heading together ([ES2's pick](../../retail/simulation/rockets.md#spawning--rocket_fire-0040a9c4)). For each of the 28 components whose occupancy flag (an `int16` of the array at `+0x1a4`) is not 0, it places the component with slot `+0x5c` and takes `Math_EulerToward` (`00063d2c`) from the pose's `+0x1a` to it, whose element 0 is the pitch, element 1 always 0 and element 2 the heading. It subtracts the pose's three `int16` from the three elements as `int16`, and sums the absolutes of elements 0 and 1, −32768 counted as 32767; element 2 less the heading is computed and not read. So the sum is the pitch's difference plus the absolute of the pose's element 1, the same for every component. The least sum below `0x1000000` wins, the first of equals kept, and the function returns its index in `AX`, or −1 with no component. ES2's sums elements 0 and 2 over 29. **`Mech_ComponentPosition` (`00015990`)**, (machine, out, component), is ES2's ([where a component stands](../../retail/simulation/damage-system.md#where-a-component-stands--the-0x58-slot)) without the null-point test: it always transforms the piece's point, through the part's node when the part id is above 0 and the shape has the part, and through the machine's frame alone otherwise.
- **`Mech_ApplyOutnumberedDamage` (`00015a5c`)**, (machine), is ES2's ([the poll](../../retail/simulation/mission-objectives.md#the-poll--mission_pollstatus-004131ac)) on ES1's fields: `Mission_IsClearOfThreats` (`0000f744`) first; mechs, flyers and bases neither disarmed, immobilized nor destroyed and whose group holds no action, within 45000, 50000 and 35000, the HERC's record `+0x54` or 500, a base only when its record's `+0x34` is not 0; split by the group's side byte `+0x14`; then ES2's 600 and 400 with `Mech_SpreadImpactDamage`(machine, `0x40`, `0x40`). `es2_xref.py` finds two calls, from `Group_ApplyOutnumberedDamage` (`0001d4d0`, [going out of the fight](mission-groups.md#going-out-of-the-fight)) and from `Mech_HandleCommand` through the padding entry `00015a5a`.
- **`Mech_SquadOrderLineIndex` (`00015d70`)**, (machine): ES2's ([descriptor `+0x3c`](../../retail/simulation/ai-dispatch.md#descriptor-layout--0x3e-bytes)) on ES1's offsets, the `STRINGS0` group 34 entry a comm box's order line shows: the `int16` `+0x24` of the behaviour descriptor `+0x47` points to, which the standing squad verb `+0x1d2` replaces, 1 by 1 (`TRAVEL`), 2 by 2 (`PATROL`) and 3 or 6 by 4 (`GUARD`), when the machine is neither immobilized (`+0x9e`) nor destroyed (`+0x93`), the line is not 5 (`FLEE`) and the descriptor's own byte `+9` is clear, the flag byte 1 of its flags from `+8` ([ES2's flag bits](../../retail/simulation/ai-dispatch.md#the-flag-bits)), a committed machine's ([the combat reassess](mech-ai.md#the-combat-reassess--mech_aicombatreassess-00016e04)). Any other verb keeps the descriptor's line. `es2_xref.py` finds one call, from `HddGauge_PaintIdle` (`0003df60`), a comm box's order line ([the three paints](hdd-comm-boxes.md#the-three-paints)).
- **`Mech_IsLocallyPiloted` (`000157dc`)** returns the byte `+0x9d`, signed; `es2_xref.py` finds no branch or stored pointer to it ([Open](#open)).
- **`MechLockTimer_ElementCtor` (`00011904`)** returns its argument, allocating 3 bytes when it is null.

## What ES2's file has that this one lacks

ES2's `Mech_ComponentPresent`, `Mech_NextTargetableComponent`, `Mech_GetCollisionRadius`, `Mech_PlayerFireTick`, `Mech_ApplyTerrainSlopeToSpeed`, `Mech_ComputeShieldCapacity`, `Mech_ComputeReactorRate`, `Razor_MovementTick`, `Mech_ConvergeGunsOnRange` (inlined in the pitch tick), `Player_ResolveTargetAimPoint`, `Mech_GetDisplaySpeedKph` and `Razor_ApplyFlightInput` have no counterpart in this file. The base game's `Sim_PollPlayerInput` calls `WeaponMounts_FireTrigger` itself ([the player's controls](main-loop.md#the-players-controls--sim_pollplayerinput-0005a0c0)), and its avoidance reads no line of fire ([obstacle avoidance](mech-locomotion.md#obstacle-avoidance--mech_aiobstacleavoidance-00011c80)); the expansion's file has `Mech_PlayerFireTick` ([the expansion's avoidance](mech-locomotion.md#the-expansions-avoidance)).

## Functions

| ES1 | Address | ES2 |
|---|---|---|
| `HeapPtr_DtorMechCopy`, `ConfigPart_DtorMechCopy`, `ConfigPart_GetClassTagMechCopy`, `TSPartBase_DtorMechCopy` | `00010d60`, `00010d88`, `00010dc7`, `00010dd0` | the run ([where the file starts](#where-the-object-file-starts-and-ends)) |
| `Mech_FlushDeletes`, `Mech_ResetMissionGlobals` | `00010dfc`, `00010e10` | `0041544c`, `00415464` |
| `Mech_GetTorsoTwistAngle`, `Mech_GetSpeed`, `Mech_GetShieldByHeading`, `Mech_GetOverallDamage`, `Mech_GetBodyRadius`, `Mech_GetAimPoint` | `00010e34`, `00010e48`, `00010e6c`, `00010eb0`, `00010ec8`, `00010ee0` | `00415488`, `00415498`, `004154d0`, `00415504`, `00415518`, `004155c4` |
| `Mech_CreditNeutralisedTarget`, `Mech_HandleCommand` | `00010f2c`, `00011050` | `00415710`, `004157c8` |
| `Behaviour_DispatchMove`, `Behaviour_DispatchThink`, `Behaviour_DispatchReassess` | `000112b8`, `000112e0`, `00011308` | `00415afc`, `00415b38`, `00415b74` |
| `Mech_Constructor` | `00011330` | `00415bb0` |
| `TSObj_GetPositionMechCopy`, `SimObject_DtorMechCopy`, `TSObj_ReturnZeroMechCopy`, `TSObj_GetRadiusMechCopy` | `0001185c`, `00011870`, `00011892`, `0001189c` | `SimObject_GetPosition`, —, `Stub_ReturnZero`, `SimObject_GetShapeRadius` |
| `SimObject_SetRunIntoMechCopy`, `SimObject_MissileLockState_AlwaysMechCopy`, `MechLockTimer_ElementCtor`, `Mech_Dtor`, `Mech_MissileLockState` | `000118e4`, `000118fa`, `00011904`, `00011920`, `00011960` | `0042200c`, `00411b04`, —, `00427127`, `004155ac` |
| `FlatObj_DrawMechCopy`, `FlatObj_DtorMechCopy`, `DetAnimObj_DtorMechCopy` | `00011988`, `000119b8`, `00011a0c` | `0040991c`, `0041bd46`, — |
| `TSObj_RenderMechCopy`, `TSObj_DtorMechCopy`, `MatObj_GetPositionMechCopy`, `MatObj_DtorMechCopy`, `Drawable_GetRadiusMechCopy`, `Drawable_DtorMechCopy` | `00011a38`, `00011a58`, `00011aa0`, `00011ab4`, `00011ade`, `00011ae8` | — |
| `Mech_ApplyThrottleInput`, `Mech_AiObstacleAvoidance`, `Mech_LocomotionTick` | `00011afc`, `00011c80`, `00012038` | `004160dc`, `00416274`, `00416a04` |
| `Mech_Draw`, `Shape_StampTransformId`, `Mech_ConfigureLoadout`, `Mech_ApplyFormationOffset` | `00012ac4`, `00012b58`, `00012c00`, `00012ed0` | `004174c8`, `00417530`, `004175dc`, `00417898` |
| `Mech_ApplyStartingCondition`, `Mech_SpreadImpactDamage`, `Mech_AttachToGroup`, `Mech_GetAimNodeTransform` | `00012f20`, `00013078`, `00013124`, `00013204` | `004178e8`, `00417a04`, `00417aa8`, `00417b98` |
| `Mech_ComponentDamageWrite`, `Mech_ApplyExplosiveDamage`, `Mech_DirectFireHitTest`, `Mech_SalvageValue` | `00013250`, `00013a7c`, `00013b44`, `00014034` | `00417de4`, `004187d0`, `00418ba8` with `004188c8`, `00418e60` |
| `Mech_IntegrateMotion`, `Mech_CollisionTest`, `Mech_PlaceLegsOnGround`, `Mech_MovementTick` | `00014148`, `00014174`, `000144dc`, `00014844` | `00418f40`, `00418f74`, `004195c8`, `0041a360` |
| `Mech_TorsoTwistTick`, `Mech_TorsoTwistServoSound`, `Mech_TorsoPitchTick`, `Mech_TorsoPitchServoSound` | `000149ac`, `00014afc`, `00014ba0`, `00014dc4` | `0041a550`, `0041a6d0`, `0041a808` with `0041a74c`, `0041a994` |
| `Mech_IsEcmSwitchedOn`, `Mech_GetEcmPodSwitch`, `Mech_PerTickSystemsUpdate`, `Mech_LockTonePlay` | `00014e68`, `00014eb4`, `00014ee0`, `0001552c` | `0041aa10`, `0041aa44`, `0041aa5c`, `0041b0bc` |
| `Player_PerFrameCockpitUpdate`, `Mech_IsLocallyPiloted`, `Mech_ToggleRadarMode`, `Mech_ReadDamageReadouts`, `Mech_ReadEntryDamage` | `000155a8`, `000157dc`, `000157f4`, `0001583c`, `00015868` | `0041b130`, —, `0041b468`, `0041b4ec`, `0041b514` |
| `Mech_ComponentNearestAim`, `Mech_ComponentPosition`, `Mech_ApplyOutnumberedDamage`, `Mech_SquadOrderLineIndex` | `00015884`, `00015990`, `00015a5c`, `00015d70` | `0041b534`, `0041b60c`, `0041b804`, `0041bac8` |
| `Mech_RegisterSubsystem`, `Mech_StaticDtor` | `00015dfc`, `00015e28` | `0041bc5c`, — |

The movement functions ([movement](mech-locomotion.md)), `Mech_ApplyFormationOffset`, `Mech_SalvageValue` ([what the results read](mission-groups.md#what-the-results-read)), `Mech_IsEcmSwitchedOn`, `Mech_GetEcmPodSwitch` ([the ECM](weapon-mount-classes.md#the-ecm)), `Mech_ReadDamageReadouts` and `Mech_ReadEntryDamage` ([the readouts](damage-readouts.md)), the damage functions ([hits and damage](mech-damage.md)) and `Mech_PerTickSystemsUpdate` and `Mech_LockTonePlay` ([the systems](mech-systems.md)) are described where they are linked.

## Globals

| | Address |
|---|---|
| `MechVtable` | `00091ae6` |
| `FlatObjVtableMechCopy`, the shadows' table | `00091b66` |
| `Mech_HandleCommandCodes`, 19 codes and their targets | `000919d0` |
| `Shape_StampTransformIdTags`, ten tags and their targets | `00091c04` |
| `ThrottleLeverMode`, `int16`, 0 in the image, set by preferences option 10 and `Ctrl+1` ([the throttle](mech-locomotion.md#the-throttle--mech_applythrottleinput-00011afc)) | `000919ce` |
| `Mech_DrawEnabled`, `int16` | `000bc428` |
| `DevKeys_MoveStep`, `DevKeys_TurnStep`, `int16` | `000af6f6`, `000af6f8` |
| `g_MechDeleteQueue` | `000af690` |
| `EnergyMeter_Value`, the meter's reading | `000af6fc` |
| `g_CenterTurretMode` | `000b5ba4` |
| `TwistServo_Latch`, `TwistServo_LastAngle`, `PitchServo_Latch`, `PitchServo_LastAngle` | `00091c54`, `00091c56`, `00091c58`, `00091c5a` |
| `LockTone_PhaseSounded`, `LockTone_WasLocked` | `00091c5c`, `00091c5d` |

## Open

- **Open:** what reads slot `+0x74`, `Mech_MissileLockState`: a grep of the disassembly for calls through `+0x74` finds none. The missile launch asks slot `+0x70` instead, which answers 1 on a HERC, so a HERC's missile takes its machine's selected target whether or not the launcher has lock ([launching](rockets.md#launching--rocket_fire-00007748)). A retail check: fire a missile at a HERC the moment it is selected and see whether the missile homes.
- **Open:** the dword occurrences of `Mech_ConfigureLoadout`'s address at `00096bcb`, `00096be3` and `000ad900`, of `FlatObj_DrawMechCopy`'s padding at `0006cec9`, of `Drawable_DtorMechCopy`'s at `0003680f` and of `Mech_ComponentNearestAim`'s at `000035f4` and `0003fa4d`, which may be instruction bytes rather than pointers; the one at `0005a308` is the displacement of a `JE` in `Sim_PollPlayerInput`.
- **Open:** what reaches `HeapPtr_DtorMechCopy` and `Mech_IsLocallyPiloted`, to which `es2_xref.py` finds no branch or stored pointer.
- **Open:** whether a key or the shell reaches `Mech_HandleCommand`'s codes `0x619` and `0x602`–`0x60a` and the four movement codes.
- **Open:** whether anything but `R` and the SCANNER's `MODE` button turns the player's radar on: whether any of the AI's writers of `+0x90`, `Mech_DirectFireHitTest`'s or a call through slot `+0x2c` that the grep for `CALL [reg+0x2c]` misses runs on the player's machine ([a new machine's fields](#construction)). A retail check: at a mission's start, the SCANNER's legend reads a red `PASS`.
- **Open:** what the word `000af6f4` the static initializer zeroes is.
- **Open:** a positive control in the running game for the done checklist ([when a module is done](../../herculan/plan-es1-support.md#when-a-module-is-done)). Proposed: disable the player's HERC by its legs with the turret twisted well off center; the view swings to where the turret pointed as the machine stops. And with the turret held against its stop under the stick, a servo sound plays, which ES2 never plays.
