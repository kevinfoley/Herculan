using HercWorks.Core.Data.Struct.Herc;

namespace HercWorks.UI;

/// <summary>
/// One entry of the HERC-type dropdown used wherever a mission file stores a HERC type as a raw
/// index into <c>nam\MECHS.NAM</c> (script.dat's HERC roster, player.mec's squad entries).
///
/// <para>Names come from <see cref="HercLUT"/>, whose ids 0-20 are retail's 21 <c>MECHS.NAM</c> names in order, so no VOL
/// has to be loaded. HercLUT's id 21 (Skimmer) is excluded: it is a flyer, <c>FLYERS.NAM</c> index 0, and
/// <c>MECHS.NAM</c> has no entry for it.</para>
///
/// <para>A type a file carries that is outside the list is kept as its own entry, so it is written back unchanged.</para>
/// </summary>
internal sealed class HercTypeOption {
	/// <summary>Highest type with a <c>MECHS.NAM</c> name — the list's 21 entries are 0-20.</summary>
	private const short MaxNamedHercType = 20;

	public required short Id { get; init; }
	public required string Label { get; init; }

	public override string ToString() => Label;

	/// <summary>
	/// The named HERCs plus an entry for every type in use that has no name, in type order.
	/// </summary>
	/// <param name="typesInUse">The HERC types in use.</param>
	public static List<HercTypeOption> Build(IEnumerable<short> typesInUse) {
		var options = HercLUT.Values()
			.Where(herc => herc.Id <= MaxNamedHercType)
			.Select(herc => new HercTypeOption { Id = herc.Id, Label = herc.Name })
			.ToList();

		var known = options.Select(o => o.Id).ToHashSet();
		foreach (short type in typesInUse.Distinct().Where(t => !known.Contains(t))) {
			options.Add(new HercTypeOption { Id = type, Label = $"Unknown type {type}" });
		}

		return options.OrderBy(o => o.Id).ToList();
	}
}
