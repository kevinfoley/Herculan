using HercWorks.Core.Io;

namespace Herculan.Es1.Install;

/// <summary>
/// Which retail build of Metaltech: Earthsiege an install runs: the base game, or the expansion pack, Earthsiege
/// Battleset 1, whose programs an install with the expansion runs for every battle set
/// (docs/herculan/plan-es1-expansion.md, decisions 2 and 3). <see cref="Of"/> tells it once, when the install is found, and
/// the launcher, the shell and the simulator are handed it: they take its numbers where the expansion's programs differ
/// from the base's by a bound, and branch on <see cref="IsExpansion"/> where their code differs.
///
/// <para>The expansion is told by <see cref="ExpansionArchiveName"/> in the install's <c>VOL</c> folder, which holds
/// battle set 1. Of the expansion disc's installer (<c>INSTALL\ENGLISH\INSTALL.SCR</c>), only the <c>maxInst</c> branch
/// leaves a <c>GO.EXE</c> in the install, so only its installs are ES1 installs to this engine
/// (<see cref="HercWorks.Core.Io.Transform.RetailGameDetector.Es1Marker"/>), and that branch copies the archive. Its
/// <c>SIMPATCH.VOL</c> and <c>PSHELL1.VOL</c> are not used to tell it, since the same script takes them for the v1.1
/// patch's on an install without the expansion.</para>
/// </summary>
public sealed class Es1Build {
	/// <summary>The archive only an install with the expansion holds.</summary>
	public const string ExpansionArchiveName = "PZONES1.VOL";

	/// <summary>The base game's programs, <c>ES1GO</c> and <c>ES1DBSIM</c>.</summary>
	public static Es1Build Base { get; } = new(isExpansion: false, maxArchives: 10);

	/// <summary>The expansion's programs, <c>ES1XGO</c> and <c>ES1XDBSIM</c>.</summary>
	public static Es1Build Expansion { get; } = new(isExpansion: true, maxArchives: 30);

	private Es1Build(bool isExpansion, int maxArchives) {
		IsExpansion = isExpansion;
		MaxArchives = maxArchives;
	}

	/// <summary>Whether this is <see cref="Expansion"/>.</summary>
	public bool IsExpansion { get; }

	/// <summary>
	/// The most archives the shell's and the simulator's volume groups hold, 10 in the base game's programs and 30 in the
	/// expansion's (docs/es1/formats/streams.md#the-volume-group).
	/// </summary>
	public int MaxArchives { get; }

	/// <summary>The build <paramref name="installRoot"/> runs: <see cref="Expansion"/> when its <c>VOL</c> folder holds <see cref="ExpansionArchiveName"/>.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	public static Es1Build Of(string installRoot) {
		string archives = VolumeGroup.ArchiveDirectory(installRoot);
		return Directory.Exists(archives) && Directory.EnumerateFiles(archives, ExpansionArchiveName,
			new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive }).Any() ? Expansion : Base;
	}

	/// <inheritdoc/>
	public override string ToString() => IsExpansion ? "the expansion" : "the base game";
}
