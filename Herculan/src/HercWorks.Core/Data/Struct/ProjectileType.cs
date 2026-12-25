namespace HercWorks.Core.Data.Struct;

/// <summary>
/// A PROJ.DAT record's <c>Type</c> — the firing-mechanism selector DBSIM hands its PROJ.DAT lookup
/// (<c>Proj_LookupRecord</c>, <c>0040ffc8</c>). <c>0</c>, <c>2</c> and <c>3</c> each build a projectile class of their own,
/// <c>ROCKET</c>, <c>BULLET</c> and <c>GRENADE</c>; <c>4</c> is a beam, which resolves its hit at fire time and has no
/// class. See docs/retail/simulation/weapon-damage-types.md, "Type — a firing-mechanism selector".
/// </summary>
public sealed class ProjectileType {
	public static readonly ProjectileType Rocket = new("ROCKET", 0);
	public static readonly ProjectileType Bullet = new("BULLET", 2);

	/// <summary>
	/// Type 3 — the cut <c>GRENADE</c> class. Unreachable in retail: nothing constructs it, so no
	/// <c>PROJ.DAT</c> record carrying this type is ever looked up.
	/// </summary>
	public static readonly ProjectileType Grenade = new("GRENADE", 3);

	public static readonly ProjectileType Beam = new("BEAM", 4);

	/// <summary>The four types, in id order.</summary>
	public static IReadOnlyList<ProjectileType> All { get; } = new[] { Rocket, Bullet, Grenade, Beam };

	private static readonly Dictionary<short, ProjectileType> ById = All.ToDictionary(p => p.Val);

	public string Type { get; }
	public short Val { get; }

	private ProjectileType(string type, short bit) {
		Type = type;
		Val = bit;
	}

	public override string ToString() => Type;

	public static ProjectileType? ForId(short id) => ById.GetValueOrDefault(id);
}
