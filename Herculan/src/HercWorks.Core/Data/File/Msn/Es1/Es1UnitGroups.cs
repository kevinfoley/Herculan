namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// Adds HERCs, flyers and structures outside the player's squad to an <see cref="Es1MissionDocument"/>, as record edits: a unit in
/// a new group of its own, or a unit joining a group of its kind. Each new record is unconditioned, picks from no random table and
/// takes a new GUID.
///
/// <para>The records take the values most retail records of their kind carry, counted over the base game's <c>.MSN</c> files with no
/// condition applied: 541 groups of HERCs outside the squad, 323 of flyers and 192 of structures, 12170 HERCs, templates
/// included, 375 flyers and 754 structures. Each count is beside its constant.</para>
///
/// <para>A new group of HERCs or flyers stands on a route of one waypoint where it was put, as most name a route and no point.
/// A structure's group stands on a point of its own, with no route and no order (137 of 192). None names a heading (956 of 1056),
/// so the simulator faces it to 0 (docs/es1/formats/script-dat.md#the-second-pass).</para>
/// </summary>
public static class Es1UnitGroups {
	// The orders a new group gets, words of docs/es1/simulation/mech-ai.md#choosing-a-state--mech_aiselectbehaviour-0001892c
	// and its counterpart for flyers.
	private const short SearchDestroy = 1, Patrol = 8;

	// A target's kind that names a group (Es1Group.Ref4ERow).
	private const short GroupTarget = 0;

	private const short CybridSide = 1;

	/// <summary>
	/// The weapon fit and ammunition types most records of each chassis carry, the first in mission and record order where several
	/// are as common, which is this editor's choice. Chassis 0 to 15 are counted in the base game's missions, and 16 to 18, which
	/// only the Expansion Pack has, in its own.
	/// </summary>
	private static readonly (short[] Weapons, short[] Ammunition)[] Fits = [
		(Fit(0, 6, 9), Ammunition(5, 5, 1)),
		(Fit(0, 0, 17), Ammunition()),
		(Fit(6, 0, 17, 17), Ammunition()),
		(Fit(7, 1, 4, 7, 7), Ammunition()),
		(Fit(0, 0, 6, 9, 17, 17), Ammunition(5, 5, 5, 1)),
		(Fit(0, 0, 6, 9, 17, 17, 17), Ammunition(5, 5, 5, 1)),
		(Fit(0, 0, 6, 10, 17, 17, 1, 0), Ammunition(5, 5, 5, 1)),
		(Fit(1, 1, 4, 3, 9, 1, 7, 17, 17), Ammunition(5, 5, 5, 5, 1)),
		(Fit(0, 6, 9), Ammunition(5, 5, 1)),
		(Fit(0, 0, 17), Ammunition()),
		(Fit(0, 0, 6, 9, 17, 17), Ammunition(5, 5, 5, 1)),
		(Fit(6, 0, 17, 17), Ammunition()),
		(Fit(0, 0, 6, 9, 17, 17, 17), Ammunition(5, 5, 5, 1)),
		(Fit(0, 0, 6, 10, 17, 17, 1, 0), Ammunition(5, 5, 5, 1)),
		(Fit(14), Ammunition()),
		(Fit(), Ammunition()),
		(Fit(20, 20, 18, 18, 2, 2, 11, 11, 2), Ammunition(5, 5, 5, 5, 5, 5, 1, 1)),
		(Fit(8, 20, 8, 19, 11, 2, 2, 2), Ammunition(5, 5, 5, 5, 1)),
		(Fit(8, 20, 8, 19, 11, 2, 2, 2), Ammunition(5, 5, 5, 5, 1)),
	];

	/// <summary>The weapons and ammunition types a new HERC of a chassis gets, copies of the most common.</summary>
	/// <param name="type">The type, one <see cref="Knows"/> has a record for.</param>
	public static (short[] Weapons, short[] Ammunition) NewFit(int type) => ([.. Fits[type].Weapons], [.. Fits[type].Ammunition]);

	/// <summary>
	/// Whether a chassis is a Cybrid's: every one but the eight the base game's player pilots, 0 to 7, and the Expansion Pack's
	/// <c>APOCA</c>, 16.
	/// </summary>
	/// <param name="type">The <c>nam\MECHS.NAM</c> type.</param>
	public static bool IsCybrid(int type) => type is >= 8 and not 16;

	/// <summary>Whether <see cref="Create"/> and <see cref="Join"/> have a record for a type: any but a chassis with no fit counted.</summary>
	/// <param name="row">The roster row.</param>
	/// <param name="type">The type.</param>
	public static bool Knows(int row, int type) => type >= 0 && (row != MissionSchema.MechRow || type < Fits.Length);

	/// <summary>
	/// A new unit's record, which names no point or heading of its own (12008 of the HERCs, 370 of the flyers), fires no trigger
	/// and writes no campaign variable.
	/// </summary>
	/// <param name="row">The roster row.</param>
	/// <param name="type">The type, one <see cref="Knows"/> has a record for.</param>
	public static MapObject Unit(int row, short type) => row switch {
		// The radar on and the default cruise speed in words 0x08 (9949), 2 in 0x62 (every one), undamaged (12097).
		MissionSchema.MechRow => new Es1Mech {
			GUID = -1, ConditionRef = -1, RandomTableKey = -1, Word06 = -1, Words08 = Words(20, 1), Type = type,
			Words32 = (short[])Fits[type].Weapons.Clone(), PointRef = -1, HeadingRef = -1, Word4A = -1, Word4C = -1,
			Words4E = (short[])Fits[type].Ammunition.Clone(), Word62 = 2, ActionRef64 = -1, ActionRef66 = -1, Word68 = 100,
		},
		// Words 0x08 all 0 (192, against 183 that start with 1), 100 in 0x3E (every one).
		MissionSchema.FlyerRow => new Es1Flyer {
			GUID = -1, ConditionRef = -1, RandomTableKey = -1, Word06 = -1, Words08 = new short[20], PointRef = -1, HeadingRef = -1,
			Type = type, Word36 = -1, Word38 = -1, ActionRef3A = -1, ActionRef3C = -1, Word3E = 100,
		},
		// Undamaged (738).
		MissionSchema.StructureRow => new Es1Base {
			GUID = -1, ConditionRef = -1, RandomTableKey = -1, Word06 = -1, Type = type, PointRef = -1, HeadingRef = -1,
			Word0E = -1, Word10 = -1, ActionRef12 = -1, ActionRef14 = -1, Word16 = 100,
		},
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Not a roster row."),
	};

	/// <summary>
	/// The simulator's slots a roster takes, every version of the mission's records counted at once. The squad's machines take slots
	/// after the records', and are counted as the eight a group holds.
	/// </summary>
	/// <param name="layout">The mission layout.</param>
	/// <param name="row">The roster row.</param>
	public static int Slots(Es1MissionLayout layout, int row) =>
		layout.Entries(row).Count + (row == MissionSchema.MechRow ? layout.Schema.MembersPerGroup : 0);

	/// <summary>The slots the simulator has for a roster.</summary>
	/// <param name="row">The roster row.</param>
	public static int Cap(int row) => row switch {
		MissionSchema.MechRow => Es1ScriptDat.MechSlots,
		MissionSchema.FlyerRow => Es1ScriptDat.FlyerSlots,
		_ => Es1ScriptDat.BaseSlots,
	};

	/// <summary>Why no unit can be added to a roster, or null when one can: it would pass the simulator's slots (<see cref="Slots"/>).</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row.</param>
	public static string? WhyNoAdd(Es1MissionDocument document, int row) =>
		Slots(document.Layout, row) >= Cap(row) ? $"At maximum {RosterLimits.Noun(row)} limit ({Cap(row)})." : null;

	/// <summary>Adds a unit in a new group of its own, as one <see cref="MissionDocument.Change"/>.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row.</param>
	/// <param name="type">The unit's type.</param>
	/// <param name="side">The side: 0 human, 1 Cybrid.</param>
	/// <param name="x">The X it is put at.</param>
	/// <param name="y">The Y it is put at.</param>
	/// <param name="unit">Receives the unit's GUID.</param>
	/// <exception cref="InvalidOperationException"><see cref="WhyNoAdd"/> refuses it, or the group would hunt the player's squad in a mission without one.</exception>
	public static MsnEdit Create(Es1MissionDocument document, int row, short type, short side, int x, int y, out short unit) {
		Require(WhyNoAdd(document, row));
		RequireSquad(document, row, side);
		short added = -1;
		var change = document.Change(() => {
			document.Append(row, Unit(row, type), out added);
			AppendGroup(document, row, added, side, (x, y, 0), heading: -1);
		});
		unit = added;
		return change;
	}

	/// <summary>
	/// Appends the group of one unit with its first order, inside the caller's <see cref="MissionDocument.Change"/>: a HERC or
	/// flyer on a route of one waypoint and a structure on a point of its own. Answers the group's GUID.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The unit's roster row.</param>
	/// <param name="unit">The unit's GUID.</param>
	/// <param name="side">The group's side.</param>
	/// <param name="at">Where it stands. A flyer's waypoint keeps its height, 0 being the default altitude.</param>
	/// <param name="heading">The heading it references, or <c>-1</c> for none.</param>
	/// <exception cref="InvalidOperationException">The group would hunt the player's squad in a mission without one.</exception>
	internal static short AppendGroup(Es1MissionDocument document, int row, short unit, short side, (int X, int Y, int Z) at, short heading) {
		RequireSquad(document, row, side);
		var group = Group(row, unit, side, document.Layout.Squad);
		group.HeadingRef = heading;
		if (row == MissionSchema.StructureRow) {
			group.PointRef = Point(document, at.X, at.Y);
		} else {
			group.WaypointGroupRef = RouteEditing.Append(document, [(at.X, at.Y)], closed: false);
			if (at.Z != 0) {
				document.SetPoint(document.Waypoints(group.WaypointGroupRef)[0], at.X, at.Y, at.Z);
			}
		}

		document.Append(MissionSchema.GroupRow, group, out short added);
		return added;
	}

	// A Cybrid group's first order is against the player's squad.
	private static void RequireSquad(Es1MissionDocument document, int row, short side) {
		if (document.Layout.Squad == -1 && row != MissionSchema.StructureRow && side == CybridSide) {
			throw new InvalidOperationException("The mission has no group 0, the player's squad, for the new group to hunt.");
		}
	}

	/// <summary>
	/// Why a unit cannot join a group, or null when it can: the group is the player's squad or of another kind, or no place its
	/// formation has is free in every version of the mission (docs/es1/formats/formations-dat.md#the-layouts).
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The unit's roster row.</param>
	/// <param name="group">The group's GUID.</param>
	public static string? WhyNoJoin(Es1MissionDocument document, int row, short group) {
		var (notKind, units) = row switch {
			MissionSchema.MechRow => ("It is not a HERC group.", "HERCs"),
			MissionSchema.FlyerRow => ("It is not a flyer group.", "flyers"),
			_ => ("It is not a group of structures.", "structures"),
		};
		if (group != -1 && group == document.Layout.Squad) {
			return "It is the player's squad.";
		}

		if (document.Layout.Entry<Es1Group>(group)?.Fields is not { } fields || document.Schema.MemberRow(fields) != row) {
			return notKind;
		}

		int places = Places(document, row);
		int slot = document.FreeMemberSlot(group);
		return slot < 0 || slot >= places ? $"Its formation has places for {places} {units}, and each is taken." : null;
	}

	/// <summary>
	/// How many members a formation of a kind places: <c>FFORMS.DAT</c> has three flyers beside the first, and the other two
	/// tables seven, a group's most (docs/es1/formats/formations-dat.md#the-layouts).
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The roster row.</param>
	public static int Places(Es1MissionDocument document, int row) => row == MissionSchema.FlyerRow ? 4 : document.Schema.MembersPerGroup;

	/// <summary>Why no unit can be put in a member slot of a group, or null when one can.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The unit's roster row.</param>
	/// <param name="group">The group's GUID.</param>
	/// <param name="slot">The member slot.</param>
	public static string? WhyNoFillSlot(Es1MissionDocument document, int row, short group, int slot) =>
		WhyNoAdd(document, row) ?? WhyNoJoin(document, row, group)
			?? (slot < 0 || slot >= Places(document, row) ? "Its formation has no such place."
				: !document.MemberSlotFree(group, slot) ? "The slot is taken." : null);

	/// <summary>
	/// Adds a unit in a chosen member slot of a group, as one <see cref="MissionDocument.Change"/>, with no point of its own, so
	/// it stands on the slot's place in the formation.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The unit's roster row.</param>
	/// <param name="group">The group's GUID.</param>
	/// <param name="slot">The member slot.</param>
	/// <param name="type">The unit's type.</param>
	/// <param name="unit">Receives the unit's GUID.</param>
	/// <exception cref="InvalidOperationException"><see cref="WhyNoFillSlot"/> refuses it.</exception>
	public static MsnEdit JoinSlot(Es1MissionDocument document, int row, short group, int slot, short type, out short unit) {
		Require(WhyNoFillSlot(document, row, group, slot));
		short added = -1;
		var change = document.Change(() => {
			document.Append(row, Unit(row, type), out added);
			document.SetField(Es1Field.GroupMember(slot), group, added);
		});
		unit = added;
		return change;
	}

	/// <summary>
	/// Adds a unit to a group in its first free place, as one <see cref="MissionDocument.Change"/>. A HERC or flyer stands in its
	/// formation, and a structure on a point of its own where it was put, as 327 of the 754 do.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The unit's roster row.</param>
	/// <param name="group">The group's GUID.</param>
	/// <param name="type">The unit's type.</param>
	/// <param name="x">The X a structure is put at.</param>
	/// <param name="y">The Y a structure is put at.</param>
	/// <param name="unit">Receives the unit's GUID.</param>
	/// <exception cref="InvalidOperationException"><see cref="WhyNoAdd"/> or <see cref="WhyNoJoin"/> refuses it.</exception>
	public static MsnEdit Join(Es1MissionDocument document, int row, short group, short type, int x, int y, out short unit) {
		Require(WhyNoAdd(document, row) ?? WhyNoJoin(document, row, group));
		int slot = document.FreeMemberSlot(group);
		short added = -1;
		var change = document.Change(() => {
			var record = Unit(row, type);
			if (record is Es1Base structure) {
				structure.PointRef = Point(document, x, y);
			}

			document.Append(row, record, out added);
			document.SetField(Es1Field.GroupMember(slot), group, added);
		});
		unit = added;
		return change;
	}

	/// <summary>
	/// Makes a unit another type, as one <see cref="MissionDocument.Change"/>. A HERC takes the weapon fit and ammunition a new
	/// one of the chassis gets, since a fit belongs to its chassis's hardpoints.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The unit's roster row.</param>
	/// <param name="unit">The unit's GUID.</param>
	/// <param name="type">The type, one <see cref="Knows"/> has a record for.</param>
	public static MsnEdit SetType(Es1MissionDocument document, int row, short unit, short type) => document.Change(() => {
		document.SetField(Es1Field.RosterType(row), unit, type);
		if (row == MissionSchema.MechRow) {
			var (weapons, ammunition) = Fits[type];
			for (int hardpoint = 0; hardpoint < weapons.Length; hardpoint++) {
				document.SetField(Es1Field.MechWeapon(hardpoint), unit, weapons[hardpoint]);
				document.SetField(Es1Field.MechAmmunition(hardpoint), unit, ammunition[hardpoint]);
			}
		}
	});

	/// <summary>
	/// The group of one new unit, with its first order. A Cybrid group is sent against the player's squad: HERCs search and destroy
	/// it, the most common order with a target (34 of 517), and flyers patrol with it as their target (148 of 323). A human group
	/// patrols with no target, which is this editor's choice: retail has 24 human HERC groups with no common order, and no human
	/// flyers.
	/// </summary>
	/// <param name="row">The unit's roster row.</param>
	/// <param name="unit">The unit's GUID.</param>
	/// <param name="side">The side.</param>
	/// <param name="squad">The player's squad's GUID.</param>
	private static Es1Group Group(int row, short unit, short side, short squad) {
		bool moves = row != MissionSchema.StructureRow, hunts = moves && side == CybridSide;
		var members = Words(8, unit, unset: -1);
		return new Es1Group {
			GUID = -1, ConditionRef = -1, Word04 = -1,
			// 1 and 19 zeros in 904 of 1056.
			Words06 = Words(20, 1),
			MemberKind = (short)(row - MissionSchema.MechRow),
			// A line abreast for Cybrid HERCs (308 of 517), 0 for the rest (16 of 24 human HERC groups, 265 of 323 of flyers, 122 of 192 of structures).
			Word30 = (short)(row == MissionSchema.MechRow && side == CybridSide ? 3 : 0),
			Word32 = !moves ? (short)-1 : row == MissionSchema.MechRow && hunts ? SearchDestroy : Patrol,
			PointRef = -1, HeadingRef = -1, WaypointGroupRef = -1, MemberRefs = members, Word4A = side,
			Ref4ERow = hunts ? GroupTarget : (short)-1, Ref4E = hunts ? squad : (short)-1,
			// It waits on nothing, writes no variable, and leaves 0x52 unset (1247 of 1292).
			ActionRef = -1, Word52 = -1, Word54 = -1, Word56 = -1,
		};
	}

	/// <summary>
	/// Gives a group a target, as one <see cref="MissionDocument.Change"/>. The load finds a target group only among the records
	/// read so far, so one that comes later in the file is named by a second record of the group's own GUID after it, as retail's
	/// <c>SM_SCR01</c> names its squad's (docs/es1/formats/msn-mission-file.md#groups).
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's GUID.</param>
	/// <param name="kind">The target's kind, or <c>-1</c> for no target.</param>
	/// <param name="target">The target's GUID, or <c>-1</c>.</param>
	public static MsnEdit SetTarget(Es1MissionDocument document, short group, short kind, short target) => document.Change(() => {
		document.SetField(Es1Field.GroupTargetKind, group, kind);
		document.SetField(Es1Field.GroupTarget, group, target);
		if (FindsTarget(document, group)) {
			return;
		}

		var entry = document.Layout.Entry<Es1Group>(group)!;
		document.UnsetBaseField(Es1Field.GroupTargetKind, group);
		document.UnsetBaseField(Es1Field.GroupTarget, group);
		document.Insert(MissionSchema.GroupRow, document.Mission.Groups.Length, new Es1Group {
			GUID = group, ConditionRef = ((Es1Group)document.RecordAt(entry.Base[0])!).ConditionRef, Word04 = -1, MemberKind = -1,
			Word30 = -1, Word32 = -1, PointRef = -1, HeadingRef = -1, WaypointGroupRef = -1, MemberRefs = Words(8, -1, unset: -1),
			Word4A = -1, Ref4ERow = kind, Ref4E = target, ActionRef = -1, Word52 = -1, Word54 = -1, Word56 = -1,
		});
	});

	/// <summary>
	/// Whether the load finds a group's target as the group's records name it (<see cref="SetTarget"/>): one record names both its
	/// kind and its GUID, and a target group does not come later in the file. True for a group without one.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="group">The group's GUID.</param>
	public static bool FindsTarget(Es1MissionDocument document, short group) {
		if (document.Layout.Entry<Es1Group>(group) is not { } entry || entry.Fields.Ref4E == -1) {
			return true;
		}

		var named = entry.Supplier(Es1Group.TargetRefWord).Record;
		return named == entry.Supplier(Es1Group.TargetKindWord).Record
			&& Es1MissionCheck.TargetInReach(document.Mission.Groups, named.Index, entry.Fields.Ref4ERow, entry.Fields.Ref4E);
	}

	// A new point on the ground, which is flat at 0.
	private static short Point(Es1MissionDocument document, int x, int y) {
		document.Append(MissionSchema.PointRow, new MapPoint22 { GUID = -1, ConditionRef = -1, RandomTableKey = -1, Unk06 = -1, X = x, Y = y, Z = 0 },
			out short point);
		return point;
	}

	private static void Require(string? refusal) {
		if (refusal != null) {
			throw new InvalidOperationException(refusal);
		}
	}

	private static short[] Words(int count, short first, short unset = 0) {
		var words = Enumerable.Repeat(unset, count).ToArray();
		words[0] = first;
		return words;
	}

	private static short[] Fit(params short[] weapons) => [.. weapons, .. Enumerable.Repeat((short)-1, 10 - weapons.Length)];

	private static short[] Ammunition(params short[] types) => [.. types, .. Enumerable.Repeat((short)5, 10 - types.Length)];
}
