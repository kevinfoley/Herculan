# Mission editor design

The mission editor's decisions that no single class owns. Its code is a shared library, `Herculan.Engine.Editor`, with an editor for each game over it, `Herculan.Es2.Editor` and `Herculan.Es1.Editor`, and its `.MSN` editing is in `HercWorks.Core`'s `Data/File/Msn/`. A rule one class implements is in that class's doc comment, and what the editor does for a mission designer is the manual of each game, [ES2's](editor-manual.md) and [ES1's](editor-manual-es1.md), over the sections [both share](editor-manual-shared.md). Here and in the comments, "the editor's choice" marks behavior this engine chose where retail gives no answer, and "the user's choice" one the user decided.

## One editor for two games

Both games' editors are built from the same tools, views and document code, split by the rules of [how the two games share code](planning.md#how-the-two-games-share-code). These choices keep them one editor:

- **Shared code states what it needs, not which game it serves.** Where the games differ by a number, a name or a rule, the game's schema or its derived class supplies it, and the answer may be "none". Where they differ in what the designer decides, such as ES2's list of orders and ES1's one order, each game has a section of its own. A shared view with a branch for each game should be two sections.
- **ES1's rows have ES2's row numbers**, so a selection, a field and an undo step mean the same in both games. All eleven of ES1's rows are also ES2's, in the same order.
- **The editor on its own is one program for both games**, as the game is (the user's choice). It holds a list of the games' editors and tests no game by name.
- **What an ES1 mission needs the Expansion Pack for is found, not set.** The editor works it out from the records and says so in the "Mission" panel and on saving. On an install without the Expansion Pack, the editor does not offer what only the Expansion Pack has. The "Base game content only" setting makes it do the same on an install that has it. That is the editor's setting, not the mission's, since an `.MSN` has no place for it.

Rejected alternatives:

| Alternative | Why not |
|---|---|
| A separate ES1 editor, copied from ES2's | Every fix to a shared tool is made twice, and the two drift |
| One editor assembly that references both games | The shared code could reach into either game, and nothing but review would stop it |
| Convert an ES1 mission to ES2 records, edit that, and convert back | Orders, objectives, text and random draws do not map one to one, so a save would change what the user did not edit |
| Make every type generic over the game's record types | The type parameters spread through every tool and view. The schema's fields already read and write any record by meaning |

## The `.MSN` is the document

The editor edits a mission as its `.MSN` and `.ENG`, the files the shell reads. VSHELL writes `data\script.dat` afresh from the `.MSN` each time it loads a mission, dropping every record whose condition fails and renumbering what is left ([How missions are loaded](editor-manual-shared.md#how-missions-are-loaded)). A view built on a `script.dat` could not show a record one load drops, and would hold block indices an edit renumbers. The editor never opens a `script.dat` such as a save slot's either, since there is no `.MSN` behind it to edit (the user's choice).

A selection and an undo step refer to `.MSN` records by row and GUID, to an objective by its index in row 17 and to a line of text by its `.ENG` id. Only an objective's index can come to mean another record, when an objective before it is deleted or put back, and a selected objective follows its record through an undo or redo.

ES2's editor generates a `script.dat` twice: when it opens a mission, to load the world (zone, theater, time of day, models, terrain) through the game's own load, and for File > Export. An exported `script.dat` does not change a campaign mission, which the shell builds from the `.MSN` again. It reaches only what reads the file as it is: DBSIM run directly over `data\`, and a save slot ([`../retail/formats/save-games.md`](../retail/formats/save-games.md#the-slot-handoff)).

Every list in a record that the editor edits stays filled from its first slot, since the game stops reading most of them at the first empty one. A remove therefore moves every later entry up.

### The layout

Everything the editor draws, lists, selects and checks reads one view of the document, `MissionLayout`, built again after every edit, undo and redo. It merges a thing's records by the tables in the game's schema (`MissionSchema`). ES2's load reads the same tables, so the two cannot disagree. ES1's load, `Es1MissionLoad`, does not read them: `Es1MissionSchema` restates its rules, so a change to one has to be made in the other too. These choices hold across the scene, the views and the mission check:

- **Every record is shown**, the same on every open, with nothing to choose which campaign variables or options are shown (the user's choice). A unit some loads leave out still stands in the scene, marked as not always present, and its view opens with its Present when, so one taken out can be found and brought back.
- **A thing is shown as its base**, the records of its GUID that carry the same condition as the first. A record under any other condition is a variation, which the scene does not show (the user's choice); the views say where one changes a field.
- **A record that picks from a random table is shown with the table's first option** (the user's choice).

### Which record an edit writes

An edit writes the record whose value the layout shows, the field's supplier, whether or not a given load keeps that record. Where that would not give the result the designer sees, the edit writes elsewhere:

- **A field a random table's template supplies** goes into a record of the thing's own GUID under the base's condition, which overlays the field whatever the roll picks. The template (GUID `-1`) is shared by every record that can pick it, and an unconditioned record would create the unit alone, every other field unset, in a load where the GUID's other records fail. The Loadout section is the exception: it edits an option on purpose, so it writes the option's template and changes every record that picks it.
- **A route's waypoint list a template supplies** is written in the template, changing every route that picks it. Row 8 replaces rather than overlays, so an appended record cannot carry one waypoint, and giving the route its own list would take a roll away ([What moves the random draws](#what-moves-the-random-draws)).
- **An unset value** (a member slot emptied, a trigger taken away) is written into every record of the GUID that sets the field, whatever its condition, since an overlay cannot carry one. For the same reason a field a template supplies cannot be unset, and its choice offers no "None". A unit's position, a heading, a starting condition and a HERC's radar setting and cruise speed are unset in the base's records only, so a variation keeps the value it states.
- **An order another group also runs**, and **an `.ENG` id another field also references**, are copied under a new GUID or id first, so the edit changes only the field edited.
- **A record with no GUID** (row 4's text package, row 17's objectives) is written itself, whatever its condition.

Where a variation sets a field, an edit of that field does not show in the loads the variation applies to; the views of units, groups and orders say so.

Every record a tool appends is unconditioned, carries no random table key and takes the first GUID past its row's largest that nothing references, so an add never moves a draw and never becomes the target of a reference to a missing record.

### What moves the random draws

VSHELL draws a mission's random values in file order: row 1's draws first, then a roll for each record of rows 8, 12, 13 and 14 that picks from a random table, as it is read. An edit that adds or removes a draw therefore shifts which option every later table picks on a given load, though it changes no odds:

- **Moves them**: deleting a record that picks from a table, or changing which loads it is present in; giving a record a table or taking one away; adding or deleting a row-1 draw, or changing whether one is made.
- **Moves none**: every add; a table's chances or bound; adding or removing an option. A roll below any bound of 1 or more is one step of the shell's generator ([`../retail/shell/campaign-loop.md`](../retail/shell/campaign-loop.md#the-shells-generator)).

The views do not mention a shift, since it changes nothing the designer can see or rely on (the editor's choice). The editor's own open draws from a generator whose every step is 0 (`SimRandom.Lowest`, the editor's choice), so every open resolves a mission the same way and no edit moves those draws. The game's own launches draw at random.

### Saving and playing

Save writes loose `MSN\<name>.MSN` and `.ENG` files into the install, which the game reads before any archive ([`../retail/formats/vol-archive.md`](../retail/formats/vol-archive.md#loose-files-on-disk-carry-no-prefix)), and Play > "Play Mission" plays those saved files. Deleting them goes back to the archive's mission.

A campaign mission is shown on its stage's theater, since the campaign launch writes the theater over the mission's own. Every other mission is shown (`MissionOpener`), and played from the editor (`ShellTrainingLaunch`, through [`--own-world`](herculan-command-line.md#what-runs)), on its own theater and time of day. This is a departure from retail the user chose: retail's practice and `INSTANT ACTION` loads write theater 1 and the practice screen's time of day over them ([`../retail/formats/script-dat.md`](../retail/formats/script-dat.md#header-format)).

## Positions

Several things share one position on purpose. In 45 of the 62 retail missions a route's waypoint is the same point as a trigger area's center or corner, which is how a mission activates a trigger when a waypoint is reached: `C1_01`'s player route runs through points 119 and 121 to 124, its drop-pod triggers are circles about 121 to 124, and the groups those triggers bring in stand on 119. So a plain drag moves the point and everything on it, which the views list, and Alt+drag gives the dragged thing a point of its own.

## Writing the editor's UI

What the user has corrected in the editor's panels, which every new view follows:

- **Vocabulary.** A row-10 action is a **trigger**, which *activates*, and a row-11 action timer a **countdown**. A row-17 objective is a **win condition** when it is mandatory and a **lose condition** otherwise. Every label, link and refusal reason calls them so, while the code keeps the retail names. The player's group is the squad, its other members squadmates. The player *pilots* a HERC; "fly" is for flyers. The subject of a sentence is the player, the mission or the HERC, never "the game". A group's side is its **Team**. A structure or ground vehicle is titled by its kind and the name the MFD's F5 screen prints, its type number under Advanced. The editor says "references", never "names it". Never "version" for the mission as one load plays it: it reads as another file of the mission, so phrase the sentence to need no term.
- **Record names.** Every record is titled by what it is and does, with no editor-only names (the user's choice). Its number, counted from 1 by its place in its row, follows the text. A name inside another name refers by number alone, since full names would loop (an area named by its trigger, the trigger by its area). A name is drawn on one line, cut to fit and whole on hover.
- **Plain words, short.** A note says what the user sees or can do in one short sentence, not how the records produce it. Labels are the user's words. A field or group should explain itself, with no paragraph above it.
- **No note for what a disabled control already shows.** A field the user cannot change is drawn disabled; a note is added only when the reason is not obvious.
- **Notes go through `EditorText`**, which wraps them in a gray lighter than ImGui's disabled text; unwrapped, the Properties panel cuts them off. `EditorText.Emphasis` draws the one note per view the user must not miss.
- **Latin-1 only.** The ImGui font atlas holds Basic Latin and Latin-1, so an em dash or a curly quote draws as `?`.
- **Identity first.** An object's view opens with its name and then its group.
- **Errors point at the fix.** A refused input shows its reason in strong red and tints the field to change.

## Open

- **Open:** what the editor does not edit yet. Row 1: a random table's requirement, the order of conditions, route and squad tables and tables under a shared key. Row 2: the training mission number, and the zone after New mission. Row 3: a briefing movie under a new condition. Row 5: the debrief's outcomes and their clauses, its lines' add, remove and order, the loss line. Row 4: the text package's records after the first, a line's trailing newline, and a line's replacements under other conditions (status alert texts likewise). A HERC's or flyer's own heading; a group's own route field and its map-shown flag; an order's formation and point; a trigger's leftover text (`0x44`); the campaign variables a unit or group sets when put out of action (shown only); the order of objectives; a random table option's fields other than type and weapons.
- **Open:** a variation is named in its record's Present when but not edited there; the user's choice is to list each variation in the view with its fields editable, an edit inside it writing that record.
- **Open:** features not built yet: clearing a reference that refuses a delete; a check of a line's length against the mission screen's wrap; a heading turn handle; the mission lists showing each mission's zone and theater; ghosts of empty formation places; an order's point, which only the briefing map reads, as a marker; tinting every area of a selected trigger, and structures' ground planes inside a tinted area; waiting groups as translucent ghosts rather than outlines; an orthographic top-down view (V is the perspective camera at its pitch limit); a trigger graph showing the wiring at once.
- **Open:** an objective about a later order whose route differs from every earlier order's takes several steps to make: it starts with no route, and the route list offers the group's orders' routes only once its test is the finished order.
- **Open:** a trigger area's shape or radius edit writes its supplying record alone; another record of its GUID under a condition keeps its own shape.
- **Open:** the mission check counts a reference as missing only when no record of the row carries the GUID; one to a record present only under other conditions than the referrer's is not checked.
- **Open:** a unit's view names only the group that places it; a later group of another condition that references the same record is not listed, though the user's choice is that it is.
- **Open:** where DBSIM stands a group with neither a position of its own nor a first-order route; the editor stands it at the map's corner (0, 0).
- **Open:** a HERC's or flyer's own position has not been seen in retail play: no retail record names one, so DBSIM honoring it is read from the code ([`../retail/formats/script-dat.md`](../retail/formats/script-dat.md#placement--the-actual-rule), rule 2). Confirming it means running retail DBSIM over such a mission.
- **Open:** whether VSHELL's `script.dat` reader for the briefing map (`ShellMap_LoadScriptDat`, VSHELL `004243d7`) has fixed arrays a long mission overruns.
- **Open:** whether every retail random table has an option whose range holds a roll of 0. A table with none picks no option at the editor's all-zero open, and its users keep their own references, which point nowhere, in that generation, while the layout shows the table's first option.
- **Open:** whether an input tape recorded on an ES1 mission with a zone of its own plays back. The tape holds the mission and not the zone, so playback reads the zone from `data\` or from an archive.

