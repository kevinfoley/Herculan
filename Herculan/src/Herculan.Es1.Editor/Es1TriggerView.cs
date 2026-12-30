using HercWorks.Core.Data.File.Msn;
using Herculan.Es1.Sim;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary><see cref="TriggerView"/> for ES1, whose six types test the player, the squad or the other groups, and none a chosen record.</summary>
/// <param name="index">The mission's index.</param>
/// <param name="editor">Edits the trigger.</param>
/// <param name="selection">The selection.</param>
/// <param name="links">Draws the links.</param>
/// <param name="then">Draws the Then list.</param>
internal sealed class Es1TriggerView(MissionIndex index, ActionEditor editor, SelectionState selection, PanelLinks links, TriggerThenList then)
		: TriggerView(index, editor, selection, links, then) {
	// The first type that tests groups other than the player's by their side or kind.
	private const short FirstGroupType = 2;

	/// <inheritdoc/>
	/// <remarks>docs/es1/simulation/world.md#trigger-areas--actions_evaluatetriggers-0001f87c</remarks>
	protected override string Subject(short type) => type switch {
		0 => "the player's HERC",
		1 => "any HERC of the player's squad",
		2 => "any human unit",
		3 => "any Cybrid unit",
		4 => "any HERC",
		5 => "any flyer",
		_ => $"nobody (unknown type {type})",
	};

	/// <inheritdoc/>
	protected override string? SubjectNote(short type) =>
		type is >= FirstGroupType and <= 5 ? "A group still waiting to arrive is not tested." : null;

	/// <inheritdoc/>
	protected override string NothingFires =>
		"Nothing activates it. Add an area below, or pick it as an object's \"When engaged, activates\" or \"When defeated, activates\".";
}
