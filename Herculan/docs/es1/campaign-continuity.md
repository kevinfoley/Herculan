# Campaign continuity

What one career mission's result changes in the missions after it, read from the 77 `.MSN` files and their `.ENG` texts in `ZONES.VOL` (`HercWorks.Query flag`). Mission names drop their `B0_` and `.MSN`. ES2's counterpart is [`retail/campaign-continuity.md`](../retail/campaign-continuity.md).

Unlike ES2's, an ES1 result changes the route: which mission some positions play, and which campaign follows a campaign's last mission. Within the route a result reaches later missions through the shell's 100 flags, which no step of a career clears. Missions of different campaigns use the same flag numbers for different structures, so a structure destroyed in one campaign marks structures, machines and text in later ones ([cross-campaign leaks](#cross-campaign-leaks)).

## How a result is carried

### The route

A career plays `BTLSET_0.DAT` ([the retail battle sets](formats/bst-battle-sets.md#the-retail-battle-sets)). Six positions name a mission for each outcome of the mission before, outcome 1 being a lost mission ([a career's missions](formats/bst-battle-sets.md#a-careers-missions)):

| After | Won | Lost |
|---|---|---|
| `C0_2A` | `C0_3A` | `C0_3B` |
| `C1_00` | `C1_10` | `C1_11` |
| `C1_50` | `C1_60` | `C1_61` |
| `C2_00` | `C2_10` | `C2_11` |
| `C4_20` | `C4_30` | `C4_31` |
| `C5_20` | `C5_30` | `C5_31` |

The last mission's outcome picks the next campaign ([moving on](shell/between-missions.md#moving-on)), so a career takes one of three routes:

- 0 → 1 → 3 → 5 or 6 → 7, winning `C0_6A` and `C1_70`;
- 0 → 1 → 4 → 5 → 7, winning `C0_6A` and losing `C1_70`;
- 0 → 2 → 3 → 5 or 6 → 7, losing `C0_6A`.

Losing the last mission of campaign 2, 4, 5, 6 or 7 ends the career. Campaigns 5 and 6 play the same missions, campaign 6 after a lost `C3_8A`. They differ in flag 1, the campaign, which some [single missions](#single-missions-in-a-career) test, and in the talking-head files the campaign's `+0` word names ([battle sets](formats/bst-battle-sets.md#battle-sets)). A position naming `any_msn.dat` draws a single mission each time it starts one.

Which chassis and weapons become available depends on the missions played and the last outcome's grade, not on the flags ([equipment availability](formats/bst-battle-sets.md#equipment-availability)).

### The flags

The store is the 100 `int16` flags at `000ab244` ([the flags](formats/msn-mission-file.md#the-flags)). Around each career mission:

1. The mission load keeps them and sets flag 1 to the campaign, flag 2 to the position, flag 3 to TIME OF DAY and flags 4 to 6 to draws below 12, and its `Career_Save` writes them to `data\mission.var` and to the career record ([a career's next mission](shell/career.md#a-careers-next-mission)).
2. The simulator reads `data\mission.var`, sets flag 7 to 0 ([reading](formats/script-dat.md#reading)), writes flags as objects go out of the fight and actions fire, and writes them back ([writing the results](simulation/world.md#writing-the-results--mission_writeresults-0001d698)). A mech's, flyer's, structure's or group's out-of-action pair adds 1 for operation 2, sets 0 for 1 and stores 1 to 4 for `0xd` to `0x10` ([going out of the fight](simulation/mission-groups.md#going-out-of-the-fight)); an action adds 1 for operation 6 and sets 0 for 5, once ([actions](simulation/mission-groups.md#actions)). Flag 7 is the mission's salvage bonus, 25,000 a unit ([writing the results](simulation/world.md#writing-the-results--mission_writeresults-0001d698)).
3. The shell reads them back, sets flag 0 to the debriefing's ordinal, stocks one unit of a weapon per count in each of flags 8 to 14 and sets those to 0 ([reading the results](shell/between-missions.md#reading-the-results--shell_processmissionresults-00038eb5)), and saves the career ([back at the shell](shell/between-missions.md#back-at-the-shell)).

A mission reads them through its conditions at its load ([conditions](formats/msn-mission-file.md#conditions)) and through its `.ENG` choices, which read `data\mission.var`: the briefing as the load wrote it, the debriefing as the save after the mission wrote it ([the debriefing](formats/eng-mission-text.md#the-debriefing)). So a debriefing sees its own mission's writes, and flags 8 to 14 already 0.

Flags 1 to 14 therefore carry nothing from one mission to the next. Flag 0 carries the ordinal, which no condition or choice reads. Flags 15 to 99 carry for the rest of the career.

**A new campaign keeps them.** `Roster_AdvanceCareer` (`00016f22`) clears the record's 100 words with `CareerRecord_ClearWords` (`000161ae`) when the campaign changes ([moving a career on](shell/career.md#moving-a-career-on--roster_advancecareer-00016f22)), but the shell's array is not reloaded from the record: `Career_StartMission` loads the next mission, whose load keeps the array, and its `Career_Save` stores the array over the cleared words. `Roster_ActivateRecord`, which loading the career or restoring a backup runs, copies the record's words into the array, and they are the array as last saved ([making a record current](shell/career.md#making-a-record-current--roster_activaterecord-00016d45)).

The only clears are a mission's own zero writes. Several missions clear a flag at their start with an action whose one area, of radius 10, lies on the point the squad starts on: a type-0 action tests the player's machine every tick ([trigger areas](simulation/world.md#trigger-areas--actions_evaluatetriggers-0001f87c)), and the player stands on that point, so it fires on the first tick. `C3_0A` clears flag 30 so, `C3_8A` flag 7, and `SM_PTL01`, `SM_RCN01`, `SM_RCN02`, `SM_RCN03` and `SM_RAD01` their own counters. `C4_31` and `C4_50` have the same actions with a radius of −10, which never fire ([unreachable branches](#unreachable-branches)).

A test changes a mission through what its condition gates: a structure record that repeats a structure's GUID and sets its starting condition, 0 placing it collapsed ([construction](simulation/structures.md#construction--base_construct-00003cbc)), a mech or group record, or a choice's text. A repeated GUID overlays the earlier record ([repeats](formats/msn-mission-file.md#filtering-random-tables-and-repeats)).

## Campaign 0

| Mission | What it carries forward |
|---|---|
| `C0_0A` | Nothing. |
| `C0_1A` | Its HERC FACTORY (structure 114) destroyed adds 1 to flag 20: its own debriefing then says the player was not supposed to take the base out, and `C0_5A`'s briefing ends "And this time, follow your orders!". Any of its Mongooses and Scorpions (mechs 87–92) put out of the fight stores 3 in flag 8, three `JAMMER POD` units. Flag 20 [leaks](#cross-campaign-leaks). |
| `C0_2A` | Its outcome picks `C0_3A` or `C0_3B`. |
| `C0_3A` | Nothing. |
| `C0_4A` | Nothing ([unreachable branches](#unreachable-branches)). |
| `C0_5A` | Its eight structures 147–154, the refinery the briefing forbids attacking among them, each add 1 to flag 21, which picks its own debriefing for 0, 1–3 and 4–8 destroyed. Flag 21 [leaks](#cross-campaign-leaks). |
| `C0_6A` | Its four gun towers (123, 124, 128 and 129) each add 1 to flag 9, one `ATLAS AUTOCANNON` unit each. Its outcome picks campaign 1 or 2. |

## Campaign 1

| Mission | What it carries forward |
|---|---|
| `C1_00` | Its 18 gun towers 180–197 each add 1 to one of flags 15–22, 24–30 and 32–34, and `C1_10` places its structures 186–205 collapsed by flags 15–34 in order. Its HERC FACTORY, SUPPLY DEPOT and HERC HANGAR (177–179) each add 1 to flag 35, which gives `C1_10`'s briefing "The Cybrids have repaired most of the damage you did"; the depot's action adds 1 to flag 36, which places `C1_10`'s structure 184 at 30. A loss plays `C1_11`, which tests none of them. All of them [leak](#cross-campaign-leaks). |
| `C1_10` | Nothing. |
| `C1_11` | Nothing. |
| `C1_40` | Its structures 170–175 add 1 to flags 40–45 through their actions, and `C1_50` places its structures 172–177 at 50, 50, 0, 0, 75 and 50. The radar tower's flag, 44, also picks `C1_40`'s own debriefing and `C1_50`'s briefing ("the Cybrids have indeed repaired the damage"). Flags 47 and 48 count the same structures for no reader on the route; 45, 47 and 48 [leak](#cross-campaign-leaks). |
| `C1_50` | Its structures 172–177 add 1 to flags 50–55, and `C1_60` places its 185–190 at 50, 50, 20, 20, 0 and 0. A loss plays `C1_61`, which tests none of them. Flags 57 and 58 count them for no reader on the route; 50–55, 57 and 58 [leak](#cross-campaign-leaks). |
| `C1_60` | Its structures 185–190 add 1 to flags 60–65, and `C1_70` places its 172–177 at 70, 70, 70, 70, 0 and 0. The two Mirimac prototypes (mechs 173 and 174) put out of the fight add to flag 69: `C1_70` adds Cybrid mechs 162 and 163 when fewer than two fell and 164–166 when neither did, and its briefing says how many prototypes the Cybrids hold. Flags 67 and 68 count its structures for no reader; 60–63 [leak](#cross-campaign-leaks). |
| `C1_70` | Its structures 172–177 add to flags 70–75 and 77–78, which no mission of campaign 1 reads; 70, 71, 75, 77 and 78 [leak](#cross-campaign-leaks). Its outcome picks campaign 3 or 4. |

## Campaign 2

| Mission | What it carries forward |
|---|---|
| `C2_00` | Its four gun towers 190–193 add 1 to flags 22–25 through their actions, and to flag 26, which picks its own debriefing's line on the turrets. A loss plays `C2_11`, which places its towers 146–149 collapsed by flags 22–25; a win plays `C2_10`, which tests none of them. Flags 22–24 [leak](#cross-campaign-leaks). |
| `C2_10` | Its five structures 140–144 each add 1 to flag 20, which picks its own debriefing. Flag 20 [leaks](#cross-campaign-leaks). |
| `C2_11` | Its towers 146–149 add 1 to flags 27–30, and `C2_20` places its towers 138–141 at 10, 20, 50 and 60; their count in flag 31 picks its own debriefing and `C2_20`'s briefing on the repaired turrets. Flag 31 [leaks](#cross-campaign-leaks). |
| `C2_20` | Its towers 138–141 add 1 to flags 32–35, and `C2_60` places its towers 150–153 at 20, 0, 50 and 5; their count in flag 36 picks its own debriefing and `C2_60`'s briefing. Its human structure group 146 put out of the fight adds 1 to flag 15. Flags 15 and 35 [leak](#cross-campaign-leaks). |
| `C2_50` | Its HERC FACTORY (137) adds 1 to flag 50, which picks its own debriefing. |
| `C2_60` | Its towers 150–153 add 1 to flags 37–40, and `C2_70` places its towers 146–149 collapsed; their count in flag 41 picks `C2_70`'s briefing. |
| `C2_70` | Its towers 146–149 add to flags 42–46, which no later mission on its route reads. |

## Campaign 3

Campaign 3 carries nothing past its own missions.

| Mission | What it carries forward |
|---|---|
| `C3_0A` | It clears flag 30 at its start. Its eight radar bases (76–83) name action 32 as their first action, the one a struck object fires ([shots against objects](simulation/world.md#shots-against-objects--sim_raycastobjectlist-0001f1d0)) and the sensor model's sweep fires within 50,000 ([looking around](simulation/sensor-model.md#looking-around--detection_sweep-0000e85c)); it adds 1 to flag 31, and the debriefing's line "I warned you to keep clear of the radar bases" takes the value 1. |
| `C3_6A` | Its PANTHER (mech 26) put out of the fight adds 1 to flag 35, which its own debriefing reads as the Rhino's pilot killed. |
| `C3_8A` | Its outcome picks campaign 5 or 6. |

## Campaign 4

| Mission | What it carries forward |
|---|---|
| `C4_00` | Its 19 structures 187–205 add 1 to flags 16–33 through their actions, structures 187 and 188 both naming action 65; flag 34 counts its refinery, mining facility, generator and radar tower, and 35 its 15 gun towers. `C4_20` places its structures 201–219 by flags 15–33 at 75, 75, 75, 10, 75, 10, 10, 10, 5, 0, 0, 0, 0, 10, 0, 0, 0, 0 and 0, and `C4_80` places its 192–210 by the same flags, unless `C4_30` cleared them. Its human group 213, two HERCs, put out of the fight adds 1 to flag 36: `C4_20`'s debriefing line on the tech team, and `C4_50`'s briefing and debriefing on the last escort mission. Flags 17, 18, 20–24 and 30 [leak](#cross-campaign-leaks). |
| `C4_20` | Its structures 201–219 add 1 to flags 45–63 through their actions, and flags 64 and 65 count them. A loss plays `C4_31`, which places its structures 205–223 at 75 by flags 45–63; a win plays `C4_30`, which tests none of them. |
| `C4_30` | It sets flags 15–35 to 0 when the player comes within 100,000 of (0, 0), 21 actions sharing one area there 460,498 from the squad's start. Its Cybrid group 246, three HERCs, put out of the fight adds 1 to flag 38, which picks its own debriefing. |
| `C4_31` | Its structures 205–223 add 1 to flags 75–93 through their actions, and `C4_50` places its 205–223 at 50, 50, 90 and then 0 for the other 16. Flags 94 and 95 count them for no reader. |
| `C4_50` | Its structures 205–223 add 1 to flags 15–33 through their actions, and to 34 and 35 as `C4_00`'s do. `C4_80` places its structures 192–210 by flags 15–33 at 99, 99, 99, 75, 50, 75, 75, 50, 0, 0, 0, 0, 0, 50, 70, 0, 0, 0 and 0, and its briefing reads 34 ("At least repairs have been completed to the main buildings") and 35 (the turrets at 100% for 0). Flags 15, 17, 18, 20–24 and 30 [leak](#cross-campaign-leaks). |
| `C4_80` | Its structures 192–210 add to flags 45–65, which no later mission reads. A loss ends the career. |

## Campaigns 5 and 6

| Mission | What it carries forward |
|---|---|
| `C5_00` | Its GENERATOR (133) and gun towers 134–136 add 1 to flags 20–23, and `C5_20` places its structures 136–139 collapsed; its structure groups 139 and 140 put out of the fight add to flag 24, which picks `C5_20`'s briefing ("Since the strike against the generator failed" for 0, "Since you destroyed their base" otherwise). Its mech 132 put out of the fight adds 1 to flag 15: `C5_20` places its mech 132 and group 141 only while flag 15 is 0, and `C5_31` its mech 130. |
| `C5_20` | Its mechs 132–135 add 1 to flags 15–18, 132's record only while flag 15 is 0, and its group 142 to 19. A loss plays `C5_31`, which places mechs 130, 133 and 134 only while flags 15, 17 and 18 are 0. |
| `C5_50` | Its 18 Skimmers (flyers 149–166) each add 1 to flag 30. `C5_70` adds the Cybrid flyer groups 187–191 while flag 30 is below 15, 10, 7, 5 and 3, and its briefing words the relief from airstrikes by it, for 0, 1, 2–5, 6–14 and 15–20. |
| `C5_70` | A loss ends the career. |

## Campaign 7

| Mission | What it carries forward |
|---|---|
| `C7_0A` | Its Bulldogs (mechs 80 and 81) add to flag 70, and its eight supply depots 88–95 to flag 71, which pick its own debriefing. |
| `C7_1A` | Its structure group 73 adds 1 to flag 72, which no mission reads. |
| `C7_6A` | Its SUPPLY DEPOT (118), HERC HANGARs (120 and 119) and HERC FACTORY (115) each store 4 in flag 9, 11, 12 and 13 when destroyed: four units each of `ATLAS AUTOCANNON`, `10 MISSILE ARRAY`, `PARTICLE BEAM` and `EM PULSE CANNON`. |
| `C7_7A` | A win ends the career won, a loss lost. |

## Persistent bases

A base that missions of one campaign share carries its damage between them, one flag per structure. The writer's structure adds 1 to its flag when it goes out of the fight, mostly through an action it names, and the reader repeats its own structure's record under a condition that the flag is above 0, with a starting condition. Unlike ES2's ([persistent bases](../retail/campaign-continuity.md#persistent-bases)), many readers place the structure damaged rather than collapsed.

| Written in | Flags | Read in | Starting conditions |
|---|---|---|---|
| `C1_00` | 15–34 | `C1_10` | all 0 |
| `C1_40` | 40–45 | `C1_50` | 50, 50, 0, 0, 75, 50 |
| `C1_50` | 50–55 | `C1_60` | 50, 50, 20, 20, 0, 0 |
| `C1_60` | 60–65 | `C1_70` | 70, 70, 70, 70, 0, 0 |
| `C2_00` | 22–25 | `C2_11` | all 0 |
| `C2_11` | 27–30 | `C2_20` | 10, 20, 50, 60 |
| `C2_20` | 32–35 | `C2_60` | 20, 0, 50, 5 |
| `C2_60` | 37–40 | `C2_70` | all 0 |
| `C4_00` | 15–33 | `C4_20` | [above](#campaign-4) |
| `C4_00`, `C4_50` | 15–33 | `C4_80` | [above](#campaign-4) |
| `C4_20` | 45–63 | `C4_31` | all 75 |
| `C4_31` | 75–93 | `C4_50` | 50, 50, 90, then 0 |
| `C5_00` | 20–23 | `C5_20` | all 0 |

`C1_10` tests flags 23 and 31, for its structures 194 and 202, which no gun tower of `C1_00` writes.

## Cross-campaign leaks

Most flags from 15 to 65 have writers in more than one campaign, and the writes of one campaign reach the conditions and choices of the later campaigns on its route. Each row is a write that a later mission reads on some route, after the clears above:

| Written in | Flags | Read in | Effect | Route |
|---|---|---|---|---|
| `C0_1A`'s HERC FACTORY | 20 | `C1_10` | its structure 191 collapsed | through campaign 1 |
| | | `C2_10` | its debriefing counts one more of its five structures destroyed | through campaign 2 |
| | | `C4_20`, `C4_80` | structure 206 at 10; 197 at 75 | 0 → 1 → 4 |
| | | `C5_20` | structure 136 collapsed | every |
| any of `C0_5A`'s eight structures | 21 | `C1_10` | structure 192 collapsed | through campaign 1 |
| | | `C4_20`, `C4_80` | structure 207 at 10; 198 at 75 | 0 → 1 → 4 |
| | | `C5_20` | structure 137 collapsed | every |
| `C1_00`'s gun towers | 15–22, 24–30, 32–34 | `C4_20`, `C4_80` | their structures by [`C4_00`'s flags](#campaign-4), and `C4_80`'s briefing | 0 → 1 → 4 |
| | 15, 17, 18, 20–22, 24 | `C5_20`, `C5_31` | `C5_00`'s and `C5_20`'s results ([campaigns 5 and 6](#campaigns-5-and-6)) | through campaign 1 |
| | 30 | `C5_70` | one more Skimmer counted | 0 → 1 → 4 |
| `C1_00`'s factory, depot and hangar | 35 | `C3_6A` | its debriefing on the Rhino's pilot | 0 → 1 → 3 |
| | 35 | `C4_80` | its briefing's turrets below 100% | 0 → 1 → 4 |
| `C1_00`'s depot | 36 | `C4_20`, `C4_50` | the last escort mission failed, in their text | 0 → 1 → 4 |
| `C1_40`, `C1_50`, `C1_60` | 45, 47, 48, 50–55, 57, 58, 60–63 | `C4_31` | its structures 205, 207, 208, 210–215, 217, 218 and 220–223 at 75 | 0 → 1 → 4 |
| `C1_70` | 75, 77, 78 | `C4_50` | structure 205 at 50, 207 at 90, 208 collapsed | 0 → 1 → 4 |
| | 70, 71 | `C7_0A` | its debriefing counts its HERC FACTORY as a Bulldog put down and its REFINERY as a supply depot lost | through campaign 1 |
| `C2_00`'s gun towers | 22–24 | `C5_20` | structures 138 and 139 collapsed, and its briefing | 0 → 2 → 3, `C2_00` lost |
| `C2_10` | 20 | `C5_20` | structure 136 collapsed | 0 → 2 → 3, `C2_00` won |
| `C2_11`'s gun towers | 31 | `C3_0A` | its debriefing's warning about the radar bases | 0 → 2 → 3, `C2_00` lost |
| `C2_20`'s structure group 146 | 15 | `C5_20`, `C5_31` | mech 132 and group 141 absent; mech 130 absent | through campaign 2 |
| `C2_20`'s tower 141 | 35 | `C3_6A` | its debriefing on the Rhino's pilot | through campaign 2 |
| `C4_00`, `C4_50` | 17, 18, 20–24, 30; and 15 from `C4_50` | `C5_20`, `C5_31`, `C5_70` | as `C1_00`'s | 0 → 1 → 4 |

`C4_30`'s clear, when the player comes within its area, removes every write to flags 15–35 made before it, `C4_00`'s and the earlier campaigns' alike, from what `C4_80` and campaign 5 read; `C4_31`'s never fires, so after a lost `C4_20` they reach both. `C3_0A`'s clear of flag 30 keeps everything before it from `C5_70` on the routes through campaign 3.

A choice whose ranges stop short of the leaked value shows none of its texts ([reading a block](formats/eng-mission-text.md#reading-a-block)): `C3_6A`'s choice on flag 35 has texts for 0 and 1 only, `C3_0A`'s on flag 31 for 1 only.

## Single missions in a career

The single missions a position draws test flag 1, the campaign, to pick their opponents' random tables and their header patches: `SM_ASS01`'s mechs 64–67 take key 54 below campaign 4, 55 in campaigns 4 and 5, and 56 above 5. A single mission played from the menu has flag 1 at 99 ([the flags](formats/msn-mission-file.md#the-flags)).

They write only flags 7 and 96–99, which no campaign mission reads. `SM_RCN02` and `SM_RCN03` count their structures in flag 99 but pick their debriefing's text by flag 96, which only `SM_RCN01` writes: from the menu, where the load zeroes the flags, the text is the one for 0; in a career, it is the one for the count the last `SM_RCN01` left.

## Weapon units

The shell stocks one unit of a weapon per count in flags 8 to 14 after every career mission ([reading the results](shell/between-missions.md#reading-the-results--shell_processmissionresults-00038eb5)), whatever the outcome:

| Flag | Weapon | Written by |
|---|---|---|
| 8 | 13, `JAMMER POD` | `C0_1A`: 3 when any of its Mongooses and Scorpions goes out of the fight |
| 9 | 2, `ATLAS AUTOCANNON` | `C0_6A`: 1 per gun tower destroyed; `C7_6A`: 4 for its SUPPLY DEPOT |
| 10 | 8, `STARBURST LASER` | no mission |
| 11 | 11, `10 MISSILE ARRAY` | `C7_6A`: 4 for a HERC HANGAR |
| 12 | 12, `PARTICLE BEAM` | `C7_6A`: 4 for a HERC HANGAR |
| 13 | 4, `EM PULSE CANNON` | `C7_6A`: 4 for its HERC FACTORY |
| 14 | 3, `ELECTRON FLUX` | no mission |

The numbers index the equipment state as resupply's do ([resupply](shell/between-missions.md#resupply)), and the names are the equipment's ([the retail files](formats/bst-battle-sets.md#the-retail-files)).

## Backups

ES1 has no counterpart of ES2's REPLAY MISSION? ([replaying a mission](../retail/campaign-continuity.md#replaying-a-mission)): a career whose pilot is lost, or whose last campaign ended it, goes on only from a backup ([moving on](shell/between-missions.md#moving-on)). A backup holds the career record as it stood when it was made, flags included, and RESTORE copies them back into the shell's array with the rest of the record ([RESTORE](shell/career.md#restore)), so the restored career sees the flags of the point it was saved at, with no trace of the attempt after it.

## Unreachable branches

| Mission | Branch | Why it is never taken |
|---|---|---|
| `C0_4A` | The debriefing line "And you recovered the Pulse Cannon Prototype", and an `EM PULSE CANNON` unit | Action 37, whose area of radius 150,000 around (0, 0) holds the squad's start, writes flag 13 with operation 13, `0xd`, the out-of-action report's code for storing 1; `Action_Activate` acts on 5 and 6 only. Mech 45 (GUNSLING) going out of the fight sets the flag to 0. The debriefing would read flag 13 after the shell had stocked from it and cleared it in any case. |
| `C3_0A` | The second text of debriefings 4 to 6's choice on flag 30, "You might find that you will have more success obtaining information if" | The mission clears flag 30 at its start and nothing in it adds to the flag. |
| `C4_00` | Flag 15, and so `C4_20`'s structure 201 at 75 and `C4_80`'s 192 at 99 after `C4_00` | Action 64, the action for flag 15, has no area and no record names it; structure 187 names action 65, as structure 188 does, so 187's destruction marks flag 16. |
| `C4_31` | Its clear of flags 15–35 at its start | Its 21 actions share an area on the squad's start whose radius word is −1, a radius of −10 ([trigger areas](simulation/mission-groups.md#trigger-areas)). The area holds a position less than −10 from its point, and no distance is. |
| `C4_50` | Its clear of flags 45–65 at its start | The same, with an area of radius −10. No mission after it reads those flags. |
| `SM_RCN02`, `SM_RCN03` | Their debriefing's text for the structures destroyed | They count them in flag 99 and read flag 96 ([single missions in a career](#single-missions-in-a-career)). |

## Rejected readings

| Reading | Why it is wrong |
|---|---|
| A new campaign starts with clear flags, since `Roster_AdvanceCareer` clears the record's flags when the campaign changes. | The clear is of the record's words only. The next mission's load keeps the shell's array, and the save at its end stores the array over the cleared words ([a new campaign keeps them](#the-flags)). |
| `C4_31` and `C4_50` clear their flags at their start, as `C3_0A` and the single missions do with the same actions. | Their area's radius is −10, which no distance is below ([unreachable branches](#unreachable-branches)). |

## Open

- **Open:** whether the player starts on one of `C0_6A`'s three areas of radius 10, at (250000, 200000), (300000, −150000) and (0, −300000), whose actions 86 and 87 set flags 7 and 9 to 0; from the start they clear nothing, later they take back its `ATLAS AUTOCANNON` units. `HercWorks.Query flag` finds no squad start for `C0_6A`.
