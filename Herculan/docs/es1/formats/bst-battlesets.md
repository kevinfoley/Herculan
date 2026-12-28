# GO.EXE — Battlesets, mission lists and equipment

ES1's shell takes the name of each mission it loads from lists in `ZONES.VOL`. A career plays a Battleset's campaigns one mission position at a time, each position naming a mission, or a list to draw one from, for each of two outcomes of the mission before; a single mission is drawn from `msn\sing_msn.dat`. The shell formats the name as `msn\%s` into `000aad14`, the path `MsnGen_LoadMission` opens ([`msn-mission-file.md`](msn-mission-file.md#loading-a-mission)). Which chassis and weapons the player can take comes from `bst\tech_0.dat` in a career, where more of them become available as missions are played, and from `bst\tech_sng.dat` outside one ([Equipment availability](#equipment-availability)). ES2's shell takes its missions from a campaign table instead ([`gam\career.dat`](../../retail/shell/campaign-loop.md#the-campaign-table--gamcareerdat)). Addresses are `ES1GO` image addresses ([the X-32 executable](x32-executable.md#the-image)).

## Name lists

A name list is a byte, the count *n*, then *n* names, each with its NUL. `StrList_Read` (`000201b7`) reads one from a stream into a 6-byte list: the count into the low byte of the word `+0`, and a pointer at `+2` to *n* new 13-byte buffers, each filled by `Stream_ReadCString` (`00020154`), which reads a byte at a time until it has read a NUL or 13 bytes. A count of 0 allocates nothing and skips the byte after it. `StrList_Get` (`00020254`) returns name *i*, or the only name when *n* is 1, whatever *i* is, with no bounds test on *i*, so on a list of no names it reads through the pointer array the read never made; `StrList_PickRandom` (`00020289`) returns name `Math_RandomBelow`(*n*) on the shell's generator `0009aec0`; `StrList_Dtor` (`000202b4`) frees the names and the pointer array.

`ZONES.VOL`'s `BST\` folder holds twelve files that are one name list each. A Battleset position names one by its file name ([A career's missions](#a-careers-missions)), and the retail Battlesets name only `any_msn.dat`. Each name ends `.MSN`:

| File | Names |
|---|---|
| `ANY_MSN.DAT` | `sm_rcn01`, `sm_rcn02`, `sm_sct01`, `sm_sct02`, `sm_sct50`, `sm_ptl01`, `sm_ptl02`, `sm_rad01`, `sm_rad02`, `sm_scr01`, `sm_sar01`, `sm_ass01`, `sm_ass01` |
| `ANY_ASL.DAT`, `ANY_STK.DAT` | `sm_ass01` |
| `ANY_PTL.DAT` | `sm_ptl01`, `sm_ptl02` |
| `ANY_RAD.DAT` | `sm_rad01`, `sm_rad02` |
| `ANY_RCN.DAT` | `sm_rcn01`, `sm_rcn02` |
| `ANY_SAR.DAT` | `sm_sar01` |
| `ANY_SCR.DAT` | `sm_scr01` |
| `ANY_SCT.DAT` | `sm_sct01`, `sm_sct02`, `sm_sct50` |
| `ANY_STRK.DAT` | `B0_C2_00`, six times |
| `ANY_CNV.DAT`, `ANY_ESC.DAT` | none: the file is the count byte 0, with no byte after it |

## Battlesets

**These docs call the Battlesets by name, not by index.** The files number them from 0.

| Name | File |
|---|---|
| the original campaign | `BTLSET_0.DAT`, the one the base game plays; the expansion plays it too |
| Battleset 2 | the expansion's `BTLSET_1.DAT`, which its picker lists as BATTLESET 2 |
| the older Battleset | the base game's `BTLSET_1.DAT` and `BTLSET_2.DAT`, two identical copies of a draft of the campaign that no career plays ([the retail Battlesets](#the-retail-battlesets)) |

`BST\BATLSETS.BIN` is a string table ([`.BIN` string tables](bin-string-tables.md#the-table)) of three names, `btlset_0.dat`, `btlset_1.dat` and `btlset_2.dat`. A Battleset file is a byte, the count of campaigns; then for each campaign a byte, the count of its positions, and for each position a name list. Nothing follows the last campaign.

| Object | Bytes | Fields |
|---|---|---|
| Battleset (`000a02cc`) | 6 | `+0` campaign count; `+2` the campaign array |
| campaign | 8 | `+0` the word of the table `0007ea94` for its index; `+2` position count; `+4` the position array |
| position | 6 | a name list |

`BattleSet_Load` (`00013f01`) loads `bst\batlsets.bin`, reads the Battleset its entry *index* names with `BattleSet_ReadFile` (`00013fad`), and then loads the single missions' lists (`SingleMissions_Load`, [Single missions](#single-missions)) and the pilot names (`PilotNames_Load`, `00015070`). `BattleSet_ReadFile` frees the set's campaigns (`BattleSet_FreeCampaigns`, `00013f7a`), opens `bst\<name>`, reads the count byte into the low byte of `+0`, makes that many campaigns with `Campaign_Ctor` (`00014075`), reads each with `Campaign_Read` (`0001422c`) and gives campaign *i* the word *i* of the table at `0007ea94`: 0, 1, 2, 3, 1, 2, 3, 1, 2, 3. `Campaign_Read` reads the position count into the low byte of `+2` and, when it is nonzero, frees the old positions, makes new ones with `Campaign_PositionCtor` (`000142c7`) and reads each with `StrList_Read`. `Campaign_Dtor` (`00014355`) and `BattleSet_Dtor` (`00013eac`) free them; `BattleSet_Dtor` also frees the pilot names (`PilotNames_Free`, `00015153`).

A campaign's `+0` word is the *k* of its talking-head files `C<k>_TEXT.BIN` and `D<k>_TEXT.BIN` ([the kinds](../shell/message-box.md#the-kinds)).

`PilotNames_Load` reads `car\names.dat` from `SHELL0.VOL`: a count byte of groups, then per group a count byte and that many names, each read by `Stream_ReadCString` into a 16-byte buffer with a bound of 16, into an array of name arrays at `0007ebc4`. The retail file holds twelve groups of three, each a name and the name followed by 1 and 2 (`DUGGAN`, `DUGGAN 1`, `DUGGAN 2`; `RIGGS`, …). `PilotNames_Free` frees twelve groups of three names, whatever the file held.

### Which Battleset

`BattleSet_Load` loads the Battleset whose index is the word `+5` of the roster at `0009b218` (`0009b21d`). `es2_xref.py` finds three calls to it:

- `Shell_LoadData` (`00020630`), which also loads the shell's fonts and `eng\watext.bin`, after it loads the [careers log](career-log-and-player-mec.md#loading) `Career_Log` (`0009b20c`) with `CareerLog_Load` (`00017e7f`);
- `BattleSetDialog_OnMessage` (`0002bb29`), the handler of screen 1330, `BattlesetAlert` ([the screens](../shell/menus.md#the-screens)), which on message 100, its ACCEPT button, stores in the roster's word `+5` and in `Career_NewBattleSet` (`0007fcec`), the Battleset `Career_New` gives a new career, the selected line of its list box 1331 (`0x533`, the control's slot `+0x2c`), loads that Battleset, and changes the message to `0x514`, 1300 ([LOAD BATTLESET](../shell/main-menu.md#load-battleset));
- `Career_StartMission`, before it builds each mission's path ([a career's next mission](../shell/career.md#a-careers-next-mission)).

`BATLSETS.BIN` names three files, so the word selects `BTLSET_0` to `BTLSET_2`. The picker offers the original campaign alone ([LOAD BATTLESET](../shell/main-menu.md#load-battleset)) and `Career_NewBattleSet` is 0 in the image, so every career starts in `BTLSET_0`. A byte search of `GO.EXE` for `test_btl` finds nothing, where the same search finds `tech_sng.dat` ([Open](#open)).

### The retail Battlesets

Every position of the four retail files names two files, the same file twice where the table below shows one. What a result carries along `BTLSET_0.DAT`'s routes is [campaign continuity](../campaign-continuity.md)'s. Names are written without their `B0_` and `.MSN`; *a*/*b* gives outcome 0's and outcome 1's where they differ, and *any* is `any_msn.dat`.

`BTLSET_0.DAT`, eight campaigns:

| Campaign | Positions |
|---|---|
| 0 | `C0_0A`, `C0_1A`, `C0_2A`, `C0_3A`/`C0_3B`, `C0_4A`, `C0_5A`, `C0_6A` |
| 1 | `C1_00`, `C1_10`/`C1_11`, any, any, `C1_40`, `C1_50`, `C1_60`/`C1_61`, `C1_70` |
| 2 | `C2_00`, `C2_10`/`C2_11`, `C2_20`, any, any, `C2_50`, `C2_60`, `C2_70` |
| 3 | `C3_0A`, any, `C3_2A`, any, any, `C3_6A`, any, any, `C3_8A` |
| 4 | `C4_00`, any, `C4_20`, `C4_30`/`C4_31`, any, `C4_50`, any, any, `C4_80` |
| 5, 6 | `C5_00`, any, `C5_20`, `C5_30`/`C5_31`, any, `C5_50`, any, `C5_70` |
| 7 | `C7_0A` to `C7_7A`, eight |

`BTLSET_1.DAT` and `BTLSET_2.DAT` are the same bytes, eight campaigns with no list among their names:

| Campaign | Positions |
|---|---|
| 0 | `C1_00` |
| 1 | `C1_00`, `C1_10`/`C1_11`, `C1_40`, `C1_50`, `C1_60`/`C1_61`, `C1_70` |
| 2 | `C2_00`, `C2_10`/`C2_11`, `C2_20`, `C2_50`, `C2_60`, `C2_70` |
| 3 | `C3_0A` to `C3_8A`, nine |
| 4 | `C4_00`, `C4_20`, `C4_30`/`C4_31`, `C4_50`, `C4_80` |
| 5, 7 | `C5_00`, `C5_20`, `C5_30`/`C5_31`, `C5_50`, `C5_70` |
| 6 | `C6_0A` to `C6_7A`, eight |

The install is laid out for more Battlesets than it holds: `eng\watext.bin`'s lines `0x14` and `0x15`, after `0x13`'s METALTECH: EARTH SIEGE, are BATTLESET 1: LUNAR LANDINGS and BATTLESET 2: MARTIAN MASSACRE, neither of them the expansion's Battleset 2; `BTLSET_1.DAT` and `BTLSET_2.DAT` are the older Battleset, standing in for both, whose names are all `B0_` missions; `HercWorks.Query vol --name` finds no `B1_` or `B2_` entry in the seven archives, where it finds the three `BTLSET_*`; and the picker lists line `0x13` alone ([LOAD BATTLESET](../shell/main-menu.md#load-battleset)). The expansion pack's `BTLSET_1.DAT` replaces the older Battleset's ([the expansion](#the-expansion)).

`TEST_BTL.DAT` is `BTLSET_1.DAT` but for three campaigns: 0 is `C0_0A`; 1 opens with `C1_60` where `BTLSET_1`'s opens with `C1_00`; 2 is `C2_00` alone; and 7 is `C7_0A` to `C7_7A`.

`ZONES.VOL`'s entry timestamps ([the per-entry prefix](../../retail/formats/vol-archive.md#the-per-entry-prefix--fixed-9-bytes)) put `BTLSET_1.DAT` and `BTLSET_2.DAT` at 1994-08-05, `TEST_BTL.DAT` at 1994-08-26, and `BTLSET_0.DAT` and `ANY_MSN.DAT` at 1994-10-14, so the older Battleset is earlier than the original campaign, from before its `any_msn.dat` positions. 74 of the 77 `.MSN` files are stamped 1994-10-25, `C6_0A` to `C6_7A` among them; `B0_C1_20.MSN` and `B0_C1_30.MSN` are stamped 1994-07-26 and `B0_C0_4B.MSN` 1994-10-08.

All 38 of `ZONES.VOL`'s `any_msn.dat` names are in `BTLSET_0.DAT`. Every mission a list names is in `ZONES.VOL`; of its 77 missions, `B0_C0_4B`, `B0_C1_20`, `B0_C1_30`, `SM_ESC50` and `SM_RCN03` are named by no Battleset or list.

## A career's missions

A career's mission is drawn from the Battleset by the [career record](#the-career-record)'s campaign `+6` and position `+8`, each time `Career_StartMission` (`00016e93`) loads the career's next mission ([a career's next mission](../shell/career.md#a-careers-next-mission)).

`Career_BuildMissionPath` (`00015a13`) passes the outcome, `Career_OutcomeChoice`(`000aad58`), the position and the campaign to `BattleSet_GetMissionName` (`000140a5`), formats the name as `msn\%s` into `000aad14`, and sets the text path (`Mission_SetTextPath`). `BattleSet_GetMissionName` takes the position's name for the outcome (`Campaign_GetPositionName`, `000142f6`, through `StrList_Get`), so a position with one name gives it whatever the outcome. A name containing `.MSN` anywhere, in capitals, is returned as it is: the test is `Str_FindBoyerMoore` (`0005b0e4`), a byte search. Any other name is a list: it opens `bst\<name>` with `VolRStream_CtorFromPath`, with no test that it opened, reads one name list into a list of its own, copies a name `StrList_PickRandom` draws from it over the position's 13-byte name in the loaded Battleset with `sprintf` `%s`, frees the list, and returns the position's name. The drawn name stays in the Battleset until the next `BattleSet_Load`; `Career_StartMission` reloads the Battleset before every build, so a position naming a list draws again for each mission it starts.

`Career_OutcomeChoice` (`000159e9`) is 1 when the outcome word exceeds the word of the table at `0007ec80` that the word `000aad5e` indexes, and 0 otherwise. The table holds 4, 4, 4, 3, 3, 3, 4, 3, 3, 3. For each header word 3 its word is the last ordinal of the debriefing's success bands, so outcome 1 is a mission lost ([which text](../shell/debriefing.md#which-text)); which campaign each outcome leads to is [moving on](../shell/between-missions.md#moving-on)'s. `000aad58` is the first word of `data\results.dat`, the debriefing's ordinal ([which text](../shell/debriefing.md#which-text)), and `Mission_ReadRestore` loads `000aad5e` from the word saved from `Mission_Kind` (`000aad5a`) ([the restore file](eng-mission-text.md#which-file)).

### The career record

A record is `0x1f7` bytes. `CareerRecord_Init` (`000158ff`) sets one up; `es2_xref.py` finds it called by `Career_New` (`000163ac`) for each roster record ([`Career_New`](../shell/career.md#career_new)) and by `MsnGen_LoadMission` for the record at `0009b014`. The roster's records are the career and its backups ([the roster](../shell/career.md#the-roster)).

| Offset | Field | At `CareerRecord_Init` |
|---|---|---|
| `+0` | byte, nonzero for a record in use: the career, and a backup made ([the roster](../shell/career.md#the-roster)) | 0 |
| `+4` | the career's screen ([the career's screen](../shell/between-missions.md#the-careers-screen)) | `0x6a4`, 1700 |
| `+6` | the campaign | 0 |
| `+8` | the position in it | 0 |
| `+0xa` | the missions played | 0 |
| `+0xc` | header word 3 of the mission last started | |
| `+0xe` | word, a pilot entry index | 0 |
| `+0x10` | the pilot count | 4 |
| `+0x12` | word, the pilot entry `CareerRecord_FinishMission` stores its share in | 0 |
| `+0x14` | four `0x25`-byte pilot entries | |
| `+0xa8` | the [equipment state](#equipment-availability), `0x81` bytes | loaded |
| `+0x129` | dword, the career's salvage in kilograms, `Career_Salvage` (`0007fcf0`) as `Career_Save` and `Career_New` store it: 60000 at the start ([the stats](../shell/career.md#the-stats)) | |
| `+0x12d` | 100 `int16`, the shell's flags `000ab244` as the career's saves store them | 0 (`CareerRecord_ClearWords`, `000161ae`) |
| `+0x1f5` | word, the word `Career_AutoRepairMode` (`0007fcf8`) as the career's saves store it | |

The init also zeroes byte `+1`, the word `+2` and the word `000aad58`. For each pilot entry it calls `PilotEntry_Init` (`000151c8`) when the mode word `000aad56` is 0 or the entry is the one `+0xe` names, and `PilotEntry_InitRandom` (`00015228`) otherwise ([pilot entries](#pilot-entries)).

`CareerRecord_Current` (`00014ef4`) is the record the shell works on: `SingleMission_Record` (`0009b014`) in mode 0 and the roster's record `0009b23b` + `0x1f7` × [`0009b21f`] otherwise.

#### Pilot entries

A pilot entry is `0x25` bytes. Making an entry the record's current pilot `+0x12` sets the hangar's selected slot `Hangar_SelectedSlot` (`00080894`, [the HERC lists](car-hercs-and-stock.md#the-herc-lists)) to its slot: `CareerRecord_SelectPilot` (`00015ad4`) selects a given entry, and `CareerRecord_NextPilot` (`00015b0a`) and `CareerRecord_PrevPilot` (`00015b85`) step to the next or the previous entry, modulo 4, that is on strength with a slot, which can be the one they started from, the previous of an entry below 1 being 3; they set the selected slot only when the entry changed, and loop for ever when no entry is on strength with a slot. `CareerRecord_CountPilots` (`00015bfb`) counts the entries on strength with a slot, `CareerRecord_FindPilotBySlot` (`00015c39`) returns the first entry with a given slot, or −1, and `CareerRecord_PlayerHasNoHerc` (`000161dc`) is 1 when the player's entry `+0xe` has no slot.

| Offset | Field | `PilotEntry_Init` | `PilotEntry_InitRandom` |
|---|---|---|---|
| `+0x00` | the name's group in `car\names.dat` | −1 | −1 |
| `+0x02` | the name within the group, 0 to 2 | −1 | −1 |
| `+0x04`, `+0x06` | two words | 0, 0 | 0, 0 |
| `+0x08` | the hangar slot of the pilot's HERC, −1 for none | −1 | −1 |
| `+0x0a` | byte, on strength | 1 | 1 |
| `+0x0b` | word | 0 | *d*, a draw below 2 |
| `+0x0d` | the rank | from `+0x17` | from `+0x17` |
| `+0x0f` | the pilot's condition | 100 | 100 |
| `+0x11`, `+0x13`, `+0x15` | a mission's gains to `+0x17`, `+0x19`, `+0x1b` | 0 | 0 |
| `+0x17` | the HERC kills, which the stats show as HERCS: and the rank is read from | 0 | (a draw below 3 + 1) × `+0x1f` |
| `+0x19` | the structure kills, the stats' STRUCTURES: | 0 | a draw below 2 × `+0x1f` |
| `+0x1b` | the flyer kills, the stats' FLYERS: ([the stats](../shell/career.md#the-stats)) | 0 | (a draw below 2 + 1) × `+0x1f` |
| `+0x1d` | word | 0 | *d* |
| `+0x1f` | word | 0 | a draw below 5 + 5*d* |
| `+0x21` | dword, the pilot's pay share | 0 | 0 |

`PilotEntry_InitRandom`'s draws are on `Shell_RandomState` ([the shell's generator](msn-mission-file.md#the-shells-generator)) in the order *d*, `+0x1f`, `+0x17`, `+0x1b`, `+0x19`. Both then call `PilotEntry_ApplyGains` (`00015317`), which, when the byte `+0xa` is set, adds the three gains to `+0x17`, `+0x19` and `+0x1b` and to the words `0009ae5c`, `0009ae5e` and `0009ae60`, and sets the rank to the number of `PilotRankThresholds` (`0007ebd4`: 0, 1, 5, 15 and 30) below `+0x17`, at most 4. `PilotEntry_NameIndex` (`00015f50`) is 3 × `+0` + `+2`, the name's index among the twelve groups of three, and `PilotEntry_Name` (`00015fc0`) the name itself ([`PilotNames_Load`](#battlesets)). `PilotEntry_Condition` (`0001618d`) returns `+0xf`. A single mission's squad sets its entries otherwise ([the squad](msn-mission-file.md#the-squad)).

## Single missions

`SingleMissions_Load` (`000361ac`) reads `msn\sing_msn.dat`: a byte, the count, into the low byte of the word `00081084`, whose high byte is 0 in the image, then that many name lists into a new array at `00081080` (`SingleMissions_ListCtor`, `0003625e`). Only a count that is not 0 frees the old array and makes a new one, so a count of 0 keeps the lists already loaded. `BattleSet_Load` calls it after `BattleSet_ReadFile`, so `Shell_LoadData`'s call loads the lists at start-up ([which Battleset](#which-battleset)). The retail file holds eight lists: `sm_rcn01`, `sm_rcn02`; `sm_sct01`, `sm_sct02`, `sm_sct50`; `sm_ptl01`, `sm_ptl02`; `sm_rad01`, `sm_rad02`; `sm_scr01`; `sm_sar01`; `sm_ass01`; `sm_ass01`. Which list a single mission draws from is [the SINGLE MISSION menu's](../shell/single-mission.md#starting-the-mission).

`Mission_BuildPathFromFiles` (`000366c1`), given a `findfirst` pattern, counts the files that match, copies their names, formats one drawn at random as `msn\%s` into `000aad14`, sets the text path and frees the names. [Open](#open).

## Equipment availability

A career starts with three of the eight chassis and nine of the seventeen weapons, and makes the others available as missions are played, some up to two missions sooner depending on how the last mission ended; four weapons never become available this way. Outside a career all eight chassis and thirteen of the weapons are available from the start.

A career is the shell's mode 1, the mode word `000aad56`, in which the mission load seeds the flags from the roster's record ([the flags](msn-mission-file.md#the-flags)) and `Shell_ProcessMissionResults` updates that record.

The state is the `0x81` bytes at a career record's `+0xa8`:

| Offset | Field |
|---|---|
| `+0` | `int16`, the kind of the item last made available, −1 once the init has loaded the file |
| `+2` | `int16`, its index |
| `+4` | 8 chassis entries of 5 bytes: `int16` *first*, `int16` *second*, byte available |
| `+0x2c` | 17 weapon entries of 5 bytes, the same |

The file is an `int16` count and that many 8-byte records, nothing after them:

| Offset | Field |
|---|---|
| `0x00` | `int16` kind: 0 a chassis, 1 a weapon |
| `0x02` | `int16` index into the kind's entries |
| `0x04` | `int16` *first* |
| `0x06` | `int16` *second* |

`CareerRecord_Init` clears the available bytes with `Tech_Clear` (`00001ee3`), which leaves the counts as they were, and loads `bst\tech_0.dat` when the mode word `000aad56` is 1 and `bst\tech_sng.dat` otherwise with `Tech_LoadFile` (`00001dd4`). That opens the file, reads it with `Tech_Read` (`00001e16`), which copies each record's *first* and *second* into the entry its kind and index name, with no bounds test on the index, and reads and drops a record of any other kind, then calls `Tech_Unlock` (`00001f78`) with 0. The init then sets `+0` and `+2` to −1.

`Tech_Unlock`, given the state and a mission count *m*, first copies entry `0x2d` of the text table at `0009afa8`, `NONE`, into `0007d7e0`. Its grade test passes unless the mode is 1 and *m* is not 0; then it passes when `Mission_OutcomeGrade` (`00036837`) of the debriefing's ordinal `000aad58` and the mission's kind `000aad5e` is below 2, which by the tables below holds for the ordinals of the success bands, those `Career_OutcomeChoice` takes as outcome 0. A chassis entry that is not yet available and holds no −1 becomes available when *first* ≤ *m* and the grade test passes, or when *second* ≤ *m*; a weapon entry the same with = in place of ≤. Each item made available sets its byte, copies its name into `0007d7e0`, and stores its kind and index at `+0` and `+2`, so `0007d7e0` ends holding the last item's name, or `NONE`. The names are entries `0x1b` + *i* (chassis) and `0xd5` + *i* (weapons) of `Shell_WaText` (`0009afa8`), which `Shell_LoadData` (`00020630`) loads from `eng\watext.bin` in `SHELL0.VOL`. `es2_xref.py` finds two calls: `Tech_LoadFile`'s with 0, and `Shell_ProcessMissionResults`' after each mission in mode 1, with the missions played that `CareerRecord_FinishMission` has just counted up ([after a mission](../shell/between-missions.md#after-a-mission)).

`Mission_OutcomeGrade`, given an ordinal and a kind, returns the ordinal's word of the table at `000810f4`, 0, 0, 1, 1, 1, 2, 2, 3, 3, 0, when the kind is 0, 1, 2 or 6, and of the table at `00081108`, 0, 0, 1, 1, 2, 2, 3, 3, otherwise, with no bounds test. The debriefing's talking head takes its line from the same value ([the kinds](../shell/message-box.md#the-kinds)).

`Tech_WriteWeaponFlags` (`00001f2b`) writes the 17 weapons' available bytes to a stream, one byte each; `CareerRecord_WriteWeaponFlags` (`000160ac`) calls it with the record's state. `Tech_FormatLockedName` (`0000216f`), given the state, an index and a kind, copies the item's name into `Debriefing_NewTechText` (`0007d808`) when it is not yet available; nothing calls it ([the results panel](../shell/debriefing.md#the-results-panel)).

### The retail files

Both files hold 25 records, the 8 chassis and the 17 weapons. Each cell gives *first*, *second*; 0, 0 is available from the start.

| Chassis | `TECH_0.DAT` | `TECH_SNG.DAT` |
|---|---|---|
| 0–2, `ROADRUNNER`, `OUTLAW`, `RAPTOR` | 0, 0 | 0, 0 |
| 3, `TOMAHAWK` | 8, 9 | 0, 0 |
| 4, `PATRIOT` | 16, 18 | 0, 0 |
| 5, `RHINO` | 21, 23 | 0, 0 |
| 6, `SAMSON` | 27, 28 | 0, 0 |
| 7, `COLOSSUS` | 30, 31 | 0, 0 |

| Weapon | `TECH_0.DAT` | `TECH_SNG.DAT` |
|---|---|---|
| 0–2, `SCORPION`, `COBRA` and `ATLAS AUTOCANNON` | 0, 0 | 0, 0 |
| 3, `ELECTRON FLUX` | 25, 25 | 0, 0 |
| 4, `EM PULSE CANNON` | 5, 6 | 0, 0 |
| 5, `GRENADE LAUNCHER` | −1, −1 | −1, −1 |
| 6–8, `SUNBEAM`, `SKYFIRE` and `STARBURST LASER` | 0, 0 | 0, 0 |
| 9–11, `6`, `8` and `10 MISSILE ARRAY` | 0, 0 | 0, 0 |
| 12, `PARTICLE BEAM` | 13, 14 | 0, 0 |
| 13, `JAMMER POD` | 2, 4 | 0, 0 |
| 14–16, `SPECIAL EMP`, `SPECIAL PBW`, `SPECIAL ELF` | −1, −1 | −1, −1 |

## The expansion

The Metaltech: Earthsiege Expansion Pack (disc volume `ESMD`, *EARTHSIEGE MISSION DISK*, 1995-03-21), installs over an ES1 install, brings its own `GO.EXE`, `DBSIM.EXE` and `ESCD.EXE`, and adds archives to the seven. Each added archive has a precedence above the seven's 5, so where it holds a path one of them also holds, its entry answers ([the volume group](streams.md#the-volume-group)). Addresses in this section are image addresses of the expansion's `GO.EXE`, whose image starts at file offset `0x491d` behind a kernel of `0x434` paragraphs ([the X-32 executable](x32-executable.md#the-image)).

| Archive | Program mask | Precedence | Holds, of this doc's files |
|---|---|---|---|
| `PZONES1.VOL` | `0x101` | 20 | `bst\btlset_1.dat`, `tech_0.dat`, `tech_1.dat`, `tech_sng.dat`; `msn\bing_msn.dat`; the 24 `B1_` and 13 `S2_` missions, each with `.ENG`, `.FRE` and `.GER` text |
| `PZONES.VOL` | `0x101` | 10 | `bst\tech_0.dat`, the bytes of `ZONES.VOL`'s; French and German text of the `B0_` and `SM_` missions |
| `PSHELL2.VOL` | `0x100` | 20 | `eng\watext.bin`; `eng\c4_text.bin` and `d4_text.bin`; `car\names.dat` |

`PSHELL0.VOL` (precedence 10) and `PSHELL1.VOL` (15) also hold an `eng\watext.bin` and a `car\names.dat`, which `PSHELL2.VOL`'s hide. `BST\BATLSETS.BIN` is in `ZONES.VOL` alone, so the expansion names the same three Battleset files, and `BTLSET_2.DAT` stays `ZONES.VOL`'s copy of the older Battleset. `HercWorks.Query vol` finds no `B2_` entry in the disc's archives.

**The picker lists two Battlesets, and its LOAD switches the shell to the one selected at once.** Its word list (`00078cc8`) is `0x13`, `0x14`, −1. `PSHELL2.VOL`'s `eng\watext.bin` has METALTECH: EARTHSIEGE at line `0x13`, BATTLESET 2 at `0x14` and BATTLESET 3 at `0x15`, so line 0 is the original campaign, line 1 is Battleset 2, and no line selects `BTLSET_2.DAT`. The Battleset is the word `BattleSet_Selected` (`0009e5b8`), which careers, their files, the campaign words, the single missions, the equipment, the talking heads and the shell's songs are chosen by ([the expansion's picker](#the-expansions-picker)).

**The Battleset is preferences option 17**, the option the expansion's shell adds to the retail shell's 17 ([the expansion's options](../shell/single-mission.md#the-expansions-options)). The picker's LOAD stores it there. At start-up `Shell_LoadData` (`0001fd00`) copies option 17 into the word, as it copies options 12 to 16 into the five words from `0009e50a`, and then switches the tables (`Shell_SelectBattleSetTables`, `00020084`) and loads the Battleset (`BattleSet_Load`, `000142ec`) and its songs, so the choice outlasts the program. A `data\prefs.cfg` that does not open, or a base install's, gives option 17 as 0, so a new install and an upgraded one start in the original campaign. The expansion's simulator reads option 17 as well: it turns on [the autocannons' damage falloff](../simulation/projectiles.md#the-expansions-gun-rounds), and at the mission start `ES1XDBSIM 00061202` passes it × 3 to `0005435c` ([Open](#open)).

**`BTLSET_1.DAT` holds three campaigns of eight positions.** Every position names one mission for both outcomes: campaign *c*'s positions are `B1_C`*c*`_0A` to `B1_C`*c*`_7A`. All 24 are in `PZONES1.VOL`. The reader gives campaign *i* the word *i* of the table `BattleSet_SelectCampaignWords` (`00014280`) chooses: `BattleSet0_CampaignWords` (`000768f0`), which holds the retail table's 0, 1, 2, 3, 1, 2, 3, 1, 2, 3, when the word `0009e5b8` is 0, and otherwise `BattleSet1_CampaignWords` (`00076904`), 0, 4, 4. Battleset 2's campaigns 1 and 2 therefore take the talking heads `C4_TEXT.BIN` and `D4_TEXT.BIN` ([the kinds](../shell/message-box.md#the-kinds)), which `PSHELL2.VOL` adds, and campaign 0 takes `C0_`'s.

**Single missions come from `msn\bing_msn.dat` outside the original campaign.** The load reads `msn\sing_msn.dat` when the word `0009e5b8` is 0 and `msn\bing_msn.dat` otherwise (`0003346d`). `BING_MSN.DAT` is `SING_MSN.DAT`'s eight lists with each `sm_` replaced by `s2_`. Every name it lists is in `PZONES1.VOL`; `S2_RCN03`, the thirteenth `S2_` mission, is named by no list, as `SM_RCN03` is in the retail lists.

**Battleset 2's three campaigns run in a line.** `BattleSet_PeekNextCampaign` (`00014538`) and `BattleSet_Advance` (`000145b0`) read `BattleSet1_NextCampaignTable` (`0007692c`) in place of the base's table ([moving on](../shell/between-missions.md#moving-on)) when the word is not 0: campaign 0 leads to 1, 1 to 2 and 2 to 99 for outcome 0, and each to −1 for outcome 1. `BattleSet0_NextCampaignTable` (`0007690c`) holds the base's words. `BattleSet_PeekNextCampaign` returns the table word's low byte, `MOV AL`.

**The backup list counts Battleset 2's campaigns 1 to 3.** `Roster_BackupListLines` (`00017b1c`) reads the base's numbers and starts ([the backup list](../shell/career.md#the-backup-list)) through the pointers `0008d7dc` and `0008d7d8`, which hold Battleset 2's tables when the word is not 0: the numbers `00076a7c`, 1, 2 and 3, and the starts `00076a94`, 0, 8 and 16, the missions before each of its campaigns. It reads eight words of each, as the base does: the numbers' other five are a 0 and the first four of the original campaign's starts, and the starts' other five are bytes of the string `src\career.cpp` after them, words no missions count reaches.

**Each Battleset keeps its careers in a folder of its own**, `car\` for the original campaign and `bar\` for Battleset 2, the table `BattleSet_CareerFolders` (`00076a44`) indexed by the word. `Path_InFolder` (`00020100`)(name, folder) copies the folder into the buffer `00093248` and appends the name. Besides the careers logs and their careers' files ([the expansion's careers logs](career-log-and-player-mec.md#the-expansions-careers-logs)), the single missions' files go through it: `PSHELL2.VOL`'s `cfg\filename.bin` holds 15 lines where `SHELL0.VOL`'s holds 14, its lines 9 and 10 being `sm_play.gam` and `sm_play.mec` with no folder where the base's are `car\sm_play.gam` and `car\sm_play.mec`, and its lines 13 and 14 `car\names.log` and `bar\names.log`. The twins of `SingleMission_SaveRecord` (`00015380`) and `SingleMission_RestoreRecord` (`00015404`) put line 9 in the folder, the restore and `Hangar_ReloadSelectedLoadout`'s twin (`00027b98`) line 10; `MsnGen_LoadMission` (`00032c30`) in mode 0 loads the hangar `sm_init.dat` (`00032fc1`) and writes line 10 (`000331e1`) in the folder; `SingleMission_Start`'s twin (`00033aa0`) loads the stock from the folder's `s_armory.dat`; and ARMING's DONE in mode 0 writes the hangar to the folder's `sm_init.dat` (`0002d0fd`). `PSHELL2.VOL` holds `bar\s_armory.dat`, `c_armory.dat`, `car_init.dat` and `sm_init.dat`; the expansion's installer makes the install's `BAR\` with `NAMES.LOG` and `SM_INIT.DAT`. `es2_xref.py` finds 16 calls of `Path_InFolder`: these eight, `CareerLog_FindOrAdd`'s four, and two each in `Career_New`'s twin (`00016f0c`) and `00016c38` ([Open](#open)).

**The shell's songs follow the Battleset.** `ShellMusic_LoadBattleSetSongs` (`000416b8`), unless the byte `00077c40` is set, gives the sound manager `0007a5e4`, when there is one, its songs 3, 4, 5, 6 and 8: `res32\shella`, `shellb`, `shellc`, `shella` and `win2.hmp` in the original campaign, `bshella`, `bshellb`, `bshellc`, `bshella` and `victory2.hmp` in Battleset 2, and nothing for any other word.

**A new career in Battleset 2 opens with a film of its own.** The expansion's ACCEPT on the new-career screen (`00029d60`) puts up no message, where the base's puts up kind 2 ([the kinds](../shell/message-box.md#the-kinds)), and leaves kind 2 to screen 1490's case (`00039544`), which puts it up in both programs. After it has started the career it runs `BattleSet_PlayOpening` (`000290bc`), which does nothing in the original campaign and otherwise:

1. hides the cursor (the raster slot `0007e708`) and, with a keyboard, takes off the shell's key subscribers and the key queue's codes (`0007a7b4`);
2. fills the full-screen rect `0008d980` in colour `0x1f` on the draw page with `Raster_FillFrameRectColours`' twin (`00045a7c`) and on page 2 with `Raster_FillFrameRectColoursOnPage` (`00045aec`), which sets the display's draw page for the call;
3. plays the `.ANM` the ACCEPT named for screen 1490 and clears its mode, so screen 1490 does not play it again;
4. renames the sound manager's name 14 `res32\text.hmp` and plays it as music while it plays `intro1.ttm` to `intro3.ttm` ([the expansion's languages](#the-expansions-languages)), then stops the music;
5. plays `flic\mi_int1.dfl` through the flic player linked into the program, `Shell_PlayFlic` (`0000033c`, [the player](dfl-flic.md#the-player-in-the-expansions-shell)), when neither `Shell_PlayIntro` (`00077c42`) nor the low-memory byte `00077c41` is set, and `fmi_int.ttm` when one is or the player returns 0;
6. gives the subscribers and the codes back, and clears `0007838f`, so the screen's `Menu_Close` (`00037db8`) does not put its background back over the last frame.

`00077c41` is set at start-up when the heap is below 3,700,000 bytes (`0001371a`).

### The expansion's picker

**The expansion's LOAD BATTLESET window has LOAD, TRANSFER and DONE under the list.** `PSHELL2.VOL`'s `dlg\menu1330.dlg` is window 1330 with LOAD 100 at (21, 81)–(77, 93), TRANSFER 1340 at (82, 81)–(138, 93) and DONE 1300 at (143, 81)–(199, 93), none with a key, the list box 1331 at (21, 29)–(182, 78), and the icon buttons 101 and 102 with `Up` and `Down` as the base's ([LOAD BATTLESET](../shell/main-menu.md#load-battleset)); `eng\menu1330.bin` holds BATTLESET, LOAD, TRANSFER and DONE. The build selects the list's line `BattleSet_Selected` (`000376fa`), and `Menu_Open`'s case for 1330 (`000368a5`) sets TRANSFER's state by LOAD's test below.

`BattleSetDialog_OnMessage` (`0002a874`), by the target:

- **LOAD**, 100: stores the list's selected line, its slot `+0x2c`, in `BattleSet_Selected`; loads that Battleset into `00093210` with `BattleSet_Load` and then calls `Shell_SelectBattleSetTables`, which makes the Battleset's careers log current ([the expansion's careers logs](career-log-and-player-mec.md#the-expansions-careers-logs)), sets the campaign words `BattleSet_CampaignWords` (`0009e01e`) with `BattleSet_SelectCampaignWords` (`00014280`) and resizes the equipment stocks ([the expansion's equipment](#the-expansions-equipment)); loads the songs; clears `Career_Loaded` (`0007838e`), so the career menu loads the career again; enables TRANSFER (state `+0x19` 0) when the word is not 0 and the original campaign's log holds a career (its count `0008dbc5`), and greys it (2) otherwise; and stores the word as option 17 with `Prefs_SetOption` (`00009be8`)(1, the word, 17), commits the options (`Prefs_CommitAll`, `00009b34`) and saves them (`00009af4`). Then, when the word is not 0, the mode word `0009e5a4` is 1, Battleset 2's log is empty (`0008dbe1`) and the original campaign's is not, the target becomes 1340, TRANSFER CAREER ([transferring a career](../shell/career.md#transferring-a-career)). Otherwise it stays 100, which is not among the 44 ids of the expansion's screen table (`00079448`), so the window stays up.
- **101** and **102**: scroll the list, through its slots `+0x1c` and `+0x20`.
- **DONE**, 1300: nothing here, so the options menu opens.

`BattleSet_ReadFile` (`00014390`) gives each campaign its word from the table `BattleSet_CampaignWords` holds at the read, and LOAD reads the Battleset before `Shell_SelectBattleSetTables` changes that table, so the Battleset LOAD loads holds the previous Battleset's campaign words until it is loaded again: by `Shell_LoadData` at the next start, or by `Career_StartMission`'s twin (`00017964`), which loads the Battleset the roster's `+9` names. Until then they choose kinds 1 and 4's talking heads and the hangar's group 3000 scripts, so a career that RESUME or the career menu's PROCEED resumes at the service bay, screen 1710, for which neither starts a mission ([RESUME](../shell/main-menu.md#resume)), takes them from the other Battleset's campaigns.

### The expansion's equipment

**The expansion's state has room for nine chassis and 22 weapons, and holds how many of each it uses.** It is `0xa3` bytes at the `+0xa8` of a `0x219`-byte career record, so the record's fields after it are `0x22` further on than the base game's: the salvage at `+0x14b`, the flags at `+0x14f` and the auto-repair word at `+0x217`.

| Offset | Field |
|---|---|
| `+0` | `int16`, the kind of the item last made available |
| `+2` | `int16`, its index |
| `+4` | 9 chassis entries of 5 bytes, as the base game's |
| `+0x31` | 22 weapon entries of 5 bytes |
| `+0x9f` | `int16`, the chassis count |
| `+0xa1` | `int16`, the weapon count |

In a career, the mode word `0009e5a4` being 1, the record's init loads `bst\tech_0.dat` when the word `0009e5b8` is 0, `bst\tech_1.dat` when it is 1, and no file for any other value; outside a career it loads `bst\tech_sng.dat` (`00015cac`). `PZONES1.VOL`'s copies answer for all three. `Tech_LoadFile` (`0000457c`) reads the file and unlocks with 0, as the base game's does.

The expansion's file is two lists, each an `int16` count and that many of the retail file's 8-byte records: the weapons, then the chassis. `Tech_Read` (`000045c0`) clears the available bytes (`Tech_Clear`, `00004708`, 9 and 22 of them), reads each record's kind word and drops it, stores the weapon count at `+0xa1` and the chassis count at `+0x9f`, and copies a weapon's *first* and *second* to `+0x31` + 5 × index and a chassis' to `+4` + 5 × index, with no bounds test, reading a chassis index of 16 as 8.

`TECH_0.DAT` and `TECH_SNG.DAT` hold the retail files' 17 weapon and 8 chassis records, with the same values. `TECH_1.DAT` holds 22 weapons and 9 chassis:

| Records | *first*, *second* |
|---|---|
| chassis 0–7 | 0, 0 |
| chassis 16, stored as entry 8 | 4, 9 |
| weapons 0–4, 6–13, 17 | 0, 0 |
| weapons 5, 14, 15, 16 | −1, −1 |
| weapon 18 | 14, 14 |
| weapon 19 | 3, 6 |
| weapon 20 | 7, 8 |
| weapon 21 | 12, 16 |

**Battleset 2 unlocks on the mission count exactly.** `Tech_Unlock` (`000049c4`) walks the chassis entries below the count `+0x9f` and the weapon entries below `+0xa1`, its grade test the base game's. In the original campaign a chassis entry becomes available by the base game's rule; in any other, when *first* or *second* equals the missions played and the grade test passes. A weapon entry becomes available when *first* equals the missions and the grade test passes, or when *second* does and, outside the original campaign, the grade test passes too. So in Battleset 2 the second count is no fallback for a lost mission: an item whose two counts are both reached on lost missions never becomes available. An APOCALYPSE made available stores its index `+2` as 16.

**A career record's file form holds as many entries as the Battleset gives, not the counts.** `CareerRecord_Write` (`00016874`) and `CareerRecord_Read` (`0001667c`) write and read a record field by field, where the base game writes and reads its bytes whole: bytes `+0` and `+1`, the words `+2` to `+0x12`, the four pilot entries, the state, the salvage, the 200 bytes of flags and the auto-repair word. `Tech_WriteState` (`000048e4`) writes `+0` and `+2` and then 5 bytes per entry for the counts the state holds. `Tech_ReadState` (`000047c8`) first sets the counts from the Battleset word `BattleSet_Selected` (`0009e5b8`): 17 weapons in the original campaign and 22 otherwise, and `HercResources_ChassisCount` (`00077ee8`) less 1 chassis in the original campaign, 8 with `PSHELL2.VOL`'s `cfg\herc_res.dat`, and the count itself otherwise; then it reads `+0`, `+2` and 5 bytes per entry for those counts. A record of the original campaign is therefore `0x1f7` bytes, the base game's record byte for byte, and one of Battleset 2 `0x215`. The careers' files ([the expansion's careers logs](career-log-and-player-mec.md#the-expansions-careers-logs)) and `sm_play.gam` hold records in this form. A single mission's record is set up from `tech_sng.dat`'s 8 chassis and 17 weapons and saved with them, so in Battleset 2 `SingleMission_RestoreRecord` (`00015404`) reads it back with 9 and 22: 30 bytes more than the file holds, every field after the state shifted by 30 bytes, and the last 30 read past the file's end. The player file ends with the state's weapon count and its weapons' available bytes ([the expansion's player file](career-log-and-player-mec.md#the-expansions-player-file)).

**The shell names an equipment entry by its index.** `PSHELL2.VOL`'s `eng\watext.bin` has APOCALYPSE at line `0x23`, after the eight chassis names at `0x1b` to `0x22`. Its weapon names run from SCORPION AUTOCANNON at `0xe3` to JAMMER POD at `0xf0`, then four empty lines, then ELECTRON FLUX 2, EM PULSE CANNON 2, PARTICLE BEAM 2 and PLASMA CANNON at `0xf5` to `0xf8`. TECH RELEASE ([the expansion's menus](../shell/menus.md#the-expansions-menus)) and BUILD ([the expansion's resource file](herc-diagrams.md#the-expansions-resource-file)) show chassis entry 8 as line `0x23`, and ARMING shows weapon *w* as line `0xe3` + *w* ([the expansion's ARMING](../shell/arming.md#the-expansions-arming)). `Tech_Unlock` copies line `0x2e`, NONE, and then each item's name it makes available into `000754b4`, line `0x1b` + the stored index for a chassis, so line `0x2b`, ESCORT, for the APOCALYPSE, and `0xe3` + the index for a weapon ([Open](#open)). The expansion's simulator has three more chassis types, 16 to 18 ([which files](chassis-dat.md#which-files)).

### The expansion's languages

**The expansion's shell reads French or German files in place of 23 English ones: the shell text, the menus, the mission text, the talking heads' text and lines, the intro, campaign, ending and credits scripts, and three string tables.** `Shell_Language` (`00077c44`), 0 English, 1 French and 2 German, is set by `-F` and `-G` ([the expansion's switches](../shell/startup.md#the-expansions-switches)), and 14 functions read it, each time to choose one of three names. The base functions are the twins by the decompiles' pairing, or the base string's one reader:

| Function | Base | English / French / German |
|---|---|---|
| `Speech_ArchivePresent` (`00009fbc`) | `000087ce` | opens `vol\speech.vol` / `vol\fspeech.vol` / `vol\gspeech.vol` ([the expansion's voices](sound-samples.md#the-expansions-voices)) |
| `Shell_HandleInput` (`000132ac`) | `00012be8` | the character scan code `0x10` types, with `0x2d`'s `x` and `0x2e`'s `c` ([the input](../shell/startup.md#the-input)): `q` / `a`, the AZERTY key there / `q` |
| `00017b1c` | the reader of the base's string, at `000184b0` | `CAMPAIGN %1d: MISSION %1d` / `CAMPAGNE %1d: MISSION %1d` / `FELDZUG %1d: MISSION %1d` |
| `0001fd00` | `Shell_LoadData` (`00020630`) | `eng\watext.bin` / `fre\watext.bin` / `ger\watext.bin` |
| `000290bc` | none paired | the scripts `intro1`–`3.ttm` / `fr_itxt1`–`3.ttm` / `gr_itxt1`–`3.ttm`, played with `Shell_PlayTtm` (`00038308`) |
| `Mission_SetTextPath` (`00033754`) | `000364be` | the mission's path cut at `.` and `.eng` / `.fre` / `.ger` ([the mission text](eng-mission-text.md#which-file)) |
| `00035080` | the reader of `eng\C%d_text.bin`, at `0003801c` | the talking heads' text folder before `%sC%d_text.bin`, `%sG%d_text.bin`, `%sD%d_text.bin` and `%sT1_text.bin`: `eng\` / `fre\` / `ger\` |
| `000355a8`, 7 reads | the reader of `a_camni.ttm`, at `000385f7` | the campaign's scene by its kind, in the original campaign: `a_camni`, `d_camni`, `b_camni`, `g_camni` / `fra_cama`, `fra_camd`, `fra_camb`, `fra_camg` / `ger_cama`, `ger_camd`, `ger_camb`, `ger_camg`; in Battleset 2: `e_camni`, `t_camni`, `g_camni` / `e_fcamni`, `t_fcamni`, `fra_camg` / `e_gcamni`, `t_gcamni`, `ger_camg` |
| `Menu_BuildFromDlg` (`00037104`) | `0003a1f7` | `eng\menu%d.bin` / `fre\menu%d.bin` / `ger\menu%d.bin` |
| `Shell_OpenFirstScreen` (`00038458`), 5 reads | `0003ba47` | `lead_in`, `iintro`, `endfa`, `fe_vict`, `failed` / `fra_lead`, `fra_int`, `frabrain`, `ff_vict`, `fra_cls` / `ger_lead`, `ger_int`, `gerbrain`, `fg_vict`, `ger_cls`, each `.ttm` ([the expansion's first screen](../shell/menus.md#the-expansions-first-screen)) |
| `Shell_HandleMessage` (`000390b8`) | `0003c7d8` | the credits, `credit_a`, `credit_b`, `credit_c` / `fra_crd1`, `fra_crd2`, `fcred3` / `ger_crd1`, `ger_crd2`, `gcred3`, each `.ttm` |
| `000406c4` | none paired | the lip-sync list of kind 3 in the original campaign (the word `0009e5b8` 0): `SNC\G0_FILES.DAT`, entry 12 of `0007a578` / the same / `SNC\G0_GFILE.DAT`, entry 13; in Battleset 2, `SNC\G1_FILES.DAT`, entry 14, in every language |
| `ShellSnc_OpenSound` (`00040acc`) | `00045801` | a talking head's line, `snc\%s` / `fraw\%s` / `graw\%s` ([the expansion's voices](sound-samples.md#the-expansions-voices)) |
| `Language_StringFilePath` (`00040db8`) | `ResourcePath_BuildFolderName` at its callers | the folder `str\` / `stf\` / `stg\`, the third letter of `str` (`0007a7c2`) stored for 1 and 2, then `\` and `Path_WithExtension` (`0004c9ea`), as [the simulator's](str-strings.md#the-expansions-language); its callers are `00007d24` (`ctl_alrt`), `000089e8` (`cal_alrt`) and `ShellMap_Constructor` (`0000ac08`, `maplabel`) |

`SIMLANG.VOL`, program mask `0x101`, holds the `stf\` and `stg\` tables both programs read.

The translations are incomplete. `PSHELL2.VOL`'s German shell text has a single space at line `0xe2`, ARMAMENT's `SIZE:` label, and `PSHELL2.VOL`'s French career menu (`menu1200.bin`) and transfer menus (`menu1340.bin` to `menu1360.bin`) are in English.

## Open

- **Open:** whether the career and single-mission paths can reach the five missions no list names ([the retail Battlesets](#the-retail-battlesets)). A byte search of the seven `VOL` archives and of `GO.EXE` and `DBSIM.EXE` finds `B0_C1_20` and `B0_C1_30` only in `ZONES.VOL`'s directory ([a file in another layout](msn-mission-file.md#a-file-in-another-layout)).
- **Open:** what calls `Mission_BuildPathFromFiles` and with which pattern: `es2_xref.py` finds no branch to it, and its one stored-pointer hit, `000097e5`, is inside the instruction at `000097e4`.
- **Open:** what reads `000754b4`, into which the expansion's `Tech_Unlock` copies the names of the items it makes available ([the expansion's equipment](#the-expansions-equipment)): `es2_xref.py` finds the address only in `Tech_Unlock`'s four calls of `00049c88` (`000049e4`, `00004af5`, `00004b75`, `00004c62`), and a scan of `ES1XGO`'s image for every dword from `00075490` to `0007550f` finds otherwise only `000754dc`, the debriefing's text ([the expansion's debriefing](../shell/debriefing.md#the-expansions-debriefing)), and `Tech_Unlock`'s format strings.
- **Open:** what reads `TEST_BTL.DAT` and the eleven `ANY_*.DAT` other than `ANY_MSN.DAT`. `BATLSETS.BIN` names only the three `BTLSET_*`, the retail Battlesets name only `any_msn.dat`, and a byte search of `GO.EXE` finds neither `test_btl` nor `any_`, where it finds `tech_sng.dat`.
- **Open:** what reads and restores the equipment state besides the init: what reads back the bytes `CareerRecord_WriteWeaponFlags` writes to the [player file](career-log-and-player-mec.md#the-player-file) (`es2_xref.py` finds its one call there), what saves the chassis' bytes, and what reads the state to offer the items; and what calls `Tech_FormatLockedName`, to which `es2_xref.py` finds no branch and no stored pointer.
- **Open:** how the equipment indexes map to the shell's chassis and weapon lists, `MECHS.NAM` and `WEAPONS.DAT`'s 17 templates among them.
- **Open:** what the pilot entry's words `+0x0b`, `+0x1d` and `+0x1f` mean, and `+0x04` and `+0x06` beyond the name column and the name `CareerRecord_ReplaceLostPilots` takes from them ([lost squadmates](../shell/between-missions.md#lost-squadmates)).
