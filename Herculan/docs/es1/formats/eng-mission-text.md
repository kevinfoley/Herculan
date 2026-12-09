# GO.EXE — .ENG mission text

Each ES1 mission's briefing, objective list and debriefings are in a `.ENG` file beside its `.MSN` in `ZONES.VOL`'s `MSN\` folder. The shell, `GO.EXE`, shows the briefing on the war map, writes the objectives to `data\object.str` for the simulator, and shows one of the debriefings after the mission, picked by how the mission went. A piece of text can vary with a campaign flag. The file shares only its name with ES2's `.ENG`, a table of id-keyed lines that the mission load reads ([ES2's `.ENG`](../../retail/formats/msn-mission-file.md#the-eng-string-table)): ES1's is a set of tagged text blocks, and its mission load reads none of it ([`msn-mission-file.md`](msn-mission-file.md)). Addresses are `ES1GO` image addresses unless `ES1DBSIM` is named ([the X-32 executable](x32-executable.md#the-image)).

## Which file

`Mission_SetTextPath` (`000364be`) copies the mission's path from `000aad14`, `msn\<name>.msn`, to `000aad2a` and replaces everything from its first `.` with `.eng`. It finds the `.` with `strchr` and writes through the answer with no test, so a path with no `.` would write through a null pointer; every retail mission name ends `.MSN`. The three functions that build the mission path call it after their `sprintf` (`00015a13`, `00036649`, `000366c1`). So `B0_C0_0A.MSN`'s text is `B0_C0_0A.ENG`.

`Mission_WriteRestore` (`0003634b`) saves both paths to `data\restore.dat` (file-name entry 8 of `cfg\filename.bin`, assert at `mission.cpp` line `0x55`): the mode word `000aad56`, the word `Mission_Kind` (`000aad5a`), which after the mission load holds the mission's header word 3 ([loading a mission](msn-mission-file.md#loading-a-mission), step 6), then each path as an `int16` length counting its NUL and the path with its NUL, the `.msn` path first. It opens the file with `FileRWStream_Ctor` and does not remove it first, so a restore shorter than the one before leaves that one's tail after it ([the stream](script-dat.md#writing)). `Mission_ReadRestore` (`00036512`, assert at line `0x75`) reads them back in that order into `000aad56`, `000aad5e`, `000aad14` and `000aad2a`: the second word lands in `000aad5e`, not in the `000aad5a` it was written from, and each path is exactly its length's bytes, read with no bound against the buffers, which lie `0x16` bytes apart. `MsnGen_LoadMission`'s two callers (`Career_StartMission`, `00016e93`; `SingleMission_Start`, `00036807`) call the writer; `Shell_OpenFirstScreen` (`0003ba47`) calls the reader.

Of the 79 files, 77 belong to the 77 `.MSN`. `B4_C1_20.ENG` and `B4_C1_30.ENG` have no `.MSN` and are byte for byte `B0_C1_20.ENG` and `B0_C1_30.ENG`, the texts of the two missions [in another layout](msn-mission-file.md#a-file-in-another-layout). `SM_RCN03.ENG` is byte for byte `SM_RCN02.ENG`.

The expansion adds French and German text in this layout ([the expansion](bst-battle-sets.md#the-expansion)): `PZONES.VOL` a `.FRE` and a `.GER` beside 60 of the retail `.ENG`, and `PZONES1.VOL` an `.ENG`, `.FRE` and `.GER` for each of its 37 missions. The expansion's `Mission_SetTextPath` (`ES1XGO 00033754`) cuts the copy at its first `.` and appends `.eng`, `.fre` or `.ger` for the shell's language, `Shell_Language` (`ES1XGO 00077c44`) 0, 1 or 2 ([the expansion's languages](bst-battle-sets.md#the-expansions-languages)), and nothing for another value, which leaves the path with no extension.

## The layout

All values are little-endian. The file is an `int16` version, 1 in every file, and then blocks to the end of the file:

| Bytes | Field |
|---|---|
| 4 | the tag: `BRF:` the briefing, `OBJ:` the objectives, `DEB:` a debriefing |
| 4 | `int32`, the count of the bytes that follow, to the block's last byte |
| 2 | `int16`, the sum of the lengths of the block's literal pieces |
| 2 | `OBJ:` only: `int16`, the count of its pieces |
| … | pieces, each led by a byte: 1 a literal, 2 a choice |
| 1 | `0x10`, the end |

Every file has one `BRF:` block, first, then eight or nine `DEB:` blocks, and one `OBJ:` block in 72 files:

| Files | Blocks |
|---|---|
| 39 | `BRF` `OBJ` 8 × `DEB` |
| 25 | `BRF` `OBJ` 9 × `DEB` |
| 5 | `BRF` 8 × `DEB` |
| 5 | `BRF` 8 × `DEB` `OBJ` |
| 3 | `BRF` 9 × `DEB` `OBJ` |
| 2 | `BRF` 9 × `DEB` |

**A literal piece** is byte 1, an `int16` length counting the NUL, and the text with its NUL.

**A choice piece** picks one of several texts by the value of a [campaign flag](msn-mission-file.md#the-flags):

| Bytes | Field |
|---|---|
| 1 | 2 |
| 2 | `int16`, the flag's index |
| 2 | `int16` *n*, one more than the count of texts |
| 2 × *n* | `int16` offsets: of each text, and last of the end of the texts, each from the byte after the ranges |
| 4 × *n* | *n* pairs of `int16`: the lowest and highest value of the flag that picks each text, and last a pair the loader does not test |
| … | the texts, each an `int16` length counting the NUL and the text with its NUL |

In the retail files the texts follow one another from offset 0, the last offset is where the texts end, and the untested pair is 0, 0. Choices appear in `BRF:` and `DEB:` blocks only, 197 of them, with *n* from 2 to 9, on 23 flags.

The pieces of a block are one text: the literal pieces end mid-sentence where the author cut them, and a piece's text runs on from the last character of the one before it.

## Reading a block

`Dialog_LoadConditional` (`00018cdb`) loads a block into the shell's dialog record, `Shell_Dialog` (`0009afc8`), for both the briefing and the debriefing ([the dialog record](../shell/message-box.md#the-dialog-record)). It deletes the box it held (`Dialog_DeleteBox`, `00018d93`) and its stream, opens the file through `VolRStream_CtorFromPath`, and reads the version. When it is 1 the box is a `ConditionalDialogBox` built from the block; any other version leaves no box. It closes the stream.

`ConditionalDialogBox_Ctor` (`00019453`) takes the block's ordinal among the blocks of its tag and the tag:

1. `Stream_FindNthTag` (`0004b6d6`) finds the tag's occurrence of that ordinal, counting from the byte after the version. It calls `Stream_FindTag` (`0004b658`) once more than the ordinal. `Stream_FindTag` reads a byte at a time, stepping through the tag while the bytes match it and starting again from the tag's first byte at a byte that does not, without testing that byte against the first; it stops when the whole tag has matched, the stream after it, or at the end of the stream, when it seeks back to where the search began. So a block is found by its tag's bytes, not by the counts, and an ordinal past the tag's last block reads the last block. In every retail file a raw search for each tag finds exactly the blocks of that tag.
2. It reads the `int32` count and the `int16` sum, and does not use the sum. A count of 0 sets the text `+0x15` and the slots `+0x1b` to 0 and does not lay the box out, so its slot, page and line counts stay the 0 `DialogBox_Init` left; no retail block has a count of 0. Otherwise it allocates that many bytes for the text: more than the text needs, since the count also covers the block's lengths and piece bytes.
3. It reads a piece byte and handles pieces until it reads `0x10`. A literal's text is read to the end of the text so far, over the NUL of the piece before it. A choice reads the flag's value with `MissionVar_ReadFlag` (`0003628d`), the counts, the offsets into a stack array with room for ten, and then tests each pair but the last: of the pairs whose range holds the value, inclusive at both ends and signed, the last one picks its text. It notes the stream's position, reads the picked text, if any, at that position plus its offset onto the text so far, and seeks to that position plus the last offset. A byte other than 1, 2 or `0x10` is passed over.
4. It lays the text out in the box ([laying out the text](../shell/message-box.md#laying-out-the-text)).

`MissionVar_ReadFlag` opens `data\mission.var` (file-name entry 5; assert at `mission.cpp` line `0x4b`), seeks to twice the index and returns the `int16` there.

## The briefing

The war map shows block 0 of `BRF:` in its text box, a page at a time ([the war map's briefing](../shell/war-map.md#the-briefing)).

## The debriefing

The debriefing screen shows one `DEB:` block in its text box, `DebriefingMenu_Ctor` (`0002c422`) loading the block whose ordinal is the mission's outcome, the word `000aad58` ([which text](../shell/debriefing.md#which-text)).

In a career its choices read the `data\mission.var` that `Shell_OpenFirstScreen`'s `Career_Save` writes from the shell's flags before any screen opens ([the first screen](../shell/menus.md#the-first-screen--shell_openfirstscreen-0003ba47), [saving](../shell/career.md#saving--career_save-000168b0)): the simulator's flags as `Shell_ProcessMissionResults` left them, flag 0 the ordinal and flags 8 to 14 already 0 ([reading the results](../shell/between-missions.md#reading-the-results--shell_processmissionresults-00038eb5)).

## The objectives

`Mission_WriteObjectives` (`00018824`), which `Shell_PrepareMission` (`0002a523`) calls with the `.eng` path, finds the file's first `OBJ:` block (`VolRStream_CtorFromPath`, `Stream_FindNthTag`(0, `OBJ:` at `0007ee30`)) and writes its pieces to `data\object.str` (file-name entry 6, through `Path_ApplyAltDrive`) for the simulator. It reads the `int32` count, the `int16` sum and the `int16` piece count, and then for each piece a byte it does not test, so a choice piece would be read as a literal, the `int16` length and the text. With a piece count of 0 it allocates neither of its two arrays, and the frees at its end test the two locals they would be in, which it never set. With no `OBJ:` block it writes nothing and leaves any `data\object.str` as it was. Otherwise it removes the old file and writes, through a `FileRWStream` (assert at `dialog.cpp` line `0x56`):

| Bytes | Field |
|---|---|
| 4 | `int32`, the count of the bytes after it, written as 9999 and set once the rest is written |
| 2 | `int16`, the count of objectives |
| per objective | `int16` length counting the NUL, the text with its NUL, and a 0 byte |

That is a string table of one group ([ES2's `.STR` layout](../../retail/formats/str-strings.md#layout)), the 0 byte each text's count of attributes. Each literal piece of an `OBJ:` block is one objective, and the retail blocks hold only literals. The simulator's objectives panel (`F11`) reads the file as a string table and shows its first seven lines that are not empty ([the objectives panel](../simulation/status-and-objectives-panels.md#the-objectives-panel--objectivespanel_ctor-0004a1b4)).

## Rejected readings

| Reading | Why it is wrong |
|---|---|
| The leading `01 00` is a record count, as ES2's `.ENG` opens | It is a version: `Dialog_LoadConditional` builds a box from the file only when it is 1, and the blocks run to the end of the file without a count |

## Open

- **Open:** whether, outside a career, anything writes the shell's flags `000ab244` back to `data\mission.var` before [the debriefing's block](../shell/debriefing.md#which-text) is read. `Shell_OpenFirstScreen` calls `Career_Save` in mode 1 only, so the obvious answer is that a single mission's debriefing reads the simulator's file as it wrote it.
- **Open:** why `Mission_ReadRestore` reads the word written from `Mission_Kind` (`000aad5a`) into `000aad5e`, and what the two words hold.
