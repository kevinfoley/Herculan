using HercWorks.Core.Data.File.Msn.Script;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// Checks a mission's <c>.MSN</c> and <c>.ENG</c>, every version at once, through its <see cref="Es2MissionLayout"/>: refs to
/// records the mission does not have, records DBSIM never reads, shapes it faults on, rosters past its slots and text past
/// what it reads. Each finding names the <c>.MSN</c> record it is about.
/// Advisory, as <see cref="ScriptDatLint"/> is; the DBSIM reasons for each kind are its (<see cref="ScriptLintKind"/>).
///
/// <para>Each thing of rows 6 to 16 is checked as its base (<see cref="LayoutEntry.Fields"/>), then as each record of its
/// GUID under another condition sets it over the base (<see cref="LayoutVariation"/>; the record whole for a row that
/// replaces), then with each option of a random table its records pick other than the one the layout shows copied in
/// (<see cref="LayoutPick"/>); a problem only those versions have is marked <see cref="MissionCheckFinding.InSomeVersions"/>.
/// A ref counts as missing when no record of the row it names carries the GUID at all; one whose records are present only
/// under other conditions is not checked.</para>
///
/// <para>Of rows 3, 4 and 5, each record's condition and the text ids rows 4 and 5 reference are checked, not the movie they
/// reference; an action's text ids are not checked either, since DBSIM drops them (<see cref="MissionAction82.TextRefs"/>).</para>
/// </summary>
public static class Es2MissionCheck {
	private const int ConditionRow = MissionSchema.ConditionRow;
	private const int PointRow = MissionSchema.PointRow;
	private const int HeadingRow = MissionSchema.HeadingRow;
	private const int RouteRow = MissionSchema.RouteRow;
	private const int AreaRow = MissionSchema.AreaRow;
	private const int ActionRow = MissionSchema.ActionRow;
	private const int TimerRow = Es2MissionSchema.TimerRow;
	private const int MechRow = MissionSchema.MechRow;
	private const int FlyerRow = MissionSchema.FlyerRow;
	private const int BaseRow = MissionSchema.StructureRow;
	private const int OrderRow = Es2MissionSchema.OrderRow;
	private const int GroupRow = MissionSchema.GroupRow;
	private const int ObjectiveRow = Es2MissionSchema.ObjectiveRow;

	/// <summary>
	/// Runs every check over a layout, the layout of a file, whose records the options of its
	/// random tables are read from.
	/// </summary>
	/// <param name="layout">The mission layout.</param>
	/// <param name="file">The mission file.</param>
	/// <param name="isInvulnerable">Answers which <c>BASES.DAT</c> types are invulnerable, for <see cref="MissionCheckKind.NeverWrittenOff"/>, which is not checked without it.</param>
	/// <param name="isGroundVehicle">Answers which <c>BASES.DAT</c> types are ground vehicles, for <see cref="MissionCheckKind.ArmedVehicleInConvoy"/>, which is not checked without it.</param>
	/// <param name="isArmed">Answers which <c>BASES.DAT</c> types are armed, for the same check, which is not made without it.</param>
	public static List<MissionCheckFinding> Run(Es2MissionLayout layout, MissionFile file, Func<int, bool>? isInvulnerable = null,
			Func<int, bool>? isGroundVehicle = null, Func<int, bool>? isArmed = null) {
		var check = new Checker(layout, file, isInvulnerable);
		for (int row = PointRow; row <= GroupRow; row++) {
			check.Row(row);
		}

		check.Groups();
		check.Objectives();
		check.Conditions();
		check.TextRows();
		check.Header();
		check.DataLinkTarget();
		check.Lines();

		// The four limits and the crash retail alone has; a mission meant for HERCULAN alone is held to none of them.
		if (!layout.HerculanOnly) {
			if (isGroundVehicle != null && isArmed != null) {
				check.ArmedVehicles(isGroundVehicle, isArmed);
			}

			check.Rosters();
			check.SkippedBlocks();
			check.MapMarkers();
			check.Objects();
		}

		return check.Findings;
	}

	/// <summary>
	/// Whether an objective of a layout can never come true for an invulnerable structure
	/// (<see cref="MissionCheckKind.NeverWrittenOff"/>): it asks that its subject be destroyed or immobilised (condition 1), and
	/// the subject is a structure of a type the invulnerability test answers true for, or a Cybrid structure group
	/// other than the squad holding one.
	/// </summary>
	/// <param name="layout">The mission layout.</param>
	/// <param name="objective">The objective.</param>
	/// <param name="isInvulnerable">Answers which <c>BASES.DAT</c> types are invulnerable.</param>
	public static bool NeverWrittenOff(Es2MissionLayout layout, MissionObjective58 objective, Func<int, bool> isInvulnerable) {
		bool Invulnerable(short structure) =>
			layout.Entry<BaseRosterEntry62>(structure)?.Fields is { } record && isInvulnerable(record.TypeIndex);

		short subject = objective.SubjectRef;
		return objective.ConditionCode == WrittenOff && objective.SubjectKind switch {
			3 => Invulnerable(subject),
			0 => subject != layout.Squad
				&& layout.Entry<MissionGroup164>(subject)?.Fields is { MemberKind: 2, Side: CybridSide } group
				&& group.MemberRefs.Any(member => member != -1 && Invulnerable(member)),
			_ => false,
		};
	}

	/// <summary>
	/// Whether an order of the player's squad, as the base of its group and of each order has it, names a target
	/// the layout has: a group, a HERC, a flyer or a structure.
	/// </summary>
	/// <param name="layout">The mission layout.</param>
	public static bool SquadHasOrderTarget(Es2MissionLayout layout) =>
		layout.Entry<MissionGroup164>(layout.Squad)?.Fields is { } squad
		&& squad.OrderRefs.Any(order => layout.Entry<MissionOrder22>(order)?.Fields is { } fields
			&& SubjectRow(fields.SubjectKind) is { } row && fields.SubjectRef != -1 && layout.Entry(row, fields.SubjectRef) != null);

	// The header word holding the squad target handling, script.dat offset 6, and its two data links
	// (docs/retail/simulation/mission-objectives.md#the-player-thinks-objective-arms).
	private const int TargetHandlingWord = 6 / 2;
	private const short DataLink = 3;
	private const short DataLinkAlt = 7;

	// Condition 1: the subject destroyed or immobilised, a group written off.
	private const short WrittenOff = 1;

	/// <summary>The subject an order's or objective's subject kind names: 0 a group, 1 a HERC, 2 a flyer, 3 a structure; null for any other.</summary>
	/// <param name="kind">The subject kind.</param>
	private static int? SubjectRow(short kind) => Es2MissionSchema.SubjectRow(kind);

	// Group_IsWrittenOff (00413920)'s side whose groups are written off only at tier 4, every member out
	// (docs/retail/simulation/mission-objectives.md#what-each-condition-asks); the side the squad fights on.
	private const short CybridSide = 1;
	private const short HumanSide = 0;

	// Search/destroy, the verb that fights only its subject (docs/retail/simulation/ai-goals.md).
	private const short SearchDestroy = 0, Ram = 1, Guard = 2, Follow = 6;

	private sealed class Checker(Es2MissionLayout layout, MissionFile file, Func<int, bool>? isInvulnerable)
			: MissionChecker(layout, file) {
		/// <inheritdoc/>
		protected override void Record(int row, short guid, MapObject fields, bool some) {
			switch (fields) {
				case WaypointGroup route:
					Route(guid, route, some);
					break;
				case TriggerArea12 area:
					Area(guid, area, some);
					break;
				case MissionAction82 action:
					Action(guid, action, some);
					break;
				case ActionTimer30 timer:
					Ref(row, guid, "PrimaryActionRef", ActionRow, timer.PrimaryActionRef, some);
					for (int i = 0; i < timer.SequenceRefs.Length; i++) {
						Ref(row, guid, $"SequenceRefs[{i}]", ActionRow, timer.SequenceRefs[i], some);
					}

					break;
				case MechRosterEntry144 herc:
					Unit(row, guid, herc.PositionRef, herc.HeadingRef, herc.EngagementActionRef, herc.DefeatActionRef, some);
					break;
				case FlyerRosterEntry102 flyer:
					Unit(row, guid, flyer.PositionRef, flyer.HeadingRef, flyer.EngagementActionRef, flyer.DefeatActionRef, some);
					break;
				case BaseRosterEntry62 structure:
					Unit(row, guid, structure.PositionRef, structure.HeadingRef, structure.EngagementActionRef,
						structure.DefeatActionRef, some);
					break;
				case MissionOrder22 order:
					Ref(row, guid, "RouteRef", RouteRow, order.RouteRef, some);
					Ref(row, guid, "ActionRef", ActionRow, order.ActionRef, some);
					if (order.SubjectKind != -1) {
						Subject(row, guid, order.SubjectKind, order.SubjectRef, some);
					}

					break;
				case MissionGroup164 group:
					Group(guid, group, some);
					break;
			}
		}

		/// <inheritdoc/>
		/// <remarks>The records of rows 3, 4, 5 and 17 are keyed by their index.</remarks>
		protected override string Label(int row, int key) => row switch {
			Es2MissionSchema.MovieRow or Es2MissionSchema.TextRow or Es2MissionSchema.DebriefRow or ObjectiveRow => $"Row {row} record {key}",
			_ => base.Label(row, key),
		};

		private void Action(short guid, MissionAction82 action, bool some) {
			ActionAreas(guid, action.AreaRefs, some);

			if (Es2ActionEditing.TargetRow(action.Type) is { } target) {
				if (action.TargetRef == -1) {
					Add(MissionCheckKind.NoTarget, ActionRow, guid, $"type {action.Type} names no target.", action.Type, some: some);
				} else {
					Ref(ActionRow, guid, "TargetRef", target, action.TargetRef, some);
				}
			}

			bool writes = Enumerable.Range(0, action.CounterPairs.Length / 2).Any(pair => action.CounterPairs[pair * 2] >= 0);
			if (action.MessageId > 0 && !writes) {
				Add(MissionCheckKind.MessageNeverPosted, ActionRow, guid, "MessageId is set and no CounterPairs counter is.", some: some);
			}

			AreaGap(guid, action.AreaRefs, some);
		}

		private void Group(short guid, MissionGroup164 group, bool some) {
			Ref(GroupRow, guid, "PositionRef", PointRow, group.PositionRef, some);
			Ref(GroupRow, guid, "HeadingRef", HeadingRow, group.HeadingRef, some);
			Ref(GroupRow, guid, "RouteRef", RouteRow, group.RouteRef, some);
			Ref(GroupRow, guid, "DeploymentActionRef", ActionRow, group.DeploymentActionRef, some);
			for (int i = 0; i < group.OrderRefs.Length; i++) {
				Ref(GroupRow, guid, $"OrderRefs[{i}]", OrderRow, group.OrderRefs[i], some);
			}

			int? members = Schema.MemberRow(group);
			if (members is { } memberRow) {
				for (int i = 0; i < group.MemberRefs.Length; i++) {
					Ref(GroupRow, guid, $"MemberRefs[{i}]", memberRow, group.MemberRefs[i], some);
				}
			}

			bool firstOrder = group.OrderRefs.Length > 0 && Has(OrderRow, group.OrderRefs[0]);
			if (!Has(HeadingRow, group.HeadingRef) && !firstOrder) {
				Add(MissionCheckKind.NoHeadingNoOrder, GroupRow, guid, "neither HeadingRef nor OrderRefs[0] names a record.", some: some);
			}

			// Group 0's member list and roster stand for the squad, which DBSIM builds from player.mec instead (ScriptDatLint's
			// group-0 rule); the shell's squad build reads its member refs, so they are checked above.
			if (guid == Squad) {
				return;
			}

			if (members == null) {
				Add(MissionCheckKind.UnknownRoster, GroupRow, guid, $"MemberKind {group.MemberKind} is none of 0, 1 and 2.",
					group.MemberKind, some: some);
			} else if (group.MemberKind == 0 && !firstOrder && group.MemberRefs.Any(member => Has(MechRow, member))) {
				Add(MissionCheckKind.HercGroupNoOrder, GroupRow, guid, "it places HERCs, and OrderRefs[0] names no record.", some: some);
			} else if (group.MemberKind == 1 && group.MemberRefs.Any(member => Has(FlyerRow, member))) {
				FlyerOrders(guid, group, firstOrder, some);
			}
		}

		// Each order of a flyer group that a flyer has no state for, or the lack of a first one.
		private void FlyerOrders(short guid, MissionGroup164 group, bool firstOrder, bool some) {
			if (!firstOrder) {
				Add(MissionCheckKind.FlyerOrder, GroupRow, guid, "it places flyers, and OrderRefs[0] names no record.", -1, some: some);
			}

			foreach (short order in group.OrderRefs) {
				if (layout.Entry(OrderRow, order)?.Fields is MissionOrder22 { Verb: Ram or Guard or Follow } fields) {
					Add(MissionCheckKind.FlyerOrder, GroupRow, guid, $"it places flyers, and order {order}'s Verb {fields.Verb} is none of theirs.",
						fields.Verb, some: some);
				}
			}
		}

		// ---- Groups, as their bases have them ----------------------------------------------------------

		public void Groups() {
			foreach (var entry in layout.Entries(GroupRow)) {
				if (entry.Guid != Squad && entry.Fields is MissionGroup164 group) {
					OwnSideOrders(entry.Guid, group);
					Emptied(entry.Guid);
					PodGroup(entry.Guid, group);
				}
			}
		}

		// Each convoy outside the squad with an armed ground vehicle among its members.
		public void ArmedVehicles(Func<int, bool> isGroundVehicle, Func<int, bool> isArmed) {
			foreach (var entry in layout.Entries(GroupRow)) {
				if (entry.Guid == Squad || entry.Fields is not MissionGroup164 group
						|| !VehicleGroups.IsConvoy(layout, entry.Guid, isGroundVehicle)) {
					continue;
				}

				int slot = Array.FindIndex(group.MemberRefs, member => layout.Entry<BaseRosterEntry62>(member)?.Fields is { } vehicle
					&& isGroundVehicle(vehicle.TypeIndex) && isArmed(vehicle.TypeIndex));
				if (slot >= 0) {
					Add(MissionCheckKind.ArmedVehicleInConvoy, GroupRow, entry.Guid,
						$"MemberRefs[{slot}] {group.MemberRefs[slot]} is an armed ground vehicle in a group led by a ground vehicle.",
						group.MemberRefs[slot]);
				}
			}
		}

		// Each search/destroy order of <group> whose subject is on its side.
		private void OwnSideOrders(short guid, MissionGroup164 group) {
			for (int slot = 0; slot < group.OrderRefs.Length; slot++) {
				if (layout.Entry(OrderRow, group.OrderRefs[slot])?.Fields is MissionOrder22 { Verb: SearchDestroy } order
						&& SideOf(order.SubjectKind, order.SubjectRef) == Normal(group.Side)) {
					Add(MissionCheckKind.OrderTargetsOwnSide, GroupRow, guid,
						$"OrderRefs[{slot}] is search/destroy on SubjectRef {order.SubjectRef}, of its own Side {group.Side}.", slot);
				}
			}
		}

		// The side of an order's subject of <kind>: a group's, or the group's placing a HERC, flyer or structure, the squad
		// human; null for none.
		private short? SideOf(short kind, short subject) {
			short group = kind == 0 ? subject
				: SubjectRow(kind) is { } row && layout.Entry(row, subject) is { } entry ? entry.Presence.Group
				: (short)-1;
			return group == -1 ? null
				: group == Squad ? HumanSide
				: layout.Entry<MissionGroup164>(group)?.Fields is { } fields ? Normal(fields.Side)
				: null;
		}

		// A side field as a group's team is shown: Cybrid for 1, human for any other.
		private static short Normal(short side) => side == CybridSide ? CybridSide : HumanSide;

		private void Subject(int row, int key, short kind, short subject, bool some) {
			if (SubjectRow(kind) is { } subjects) {
				Ref(row, key, "SubjectRef", subjects, subject, some);
			} else if (subject != -1) {
				Add(MissionCheckKind.MissingRecord, row, key, $"SubjectRef {subject} is of SubjectKind {kind}, which names no row.",
					subject, null, some);
			}
		}

		// ---- Row 17, row 2 and the .ENG ------------------------------------------------------

		public void Objectives() {
			foreach (var objective in layout.Objectives) {
				var fields = objective.Fields;
				int index = objective.Index;
				Condition(ObjectiveRow, index, fields.ConditionRef, "ConditionRef", false);
				Ref(ObjectiveRow, index, "RouteRef", RouteRow, fields.RouteRef, false);
				Text(ObjectiveRow, index, "TextRef", fields.TextRef);
				if (fields.ConditionCode is < 0 or > 10 or 5) {
					Add(MissionCheckKind.UnknownCondition, ObjectiveRow, index, $"ConditionCode {fields.ConditionCode} has no case.",
						fields.ConditionCode);
				}

				if (fields.SubjectKind is < 0 or > 3) {
					Add(MissionCheckKind.UnknownSubject, ObjectiveRow, index, $"SubjectKind {fields.SubjectKind} has no case.",
						fields.SubjectKind);
				} else {
					Subject(ObjectiveRow, index, fields.SubjectKind, fields.SubjectRef, false);
				}

				if (isInvulnerable != null && NeverWrittenOff(layout, fields, isInvulnerable)) {
					Add(MissionCheckKind.NeverWrittenOff, ObjectiveRow, index,
						$"ConditionCode 1 asks of SubjectRef {fields.SubjectRef}, which is or holds an invulnerable structure.",
						fields.SubjectKind);
				}
			}
		}

		// A data-link squad target handling, in row 2's base or a variation, with no squad order naming a target.
		public void DataLinkTarget() {
			if (layout.Header is not { } header || SquadHasOrderTarget(layout)) {
				return;
			}

			short handling = header.Words[TargetHandlingWord];
			if (handling is DataLink or DataLinkAlt) {
				Add(MissionCheckKind.DataLinkNoTarget, GroupRow, Squad,
					$"the header's SquadTargetHandling is {handling}, a data link, and no OrderRefs order names a SubjectRef.", handling);
			}

			var patches = file.SettingsPatches ?? [];
			foreach (var variation in header.Variations.Where(variation => variation.Words.Contains(TargetHandlingWord))) {
				short value = patches[variation.Record.Index].Data[MissionSettingsPatch.HeaderWordsStart + TargetHandlingWord];
				if (value is DataLink or DataLinkAlt) {
					Add(MissionCheckKind.DataLinkNoTarget, GroupRow, Squad,
						$"row-2 record {variation.Record.Index} sets SquadTargetHandling {value}, a data link, and no OrderRefs order "
						+ "names a SubjectRef.", value, some: true);
				}
			}
		}

		// The condition of each record of rows 3, 4 and 5, and the text ids rows 4 and 5 reference.
		public void TextRows() {
			foreach (int row in new[] { Es2MissionSchema.MovieRow, Es2MissionSchema.TextRow, Es2MissionSchema.DebriefRow }) {
				foreach (var (index, condition) in Schema.ConditionRefs(Schema.Row(row), file).Select((condition, index) => (index, condition))) {
					Condition(row, index, condition, "ConditionRef", false);
				}
			}

			var texts = file.Texts ?? [];
			for (int record = 0; record < texts.Length; record++) {
				foreach (var list in Enum.GetValues<MissionTextList>()) {
					var ids = Es2TextEditing.LinesOf(texts[record], list);
					for (int slot = 0; slot < ids.Length; slot++) {
						Text(Es2MissionSchema.TextRow, record, $"{list} line {slot}", ids[slot]);
					}
				}
			}

			var debrief = file.DebriefBytes ?? [];
			for (int record = 0; record < debrief.Length / DebriefText.RecordLength; record++) {
				for (int slot = 0; slot < DebriefText.Slots; slot++) {
					Text(Es2MissionSchema.DebriefRow, record, $"line {slot}", BitConverter.ToInt16(debrief, DebriefText.SlotOffset(record, slot)));
				}
			}
		}

		// Adds a finding for a text id no .ENG record carries; without the .ENG, none is checked.
		private void Text(int row, int key, string field, short id) {
			if (layout.HasText && id != -1 && layout.Line(id) == null) {
				Add(MissionCheckKind.MissingRecord, row, key, $"{field} references .ENG id {id}, which no record carries.",
					id, MissionCheckFinding.TextRow);
			}
		}

		public void Lines() {
			foreach (var line in layout.Lines) {
				foreach (short condition in line.Presence.Conditions) {
					Condition(MissionCheckFinding.TextRow, line.Id, condition, $"record {line.Records[0]}'s ConditionRef", false);
				}

				foreach (var variation in line.Variations) {
					Condition(MissionCheckFinding.TextRow, line.Id, variation.Condition, $"record {variation.Record}'s ConditionRef", true);
				}
			}

			int ids = layout.Lines.Count;
			if (ids > Es2TextEditing.LineCap) {
				Add(MissionCheckKind.TextTooLong, MissionCheckFinding.MissionRow, -1,
					$"the .ENG has {ids} line ids; DBSIM reads only the first {Es2TextEditing.LineCap} lines.", ids);
			}
		}

		public void Rosters() {
			foreach (int row in new[] { MechRow, FlyerRow, BaseRow }) {
				int slots = RosterLimits.Slots(layout, row);
				int cap = RosterLimits.Cap(row);
				if (slots > cap) {
					string squad = row == MechRow ? ", one per squad position included" : "";
					Add(MissionCheckKind.RosterFull, row, -1, $"its GUIDs need {slots} slots{squad}; DBSIM holds {cap}.", slots);
				}
			}
		}

		public void SkippedBlocks() {
			foreach (int row in new[] { PointRow, HeadingRow, AreaRow }) {
				Skipped(row, SkipArrayLimits.Cap(row));
			}
		}

		public void MapMarkers() {
			int count = MapMarkerLimits.Count(layout);
			if (count > MapMarkerLimits.Cap) {
				Add(MissionCheckKind.MapMarkersFull, MissionCheckFinding.MissionRow, -1,
					$"it needs {count} heads-down map markers; DBSIM builds {MapMarkerLimits.Cap}.", count);
			}
		}

		public void Objects() {
			int count = Es2ObjectLimits.Count(layout);
			if (count > Es2ObjectLimits.Cap) {
				Add(MissionCheckKind.ObjectsFull, MissionCheckFinding.MissionRow, -1,
					$"it puts {count} objects in the simulation; DBSIM's per-object tables hold {Es2ObjectLimits.Cap}.", count);
			}
		}
	}
}
