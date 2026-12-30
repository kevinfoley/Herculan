namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>ES1's fields: each GUID-keyed record's words that an edit writes, by what they are. Rows are <see cref="MissionSchema"/>'s.</summary>
public static class Es1Field {
	/// <summary>The type of a HERC, flyer or structure.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public static MsnField RosterType(int row) => row switch {
		MissionSchema.MechRow => Mech(Es1Mech.TypeWord, mech => mech.Type, (mech, value) => mech.Type = value),
		MissionSchema.FlyerRow => Flyer(Es1Flyer.TypeWord, flyer => flyer.Type, (flyer, value) => flyer.Type = value),
		MissionSchema.StructureRow => Base(Es1Base.TypeWord, structure => structure.Type, (structure, value) => structure.Type = value),
		_ => throw NotARoster(row),
	};

	/// <summary>The point a HERC, flyer or structure names.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public static MsnField RosterPosition(int row) => row switch {
		MissionSchema.MechRow => Mech(Es1Mech.PointRefWord, mech => mech.PointRef, (mech, value) => mech.PointRef = value),
		MissionSchema.FlyerRow => Flyer(Es1Flyer.PointRefWord, flyer => flyer.PointRef, (flyer, value) => flyer.PointRef = value),
		MissionSchema.StructureRow => Base(Es1Base.PointRefWord, structure => structure.PointRef,
			(structure, value) => structure.PointRef = value),
		_ => throw NotARoster(row),
	};

	/// <summary>The heading a HERC, flyer or structure names.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public static MsnField RosterHeading(int row) => row switch {
		MissionSchema.MechRow => Mech(Es1Mech.HeadingRefWord, mech => mech.HeadingRef, (mech, value) => mech.HeadingRef = value),
		MissionSchema.FlyerRow => Flyer(Es1Flyer.HeadingRefWord, flyer => flyer.HeadingRef, (flyer, value) => flyer.HeadingRef = value),
		MissionSchema.StructureRow => Base(Es1Base.HeadingRefWord, structure => structure.HeadingRef,
			(structure, value) => structure.HeadingRef = value),
		_ => throw NotARoster(row),
	};

	/// <summary>
	/// The action a HERC, flyer or structure fires when engaged, or when defeated
	/// (docs/es1/formats/msn-mission-file.md#flyers).
	/// </summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	/// <param name="defeated">True for the action fired when defeated, false for when engaged.</param>
	public static MsnField RosterAction(int row, bool defeated) => (row, defeated) switch {
		(MissionSchema.MechRow, false) => Mech(Es1Mech.EngagedActionRefWord, mech => mech.EngagedActionRef, (mech, value) => mech.EngagedActionRef = value),
		(MissionSchema.MechRow, true) => Mech(Es1Mech.DefeatedActionRefWord, mech => mech.DefeatedActionRef, (mech, value) => mech.DefeatedActionRef = value),
		(MissionSchema.FlyerRow, false) => Flyer(Es1Flyer.EngagedActionRefWord, flyer => flyer.EngagedActionRef,
			(flyer, value) => flyer.EngagedActionRef = value),
		(MissionSchema.FlyerRow, true) => Flyer(Es1Flyer.DefeatedActionRefWord, flyer => flyer.DefeatedActionRef,
			(flyer, value) => flyer.DefeatedActionRef = value),
		(MissionSchema.StructureRow, false) => Base(Es1Base.EngagedActionRefWord, structure => structure.EngagedActionRef,
			(structure, value) => structure.EngagedActionRef = value),
		(MissionSchema.StructureRow, true) => Base(Es1Base.DefeatedActionRefWord, structure => structure.DefeatedActionRef,
			(structure, value) => structure.DefeatedActionRef = value),
		_ => throw NotARoster(row),
	};

	/// <summary>The weapon on a HERC's hardpoint.</summary>
	/// <param name="hardpoint">The hardpoint, below 10.</param>
	public static MsnField MechWeapon(int hardpoint) => Mech(Es1Mech.WeaponsWord + hardpoint, mech => mech.Weapons[hardpoint],
		(mech, value) => mech.Weapons[hardpoint] = value);

	/// <summary>The ammunition type of a HERC's hardpoint.</summary>
	/// <param name="hardpoint">The hardpoint, below 10.</param>
	public static MsnField MechAmmunition(int hardpoint) => Mech(Es1Mech.AmmunitionWord + hardpoint, mech => mech.Ammunition[hardpoint],
		(mech, value) => mech.Ammunition[hardpoint] = value);

	/// <summary>Whether a HERC's radar is on when it is not fighting (docs/es1/formats/script-dat.md#the-second-pass).</summary>
	public static MsnField MechRadar { get; } = Mech(Es1Mech.Words08Word, mech => mech.Words08[0], (mech, value) => mech.Words08[0] = value);

	/// <summary>A HERC's cruise speed, 0 for the default (docs/es1/formats/script-dat.md#the-second-pass).</summary>
	public static MsnField MechCruiseSpeed { get; } = Mech(Es1Mech.Words08Word + 1, mech => mech.Words08[1],
		(mech, value) => mech.Words08[1] = value);

	/// <summary>The starting condition of a HERC.</summary>
	public static MsnField MechStartingCondition { get; } = Mech(Es1Mech.StartingConditionWord, mech => mech.StartingCondition,
		(mech, value) => mech.StartingCondition = value);

	/// <summary>The starting condition of a structure.</summary>
	public static MsnField StructureStartingCondition { get; } = Base(Es1Base.StartingConditionWord, structure => structure.StartingCondition,
		(structure, value) => structure.StartingCondition = value);

	/// <summary>A group's point.</summary>
	public static MsnField GroupPosition { get; } = Group(Es1Group.PointRefWord, group => group.PointRef,
		(group, value) => group.PointRef = value);

	/// <summary>A group's heading.</summary>
	public static MsnField GroupHeading { get; } = Group(Es1Group.HeadingRefWord, group => group.HeadingRef,
		(group, value) => group.HeadingRef = value);

	/// <summary>A group's route.</summary>
	public static MsnField GroupRoute { get; } = Group(Es1Group.RouteRefWord, group => group.WaypointGroupRef,
		(group, value) => group.WaypointGroupRef = value);

	/// <summary>A group's side.</summary>
	public static MsnField GroupSide { get; } = Group(Es1Group.SideWord, group => group.Side, (group, value) => group.Side = value);

	/// <summary>A group's formation.</summary>
	public static MsnField GroupFormation { get; } = Group(Es1Group.FormationWord, group => group.Formation,
		(group, value) => group.Formation = value);

	/// <summary>A group's order (<see cref="Es1Group.Order"/>).</summary>
	public static MsnField GroupOrder { get; } = Group(Es1Group.OrderWord, group => group.Order, (group, value) => group.Order = value);

	/// <summary>The kind of a group's target (<see cref="Es1Group.TargetKind"/>).</summary>
	public static MsnField GroupTargetKind { get; } = Group(Es1Group.TargetKindWord, group => group.TargetKind,
		(group, value) => group.TargetKind = value);

	/// <summary>A group's target, a record of the row its kind names.</summary>
	public static MsnField GroupTarget { get; } = Group(Es1Group.TargetRefWord, group => group.TargetRef, (group, value) => group.TargetRef = value);

	/// <summary>The action a group waits on (docs/es1/simulation/mission-groups.md#the-group-record).</summary>
	public static MsnField GroupWaitsOn { get; } = Group(Es1Group.ActionRefWord, group => group.ActionRef,
		(group, value) => group.ActionRef = value);

	/// <summary>A member slot of a group.</summary>
	/// <param name="slot">The member slot, below 8.</param>
	public static MsnField GroupMember(int slot) => Group(Es1Group.MemberRefsWord + slot, group => group.MemberRefs[slot],
		(group, value) => group.MemberRefs[slot] = value);

	/// <summary>An action's type.</summary>
	public static MsnField ActionType { get; } = Action(Es1Action.TypeWord, action => action.Type, (action, value) => action.Type = value);

	/// <summary>An action's verb.</summary>
	public static MsnField ActionVerb { get; } = Action(Es1Action.VerbWord, action => action.Verb, (action, value) => action.Verb = value);

	/// <summary>
	/// The campaign variable a record changes, and the operation: an action's when it activates, and a HERC's, flyer's, structure's
	/// or group's when it goes out of the fight (docs/es1/simulation/mission-groups.md#going-out-of-the-fight).
	/// </summary>
	/// <param name="row">Row 10, 12 to 14 or 16.</param>
	public static (MsnField Variable, MsnField Operation) VariableWrite(int row) => row switch {
		MissionSchema.ActionRow => (Action(Es1Action.FlagWord, action => action.Flag, (action, value) => action.Flag = value),
			Action(Es1Action.OperationWord, action => action.Operation, (action, value) => action.Operation = value)),
		MissionSchema.MechRow => (Mech(Es1Mech.OutOfActionFlagWord, mech => mech.OutOfActionFlag, (mech, value) => mech.OutOfActionFlag = value),
			Mech(Es1Mech.OutOfActionOperationWord, mech => mech.OutOfActionOperation, (mech, value) => mech.OutOfActionOperation = value)),
		MissionSchema.FlyerRow => (Flyer(Es1Flyer.OutOfActionFlagWord, flyer => flyer.OutOfActionFlag, (flyer, value) => flyer.OutOfActionFlag = value),
			Flyer(Es1Flyer.OutOfActionOperationWord, flyer => flyer.OutOfActionOperation, (flyer, value) => flyer.OutOfActionOperation = value)),
		MissionSchema.StructureRow => (
			Base(Es1Base.OutOfActionFlagWord, structure => structure.OutOfActionFlag, (structure, value) => structure.OutOfActionFlag = value),
			Base(Es1Base.OutOfActionOperationWord, structure => structure.OutOfActionOperation, (structure, value) => structure.OutOfActionOperation = value)),
		MissionSchema.GroupRow => (Group(Es1Group.OutOfActionFlagWord, group => group.OutOfActionFlag, (group, value) => group.OutOfActionFlag = value),
			Group(Es1Group.OutOfActionOperationWord, group => group.OutOfActionOperation, (group, value) => group.OutOfActionOperation = value)),
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 10, 12 to 14 and 16 hold a write."),
	};

	/// <summary>A trigger area slot of an action.</summary>
	/// <param name="slot">The area slot, below 8.</param>
	public static MsnField ActionArea(int slot) => Action(Es1Action.AreaRefsWord + slot, action => action.AreaRefs[slot],
		(action, value) => action.AreaRefs[slot] = value);

	private static ArgumentOutOfRangeException NotARoster(int row) => new(nameof(row), row, "Rows 12 to 14 are the rosters.");

	private static MsnField Mech(int word, Func<Es1Mech, short> get, Action<Es1Mech, short> set) => Field(MissionSchema.MechRow, word, get, set);

	private static MsnField Flyer(int word, Func<Es1Flyer, short> get, Action<Es1Flyer, short> set) =>
		Field(MissionSchema.FlyerRow, word, get, set);

	private static MsnField Base(int word, Func<Es1Base, short> get, Action<Es1Base, short> set) =>
		Field(MissionSchema.StructureRow, word, get, set);

	private static MsnField Group(int word, Func<Es1Group, short> get, Action<Es1Group, short> set) =>
		Field(MissionSchema.GroupRow, word, get, set);

	private static MsnField Action(int word, Func<Es1Action, short> get, Action<Es1Action, short> set) =>
		Field(MissionSchema.ActionRow, word, get, set);

	private static MsnField Field<T>(int row, int word, Func<T, short> get, Action<T, short> set) where T : MapObject =>
		new(Es1MissionSchema.Instance, row, word, record => get((T)record), (record, value) => set((T)record, value));
}
