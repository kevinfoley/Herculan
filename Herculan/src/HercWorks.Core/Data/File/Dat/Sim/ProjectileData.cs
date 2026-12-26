using HercWorks.Core.Data.Struct;

namespace HercWorks.Core.Data.File.Dat.Sim;

/// <summary>
/// FILE - /DBSIM/DAT/PROJ.DAT — 27 records of 36 bytes behind a <c>UINT16</c> count. The layout, the retail records and how a
/// fired shot finds its record are docs/retail/formats/proj-dat.md; what each <see cref="Projectile.Type"/> does is
/// docs/retail/simulation/weapon-damage-types.md#type--a-firing-mechanism-selector.
///
/// <para>A catalog weapon reaches its record through <see cref="Weapons.WeaponMountTemplate.ProjDatIndex"/>, which is an index
/// into this table, a sentinel, or for the missile racks resolved by the hardpoint's ammunition type
/// (docs/retail/formats/weapons-dat-sim.md#the-projdat-index--tail-relative-offset-0x1c-absolute-offset-0x3e).</para>
/// </summary>
public class ProjectileData {
	/// <summary>
	/// The subtype ids four retail records should carry, by record index: <c>ATC75</c> and
	/// <c>ATC100</c> take <c>BULLETS.DAT</c> 10 and 11, <c>L400</c> and <c>L500</c> take
	/// <c>BEAM.DAT</c> 8 and 9. Retail gives them 1, 2, 4 and 5, the ids of <c>ATC35</c>,
	/// <c>ATC50</c>, <c>L200</c> and <c>L300</c>, so a shot from each applies the earlier weapon's
	/// figures. See docs/retail/formats/proj-dat.md#lookup.
	/// </summary>
	public static readonly IReadOnlyDictionary<int, short> CorrectedSubtypeIds = new Dictionary<int, short> {
		[23] = 10, [24] = 11, [25] = 8, [26] = 9,
	};

	public short Total { get; set; }
	public Projectile[]? Data { get; set; }

	public Projectile NewProjectile() => new();

	public class Projectile {
		/// <summary>The firing-mechanism selector — which projectile class the record builds. See <see cref="ProjectileType"/>.</summary>
		public ProjectileType? Type { get; set; }

		/// <summary>The subtype id: the BULLETS.DAT, ROCKETS.DAT or BEAM.DAT record, by <see cref="Type"/>.</summary>
		public short SubtypeId { get; set; }
		public short DamageShield { get; set; }
		public short DamageArmor { get; set; }

		/// <summary>
		/// The Q10 fraction of this hit's shield-absorbed armour damage that <c>Mech_ApplyDirectFireDamage</c>
		/// (<c>004188c8</c>) diverts into a 500-unit secondary explosion on the struck object instead of
		/// the struck component's health. Zero means none. See docs/retail/simulation/damage-system.md.
		/// </summary>
		public short SplashFactor { get; set; }

		public short Speed { get; set; }

		/// <summary>
		/// <c>EXPLOS.DAT</c> effect types for a shot the shields fully absorbed — impact group 0, one of
		/// the four drawn at random. The file order is shield, ground, armour. See
		/// docs/retail/simulation/impact-effects.md.
		/// </summary>
		public short[] ImpactFXShield { get; set; } = new short[4];

		/// <summary>Impact group 2: an armour hit that dropped the struck component's health band.</summary>
		public short[] ImpactFXArmor { get; set; } = new short[4];

		/// <summary>Impact group 1: a shot ending on terrain, or an armour hit that left the band unchanged.</summary>
		public short[] ImpactFXGround { get; set; } = new short[4];
	}
}
