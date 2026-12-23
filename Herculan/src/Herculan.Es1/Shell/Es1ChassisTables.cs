namespace Herculan.Es1.Shell;

/// <summary>
/// The shell's per-chassis tables BUILD and the marked HERC read (docs/es1/shell/repair-and-build.md#build--screen-2000):
/// the base game's eight entries, read at the chassis, or the expansion's nine, read at the chassis' index among
/// <c>cfg\HERC_RES.DAT</c>'s entries (<see cref="Es1ShellData.ChassisTableIndex"/>), whose ninth is the APOCALYPSE's.
/// </summary>
public sealed class Es1ChassisTables {
	/// <summary>The base game's tables.</summary>
	public static readonly Es1ChassisTables Base = new(
		mass: [18, 27, 36, 45, 50, 54, 63, 77],
		speed: [84, 80, 76, 71, 64, 56, 52, 46],
		prices: Es1RepairCosts.ChassisPrices,
		buildMissions: [1, 1, 2, 2, 2, 3, 3, 3],
		buildNumbers: [0, 1, 2, 3, 4, 5, 6, 7]);

	/// <summary>The expansion's tables, the base game's with the APOCALYPSE's entry after them.</summary>
	public static readonly Es1ChassisTables Expansion = new(
		mass: [.. Base.Mass, 70],
		speed: [.. Base.Speed, 60],
		prices: Es1RepairCosts.ExpansionChassisPrices,
		buildMissions: [.. Base.BuildMissions, 3],
		buildNumbers: [.. Base.BuildNumbers, 16]);

	private Es1ChassisTables(short[] mass, short[] speed, short[] prices, short[] buildMissions, short[] buildNumbers) {
		Mass = mass;
		Speed = speed;
		Prices = prices;
		BuildMissions = buildMissions;
		BuildNumbers = buildNumbers;
	}

	/// <summary><c>Chassis_MassTable</c> (<c>ES1GO 000808a8</c>, the expansion's <c>ES1XGO 00078278</c>): each entry's mass in tons.</summary>
	public IReadOnlyList<short> Mass { get; }

	/// <summary><c>Chassis_SpeedTable</c> (<c>ES1GO 000808c8</c>, the expansion's <c>ES1XGO 000782a0</c>): each entry's speed in KPH.</summary>
	public IReadOnlyList<short> Speed { get; }

	/// <summary><c>Chassis_PriceTable</c> (<c>ES1GO 000808b8</c>, the expansion's <c>ES1XGO 0007828c</c>): each entry's price in tons.</summary>
	public IReadOnlyList<short> Prices { get; }

	/// <summary>
	/// <c>Chassis_BuildMissions</c> (<c>ES1GO 000808d8</c>, the expansion's <c>ES1XGO 000782b4</c>): the career missions a marked
	/// HERC of each entry takes to finish.
	/// </summary>
	public IReadOnlyList<short> BuildMissions { get; }

	/// <summary>
	/// The chassis BUILD's choice <i>n</i> builds: the expansion's <c>Chassis_BuildNumbers</c> (<c>ES1XGO 00078310</c>);
	/// the base game builds chassis <i>n</i>.
	/// </summary>
	public IReadOnlyList<short> BuildNumbers { get; }

	/// <summary>
	/// The word of <paramref name="table"/> at <paramref name="index"/>; retail reads outside the table for an index outside
	/// it, 0 here, an engine guard.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="index">The entry's index.</param>
	public static short Word(IReadOnlyList<short> table, int index) => index >= 0 && index < table.Count ? table[index] : (short)0;
}
