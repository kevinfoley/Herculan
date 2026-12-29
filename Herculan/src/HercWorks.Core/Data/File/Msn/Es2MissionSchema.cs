using HercWorks.Core.Io.Transform.Common;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// ES2's <c>.MSN</c>: its 17 rows, and how VSHELL's mission load combines the records of one GUID and copies a picked template,
/// the rules of docs/retail/formats/msn-mission-file.md#repeated-guids and
/// docs/retail/formats/msn-mission-file.md#random-tables as tables of words (the model classes' <c>…Word</c> constants), in
/// the order <c>Msn_MergeRow10</c> (<c>00416521</c>) and its siblings copy them.
/// <see cref="MissionGenerator"/> merges and copies by them, and so does <see cref="MissionLayout"/>.
/// </summary>
public sealed class Es2MissionSchema : MissionSchema {
	public const int DebriefRow = 5;
	public const int TimerRow = 11;
	public const int OrderRow = 15;
	public const int ObjectiveRow = 17;

	private static readonly OverlaySpan[] Actions = [
		new(MissionAction82.TypeWord, 10, -1),
		new(MissionAction82.CounterPairsWord, 20, -1),
		new(MissionAction82.TextRefsWord, 5, -1),
		new(MissionAction82.MessageIdWord, 1, 0),
		new(MissionAction82.TargetRefWord, 1, -1),
	];

	private static readonly OverlaySpan[] Timers = [
		new(ActionTimer30.PrimaryActionRefWord, 1, -1),
		new(ActionTimer30.DelayWord, 1, 0),
		new(ActionTimer30.SequenceRefsWord, 10, -1),
	];

	/// <summary>Row 12's overlay; <c>0x74</c>'s unset value is the filler 5 a mount carrying nothing guided reads.</summary>
	private static readonly OverlaySpan[] Hercs = [
		new(MechRosterEntry144.AiRadarActiveWord, 20, 0),
		new(MechRosterEntry144.WeaponRefsWord, 10, -1),
		new(MechRosterEntry144.WeaponSecondaryWord, 10, 5),
		new(MechRosterEntry144.TypeIndexWord, 1, -1),
		new(MechRosterEntry144.PositionRefWord, 2, -1),
		new(MechRosterEntry144.OutOfActionReportWord, 20, -1),
		new(MechRosterEntry144.Constant2Word, 1, 2),
		new(MechRosterEntry144.EngagementActionRefWord, 2, -1),
		new(MechRosterEntry144.StartingConditionWord, 1, 100),
	];

	private static readonly OverlaySpan[] Flyers = [
		new(FlyerRosterEntry102.FlagSpanWord, 20, 0),
		new(FlyerRosterEntry102.PositionRefWord, 3, -1),
		new(FlyerRosterEntry102.OutOfActionReportWord, 22, -1),
		new(FlyerRosterEntry102.UnkVal_100Word, 1, 100),
	];

	private static readonly OverlaySpan[] Bases = [
		new(BaseRosterEntry62.TypeIndexWord, 3, -1),
		new(BaseRosterEntry62.OutOfActionReportWord, 22, -1),
		new(BaseRosterEntry62.StartingConditionWord, 1, 100),
	];

	private static readonly OverlaySpan[] Orders = [new(MissionOrder22.VerbWord, 7, -1)];

	private static readonly OverlaySpan[] Groups = [
		new(MissionGroup164.PaintsGroundWord, 20, 0),
		new(MissionGroup164.MemberRefsWord, 30, -1),
		new(MissionGroup164.MemberKindWord, 5, -1),
		new(MissionGroup164.SideWord, 2, -1),
		new(MissionGroup164.OutOfActionReportWord, 21, -1),
	];

	private static readonly CopySpan[] HercCopy = [
		new(MechRosterEntry144.AiRadarActiveWord, 20),
		new(MechRosterEntry144.WeaponRefsWord, 10),
		new(MechRosterEntry144.PositionRefWord, 2),
		new(MechRosterEntry144.TypeIndexWord, 1),
		new(MechRosterEntry144.OutOfActionReportWord, 20),
		new(MechRosterEntry144.WeaponSecondaryWord, 10),
		new(MechRosterEntry144.Constant2Word, 4),
	];

	private static readonly CopySpan[] FlyerCopy = [
		new(FlyerRosterEntry102.FlagSpanWord, 23),
		new(FlyerRosterEntry102.OutOfActionReportWord, 23),
	];

	private static readonly CopySpan[] BaseCopy = [
		new(BaseRosterEntry62.TypeIndexWord, 3),
		new(BaseRosterEntry62.OutOfActionReportWord, 23),
	];

	private static readonly CopySpan[] OrderCopy = [new(MissionOrder22.VerbWord, 7)];

	private Es2MissionSchema() : base([
		MissionRow.Plain<MissionFile, MissionCondition14>(ConditionRow, file => file.Conditions, (file, records) => file.Conditions = records),
		MissionRow.Plain<MissionFile, MissionSettingsPatch>(HeaderRow, file => file.SettingsPatches, (file, records) => file.SettingsPatches = records),
		MissionRow.Plain<MissionFile, MovieChoice8>(3, file => file.MovieChoices, (file, records) => file.MovieChoices = records, replaces: true),
		MissionRow.Plain<MissionFile, MissionText144>(4, file => file.Texts, (file, records) => file.Texts = records),
		MissionRow.Plain<MissionFile, byte>(5, file => file.DebriefBytes, (file, records) => file.DebriefBytes = records),
		.. MissionRow.Places(),
		MissionRow.Overlaid<MissionFile, MissionAction82>(10, file => file.Actions, (file, records) => file.Actions = records, Actions),
		MissionRow.Overlaid<MissionFile, ActionTimer30>(11, file => file.ActionTimers, (file, records) => file.ActionTimers = records, Timers),
		MissionRow.Overlaid<MissionFile, MechRosterEntry144>(12, file => file.Mechs, (file, records) => file.Mechs = records, Hercs, HercCopy),
		MissionRow.Overlaid<MissionFile, FlyerRosterEntry102>(13, file => file.Flyers, (file, records) => file.Flyers = records, Flyers, FlyerCopy),
		MissionRow.Overlaid<MissionFile, BaseRosterEntry62>(14, file => file.Bases, (file, records) => file.Bases = records, Bases, BaseCopy),
		MissionRow.Overlaid<MissionFile, MissionOrder22>(15, file => file.Orders, (file, records) => file.Orders = records, Orders, OrderCopy),
		MissionRow.Overlaid<MissionFile, MissionGroup164>(16, file => file.Groups, (file, records) => file.Groups = records, Groups),
		MissionRow.Plain<MissionFile, MissionObjective58?>(17, file => file.Objectives, (file, records) => file.Objectives = records),
	]) {
	}

	// After the spans, which it reads.
	public static Es2MissionSchema Instance { get; } = new();

	/// <inheritdoc/>
	internal override short[] Words(MapObject record) => new MissionFileTransformer().Words(record);

	/// <inheritdoc/>
	internal override MapObject Record(int row, short[] words) => new MissionFileTransformer().Record(row, words);

	/// <inheritdoc/>
	protected override IEnumerable<MsnReference> Named(object record) => record switch {
		MissionAction82 action => [
			.. action.AreaRefs.Select((area, slot) => new MsnReference(AreaRow, area, slot)),
			.. Es2ActionEditing.TargetBlock(action.Type) is { } block ? [new(block + 5, action.TargetRef)] : (MsnReference[])[],
		],
		ActionTimer30 timer => [
			new(ActionRow, timer.PrimaryActionRef),
			.. timer.SequenceRefs.Select((fired, slot) => new MsnReference(ActionRow, fired, slot + 1)),
		],
		MechRosterEntry144 herc => Unit(herc.PositionRef, herc.HeadingRef, herc.EngagementActionRef, herc.DefeatActionRef),
		FlyerRosterEntry102 flyer => Unit(flyer.PositionRef, flyer.HeadingRef, flyer.EngagementActionRef, flyer.DefeatActionRef),
		BaseRosterEntry62 structure => Unit(structure.PositionRef, structure.HeadingRef, structure.EngagementActionRef,
			structure.DefeatActionRef),
		MissionOrder22 order => [
			new(PointRow, order.PointRef), new(RouteRow, order.RouteRef), new(ActionRow, order.ActionRef),
			.. Subject(order.SubjectKind, order.SubjectRef),
		],
		MissionGroup164 group => [
			new(PointRow, group.PositionRef), new(HeadingRow, group.HeadingRef), new(RouteRow, group.RouteRef),
			new(ActionRow, group.DeploymentActionRef),
			.. group.OrderRefs.Select((order, slot) => new MsnReference(OrderRow, order, slot)),
			.. MemberRow(group) is { } row ? group.MemberRefs.Select((member, slot) => new MsnReference(row, member, slot, Member: true)) : [],
		],
		MissionObjective58 objective => [
			new(PointRow, objective.PointRef), new(RouteRow, objective.RouteRef), .. Subject(objective.SubjectKind, objective.SubjectRef),
		],
		_ => base.Named(record),
	};

	private static MsnReference[] Unit(short point, short heading, short engaged, short defeated) => [
		new(PointRow, point), new(HeadingRow, heading), new(ActionRow, engaged), new(ActionRow, defeated, 1),
	];

	// The subject of an order or objective, of the row its kind names.
	private static MsnReference[] Subject(short kind, short subject) => SubjectRow(kind) is { } row ? [new(row, subject)] : [];

	/// <inheritdoc/>
	public override string RouteNamers => "an order, an objective or a group";

	/// <inheritdoc/>
	/// <remarks>The orders, which only a group's slots refer to.</remarks>
	public override int? GroupOwnedRow => OrderRow;

	/// <inheritdoc/>
	/// <remarks>Row 5 is kept raw: the condition is word 0 of each of its records, as <see cref="MissionGenerator.LoadDebriefText"/> reads them.</remarks>
	public override IEnumerable<short> ConditionRefs(MissionRow row, MissionRecords file) =>
		row.Number != DebriefRow ? base.ConditionRefs(row, file)
		: ((MissionFile)file).DebriefBytes is not { } bytes ? []
		: Enumerable.Range(0, bytes.Length / DebriefText.RecordLength).Select(i => BitConverter.ToInt16(bytes, i * DebriefText.RecordLength));

	/// <inheritdoc/>
	/// <remarks>The load's <c>&gt;</c> and <c>&gt;=</c> take the operands the other way round, value on the left (docs/retail/formats/msn-mission-file.md#the-conditions--row-1).</remarks>
	public override IReadOnlyList<ConditionOperator> Operators { get; } = [
		new(MissionGenerator.OpEqual, "="), new(MissionGenerator.OpNotEqual, "!="), new(MissionGenerator.OpLess, "<"),
		new(MissionGenerator.OpLessOrEqual, "<="), new(MissionGenerator.OpGreater, ">"), new(MissionGenerator.OpGreaterOrEqual, ">="),
	];

	/// <inheritdoc/>
	public override IReadOnlyList<RecordAspect> Aspects(int row, IEnumerable<int> words) => RecordAspects.Of(row, words);

	/// <inheritdoc/>
	public override int CampaignVariables => MissionGenerator.CampaignFlagCount;

	/// <inheritdoc/>
	/// <remarks>
	/// Flag 8, the first of flags 8, 9 and 10, which tie at 96 of the 1016 retail flag tests; <c>&gt;</c>, 707 of them; and 0,
	/// 654 of them (<c>HercWorks.Query values --row 1 --field FlagIndexOrRangeLower --where Type=0</c>, <c>--field
	/// OperatorOrRangeUpperOrResult</c>, <c>--field ComparisonOperand</c>).
	/// </remarks>
	public override VariableClause NewTest => new(8, MissionGenerator.OpGreater, 0);

	/// <inheritdoc/>
	/// <remarks>What all 32 retail draws carry (<c>--field FlagIndexOrRangeLower --where Type=1</c>).</remarks>
	public override short NewDrawBound => 11;

	/// <inheritdoc/>
	public override bool MissionBoxHoldsOrigin => false;

	/// <inheritdoc/>
	public override short HeaderCondition(object patch) => ((MissionSettingsPatch)patch).Data[0];

	/// <inheritdoc/>
	public override Span<short> HeaderWords(object patch) =>
		((MissionSettingsPatch)patch).Data.AsSpan(MissionSettingsPatch.HeaderWordsStart, HeaderWordCount);

	/// <inheritdoc/>
	public override object NewHeaderPatch() {
		var patch = new MissionSettingsPatch();
		Array.Fill(patch.Data, (short)-1);
		var words = HeaderWords(patch);
		for (int word = 0; word < words.Length; word++) {
			words[word] = HeaderUnset(word);
		}

		return patch;
	}

	/// <inheritdoc/>
	public override MsnField RosterPosition(int row) => Es2Field.RosterPosition(row);

	/// <inheritdoc/>
	public override MsnField RosterHeading(int row) => Es2Field.RosterHeading(row);

	/// <inheritdoc/>
	public override MsnField RosterType(int row) => Es2Field.RosterType(row);

	/// <inheritdoc/>
	public override MsnField HercWeapon(int slot) => Es2Field.MechWeapon(slot);

	/// <inheritdoc/>
	public override MsnField HercAmmunition(int slot) => Es2Field.MechAmmo(slot);

	/// <inheritdoc/>
	public override MsnField HercRadar => Es2Field.MechRadar;

	/// <inheritdoc/>
	public override MsnField HercCruiseSpeed => Es2Field.MechCruiseSpeed;

	/// <inheritdoc/>
	public override MsnField? StartingCondition(int row) => row is MechRow or StructureRow ? Es2Field.StartingCondition(row) : null;

	/// <inheritdoc/>
	public override MsnField RosterAction(int row, bool defeated) => Es2Field.RosterAction(row, defeated);

	/// <inheritdoc/>
	public override MsnField GroupPosition => Es2Field.GroupPosition;

	/// <inheritdoc/>
	public override MsnField GroupHeading => Es2Field.GroupHeading;

	/// <inheritdoc/>
	/// <remarks>A group whose first order slot names no order: DBSIM faults loading one with neither (<see cref="MissionCheckKind.NoHeadingNoOrder"/>).</remarks>
	public override string? WhyGroupNeedsHeading(MissionLayout layout, MapObject group) =>
		layout.Entry(OrderRow, ((MissionGroup164)group).OrderRefs[0]) == null
			? "It has no first order to take its heading from, and the mission crashes loading a group with neither."
			: null;

	/// <inheritdoc/>
	public override MsnField GroupRoute => Es2Field.GroupRoute;

	/// <inheritdoc/>
	public override MsnField GroupSide => Es2Field.GroupSide;

	/// <inheritdoc/>
	public override MsnField GroupFormation => Es2Field.GroupFormation;

	/// <inheritdoc/>
	public override MsnField GroupWaitsOn => Es2Field.GroupDeployment;

	/// <inheritdoc/>
	public override MsnField GroupMember(int slot) => Es2Field.GroupMember(slot);

	/// <inheritdoc/>
	public override int? MemberRow(MapObject group) => RowOfMemberKind(((MissionGroup164)group).MemberKind);

	/// <inheritdoc/>
	public override MsnField ActionType => Es2Field.ActionType;

	/// <inheritdoc/>
	public override MsnField ActionVerb => Es2Field.ActionVerb;

	/// <inheritdoc/>
	public override MapObject NewAction(short area) => Es2ActionEditing.NewRecord(area);

	/// <inheritdoc/>
	public override MsnField ActionArea(int slot) => Es2Field.ActionArea(slot);

	/// <inheritdoc/>
	public override int MembersPerGroup => 20;

	/// <inheritdoc/>
	public override int AreasPerAction => 8;

	/// <inheritdoc/>
	/// <remarks>The only ones retail fills; slots 4 to 7 stay <c>-1</c>.</remarks>
	public override int AreasOffered => 4;
}
