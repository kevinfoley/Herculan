using HercWorks.Core.Io;
using Herculan.Engine.Content;

namespace Herculan.Es1.Install;

/// <summary>
/// Which retail build of Metaltech: Earthsiege an install runs: the base game, or the expansion pack, Earthsiege
/// Battleset 1, whose programs an install with the expansion runs for every battle set
/// (docs/herculan/plan-es1-expansion.md, decisions 2, 3 and 17). <see cref="Of"/> tells it once, when the install is
/// started, and the launcher, the shell and the simulator are handed it: they take its numbers where the expansion's
/// programs differ from the base's by a bound, and branch on <see cref="IsExpansion"/> where their code differs.
///
/// <para>The expansion is told by <see cref="ExpansionArchiveName"/>, which holds battle set 1 and which only the
/// expansion's disc has, in the folder the programs run from. A full install's programs are its own, and of the expansion
/// disc's installer (<c>INSTALL\ENGLISH\INSTALL.SCR</c>) only the <c>maxInst</c> branch copies the archive and the
/// programs, so the install's <c>VOL</c> folder says. A minimum or medium install's <c>ES.BAT</c> runs the programs of the
/// disc in the CD drive (docs/es1/shell/launcher.md#the-expansions-installer), the kept disc here (<see cref="Es1Disc"/>),
/// so that disc's <c>VOL</c> folder says. <c>SIMPATCH.VOL</c> and <c>PSHELL1.VOL</c> are not used to tell it, since the
/// same script takes them for the v1.1 patch's on an install without the expansion.</para>
/// </summary>
public sealed class Es1Build {
	/// <summary>The archive only the expansion's disc, and an install of its full layout, holds.</summary>
	public const string ExpansionArchiveName = "PZONES1.VOL";

	/// <summary>The base game's programs, <c>ES1GO</c> and <c>ES1DBSIM</c>.</summary>
	public static Es1Build Base { get; } = new(isExpansion: false, maxArchives: 10, shellOptionCount: 17, simulatorOptionCount: 17,
		theaterCount: 4);

	/// <summary>The expansion's programs, <c>ES1XGO</c> and <c>ES1XDBSIM</c>.</summary>
	public static Es1Build Expansion { get; } = new(isExpansion: true, maxArchives: 30, shellOptionCount: 18, simulatorOptionCount: 22,
		theaterCount: 6);

	private Es1Build(bool isExpansion, int maxArchives, int shellOptionCount, int simulatorOptionCount, int theaterCount) {
		IsExpansion = isExpansion;
		MaxArchives = maxArchives;
		ShellOptionCount = shellOptionCount;
		SimulatorOptionCount = simulatorOptionCount;
		TheaterCount = theaterCount;
	}

	/// <summary>
	/// How many theaters the simulator's table names, the first of <see cref="World.Es1Theater.Names"/>, and the shell's
	/// map's: 4 in the base game's (<c>ES1DBSIM 000924a0</c>, <c>ES1GO 0007e228</c>) and 6 in the expansion's
	/// (<c>ES1XDBSIM 000990bc</c>, <c>ES1XGO 00075fb4</c>), which add <c>waste</c> and <c>ruins</c> (docs/es1/formats/zone-terrain.md#which-zone-and-which-theater).
	/// </summary>
	public int TheaterCount { get; }

	/// <summary>
	/// The options the shell keeps, which its <c>Prefs_Load</c> reads from <c>data\prefs.cfg</c> and its <c>Prefs_Save</c>
	/// writes: 17 in the base game's (<c>ES1GO 000081ca</c>, <c>00008267</c>) and 18 in the expansion's
	/// (<c>ES1XGO 00009a54</c>, <c>00009af4</c>), whose option 17 is the battle set
	/// (docs/es1/shell/single-mission.md#the-expansions-options).
	/// </summary>
	public int ShellOptionCount { get; }

	/// <summary>
	/// The options the simulator keeps, which its <c>Prefs_Load</c> reads and its <c>Prefs_SaveSelectedOptions</c> writes:
	/// 17 in the base game's (<c>ES1DBSIM 0004a744</c>, <c>0004ab6c</c>) and 22 in the expansion's
	/// (<c>ES1XDBSIM 0004f504</c>, <c>0004f92c</c>; docs/es1/simulation/preferences.md#the-expansions-options).
	/// </summary>
	public int SimulatorOptionCount { get; }

	/// <summary>Whether this is <see cref="Expansion"/>.</summary>
	public bool IsExpansion { get; }

	/// <summary>
	/// The most archives the shell's and the simulator's volume groups hold, 10 in the base game's programs and 30 in the
	/// expansion's (docs/es1/formats/streams.md#the-volume-group).
	/// </summary>
	public int MaxArchives { get; }

	/// <summary>
	/// The build an install runs: for a full install, <see cref="Expansion"/> when its <c>VOL</c> folder
	/// holds <see cref="ExpansionArchiveName"/>; for a minimum or medium one (<see cref="Es1EsBat"/>), when the kept disc's
	/// does (<see cref="Es1Disc.OpenRemembered"/>), and <see cref="Base"/> with no disc kept, which such an install cannot
	/// run without.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	public static Es1Build Of(string installRoot) {
		if (Es1EsBat.LayoutOf(installRoot) == Es1Layout.MinimumOrMedium) {
			using var disc = Es1Disc.OpenRemembered();
			return Of(disc);
		}

		string archives = VolumeGroup.ArchiveDirectory(installRoot);
		return Directory.Exists(archives) && Directory.EnumerateFiles(archives, ExpansionArchiveName,
			new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive }).Any() ? Expansion : Base;
	}

	/// <summary>The build whose programs a disc holds: <see cref="Expansion"/> when its <c>VOL</c> folder holds <see cref="ExpansionArchiveName"/>.</summary>
	/// <param name="disc">The disc, or null for none, which is <see cref="Base"/>.</param>
	public static Es1Build Of(GameDisc? disc) =>
		disc?.FileExists($@"{VolumeGroup.ArchiveFolderName}\{ExpansionArchiveName}") == true ? Expansion : Base;

	/// <inheritdoc/>
	public override string ToString() => IsExpansion ? "the expansion" : "the base game";
}
