namespace HercWorks.Core.Data.File.Msn;

/// <summary>ES2's fields: each GUID-keyed record's words that an edit writes, by what they are.</summary>
public static class Es2Field {
	/// <summary>A mech's own point, row 12's <see cref="MechRosterEntry144.PositionRef"/>.</summary>
	public static MsnField MechPosition { get; } = Field(12, MechRosterEntry144.PositionRefWord,
		record => ((MechRosterEntry144)record).PositionRef, (record, value) => ((MechRosterEntry144)record).PositionRef = value);

	/// <summary>A flyer's own point, row 13's <see cref="FlyerRosterEntry102.PositionRef"/>.</summary>
	public static MsnField FlyerPosition { get; } = Field(13, FlyerRosterEntry102.PositionRefWord,
		record => ((FlyerRosterEntry102)record).PositionRef, (record, value) => ((FlyerRosterEntry102)record).PositionRef = value);

	/// <summary>A structure's own point, row 14's <see cref="BaseRosterEntry62.PositionRef"/>.</summary>
	public static MsnField BasePosition { get; } = Field(14, BaseRosterEntry62.PositionRefWord,
		record => ((BaseRosterEntry62)record).PositionRef, (record, value) => ((BaseRosterEntry62)record).PositionRef = value);

	/// <summary>A mech's chassis, row 12's <see cref="MechRosterEntry144.TypeIndex"/>.</summary>
	public static MsnField MechType { get; } = Field(12, MechRosterEntry144.TypeIndexWord,
		record => ((MechRosterEntry144)record).TypeIndex, (record, value) => ((MechRosterEntry144)record).TypeIndex = value);

	/// <summary>A flyer's type, row 13's <see cref="FlyerRosterEntry102.TypeIndex"/>.</summary>
	public static MsnField FlyerType { get; } = Field(13, FlyerRosterEntry102.TypeIndexWord,
		record => ((FlyerRosterEntry102)record).TypeIndex, (record, value) => ((FlyerRosterEntry102)record).TypeIndex = value);

	/// <summary>A structure's or ground vehicle's type, row 14's <see cref="BaseRosterEntry62.TypeIndex"/>.</summary>
	public static MsnField BaseType { get; } = Field(14, BaseRosterEntry62.TypeIndexWord,
		record => ((BaseRosterEntry62)record).TypeIndex, (record, value) => ((BaseRosterEntry62)record).TypeIndex = value);

	/// <summary>A mech's standing radar setting, row 12's <see cref="MechRosterEntry144.AiRadarActive"/>.</summary>
	public static MsnField MechRadar { get; } = Field(12, MechRosterEntry144.AiRadarActiveWord,
		record => ((MechRosterEntry144)record).AiRadarActive, (record, value) => ((MechRosterEntry144)record).AiRadarActive = value);

	/// <summary>A mech's AI cruise speed, row 12's <see cref="MechRosterEntry144.AiCruiseSpeed"/>.</summary>
	public static MsnField MechCruiseSpeed { get; } = Field(12, MechRosterEntry144.AiCruiseSpeedWord,
		record => ((MechRosterEntry144)record).AiCruiseSpeed, (record, value) => ((MechRosterEntry144)record).AiCruiseSpeed = value);

	/// <summary>A weapon slot of a mech's fit, row 12's <see cref="MechRosterEntry144.WeaponRefs"/>.</summary>
	/// <param name="slot">The weapon slot.</param>
	public static MsnField MechWeapon(int slot) => Field(12, MechRosterEntry144.WeaponRefsWord + slot,
		record => ((MechRosterEntry144)record).WeaponRefs[slot], (record, value) => ((MechRosterEntry144)record).WeaponRefs[slot] = value);

	/// <summary>
	/// The ammunition type of a weapon slot, row 12's <see cref="MechRosterEntry144.WeaponSecondary"/>.
	/// </summary>
	/// <param name="slot">The weapon slot.</param>
	public static MsnField MechAmmo(int slot) => Field(12, MechRosterEntry144.WeaponSecondaryWord + slot,
		record => ((MechRosterEntry144)record).WeaponSecondary[slot],
		(record, value) => ((MechRosterEntry144)record).WeaponSecondary[slot] = value);

	/// <summary>A group's point, row 16's <see cref="MissionGroup164.PositionRef"/>.</summary>
	public static MsnField GroupPosition { get; } = Field(16, MissionGroup164.PositionRefWord,
		record => ((MissionGroup164)record).PositionRef, (record, value) => ((MissionGroup164)record).PositionRef = value);

	/// <summary>A group's own route, row 16's <see cref="MissionGroup164.RouteRef"/>.</summary>
	public static MsnField GroupRoute { get; } = Field(16, MissionGroup164.RouteRefWord,
		record => ((MissionGroup164)record).RouteRef, (record, value) => ((MissionGroup164)record).RouteRef = value);

	/// <summary>A group's own heading, row 16's <see cref="MissionGroup164.HeadingRef"/>.</summary>
	public static MsnField GroupHeading { get; } = Field(16, MissionGroup164.HeadingRefWord,
		record => ((MissionGroup164)record).HeadingRef, (record, value) => ((MissionGroup164)record).HeadingRef = value);

	/// <summary>A group's side, row 16's <see cref="MissionGroup164.Side"/>.</summary>
	public static MsnField GroupSide { get; } = Field(16, MissionGroup164.SideWord,
		record => ((MissionGroup164)record).Side, (record, value) => ((MissionGroup164)record).Side = value);

	/// <summary>Whether a structure group lays its base pad, row 16's <see cref="MissionGroup164.PaintsGround"/>.</summary>
	public static MsnField GroupPaintsGround { get; } = Field(16, MissionGroup164.PaintsGroundWord,
		record => ((MissionGroup164)record).PaintsGround, (record, value) => ((MissionGroup164)record).PaintsGround = value);

	/// <summary>A group's formation, row 16's <see cref="MissionGroup164.FormationId"/>.</summary>
	public static MsnField GroupFormation { get; } = Field(16, MissionGroup164.FormationIdWord,
		record => ((MissionGroup164)record).FormationId, (record, value) => ((MissionGroup164)record).FormationId = value);

	/// <summary>A member slot of a group, row 16's <see cref="MissionGroup164.MemberRefs"/>.</summary>
	/// <param name="slot">The member slot.</param>
	public static MsnField GroupMember(int slot) => Field(16, MissionGroup164.MemberRefsWord + slot,
		record => ((MissionGroup164)record).MemberRefs[slot], (record, value) => ((MissionGroup164)record).MemberRefs[slot] = value);

	/// <summary>An order slot of a group, row 16's <see cref="MissionGroup164.OrderRefs"/>.</summary>
	/// <param name="slot">The order slot.</param>
	public static MsnField GroupOrder(int slot) => Field(16, MissionGroup164.OrderRefsWord + slot,
		record => ((MissionGroup164)record).OrderRefs[slot], (record, value) => ((MissionGroup164)record).OrderRefs[slot] = value);

	/// <summary>An order's verb, row 15's <see cref="MissionOrder22.Verb"/>.</summary>
	public static MsnField OrderVerb { get; } = Field(15, MissionOrder22.VerbWord,
		record => ((MissionOrder22)record).Verb, (record, value) => ((MissionOrder22)record).Verb = value);

	/// <summary>An order's route, row 15's <see cref="MissionOrder22.RouteRef"/>.</summary>
	public static MsnField OrderRoute { get; } = Field(15, MissionOrder22.RouteRefWord,
		record => ((MissionOrder22)record).RouteRef, (record, value) => ((MissionOrder22)record).RouteRef = value);

	/// <summary>What an order's subject is, row 15's <see cref="MissionOrder22.SubjectKind"/>.</summary>
	public static MsnField OrderSubjectKind { get; } = Field(15, MissionOrder22.SubjectKindWord,
		record => ((MissionOrder22)record).SubjectKind, (record, value) => ((MissionOrder22)record).SubjectKind = value);

	/// <summary>An order's subject, row 15's <see cref="MissionOrder22.SubjectRef"/>.</summary>
	public static MsnField OrderSubject { get; } = Field(15, MissionOrder22.SubjectRefWord,
		record => ((MissionOrder22)record).SubjectRef, (record, value) => ((MissionOrder22)record).SubjectRef = value);

	/// <summary>An order's ending action, row 15's <see cref="MissionOrder22.ActionRef"/>.</summary>
	public static MsnField OrderAction { get; } = Field(15, MissionOrder22.ActionRefWord,
		record => ((MissionOrder22)record).ActionRef, (record, value) => ((MissionOrder22)record).ActionRef = value);

	/// <summary>A group's deployment action, row 16's <see cref="MissionGroup164.DeploymentActionRef"/>.</summary>
	public static MsnField GroupDeployment { get; } = Field(16, MissionGroup164.DeploymentActionRefWord,
		record => ((MissionGroup164)record).DeploymentActionRef,
		(record, value) => ((MissionGroup164)record).DeploymentActionRef = value);

	/// <summary>An action's type, row 10's <see cref="MissionAction82.Type"/>.</summary>
	public static MsnField ActionType { get; } = Field(10, MissionAction82.TypeWord,
		record => ((MissionAction82)record).Type, (record, value) => ((MissionAction82)record).Type = value);

	/// <summary>An action's verb, row 10's <see cref="MissionAction82.Verb"/>.</summary>
	public static MsnField ActionVerb { get; } = Field(10, MissionAction82.VerbWord,
		record => ((MissionAction82)record).Verb, (record, value) => ((MissionAction82)record).Verb = value);

	/// <summary>An area slot of an action, row 10's <see cref="MissionAction82.AreaRefs"/>.</summary>
	/// <param name="slot">The area slot.</param>
	public static MsnField ActionArea(int slot) => Field(10, MissionAction82.AreaRefsWord + slot,
		record => ((MissionAction82)record).AreaRefs[slot], (record, value) => ((MissionAction82)record).AreaRefs[slot] = value);

	/// <summary>The counter of a pair of an action, in row 10's <see cref="MissionAction82.CounterPairs"/>.</summary>
	/// <param name="slot">The pair's slot.</param>
	public static MsnField ActionCounter(int slot) => Field(10, MissionAction82.CounterPairsWord + slot * 2,
		record => ((MissionAction82)record).CounterPairs[slot * 2],
		(record, value) => ((MissionAction82)record).CounterPairs[slot * 2] = value);

	/// <summary>The operation of a pair of an action, in row 10's <see cref="MissionAction82.CounterPairs"/>.</summary>
	/// <param name="slot">The pair's slot.</param>
	public static MsnField ActionCounterOp(int slot) => Field(10, MissionAction82.CounterPairsWord + slot * 2 + 1,
		record => ((MissionAction82)record).CounterPairs[slot * 2 + 1],
		(record, value) => ((MissionAction82)record).CounterPairs[slot * 2 + 1] = value);

	/// <summary>An action's message, plus one, row 10's <see cref="MissionAction82.MessageId"/>.</summary>
	public static MsnField ActionMessage { get; } = Field(10, MissionAction82.MessageIdWord,
		record => ((MissionAction82)record).MessageId, (record, value) => ((MissionAction82)record).MessageId = value);

	/// <summary>An action's target, row 10's <see cref="MissionAction82.TargetRef"/>.</summary>
	public static MsnField ActionTarget { get; } = Field(10, MissionAction82.TargetRefWord,
		record => ((MissionAction82)record).TargetRef, (record, value) => ((MissionAction82)record).TargetRef = value);

	/// <summary>The action that starts a timer, row 11's <see cref="ActionTimer30.PrimaryActionRef"/>.</summary>
	public static MsnField TimerStart { get; } = Field(11, ActionTimer30.PrimaryActionRefWord,
		record => ((ActionTimer30)record).PrimaryActionRef, (record, value) => ((ActionTimer30)record).PrimaryActionRef = value);

	/// <summary>A timer's delay, row 11's <see cref="ActionTimer30.Delay"/>.</summary>
	public static MsnField TimerDelay { get; } = Field(11, ActionTimer30.DelayWord,
		record => ((ActionTimer30)record).Delay, (record, value) => ((ActionTimer30)record).Delay = value);

	/// <summary>A fired slot of a timer, row 11's <see cref="ActionTimer30.SequenceRefs"/>.</summary>
	/// <param name="slot">The fired slot.</param>
	public static MsnField TimerFired(int slot) => Field(11, ActionTimer30.SequenceRefsWord + slot,
		record => ((ActionTimer30)record).SequenceRefs[slot], (record, value) => ((ActionTimer30)record).SequenceRefs[slot] = value);

	/// <summary>
	/// The action a roster object (rows 12 to 14) fires when engaged, or when defeated: the records' <c>EngagementActionRef</c>
	/// and <c>DefeatActionRef</c>.
	/// </summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	/// <param name="defeated">True for the action fired when defeated, false for when engaged.</param>
	public static MsnField RosterAction(int row, bool defeated) => (row, defeated) switch {
		(12, false) => Field(12, MechRosterEntry144.EngagementActionRefWord,
			record => ((MechRosterEntry144)record).EngagementActionRef,
			(record, value) => ((MechRosterEntry144)record).EngagementActionRef = value),
		(12, true) => Field(12, MechRosterEntry144.DefeatActionRefWord,
			record => ((MechRosterEntry144)record).DefeatActionRef, (record, value) => ((MechRosterEntry144)record).DefeatActionRef = value),
		(13, false) => Field(13, FlyerRosterEntry102.EngagementActionRefWord,
			record => ((FlyerRosterEntry102)record).EngagementActionRef,
			(record, value) => ((FlyerRosterEntry102)record).EngagementActionRef = value),
		(13, true) => Field(13, FlyerRosterEntry102.DefeatActionRefWord,
			record => ((FlyerRosterEntry102)record).DefeatActionRef, (record, value) => ((FlyerRosterEntry102)record).DefeatActionRef = value),
		(14, false) => Field(14, BaseRosterEntry62.EngagementActionRefWord,
			record => ((BaseRosterEntry62)record).EngagementActionRef,
			(record, value) => ((BaseRosterEntry62)record).EngagementActionRef = value),
		(14, true) => Field(14, BaseRosterEntry62.DefeatActionRefWord,
			record => ((BaseRosterEntry62)record).DefeatActionRef, (record, value) => ((BaseRosterEntry62)record).DefeatActionRef = value),
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 are the rosters."),
	};

	/// <summary>The roster row's type field: <see cref="MechType"/>, <see cref="FlyerType"/> or <see cref="BaseType"/>.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public static MsnField RosterType(int row) => row switch {
		12 => MechType,
		13 => FlyerType,
		14 => BaseType,
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 are the rosters."),
	};

	/// <summary>The roster row's own-point field: <see cref="MechPosition"/>, <see cref="FlyerPosition"/> or <see
	/// cref="BasePosition"/>.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public static MsnField RosterPosition(int row) => row switch {
		12 => MechPosition,
		13 => FlyerPosition,
		14 => BasePosition,
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 are the rosters."),
	};

	/// <summary>The row-7 heading a roster object (rows 12 to 14) names: the records' <c>HeadingRef</c>.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public static MsnField RosterHeading(int row) => row switch {
		12 => Field(12, MechRosterEntry144.HeadingRefWord,
			record => ((MechRosterEntry144)record).HeadingRef, (record, value) => ((MechRosterEntry144)record).HeadingRef = value),
		13 => Field(13, FlyerRosterEntry102.HeadingRefWord,
			record => ((FlyerRosterEntry102)record).HeadingRef, (record, value) => ((FlyerRosterEntry102)record).HeadingRef = value),
		14 => Field(14, BaseRosterEntry62.HeadingRefWord,
			record => ((BaseRosterEntry62)record).HeadingRef, (record, value) => ((BaseRosterEntry62)record).HeadingRef = value),
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 are the rosters."),
	};

	/// <summary>
	/// The starting condition of a HERC, row 12's <see cref="MechRosterEntry144.StartingCondition"/>, or of a structure or
	/// ground vehicle, row 14's <see cref="BaseRosterEntry62.StartingCondition"/>. A flyer's record has none.
	/// </summary>
	/// <param name="row">The roster row, 12 or 14.</param>
	public static MsnField StartingCondition(int row) => row switch {
		12 => Field(12, MechRosterEntry144.StartingConditionWord,
			record => ((MechRosterEntry144)record).StartingCondition,
			(record, value) => ((MechRosterEntry144)record).StartingCondition = value),
		14 => Field(14, BaseRosterEntry62.StartingConditionWord,
			record => ((BaseRosterEntry62)record).StartingCondition,
			(record, value) => ((BaseRosterEntry62)record).StartingCondition = value),
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 and 14 carry a starting condition."),
	};

	private static MsnField Field(int row, int word, Func<MapObject, short> get, Action<MapObject, short> set) =>
		new(Es2MissionSchema.Instance, row, word, get, set);
}
