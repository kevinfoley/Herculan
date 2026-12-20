# DBSIM.EXE — `wld\world<N>.wld`, theater parameters

ES1's world file sets up a mission's surroundings: the sky backdrop and its bitmap bank, the clouds, the scattered points, the distance colour bands, the ground texture's fade and the ground-shape set. It is ES2's world file ([ES2's `.WLD`](../../retail/formats/wld-world.md)) less two of its leading `int16`, and ES1 uses three of the strings and three of the `int16` that ES2 reads and ignores. The simulator reads it; a search of `GO.EXE` for the strings `wld` and `world` finds neither, where the same search of `DBSIM.EXE` finds both. Addresses are `ES1DBSIM` image addresses ([the X-32 executable](x32-executable.md#the-image)); ES2's are DBSIM's.

## Which file

`DBSim_LoadScriptDat` (`0001d850`) calls `World_LoadTheater` (`000251c4`) with `data\script.dat`'s 20-byte header at `000bc49c`, after `Terrain_LoadZoneShapes` ([`script-dat.md`](script-dat.md#reading)). With *t* header word 0, the theater, *v* word 9 and *d* word 8:

- the palette is `dpl\world<M>`, M = 6*t* + 2*v*;
- the world file and the palette-cycle file are `wld\world<N>` and `cyc\world<N>`, N = M + *d*.

ES2's are both `world<N>`, N = 2 × word 0 + word 9 ([ES2's load](../../retail/formats/wld-world.md#the-load)). Words 8 and 9 come from the mission's header patches in mode 1 and from the MISSION PARAMS menu's VISIBILITY and TIME OF DAY otherwise ([the mission parameters](msn-mission-file.md#the-mode-and-the-mission-parameters)).

`SIMVOL0.VOL` holds `WORLD0.WLD` to `WORLD23.WLD`, six per theater in the order of `Terrain_TheaterNames` (`000924a0`): `desert`, `temper`, `ice`, `urban` ([which theater](zone-terrain.md#which-zone-and-which-theater)). Its `dpl\` holds `WORLD<M>.DPL` for every even M to 22, and `WORLD1.DPL` and `WORLD3.DPL`.

The two files of a pair differ in a pattern. With *d* 0 the file names a sky bank, its ground texture reads `dat\tex`, its distance offsets are −20000 and −50000, and its tag-0 distance thresholds end at 161500 to 364000. With *d* 1 it names none, reads `dat\tex_lo` (`tex_lo2` in `WORLD9`), its two distance offsets are equal, −20000 or −26000, but in `WORLD9` (−20000, −30000), and its thresholds end at 90000 to 168000.

## The layout

Little-endian, read field by field. ES2's layout ([layout](../../retail/formats/wld-world.md#the-worldn-descriptor--layout)) with twelve leading `int16` where ES2's has fourteen:

| | |
|---|---|
| 12 × `int16` | [the header shorts](#the-header-shorts) |
| `int32` count + count × `int32` | the distance thresholds for an object with a type tag, as ES2's |
| `int32` count + count × `int32` | the same for tag 0, as ES2's |
| `int16` rows, `int16` cols | as ES2's |
| cols × 4 bytes, `int16`, cols × 4 bytes | the two tables of index ranges and the unused `int16` between them, as ES2's |
| 4 bytes, 4 bytes | the 1-wide ramp's two ranges, as ES2's |
| `int16` | the number of clouds; ES2 reads it and does not use it |
| `int16` | the number of scattered points; ES2 reads it and does not use it |
| `int32`, `int32` | the distance offsets, as ES2's |
| 5 NUL-terminated strings | sky bank, cloud bank, impact palette, ground texture bank, ground texture fade file |

All 24 retail files walk to their last byte by this layout, 281 to 287 bytes. Every one holds 16 thresholds in each band table, 16 rows and 8 columns (ES2's files 11), 8 in the `int16` between the range tables, the ranges (86, 16) and (102, 1) for the 1-wide ramp, 20 clouds and 250 points. The strings:

| | Retail values |
|---|---|
| sky bank | `world<N>` where *d* is 0, empty where it is 1 |
| clouds | `clouds2` |
| impact palette | `impact1` |
| ground texture | `trenches` for `desert`, `temper` and `ice`, `cracks` for `urban` |
| fade file | `tex` where *d* is 0, `tex_lo` where it is 1, `tex_lo2` in `WORLD9` |

`SIMVOL0` holds `dba\WORLD<M>.DBA` for every even M to 22, `dba\CLOUDS2.DBA`, `dpl\IMPACT1.DPL`, `dba\TRENCHES.64K` and `dba\CRACKS.64K` (65,536 bytes each), and `dat\TEX.DAT`, `dat\TEX_LO.DAT` and `dat\TEX_LO2.DAT`, each a count of 15 and 15 ascending `int32`. It holds no `cyc\` entry, nor does `ZONES.VOL`.

### The header shorts

| Short | Byte | Field | Retail values |
|---|---|---|---|
| 0–7 | 0 | ES2's [`hzline` shorts](../../retail/formats/wld-world.md#the-hzline-shorts), into the same fields | short 0 is 2 where *d* is 0, 6 to 14 where it is 1; zenith 214 or 240; band height 1 to 3; band count 4 to 13; ground colour 224 to 247; ground band height 1 to 3; ground band count 6 to 12; line offset 0, 1 in `WORLD21` |
| 8 | 16 | the [scattered points'](#the-scattered-points) colour | 233; 251 in `WORLD3`, `WORLD8` and `WORLD9`; 228 in `WORLD12` |
| 9 | 18 | `World_FlatSetSelector` (`000928e2`), ES2's short 9 | 0; 1 in `WORLD16`, `WORLD18`, `WORLD19` and `WORLD20`; −20 in `WORLD21` |
| 10, 11 | 20 | the two palette entries whose colours the [pitch gradient](../rendering/ground-and-sky.md#the-pitch-gradient-palette-entries-6479) runs between, stored at `000bc5d0` and `000bc5d2`, where ES2 stores its shorts 10 and 11 | short 10 is 47, 242 in `WORLD12` and `WORLD13`; short 11 is 47, 60, 219, 221, 222 or 223 |

ES2's shorts 12 and 13, which ES2 reads and does not use, have no place in ES1's file.

### The distance colour ranges

The two range tables give each of the 8 columns a `{int16 first index, int16 count}` range for the nearest band and one for the farthest, which the load expands into the 16 bands between ([the load](#the-load), step 4); `dat\shades` names the column each re-pointed ramp takes ([the shades file](../rendering/polygon-shading.md#the-shades-file)). Columns 0 to 6 of the first table are the same in every retail file, each starting where one of the palette's ramps 0, 2, 4, 6, 8, 10 and 12 starts: (104, 6), (112, 16), (132, 16), (152, 16), (172, 16), (192, 6), (200, 6). In the second, columns 0 to 6 are one entry each, (111, 1), (131, 1), (151, 1), (171, 1), (191, 1), (199, 1), (207, 1), but in five files:

| File | Second table, columns 0–6 |
|---|---|
| `WORLD2` | 111, 130, 150, 170, 190, 199, 207 |
| `WORLD8` | 110, 129, 149, 179, 189, 198, 206 |
| `WORLD10` | 104, 112, 132, 152, 172, 192, 200 |
| `WORLD11` | 111, 131, 151, 171, 191, 192, 207 |
| `WORLD20` | 110, 130, 150, 170, 190, 199, 207 |

Column 7, the zone shapes' ramp 14 ([the zone's shapes](../rendering/polygon-shading.md#the-zone-shapes)), runs from 6 to 16 entries among palette entries 224 to 254 to one entry:

| File | Column 7, first table | second |
|---|---|---|
| `WORLD0`, `WORLD1` | (240, 10) | 253; 254 |
| `WORLD2` | (240, 14) | 253 |
| `WORLD3` | (224, 14) | 239 |
| `WORLD4`, `WORLD5` | (240, 12) | 253; 254 |
| `WORLD6` | (224, 14) | 238 |
| `WORLD7` | (240, 12) | 254 |
| `WORLD8`, `WORLD9` | (224, 6) | 239; 225 |
| `WORLD10`, `WORLD11` | (230, 10) | 239 |
| `WORLD12`, `WORLD13` | (240, 15); (224, 16) | 254; 239 |
| `WORLD14`, `WORLD15` | (240, 15) | 245 |
| `WORLD16`, `WORLD17` | (240, 11); (240, 10) | 240 |
| `WORLD18`, `WORLD19`, `WORLD20` | (224, 10) | 234 |
| `WORLD21` | (224, 10) | 235 |
| `WORLD22`, `WORLD23` | (240, 15); (240, 10) | 246; 247 |

Where a row names two files and two values, the first value is the first file's.

## The load

`World_LoadTheater` (`000251c4`, callee-cleaned) follows [ES2's load](../../retail/formats/wld-world.md#the-load) with these differences:

1. It copies the header to `000bc5a4` and loads `dpl\world<M>` with `Palette_LoadAndActivate` (`00027e5c`), which makes it the active palette at `00092c20` and then calls `Palette_BuildTextureShadeTables` (`00028b28`) ([the texture colour tables](../rendering/polygon-shading.md#the-texture-colour-tables)).
2. It opens `wld\world<N>` and builds the `hzline` with `Hzline_Ctor` (`00026180`) into `g_TheaterHzline` (`000928d4`): `0x71` bytes where ES2's are `0x7a`, the same defaults, and the byte at `+0x70`, which [textures the ground](../rendering/ground-and-sky.md#the-ground), set to 1 where ES2 sets `+0x70` to 0 and `+0x71`, the one-colour flag, to 1. It stores shorts 0–7 as ES2's does, through `Hzline_SetColors` (`00026234`), and short 4 + short 6 − 1 at `000928e0`. Shorts 4–6, which ES2 never draws with, colour ES1's [banded ground](../rendering/ground-and-sky.md#the-banded-ground).
3. It keeps short 8 for the points, stores short 9 at `World_FlatSetSelector` (`000928e2`) and shorts 10 and 11 at `000bc5d0` and `000bc5d2`, and sets `000bc5ce` to `0x40` and `000bc5d4` to `0x62`, as ES2 sets `004cfd74` and `004cfd7a`; the pitch gradient reads all four.
4. The two band tables go to `WorldShades_BandsTagged` (`000afdc4`) and `WorldShades_BandsTag0` (`000afdc8`), each count's low 16 bits to `000bc5b8` and `000bc5ba`; rows and columns to `000bc5be` and `000bc5bc`; the expanded ranges to `WorldShades_LevelRanges` (`000afdbc`) and `WorldShades_BlendRanges` (`000afdc0`), through `Palette_InterpolateIndexRanges` (`000289e0`). Each range table is read into a 64-byte stack buffer, 16 columns, and the column count is not checked against it.
5. The distance offsets go to `WorldShades_DistanceOffsets` (`000bc5c6`).
6. It reads each string a byte at a time, without a bound, into a 12-byte stack buffer, the first four into one and the fifth into another; the longest retail string is 8 characters. The first, when not empty, goes to `Hzline_LoadBitmapBank` (`00026dc8`), which loads `dba\<name>` into the `hzline`'s `+0x50`, where ES2's copy of the function, which `es2_xref.py` finds no caller of, would put it ([ES2's horizon strip](../../retail/rendering/distance-fog-and-sky.md#open)); ES1 draws it as the [horizon skyline](../rendering/ground-and-sky.md#the-horizon-skyline). The second, when not empty, [builds the clouds](#the-clouds). The third, when not empty, loads `dpl\<name>` with `Palette_LoadDpl` into `ImpactPaletteObject` (`000928f0`), as ES2's does: the palette a hit on the cockpit flashes to ([the hit shake](../simulation/cockpit-panel.md#the-hit-shake)). The fourth and fifth go to [the ground texture](../rendering/ground-and-sky.md#loading-the-ground-texture).
7. When the number of points is not 0 it [builds the points](#the-scattered-points).
8. It closes the file and reads `cyc\world<N>` as ES2's load does, into `000928e4`, the count at `000928e8`, through `PaletteCycle_Register` (`000281cc`), whose five slots' due times are the dword at `000981c4` plus the record's `int16` at `+4`, where ES2's take `Time_GetCoarseTicks`; the dword counts 60 a second ([the tick length](../simulation/fixed-point-math.md#the-tick-length--time_beginsimtick-00063f40)). Its records step 12 bytes through 6 × count bytes, as ES2's do.
9. It loads `dat\shades` with `World_LoadShades` (`00025bc8`), ES2's ([the shades file](../rendering/polygon-shading.md#the-shades-file)).
10. It calls `GndTex_Load` (`00028de8`) ([loading the ground texture](../rendering/ground-and-sky.md#loading-the-ground-texture)) and then `FlatObj_LoadResources` (`00006cf8`) with `World_FlatSetSelector`.

It reads no `rmp\world<N>`, and calls neither `Terrain_BindTextureBank` nor `Raster_SetShadeRampDimensions`. A string or count that is empty or 0 leaves the pointer it would set as it was.

### The clouds

When the second string is not empty, the load allocates `0x113` bytes, constructs them with `TexPoly_Ctor` (`000271c0`), ES2's `TexPoly` constructor, with the cloud count and the name, and stores the clouds' own vptr `000928f6` at `+0` and the object at `World_Clouds` (`000928d8`). The 12-byte member at `+0x107`, the clouds' wind, has no constructor code. `TexPoly_Ctor`, given the object, the count *c* and the name, in stack order:

- stores in turn the vptrs `00092ade`, `00092b02`, `00092b2e`, `00092b5a`, `00092b86` and `00092bb2`, constructs five 12-byte elements at `+0x21` with `TexPoly_PointElementCtor` (`00027498`), and stores the vptr `00092bde` ([the classes](../rendering/ground-and-sky.md#the-object));
- allocates *c* × 4 elements of 12 bytes (`TexPoly_PointElementCtor`) at `+0x0e`, *c* elements of 6 bytes (`TexPoly_AngleElementCtor`, `00027510`) at `+0x12` and *c* zeroed bytes at `+0x16`, and stores *c* at `+0x1f` and `+0xf9` as `int16`;
- loads `dba\<name>` with `ClassItem_LoadFromFile` to `+0x1a`;
- zeroes the three dwords at `+0x5d`, the five elements at `+0x21`, the dwords at `+0x6d`, `+0x71` and `+0x75`, and the byte at `+0x1e`.

`Scene_DrawTerrainPass` calls the clouds' slot `+0x34` each frame with the camera, which sets the layer up the first time and then drifts and draws it ([the clouds](../rendering/ground-and-sky.md#the-clouds)). Only the first *c* of the *c* × 4 positions are used.

### The scattered points

When the number of points is not 0, `PointScatter_Ctor` (`00026dec`), given a null object and the count, allocates `0x17` bytes, an array of count 12-byte points at `+0` through `__vec_new` (each built by `PointScatter_PointCtor`, `00026e5c`, which stores nothing), the count at `+5` as `int16`, `0xff` at `+0x15` as `int16` and 0 in the byte at `+4`. The load stores it at `World_PointScatter` (`000928dc`) and short 8 at its `+0x15`.

`PointScatter_Scatter` (`00026ee0`), given the object and a centre of three `int32`, stores the centre at `+9`, `+0xd` and `+0x11`, and places each point at

```
a = Math_RandomNext(000b5c48)            angle, 0x10000 to the turn
r = Math_RandomNext(000b5c48)
x = centre.x + Q14(2r · cos a)
y = centre.y + Q14(2r · cos(a − 0x4000))
z = 0
```

with `Math_CosBam` and `Math_Q14Multiply`. `PointScatter_Update` (`00026e8c`), given the object and the centre, scatters the points the first time (setting `+4`), and when `000bd567` is less than `000956be` stores count × `000bd567` / `000956be` at `+7` and calls `00026fe0`. `Scene_DrawTerrainPass` calls it each frame with the camera, so the centre is the camera's position; `000bd567` is preferences option 5, the preferences panel's GROUND ([its rows](../simulation/preferences.md#its-rows)), and `000956be` holds 240 ([the ground](../rendering/ground-and-sky.md#the-ground)). `PointScatter_Draw` (`00026fe0`) draws them ([the scattered points](../rendering/ground-and-sky.md#the-scattered-points)).

ES2 has no `gndtex.cpp`: its ground is textured from the bank its fourth string names through `Terrain_BindTextureBank` ([terrain texturing](../../retail/rendering/terrain-texturing.md#the-answer-end-to-end)), where ES1's is a flat textured plane ([the textured ground](../rendering/ground-and-sky.md#the-textured-ground)).

### The ground-shape set

`FlatObj_LoadResources` (`00006cf8`), ES2's ([the shape set](../../retail/simulation/ground-shapes.md#the-shape-set--flatobj_loadresources-004097a8)), loads `dts\flat` for a selector of 0 and `dts\flat2` otherwise with `Shape_LoadAllRoots` (skip 0, tag `0x140008`), the roots to `g_FlatShapes` (`000bc1d8`) and their number to `000bc1dc`, and builds a `Pool_Init` pool of 150 elements of `0x3b` bytes at `000af044`, where ES2's elements are `0x41` bytes. It loads no `dba\` bank, binds none to the shapes and builds no delete queue: the queue is the static block `g_FlatObjDeleteQueue` (`000af048`), which `FlatObjPool_FlushDeletes` (`00006d50`) empties into the pool with `ObjectPool_FlushDeleteQueue` at subsystem phase 5, ES2's `Sim_FlushDeleteQueue` (`00409904`).

The loader's object file is `00006cf8`–`00006d99`, after [the smoke file](../simulation/destruction-effects.md#where-the-object-files-start-and-end)'s three zero bytes, with no source path and no run of `ConfigPart`'s copies: the loader, the flush, and the static initializer `FlatObj_RegisterSubsystem` (`00006d64`), entry `000adbd4` of the static constructor table, which registers the flush at phase 5 and zeroes the word `000af0ac` and `g_FlatObjPool` (`000af044`), with its exit routine `FlatObj_StaticDtor` (`00006d84`), entry `000adc9c`, which frees the pool when it is set. Its `RET` at `00006d98` is followed by three zero bytes and [the projectile pool's file](../simulation/projectiles.md#where-the-object-files-start-and-end). The ground shapes' draw and destructor are copies in the files that build them ([the impact effects](../simulation/impact-effects.md#drawing)).

## The world tables in ZONES.VOL

`ZONES.VOL`'s `DAT\` folder holds four files named like the world files, `WORLD0.DAT` to `WORLD3.DAT`, 168, 166, 170 and 110 bytes, for which no loader has been found ([Open](#open)). A case-insensitive byte search of `GO.EXE` for `world` finds nothing. The same search of `DBSIM.EXE` finds three strings: the two `world` that `World_LoadTheater` builds the palette's and the world file's names from, each of which `es2_xref.py` finds referenced once, in that function, and `world0` beside `intro`, `death1` and `death2`.

Each file opens with eight `int16`:

| File | Shorts 0–7 |
|---|---|
| `WORLD0` | 208, 200, 0, 246, 1, 6, −5, 251 |
| `WORLD1` | 208, 1, 17, 228, 1, 11, −5, 235 |
| `WORLD2` | 208, 1, 16, 235, 200, 1, −5, 232 |
| `WORLD3` | 208, 1, 16, 225, 1, 5, −5, 232 |

Bytes `0x10`–`0x4f` are the same in all four: the `int32` 15 and fifteen ascending `int32`, 65000, 66000, 67000, 68000, 70000, 75000, 80000, 85000, 90000, 100000, 110000, 120000, 130000, 140000 and 150000. Bytes `0x50`–`0x91` are the same in `WORLD0` to `WORLD2`: the `int16` 16 and 7; seven pairs of `int16`, (104, 5), (112, 16), (132, 16), (152, 16), (172, 16), (192, 5), (240, 15); the `int16` 7; seven pairs, (106, 1), (115, 1), (135, 1), (155, 1), (175, 1), (195, 1), (254, 1); and the `int16` 10 and 10. `WORLD3` has four `int16` there, 10, 0, 10 and 0. Three NUL-terminated strings end each file:

| File | Strings |
|---|---|
| `WORLD0`, `WORLD3` | `w1dusk`, `clouds2`, `w1dcrk` |
| `WORLD1` | `w2ice`, `clouds2`, `w2slp` |
| `WORLD2` | `w3desert`, `clouds2`, `w3dune` |

No archive holds an entry named by `w1dusk`, `w1dcrk`, `w2ice`, `w2slp`, `w3desert` or `w3dune`; a byte search of the seven finds those strings only in these four files.

## The expansion's copies

The expansion's `SIMPATCH.VOL`, which answers before `SIMVOL0.VOL` ([the volume group](streams.md#the-volume-group)), holds 36 world files, `WORLD0` to `WORLD35`, 285 to 291 bytes, in ES2's layout of fourteen leading `int16`. Each of `WORLD0` to `WORLD23` is the retail file of its name with ES2's shorts 12 and 13, 10000 and 8, at `0x18`; `WORLD24` to `WORLD35` have 6000 and 7 there. By the base game's M = 6*t* + 2*v*, `WORLD24` to `WORLD29` are the expansion's theater 4, `waste`, and `WORLD30` to `WORLD35` its theater 5, `ruins` ([which theater](zone-terrain.md#which-zone-and-which-theater)).

The expansion's `World_LoadTheater` (`ES1XDBSIM 000280b4`) reads the fourteen shorts and is otherwise [the base game's load](#the-load), but for the clouds and the ground texture, which take the two new shorts:

| Short | Retail values | What it drives |
|---|---|---|
| 12 | 10000; 6000 in `WORLD24` to `WORLD35` | the clouds' height: `Clouds_Ctor` (`ES1XDBSIM 0002ad68`), which builds the clouds from (0, short 12, the cloud count, the second string) into `ES1XDBSIM 00099550` in place of the base game's inline `TexPoly_Ctor`, stores it at `Clouds_Height` (`ES1XDBSIM 000b74a8`), and the panels stand at twice it ([the expansion's clouds](../rendering/ground-and-sky.md#the-expansions-clouds)) |
| 13 | 8; 7 in `WORLD24` to `WORLD35` | the ground texture's texel shift, one texel covering 2^short 13 units: the first argument of the expansion's `GndTex_Load` (`ES1XDBSIM 0002c128`), before the base game's six, which stores it at `GndTex_TexelShift` (`ES1XDBSIM 000b86a0`) for the draw, where the base game's draw takes the literal 8 ([the textured ground](../rendering/ground-and-sky.md#the-textured-ground)) |

### The expansion's ground shapes

The expansion's `FlatObj_LoadResources` (`ES1XDBSIM 00007750`) loads `dba\` of the set's name, `dba\flat` or `dba\flat2`, both in `SIMPATCH.VOL`, and stores the bank in every root's `+0x26`, as ES2's does; the rest is [the base game's](#the-ground-shape-set).

## Rejected readings

| Reading | Why it is wrong |
|---|---|
| `ZONES.VOL`'s `dat\WORLD<N>.DAT` are the world files the simulator loads for a theater | `World_LoadTheater` opens `wld\world<N>`, `SIMVOL0.VOL`'s `.WLD`. Read by [the layout](#the-layout), a `.DAT` file's first band count is the `int32` at `0x18`, 66000, far past its end, and the banks its strings name are in no archive |
| ES1's `.WLD` is ES2's layout, since its tables and strings follow ES2's in the same order | ES1's loader reads twelve leading `int16`, not fourteen. ES2's layout takes ES1's first band count as its shorts 12 and 13 and the first threshold as the count |
| The first string, `world<N>`, is a name for the world, as ES2's `world24` is read and not used | ES1 loads it as the `hzline`'s bitmap bank, `dba\WORLD<N>.DBA` |

## Open

- **Open:** what `000928e0` (short 4 + short 6 − 1) is read for; `es2_xref.py` finds no reference to it besides the load's store.
- **Open:** what ES2 reads its shorts 10 and 11 (`004cfd76`, `004cfd78`) and `004cfd74` and `004cfd7a` for.
- **Open:** what reads `WORLD1.DPL` and `WORLD3.DPL`, which no M names.
- **Open:** what reads [`ZONES.VOL`'s `WORLD0.DAT` to `WORLD3.DAT`](#the-world-tables-in-zonesvol), and so what their bytes are. Their fifteen ascending `int32` after a count of 15 have the shape of a band table, and `WORLD0` to `WORLD2`'s `0x50`–`0x91` that of the rows, columns and two range tables, but with seven columns, a single band table and no distance offsets; `WORLD3`'s eight bytes there do not walk that shape.
