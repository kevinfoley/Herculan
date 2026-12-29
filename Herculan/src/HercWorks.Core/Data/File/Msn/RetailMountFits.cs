namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// What a set of missions fits on each mount of each HERC type: every row-12 record whose own type is set, a template
/// (GUID <c>-1</c>) and a record of any condition included, read as stored, no condition tested and no option picked; a
/// record of type <c>-1</c>, which picks its fit from a template or takes its base's, is passed over, so each retail
/// fit counts once. A mount is a fit slot, the index into the
/// record's weapon and ammunition-type arrays (docs/retail/simulation/weapon-mounts.md#the-join--mechloadout_constructweaponmounts-0040fff8):
/// a slot holding a weapon id, <c>0</c> (no weapon) included, is fitted; <c>-1</c> is not.
///
/// <para>The mission editor offers a Cybrid HERC's mounts the weapons the install's retail missions fit there, by the user's
/// choice.</para>
/// </summary>
public sealed class RetailMountFits {
	private readonly Dictionary<(int Type, int Slot), Dictionary<short, Dictionary<short, int>>> _fits = new();
	private readonly Dictionary<int, int> _records = new();

	private RetailMountFits(int missions) => Missions = missions;

	/// <summary>How many missions were read.</summary>
	public int Missions { get; }

	/// <summary>The fits of every row-12 record of some missions, by the rules in the class summary.</summary>
	/// <param name="missions">The missions to scan.</param>
	public static RetailMountFits Scan(IReadOnlyCollection<MissionFile> missions) => Scan(missions.Count,
		missions.SelectMany(mission => mission.Mechs ?? []).Select(herc => (herc.TypeIndex, herc.WeaponRefs, herc.WeaponSecondary)));

	/// <summary>The fits of every HERC record of some of ES1's missions, by the same rules; its weapon 17 is no weapon.</summary>
	/// <param name="missions">The missions to scan.</param>
	public static RetailMountFits Scan(IReadOnlyCollection<Es1.Es1MissionFile> missions) => Scan(missions.Count,
		missions.SelectMany(mission => mission.Mechs ?? []).Select(herc => (herc.Type, herc.Words32, herc.Words4E)));

	private static RetailMountFits Scan(int missions, IEnumerable<(short Type, short[] Weapons, short[] Ammo)> hercs) {
		var fits = new RetailMountFits(missions);
		foreach (var (type, held, types) in hercs) {
			if (type < 0) {
				continue;
			}

			fits._records[type] = fits._records.GetValueOrDefault(type) + 1;
			for (int slot = 0; slot < held.Length; slot++) {
				short weapon = held[slot];
				if (weapon < 0) {
					continue;
				}

				short ammo = slot < types.Length ? types[slot] : RosterFit.Filler;
				if (!fits._fits.TryGetValue((type, slot), out var weapons)) {
					fits._fits[(type, slot)] = weapons = new();
				}

				if (!weapons.TryGetValue(weapon, out var ammoCounts)) {
					weapons[weapon] = ammoCounts = new();
				}

				ammoCounts[ammo] = ammoCounts.GetValueOrDefault(ammo) + 1;
			}
		}

		return fits;
	}

	/// <summary>How many records of a type were read.</summary>
	/// <param name="type">The HERC type.</param>
	public int Records(int type) => _records.GetValueOrDefault(type);

	/// <summary>The fit slots of a type some record fits, ascending.</summary>
	/// <param name="type">The HERC type.</param>
	public IReadOnlyList<int> Slots(int type) =>
		_fits.Keys.Where(key => key.Type == type).Select(key => key.Slot).Order().ToList();

	/// <summary>
	/// The weapon ids the records of a type fit in a slot, <c>0</c> where one
	/// leaves it empty, ascending; empty where none fits it.
	/// </summary>
	/// <param name="type">The HERC type.</param>
	/// <param name="slot">The fit slot.</param>
	public IReadOnlyList<short> Weapons(int type, int slot) =>
		_fits.TryGetValue((type, slot), out var weapons) ? weapons.Keys.Order().ToList() : [];

	/// <summary>How many records of a type fit a weapon in a slot.</summary>
	/// <param name="type">The HERC type.</param>
	/// <param name="slot">The fit slot.</param>
	/// <param name="weapon">The weapon id.</param>
	public int Count(int type, int slot, short weapon) =>
		_fits.TryGetValue((type, slot), out var weapons) && weapons.TryGetValue(weapon, out var ammo) ? ammo.Values.Sum() : 0;

	/// <summary>
	/// The ammunition type the records of a type carry most often with a weapon in a
	/// slot, the lowest on a tie; null where none fits it there.
	/// </summary>
	/// <param name="type">The HERC type.</param>
	/// <param name="slot">The fit slot.</param>
	/// <param name="weapon">The weapon id.</param>
	public short? Ammo(int type, int slot, short weapon) =>
		_fits.TryGetValue((type, slot), out var weapons) && weapons.TryGetValue(weapon, out var ammo)
			? ammo.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).First().Key
			: null;

	/// <summary>Every ammunition type the records of a type carry with a weapon in a slot, with its count.</summary>
	/// <param name="type">The HERC type.</param>
	/// <param name="slot">The fit slot.</param>
	/// <param name="weapon">The weapon id.</param>
	public IReadOnlyDictionary<short, int> AmmoCounts(int type, int slot, short weapon) =>
		_fits.TryGetValue((type, slot), out var weapons) && weapons.TryGetValue(weapon, out var ammo) ? ammo : new Dictionary<short, int>();
}
