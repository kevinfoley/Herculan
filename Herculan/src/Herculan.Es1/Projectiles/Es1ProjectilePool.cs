using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Dts;
using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Data.Struct.Dbsim;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Dbsim;
using Herculan.Engine.Content;
using Herculan.Es1.Input;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Projectiles;

/// <summary>What a projectile's tick reads beyond itself.</summary>
/// <param name="Globals">The simulation's globals.</param>
/// <param name="Block"><c>PlayerInputBlock</c> as the tick's input build left it; null outside a tick, where retail's
/// global still holds the last one.</param>
/// <param name="Controls">The controls' state, whose latches and <c>maybe_WeaponChain_EoHold</c> a missile
/// writes.</param>
public sealed record Es1ProjectileTick(Es1SimGlobals Globals, Es1PlayerInputBlock? Block, Es1ControlsState? Controls);

/// <summary>
/// <c>g_ProjectilePool</c> (<c>ES1DBSIM 000af0b4</c>) with its delete queue
/// (docs/es1/simulation/projectiles.md#the-projectile-pool), and the type tables the projectiles are built from.
/// </summary>
public sealed class Es1ProjectilePool {
	/// <summary><c>Projectile_LoadResources</c>' <c>Pool_Init</c>(0, <c>0x60</c>, <c>0xa0</c>): 160 elements.</summary>
	public const int Capacity = 160;

	private readonly List<Es1Projectile> _live = new();
	private readonly List<Es1Projectile> _deleteQueue = new();

	/// <summary>A pool with no type tables, as before the phase-2 loads: every lookup misses and no shape is built.</summary>
	public Es1ProjectilePool() {
	}

	/// <summary>The live projectiles in allocation order, oldest first, the order a <c>Pool_Prev</c> walk visits them.</summary>
	public IReadOnlyList<Es1Projectile> Live => _live;

	/// <summary>
	/// <c>MfdMissileView_TrackedRound</c> (<c>00093914</c>): the last missile the player's machine fired, which
	/// <see cref="Es1Rocket.Fire"/> stores and the missile camera clears once the pool no longer holds it
	/// (docs/es1/simulation/mfd-missile-camera.md#painting).
	/// </summary>
	public Es1Projectile? TrackedMissile { get; set; }

	/// <summary><c>ProjDat_RecordTable</c> (<c>000bc2ce</c>), the 19 projectile records of <c>dat\weapons</c>.</summary>
	public IReadOnlyList<ProjectileData.Projectile> Records { get; private init; } = [];

	/// <summary><c>g_RocketTypeTable</c> (<c>000bc1de</c>), <c>dat\rockets</c>' records by subtype.</summary>
	public IReadOnlyList<RocketType> RocketTypes { get; private init; } = [];

	/// <summary><c>g_RocketShapes</c> (<c>000bc1e4</c>), the roots of <c>dts\rockets</c>.</summary>
	public IReadOnlyList<TSObject> RocketShapes { get; private init; } = [];

	/// <summary><c>g_BulletTypeTable</c> (<c>000bc1f6</c>), <c>dat\bullets</c>' records by subtype.</summary>
	public IReadOnlyList<BulletType> BulletTypes { get; private init; } = [];

	/// <summary><c>000bc1fc</c>, the roots of <c>dts\bullets</c>.</summary>
	public IReadOnlyList<TSObject> BulletShapes { get; private init; } = [];

	/// <summary>
	/// The expansion's <c>dat\BEAM.DAT</c> records by beam subtype (<c>ES1XDBSIM 000c3d80</c>), which its tracer reads
	/// where the base game's reads its two tables in the image; null on the base game.
	/// </summary>
	public IReadOnlyList<Es1BeamRecord>? BeamRecords { get; private init; }

	/// <summary>
	/// The phase-2 loads of the type tables, through <c>HercWorks.Core</c>. A missing file, where retail asserts,
	/// leaves its table empty.
	///
	/// <para>The expansion's <c>dat\bullets</c> has ES2's layout
	/// (docs/es1/formats/bullets-skimmer-dat.md#the-expansions-copies); the base game's records are held in it with the
	/// scatter and falloff flag 0. The expansion also reads <c>dat\beam</c>
	/// (docs/es1/formats/beam-dat.md#the-load).</para>
	/// </summary>
	/// <param name="content">The game's content.</param>
	/// <param name="weapons">The weapons.</param>
	/// <param name="expansion">Whether the running build is the expansion's.</param>
	public static Es1ProjectilePool Load(GameContent content, Es1Weapons weapons, bool expansion = false) => new() {
		Records = weapons.Projectiles,
		RocketTypes = content.Read("dat", "ROCKETS.DAT") is { } rockets
			? new RocketDataTransformer().Parse(rockets)?.Entries ?? []
			: [],
		RocketShapes = Roots(content, "ROCKETS.DTS"),
		BulletTypes = content.Read("dat", "BULLETS.DAT") is not { } bullets
			? []
			: expansion
				? new BulletDataTransformer().Parse(bullets)?.Entries ?? []
				: (new Es1BulletDataTransformer().Parse(bullets)?.Entries ?? []).Select(entry => new BulletType {
					ModelId = entry.ModelId,
					Lifetime = entry.Lifetime,
					ClipRadius = entry.ClipRadius,
					FrameInterval = entry.FrameInterval,
					FireSoundId = entry.FireSoundId,
				}).ToArray(),
		BulletShapes = Roots(content, "BULLETS.DTS"),
		BeamRecords = !expansion
			? null
			: content.Read("dat", "BEAM.DAT") is { } beams
				? new Es1BeamDatTransformer().Parse(beams)?.Records ?? []
				: [],
	};

	private static IReadOnlyList<TSObject> Roots(GameContent content, string name) =>
		content.Read("dts", name) is { } bytes && new DTSModelTransformer().Parse(bytes) is DynamixThreeSpaceModel { Roots: { } roots }
			? roots
			: [];

	/// <summary>
	/// <c>Proj_LookupRecord</c> (<c>0000c2d0</c>): the first record of a type and subtype id, or null
	/// (docs/es1/formats/weapons-dat-sim.md#the-projectile-lookups).
	/// </summary>
	/// <param name="records">The projectile records searched.</param>
	/// <param name="subtype">The subtype id.</param>
	/// <param name="type">The projectile type.</param>
	public static ProjectileData.Projectile? LookupRecord(IReadOnlyList<ProjectileData.Projectile> records, short subtype,
			short type) =>
		records.FirstOrDefault(record => record.Type?.Val == type && record.SubtypeId == subtype);

	/// <inheritdoc cref="LookupRecord(IReadOnlyList{ProjectileData.Projectile}, short, short)"/>
	public ProjectileData.Projectile? LookupRecord(short subtype, short type) => LookupRecord(Records, subtype, type);

	/// <summary><c>Pool_Alloc</c>: whether an element is free; the queued ones stay taken until <see cref="FlushDeletes"/>.</summary>
	internal bool CanAllocate => _live.Count + _deleteQueue.Count < Capacity;

	/// <summary>A constructed projectile taken into the pool, after <see cref="CanAllocate"/>.</summary>
	/// <param name="projectile">The projectile.</param>
	internal void Add(Es1Projectile projectile) => _live.Add(projectile);

	/// <summary>Whether the projectile is live, <c>Pool_Prev</c>'s walk for it.</summary>
	/// <param name="projectile">The projectile, or null.</param>
	public bool Contains(Es1Projectile? projectile) => projectile != null && _live.Contains(projectile);

	/// <summary>
	/// <c>Sim_MainTick</c>'s walk (docs/es1/simulation/main-loop.md#the-tick--sim_maintick-00059700): ticks each
	/// projectile, oldest first, reaching any fired during the walk; one that ends is destroyed and queued.
	/// </summary>
	/// <param name="tick">The tick.</param>
	public void Tick(Es1ProjectileTick tick) {
		for (int i = 0; i < _live.Count;) {
			var projectile = _live[i];
			if (projectile.Tick(tick) != 0) {
				projectile.Destroy();
				_live.RemoveAt(i);
				_deleteQueue.Add(projectile);
			} else {
				i++;
			}
		}
	}

	/// <summary>
	/// <c>Projectile_FlushDeletes</c> (<c>00006db0</c>), phase 5, which <c>Sim_RenderFrame</c> runs first:
	/// <c>ObjectPool_FlushDeleteQueue</c>, each queued projectile given back to the pool.
	/// </summary>
	public void FlushDeletes() => _deleteQueue.Clear();
}
