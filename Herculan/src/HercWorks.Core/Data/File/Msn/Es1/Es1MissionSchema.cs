using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// ES1's <c>.MSN</c>: its eleven rows under ES2's numbers, and how the shell's mission load combines the records of one GUID and
/// copies a picked template (docs/es1/formats/msn-mission-file.md#filtering-random-tables-and-repeats), as tables of words (the
/// model classes' <c>…Word</c> constants). They restate what <see cref="Es1MissionLoad"/> does, which does not read them.
///
/// <para>Two cases are left out. The load puts a repeat of a point, heading, route, trigger area, action or group on an earlier
/// record than its GUID's when a record without a GUID comes before it, where this lays it out on its own GUID's. And the load
/// resolves a group record's member and target refs by that record's own kinds, before it merges the record, where this merges
/// the refs as GUIDs, which the merged kinds then resolve: the two differ when a repeat sets a kind without its refs, or refs
/// without their kind.</para>
/// </summary>
public sealed class Es1MissionSchema : MissionSchema {
	private static readonly OverlaySpan[] Actions = [new(Es1Action.TypeWord, 12, -1)];

	private static readonly OverlaySpan[] Mechs = [
		new(Es1Mech.Words08Word, 20, 0),
		new(Es1Mech.TypeWord, 15, -1),
		new(Es1Mech.AmmunitionWord, 10, 5),
		new(Es1Mech.Word62Word, 1, 2),
		new(Es1Mech.EngagedActionRefWord, 2, -1),
		new(Es1Mech.StartingConditionWord, 1, 100),
	];

	private static readonly OverlaySpan[] Flyers = [
		new(Es1Flyer.Words08Word, 20, 0),
		new(Es1Flyer.PointRefWord, 7, -1),
		new(Es1Flyer.Word3EWord, 1, 100),
	];

	private static readonly OverlaySpan[] Bases = [
		new(Es1Base.TypeWord, 7, -1),
		new(Es1Base.StartingConditionWord, 1, 100),
	];

	private static readonly OverlaySpan[] Groups = [
		new(Es1Group.Words06Word, 20, 0),
		new(Es1Group.MemberKindWord, 21, -1),
	];

	private Es1MissionSchema() : base([
		MissionRow.Plain<Es1MissionFile, MissionCondition14>(ConditionRow, file => file.Conditions, (file, records) => file.Conditions = records),
		MissionRow.Plain<Es1MissionFile, Es1HeaderPatch>(HeaderRow, file => file.HeaderPatches, (file, records) => file.HeaderPatches = records),
		.. MissionRow.Places(),
		MissionRow.Overlaid<Es1MissionFile, Es1Action>(ActionRow, file => file.Actions, (file, records) => file.Actions = records, Actions),
		MissionRow.Overlaid<Es1MissionFile, Es1Mech>(MechRow, file => file.Mechs, (file, records) => file.Mechs = records, Mechs,
			[new(Es1Mech.Words08Word, 49)]),
		MissionRow.Overlaid<Es1MissionFile, Es1Flyer>(FlyerRow, file => file.Flyers, (file, records) => file.Flyers = records, Flyers,
			[new(Es1Flyer.Words08Word, 28)]),
		MissionRow.Overlaid<Es1MissionFile, Es1Base>(StructureRow, file => file.Bases, (file, records) => file.Bases = records, Bases,
			[new(Es1Base.TypeWord, 8)]),
		MissionRow.Overlaid<Es1MissionFile, Es1Group>(GroupRow, file => file.Groups, (file, records) => file.Groups = records, Groups),
	]) {
	}

	// After the spans, which it reads.
	public static Es1MissionSchema Instance { get; } = new();

	/// <inheritdoc/>
	internal override short[] Words(MapObject record) => Es1MissionFileTransformer.Words(record);

	/// <inheritdoc/>
	internal override MapObject Record(int row, short[] words) => new Es1MissionFileTransformer().Record(row, words);

	/// <inheritdoc/>
	protected override IEnumerable<MsnReference> Named(object record) => record switch {
		Es1Action action => action.AreaRefs.Select((area, slot) => new MsnReference(AreaRow, area, slot)),
		Es1Mech mech => Unit(mech.PointRef, mech.HeadingRef, mech.EngagedActionRef, mech.DefeatedActionRef),
		Es1Flyer flyer => Unit(flyer.PointRef, flyer.HeadingRef, flyer.EngagedActionRef, flyer.DefeatedActionRef),
		Es1Base structure => Unit(structure.PointRef, structure.HeadingRef, structure.EngagedActionRef, structure.DefeatedActionRef),
		Es1Group group => [
			new(PointRow, group.PointRef), new(HeadingRow, group.HeadingRef), new(RouteRow, group.WaypointGroupRef),
			new(ActionRow, group.ActionRef),
			.. SubjectRow(group.TargetKind) is { } target ? [new(target, group.TargetRef)] : (MsnReference[])[],
			.. MemberRow(group) is { } row ? group.MemberRefs.Select((member, slot) => new MsnReference(row, member, slot, Member: true)) : [],
		],
		_ => base.Named(record),
	};

	private static MsnReference[] Unit(short point, short heading, short engaged, short defeated) => [
		new(PointRow, point), new(HeadingRow, heading), new(ActionRow, engaged), new(ActionRow, defeated, 1),
	];

	/// <inheritdoc/>
	public override string RouteNamers => "a group";

	/// <inheritdoc/>
	/// <remarks>docs/es1/formats/msn-mission-file.md#conditions.</remarks>
	public override IReadOnlyList<ConditionOperator> Operators { get; } = [
		new(Es1MissionLoad.OpEqual, "="), new(Es1MissionLoad.OpNotEqual, "!="), new(Es1MissionLoad.OpLess, "<"),
		new(Es1MissionLoad.OpGreater, ">"),
	];

	/// <inheritdoc/>
	public override IReadOnlyList<RecordAspect> Aspects(int row, IEnumerable<int> words) =>
		words.Select(word => Aspect(row, word)).Distinct().Order().ToList();

	/// <summary>
	/// What a word of a record of a row is; <see cref="RecordAspect.Other"/> for one with no meaning established
	/// and for any row but the rosters and the groups.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="word">The word's index.</param>
	private static RecordAspect Aspect(int row, int word) => row switch {
		MechRow => word switch {
			Es1Mech.Words08Word => RecordAspect.Radar,
			Es1Mech.Words08Word + 1 => RecordAspect.Speed,
			Es1Mech.TypeWord => RecordAspect.Type,
			>= Es1Mech.WeaponsWord and < Es1Mech.WeaponsWord + 10 => RecordAspect.Weapons,
			>= Es1Mech.AmmunitionWord and < Es1Mech.AmmunitionWord + 10 => RecordAspect.Guidance,
			Es1Mech.PointRefWord => RecordAspect.Position,
			Es1Mech.HeadingRefWord => RecordAspect.Heading,
			Es1Mech.OutOfActionFlagWord or Es1Mech.OutOfActionOperationWord => RecordAspect.OutOfFightWrites,
			Es1Mech.EngagedActionRefWord or Es1Mech.DefeatedActionRefWord => RecordAspect.FiredTriggers,
			Es1Mech.StartingConditionWord => RecordAspect.StartingCondition,
			_ => RecordAspect.Other,
		},
		FlyerRow => word switch {
			Es1Flyer.TypeWord => RecordAspect.Type,
			Es1Flyer.PointRefWord => RecordAspect.Position,
			Es1Flyer.HeadingRefWord => RecordAspect.Heading,
			Es1Flyer.OutOfActionFlagWord or Es1Flyer.OutOfActionOperationWord => RecordAspect.OutOfFightWrites,
			Es1Flyer.EngagedActionRefWord or Es1Flyer.DefeatedActionRefWord => RecordAspect.FiredTriggers,
			_ => RecordAspect.Other,
		},
		StructureRow => word switch {
			Es1Base.TypeWord => RecordAspect.Type,
			Es1Base.PointRefWord => RecordAspect.Position,
			Es1Base.HeadingRefWord => RecordAspect.Heading,
			Es1Base.OutOfActionFlagWord or Es1Base.OutOfActionOperationWord => RecordAspect.OutOfFightWrites,
			Es1Base.EngagedActionRefWord or Es1Base.DefeatedActionRefWord => RecordAspect.FiredTriggers,
			Es1Base.StartingConditionWord => RecordAspect.StartingCondition,
			_ => RecordAspect.Other,
		},
		GroupRow => word switch {
			Es1Group.MemberKindWord or (>= Es1Group.MemberRefsWord and < Es1Group.MemberRefsWord + 8) => RecordAspect.Members,
			Es1Group.FormationWord => RecordAspect.Formation,
			Es1Group.OrderWord => RecordAspect.OrderKind,
			Es1Group.PointRefWord => RecordAspect.Position,
			Es1Group.HeadingRefWord => RecordAspect.Heading,
			Es1Group.RouteRefWord => RecordAspect.Route,
			Es1Group.SideWord => RecordAspect.Team,
			Es1Group.TargetKindWord or Es1Group.TargetRefWord => RecordAspect.Target,
			Es1Group.ActionRefWord => RecordAspect.WaitsOn,
			Es1Group.OutOfActionFlagWord or Es1Group.OutOfActionOperationWord => RecordAspect.OutOfFightWrites,
			_ => RecordAspect.Other,
		},
		_ => RecordAspect.Other,
	};

	/// <inheritdoc/>
	public override int CampaignVariables => Es1MissionLoad.FlagCount;

	/// <inheritdoc/>
	/// <remarks>Each part the most common of the base game's 402 flag tests: flag 1 in 251, <c>=</c> in 216 and 0 in 154. The Expansion Pack's missions have the same three.</remarks>
	public override VariableClause NewTest => new(1, Es1MissionLoad.OpEqual, 0);

	/// <inheritdoc/>
	public override bool MissionBoxHoldsOrigin => true;

	/// <inheritdoc/>
	public override short HeaderCondition(object patch) => ((Es1HeaderPatch)patch).ConditionRef;

	/// <inheritdoc/>
	public override Span<short> HeaderWords(object patch) => ((Es1HeaderPatch)patch).HeaderWords;

	/// <inheritdoc/>
	public override object NewHeaderPatch() => new Es1HeaderPatch {
		ConditionRef = -1, HeaderWords = Enumerable.Range(0, HeaderWordCount).Select(HeaderUnset).ToArray(),
	};

	/// <inheritdoc/>
	public override MsnField RosterPosition(int row) => Es1Field.RosterPosition(row);

	/// <inheritdoc/>
	public override MsnField RosterHeading(int row) => Es1Field.RosterHeading(row);

	/// <inheritdoc/>
	public override MsnField RosterType(int row) => Es1Field.RosterType(row);

	/// <inheritdoc/>
	public override MsnField HercWeapon(int slot) => Es1Field.MechWeapon(slot);

	/// <inheritdoc/>
	public override MsnField HercAmmunition(int slot) => Es1Field.MechAmmunition(slot);

	/// <inheritdoc/>
	public override MsnField HercRadar => Es1Field.MechRadar;

	/// <inheritdoc/>
	public override MsnField HercCruiseSpeed => Es1Field.MechCruiseSpeed;

	/// <inheritdoc/>
	public override MsnField? StartingCondition(int row) => row switch {
		MechRow => Es1Field.MechStartingCondition,
		StructureRow => Es1Field.StructureStartingCondition,
		_ => null,
	};

	/// <inheritdoc/>
	public override MsnField RosterAction(int row, bool defeated) => Es1Field.RosterAction(row, defeated);

	/// <inheritdoc/>
	public override MsnField GroupPosition => Es1Field.GroupPosition;

	/// <inheritdoc/>
	public override MsnField GroupHeading => Es1Field.GroupHeading;

	/// <inheritdoc/>
	/// <remarks>Never: the simulator takes the bearing of the route's first leg, and 0 for a group with no such leg (docs/es1/formats/script-dat.md#the-second-pass).</remarks>
	public override string? WhyGroupNeedsHeading(MissionLayout layout, MapObject group) => null;

	/// <inheritdoc/>
	public override MsnField GroupRoute => Es1Field.GroupRoute;

	/// <inheritdoc/>
	public override MsnField GroupSide => Es1Field.GroupSide;

	/// <inheritdoc/>
	public override MsnField GroupFormation => Es1Field.GroupFormation;

	/// <inheritdoc/>
	public override MsnField GroupWaitsOn => Es1Field.GroupWaitsOn;

	/// <inheritdoc/>
	public override MsnField GroupMember(int slot) => Es1Field.GroupMember(slot);

	/// <inheritdoc/>
	public override int? MemberRow(MapObject group) => RowOfMemberKind(((Es1Group)group).MemberKind);

	/// <inheritdoc/>
	public override MsnField ActionType => Es1Field.ActionType;

	/// <inheritdoc/>
	public override MsnField ActionVerb => Es1Field.ActionVerb;

	/// <inheritdoc/>
	/// <remarks>
	/// Of the base game's 758 actions, all are unconditioned with word <c>0x04</c> <c>-1</c>, 368 have type 1 and verb 1, the most
	/// common pair, and 533 write no flag. The Expansion Pack's missions have the same pair most often.
	/// </remarks>
	public override MapObject NewAction(short area) => new Es1Action {
		ConditionRef = -1, Word04 = -1, Type = 1, Verb = 1, AreaRefs = [area, -1, -1, -1, -1, -1, -1, -1], Flag = -1, Operation = -1,
	};

	/// <inheritdoc/>
	public override MsnField ActionArea(int slot) => Es1Field.ActionArea(slot);

	/// <inheritdoc/>
	public override int MembersPerGroup => 8;

	/// <inheritdoc/>
	public override int AreasPerAction => 8;

	/// <inheritdoc/>
	/// <remarks>The slots retail fills: three in the base game's missions, and a fourth in one action of the Expansion Pack's.</remarks>
	public override int AreasOffered => 4;
}
