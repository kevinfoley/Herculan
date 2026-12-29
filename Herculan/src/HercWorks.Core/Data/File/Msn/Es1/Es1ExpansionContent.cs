namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// What a mission can name that only the Expansion Pack has: the lists of its archives that go on past the base game's, and the
/// zones of its <c>PZONES1.VOL</c>. A mission that names any of it does not play on the base game.
/// </summary>
public static class Es1ExpansionContent {
	/// <summary>The first theater past the base game's four (docs/es1/formats/zone-terrain.md#which-zone-and-which-theater).</summary>
	public const short FirstTheater = 4;

	/// <summary>The first weapon id past the base game's 17 and the empty hardpoint, 17 (docs/es1/formats/weapons-dat-sim.md#the-expansions-copy).</summary>
	public const short FirstWeapon = 18;

	// The first type past the base game's MECHS.NAM, FLYERS.NAM and BASES.DAT.
	private const short FirstChassis = 16, FirstFlyer = 2, FirstStructure = 9;

	// The verbs of its arrivals by drop pod and on foot (docs/es1/simulation/mission-groups.md#the-expansions-arrivals).
	private const short FirstArrival = 2, LastArrival = 5;

	/// <summary>The zones only its archives hold.</summary>
	public static IReadOnlySet<short> Zones { get; } = new HashSet<short> {
		3000, 3020, 3060, 4200, 4210, 4220, 4230, 4240, 4250, 4260, 4270, 5220, 5221, 5225, 5226, 5707,
	};

	/// <summary>Whether a roster type is one of its own.</summary>
	/// <param name="row">The roster row.</param>
	/// <param name="type">The type.</param>
	public static bool IsType(int row, short type) => type >= row switch {
		MissionSchema.MechRow => FirstChassis,
		MissionSchema.FlyerRow => FirstFlyer,
		_ => FirstStructure,
	};

	/// <summary>Whether a trigger's verb brings its groups in as only its simulator does; the base game's releases them where they stand.</summary>
	/// <param name="verb">The verb.</param>
	public static bool IsArrival(short verb) => verb is >= FirstArrival and <= LastArrival;
}
