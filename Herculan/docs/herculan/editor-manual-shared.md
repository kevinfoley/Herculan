# Mission Editor manual: the sections both games share

Both the [Earthsiege 2 manual](editor-manual.md) and the [Metaltech: Earthsiege manual](editor-manual-es1.md) include these sections. A manual includes one with a line that holds only a link to it, and the editor's Help shows the section in place of that line. A section here can link only to sections of this file.

### What a group decides

The group decides several things for all of its members:

- **Team.** Every member is on the group's team, human or Cybrid. A unit's own view shows its team but cannot change it.
- **Orders.** Orders belong to the group, not to its members, and every member carries them out together.
- **Arrival.** A group with a trigger under "Waits on" is not in the mission until that trigger fires. It then arrives as the trigger's "Arrives" choice says. A group with nothing under "Waits on" is in the mission from the start.

A group's **leader** is its first member. Under "Patrol" and "Search and destroy", only the leader walks the route and looks for targets, and the other members keep formation on it. No other member takes over when the leader is destroyed. The rest of the group then stops following the route and stops looking for targets, though its members still fight back when shot.

**The player's squad** is the first group in every mission. It holds the player and the player's squadmates, and it is always in the mission from the start.

### Where members stand

A group has one **position**. Under "Starts at", it is either a position of its own or the first waypoint of its route.

Each member has a **place** in the group, numbered from 1, and each place has its own spot in the group's **formation**:

- Place 1 stands on the group's position.
- Each later place stands on its own spot around the group's position, turned with the group's heading.

"Formation" in the group's view chooses the formation. HERC, flyer and structure groups each have their own set, and none of them has a name: unfolding "Formation" shows a diagram of where each place stands around the leader, with the group's front at the top, and hovering over an entry in the list shows its diagram before you pick it.

A member can instead stand at a **position of its own**, set by moving it. "Return to formation" puts it back in its default place. A structure stays at its own position for the whole mission. For a HERC or flyer other than the leader, its own position only sets where it starts when its group's order makes the members follow the leader in formation, as "Patrol" and "Search and destroy" do. It then leaves that position as soon as the mission starts and moves to its place in the formation around the leader.

### Whose "Cruise speed" counts

- Under "Patrol" and "Search and destroy", only the leader's "Cruise speed" counts. The other members keep formation on the leader at its pace, and run to catch up when they are more than 150 m from their place.
- Under an order that each member carries out by itself, such as "Travel", each walks at its own "Cruise speed", so a group whose members differ strings out. "Give its whole group this speed" in a HERC's view sets its speed on every HERC in its group.
- A guard walks back to its post at its own "Cruise speed".
- In a fight, every HERC moves at its top speed.

### One unit per pod

**A pod carries only a group's first member.** Any other members of the group appear where the mission placed them, with no pod, at the moment the pod opens. In other words, you normally shouldn't put more than one Cybrid in a group that will be spawned in a drop pod. The retail missions only ever bring in one unit per pod, though one trigger often spawns multiple pods. To bring in several units by pod, put each one in a group of its own and set every group's "Waits on" to the same trigger.

### Setting up a drop pod

1. Add a new Cybrid HERC to the scene. It starts out in a group by itself.
2. Create a new Trigger, or select an existing Trigger. Next to "Then:", click "Add...", then choose **Bring in a group**. You can add additional groups if you want the trigger to bring in multiple drop pods.
3. Still in the trigger, make sure you set "Arrives" to one of the two drop pod choices.

"Arrives" belongs to the trigger, not to the group, so every group the trigger brings in arrives the same way.

### Where the pod lands

**A drop pod always lands relative to the player, wherever the player happens to be when the trigger fires.** The group's own position on the map is never used, which is why the editor does not show a group arriving by drop pod in the 3D view. **There is no way to make a pod drop at a specific position or within a specific area.** This is not a limitation of the Mission Editor, it is how drop pods are coded in the original game.

The pod aims in a direction based on which way the player's HERC is facing. The exact direction is randomized:

| "Arrives" | Where the pod aims |
|---|---|
| "By drop pod, in front of the player" | Anywhere in the half-circle ahead of the player, up to 90° to either side |
| "By drop pod, straight ahead of the player" | Within 22.5° of straight ahead |

### When the pod lands on something

A pod's landing blast damages whatever is close to where it comes down. If the blast catches anything, even a unit whose shields absorb it, the pod opens empty and that group never arrives for the rest of the mission.

### Positions

A **position** is a point on the map. Positions are used by:

- groups, and any unit within a group that does not use the default formation;
- each waypoint of a route;
- each trigger area: a circle uses a single position as its center, and a box uses two positions as opposite corners.

Two things at the same point can share one position.

### Unused positions

A position that nothing uses any more, for example after deleting the group that stood on it, stays in the mission until it is removed. Edit > "Remove unused positions" removes them, except those that belong to a random table. Every position, used or unused, also sets the mission zone, so when removing unused positions would shrink the mission zone, the editor first asks whether to remove those too.

### What changes the mission zone

Placing or moving anything outside the mission zone grows it, and all three rectangles move out with it. Removing the positions that make up one of its edges shrinks it.

The boundary warning and the end of the mission apply to the player only.

## "When engaged, activates" triggers

A unit's "When engaged, activates" trigger activates when any of these happens:

- A unit on its side sights an enemy within 300 m of it. The sighting unit can be any unit on that side except the player.
- It is within 300 m of an enemy, and each of the two is aware of the other through a sighting.
- An enemy within 300 m of it hits any unit on its side.

## How missions are loaded

The simulator gameplay does not read MSN files directly; instead, the game's shell (the menus and management portion of the game) reads MSN files, parses it, and then writes the mission in a different format as SCRIPT.DAT, which is the file that the simulator reads.

Some elements of a mission, including the objects within it, can be made *conditional* based on campaign variables (which carry over from mission to mission) or on random rolls (which are decided when the shell loads the mission). The shell only includes the content that is actually needed in the SCRIPT.DAT file.

For example, a mission might have a particular group of Cybrids which is only included when a particular campaign variable has a value of `2`. When the shell parses the MSN file, it will check the value of this campaign variable. If the value matches, the group is written into the SCRIPT.DAT; otherwise, it's left out.

Note that *conditional* content is different than content that arrives on a trigger; for example, if a trigger causes some Cybrids to enter the mission, those units are part of the mission from the start and (in retail) count towards the simulator's limits.

## Sharing a mission

Mission metadata (author name, version, date and description) can be filled out in **Mission Settings > General > About**.

Use File > "Export Mission Bundle..." to export the mission as one `.hcm` (**H**ERCULAN **C**ustom **M**ission) file. A mission's own zone is part of the bundle. You can share the HCM file with other players.

### Importing and playing custom missions

After downloading a custom mission, you can import it using HERCULAN Engine's Custom Missions window, which can be accessed in the shell through the HERCULAN menu bar.
