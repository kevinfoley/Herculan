# GO.EXE and DBSIM.EXE — data\script.dat and data\mission.var

ES1's shell hands a mission to the simulator in two files, as ES2's does ([ES2's `script.dat`](../../retail/formats/script-dat.md)): `data\script.dat`, the mission's surviving records with the fields the simulator needs, and `data\mission.var`, the campaign flags. The shell writes both when it loads a mission ([loading a mission](msn-mission-file.md#loading-a-mission)) and the simulator reads both when it loads the world. ES1's `script.dat` has nine blocks where ES2's has thirteen, and there is no `data\mission.str`. Addresses are `ES1GO`'s for the writer and `ES1DBSIM`'s for the reader.

## Writing

`WriteScriptDatFile` (`ES1GO 0003445b`) writes to the `FileRWStream` the mission load opened before reading the rows. That stream opens without truncating ([streams](streams.md#the-file-classes)), so a mission shorter than the one written before it leaves that one's tail in the file, as ES2's does.

The header is ten `int16`, the [header words](msn-mission-file.md#header-patches) at `000ab21a`–`000ab22c`, except that offset 4 holds the load's mode (`000aad56`) in place of word 2.

Nine blocks follow, each an `int16` count of the row's surviving records whose GUID is not `-1` and then those records' fields, refs resolved ([the layout](msn-mission-file.md#the-layout)):

| Block | `.MSN` row | Fields, by `.MSN` offset | Bytes |
|---|---|---|---|
| 1 | points | X, Y, Z (`0x0a`–`0x15`) | 12 |
| 2 | headings | `0x08` | 2 |
| 3 | waypoint groups | the waypoint count, then each waypoint | 2 + 2 per waypoint |
| 4 | trigger areas | `0x06`, `0x08`, `0x0a` | 6 |
| 5 | actions | `0x06`, `0x08`, `0x0a`–`0x19`, `0x1a`, `0x1c` | 24 |
| 6 | mechs | `0x08`–`0x69` | 98 |
| 7 | flyers | `0x08`–`0x3f` | 56 |
| 8 | bases | `0x08`–`0x17` | 16 |
| 9 | groups | `0x06`–`0x57` | 82 |

A block record is the listed fields in `.MSN` order, so an offset into it is the `.MSN` offset less the first listed field's: less `0x08` for mechs, flyers and bases, `0x06` for groups, actions and trigger areas, and `0x0a` for points.

`data\mission.var` is the 100 `int16` flags at `ES1GO 000ab244`, 200 bytes, written after the rows are read through a `FileWStream`, which truncates.

## Reading

`DBSim_LoadScriptDat` (`ES1DBSIM 0001d850`) is the world load's first pass:

1. It clears the roster slot arrays: for mechs `000af7b4`, `000af818` and `000af87c`, 100 bytes each; for flyers `000af8e0` and `000af914`, and for bases `000af948`, `000af97c` and `000af9b0`, 50 each.
2. It reads `data\mission.var`'s 200 bytes into `000bc4b8` and sets flag 7 (`000bc4c6`) to 0. The file must open (severity-5 assert, `world.cpp` line `0x8d`).
3. It reads `data\player.mec`, the player's HERCs and pilots ([the simulator's read](career-log-and-player-mec.md#the-simulators-read)).
4. It opens `data\script.dat` (assert at line `0xb2`) and reads the header into `000bc49c` and the nine blocks, with the strides above. It keeps:

| Block | Kept |
|---|---|
| 1 | every point, at `000bc480`, widening `Mission_Box` (`000af7a4`–`000af7b0`) to take each in ([the mission box](../simulation/mission-status.md#the-mission-box)) |
| 2 | every heading, at `000bc484`, as the file's value shifted left 14 into 16 bits |
| 3 | every waypoint group, at `000bc48a`, as its count and a pointer to an array of pointers to its points |
| 4 | every trigger area, resolved by `TriggerArea_Resolve` (`0001cb48`) into a 10-byte record at `000bc490` ([trigger areas](../simulation/mission-groups.md#trigger-areas)) |
| 5 | every action as a 16-byte record at `000bc496`: the type and verb, the number of area refs before the first negative one with a pointer to those areas, and the two words from `.MSN` `0x1a` and `0x1c` at `+0xc` and `+0xe`, the flag and operation the action [writes](../simulation/mission-groups.md#actions) |
| 6, 7, 8 | the type of each record, from block offsets `0x28`, `0x2c` and `0` (`.MSN` `0x30`, `0x34` and `0x08`) |
| 9 | from the second record on, each member ref (block `0x34`, `.MSN` `0x3a`) that is not negative marks its slot live in the roster block `0x28` names; a base member also stores block `0x44` (`.MSN` `0x4a`), the group's side byte, for the slot, which is passed with the base's type to `BaseType_LoadShape` (`000045a4`) ([loading the shapes](../simulation/structures.md#loading-the-shapes--basetype_loadshape-000045a4)) |

5. **The slot-to-pool maps.** For each roster it numbers the live slots from 0 in slot order and stores each slot's number in the roster's map, a signed byte a slot: mechs `000af818`, flyers `000af914`, bases `000af97c`. The mech numbering runs on past the block's count through one slot for each `data\player.mec` entry, in entry order, each of which it marks live, sets in `000af87c` and gives the entry's `+4` as its type, as ES2's pass adds the squad. **ES2's step between those two is absent**: ES2's pass keeps record 0 and points the slot it names at member position *k* at the squad's *k*-th machine ([placement](../../retail/formats/script-dat.md#placement--the-actual-rule)), where this pass skips the first record's refs (`0001e294`), reads the next record over them, and after clearing the mech map writes it in two places, for the block's live slots (`0001e338`) and for the `data\player.mec` entries' (`0001e446`). `es2_xref.py` finds no write to it anywhere else. The second pass builds one object for each live slot in slot order and replaces a group's member and target refs with the map's number, which the group resolves with `Pool_Nth` ([the group record](../simulation/mission-groups.md#the-group-record)), so the number stands for the slot's object. A target ref that names a slot no group past the first lists keeps the map's 0, and so the roster's first object ([a target that is one of the squad's HERCs](#a-target-that-is-one-of-the-squads-hercs)).
6. It registers the type of each live slot (`MechTypeSlot_Allocate`, `FlyerType_Register`, and `BaseType_LoadShape` (`000045a4`) with a base's side byte, which loads the type's shape), and makes the pools to the live counts: `g_MechPool` (`000af68c`) of `0x24f`-byte mechs and `g_FlyerPool` (`000af72c`) of `0x1d7`-byte flyers with `Pool_Init`, the `0x1ba`-byte bases through `Structure_InitPool` (`00004574`), and `LiveObjectList` with room for all three.
7. Among the calls that follow, `Terrain_LoadZoneShapes` (`00020238`) loads the shapes of the zone in header word 1, from the shape library of the theater in word 0 ([`zone-terrain.md`](zone-terrain.md#the-simulators-load)), and `World_LoadTheater` (`000251c4`) the theater's palette and world file, which words 0, 8 and 9 name ([`wld-world.md`](wld-world.md#which-file)).

**A stored heading turns a machine by quarter turns of its value's two low bits, so a heading of 180 faces the way 0 does.** The mission load reads the 10-byte heading records as they are and a template supplies the value unchanged ([the layout](msn-mission-file.md#the-layout)), and `WriteScriptDatFile` writes the record's `0x08` as it is. The reader shifts it left 14 (`SHL EAX,0xe` at `0001dd69`) and keeps the low 16 bits, so a value *h* becomes the binary angle (*h* mod 4) × `0x4000`, and the second pass gives it to an object's rotation `+0xa` and to a group's heading. The headings in the two `.MSN` files walked by hand (`SM_SCT50`, `B0_C2_60`) are multiples of 45 from 0 to 315:

| `.MSN` heading | Binary angle |
|---|---|
| 0, 180 | 0 |
| 45, 225 | `0x4000` |
| 90, 270 | `0x8000` |
| 135, 315 | `0xc000` |

A group with no heading ref takes the bearing of its route's first leg instead, at full precision ([the second pass](#the-second-pass)). ES2's simulator multiplies its stored degrees by 182 ([ES2's blocks](../../retail/formats/script-dat.md#the-13-block-structure)). A retail check is [Open](#open).

### The second pass

`DBSim_SpawnMissionObjects` (`0001e638`) builds the mission's objects, as ES2's [second pass](../../retail/formats/script-dat.md#the-two-pass-read--and-what-it-means-for-dbsim-keeps) does; `es2_xref.py` finds one call, from `Sim_StartMission` (`0005a9dc`). It sets `Mission_StatusRaised` (`000bc49a`, [the poll](../simulation/mission-status.md#the-poll--mission_pollstatus-0000f454)), the word before the header, to `0xffff`, opens `data\script.dat` again and reads past the header and blocks 1 to 5 into a 2,000-byte stack buffer, and then reads blocks 6 to 9 in full. It reads blocks 1, 2, 4 and 5 whole, and block 3 one waypoint group at a time, with no test of the length, so the buffer holds 166 points, 1000 headings, 1000 waypoints of one group, 333 trigger areas and 83 actions, and a longer block runs over the stack past it.

An object takes its position and rotation from its record's refs. A point ref that is not negative gives the block-1 point's X, Y and Z; a negative one gives the position sentinel (0, 0, −1) at `000afa00`. A heading ref that is not negative gives the rotation (0, 0, the heading); a negative one gives the rotation sentinel (−32768, −32768, 0) at `000afa10`. The position goes to the object's `+0x20` (three `int32`), the rotation to `+6` (three `int16`, the heading at `+0xa`), and the `int16` at `+0x2c` is zeroed. ES2's position sentinel is (0, 0, −32768) and its rotation sentinel the same as ES1's.

**Block 6, then the squad.** For each slot from 0 to the block's count plus the `data\player.mec` entry count (`000af9e2`), it reads a 98-byte record while the slot is inside the block, and builds a mech when the slot is live (`000af7b4`): `Mech_Constructor` (`00011330`) with no object, so from the mech pool, and the type, the record's `0x28` or, past the block, the entry's `+4`. It calls `WeaponModels_LoadShapeChunks` (`0000bc60`) before the loop and `WeaponModels_FreeShapeChunks` (`0000bd40`) after it, so the raw weapon models exist while the HERCs are built ([the weapon models](../simulation/weapon-mounts.md#the-weapon-models)).

| Record offset (`.MSN`) | What the second pass does with it |
|---|---|
| `0x00` (`0x08`) | when not 0, the mech's radar setting `+0x91` is set to 1, ES2's `+0x97` ([the fields](../simulation/mech-ai.md#the-fields)) |
| `0x02` (`0x0a`) | when not negative, stored as the mech's cruise speed `+0x1e6`, ES2's `+0x252` |
| `0x28` (`0x30`) | the type |
| `0x2a` (`0x32`), `0x46` (`0x4e`) | the weapon fit and the ammunition types, ten `int16` each, passed with the mech to `Mech_ConfigureLoadout` (`00012c00`, [construction](../simulation/mech.md#construction)) as (mech, `0x46`, `0x2a`) in stack order, as ES2's passes its fit and ammunition |
| `0x3e` (`0x46`) | the point ref; the position's Z is the point's Z plus the type record's (`+0x188`) `int16` at `+0x16` |
| `0x40` (`0x48`) | the heading ref |
| `0x42`, `0x44` (`0x4a`, `0x4c`) | stored at `+0x174` and `+0x176` |
| `0x5c`, `0x5e` (`0x64`, `0x66`) | action refs: a pointer to the 16-byte action at `+0x16c` and `+0x170`, or 0 for a negative ref |
| `0x60` (`0x68`) | the starting condition, an `int16`, passed with the mech to `Mech_ApplyStartingCondition` (`00012f20`, [construction](../simulation/mech.md#construction)) |

The second pass does not read record offsets `0x04`–`0x27` and `0x5a` (`.MSN` `0x0c`–`0x2f` and `0x62`).

A `data\player.mec` entry *k* builds the squad's machine at slot block count + *k*, in this order:

1. `Mech_Constructor`;
2. for the entry whose index is the word `data\player.mec` opens with (`000af9fa`), the player's: the mech goes to `000bc42a` and its `+0x9d`, the locally piloted byte, is set to 1 (`0001e93d`–`0001e94a`);
3. both sentinels as the position and rotation;
4. `Mech_ConfigureLoadout` (`0001eaa5`) with the entry's `+0x20` and `+8`, in the places of the record's `0x46` and `0x2a`;
5. its three condition spans `+0x3c`, `+0x56` and `+0x6a` to `Mech_ApplySquadCondition` (`000107f0`, [the squad's condition](../simulation/damage-readouts.md)) with the mech's `+0x19c` as (`+0x19c`, `+0x6a`, `+0x56`, `+0x3c`) in stack order, as ES2's pass does, and its `+0` to the mech's `+0x232`, where ES2's stores the pilot index at `+0x29c`.

So the player's machine has `+0x9d` set when its loadout is configured, and the loadout builds it the local mount manager ([the manager](../simulation/weapon-mounts.md#the-manager)); the pass sets `+0x9d` on no other machine. A block-6 record's machine takes the same first steps without step 2, its position and rotation from its refs. Unlike ES2's, the position takes no ground height and no lift for a type that flies ([placement](../../retail/formats/script-dat.md#placement--the-actual-rule)).

**Block 7.** For each live flyer slot (`000af8e0`), `Flyer_Constructor` (`0001ac58`) ([construction](../simulation/flyers.md#construction--flyer_constructor-0001ac58)) with no object and the 56-byte record's type at `0x2c` (`.MSN` `0x34`); the point ref `0x28` with no height added, the heading ref `0x2a`, the action refs `0x32` and `0x34` (`.MSN` `0x3a`, `0x3c`) to `+0x16c` and `+0x170`, and `0x2e` and `0x30` (`.MSN` `0x36`, `0x38`) to `+0x174` and `+0x176`. `0x00` (`.MSN` `0x08`) and `0x36` (`.MSN` `0x3e`) are not read. The constructor's answer is stored (`0001ec3d`) and written through with no null test; the first pass made `g_FlyerPool` to the live slot count (step 6), so the pool holds a flyer for each slot this loop builds.

**Block 8.** For each live base slot (`000af948`), `Base_Construct` (`00003cbc`) with the side byte the first pass kept for the slot (`000af9b0`) and the 16-byte record, as (side, record) in stack order ([construction](../simulation/structures.md#construction--base_construct-00003cbc)), which reads the type `0x00`, the out-of-action pair `0x06` and `0x08` and the starting condition `0x0e` (`.MSN` `0x16`); then, with no null test of the answer, the point ref `0x02` with no height added, the heading ref `0x04`, the action refs `0x0a` and `0x0c` to `+0x16c` and `+0x170`, and `0x06` and `0x08` to `+0x174` and `+0x176`. ES2's marks each structure's footprint, takes the ground height and, once every object is placed, levels the ground and settles every structure again; ES1's second pass does none of these.

**Block 9.** One 82-byte record for each element of the group array the first pass allocated (`MissionGroups`, `000bc476`, its count at `000bc47a`), each built by `DBSim_BuildGroupRecord` (`0001cff4`) as (group, point, `MissionGroups`, heading, action, route, record) in stack order ([the group record](../simulation/mission-groups.md#the-group-record)):

- the point: the block-1 point the ref `0x2e` (`.MSN` `0x34`) names, or 0 for `-1`;
- the route: the waypoint group the ref `0x32` (`.MSN` `0x38`) names, or 0 for `-1`;
- the heading: the heading the ref `0x30` (`.MSN` `0x36`) names; for a negative ref, `Math_HeadingToward` from the route's first waypoint to its second when the route has two or more, otherwise 0. ES2's takes the route of the group's first order;
- the action: the action the ref `0x4a` (`.MSN` `0x50`) names, or 0 for `-1`;
- the target ref `0x48` (`.MSN` `0x4e`) is replaced by its roster's slot-to-pool map entry, `000af818`, `000af914` or `000af97c`, for target kinds 1, 2 and 3; a group target is left as it is. A target that refers to one of the squad's own slots becomes [the first mech built](#a-target-that-is-one-of-the-squads-hercs);
- the eight member refs `0x34` (`.MSN` `0x3a`) are replaced in the same way through the map their kind `0x28` names. The first record's are instead the mech map's entries at block-6 count + *k* for each `data\player.mec` entry *k*, and `-1` past the last, so the squad's machines are its members in entry order, as ES2's are ([placement](../../retail/formats/script-dat.md#placement--the-actual-rule)); and the first record's `0x2c` (`.MSN` `0x32`), copied to the group's `+4`, the order its members' AI takes ([choosing a state](../simulation/mech-ai.md#choosing-a-state--mech_aiselectbehaviour-0001892c)), becomes 8, `patrolling`, when it is 11, `travelling`.

ES2's pass goes on to the orders, the objectives, the ground and the actions' targets; ES1's closes the file after the groups.

### A target that is one of the squad's HERCs

**A group whose target is one of the squad's HERC records gets the first mech the mission built instead, in both of ES1's simulators.** A mech slot that only the first record lists is not live, so its map entry is the 0 the first pass cleared it to ([step 5](#reading)); the second pass puts that 0 in the record (`0001f0ed`, `ES1XDBSIM 00021739`), and `Pool_Nth`(`g_MechPool`, 0) is the last node of the pool's in-use list, the first one allocated: the machine of the lowest live slot, or the squad's first machine when no group past the first lists a mech. A target that is the squad's group (kind 0, group 0) works: it is the groups array's base (`0001d083`), and its first member is the squad's first machine.

What it does depends on the order. Order 1, `search destroy`, engages only a target the order names ([the group's target](../simulation/mission-groups.md#the-groups-target)), so the group hunts that first mech, or finds nothing when it is on the group's own side. Order 6, `guarding`, takes that mech's position as its post. Orders 3, `ramming`, and 8, `patrolling`, choose whom to engage without regard to it ([the HERC's AI](../simulation/mech-ai.md#navigation)).

The retail missions name such a target in 59 group records of 14 missions in the base game and 101 of 23 in the expansion's install, which holds the 14 as well. No other group lists any of those records, and in 40 loads drawn of each mission the first mech is one of the mission's own, not the squad's.

| Order | Groups |
|---|---|
| 1, flyers | `B0_C2_60`, `B0_C2_70` and `B1_C0_6A`, where the first mech is on the flyers' own side; `B0_C2_00`, `B0_C6_2A` and `B0_C6_4A`, where it is one of the squad's allies |
| 1, HERCs | `B0_C6_2A`, and `B0_C6_4A` in half its loads; an ally of the squad in both |
| 6, HERCs | `B0_C6_4A`: the squad itself and its allies' group; the first mech is one of that group's. The mission is a data link (header word 3 is 3), so it is also what the player links with ([the player's think](../simulation/mech-ai.md#the-players-think--mech_behaviourplayerthink-00015f80)) |
| 3 or 8, HERCs | `B0_C0_1A`, `B0_C0_3A`, `B0_C3_0A`, `B0_C3_8A`, `B0_C7_1A`, `SM_RAD02`, `SM_RCN01` to `SM_RCN03`; the expansion's `B1_C1_4A`, `B1_C2_0A`, `S2_RAD02`, `S2_RCN01` to `S2_RCN03` |
| 8, flyers | the expansion's `B1_C2_6A` and `B1_C2_7A` |

### The header

Besides the theater and world words above, the simulator reads header word 7 as the difficulty and the mode at offset 4 as an override of it ([the difficulty scale](../simulation/world.md#the-difficulty-scale--damage_scalebydifficulty-0001f82c)), and word 8 for the contact scan range ([small functions](../simulation/world.md#small-functions)), which are ES2's header word 7 and word 8 ([ES2's header](../../retail/formats/script-dat.md#header-format)). Word 3 selects the question the mission status asks and the verb of the squad's report that `Mission_WriteResults` writes as the outcome ([the mission status](../simulation/mission-status.md)). With the mode 0, word 5 at 1 is unlimited ammunition ([the energy pass](../simulation/weapon-mounts.md#energy--weaponmounts_arbitrateenergy-0000cc2c), [firing](../simulation/weapon-mounts.md#firing--weaponmounts_firetrigger-0000d2bc)) and word 6 at 1 refuses the player's damage ([the damage write](../simulation/mech-damage.md#the-damage-write--mech_componentdamagewrite-00013250)); the mode is also an override of the AI's scatter ([the fire decision](../simulation/ai-weapons.md#the-fire-decision--ai_fireatpoint-000190ec)) and part of the exit code ([the end](../simulation/main-loop.md#the-end--sim_shutdown-0005b568)). Word 4 is one the base game's simulator does not test: `es2_xref.py` finds no instruction holding its address `000bc4a4`, where it finds the reads of words 3 and 5 to 8, no instruction holding its place `000bc5ac` in `World_LoadTheater`'s copy of the header, and three `PUSH`es that carry it as the high half of word 3's dword, to `Mission_Status` and `Group_StatusLineIndex`, which read the low word, and to `Mission_TotalSalvage`, which does not read that argument. The expansion's tests it ([the expansion's status](../simulation/mission-status.md#the-expansions-status)).

### The expansion's first pass

The expansion's `DBSim_LoadScriptDat` (`ES1XDBSIM 0001feb0`) is the base game's with two differences: after `data\player.mec`'s entries it reads none of the 17 bytes the base game's reads into `000af9e8` ([the expansion's player file](career-log-and-player-mec.md#the-expansions-player-file)), and it makes the flyer pool of `0x1d9`-byte flyers. The structures are `0x224` bytes, through the expansion's `Structure_InitPool` (`ES1XDBSIM 00004ec8`). Its asserts are at `world.cpp` lines `0x96`, `0x9e` and `0xba`.

## Open

- **Open:** a retail check of the stored heading, and which headings the retail missions hold: in a mission whose `.MSN` gives two machines' own records the headings 0 and 180, both face the same way at the start, and one at 90 faces the opposite way. `HercWorks.Query` has no listing of the heading row's values.
- **Open:** what reads `000bc4b8`'s flags during a mission besides `Mission_WriteResults`' flag 7: the actions and the groups' out-of-action reports write them ([mission groups](../simulation/mission-groups.md)), and `Mission_WriteResults` writes them back to `data\mission.var`.
