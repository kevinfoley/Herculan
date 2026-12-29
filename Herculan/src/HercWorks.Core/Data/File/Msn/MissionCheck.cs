using HercWorks.Core.Data.File.Msn.Script;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>What kind of problem a <see cref="MissionCheckFinding"/> is, so a tool can phrase it in its own terms.</summary>
public enum MissionCheckKind {
	/// <summary>
	/// A ref to a GUID no record of the row it names carries, which the load resolves to none (<c>Msn_ResolveRow6Ref</c>
	/// (<c>00415b44</c>) and its siblings); a condition ref of that kind drops the record that carries it. The value is the GUID.
	/// </summary>
	MissingRecord,

	/// <inheritdoc cref="ScriptLintKind.NoTarget"/>
	NoTarget,

	/// <inheritdoc cref="ScriptLintKind.MessageNeverPosted"/>
	MessageNeverPosted,

	/// <summary>
	/// An action area ref behind its first slot that names no area, unset or a GUID no record carries, which DBSIM never tests
	/// (<see cref="ScriptLintKind.AreaAfterGap"/>); the value is that slot.
	/// </summary>
	AreaAfterGap,

	/// <summary>A roster past DBSIM's slot cap, counted as <see cref="RosterLimits.Slots"/> counts it; the value is the slots it needs.</summary>
	RosterFull,

	/// <summary>
	/// A group with neither a heading nor a first order, either unset or naming a GUID no record carries
	/// (<see cref="ScriptLintKind.NoHeadingNoOrder"/>).
	/// </summary>
	NoHeadingNoOrder,

	/// <inheritdoc cref="ScriptLintKind.UnknownRoster"/>
	UnknownRoster,

	/// <summary>
	/// A HERC group with a member the mission has and no first order, unset or naming a GUID no record carries
	/// (<see cref="ScriptLintKind.HercGroupNoOrder"/>).
	/// </summary>
	HercGroupNoOrder,

	/// <inheritdoc cref="ScriptLintKind.UnknownCondition"/>
	UnknownCondition,

	/// <inheritdoc cref="ScriptLintKind.UnknownSubject"/>
	UnknownSubject,

	/// <summary>
	/// More <c>.ENG</c> line ids, every version's counted, than the <c>mission.str</c> lines DBSIM reads
	/// (<see cref="ScriptLintKind.TextTooLong"/>); the value is the ids.
	/// </summary>
	TextTooLong,

	/// <summary>
	/// A group outside the squad with a search/destroy order whose subject is on the group's own side, the squad counted
	/// human: the AI never targets its own side (docs/retail/simulation/ai-targeting.md#is-it-a-target-at-all--ai_istargetable-00411e80),
	/// and search/destroy installs only a target its order names
	/// (docs/retail/simulation/ai-navigation.md#searchdestroy-12--mech_behavioursearchdestroythink-0041d60c), so the group
	/// never fights it and takes no other target, a HERC group until one shoots at it
	/// (docs/retail/simulation/ai-targeting.md#taking-fire--mech_aiontakingfire-0041f7b8-mech-vtable-0x50), a flyer group never
	/// (docs/retail/simulation/ai-flyers.md#the-thinks). The value is the order slot.
	/// </summary>
	OrderTargetsOwnSide,

	/// <summary>
	/// A group outside the squad whose every member the layout has is present only under one condition the group's own
	/// presence does not imply, so where it fails the group stands with no member, which DBSIM does not guard: a win or lose
	/// condition or an order asking about the group divides by its member count, and a trigger on a class of groups can fire
	/// on it (docs/retail/formats/script-dat.md#placement--the-actual-rule). The value is that condition's GUID.
	/// </summary>
	EmptyInSomeStates,

	/// <summary>
	/// An objective asking that a structure, or a Cybrid group holding a structure, be destroyed or immobilised (condition 1),
	/// where that structure's type is invulnerable (docs/retail/formats/bases-dat.md): the structure is never destroyed, and a
	/// Cybrid group is written off only once every member is (docs/retail/simulation/mission-objectives.md#what-each-condition-asks),
	/// so it never comes true. Checked only when the caller says which types are invulnerable. The value is the subject kind,
	/// 0 a group or 3 a structure.
	/// </summary>
	NeverWrittenOff,

	/// <summary>
	/// A group waiting on a drop-pod trigger (verb 2 or 3) with more than one member the layout has: the pod puts down only the
	/// group's leader and then lets the whole group in, so every other member goes live where the mission placed it, a
	/// position nothing else uses for a group arriving by pod (docs/retail/simulation/mission-deployment.md#the-drop-pod--meteor).
	/// The value is the member count.
	/// </summary>
	PodCarriesLeaderOnly,

	/// <summary>
	/// More positions, headings or trigger areas, counted as <see cref="SkipArrayLimits.Count"/> counts them, or more waypoints
	/// in one version of a route, than DBSIM's spawn pass holds (<see cref="ScriptLintKind.SkipArrayFull"/>). A row-6, 7 or 9
	/// finding is about the row as a whole; the value is the count.
	/// </summary>
	SkipArrayFull,

	/// <summary>
	/// More heads-down map markers, counted as <see cref="MapMarkerLimits.Count"/> counts them, than DBSIM builds
	/// (<see cref="ScriptLintKind.MapMarkersFull"/>). About the mission as a whole; the value is the count.
	/// </summary>
	MapMarkersFull,

	/// <summary>
	/// More objects, counted as <see cref="ObjectLimits.Count"/> counts them, than DBSIM's per-object tables hold
	/// (<see cref="ScriptLintKind.ObjectsFull"/>). About the mission as a whole; the value is the count.
	/// </summary>
	ObjectsFull,

	/// <summary>
	/// A squad target handling (<see cref="ScriptDat.SquadTargetHandling"/>) of 3 or 7, a data link, in a mission where no
	/// order of the player's squad names a target the mission has (<see cref="MissionCheck.SquadHasOrderTarget"/>): the link
	/// is held only with the target of the squad's current order
	/// (docs/retail/simulation/mission-objectives.md#the-data-link), so the player never completes one and an objective
	/// waiting on it never comes true. About the squad's group; the value is the handling.
	/// </summary>
	DataLinkNoTarget,

	/// <summary>
	/// A convoy (<see cref="VehicleGroups.IsConvoy(Es2MissionLayout, short, Func{int, bool})"/>) with an armed ground vehicle in
	/// it, which crashes DBSIM: each vehicle of a group whose first member is one runs the armed tick, whose turret seek reads
	/// animation threads no vehicle has (docs/retail/simulation/ground-vehicles.md#how-a-vehicle-fires). Checked only when the
	/// caller says which types are ground vehicles and which are armed. The value is the first such vehicle's GUID.
	/// </summary>
	ArmedVehicleInConvoy,

	/// <summary>
	/// An ES1 squad with no target where the mission's type or the squad's own order asks about it, which the simulator reads
	/// with no test (docs/es1/simulation/mission-status.md#what-the-retail-missions-give-the-tests). The value is the type.
	/// </summary>
	SquadNoTarget,

	/// <summary>
	/// An ES1 group whose target is a group that only comes later in the file, where the load does not find it
	/// (docs/es1/formats/msn-mission-file.md#filtering-random-tables-and-repeats). The value is the target's GUID.
	/// </summary>
	TargetLater,

	/// <summary>
	/// A repeat of a GUID in an ES1 row that the load writes over another record, since a record without a GUID comes before the
	/// first of that GUID (docs/es1/formats/msn-mission-file.md#filtering-random-tables-and-repeats).
	/// </summary>
	RepeatMisplaced,

	/// <summary>The theater of an ES1 mission that only the Expansion Pack has (<see cref="Es1.Es1ExpansionContent"/>). The value is the theater.</summary>
	ExpansionTheater,

	/// <summary>The zone of an ES1 mission that only the Expansion Pack has. The value is the zone.</summary>
	ExpansionZone,

	/// <summary>An ES1 unit of a type that only the Expansion Pack has. The value is the type.</summary>
	ExpansionType,

	/// <summary>An ES1 HERC with a weapon that only the Expansion Pack has. The value is the weapon.</summary>
	ExpansionWeapon,

	/// <summary>An ES1 trigger that brings a waiting group in by an arrival that only the Expansion Pack has. The value is the verb.</summary>
	ExpansionArrival,
}

/// <summary>One problem <see cref="MissionCheck"/> found, and the <c>.MSN</c> record it is about.</summary>
/// <param name="Kind">What kind of problem it is.</param>
/// <param name="Row">
/// The record's <c>.MSN</c> row, 1 to 17; <see cref="TextRow"/> for an <c>.ENG</c> line; <see cref="MissionRow"/> for the
/// mission as a whole. A <see cref="MissionCheckKind.RosterFull"/> is its roster's row, 12 to 14.
/// </param>
/// <param name="Key">
/// The record's GUID (rows 1 and 6 to 16), its row-17 index or the line's <c>.ENG</c> id; <c>-1</c> for row 2, a roster as a
/// whole and the mission.
/// </param>
/// <param name="Message">What is wrong, naming the record and the field, in <c>.MSN</c> terms.</param>
/// <param name="Value">The number the kind names (the GUID, the slot, the slots, the code or the line ids), or 0.</param>
/// <param name="RefersTo">For a <see cref="MissionCheckKind.MissingRecord"/>, the row the ref names; null for a subject of a kind with no row.</param>
/// <param name="InSomeVersions">
/// Whether only some versions of the mission have it: a record of the GUID under another condition than its base's, or an
/// option of a random table other than the one the layout shows.
/// </param>
public sealed record MissionCheckFinding(MissionCheckKind Kind, int Row, int Key, string Message, int Value = 0,
		int? RefersTo = null, bool InSomeVersions = false) {
	/// <summary>The <see cref="Row"/> of a finding about an <c>.ENG</c> line.</summary>
	public const int TextRow = 0;

	/// <summary>The <see cref="Row"/> of a finding about the mission as a whole.</summary>
	public const int MissionRow = -1;
}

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
/// </summary>
public static class MissionCheck {
	private const int ConditionRow = 1;
	private const int PointRow = 6;
	private const int HeadingRow = 7;
	private const int RouteRow = 8;
	private const int AreaRow = 9;
	private const int ActionRow = 10;
	private const int TimerRow = 11;
	private const int MechRow = 12;
	private const int FlyerRow = 13;
	private const int BaseRow = 14;
	private const int OrderRow = 15;
	private const int GroupRow = 16;
	private const int ObjectiveRow = 17;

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
	private const short SearchDestroy = 0;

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

		private void Action(short guid, MissionAction82 action, bool some) {
			ActionAreas(guid, action.AreaRefs, some);

			if (Es2ActionEditing.TargetBlock(action.Type) is { } block) {
				if (action.TargetRef == -1) {
					Add(MissionCheckKind.NoTarget, ActionRow, guid, $"type {action.Type} names no target.", action.Type, some: some);
				} else {
					Ref(ActionRow, guid, "TargetRef", block + 5, action.TargetRef, some);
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

			int? members = group.MemberKind switch { 0 => MechRow, 1 => FlyerRow, 2 => BaseRow, _ => null };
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
			if (ids > MissionTextEditing.LineCap) {
				Add(MissionCheckKind.TextTooLong, MissionCheckFinding.MissionRow, -1,
					$"the .ENG has {ids} line ids; DBSIM reads only the first {MissionTextEditing.LineCap} lines.", ids);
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
			int count = ObjectLimits.Count(layout);
			if (count > ObjectLimits.Cap) {
				Add(MissionCheckKind.ObjectsFull, MissionCheckFinding.MissionRow, -1,
					$"it puts {count} objects in the simulation; DBSIM's per-object tables hold {ObjectLimits.Cap}.", count);
			}
		}
	}
}
