# DBSIM.EXE — `dat\BEAM.DAT`, the expansion's beam appearance

The expansion's `SIMPATCH.VOL` adds a `dat\BEAM.DAT` that the base game lacks: each beam subtype's tracer half-width and fill colour, which the base game's simulator keeps in two tables in its image ([the tracer](../simulation/projectiles.md#the-tracer--beamtracer_ctor-00008268)). ES2's file has a third word per record ([ES2's `BEAM.DAT`](../../retail/formats/beam-dat.md)). Addresses are `ES1XDBSIM` image addresses, the expansion's `DBSIM.EXE`.

## The layout

```
int16 count
{ int16 halfWidth; int16 colorIndex; }[count]
```

The file is 34 bytes: 8 records, nothing left over.

## The load

`Beam_BuildIndexTable` (`00009810`), registered at phase 2 by the static initialiser at `0000a034` (`push 0x9810`, `push 2`, `call RegisterSubsystemLoader`), first fills the quad index table as the base game's (`00008230`) does, then opens `dat\beam` (asserting at severity 5, `beam.cpp` line `0x2a`, when the stream status is set), reads the count, allocates count × 4 bytes at `000c3d80` and reads the records into it. The tracer takes record *subtype*'s half-width where the base game's reads `Beam_HalfWidths`, and its draw takes the colour where the base game's reads `Beam_Colors` ([the expansion's tracer](../simulation/projectiles.md#the-expansions-tracer)).

## The retail records

| Subtype | Half-width | Colour |
|---|---|---|
| 0 | 60 | 10 |
| 1 | 30 | 102 |
| 2 | 120 | 10 |
| 3 | 20 | 88 |
| 4 | 25 | 88 |
| 5 | 30 | 88 |
| 6 | 75 | 1 |
| 7 | 45 | 103 |

Records 0 to 5 are the base game's two tables. Records 6 and 7 are the expansion's two new beams, which its `PROJ.DAT` records 20 and 21 name ([the expansion's copy](weapons-dat-sim.md#the-expansions-copy)): template 20, `PBW2`, fires subtype 6, and template 18, `ELF2`, fires subtype 7, the second jagged chain ([the expansion's tracer](../simulation/projectiles.md#the-expansions-tracer)). They have ES2's `PBW2` and `ELF2` half-widths; ES2's `ELF` and `ELF2` colours are 104 and 99.
