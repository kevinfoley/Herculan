# GO.EXE — the shell's animation and lip-sync lists

**The shell finds the files its animations and talking heads play through lists of file names.** `cfg\tm_files.dat` groups the `.TTM` animation scripts, and each `snc\<k>_FILES.DAT` names, for one talking head's text file, its lip-sync script and, per line of text, the line's lip-sync file and sound. Both are built from the shell's [name lists](bst-battle-sets.md#name-lists): a count byte and that many names of up to 13 bytes with their NUL, a count of 0 followed by one byte that is skipped. Addresses are `ES1GO` image addresses ([the X-32 executable](x32-executable.md#the-image)).

## The animation lists

```
byte     list count
list count x name list
```

`TtmLists_Load` (`00011dfc`) opens `cfg\tm_files.dat` through `VolRStream_CtorFromPath` and reads the count into the byte `0007e714`. When it is not 0 it deletes the array at `0007e710`, when there is one, through `StrList_Dtor`, makes an array of that many 6-byte lists (`00011eae`), and reads each with `StrList_Read`. It closes and destroys the stream. `es2_xref.py` finds one call, from `Shell_OpenFirstScreen` (`0003ba47`). `ShellBackdrop_OpenGroupTtms` (`00011f19`), which every backdrop change calls, reads `0007e710` and `0007e714` and opens the names of list (group / 1000 − 1) ([the group's scripts](../shell/menus.md#the-backdrop)).

The retail file holds seven lists:

| List | Names |
|---|---|
| 0, 1 | none |
| 2 | `C0_BRD.TTM`, `C0_BRJ.TTM`, and the same for `C1` to `C3`: 8 |
| 3 | `ELEV_L.TTM`, `ELEV_R.TTM`, `NUMBERS.TTM`, `SOUNDS.TTM`, … `TOMWELD1.TTM`, `COLWELD1.TTM`: 25 |
| 4 | `C0_BLNK.TTM` to `C3_BLNK.TTM` |
| 5, 6 | none |

Each empty list is its count 0 and a skipped byte 0.

## The expansion's ARMAMENT list

**The expansion's `cfg\ANIMFILE.DAT`, in `PSHELL2.VOL`, names the ARMAMENT animations that the base game's shell builds from name patterns.** It is one name list. `Menu_OpenControlTtms` (`ES1XGO 00034aa4`), for control 1803, reads it on each build into the list `Menu_ArmamentTtmList` (`ES1XGO 00093484`) with `StrList_Read` (`ES1XGO 0001f890`), which first frees the names the list holds with `StrList_Free` (`ES1XGO 0001f980`) and otherwise reads as the base game's `StrList_Read` does. It opens the script each name gives into handle byte *i* of the 27 at `Menu_ControlTtmHandles` (`ES1XGO 00093468`) with `Ttm_Open`(0, 0, the dword `ES1XGO 00077c18`, name), runs each that opened once, and hides every one of the 27 bytes that is not `0xff` with mode 2, as the base game's opens its 18 ([the animation](../shell/arming.md#the-animation)). The expansion's `Ttm_Open` (`ES1XGO 00041ab8`) answers `0xff` for an empty name before it takes a handle. For any other control the opener sets the 27 bytes to `0xff`.

`Menu_BuildFromDlg` gives the control (`ES1XGO 0001e84c`, the base game's class with its vtable at `ES1XGO 0007746c`) the maximum `0x1b`, so its slot `+0x20` steps through all 27 bytes, and its destructor closes the 27 with `Menu_CloseControlTtms` (`ES1XGO 00034b80`). ARMING passes the control's slot `+0x24` a weapon as its own number, so the weapons 0 to 21 show their own scripts, and a missile type as 22 + the type ([the expansion's ARMING](../shell/arming.md#the-expansions-arming)).

The retail list holds 26 names:

| Entries | Names |
|---|---|
| 0–4 | `W1800W00.TTM` to `W1800W04.TTM` |
| 5 | empty |
| 6–13 | `W1800W06.TTM` to `W1800W13.TTM` |
| 14–17 | empty |
| 18–21 | `W1800W18.TTM` to `W1800W21.TTM` |
| 22–25 | `W1800R00.TTM` to `W1800R03.TTM` |

So the weapons' scripts sit at their weapon numbers, the four new weapons are 18 to 21, and the missile types move from 14–17 to 22–25. The empty names leave 5, the grenade launcher, and 14 to 16, the special weapons, with no script, where the base game's shows `W1800W05` and the missile types' first three.

**Byte 26 is handle 0.** The list's 26 names never write it, and nothing but the opener's `0xff` for another control does, and the expansion's menus hold no other kind-17 record than 1803's in `dlg\menu1800.dlg` ([the kinds](dlg-menu-dialogs.md#the-kinds)). It lies past the image's file bytes, in memory the image starts zero-filled, so each ARMAMENT build hides whichever script holds handle 0, and leaving ARMAMENT closes it ([Open](#open)).

## The lip-sync lists

```
byte     line count
if line count > 0:
  name of up to 32 bytes with its NUL     -- a .TTM script
  line count x name list
```

`maybe_SncList_Load` (`000455dc`) reads a list when a message's line is loaded ([loading a line](../shell/message-box.md#loading-a-line)); which list a message kind takes, and the line number that picks the line's names, are [the kinds](../shell/message-box.md#the-kinds)'.

| File | Script | Lines |
|---|---|---|
| `C0`–`C3_FILES.DAT` | `C<k>_SYNC.TTM` | 9 each |
| `D0`–`D3_FILES.DAT` | `D<k>_SYNC.TTM` | 8 each |
| `G0_FILES.DAT` | `G0_SYNC.TTM` | 55 |
| `T0_FILES.DAT` | `T1_NU.TTM` | 43 |
| `T1_FILES.DAT` | `T1_AN.TTM` | 43 |

Every line's list holds two names, a `.SNC` and then a `.RAW` (`C0_01000.SNC`, `C0_01000.RAW`): the line's [lip-sync script](snc-lip-sync.md#the-shells-scripts) and its sound. `D0_FILES.DAT`'s lines name `C0_10000.SNC` to `C0_13000.SNC`, its last two the same pair, and `D3_FILES.DAT`'s open with `C3_1…`; `T0_FILES.DAT` and `T1_FILES.DAT` differ only in their script's name. The line counts are those of the matching `ENG\<k>_TEXT.BIN` but for `T1`, whose text file holds 41 lines ([the dialog text files](bin-string-tables.md#the-dialog-text-files)); there is no `T0_TEXT.BIN`.

The expansion's `PSHELL2.VOL` adds three lists, and the expansion's message box picks among 15 ([the expansion's message box](../shell/message-box.md#the-expansions-message-box)):

| File | Script | Lines |
|---|---|---|
| `C4_FILES.DAT` | `C4_SYNC.TTM` | 9, `C4_01000` to `C4_09000` |
| `D4_FILES.DAT` | `D4_SYNC.TTM` | 8, `C4_10001` to `C4_13003` |
| `G1_FILES.DAT` | `G0_SYNC.TTM` | 47, `G0_10000` to `G0_10021`, `G0_11000` to `G0_11010` and `G0_12000` to `G0_12013` |

Their line counts are those of `C4_TEXT.BIN`, `D4_TEXT.BIN` and `G1_TEXT.BIN`, and `G1_FILES.DAT`'s three runs are battle set 1's three campaigns' opening lines. `PSHELL2.VOL` and `PSHELL1.VOL` hold the same `SNC\G0_GFILE.DAT`, the German list of kind 2's lines in battle set 0: `G0_FILES.DAT`'s 55 lines in this layout and 1,498 bytes but for 34, lines 15 to 44 each naming the `.RAW` of the line before, from `G0_03005.SNC` with `G0_03004.RAW` to `G0_07002.SNC` with `G0_07001.RAW` ([Open](#open)).

`SNC\CO_FILES.DAT`, with the letter O, is 221 bytes: `01 0A`, then `C0_SYNC.TTM` and nine two-name lists naming `C01000.SNC`, `C01000.RAW` to `C09000.SNC`, `C09000.RAW`. Read by `maybe_SncList_Load`'s rule it is one line under a script name that begins with the byte `0A`, with bytes left after it. A byte search of `GO.EXE` and `DBSIM.EXE` for `co_files` finds nothing, where the same search of `GO.EXE` finds `c0_files`, and the eleven names at `0008271c` do not include it.

## Open

- **Open:** what `CO_FILES.DAT` is, which nothing found names.
- **Open:** whether `G0_GFILE.DAT`'s lines 15 to 44 match the German voices in `graw\`: each names the `.RAW` of the line before, so under `-G` each would play the sound filed under the line before's number.
- **Open:** which script holds handle 0 when the expansion builds ARMAMENT, which [its ARMAMENT list](#the-expansions-armament-list)'s byte 26 hides and then closes, and what the player sees of it: a retail check of the hangar's animations after a visit to ARMAMENT, and of ARMAMENT's on a second visit.
