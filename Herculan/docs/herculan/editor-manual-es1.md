# Mission Editor manual

## The panels

- **"Mission"** lists what the mission holds: its groups with their members, its trigger areas, triggers, routes, conditions and random tables. Select an entry to show it in "Properties". Its "Problems" list says what would go wrong in play and what to change.
- **"Toolbox"** adds things to the mission. "Routes" and "Trigger Areas" place them with clicks on the ground. "HERCs", "Flyers" and "Structures" list the units: drag one onto the ground to add it.
- **"Properties"** is where you view and edit the selected unit, group, route, trigger area, trigger or condition.
- **"Mission Settings"** (Mission Settings > General) sets the [mission type](#winning-the-mission), the [theater and zone](#theaters-and-zones), and what the mission says [about itself](editor-manual-shared.md#sharing-a-mission).
- **"Mission Text"** (Mission Settings > Text) holds the [briefing, objectives and debriefings](#mission-text).

The View menu chooses what the 3D view draws, and "Top-down" looks at the mission from above. Edit > "Undo" takes back any change to the mission.

### Starting a mission

File > "New mission..." asks for a name, a zone, a theater, a time of day and a visibility. The mission it makes has the player's HERC alone, with one waypoint to reach.

File > "Save" writes the mission into the install's `MSN` folder. Play > "Play Mission" starts it in HERCULAN.

The Play menu's "Mission Difficulty", "Damage" and "Ammo" are the settings of the same names in the game's MISSION PARAMS menu: a change in either place changes both.

## Groups

Every unit in a mission belongs to a group. A group holds one kind of unit: HERCs, flyers or structures. It has at most eight members, or four for flyers.

[What a group decides](editor-manual-shared.md#what-a-group-decides)

### A group's order

A HERC or flyer group has one "Order", one "Route" and one "Target", and keeps them for the whole mission. [What each order attacks](#what-each-order-attacks) says what each order does. A structure group has none.

### The squad's HERCs

Select the player's squad, or one of its HERCs, to choose the HERCs it pilots. "Add a squadmate" gives the player up to three squadmates.

- **The player's HERC** has a chassis but no weapons of its own. It carries the chassis's standard weapons, or the ones last chosen for that chassis under "ARMING" before a single mission.
- **A squadmate's HERC** has a chassis and weapons, both set here.
- **The Expansion Pack's HERC** can be the player's only in a mission whose name starts with S2_ or B1_.

These HERCs are used when the mission is played from the editor, from "Custom Missions" or as a single mission. The game's own single missions also let the player change HERC and weapons under "ARMING" before the mission starts; custom missions do not. A career uses its own squad instead.

The squad's group also has an order, a route, a target and a formation. Its target decides [how most mission types are won](#winning-the-mission).

[Where members stand](editor-manual-shared.md#where-members-stand)

### Cruise speed

A HERC's "Cruise speed" sets how fast it walks when it is not fighting, as a share of its chassis's top speed.

[Whose "Cruise speed" counts](editor-manual-shared.md#whose-cruise-speed-counts)

### Loadouts

"Loadout" in the view of a HERC outside the squad sets the weapon on each hardpoint. For a Cybrid, Editor Settings > "Cybrid Loadouts" sets which weapons you can choose. "Vanilla" offers those the vanilla missions use on that hardpoint; "Unrestricted" offers any HERC weapon except the GL (grenade launcher), which fires nothing in the game.

## Triggers

A trigger activates once. It activates when a unit it watches for enters one of its trigger areas. It also activates when a unit is engaged or defeated, if that unit has the trigger under "When engaged, activates" or "When defeated, activates".

A trigger's areas test one of these: the player's HERC, any HERC of the player's squad, any human unit, any Cybrid unit, any HERC, or any flyer. The last four do not test a group that is still waiting to arrive.

"Then:" lists what the trigger does. It can bring in any number of groups, and it can set one [campaign variable](#campaign-variables).

[When engaged, activates](editor-manual-shared.md#when-engaged-activates-triggers)

It also activates when an enemy's shot strikes the unit, from any distance. While a HERC with its ECM on is targeting the unit, the trigger cannot activate.

## How groups arrive

A group that waits on a trigger is not drawn in play, does nothing and cannot be hit until the trigger activates. Without the Expansion Pack, a group can only appear where the mission placed it.

With the Expansion Pack, "Arrives" in the trigger also offers:

- **On foot**, from behind the player or from ahead. The group appears at least 420 m behind the player or 600 m ahead, wherever the player is when the trigger activates.
- **By drop pod**, described below.

A trigger that uses one of these needs the [Expansion Pack](#the-expansion-pack).

[One unit per pod](editor-manual-shared.md#one-unit-per-pod)

[Setting up a drop pod](editor-manual-shared.md#setting-up-a-drop-pod)

[Where the pod lands](editor-manual-shared.md#where-the-pod-lands)

### How far away the pod lands

The pod aims 600 m from the player. If that spot is within 30 m of a structure or of one of the zone's shapes, the pod moves further away along the same line, 12 m at a time, until it finds clear ground.

[When the pod lands on something](editor-manual-shared.md#when-the-pod-lands-on-something)

## The mission zone

### The three rectangles

The **mission zone** is the rectangle around all of the mission's [positions](editor-manual-shared.md#positions) and the map's origin (0, 0). The origin is always inside it: when every position is on one side of the origin, the mission zone still reaches back to it. View > "Play Area" shows the mission zone in the viewport as three rectangles, each further out than the last:

| Color | Where | What it marks |
|---|---|---|
| White | The mission zone's edge | Nothing in play. |
| Blue | 360 m outside the mission zone | The edge of the command screen's map. A player who crosses it is warned. |
| Red | 1,020 m outside the mission zone | A player who crosses it loses the mission. |

[What changes the mission zone](editor-manual-shared.md#what-changes-the-mission-zone)

[Positions](editor-manual-shared.md#positions)

[Unused positions](editor-manual-shared.md#unused-positions)

## Theaters and zones

The ground is flat. A **zone** is a layout of shapes standing on the ground. The shapes belong to no group. The **theater** gives the ground, the sky and the shapes their look. Units and routes keep their places when either changes, so after a change of zone, check that nothing stands inside a shape.

"Time of day" and "Visibility" change the light and how far the player can see. Under "Low" visibility, units also [sight each other](#awareness) from half as far away.

The editor's Play uses the mission's own theater, time of day and visibility. The game sometimes overrides them. SINGLE MISSION picks a random theater and takes the other two from MISSION PARAMS. In a career, the campaign sets the theater.

### Changing a zone's shapes

Missions share the game's zones, so the editor does not change those. To change the shapes, give the mission a zone of its own: click a shape, or open the "Zone Shapes" tab of the "Toolbox", and use "Give the mission its own zone". It starts as a copy of the zone the mission is played in, and only this mission uses it. Then you can:

- drag a selected shape's arrows to move it
- set its shape, position and heading in "Properties"
- press Delete to delete it
- drag a shape from the "Zone Shapes" tab onto the ground to add it

A mission's own zone holds at most 256 shapes. Choosing another zone in Mission Settings > General removes it. Vanilla cannot play a mission that has its own zone; HERCULAN can.

## Winning the mission

A mission has no list of objectives to complete. "Mission type" in Mission Settings decides what counts as success, and the text below it explains the choice. Most types ask about the "Target" of the player's squad, such as whether it is destroyed or whether it survives. When the type needs a target and the squad has none, the window says so.

The "Objectives" in "Mission Text" are only text. They do not change how the mission is won.

## Mission Text

- **Briefing:** what the player reads before the mission.
- **Objectives:** the lines the F11 panel lists in the mission.
- **Debriefings:** one for each way the mission can end. The mission type decides the possible endings, and each debriefing's heading says which ending it covers. An ending with no text shows the mission's last debriefing.

"Add a varying passage" adds a passage to a briefing or debriefing whose text depends on a campaign variable. Give it a text for each range of values. For any other value, the passage is left out.

With the Expansion Pack, "Language" chooses between the English, French and German texts. A language without a text shows none in the game, and "Start from the English text" copies the English one to translate.

## Campaign variables

A campaign variable is a number that carries over from one mission of a career to the next. "Present when" can make a unit or group depend on one.

Each of these can set one campaign variable:

- a trigger, when it activates;
- a unit, when it is destroyed, or for a HERC also when it is immobilized;
- a group, when every member is destroyed or immobilized.

The game itself uses some variables, which the editor's lists describe. A mission played outside a career starts with most variables at 0.

## How AI units find enemies

### Awareness

An AI unit attacks only enemies it is **aware** of. There are two ways to become aware of one:

- **Radar.** When a human unit and a Cybrid unit are within 600 m of each other with a clear line of sight, and either has its radar on, both are on radar. Every enemy within 6,000 m is then aware of each of them.
- **Sight.** A unit sights an enemy within 360 m, or 180 m under "Low" visibility, when the enemy is in its field of view and none of the zone's shapes is in the way. A HERC's field of view reaches about 79° to either side of where its torso faces. A structure's reaches all the way round. A sighting also makes every unit on the same side within 720 m of the enemy aware of it, unless the player made it. A unit that is hit counts as sighting whoever shot it.

Both are re-checked about every 4 seconds. A unit drops off radar if it is not picked up again, and a sighted enemy is forgotten if it is more than 720 m away or out of sight.

### When a unit's radar is on

- **The player's squadmates** follow the player's radar commands.
- **Other HERCs** follow their "Radar" setting outside a fight. Their radar is always on during a fight.
- **Flyers** have their radar off while they fly their route.

## What each order attacks

No order has a limit on how far away a target can be: a unit that is on radar can be attacked from anywhere on the map.

| Order | Who looks for targets | What it attacks | Fights back when shot |
|---|---|---|---|
| Patrol | The leader | Any enemy | Yes |
| Search and destroy | The leader | Only its "Target" | Yes |
| Guard | Every member | Enemy HERCs, the nearest to its post first | Yes, as a guard |
| Travel | Every member | Any enemy, without stopping | Yes, then resumes its order |
| Ram | Every member | Any enemy | No |
| Sleep | Nobody | Nothing | No |

A HERC looks for enemies about every 4 seconds. When a leader starts a fight, the rest of its group joins it. A HERC in a fight chooses its target again about every 20 seconds, and the fight ends when it finds none.

- **Guard:** the post is the "Target"'s position, or the first waypoint of the route when there is no "Target". When the "Target" is a group, the post is its first member's position. A guard with nothing to attack walks back when it is more than 120 m from its post. In vanilla without the Expansion Pack, a guard also walks its group's route between looks, so give a group that should hold still a "Target" and no route.
- **Travel:** every member walks the route and fires at enemies as it goes.
- **Ram:** the HERC charges and never fires. It is destroyed when it runs into anything, and the blast damages every HERC within 18 m, on either side.
- **Sleep:** the group stands still, even when shot.

### Flyers

- **Patrol:** the leader looks for any HERC or structure it is aware of, and the whole flight attacks it. Flyers do not attack other flyers.
- **Search and destroy:** the same, but only for the "Target".
- **Scout:** the flight flies its route and attacks nothing.
- **Sleep:** the flight does nothing.

### Gun towers

A gun tower turns toward a HERC or flyer it is aware of at any distance, and chooses again about every 4 seconds. It fires only within 240 m, in bursts of about 4 seconds separated by pauses of the same length.

[How missions are loaded](editor-manual-shared.md#how-missions-are-loaded)

## Limits

The bottom-left corner of the viewport shows how much the mission uses of its limits on HERCs, flyers, structures, positions, map markers and objects. A line over its limit is red. Conditional units always count here, but in vanilla they count only when they are loaded.

A mission holds at most 100 HERCs, 50 flyers and 50 structures. Eight of the 100 HERC slots are reserved for the player's squad. The editor does not add a unit past its limit.

There are also limits on triggers, trigger areas, positions, headings and the waypoints of one route. In vanilla, a mission over one of them crashes as it loads.

A mission also holds at most 80 HERCs, flyers and structures together, and the command screen's map at most 75 markers, or 85 with the Expansion Pack. Each unit takes a marker, and so does each waypoint of the squad's route after the first, up to nine. Both counts include eight places for the player's squad. In vanilla, a mission over either limit can crash. In HERCULAN, units over the limit are never noticed by other units, and markers over the limit are not shown.

"Problems" lists each limit the mission is over and what to remove.

## The Expansion Pack

Some theaters, zones, HERCs, flyers, structures and weapons come only with the Expansion Pack, and so do arrivals on foot and by drop pod. The editor offers them only on an install that has it.

To make a mission for the base game on such an install, turn on Editor Settings > "Base game content only". The editor then offers only what the base game has, and lists anything in the mission that the base game does not have under "Problems". The setting stays on for every mission until you turn it off.

With the setting off, "Needs the Expansion Pack" in the "Mission" panel lists the Expansion Pack content the mission uses, and map markers over the base game's limit. Mission Settings > General says whether the mission plays on the base game. The editor also tells you when you save or export. On an install without the Expansion Pack, that content is listed under "Problems".

With the Expansion Pack, a mission whose name starts with `S2_` or `B1_` uses BATTLESET 2's music, starting HERCs and autocannon damage, which drops with distance. Any other name uses the original's. The base game plays every name alike.

A mission replaces a campaign mission only when it is saved under that mission's name.

[Sharing a mission](editor-manual-shared.md#sharing-a-mission)
