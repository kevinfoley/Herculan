# DBSIM.EXE and GO.EXE — digital sounds

**ES1's sound effects, voice lines and spoken lines are bare sample data: each file is the sound and nothing else.** ES2's are RIFF WAVs ([ES2's sample format](../../retail/formats/sound-samples.md#sample-format)); ES1's `.SFX` and `.RAW` files carry no header, and both programs load a file whole and hand all of it to the sound driver as one sample. [The sound manager](../sound/sound-manager.md) loads and plays them through [the drivers](../sound/sound-drivers.md#the-driver); the simulator names its sounds in [its catalog](../simulation/sound-catalog.md#the-simulators-catalog) and the shell in [its table](../shell/sound.md#the-shells-names). The music, `.HMP`, goes through the same manager and is [`hmp-music.md`](hmp-music.md).

## Which files

| Archive | Folder | Files | What names them |
|---|---|---|---|
| `SIMSOUND` | `hmi\` | 52 `.SFX` | the simulator's catalog, `str\SOUNDS.STR`, as `hmi\<name>.sfx` ([The simulator's catalog](../simulation/sound-catalog.md#the-simulators-catalog)) |
| `SIMVOICE` | `simvoice\` | 147 `.SFX`, `P1_01000.SFX` … | `SpeechLine_Load`, as `simvoice\<name>.sfx` ([Voice lines](../simulation/sound-catalog.md#voice-lines)) |
| `SHELL0` | `res32\` | 3 `.SFX`, 14 `.RAW` | the shell's name table, which holds `BUTTON.SFX`, `XXXXXXXX.SFX`, `MENUCLSA.RAW`, `MENUOPN2.RAW` and `XXXXXXXX.RAW` ([the shell's names](../shell/sound.md#the-shells-names)) |
| `SPEECH` | `snc\` | 161 `.RAW` | the talking heads' lip-sync lists, each line played with its `.SNC` script ([loading a line](../shell/message-box.md#loading-a-line)) |

`ROSEY1.SFX` and eleven `res32\` `.RAW` files are not in the shell's table; what plays them is [Open](#open). ES2's `SIMVOICE.VOL` holds the same 147 squadmate clip names ([ES2's voice clips](../../retail/formats/sound-samples.md#voice-clips)).

### The expansion's voices

**The expansion's disc has the squadmates' lines and the talking heads in French and German** ([the expansion](bst-battle-sets.md#the-expansion)), and its programs read the language's archive alone. Its `VOL\` folder holds:

| Archive | Program mask | Precedence | Folder | Files |
|---|---|---|---|---|
| `SIMVOICF` | 1 | 5 | `simvoicf\` | 139 `.SFX` |
| `SIMVOICG` | 1 | 5 | `simvoicg\` | 138 `.SFX` |
| `PSPEECH` | `0x100` | 10 | `snc\` | 62 `.RAW` |
| `FSPEECH`, `PFSPEECH` | `0x100` | 5, 10 | `fraw\` | 158, 62 `.RAW` |
| `GSPEECH`, `PGSPEECH` | `0x100` | 5, 10 | `graw\` | 163, 62 `.RAW` |

Each `SIMVOICF` and `SIMVOICG` clip is named as one of `SIMVOICE`'s 147 and none is the size of the English clip of its name. Both lack `P1_21000`–`P1_21003` and `P4_21000`–`P4_21003`, and `SIMVOICG` lacks `P4_03001` too. Every archive's mask lets it mount in every language, the simulator's from `vol\*.vol` with mask 1 and the shell's with `0x100` ([the volume group](streams.md#the-volume-group)), so the folder alone chooses the language. ES2 v1.10's French and German squadmates speak the English clips ([ES2's voice clips](../../retail/formats/sound-samples.md#voice-clips)).

**The simulator** (`ES1XDBSIM` addresses) names the archive with `Voice_ArchiveName` (`0005f530`), which stores `Sim_Language` ([the expansion's language](str-strings.md#the-expansions-language)) as the eighth byte of the string `simvoice` (`0009e2ec`) unless it is `r`, and returns it: `simvoice`, `simvoicf` or `simvoicg`. Its two callers:

- `Voice_ArchiveExists` (`0004fc7c`) opens `vol\` + that name + `.vol` `rb` through `Path_ApplyAltDrive` (`0005f428`), and answers 1, closing it, when it opens; the base's opens `vol\simvoice.vol` with no prefix. `Prefs_Init` (`0004fdd4`), the base's statements, keeps the answer in `VoiceArchivePresent` (`0009c983`) and, at 0, sets option 2 to 0, `TEXT ONLY` ([the preferences start-up](../simulation/input.md#the-preferences-start-up)), and the RADIO row refuses to step ([the loop](../simulation/preferences.md#the-loop--preferencespanel_run-00047a88)). So a French or German mission without its `SIMVOIC?.VOL` in the `VOL\` folder the preferred prefix names starts with the voices off. The expansion's installer copies neither archive ([the expansion's installer](../shell/launcher.md#the-expansions-installer)), so in each of its layouts the test looks where the archive is not.
- `Voice_FilePath` (`0005f54c`), (extension, name), builds the archive's name, `\` (`0009e2f6`) and `Path_WithExtension`(extension, name) in `000bd898`. Its one caller is `SpeechLine_Load` (`000540b4`), the base's statements with `simvoice\<name>.sfx` replaced by `Voice_FilePath`(`sfx`, name) ([voice lines](../simulation/sound-catalog.md#voice-lines)). `Volume_FindEntry` matches the folder ([the volume class](streams.md#the-volume-class)), so a clip missing from `SIMVOICF` or `SIMVOICG` is not found, `SoundObject_LoadSample` answers 0, and `SpeechLine_Load` answers 0 as for any sample that fails to load: no English clip stands in.

**The shell** (`ES1XGO` addresses) tests `vol\speech.vol`, `vol\fspeech.vol` or `vol\gspeech.vol` by `Shell_Language` in `Speech_ArchivePresent` (`00009fbc`), opened `rb` with no drive prefix, for `Prefs_Init` (`0000a120`), the base's statements, which keeps the answer in `Speech_ArchiveFound` (`00075dfc`) and, at 0, sets option 2 to 0: in the current folder, which is the CD's in the minimum and medium layouts and the install's in the full one ([the installer's `ES.BAT`](../shell/launcher.md#the-installers-esbat)). It opens a talking head's line as `snc\`, `fraw\` or `graw\` and the name in `ShellSnc_OpenSound` (`00040acc`) ([the expansion's languages](bst-battle-sets.md#the-expansions-languages)). Its caller, `maybe_SncList_StartSound` (`00040760`), is the base's ([loading a line](../shell/message-box.md#loading-a-line)): an open that fails leaves the line without a sound, so a line missing from `FRAW\` or `GRAW\` is silent, the face still moving by its lip-sync script, and no English line stands in.

## Layout

There is none: the file's content is the sample, and its size is the sample's length. The manager records the size the volume stream reports for the file, `SoundObject_LoadSample` reads that many bytes, and `DigiSound_Play` passes that length to the driver. No byte of the file is read as a field.

ES2's loader plays a file that is not RIFF as raw 8-bit unsigned mono at 11,025 Hz ([ES2's sample format](../../retail/formats/sound-samples.md#sample-format)).

## The banks

`SHELL0.VOL`'s `sos\` holds five files in the HMI library's own formats, which the sound manager hands to the library without reading a field: `MELODIC.BNK`, `DRUM.BNK` and `DONS.BNK`, 5,404 bytes each with `ADLIB-` from byte 2 ([the FM driver's banks](../sound/fm-driver.md#the-banks)), and `DRUM32.DIG` and `DRUM.DIG`, which open with `HMIDIGIP`, the drum device's bank ([the bank](../sound/drum-device.md#the-bank)). `DONS.BNK` is `MELODIC.BNK` up to byte 67.

The sound manager reads three of them whole ([loading the banks](../sound/sound-drivers.md#loading-the-banks)). The retail install's `SOS\` holds those three as loose files, which `VolRStream_Open` tries before the volume group ([`VolRStream`](streams.md#volrstream)), and no `SOUND.VOL`. A search of both images finds no name for `DONS.BNK` or `DRUM.DIG` ([Open](#open)).

## Open

- **Open:** what plays `ROSEY1.SFX` and the eleven `res32\` `.RAW` files the shell's table does not name. A lead for the `.RAW` files: a script's `TOKEN_HDS_LOAD` names index `0xe` with its string put through `TtmScript_BuildPath` (`ES1GO 00047138`), which leaves a `.RAW` name as it is ([the commands](ttm-scripts.md#the-commands)), so the `0xc21f` strings of the shell's `.TTM` scripts name the files the scripts play; no census of them has been run.
- **Open:** what reads `sos\DONS.BNK` and `sos\DRUM.DIG`. A case-insensitive search of both images for `dons` and the bank names finds `sos\melodic.bnk`, `sos\drum.bnk` and `sos\drum32.dig` in each, and no `dons` or `drum.dig`.
