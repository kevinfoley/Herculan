using HercWorks.Core.Data.File.Msn;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// What ES2's missions add to the shared names: a type from the install's tables (<see cref="Types"/>), ground vehicles told
/// from structures, what the triggers of ES2 test, what fires them and what they do (<see cref="Es2MissionIndex.Links"/>), and
/// the countdowns and objectives.
/// </summary>
internal sealed class Es2MissionNames : MissionNames {
	private readonly Es2MissionIndex _index;

	/// <param name="index">The mission's index.</param>
	/// <param name="types">The type names a roster record is named by.</param>
	public Es2MissionNames(Es2MissionIndex index, RosterTypeNames types) : base(index) {
		_index = index;
		Types = types;
	}

	/// <summary>The type names a roster record is named by.</summary>
	public RosterTypeNames Types { get; }

	private Es2MissionLayout Layout => _index.Layout;

	// ---- Objects -----------------------------------------------------------------------------------

	/// <inheritdoc/>
	protected override string TypeOf(MapObject? record) => Types.Name(record);

	/// <inheritdoc/>
	protected override string Kind(ObjectKey key) =>
		Layout.Entry(key.Row, key.Guid)?.Fields is BaseRosterEntry62 structure && Types.IsVehicle(structure)
			? "ground vehicles"
			: base.Kind(key);

	// ---- Triggers and countdowns -------------------------------------------------------------------

	/// <inheritdoc/>
	protected override string Who(PlannedAction trigger) {
		if (Layout.Entry<MissionAction82>(trigger.Guid)?.Fields is not { } fields) {
			return base.Who(trigger);
		}

		short target = ActionEditing.TargetBlock(fields.Type) is { } block && Layout.Entry(block + 5, fields.TargetRef) != null
			? fields.TargetRef
			: (short)-1;
		return fields.Type switch {
			MissionAction.SubjectBaseGroups => "a structure",
			MissionAction.SubjectTargetMech => target == -1 ? "a HERC not chosen" : TypeName(new ObjectKey(MissionSchema.MechRow, target)),
			MissionAction.SubjectTargetFlyer => target == -1 ? "a flyer not chosen" : TypeName(new ObjectKey(MissionSchema.FlyerRow, target)),
			MissionAction.SubjectTargetBase => target == -1 ? "a structure not chosen" : TypeName(new ObjectKey(MissionSchema.StructureRow, target)),
			MissionAction.SubjectTargetGroup => target == -1 ? "a group not chosen" : $"a member of {GroupInSentence(target)}",
			_ => base.Who(trigger),
		};
	}

	/// <summary>
	/// What fires a trigger with no areas: the countdowns firing it, else the objects firing it when engaged, else when defeated
	/// (<see cref="MissionNames.AnyOf"/>). Countdowns by their numbers.
	/// </summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	protected override string? CauseWithoutAreas(short guid) {
		var links = _index.Links(guid);
		var countdowns = links.FiringCountdowns.Select(countdown => RecordName.NumberIn(Layout, Es2MissionSchema.TimerRow, countdown)).OfType<int>().ToList();
		if (countdowns.Count > 0) {
			return $"countdown {Alternatives(countdowns)} runs out";
		}

		if (links.Engaged.Count > 0) {
			return $"{AnyOf(links.Engaged)} is engaged";
		}

		return links.Defeated.Count > 0 ? $"{AnyOf(links.Defeated)} is defeated" : null;
	}

	/// <inheritdoc/>
	protected override IReadOnlyList<string> Effects(short guid) {
		var follows = _index.Links(guid).Follows;
		var effects = new List<string>();
		var groups = follows.OfType<BringsInGroup>().ToList();
		if (groups.Count > 0) {
			effects.Add(groups.Count == 1 ? $"brings in {GroupInSentence(groups[0].Group)}" : $"brings in {groups.Count} groups");
		}

		var orders = follows.OfType<EndsOrder>().ToList();
		if (orders.Count > 0) {
			effects.Add(orders.Count == 1 ? $"moves {GroupInSentence(orders[0].Group)} on" : $"moves {orders.Count} groups on");
		}

		var countdowns = follows.OfType<StartsCountdown>().ToList();
		if (countdowns.Count > 0) {
			effects.Add(countdowns.Count == 1 && RecordName.NumberIn(Layout, Es2MissionSchema.TimerRow, countdowns[0].Countdown) is { } number
				? $"starts countdown {number}"
				: $"starts {countdowns.Count} countdowns");
		}

		if (Layout.Entry<MissionAction82>(guid)?.Fields is { } fields) {
			var variables = Enumerable.Range(0, fields.CounterPairs.Length / 2).Select(pair => fields.CounterPairs[pair * 2])
				.Where(variable => variable >= 0).ToList();
			if (variables.Count > 0) {
				effects.Add(variables.Count == 1 ? $"sets campaign variable {variables[0]}" : $"sets {variables.Count} campaign variables");
			}

			if (fields.MessageId > 0) {
				effects.Add("sends a message");
			}
		}

		return effects;
	}

	/// <summary>
	/// A row-11 countdown by its delay and what starts it (<see cref="Cause"/>), numbered by its place in row 11.
	/// A start the layout has no trigger for is the mission's start, as the generation resolves it to none.
	/// </summary>
	/// <param name="guid">The countdown's row-11 GUID.</param>
	public RecordName Countdown(short guid) {
		if (RecordName.NumberIn(Layout, Es2MissionSchema.TimerRow, guid) is not { } number || Layout.Entry<ActionTimer30>(guid)?.Fields is not { } fields) {
			return new RecordName("A countdown not in the mission");
		}

		string delay = MeasureText.Duration(fields.Delay);
		string start = _index.Action(fields.PrimaryActionRef) != null ? $"after {Cause(fields.PrimaryActionRef)}" : "from mission start";
		return new RecordName($"Countdown: {delay} {start}", $"(countdown {number})");
	}

	// ---- Objectives --------------------------------------------------------------------------------

	/// <summary>
	/// An objective as one sentence (<see cref="ObjectiveSentence"/>), numbered by its place in row 17.
	/// </summary>
	/// <param name="objective">The objective.</param>
	public RecordName Objective(LayoutObjective objective) {
		int position = 0;
		while (position < Layout.Objectives.Count && Layout.Objectives[position].Index != objective.Index) {
			position++;
		}

		return new RecordName(ObjectiveSentence(objective.Fields), $"(objective {RecordName.NumberAt(position)})");
	}

	/// <summary>A row-17 record by <see cref="Objective(LayoutObjective)"/>, or a note when the row has none there.</summary>
	/// <param name="record">The record's index in row 17.</param>
	public RecordName Objective(int record) =>
		Layout.Objectives.FirstOrDefault(objective => objective.Index == record) is { } found
			? Objective(found)
			: new RecordName("An objective not in the mission");

	/// <summary>
	/// What an objective asks, as one sentence: whether it must or must not happen, then its subject and its
	/// condition (docs/retail/simulation/mission-objectives.md#what-each-condition-asks).
	/// </summary>
	/// <param name="fields">The objective.</param>
	public string ObjectiveSentence(MissionObjective58 fields) {
		string role = fields.Required == ObjectiveEditing.Mandatory ? "Must happen" : "Must not happen";
		return $"{role}: {ObjectiveClause(fields)}";
	}

	// The subject and the condition as a clause; a data-link condition names the player, whatever the subject.
	private string ObjectiveClause(MissionObjective58 fields) {
		short code = fields.ConditionCode;
		if (!ObjectiveEditing.TestsSubject(code)) {
			return code is MissionObjective.ConditionDataLink or MissionObjective.ConditionDataLinkAlso
				? "the player completes a data link"
				: "the player has not completed a data link";
		}

		if (fields.SubjectKind == ObjectiveEditing.GroupSubject) {
			string group = _index.Group(fields.SubjectRef) != null ? GroupInSentence(fields.SubjectRef) : "a group not in the mission";
			bool plural = GroupPlural(fields.SubjectRef);
			return code switch {
				MissionObjective.ConditionOrderComplete => plural
					? $"{group} finish their order on {RouteInSentence(fields.RouteRef)}"
					: $"{group} finishes its order on {RouteInSentence(fields.RouteRef)}",
				MissionObjective.ConditionLost => $"{group} {(plural ? "are" : "is")} written off",
				MissionObjective.ConditionClear => $"{group} {(plural ? "are" : "is")} clear of threats and not written off",
				MissionObjective.ConditionEngaged => $"{group} {(plural ? "have" : "has")} a member engaged",
				MissionObjective.ConditionDisarmed => $"{group} {(plural ? "are" : "is")} all disarmed",
				MissionObjective.ConditionUnengaged => $"{group} {(plural ? "have" : "has")} no member engaged",
				_ => $"{group}: an unknown test ({code})",
			};
		}

		string subject = fields.SubjectKind switch {
			ObjectiveEditing.HercSubject => Object(new ObjectKey(MissionSchema.MechRow, fields.SubjectRef)).Full,
			2 => Object(new ObjectKey(MissionSchema.FlyerRow, fields.SubjectRef)).Full,
			ObjectiveEditing.StructureSubject => Object(new ObjectKey(MissionSchema.StructureRow, fields.SubjectRef)).Full,
			_ => $"an unknown subject ({fields.SubjectKind})",
		};

		// A finished order is its group's: named by the group, as the view's Asked of names it.
		if (code == MissionObjective.ConditionOrderComplete && _index.SubjectGroup(fields) is not -1 and var owner) {
			return GroupPlural(owner)
				? $"{GroupInSentence(owner)} finish their order on {RouteInSentence(fields.RouteRef)}"
				: $"{GroupInSentence(owner)} finishes its order on {RouteInSentence(fields.RouteRef)}";
		}

		return code switch {
			MissionObjective.ConditionOrderComplete => $"the group of {subject} finishes its order on {RouteInSentence(fields.RouteRef)}",
			MissionObjective.ConditionLost => $"{subject} is destroyed or immobilized",
			MissionObjective.ConditionClear => $"{subject} is clear of threats",
			MissionObjective.ConditionEngaged => $"{subject} is engaged",
			MissionObjective.ConditionDisarmed => $"{subject} is disarmed",
			MissionObjective.ConditionUnengaged => $"{subject} is not engaged",
			_ => $"{subject}: an unknown test ({code})",
		};
	}
}
