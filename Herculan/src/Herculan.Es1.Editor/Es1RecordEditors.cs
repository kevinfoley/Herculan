using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>
/// Sets what a group does, its order, route and target, each edit one step of the undo history. The group's record holds one of
/// each (docs/es1/simulation/mission-groups.md#the-group-record).
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
internal sealed class Es1OrderEditor(Es1MissionDocument source, EditHistory history, SceneSync sync) : IEditorTool {
	private Func<string?>? _requested;

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Asks for a group to have an order.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="order">The order's word.</param>
	public void RequestOrder(short group, short order) => Ask(group, (Es1Field.GroupOrder, order));

	/// <summary>Asks for a group to walk a route.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="route">The row-8 GUID, or <c>-1</c> for none.</param>
	public void RequestRoute(short group, short route) => Ask(group, (Es1Field.GroupRoute, route));

	/// <summary>Asks for a group to have a target.</summary>
	/// <param name="group">The group's row-16 GUID.</param>
	/// <param name="kind">The target's kind, or <c>-1</c> for no target.</param>
	/// <param name="target">The target's GUID, or <c>-1</c>.</param>
	public void RequestTarget(short group, short kind, short target) =>
		Ask(group, (Es1Field.GroupTargetKind, kind), (Es1Field.GroupTarget, target));

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}

	private void Ask(short group, params (MsnField Field, short Value)[] words) => _requested = () => {
		if (source.Layout.Entry<Es1Group>(group)?.Fields is not { } fields) {
			return PointMover.GroupGone;
		}

		return words.All(word => word.Field.Get(fields) == word.Value) ? null : Es1Edits.Commit(history, sync, () => source.Change(() => {
			foreach (var (field, value) in words) {
				source.SetField(field, group, value);
			}
		}));
	};
}

/// <summary>Changes the type of a HERC, flyer or structure (<see cref="Es1UnitGroups.SetType"/>), each edit one step of the undo history.</summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
internal sealed class Es1TypeEditor(Es1MissionDocument source, EditHistory history, SceneSync sync) : IEditorTool {
	private Func<string?>? _requested;

	/// <summary>Why the last edit run could not be made, or null.</summary>
	public string? Failure { get; private set; }

	/// <summary>Whether a unit picks from a random table, whose option can supply its type.</summary>
	/// <param name="key">The unit's record.</param>
	public bool Drawn(ObjectKey key) => source.Layout.Entry(key.Row, key.Guid)?.Presence.Picks.Count > 0;

	/// <summary>A unit's type, or <c>-1</c> for one the layout does not have.</summary>
	/// <param name="key">The unit's record.</param>
	public int Current(ObjectKey key) =>
		source.Layout.Entry(key.Row, key.Guid) is { } entry ? Es1Field.RosterType(key.Row).Get(entry.Fields) : -1;

	/// <summary>Asks for a unit to become a type.</summary>
	/// <param name="key">The unit's record.</param>
	/// <param name="type">The type.</param>
	public void Request(ObjectKey key, int type) => _requested = () =>
		source.Layout.Entry(key.Row, key.Guid) == null ? PointMover.ObjectGone
			: Drawn(key) ? "A random table picks its type."
			: Current(key) == type ? null
			: Es1Edits.Commit(history, sync, () => Es1UnitGroups.SetType(source, key.Row, key.Guid, (short)type));

	/// <summary>Makes the edit asked for since the last call, if any; <see cref="Failure"/> says why one could not be made.</summary>
	public void RunRequest() {
		if (_requested is { } edit) {
			_requested = null;
			Failure = edit();
		}
	}
}

/// <summary>Makes ES1's own edits.</summary>
internal static class Es1Edits {
	/// <summary>Makes a change, syncs the scene with it and records it as one step. Answers why it was refused, or null.</summary>
	/// <param name="history">The undo history.</param>
	/// <param name="sync">What syncs the scene with the document.</param>
	/// <param name="change">Writes the records.</param>
	public static string? Commit(EditHistory history, SceneSync sync, Func<MsnEdit> change) {
		MsnEdit made;
		try {
			made = sync.Run(change);
		} catch (InvalidOperationException ex) {
			return ex.Message;
		}

		history.Record(new RecordsEdit(sync, made));
		return null;
	}
}

/// <summary>ES1's formations, from its three tables (docs/es1/formats/formations-dat.md). None turns a structure or lays ground.</summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index.</param>
/// <param name="tables">The formation tables.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
internal sealed class Es1FormationEditor(Es1MissionDocument source, Es1MissionIndex index, Es1PlacementTables tables, EditHistory history,
		SceneSync sync) : FormationEditor(source, index, history, sync) {
	/// <inheritdoc/>
	/// <remarks>The shell's map places the squad by its group's formation too (docs/es1/formats/formations-dat.md#the-shells-squad).</remarks>
	protected override string? WhySquadFixed => null;

	/// <inheritdoc/>
	public override int Count(int memberRow) => memberRow switch {
		MissionSchema.MechRow => tables.Mechs.Formations.Length,
		MissionSchema.FlyerRow => tables.Flyers.Formations.Length,
		_ => tables.Structures.Formations.Length,
	};

	/// <inheritdoc/>
	public override IReadOnlyList<FormationPlace> Places(int memberRow, int formation) {
		if (formation < 0 || formation >= Count(memberRow)) {
			return [];
		}

		return memberRow switch {
			MissionSchema.MechRow => tables.Mechs.Formations[formation].Slots.Select(slot => new FormationPlace(slot.X, slot.Y, 0)).ToList(),
			MissionSchema.FlyerRow => tables.Flyers.Formations[formation].Slots.Select(slot => new FormationPlace(slot.X, slot.Y, 0)).ToList(),
			_ => tables.Structures.Formations[formation].Slots.Select(slot => new FormationPlace(slot.X, slot.Y, 0)).ToList(),
		};
	}
}

/// <summary>ES1's part of a trigger's edits: its types, and what references it, which is groups and units alone.</summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
/// <param name="selection">The selection.</param>
internal sealed class Es1ActionEditor(Es1MissionDocument source, EditHistory history, SceneSync sync, SelectionState selection)
		: ActionEditor(source, history, sync, selection) {
	/// <inheritdoc/>
	/// <remarks>docs/es1/simulation/world.md#trigger-areas--actions_evaluatetriggers-0001f87c</remarks>
	public override short LastType => 5;

	/// <inheritdoc/>
	protected override string? RefusesType(short action, short type) =>
		type < 0 || type > LastType ? "ES1 has no trigger of that type." : null;

	/// <inheritdoc/>
	protected override MsnEdit SetType(short action, short type) => source.Change(() => source.SetField(Es1Field.ActionType, action, type));

	/// <inheritdoc/>
	public override TriggerDeleteBlockers BlockersOf(short action) {
		if (WhyFixed(action) is { } reason) {
			return new TriggerDeleteBlockers(reason, [], [], 0);
		}

		var named = source.Namers(MissionSchema.ActionRow, action)
			.Select(record => (record.Row, Guid: source.RecordAt(record)?.GUID ?? (short)-1)).ToList();
		return new TriggerDeleteBlockers(null,
			named.Where(name => name.Row == MissionSchema.GroupRow && name.Guid != -1).Select(name => name.Guid).Distinct().ToList(),
			named.Where(name => name.Row != MissionSchema.GroupRow && name.Guid != -1).Select(name => new ObjectKey(name.Row, name.Guid))
				.Distinct().ToList(),
			named.Count(name => name.Guid == -1));
	}
}

/// <summary>
/// ES1's campaign variables. None has a name yet, so each reads as its number. Outside the campaign the load sets every one to 0
/// but variable 1, which it sets to 99 (docs/es1/formats/msn-mission-file.md#the-flags).
/// </summary>
internal sealed class Es1CampaignVariableLabels() : CampaignVariableLabels(Es1MissionSchema.Instance) {
	private const int Set99 = 1;

	// The operations that add 1 to a variable and that set it to 0 (docs/es1/simulation/mission-groups.md#going-out-of-the-fight).
	private const short Increment = 2, Clear = 1;

	/// <summary>The one instance, since the names depend on no mission.</summary>
	public static Es1CampaignVariableLabels Instance { get; } = new();

	/// <inheritdoc/>
	public override IReadOnlyList<short> Set => [];

	/// <inheritdoc/>
	public override IReadOnlyList<short> ReadAfter => [];

	/// <inheritdoc/>
	public override bool ZeroOutsideCampaign(int flag) => flag != Set99;

	/// <inheritdoc/>
	public override string OutsideCampaign => "outside the campaign every campaign variable is 0, except variable 1, which is 99";

	/// <inheritdoc/>
	public override string? Label(int flag) => null;

	/// <inheritdoc/>
	public override string? Effect(int flag) => null;

	/// <inheritdoc/>
	public override string? WriteLabel(int flag) => null;

	/// <inheritdoc/>
	public override IReadOnlyList<CampaignVariableUse> Uses(MissionDocument source) {
		var mission = ((Es1MissionDocument)source).Mission;
		IEnumerable<(short Variable, VariableUse Use)> touches = (mission.Conditions ?? []).Where(condition => condition.Type == ConditionEditing.FlagTest)
			.Select(condition => (Variable: condition.FlagIndexOrRangeLower, Use: VariableUse.Tested))
			.Concat((mission.Actions ?? []).Select(action => (action.Word1A, action.Word1C switch {
				Increment => VariableUse.TriggerAdds,
				Clear => VariableUse.TriggerClears,
				_ => VariableUse.TriggerNames,
			})))
			.Concat((mission.Mechs ?? []).Select(record => (record.Word4A, VariableUse.OutOfFight)))
			.Concat((mission.Flyers ?? []).Select(record => (record.Word36, VariableUse.OutOfFight)))
			.Concat((mission.Bases ?? []).Select(record => (record.Word0E, VariableUse.OutOfFight)))
			.Concat((mission.Groups ?? []).Select(record => (record.Word54, VariableUse.OutOfFight)));
		return touches.Where(touch => touch.Variable >= 0 && touch.Variable < Schema.CampaignVariables)
			.GroupBy(touch => touch.Variable).OrderBy(uses => uses.Key)
			.Select(uses => new CampaignVariableUse(uses.Key, uses.GroupBy(touch => touch.Use).ToDictionary(use => use.Key, use => use.Count())))
			.ToList();
	}
}
