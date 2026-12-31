using HercWorks.Core.Data.File.Msn;
using Herculan.Es1.Sim;
using ImGuiNET;

namespace Herculan.Es1.Editor;

/// <summary>
/// <see cref="TriggerThenList"/> for ES1: beside the groups a trigger brings in, its one change of a campaign variable. The base
/// game only releases a waiting group; the Expansion Pack has ES2's arrivals
/// (docs/es1/simulation/mission-groups.md#the-expansions-arrivals).
/// </summary>
/// <param name="index">The mission's index.</param>
/// <param name="editor">Edits the trigger and what waits on it.</param>
/// <param name="links">Draws the links.</param>
/// <param name="writes">Draws and edits the campaign variable.</param>
/// <param name="picksArrival">Whether the install's simulator has the Expansion Pack's arrivals.</param>
/// <param name="offersArrivals">Answers whether those arrivals are offered.</param>
internal sealed class Es1TriggerThenList(MissionIndex index, ActionEditor editor, PanelLinks links, Es1VariableWriteView writes, bool picksArrival,
		Func<bool> offersArrivals)
		: TriggerThenList(index, editor, links) {
	// The verb of an arrival in place: the retail missions' most common (Es1MissionSchema.NewAction).
	private const short InPlace = 1;

	/// <inheritdoc/>
	protected override IReadOnlyList<short> Arrivals => offersArrivals()
		? [Es1Deployment.PodWideVerb, Es1Deployment.PodNarrowVerb, Es1Deployment.WalkBehindVerb, Es1Deployment.WalkAheadVerb, InPlace]
		: [InPlace];

	/// <inheritdoc/>
	protected override string ArrivalKind(short verb) => picksArrival ? Es1Arrivals.Kind(verb) : Es1Arrivals.InPlace;

	/// <inheritdoc/>
	protected override string ArrivalChoice(short verb) => !picksArrival ? "In place" : verb switch {
		Es1Deployment.PodWideVerb => "By drop pod, in front of the player",
		Es1Deployment.PodNarrowVerb => "By drop pod, straight ahead of the player",
		Es1Deployment.WalkBehindVerb => "On foot, from behind the player",
		Es1Deployment.WalkAheadVerb => "On foot, from ahead of the player",
		_ => "In place",
	};

	/// <inheritdoc/>
	protected override string ArrivalNote(short verb) {
		string kind = ArrivalKind(verb);
		int distance = verb == Es1Deployment.WalkBehindVerb ? Es1Deployment.WalkBehindDistance : Es1Deployment.PodDistance;
		return kind == Es1Arrivals.InPlace
			? "It goes live where it stands when the trigger activates."
			: $"It arrives {kind}, at least {MeasureText.Meters(distance)} from the player, wherever they are when the trigger activates.";
	}

	/// <inheritdoc/>
	protected override bool DrawOthers(short guid, IReadOnlyList<TriggerFollower> follows, bool locked) =>
		writes.DrawTrigger(guid, locked);

	/// <inheritdoc/>
	protected override bool DrawSummaryOwn(short guid) => writes.DrawTriggerLine(guid);

	/// <inheritdoc/>
	protected override void DrawAddOthers(short guid, IReadOnlyList<TriggerFollower> follows) {
		string? why = writes.WhyNoAdd(guid);
		if (ImGui.MenuItem("Set a campaign variable", string.Empty, false, why == null)) {
			writes.RequestAdd(MissionSchema.ActionRow, guid);
		}

		EditorText.Tooltip(why);
	}
}
