using HercWorks.Core.Data.File;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Dts;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Dbsim;
using Herculan.Engine.Content;
using Herculan.Es1.Install;

namespace Herculan.Es1.Sim;

/// <summary>
/// What a unit is built from besides its record: the types' files, the weapons and their models, and the pools of the simulation's
/// phase-2 loads. <see cref="Es1World.Spawn"/> builds a whole mission with it, and the mission editor one unit at a time with
/// no mission started (<see cref="BuildMech"/>, <see cref="BuildFlyer"/>, <see cref="BuildStructure"/>), which is this engine's own.
/// </summary>
public sealed class Es1UnitBuilder {
	private readonly GameContent _content;
	private readonly Es1Build _build;
	private readonly NameList _mechNames;
	private readonly Es1Weapons _weapons;
	private readonly WeaponModelChunks _weaponModels;
	private readonly Dictionary<short, Es1MechType?> _mechTypes = new();
	private readonly Dictionary<short, Es1FlyerType?> _flyerTypes = new();

	private Es1UnitBuilder(GameContent content, Es1Build build, Es1SimGlobals globals, NameList mechNames, Es1Weapons weapons,
			WeaponModelChunks weaponModels, Es1BaseTypes structureTypes) {
		_content = content;
		_build = build;
		Globals = globals;
		_mechNames = mechNames;
		_weapons = weapons;
		_weaponModels = weaponModels;
		StructureTypes = structureTypes;
	}

	/// <summary>The globals the units are built over.</summary>
	public Es1SimGlobals Globals { get; }

	/// <summary>The structure types, whose shapes are loaded by side as they are asked for.</summary>
	public Es1BaseTypes StructureTypes { get; }

	/// <summary>Loads the resources every unit shares, and into the globals the pools a unit's build reaches.</summary>
	/// <param name="content">The simulator's volumes.</param>
	/// <param name="build">The build the install runs.</param>
	/// <param name="globals">The globals the pools are loaded into.</param>
	public static Es1UnitBuilder Load(GameContent content, Es1Build build, Es1SimGlobals globals) {
		// Before anything is built: Es1BasePool.Construct builds the expansion's structure types only on its build.
		globals.Build = build;
		var names = new NameListTransformer().Parse(content.ReadRequired("nam", "MECHS.NAM"))
			?? throw new InvalidDataException("nam\\MECHS.NAM does not read.");
		var weapons = LoadWeapons(content, build);

		// WeaponModels_LoadShapeChunks (0000bc60): dts\mechwpns's chunks, which exist while the HERCs are built. Each
		// mount reads its model from its chunk afresh, so the move to its mount point lands in its copy alone.
		var weaponModels = new WeaponModelChunks(content.Read("dts", "MECHWPNS.DTS") ?? []);

		// The rounds' phase-2 loads (docs/es1/simulation/projectiles.md#the-projectile-pool).
		globals.Projectiles = Projectiles.Es1ProjectilePool.Load(content, weapons, build.IsExpansion);
		// The impact effects' phase-2 load (docs/es1/formats/explos-dat.md#the-load).
		globals.Explosions = Effects.Es1ExplosionPool.Load(content, globals.EffectLights, globals.FlatObjects,
			build.IsExpansion);
		// The wreckage's and the smoke's phase-2 loads (docs/es1/formats/debris-dat.md#the-load,
		// docs/es1/simulation/destruction-effects.md#resources--smoke_loadresources-000066ec).
		globals.Debris = Effects.Es1DebrisPool.Load(content);
		globals.Smoke = Effects.Es1SmokePool.Load(content);
		// The expansion's Meteor_LoadResources (docs/es1/simulation/mission-groups.md#the-expansions-arrivals).
		if (build.IsExpansion) {
			globals.DropPods = Effects.Es1DropPodPool.Load(content);
		}

		// Base_LoadResources' phase-2 load (docs/es1/formats/bases-dat.md#the-load).
		var structureTypes = Es1BaseTypes.Load(content, build.IsExpansion);
		globals.Structures.Types = structureTypes;
		// The expansion's Base_LoadResources also reads dat\lc_wpns, which the landing craft fire by.
		if (build.IsExpansion) {
			globals.Structures.LandingCraftArmament = Es1LandingCraftArmament.Load(content, weapons.Templates);
		}

		return new Es1UnitBuilder(content, build, globals, names, weapons, weaponModels, structureTypes);
	}

	/// <summary>
	/// A HERC type, loaded the first time it is asked for and given the next slot, as <c>MechTypeSlot_Allocate</c> gives them;
	/// null for one whose files are missing.
	/// </summary>
	/// <param name="type">The type.</param>
	public Es1MechType? MechType(short type) {
		if (!_mechTypes.TryGetValue(type, out var loaded)) {
			_mechTypes[type] = loaded = Es1MechType.Load(_content, _mechNames, type, (short)_mechTypes.Count, _build.IsExpansion);
		}

		return loaded;
	}

	/// <summary>A flyer type, loaded the first time it is asked for; null for one whose files are missing.</summary>
	/// <param name="type">The type.</param>
	public Es1FlyerType? FlyerType(short type) {
		if (!_flyerTypes.TryGetValue(type, out var loaded)) {
			var types = new Es1FlyerTypes(_build);
			types.Register(type);
			types.LoadAll(_content);
			_flyerTypes[type] = loaded = types[type];
		}

		return loaded;
	}

	/// <summary>A HERC with a block-6 record's fit and condition, in no pool, group or place; null for a type whose files are missing.</summary>
	/// <param name="record">The record, whose place, heading and actions are not read.</param>
	public Es1Mech? BuildMech(Es1ScriptMech record) {
		if (MechType(record.Type) is not { } type) {
			return null;
		}

		// No flat pool, the user's choice: its 150 places are one mission's, and a long editing session builds more HERCs than that.
		var mech = new Es1Mech(type, Globals.DwellJitter);
		Fit(mech, record);
		DeleteEffects();
		return mech;
	}

	/// <summary>A flyer in no group or place; null for a type whose files are missing.</summary>
	/// <param name="type">The type.</param>
	public Es1Flyer? BuildFlyer(short type) =>
		FlyerType(type) is { } loaded ? new Es1Flyer(loaded, Globals.DwellJitter, Globals) : null;

	/// <summary>
	/// A structure with a block-8 record's type and condition, in no group or place; null for a type the build has none of or
	/// whose files are missing.
	/// </summary>
	/// <param name="side">The side of its group, which its shape is of.</param>
	/// <param name="record">The record, whose place, heading and actions are not read.</param>
	public Es1Base? BuildStructure(short side, Es1ScriptBase record) {
		StructureTypes.LoadShape(side, record.Type);
		var pool = Globals.Structures;
		pool.Capacity = pool.Live.Count + 1;
		var structure = pool.Construct(side, record, Globals);
		if (structure != null) {
			pool.Destroy(structure);
			pool.FlushDeletes();
		}

		DeleteEffects();
		return structure;
	}

	/// <summary>Gives a machine what a block-6 record says of it besides its place and actions: its two words, its loadout and its condition.</summary>
	/// <param name="mech">The machine.</param>
	/// <param name="record">The record.</param>
	public void Fit(Es1Mech mech, Es1ScriptMech record) {
		mech.RadarSetting = record.Words08[0] != 0;
		if (record.Words08[1] >= 0) {
			mech.CruiseSpeed = record.Words08[1];
		}

		// The record's 49 words, which the loadout's slot index reads unchecked: the fit at 0x2a, the ammunition at 0x46.
		short[] words = [.. record.Words08, record.Type, .. record.Weapons, record.PointRef, record.HeadingRef, record.OutOfActionFlag,
			record.OutOfActionOperation, .. record.Ammunition, record.Word62, record.EngagedActionRef, record.DefeatedActionRef, record.StartingCondition];
		ConfigureLoadout(mech, words, 21, 35);

		mech.Word174 = (record.OutOfActionFlag, record.OutOfActionOperation);

		Es1MechDamage.ApplyStartingCondition(mech, record.StartingCondition, Globals);
	}

	/// <summary>Builds a machine's loadout from a record's words, which its slot index reads unchecked.</summary>
	/// <param name="mech">The machine.</param>
	/// <param name="words">The record's words.</param>
	/// <param name="fitAt">The index of the first weapon.</param>
	/// <param name="ammunitionAt">The index of the first weapon's ammunition.</param>
	public void ConfigureLoadout(Es1Mech mech, short[] words, int fitAt, int ammunitionAt) {
		// WeaponMount_ShapeForMountingCode (0000bd70): chunk template[0x22 + code × 2].
		TSObject? ModelFor(Weapons.WeaponMountTemplate template, int code) => _weaponModels.Read(template.ModelShapeIndex(code));

		mech.ConfigureLoadout(slot => WordAt(words, fitAt + slot), slot => WordAt(words, ammunitionAt + slot), _weapons, ModelFor,
			_build.IsExpansion);
	}

	// Sim_StartMission's step 7: every effect and debris piece a starting condition made, deleted.
	private void DeleteEffects() {
		Globals.Explosions.DeleteAll();
		Globals.Debris.DeleteAll();
	}

	/// <summary>A word of a record by an index the original does not bound; past the record, 0 here.</summary>
	private static short WordAt(short[] words, int index) => index >= 0 && index < words.Length ? words[index] : (short)0;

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
}
