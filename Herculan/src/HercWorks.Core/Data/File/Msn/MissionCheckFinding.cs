using HercWorks.Core.Data.File.Msn.Script;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>What kind of problem a <see cref="MissionCheckFinding"/> is, so a tool can phrase it in its own terms.</summary>
public enum MissionCheckKind {
	/// <summary>
	/// A ref to a GUID no record of the row it names carries, which the load resolves to none (<c>Msn_ResolveRow6Ref</c>
	/// (<c>00415b44</c>) and its siblings); a condition ref of that kind drops the record that carries it. The value is the GUID.
	/// A text id no <c>.ENG</c> record carries is one too, which the load resolves to no line.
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

	/// <summary>
	/// An ES2 flyer group with no first order, or with an order a flyer has no state for: ram, guard or follow. Either crashes the
	/// simulator (docs/retail/simulation/ai-flyers.md). The value is the order's verb, or <c>-1</c> for no first order.
	/// </summary>
	FlyerOrder,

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
	/// More objects, counted as <see cref="Es2ObjectLimits.Count"/> counts them, than DBSIM's per-object tables hold
	/// (<see cref="ScriptLintKind.ObjectsFull"/>). About the mission as a whole; the value is the count.
	/// </summary>
	ObjectsFull,

	/// <summary>
	/// A squad target handling (<see cref="ScriptDat.SquadTargetHandling"/>) of 3 or 7, a data link, in a mission where no
	/// order of the player's squad names a target the mission has (<see cref="Es2MissionCheck.SquadHasOrderTarget"/>): the link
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
	/// An ES1 group whose target is a HERC in the player's squad alone, in place of which it gets the first HERC the mission built
	/// (docs/es1/formats/script-dat.md#a-target-that-is-one-of-the-squads-hercs). The value is the HERC's GUID.
	/// </summary>
	TargetSquadHerc,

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

	/// <summary>
	/// An ES1 mission with more command screen markers than the base game builds (<see cref="Es1.Es1ObjectLimits.BaseMarkerCap"/>),
	/// found for an install that has the Expansion Pack. About the mission as a whole; the value is the count.
	/// </summary>
	OverBaseMarkers,
}

/// <summary>One problem <see cref="Es2MissionCheck"/> found, and the <c>.MSN</c> record it is about.</summary>
/// <param name="Kind">What kind of problem it is.</param>
/// <param name="Row">
/// The record's <c>.MSN</c> row, 1 to 17; <see cref="TextRow"/> for an <c>.ENG</c> line; <see cref="MissionRow"/> for the
/// mission as a whole. A <see cref="MissionCheckKind.RosterFull"/> is its roster's row, 12 to 14.
/// </param>
/// <param name="Key">
/// The record's GUID (rows 1 and 6 to 16), its index in ES2's rows 3, 4, 5 and 17 or the line's <c>.ENG</c> id; <c>-1</c> for row 2, a roster as a
/// whole and the mission.
/// </param>
/// <param name="Message">What is wrong, naming the record and the field, in <c>.MSN</c> terms.</param>
/// <param name="Value">The number the kind names (the GUID, the slot, the slots, the code or the line ids), or 0.</param>
/// <param name="RefersTo">For a <see cref="MissionCheckKind.MissingRecord"/>, the row the ref names, <see cref="TextRow"/> for a text id; null for a subject of a kind with no row.</param>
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
