using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary>
/// <see cref="MissionProblemText"/> for ES2 (<see cref="Es2MissionCheck"/>), which adds countdowns, orders, win and lose conditions,
/// the mission's text and what crashes DBSIM.
/// </summary>
internal sealed class Es2ProblemText : MissionProblemText {
	private readonly Es2MissionNames _names;
	private readonly Es2MissionLayout _layout;

	private Es2ProblemText(Es2MissionNames names, Es2MissionLayout layout) : base(names, layout) {
		_names = names;
		_layout = layout;
	}

	/// <summary>A finding's sentence, its record shown by its selection (<see cref="EditorFinding.Target"/>), if any.</summary>
	/// <param name="finding">The finding.</param>
	/// <param name="names">The mission's names.</param>
	/// <param name="layout">The layout.</param>
	public static string Of(EditorFinding finding, Es2MissionNames names, Es2MissionLayout layout) => new Es2ProblemText(names, layout).Sentence(finding);

	/// <inheritdoc/>
	protected override int RosterCap(int row) => RosterLimits.Cap(row);

	/// <inheritdoc/>
	protected override string? Own(MissionCheckFinding found, string who) => found.Kind switch {
		MissionCheckKind.MissingRecord when found is { Row: Es2MissionSchema.MovieRow, RefersTo: MissionSchema.ConditionRow } =>
			$"{who} depends on a missing condition, so it never plays.",
		// With no other record of the row, the load takes this one's lines as they are, which are other lines or none
		// (docs/retail/formats/msn-mission-file.md#row-5--the-debrief).
		MissionCheckKind.MissingRecord when found is
				{ Row: Es2MissionSchema.TextRow or Es2MissionSchema.DebriefRow, RefersTo: MissionSchema.ConditionRow } =>
			$"{who} depends on a missing condition, so its lines are wrong or never appear.",
		MissionCheckKind.MissingRecord when found is
				{ Row: Es2MissionSchema.TextRow, RefersTo: MissionCheckFinding.TextRow, Key: 0 } =>
			$"{who} references a missing line: remove it under \"Objective lines\", \"Briefing\" or \"Intelligence report\" in "
			+ "Mission Settings.",
		MissionCheckKind.NoTarget =>
			$"{who} has no target chosen under \"Activates when\", so it tests nothing in the mission: choose one there.",
		MissionCheckKind.MessageNeverPosted =>
			$"{who} never sends its message: HQ sends it once for each campaign variable the trigger sets, and it sets none. "
			+ "Add one with \"Add...\" > \"Set a campaign variable\", or remove the message.",
		MissionCheckKind.NoHeadingNoOrder =>
			$"{who} has neither a heading nor a first order, so the mission crashes as it loads: give it a first order.",
		MissionCheckKind.HercGroupNoOrder =>
			$"{who} has no first order, so the mission crashes once its HERCs start to act: give it a first order.",
		MissionCheckKind.FlyerOrder when found.Value == -1 =>
			$"{who} has no first order, so in vanilla the mission crashes once its flyers start to act: give it a first order.",
		MissionCheckKind.FlyerOrder =>
			$"{who} has the order \"{Es2Vocabulary.OrderVerb((short)found.Value)}\", which crashes the mission in vanilla once its flyers take it: choose "
			+ "another order.",
		MissionCheckKind.UnknownCondition =>
			$"{who} asks a test the mission has no case for ({found.Value}), so it answers as the one before it does: choose "
			+ "one under \"What happens\".",
		MissionCheckKind.UnknownSubject =>
			$"{who} has a kind of subject the mission has no case for ({found.Value}), so it answers as the one before it "
			+ "does: choose one under \"Who\".",
		MissionCheckKind.TextTooLong =>
			$"The mission's text runs to {found.Value} lines, and only the first {Es2TextEditing.LineCap} are read: remove "
			+ "lines under \"Text\" in Mission Settings > General.",
		MissionCheckKind.OrderTargetsOwnSide =>
			$"{who}'s {MeasureText.Ordinal(found.Value + 1)} order is \"Search and destroy\" on its own team, which it never "
			+ "attacks, and it goes after no other enemy: choose an enemy under \"Target\", or \"Patrol\" under \"Does\".",
		MissionCheckKind.EmptyInSomeStates =>
			$"{who} has no members when they are absent, which the mission does not handle: a win or lose "
			+ "condition, an order or a trigger that asks about the group can crash it or activate by mistake. Set \"Present "
			+ "when\" on the group instead of its members.",
		MissionCheckKind.NeverWrittenOff when found.Value == ObjectiveEditing.StructureSubject =>
			$"{who} can never come true: the structure it asks about can't be destroyed.",
		MissionCheckKind.NeverWrittenOff =>
			$"{who} can never come true: the group it asks about holds a structure that can't be destroyed, and a Cybrid group "
			+ "is written off only once every member is destroyed or immobilized.",
		MissionCheckKind.MapMarkersFull =>
			$"Over maximum map marker limit ({MapMarkerLimits.Cap}) by {found.Value - MapMarkerLimits.Cap}, so in vanilla the "
			+ "mission crashes as it starts: remove HERCs, flyers, structures or vehicles, or waypoints from the route of the "
			+ "squad's first order.",
		MissionCheckKind.ObjectsFull =>
			$"Over maximum object limit ({Es2ObjectLimits.Cap}) by {found.Value - Es2ObjectLimits.Cap}, so in vanilla the mission can "
			+ "crash soon after it starts: remove HERCs, flyers, structures or vehicles.",
		MissionCheckKind.DataLinkNoTarget =>
			$"{who} has no order with a target, and \"Squad target handling\" is "
			+ $"\"{SquadTargetHandlingEditor.Label((short)found.Value)}\", so the player can never complete a data link: give "
			+ "one of its orders a target under \"Target\", or choose another squad target handling.",
		MissionCheckKind.ArmedVehicleInConvoy =>
			$"{who} is led by a ground vehicle and has a {_names.TypeName(new ObjectKey(MissionSchema.StructureRow, (short)found.Value))} in it, so in "
			+ "vanilla the mission crashes: move that vehicle into a group led by a building, or set \"Playable in\" to "
			+ "\"HERCULAN only\" in Mission Settings > General.",
		_ => null,
	};

	/// <inheritdoc/>
	protected override string Who(EditorFinding finding) {
		var (found, target) = finding;
		switch (found.Row) {
			case Es2MissionSchema.TimerRow:
				return Numbered("Countdown", "A countdown", found.Row, (short)found.Key);
			case Es2MissionSchema.OrderRow:
				return target is GroupSelection group ? $"An order of {_names.GroupInSentence(group.Guid)}" : "An order";
			case Es2MissionSchema.ObjectiveRow when _layout.Objectives.FirstOrDefault(objective => objective.Index == found.Key) is { } objective:
				string role = objective.Fields.Required == ObjectiveEditing.Mandatory ? "Win condition" : "Lose condition";
				return $"{role} {_names.ObjectiveNumber(objective)}";
			case Es2MissionSchema.ObjectiveRow:
				return "A win or lose condition";
			case Es2MissionSchema.MovieRow:
				return "A briefing or debrief movie";
			case Es2MissionSchema.TextRow:
				return "The mission's text";
			case Es2MissionSchema.DebriefRow:
				return "The debrief";
			case MissionCheckFinding.TextRow:
				return "A line of the mission's text";
			default:
				return base.Who(finding);
		}
	}

	/// <inheritdoc/>
	protected override string Thing(int? row) => row switch {
		Es2MissionSchema.TimerRow => "countdown",
		Es2MissionSchema.OrderRow => "order",
		MissionCheckFinding.TextRow => "line of the mission's text",
		_ => base.Thing(row),
	};
}
