using HercWorks.Core.Data.File;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Dts;
using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Dbsim;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;

namespace Herculan.Es1.Sim;

/// <summary>
/// The simulation's world after the mission start: the mech pool in build order, the live object list, the groups and the
/// player's machine. <see cref="Spawn"/> is <c>DBSim_SpawnMissionObjects</c> (<c>ES1DBSIM 0001e638</c>), the second pass
/// (docs/es1/formats/script-dat.md#the-second-pass), and <see cref="LocalPlayer"/> the machine <c>Sim_StartMission</c>
/// takes for <c>LocalPlayerMech</c> (docs/es1/simulation/main-loop.md#the-mission-start--sim_startmission-0005a9dc).
///
/// <para><see cref="Es1Simulation"/> runs the tick on it.</para>
/// </summary>
public sealed class Es1World {
	/// <summary>The position sentinel a negative point ref gives, <c>000afa00</c>.</summary>
	public static readonly Vec3i PositionSentinel = new(0, 0, -1);

	/// <summary>The rotation sentinel a negative heading ref gives, <c>000afa10</c>.</summary>
	public static readonly (short X, short Y, short Z) RotationSentinel = (Es1Mech.RotationSentinel, Es1Mech.RotationSentinel, 0);

	/// <summary><c>Mission_StatusRaised</c>'s value at the second pass's start.</summary>
	public const short StatusRaisedAtStart = -1;

	private readonly Dictionary<short, Es1MechType?> _types;

	private Es1World(Es1MissionScript script, Dictionary<short, Es1MechType?> types) {
		Script = script;
		_types = types;
		Globals.MechPool = MechPool;
	}

	/// <summary>The first pass this world was built from.</summary>
	public Es1MissionScript Script { get; }

	/// <summary><c>g_MechPool</c>'s machines in the order they were built, which <c>Pool_Nth</c> counts.</summary>
	public List<Es1Mech> MechPool { get; } = new();

	/// <summary>The globals the machines' ticks read: the clock, the generator, the live objects and the shapes they walk into.</summary>
	public Es1SimGlobals Globals { get; } = new();

	/// <inheritdoc cref="Es1SimGlobals.LiveObjects"/>
	public List<IEs1SimObject> LiveObjects => Globals.LiveObjects;

	/// <summary><c>MissionGroups</c> (<c>000bc476</c>).</summary>
	public List<Es1MissionGroup> Groups { get; } = new();

	/// <summary><c>PlayerMech</c> (<c>000bc42a</c>), the machine of <c>data\player.mec</c>'s player entry.</summary>
	public Es1Mech? PlayerMech { get; private set; }

	/// <summary>The types loaded for the live slots, by type number; null for a type whose files are missing.</summary>
	public IReadOnlyDictionary<short, Es1MechType?> Types => _types;

	/// <summary>
	/// <c>LocalPlayerMech</c> (<c>000b5b86</c>): the last machine of <c>g_MechPool</c> whose <c>+0x9d</c> is set, or null.
	/// </summary>
	public Es1Mech? LocalPlayer => MechPool.LastOrDefault(mech => mech.IsPlayer);

	/// <summary>
	/// The first pass's type registration for the mechs (<c>MechTypeSlot_Allocate</c>, then <c>Mechs_InitAllTypes</c>) and
	/// the second pass. A type whose files are missing builds no machine; the original asserts.
	/// </summary>
	/// <param name="script">The mission's script.</param>
	/// <param name="content">The volumes the types' files are read from.</param>
	/// <param name="formations">The HERCs' formations.</param>
	/// <param name="flyerFormations"><c>dat\FFORMS</c>, which <c>Flyer_LoadResources</c> (<c>0001c558</c>) loads at phase 2.</param>
	public static Es1World Spawn(Es1MissionScript script, GameContent content, Es1MechFormations formations,
			Es1FlyerFormations flyerFormations) {
		var build = script.Files.Build;
		var names = new NameListTransformer().Parse(content.ReadRequired("nam", "MECHS.NAM"))
			?? throw new InvalidDataException("nam\\MECHS.NAM does not read.");
		var types = new Dictionary<short, Es1MechType?>();
		for (short slot = 0; slot < script.MechTypeSlots.Count; slot++) {
			short type = script.MechTypeSlots[slot];
			types[type] = Es1MechType.Load(content, names, type, slot, build.IsExpansion);
		}

		// FlyerTypes_LoadAll (0001c770), after Mechs_InitAllTypes, for the types the first pass registered.
		script.FlyerTypes.LoadAll(content);

		var weapons = LoadWeapons(content, build);

		// WeaponModels_LoadShapeChunks (0000bc60): dts\mechwpns's chunks, which exist while the HERCs are built. Each
		// mount reads its model from its chunk afresh, so the move to its mount point lands in its copy alone.
		var weaponModels = content.Read("dts", "MECHWPNS.DTS") is { } modelBytes
			? new WeaponModelChunks(modelBytes)
			: new WeaponModelChunks([]);

		var world = new Es1World(script, types);
		// Before anything is built: Es1BasePool.Construct builds the expansion's structure types only on its build.
		world.Globals.Build = build;
		// The rounds' phase-2 loads (docs/es1/simulation/projectiles.md#the-projectile-pool).
		world.Globals.Projectiles = Projectiles.Es1ProjectilePool.Load(content, weapons, build.IsExpansion);
		// The impact effects' phase-2 load (docs/es1/formats/explos-dat.md#the-load).
		world.Globals.Explosions = Effects.Es1ExplosionPool.Load(content, world.Globals.EffectLights, world.Globals.FlatObjects,
			build.IsExpansion);
		// The wreckage's and the smoke's phase-2 loads (docs/es1/formats/debris-dat.md#the-load,
		// docs/es1/simulation/destruction-effects.md#resources--smoke_loadresources-000066ec).
		world.Globals.Debris = Effects.Es1DebrisPool.Load(content);
		world.Globals.Smoke = Effects.Es1SmokePool.Load(content);
		// The expansion's Meteor_LoadResources (docs/es1/simulation/mission-groups.md#the-expansions-arrivals).
		if (build.IsExpansion) {
			world.Globals.DropPods = Effects.Es1DropPodPool.Load(content);
		}

		world.Globals.HeaderWord3 = script.Header[3];
		world.Globals.HeaderWord4 = script.Header[4];
		world.Globals.MissionBox = script.Box;
		world.Globals.MissionModeFlag = script.Header[2];
		world.Globals.UnlimitedAmmoFlag = script.Header[5];
		world.Globals.HeaderWord6 = script.Header[6];
		world.Globals.HeaderWord7 = script.Header[7];
		world.Globals.HeaderWord8 = script.Header[8];
		world.Globals.MissionVars = script.Flags;
		world.Globals.MissionActions = script.Actions;
		world.Globals.MechFormations = formations;
		world.Globals.FlyerFormations = flyerFormations;
		// g_FlyerPool, made to the live flyer count by the first pass.
		world.Globals.Flyers.Capacity = script.Flyers.LiveCount;
		// Base_LoadResources' phase-2 load (docs/es1/formats/bases-dat.md#the-load), then the first pass's shapes and pool
		// for the bases (docs/es1/formats/script-dat.md#reading).
		var baseTypes = Es1BaseTypes.Load(content, build.IsExpansion);
		world.Globals.Structures.Types = baseTypes;
		// The expansion's Base_LoadResources also reads dat\lc_wpns, which the landing craft fire by.
		if (build.IsExpansion) {
			world.Globals.Structures.LandingCraftArmament = Es1LandingCraftArmament.Load(content, weapons.Templates);
		}

		for (int slot = 0; slot < script.Files.Script.Bases.Length && slot < Es1MissionScript.BaseSlots; slot++) {
			if (script.Bases.Live[slot]) {
				baseTypes.LoadShape((sbyte)script.BaseGroupBytes[slot], script.Bases.Types[slot]);
			}
		}

		world.Globals.Structures.Capacity = script.Bases.LiveCount;
		world.SpawnObjects(content, weapons, weaponModels, formations);
		// Sim_StartMission's step 7, after the second pass: every effect and every debris piece the spawn made deleted.
		world.Globals.Explosions.DeleteAll();
		world.Globals.Debris.DeleteAll();
		return world;
	}

	/// <summary>
	/// <c>Weapons_LoadResourceTables</c>' two tables (docs/es1/formats/weapons-dat-sim.md#the-load): the base game's
	/// <c>dat\weapons</c> of 17 templates and 19 projectile records; the expansion's ES2-layout <c>dat\weapons</c> and
	/// <c>dat\proj</c>, each behind its count (docs/es1/formats/weapons-dat-sim.md#the-expansions-load).
	/// </summary>
	/// <param name="content">The simulator's volumes.</param>
	/// <param name="build">The build the install runs.</param>
	private static Es1Weapons LoadWeapons(GameContent content, Install.Es1Build build) {
		if (!build.IsExpansion) {
			return new Es1WeaponsSimTransformer().Parse(content.ReadRequired("dat", "WEAPONS.DAT"))
				?? throw new InvalidDataException("dat\\WEAPONS.DAT does not read.");
		}

		var templates = new WeaponsSimTransformer().Parse(content.ReadRequired("dat", "WEAPONS.DAT"))
			?? throw new InvalidDataException("dat\\WEAPONS.DAT does not read.");
		var records = new ProjectileDataTransformer().Parse(content.ReadRequired("dat", "PROJ.DAT"))
			?? throw new InvalidDataException("dat\\PROJ.DAT does not read.");
		return new Es1Weapons { Templates = templates.Templates ?? [], Projectiles = records.Data ?? [] };
	}

	/// <summary>
	/// The top-level chunks of <c>dts\mechwpns</c>, by the offset each starts at, which <c>WeaponMount_ShapeForMountingCode</c>
	/// loads a mount's model from (docs/es1/simulation/weapon-mounts.md#the-weapon-models).
	/// </summary>
	private sealed class WeaponModelChunks {
		private readonly byte[] _bytes;
		private readonly List<int> _starts = new();

		public WeaponModelChunks(byte[] bytes) {
			_bytes = bytes;
			var reader = new DTSModelTransformer();
			int index = 0;
			while (index < bytes.Length) {
				int start = index;
				if (reader.ReadOneObject(bytes, ref index) != null) {
					_starts.Add(start);
				}
			}
		}

		/// <summary>A fresh read of a chunk, or null past the chunks.</summary>
		/// <param name="index">The chunk's index.</param>
		public TSObject? Read(int index) {
			if (index < 0 || index >= _starts.Count) {
				return null;
			}

			int at = _starts[index];
			return new DTSModelTransformer().ReadOneObject(_bytes, ref at);
		}
	}

	private void SpawnObjects(GameContent content, Es1Weapons weapons, WeaponModelChunks weaponModels,
			Es1MechFormations formations) {
		Globals.MissionStatusRaised = StatusRaisedAtStart;
		var dat = Script.Files.Script;
		var entries = Script.Player.Entries;

		// WeaponMount_ShapeForMountingCode (0000bd70): chunk template[0x22 + code × 2].
		TSObject? ModelFor(Weapons.WeaponMountTemplate template, int code) => weaponModels.Read(template.ModelShapeIndex(code));

		// Block 6, then the squad.
		int slots = dat.Mechs.Length + entries.Length;
		for (int slot = 0; slot < slots; slot++) {
			if (!Script.Mechs.Live[slot] || _types.GetValueOrDefault(Script.Mechs.Types[slot]) is not { } type) {
				continue;
			}

			var mech = new Es1Mech(type, Globals.DwellJitter, Globals.FlatObjects);
			MechPool.Add(mech);
			Globals.AddLiveObject(mech);

			if (slot < dat.Mechs.Length) {
				SpawnRecordMech(mech, dat.Mechs[slot], weapons, ModelFor);
			} else {
				int k = slot - dat.Mechs.Length;
				SpawnSquadMech(mech, k, weapons, ModelFor);
			}
		}

		// Block 7, the flyers. Retail reads a full pool's null unchecked, which the pool made to the live count never gives.
		// A type whose files are missing builds no flyer; the original asserts.
		for (int slot = 0; slot < dat.Flyers.Length && slot < Script.Flyers.Live.Length; slot++) {
			if (!Script.Flyers.Live[slot] || Script.FlyerTypes[Script.Flyers.Types[slot]] is not { } flyerType
					|| Globals.Flyers.Construct(flyerType, Globals) is not { } flyer) {
				continue;
			}

			var record = dat.Flyers[slot];
			flyer.Position = record.PointRef >= 0 && record.PointRef < Script.Points.Length
				? Script.Points[record.PointRef]
				: PositionSentinel;
			flyer.Rotation = record.HeadingRef >= 0 && record.HeadingRef < Script.Headings.Length
				? ((short)0, (short)0, Script.Headings[record.HeadingRef])
				: RotationSentinel;
			flyer.RotationWord = 0;
			flyer.Actions = (ActionAt(record.ActionRef3A), ActionAt(record.ActionRef3C));
			flyer.Word174 = (record.Word36, record.Word38);
		}

		// Block 8, the structures. Retail writes through Base_Construct's answer with no null test; one the pool or the
		// type's files gave none is passed over here.
		for (int slot = 0; slot < dat.Bases.Length && slot < Script.Bases.Live.Length; slot++) {
			var record = dat.Bases[slot];
			if (!Script.Bases.Live[slot]
					|| Globals.Structures.Construct((sbyte)Script.BaseGroupBytes[slot], record, Globals) is not { } structure) {
				continue;
			}

			structure.Position = record.PointRef >= 0 && record.PointRef < Script.Points.Length
				? Script.Points[record.PointRef]
				: PositionSentinel;
			structure.Rotation = record.HeadingRef >= 0 && record.HeadingRef < Script.Headings.Length
				? ((short)0, (short)0, Script.Headings[record.HeadingRef])
				: RotationSentinel;
			structure.RotationWord = 0;
			structure.Actions = (ActionAt(record.ActionRef12), ActionAt(record.ActionRef14));
			structure.Word174 = (record.Word0E, record.Word10);
		}


		// Block 9. A group's target is a pointer into the array the first pass allocated, so a target group later in the
		// array is the record that group's turn fills.
		for (int i = 0; i < dat.Groups.Length; i++) {
			Groups.Add(BuildGroupRecord(i, dat.Groups[i], formations));
		}

		for (int i = 0; i < dat.Groups.Length; i++) {
			var record = dat.Groups[i];
			Groups[i].Target = record.Ref4ERow switch {
				0 => record.Ref4E >= 0 && record.Ref4E < Groups.Count ? Groups[record.Ref4E] : null,
				1 => MechTarget(Groups[i], record),
				2 when record.Ref4E >= 0 => Globals.Flyers.Nth(MapEntry(Script.Flyers, record.Ref4E)),
				3 when record.Ref4E >= 0 => Globals.Structures.Nth(MapEntry(Script.Bases, record.Ref4E)),
				_ => null,
			};
		}

		// The spawn places no shadow: Mech_PlaceLegsOnGround's callers are the move and the ram's tick
		// (docs/es1/simulation/mech-locomotion.md#shadows-and-footfalls--mech_placelegsonground-000144dc), so the shadows
		// stay at their build depth until the machine's first move, as retail's do.
	}

	/// <summary>
	/// Whether a flyer group whose target is one of the squad's own mech slots gets the squad's machine where retail's
	/// target is on the flyers' own side. Off, retail's: the target is the first machine built
	/// (docs/es1/formats/script-dat.md#a-target-that-is-one-of-the-squads-hercs), and flyers never attack one of their own
	/// side. Flyers it gives one of the squad's allies attack that and keep it, as in <c>B0_C6_4A</c>, where the squad
	/// guards the same machine; HERC groups keep retail's. <b>This engine's own</b>, from
	/// <see cref="Settings.Es1TweakSettingDefinitions.FixFlyerTargets"/>.
	/// </summary>
	public static bool FlyersFindSquadTargets =>
		Engine.Settings.TweakSettings.Current.GetSettingValue(Settings.Es1TweakSettingDefinitions.FixFlyerTargets);

	/// <summary>The machine a group's kind-1 target ref stands for, retail's but for <see cref="FlyersFindSquadTargets"/>.</summary>
	/// <param name="group">The group, its members and every other group's attached.</param>
	/// <param name="record">The group's block-9 record.</param>
	private Es1Mech? MechTarget(Es1MissionGroup group, Es1ScriptGroup record) {
		var target = PoolNth(MapEntry(Script.Mechs, record.Ref4E));
		return FlyersFindSquadTargets && record.MemberKind == 1 && target?.Group?.Side == group.Side
			? SquadTarget(record.Ref4E) ?? target
			: target;
	}

	/// <summary>
	/// The squad's machine for a mech slot the first group lists and no other group makes live, or null for any other
	/// slot. A place the squad does not fill gives its first machine.
	/// </summary>
	/// <param name="slot">The mech slot.</param>
	private Es1Mech? SquadTarget(short slot) {
		if (slot < 0 || Script.Files.Script.Groups is not [var squad, ..] || slot >= Es1MissionScript.MechSlots || Script.Mechs.Live[slot]) {
			return null;
		}

		int place = Array.IndexOf(squad.MemberRefs, slot);
		if (place < 0) {
			return null;
		}

		int entry = place < Script.Player.Entries.Length ? place : 0;
		return PoolNth(MapEntry(Script.Mechs, Script.Files.Script.Mechs.Length + entry));
	}

	/// <summary>A block-6 record's machine: its point and heading, its two words, its loadout and its actions.</summary>
	private void SpawnRecordMech(Es1Mech mech, Es1ScriptMech record, Es1Weapons weapons,
			Func<Weapons.WeaponMountTemplate, int, TSObject?> modelFor) {
		if (record.PointRef >= 0 && record.PointRef < Script.Points.Length) {
			var point = Script.Points[record.PointRef];
			mech.Position = new Vec3i(point.X, point.Y, point.Z + mech.Type.Chassis.RideHeight);
		} else {
			mech.Position = PositionSentinel;
		}

		mech.Rotation = record.HeadingRef >= 0 && record.HeadingRef < Script.Headings.Length
			? ((short)0, (short)0, Script.Headings[record.HeadingRef])
			: RotationSentinel;

		mech.RadarSetting = record.Words08[0] != 0;
		if (record.Words08[1] >= 0) {
			mech.CruiseSpeed = record.Words08[1];
		}

		// The record's 49 words, which the loadout's slot index reads unchecked: the fit at 0x2a, the ammunition at 0x46.
		short[] words = [.. record.Words08, record.Type, .. record.Words32, record.PointRef, record.HeadingRef, record.Word4A,
			record.Word4C, .. record.Words4E, record.Word62, record.ActionRef64, record.ActionRef66, record.Word68];
		mech.ConfigureLoadout(slot => WordAt(words, 21 + slot), slot => WordAt(words, 35 + slot), weapons, modelFor,
			Script.Files.Build.IsExpansion);

		mech.Word174 = (record.Word4A, record.Word4C);
		mech.Actions = (ActionAt(record.ActionRef64), ActionAt(record.ActionRef66));

		Es1MechDamage.ApplyStartingCondition(mech, record.Word68, Globals);
	}

	/// <summary>
	/// A <c>data\player.mec</c> entry's machine: both sentinels, the entry's loadout, its pilot word, and for the player's
	/// entry <c>PlayerMech</c> and <c>+0x9d</c>.
	/// </summary>
	private void SpawnSquadMech(Es1Mech mech, int entry, Es1Weapons weapons,
			Func<Weapons.WeaponMountTemplate, int, TSObject?> modelFor) {
		// Right after the constructor, before the sentinels and the loadout, so the loadout builds the player's machine the
		// local mount manager (docs/es1/formats/script-dat.md#the-second-pass).
		if (entry == Script.Player.PlayerEntry) {
			PlayerMech = mech;
			mech.IsPlayer = true;
		}

		mech.Position = PositionSentinel;
		mech.Rotation = RotationSentinel;
		var source = Script.Player.Entries[entry];

		// The entry's 0x7e-byte record as the first pass read it, which the loadout's slot index reads unchecked: the
		// weapons at +8, the mount words at +0x20.
		var herc = source.Herc;
		var record = new short[0x7e / 2];
		record[0] = source.Word1;
		record[1] = source.Word2;
		if (herc != null) {
			record[2] = herc.Chassis;
			record[3] = (short)herc.Weapons.Length;
			herc.Weapons.Take(12).ToArray().CopyTo(record, 4);
			herc.MountWords.Take(13).ToArray().CopyTo(record, 16);
			record[29] = herc.Word;
			herc.Status.CopyTo(record, 30);
		}

		mech.ConfigureLoadout(slot => WordAt(record, 4 + slot), slot => WordAt(record, 16 + slot), weapons, modelFor,
			Script.Files.Build.IsExpansion);

		// Mech_ApplySquadCondition (000107f0) with the entry's +0x6a, +0x56 and +0x3c, the hardpoints', internals' and
		// externals' conditions.
		mech.Damage?.ApplySquadCondition(record[(0x6a / 2)..(0x7e / 2)], record[(0x56 / 2)..(0x6a / 2)], record[(0x3c / 2)..(0x56 / 2)]);
		mech.PilotWord = source.Word1;
	}

	/// <summary>A word of a record by an index the original does not bound; past the record, 0 here.</summary>
	private static short WordAt(short[] words, int index) => index >= 0 && index < words.Length ? words[index] : (short)0;

	private Es1Action? ActionAt(short index) =>
		index >= 0 && index < Script.Actions.Length ? Script.Actions[index] : null;

	/// <summary>
	/// <c>DBSim_BuildGroupRecord</c> (<c>0001cff4</c>) for one block-9 record, and each member attached
	/// (docs/es1/simulation/mission-groups.md#the-group-record).
	/// </summary>
	/// <param name="index">The block-9 record's index.</param>
	/// <param name="record">The record.</param>
	/// <param name="formations">The mech formations.</param>
	private Es1MissionGroup BuildGroupRecord(int index, Es1ScriptGroup record, Es1MechFormations formations) {
		var routeRefs = record.WaypointGroupRef >= 0 && record.WaypointGroupRef < Script.Routes.Length
			? Script.Routes[record.WaypointGroupRef]
			: null;
		var route = routeRefs?.Select(PointAt).ToArray();
		short order = index == 0 && record.Word32 == Es1MissionGroup.TravellingOrder ? Es1MissionGroup.SquadPatrolOrder : record.Word32;
		var group = new Es1MissionGroup {
			MemberKind = record.MemberKind,
			Formation = record.Word30,
			Order = order,
			Route = route,
			RoutePointRefs = routeRefs,
			Heading = Es1MissionGroup.HeadingFor(record, Script, route),
			Side = unchecked((byte)record.Word4A),
			Action = ActionAt(record.ActionRef),
			TargetKind = record.Ref4ERow,
			Point = record.PointRef >= 0 && record.PointRef < Script.Points.Length ? Script.Points[record.PointRef] : null,
			OutOfAction = (record.Word54, record.Word56),
		};

		// The member refs through the slot-to-pool map their kind selects; the first record's are the squad's machines.
		var refs = new int[record.MemberRefs.Length];
		for (int k = 0; k < refs.Length; k++) {
			refs[k] = index == 0
				? k < Script.Player.Entries.Length ? MapEntry(Script.Mechs, Script.Files.Script.Mechs.Length + k) : -1
				: record.MemberRefs[k] < 0 ? -1 : MapEntry(RosterOf(record.MemberKind), record.MemberRefs[k]);
		}

		for (int k = 0; k < refs.Length; k++) {
			if (refs[k] < 0) {
				continue;
			}

			object? member = record.MemberKind switch {
				0 => PoolNth(refs[k]),
				1 => Globals.Flyers.Nth(refs[k]),
				2 => Globals.Structures.Nth(refs[k]),
				_ => null,
			};
			group.Members.Add(member);
			if (member is Es1Mech mech) {
				Es1Formation.Attach(mech, k, group, formations);
			} else if (member is Es1Flyer flyer) {
				Es1FlyerGroups.Attach(flyer, k, group, Globals.FlyerFormations);
			} else if (member is Es1Base structure && Globals.Structures.Types is { } baseTypes) {
				Es1BaseGroups.Attach(structure, k, group, baseTypes.Formations);
			}
		}

		return group;
	}

	private Es1Roster? RosterOf(short kind) => kind switch {
		0 => Script.Mechs,
		1 => Script.Flyers,
		2 => Script.Bases,
		_ => null,
	};

	private static int MapEntry(Es1Roster? roster, int slot) =>
		roster != null && slot >= 0 && slot < roster.Map.Length ? roster.Map[slot] : -1;

	/// <summary><c>Pool_Nth</c> (<c>00063a78</c>) on <c>g_MechPool</c>: the <i>n</i>-th machine built, or null when the walk ends first.</summary>
	/// <param name="n">The index, counted from 0.</param>
	private Es1Mech? PoolNth(int n) => n >= 0 && n < MechPool.Count ? MechPool[n] : null;

	private Vec3i PointAt(int index) => index >= 0 && index < Script.Points.Length ? Script.Points[index] : Vec3i.Zero;
}
