using Herculan.Engine.Numerics;

namespace Herculan.Engine.Editor;

/// <summary>One of the Toolbox's tabs (<see cref="EditorToolbox"/>). Each game's editor supplies its own list of them.</summary>
/// <param name="label">What its button reads.</param>
public abstract class ToolboxTab(string label) {
	/// <summary>What its button reads.</summary>
	public string Label { get; } = label;

	/// <summary>Whether something its controls start is under way, which brings the tab up when it begins, wherever it was started.</summary>
	public virtual bool Busy => false;
}

/// <summary>A tab that holds a tool's own controls.</summary>
/// <param name="label"><inheritdoc cref="ToolboxTab(string)" path="/param[@name='label']/node()"/></param>
/// <param name="draw">Draws the controls.</param>
/// <param name="busy">Answers <see cref="Busy"/>, or null for a tool that is never under way.</param>
public sealed class ToolTab(string label, Action draw, Func<bool>? busy = null) : ToolboxTab(label) {
	/// <inheritdoc/>
	public override bool Busy => busy?.Invoke() == true;

	/// <summary>Draws the tool's controls.</summary>
	public void Draw() => draw();
}

/// <summary>One entry of a <see cref="UnitTab"/>.</summary>
/// <param name="TypeIndex">What it adds, by the tab's own numbering: a unit's type.</param>
/// <param name="Name">The name it is listed under.</param>
/// <param name="Contents">What it holds, shown on hover, or null for nothing to show.</param>
public sealed record UnitEntry(int TypeIndex, string Name, string? Contents = null);

/// <summary>A Toolbox entry being dragged toward the view: what it would add, and on which team.</summary>
/// <param name="Tab">The entry's tab.</param>
/// <param name="TypeIndex">The entry's type (<see cref="UnitEntry.TypeIndex"/>).</param>
/// <param name="Team">The team chosen.</param>
public readonly record struct ToolboxDrag(UnitTab Tab, int TypeIndex, Team Team);

/// <summary>One object of what a Toolbox drag adds, drawn while the drag is over the view.</summary>
/// <param name="Object">The object, which stands for no record (<see cref="PlacedObject.NoRecord"/>).</param>
/// <param name="Slot">Its place among what the drag adds, from 0.</param>
public readonly record struct Ghost(PlacedObject Object, int Slot);

/// <summary>
/// A tab of entries that each add something to the mission: the units of one kind, or ready-made groups of them. The game's
/// editor supplies the entries, why one cannot be added, the add and the ghosts of a drag; <see cref="EditorToolbox"/> draws
/// the list and its controls and asks for the adds.
/// </summary>
/// <param name="label"><inheritdoc cref="ToolboxTab(string)" path="/param[@name='label']/node()"/></param>
public abstract class UnitTab(string label) : ToolboxTab(label) {
	/// <summary>Every entry, in the order listed.</summary>
	public abstract IReadOnlyList<UnitEntry> Entries { get; }

	/// <summary>Whether an entry is listed for a team.</summary>
	/// <param name="typeIndex">The entry's type.</param>
	/// <param name="team">The team chosen.</param>
	public virtual bool Offers(int typeIndex, Team team) => true;

	/// <summary>Whether an add can join the selected group; false for one that always starts a group of its own.</summary>
	public virtual bool Joins => true;

	/// <summary>Whether what an entry adds is on a team, which the user then chooses; read only when <see cref="Joins"/> is false.</summary>
	public virtual bool HasTeam => true;

	/// <summary>Draws the tab's own controls, above those of the add. None unless a game's tab has some.</summary>
	public virtual void DrawControls() {
	}

	/// <summary>What a new one gets, said above the entries, or null for nothing to say.</summary>
	public virtual string? Note => null;

	/// <summary>A note under the entries, or null for none.</summary>
	public virtual string? Footnote => null;

	/// <summary>Why no entry can be added now, or null.</summary>
	public virtual string? WhyNoAdd => null;

	/// <summary>Why one entry cannot be added while others can, or null.</summary>
	/// <param name="typeIndex">The entry's type.</param>
	public virtual string? WhyNoEntry(int typeIndex) => null;

	/// <summary>Why an entry cannot join a group, or null when it can: the check <see cref="Add"/> refuses by.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	public abstract string? WhyNotJoin(short group);

	/// <summary>Adds an entry at a point on the ground. Answers why it could not, or null when it did.</summary>
	/// <param name="typeIndex">The entry's type.</param>
	/// <param name="team">The team, which a group it joins overrides.</param>
	/// <param name="x">The X, in world units.</param>
	/// <param name="y">The Y, in world units.</param>
	/// <param name="group">The row-16 GUID of the group it joins, or null for a group of its own.</param>
	public abstract string? Add(int typeIndex, Team team, int x, int y, short? group);

	/// <summary>The ghosts of what an entry adds, built as the add builds its objects, one for each the install can build.</summary>
	/// <param name="typeIndex">The entry's type.</param>
	/// <param name="team">The team.</param>
	public abstract IReadOnlyList<Ghost> BuildGhosts(int typeIndex, Team team);

	/// <summary>Stands an entry's ghosts where the add would stand its objects.</summary>
	/// <param name="typeIndex">The entry's type.</param>
	/// <param name="ghosts">The ghosts (<see cref="BuildGhosts"/>).</param>
	/// <param name="at">The ground under the pointer.</param>
	public abstract void StandGhosts(int typeIndex, IReadOnlyList<Ghost> ghosts, Vec3i at);
}
