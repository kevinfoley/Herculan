# Mission Editor manual

## Groups

Every unit in a mission belongs to a group. A group holds one kind of unit: HERCs, flyers, or structures and ground vehicles.

[What a group decides](editor-manual-shared.md#what-a-group-decides)

### Working through orders

A group works through up to ten orders in turn. It moves on to the next order when the current one is done, or when that order's "Ends when" trigger fires, and it stays on its last order. The group walks only its first order's route, whatever routes its later orders name, and that is the route it can start on under "Starts at". [What each order attacks](#what-each-order-attacks) says what each order does.

[Where members stand](editor-manual-shared.md#where-members-stand)

### What only some formations and units do

- The player's squad's formation cannot be changed.
- A structure group's formation has a fixed number of places. Members past that number stand on the group's position.
- Some structure formations also turn the structure standing on a place, which the diagram shows as the direction of that place's line.
- A ground vehicle does not stay at a position of its own: the first vehicle that is not destroyed or immobilized drives the group's route, and the others drive to their places in the formation around it.
- Flyers follow their leader in formation under "Travel" too.

A structure group can also lay a **base pad**: a concrete pad painted over the ground tile under the group, with the ground under it levelled. Its structures then stand at a fixed spot in that tile. Only some structure formations have a base pad, and picking one without a pad stops the group laying one.

### How fast HERCs walk

A HERC's "Cruise speed" sets how fast it walks when it is not fighting. "Default" is the speed almost every retail HERC uses, and it is well below top speed for the fast chassis: a MAVERICK walks at about two fifths of its top speed, and an OUTLAW or TOMAHAWK runs at about three fifths. The slider shows each setting as km/h on level ground for the HERC's chassis. A HERC walks rather than runs below a speed set by its chassis, and running covers about twice the ground, so the slider jumps where the HERC starts to run.

[Whose "Cruise speed" counts](editor-manual-shared.md#whose-cruise-speed-counts)

"Follow" is another order that each member carries out by itself.

## Drop pods

Drop pods are used for Cybrids to dynamically deploy in a mission zone when a trigger is activated.

[One unit per pod](editor-manual-shared.md#one-unit-per-pod)

[Setting up a drop pod](editor-manual-shared.md#setting-up-a-drop-pod)

[Where the pod lands](editor-manual-shared.md#where-the-pod-lands)

### How far away the pod lands

The pod aims 900 m from the player. At that distance, "straight ahead of the player" is a stretch about 700 m wide. If the spot it picks is too steep to stand on, or too close to a structure, the pod moves further away from the player along the same line, 12 m at a time, until it finds clear ground. It does not avoid other units.

[When the pod lands on something](editor-manual-shared.md#when-the-pod-lands-on-something)

### When the player is near the edge of the map

Nothing stops a pod from aiming past the edge of the terrain. Past the east or west edge, the pod lands off the map, where no terrain is drawn, and its unit is stranded there: it can shoot but never move. Past the north or south edge, the original game freezes, while HERCULAN drops the pod off the map instead. Keep each drop pod trigger to places where the player is more than 900 m from every edge of the terrain.

## Budgets

The bottom-left corner of the viewport shows vanilla limits and the current mission's usage of those limits. Note that objects which are only included in the mission conditionally (e.g. a group that only is included when a campaign variable has a certain value) are always counted towards the budget displayed in the Editor, but in retail they would only count against the budget when actually loaded in the mission. See [How missions are loaded](editor-manual-shared.md#how-missions-are-loaded).

- **HERCs, Flyers and Buildings & vehicles** count the units the mission places. The player and each squadmate take two HERC slots each. Structures and ground vehicles share one budget. The editor does not add a unit past its limit unless the mission is [playable in HERCULAN only](#playable-in-herculan-only).
- **Objects** counts every HERC, flyer, structure and ground vehicle the mission places, the squad's included. In retail, past the limit the mission can crash soon after it starts. HERCULAN runs it.
- **Positions** and **Map markers** are explained below.

Every one of these limits is retail's alone: HERCULAN has none of them.

[Positions](editor-manual-shared.md#positions)

### The limit on positions

A shared position counts once. A position that nothing uses any more, for example after deleting the group that stood on it, still counts until it is removed. Edit > "Remove unused positions" removes them, except those a random table picks. Every position, used or unused, also sets the [mission zone](#the-mission-zone), so when removing unused positions would shrink the mission zone, the editor first asks whether to remove those too.

In retail, a mission with more positions than the limit crashes on load. HERCULAN does not have a limit.

### Map markers

The heads-down map shows a marker for each of these:

- every HERC, flyer, structure and ground vehicle in the mission, including the player's squad and units that arrive later;
- each waypoint of the player's route after the first, up to nine;
- the nav marker.

In retail, a mission that needs more markers than the limit crashes as it starts. HERCULAN runs it and shows every marker.

### Playable in HERCULAN only

Mission Settings > General > "Playable in" chooses between "Vanilla and HERCULAN", the default, and "HERCULAN only". A mission playable only in HERCULAN is held to none of the limits above, and Problems does not list a MOBILE MISSILE in a group led by a ground vehicle, which crashes retail alone. Retail ignores the setting and still loads the mission, but if any vanilla limits are exceeded, the game will crash.

Switching back to "Retail and HERCULAN" deletes nothing. Problems lists each limit the mission is over, and the editor adds no more units of a kind that is over its limit.

The setting is saved in the `.MSN`, after the last of the records retail reads. A mission file that ends partway through its win and lose conditions, as retail's `DEMO2` does, cannot carry it.

## The mission zone

The **mission zone** is the rectangle around all of the mission's [positions](editor-manual-shared.md#positions), used and unused. View > "Play Area" shows it in the viewport as three rectangles, each further out than the last:

| Color | Where | What it marks |
|---|---|---|
| White | The mission zone's edge | The heads-down map draws this edge as its red border. A player who crosses it is warned "Approaching mission zone boundary". |
| Blue | 360 m outside the mission zone | The edge of the heads-down map. The map shows terrain up to here, and the player cannot pan it any further. |
| Red | 660 m outside the mission zone | A player who crosses it has the mission aborted: "Rules of engagement violated. Mission aborted." |

[What changes the mission zone](editor-manual-shared.md#what-changes-the-mission-zone)

## How AI units find enemies

### Awareness

An AI unit can only attack an enemy it is **aware** of. It becomes aware of an enemy in two ways:

- **The enemy is on radar** ([below](#on-radar)). Every AI unit on the opposing side within 6,000 m of it is then aware of it, which on most maps is every unit in the mission.
- **Its side sights the enemy.** A unit sights an enemy within 480 m when the enemy is inside its field of view and the terrain does not block the line of sight. A HERC sees about 79° to either side of the direction its torso faces; a structure sees all the way round. When a unit is hit, it counts as sighting whoever shot it.

A sighting makes every unit on the sighting unit's side within 600 m of the enemy aware of it. The player's own sightings are the exception: they are not passed on to the player's squadmates. Awareness from a sighting ends once the unit and the enemy are more than 600 m apart along the ground, or the terrain blocks the line of sight between them. This is re-checked about every 5 seconds.

### On radar

A unit is **on radar** when an enemy's radar has picked it up. Being on radar is what makes the whole map aware of a unit.

For a human unit and a Cybrid unit that have a clear line of sight to each other:

| Distance between them | Result                                                          |
| --------------------- | --------------------------------------------------------------- |
| Up to 840 m           | If either has its radar active, each can see the other on radar |
| 840 m to 1,200 m      | Whichever has its radar active is on radar                      |
| Over 1,200 m          | Neither can see the other on radar                              |

If neither has its radar active, neither is on radar. A unit stays on radar until about 5 seconds after this rule last applied to it.

As soon as a Cybrid with its radar on comes within 840 m of the player and has a clear line of sight, every Cybrid on the map is aware of the player. Most orders still attack only enemies close by ([What each order attacks](#what-each-order-attacks)), but a "Guard" with no "Target" and a "Search and destroy" targeting the player's squad act on this from anywhere on the map.

### When a unit's radar is on

- **The player's HERC** starts each mission with its radar off.
- **The player's squadmates** follow the player's radar commands.
- **Other HERCs** follow their "Radar" setting while they carry out their order. "On" keeps the radar on. "Off outside a fight" keeps it off. Whatever the setting, a HERC's radar is on while it fights, and a HERC under "Travel" or "Follow" also switches it on while it is watching an enemy.
- **Listening posts and radar towers** always have their radar on.
- **Aircraft** have their radar off while they fly their route.

## What each order attacks

Each order decides which enemies a group looks for and how far it reaches. Reach is measured from the HERC doing the looking, except under "Guard". A group's **leader** is its first member.

| Order | Who looks for targets | What it attacks | Reach | Fights back when shot |
|---|---|---|---|---|
| Patrol | The leader | Any enemy | 600 m | Yes |
| Search and destroy | The leader | Only its "Target" | 6,000 m | Yes |
| Guard, with a "Target" | Every member | Enemy HERCs | 540 m from the post | Yes |
| Guard, no "Target" | Every member | Enemy HERCs | 5,880 m from the post | Yes |
| Travel, Follow | Every member | Any enemy, without stopping | 600 m | Yes, then resumes its order |
| Ram | Every member | Any enemy | 600 m | No |
| Sleep | Nobody | Nothing | None | No |

A HERC looks only for enemies it is aware of, and looks again about every 5 seconds.

### Once a fight starts

- When a group's leader starts a fight, every other member joins it, each choosing its own target.
- Under every order except "Sleep" and "Ram", a HERC that is shot fights back, usually against whoever shot it. A guard instead takes the enemy HERC nearest its post ([Guard](#guard)).
- A fighting HERC chooses its target again about every 24 seconds, from the enemies it is aware of within 600 m. Under "Search and destroy", it switches to its "Target" if it is aware of it within 6,000 m. The fight ends when it finds nothing. Under "Travel" and "Follow" it ends at that point anyway ([Travel and Follow](#travel-and-follow)).

### Patrol

The group walks its route. The leader attacks any enemy it is aware of within 600 m; the other members do not look for targets themselves. The order's "Target" does not change what the group attacks or how far it reaches.

### Search and destroy

The leader looks only for the order's "Target". When the "Target" is a group, any member of that group counts. The reach is 6,000 m, so the group goes after its "Target" anywhere on the map once it is aware of it. It walks past every other enemy unless one shoots at it.

### Guard

Each member holds a **post**:

- With a "Target", the post is the "Target"'s position. When the "Target" is a group, the post is the position of its first member.
- With no "Target", the post is the first waypoint of the group's route.

Guards stand between 60 m and 180 m from the post, facing outward, and walk back when they are further away. Each guard looks for the enemy HERC nearest the post, measuring along the ground from the post rather than from itself: within 540 m with a "Target", and within 5,880 m without one. It prefers HERCs that fewer others are already attacking. Guards do not go after structures, vehicles or aircraft by choice; they attack one only when it shoots them and no enemy HERC is within reach. A guard chases its target for about 24 seconds, then returns to guarding and looks again at once.

> **A "Guard" with no "Target" covers the whole map.** Once an enemy HERC is on radar, every such guard leaves its post and goes after it, wherever it is. Give the order a "Target" to keep the guards close to their post.

> **A "Guard" with a "Target" can end at the start of the mission.** The order ends once its "Target" is destroyed, or once no enemy group's current order names the same "Target". That enemy group must also still have a member that is not destroyed, immobilized or left with no working weapon. In most missions no enemy group names it, so the order ends the moment the mission starts and the group moves straight on to its next order. A "Guard" that is the group's last order is not affected: the group keeps guarding.

### Travel and Follow

Under "Travel" every member walks the group's route; under "Follow" every member walks towards the order's "Target" and stops 150 m short of it. When the "Target" is a group, they follow its first member. While moving, each member watches the most suitable enemy it is aware of within 600 m and fires at it without stopping. A member that is shot stops to fight, but it returns to its order the next time it chooses a target, about 24 seconds later.

### Ram

Each member picks the most suitable enemy it is aware of within 600 m, picks again about every 5 seconds, and charges into it. It never fires, and it ignores being shot. The order's "Target" does not change what it rams.

### Sleep

The group stands still, attacks nothing and ignores being shot. Its radar follows its "Radar" setting, so a sleeping HERC with its radar "On" still puts nearby enemies on radar.

### Aircraft

- **Patrol:** the flight's leader looks about every 2.4 seconds for any HERC, vehicle or structure it is aware of within 600 m. Aircraft do not attack other aircraft. The whole flight attacks the leader's target together.
- **Search and destroy:** as for a patrol, but only the order's "Target", within 6,000 m.
- **Travel:** the flight flies its route and attacks nothing.

Being shot does not make an aircraft fight back.

### Gun towers and missile towers

A tower picks an enemy HERC, vehicle or aircraft it is aware of within 360 m, and picks again about every 5 seconds. It fires only at targets within 240 m, in bursts of about 5 seconds separated by pauses of about 5 seconds. Being shot does not make a tower change its target.

["When engaged, activates" triggers](editor-manual-shared.md#when-engaged-activates-triggers)

It also activates when an enemy hits the unit while it is that enemy's selected target, from any distance.

While the player's ECM jams a unit, that unit's trigger cannot activate.

[How missions are loaded](editor-manual-shared.md#how-missions-are-loaded)

Objectives can be conditional too.

### Limits and conditional content

The simulator's limits, such as the maximum of 112 objects in the scene, do not apply when the MSN file is being parsed. This means that a MSN file which exceeds some of retail's simulator limits can technically still be valid with properly configured conditionals. For example, a MSN could have 130 objects, but 20 of them only load when a particular campaign variable is `1` and 25 of them only load when the same variable is `2`. This way, the total number of objects that reaches the simulator is never more than 112.

The Mission Editor does *not* take conditionals into account when calculating whether limits have been exceeded. It is technically possible to build a mission which the Editor says exceeds the limits, but that will actually play correctly in retail. This requires great care and is not recommended. Most retail missions do not come anywhere close to the limits.

Limits do not apply in HERCULAN Engine.

## Terrain

A mission is played on a terrain: one of the original game's "zones", or a custom terrain made using the Mission Editor. **File > New mission** offers both under "Terrain". **Mission Settings > Terrain** shows the zone the mission is played in, and can be used to import or export heightmap. The terrain's texture is determined by the selected theater (each Sector in the vanilla campaign has its own theater).

A **heightmap image** is a grayscale picture of the ground seen from above, north at the top: a PNG, or a raw 8-bit file (one byte per pixel, no header). It is 128×128 or 256×256 pixels, and each pixel is one patch of ground. Black is the lowest ground and white the highest. An image of another size, or with any colored pixel, is refused: resize or convert it in an image editor first.

- **Cell size** is how wide the patch of ground under each pixel of the heightmap is, from 24.6 m to 196.6 m. A 256-pixel image with 49.2 m cells makes a terrain 12.6 km across.
- **Highest point** is how far above black ground white ground stands. This depends on cell size.

When the terrain is replaced by one of another size, everything in the mission moves with the terrain's center. Everything in the mission zone will be vertically aligned to the new terrain (with flyers keeping their relative height from the terrain). A custom mission's custom terrain is saved alongside the `.MSN` with two files, a `.DAT` and a `.DBA`.

**Sculpting.** Terrain can be manually shaped in the Mission Editor using the Toolbox's "Sculpt Terrain" tab. While this tab is active, clicking and dragging in the 3D view manipulates ("sculpts") the terrain in a circle around the cursor (the "brush"). There are several sculpting modes. While sculpting, the terrain's original shape is shown, without the flattening that is applied by buildings in the mission zone.

[Sharing a mission](editor-manual-shared.md#sharing-a-mission)
