# GO.EXE — the `.BIN` string tables

ES1's shell keeps its menu text, file names and spoken-message text in `.BIN` string tables, ES2's container ([ES2's `.BIN` string tables](../../retail/formats/weapons-dat.md#the-bin-string-tables)). 44 of `SHELL0.VOL`'s 54 and `ZONES.VOL`'s one are that container as ES2 has it. The ten `ENG\*_TEXT.BIN` (`C0`–`C3`, `D0`–`D3`, `G0`, `T1`) put an `int16` version word, 2, in front of it: they hold the lines of the talking-head messages, each line read with the lip-sync record of the same number. Addresses are `ES1GO` image addresses ([the X-32 executable](x32-executable.md#the-image)); ES2's are VSHELL's.

## The table

`Text_LoadDataFile` (`00018755`) reads a table from a stream as VSHELL's `Text_LoadDataFile` (`0040828a`) does: an `int32` count into `+8`, an `int32` pool size into `+0xc`, count × 2 bytes of offsets into a new array at `+0`, and the pool into a new array at `+4`. It returns 1 when the stream status is 0 and 0 otherwise; ES2's asserts on a stream error, ES1's does not. `TextTable_CtorFromStream` (`00018695`) zeroes `+0`, `+4` and `+8` of a 16-byte table, allocating it when given none, and reads it; `TextTable_Dtor` (`000186db`) frees both arrays, and the table when bit 0 of its flags is set. `Text_GetString` (`00018717`) returns the pool plus the index's offset, with no bounds test.

## The dialog text files

| Bytes | Field |
|---|---|
| 2 | `int16` version, 2 |
| 4 | `int32` *n*, the count of lines |
| 4 | `int32`, the pool's size in bytes |
| 2 × *n* | `uint16` offsets of the lines from the pool's first byte |
| … | the pool: the lines, each with its NUL, in order |

| File | Lines |
|---|---|
| `C0`–`C3_TEXT.BIN` | 9 each |
| `D0`–`D3_TEXT.BIN` | 8 each |
| `G0_TEXT.BIN` | 55 |
| `T1_TEXT.BIN` | 41 |

The expansion's `PSHELL2.VOL` adds `C4_TEXT.BIN`, `D4_TEXT.BIN` and `G1_TEXT.BIN` under `eng\`, `fre\` and `ger\` ([the expansion](bst-battle-sets.md#the-expansion)). Each is this layout but `fre\D4_TEXT.BIN`, which has no version word: it is the plain table, 8 lines in 450 bytes. The expansion's `Dialog_LoadFromFile` (`ES1XGO 00019580`) is the base's ([the load](#the-load)), so it reads that file's count's low word, 8, as the version and builds no box: in French, kind 4, the debriefing line of a career mission in battle set 1's campaigns 1 and 2 ([the expansion's message box](../shell/message-box.md#the-expansions-message-box)), shows no text and no face.

### The load

`Dialog_LoadFromFile` (`00018c36`) is the loader of the dialog record at `0009afc8` for these files, as `Dialog_LoadConditional` is for the `.ENG` blocks ([Reading a block](eng-mission-text.md#reading-a-block)). It deletes the record's box (`Dialog_DeleteBox`, `00018d93`) and stream, opens the path through `VolRStream_CtorFromPath`, and reads the version word into `+4`. Version 0 makes a `DefaultDialogBox` (`DefaultDialogBox_Ctor`, `00019149`), which shows `This is a Default Dialog Box.` and reads nothing more; version 2 a `DigitalDialogBox`; any other version leaves no box. It closes the stream.

`DigitalDialogBox_Ctor` (`00019279`), given the record and two words *a* and *b*, builds the `DialogBox` base (`DialogBox_Init`, `00019b25`), stores the vtable `0007ef04`, and reads the table from the record's stream, which stands after the version word. It sets the font to `000aacda` and the box with `DigitalDialogBox_SetRect` (`000193ee`), copies line number word `MessageBox_Line` (`000aad5c`) into a new buffer at `+0x15`, lays the text out with `DialogBox_Layout` ([laying out the text](../shell/message-box.md#laying-out-the-text)), starts the line's talking head with `maybe_SncList_PlayEntry` (`000453be`) on the player `Shell_LipSyncPlayer` (`0009afd4`) with *a* and *b* ([loading a line](../shell/message-box.md#loading-a-line)), and frees the table. One line of the file is shown per load.

Where the box stands by the backdrop, and how it is laid out, drawn and paged, is [the text box](../shell/message-box.md#the-text-box)'s; which file and line each kind of message loads, and the words *a* and *b*, are [the kinds](../shell/message-box.md#the-kinds)'.

## The expansion's shell text

**The expansion's `eng\watext.bin` has 310 lines where `SHELL0.VOL`'s has 272, and every line from `0x23` on is at a new number.** It is `PSHELL2.VOL`'s, which hides the copies in `PSHELL0.VOL` (275 lines) and `PSHELL1.VOL` (276) ([the expansion](bst-battle-sets.md#the-expansion)); `fre\watext.bin` and `ger\watext.bin` are its French and German ([the expansion's languages](bst-battle-sets.md#the-expansions-languages)). The expansion's shell reads every line at its new number in both battle sets. From the base's numbering:

| Base lines | Expansion's | What the expansion inserts |
|---|---|---|
| `0x00`–`0x22` | the same | |
| `0x23`–`0x3e` | + 1 | APOCALYPSE at `0x23`, after the eight chassis names |
| `0x3f`–`0x54` | + 5 | `0x40`–`0x43`, the new weapons' lines such as "[??] ELF 2" |
| `0x55`–`0xa0` | + 9 | `0x5a`–`0x5d` |
| `0xa1`–`0xb7` | + `0xd` | `0xaa`–`0xad`, such as "???% ELF 2" |
| `0xb8`–`0xe2` | + `0xe` | `0xc5`, DIFFICULTY: |
| the weapon names, from `0xd5` | from `0xe3`, 22 lines to `0xf8` | the expansion's five weapons ([the expansion's equipment](bst-battle-sets.md#the-expansions-equipment)) |
| `0xe6`–`0xe9` | + `0x13` | |
| the range lines | rebuilt, from `0xfd` | |
| `0xf8`–`0x105` | + `0x1b` | |
| `0x106`–`0x10f` | + `0x23` | |
| | `0x133`–`0x135` | TONS, KPH and WEAPONS |

`HercWorks.Query bin eng\watext --install` *the expansion's install* *line*… prints each archive's copy of a line. Which reader takes which line is in each screen's doc: the menus' lists, numbers and buttons ([the expansion's menus](../shell/menus.md#the-expansions-menus)), the career's statistics ([career statistics](../shell/career.md#the-expansions-career-statistics)), the results panel ([the expansion's debriefing](../shell/debriefing.md#the-expansions-debriefing)) and the HERC's status lines ([the expansion's resource file](herc-diagrams.md#the-expansions-resource-file)).

## Open

- **Open:** whether every line of a file is reachable: the line numbers of [the kinds](../shell/message-box.md#the-kinds) against each file's count.