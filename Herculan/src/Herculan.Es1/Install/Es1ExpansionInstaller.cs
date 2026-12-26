using System.Text;
using System.Text.RegularExpressions;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform;
using Herculan.Engine.Content;
using Herculan.Engine.Install;
using Herculan.Es1.Input;

namespace Herculan.Es1.Install;

/// <summary>
/// Installs the Metaltech: Earthsiege Expansion Pack from its CD, the <c>ESMD</c> disc, over a Metaltech: Earthsiege
/// install: what the disc's <c>INSTALL\ENGLISH\INSTALL.SCR</c> copies, deletes and writes in the layout it takes by the
/// install it finds, its <c>minInst</c>, <c>medInst</c> and <c>maxInst</c> branches
/// (docs/es1/shell/launcher.md#the-expansions-installer). Nothing on the disc is run, and the script is not parsed:
/// <see cref="Plan"/> is this engine's encoding of it.
///
/// <para>This engine's choices: the
/// <c>maxInst</c> branch for an install without <c>data\addr.bat</c>, which retail takes for a floppy one, is left out;
/// the full layout also copies the six French and German archives retail's leaves on the disc
/// (<see cref="LanguageArchives"/>), where the minimum and medium layouts read them from the disc; <c>INSTALL.BAT</c>'s
/// <c>soundset</c> is not stood in for, so <c>RESOURCE.CFG</c> stays as the install has it; the player's
/// <c>data\keyjoy.cfg</c> settings and battle set 1's careers log are kept (<see cref="KeepPlayerFiles"/>), where retail's
/// overwrites both; and the copy is staged
/// (<see cref="DiscCopy.CopyOver"/>), where retail's <c>COPYFILZ</c> overwrites in place. The CD drive the script's
/// <c>%2</c> stands for is <see cref="Es1Installer.CdDrive"/> and the hard drive its <c>%1</c> stands for
/// <see cref="Es1Installer.HardDrive"/>, in <c>ES.BAT</c>, as the base installer writes them.</para>
/// </summary>
public sealed class Es1ExpansionInstaller {
	/// <summary>The layouts of the script, which it takes by the install it goes over (<see cref="LayoutOf"/>).</summary>
	public enum Layout {
		/// <summary><c>minInst</c>, 1 MB, for an install without <c>vol\simvol0.vol</c>: no archive, no program.</summary>
		Minimum,

		/// <summary><c>medInst</c>, 3 MB, for an install without <c>vol\zones.vol</c>: <c>SIMLANG</c> and <c>SIMPATCH</c>.</summary>
		Medium,

		/// <summary><c>maxInst</c>, 13.5 MB: the expansion's archives and its four programs.</summary>
		Maximum,
	}

	/// <summary>The disc's installer script, which with <see cref="Es1Build.ExpansionArchiveName"/> marks the expansion's disc.</summary>
	public const string ScriptPath = @"INSTALL\ENGLISH\INSTALL.SCR";

	/// <summary>The archive the script refuses an install without, as its <c>NoGame</c> does.</summary>
	public const string GameArchivePath = @"VOL\SIMSOUND.VOL";

	/// <summary>
	/// The six French and German archives of the disc's <c>VOL</c> folder that the full layout also copies: the shell's
	/// talking heads and the simulator's squadmates (docs/es1/formats/sound-samples.md#the-expansions-voices).
	/// </summary>
	public static IReadOnlyList<string> LanguageArchives { get; } =
		["FSPEECH.VOL", "PFSPEECH.VOL", "SIMVOICF.VOL", "GSPEECH.VOL", "PGSPEECH.VOL", "SIMVOICG.VOL"];

	private const string KeyjoyPath = @"DATA\KEYJOY.CFG", CareersLogPath = @"BAR\NAMES.LOG";

	private static readonly string ArchivePath = VolumeGroup.ArchiveFolderName;
	private static readonly string ExpansionArchivePath = $@"{ArchivePath}\{Es1Build.ExpansionArchiveName}";
	private static readonly string[] Programs = [RetailGameDetector.Es1Marker, "DBSIM.EXE", "DETECT.EXE", "ESCD.EXE"];

	private readonly GameDisc _source;

	private Es1ExpansionInstaller(GameDisc source) {
		_source = source;
	}

	/// <summary>
	/// An installer for a disc, or null when it holds no <see cref="ScriptPath"/> or no <c>VOL\PZONES1.VOL</c>.
	/// </summary>
	/// <param name="source">The disc.</param>
	public static Es1ExpansionInstaller? Identify(GameDisc source) =>
		source.FileExists(ScriptPath) && source.FileExists(ExpansionArchivePath) ? new Es1ExpansionInstaller(source) : null;

	/// <summary>
	/// The layout the script takes for <paramref name="installRoot"/>: <see cref="Layout.Minimum"/> without
	/// <c>vol\simvol0.vol</c>, <see cref="Layout.Medium"/> without <c>vol\zones.vol</c>, <see cref="Layout.Maximum"/> with
	/// both; null for a folder without <see cref="GameArchivePath"/>, which the script refuses.
	/// </summary>
	/// <param name="installRoot">The Metaltech: Earthsiege install the expansion goes over.</param>
	public static Layout? LayoutOf(string installRoot) =>
		!Has(installRoot, GameArchivePath) ? null
		: !Has(installRoot, $@"{ArchivePath}\SIMVOL0.VOL") ? Layout.Minimum
		: !Has(installRoot, $@"{ArchivePath}\ZONES.VOL") ? Layout.Medium
		: Layout.Maximum;

	/// <summary>
	/// What the script does to <paramref name="installRoot"/>, in its layout (<see cref="LayoutOf"/>), as paths on the
	/// disc and under the install (docs/es1/shell/launcher.md#the-expansions-installer), with the
	/// <see cref="LanguageArchives"/> added to the maximum layout's copies. <c>ES.BAT</c>, where the layout writes one, is
	/// <see cref="Es1Installer.EsBat"/>'s for the matching size.
	/// A later copy to the same name replaces the earlier, as DOS's <c>copy</c> does, and a delete of a file the plan then
	/// copies is a replacement.
	/// </summary>
	/// <param name="installRoot">The Metaltech: Earthsiege install the expansion goes over.</param>
	/// <exception cref="InvalidOperationException">The folder has no <see cref="GameArchivePath"/>.</exception>
	public DiscCopy.OverPlan Plan(string installRoot) {
		var layout = LayoutOf(installRoot)
			?? throw new InvalidOperationException($"Can't find EarthSiege installed in {installRoot}: it has no {GameArchivePath}.");
		var copies = new List<(string Source, string Destination)>();
		var deletes = new List<string>();
		var writes = new List<(string Destination, byte[] Bytes)>();
		void Add(string source, string destination) {
			copies.RemoveAll(file => file.Destination.Equals(destination, StringComparison.OrdinalIgnoreCase));
			copies.Add((source, destination));
		}

		void AddFolder(string folder, string into, string pattern = "*.*") {
			foreach (string name in _source.FileNames(folder).Where(name => DosMatch(name, pattern)).Order(StringComparer.OrdinalIgnoreCase)) {
				Add($@"{folder}\{name}", into.Length == 0 ? name : $@"{into}\{name}");
			}
		}

		void DeleteIfThere(string path) {
			if (Has(installRoot, path)) {
				deletes.Add(path);
			}
		}

		string esBat;
		if (layout == Layout.Maximum) {
			// :maxInst. With data\addr.bat it goes on at once to ES.BAT; without it, the floppy upgrade is left out.
			esBat = Es1Installer.EsBat(Es1Installer.Size.Full);
		} else if (Has(installRoot, $@"{ArchivePath}\SIMPATCH.VOL")) {
			// "Patch detected".
			deletes.Add($@"{ArchivePath}\SIMPATCH.VOL");
			DeleteIfThere($@"{ArchivePath}\PSHELL1.VOL");
			foreach (string program in new[] { "DBSIM.EXE", "ESCD.EXE", RetailGameDetector.Es1Marker }) {
				DeleteIfThere(program);
			}

			esBat = Es1Installer.EsBat(Es1Installer.Size.Minimum);
		} else {
			esBat = "";
		}

		if (esBat.Length > 0) {
			writes.Add((Es1EsBat.FileName, Encoding.Latin1.GetBytes(esBat)));
		}

		AddFolder("BAR", "BAR");
		AddFolder("DATA", "DATA");
		Add(@"SOS\DRUM32.DIG", @"SOS\DRUM32.DIG");
		AddFolder("TAPES", "TAPES", "DEMO?.TAP");
		if (layout != Layout.Minimum) {
			var archives = new List<string> { "SIMLANG.VOL", "SIMPATCH.VOL" };
			if (layout == Layout.Maximum) {
				archives.AddRange(["PSHELL0.VOL", "PSHELL1.VOL", "PSHELL2.VOL", "PZONES.VOL", Es1Build.ExpansionArchiveName, "PSPEECH.VOL"]);
			}

			foreach (string name in archives) {
				Add($@"{ArchivePath}\{name}", $@"{ArchivePath}\{name}");
			}

			DeleteIfThere($@"{ArchivePath}\T.VOL");
		}

		if (layout == Layout.Maximum) {
			// "Speech volumes may not exist if upgrading floppy version."
			foreach (string name in new[] { "SIMVOICE.VOL", "SPEECH.VOL" }.Where(name => !Has(installRoot, $@"{ArchivePath}\{name}"))) {
				Add($@"{ArchivePath}\{name}", $@"{ArchivePath}\{name}");
			}

			foreach (string name in LanguageArchives) {
				Add($@"{ArchivePath}\{name}", $@"{ArchivePath}\{name}");
			}
		}

		AddFolder(@"INSTALL\ENGLISH", "INSTALL");
		AddFolder("STUFF", "");
		if (layout == Layout.Maximum) {
			foreach (string program in Programs) {
				Add(program, program);
			}
		}

		KeepPlayerFiles(installRoot, copies, writes);
		deletes.RemoveAll(path => copies.Any(file => file.Destination.Equals(path, StringComparison.OrdinalIgnoreCase)));
		return new DiscCopy.OverPlan(copies, writes, deletes);
	}

	/// <summary>
	/// <b>This engine's own:</b> changes a plan so that it keeps what the player has set or made, which retail's installer
	/// overwrites. The disc's <c>BAR\NAMES.LOG</c>, a careers log with no careers, is copied only where there is none. The
	/// disc's <c>DATA\KEYJOY.CFG</c> is not copied over the expansion's own, known by its <c>PEDALS</c>; over the base game's
	/// it is, with the player's reversed <c>TILT</c> and <c>BACKTURN</c> carried into it. <c>MISSILE</c> is not carried: the
	/// base game ships it reversed and the expansion does not, so a reversed one is the base game's default, and one the
	/// player changed is already the expansion's.
	/// </summary>
	/// <param name="installRoot">The install the expansion goes over.</param>
	/// <param name="copies">The plan's copies, changed in place.</param>
	/// <param name="writes">The plan's writes, changed in place.</param>
	private void KeepPlayerFiles(string installRoot, List<(string Source, string Destination)> copies, List<(string Destination, byte[] Bytes)> writes) {
		if (Has(installRoot, CareersLogPath)) {
			copies.RemoveAll(file => file.Destination.Equals(CareersLogPath, StringComparison.OrdinalIgnoreCase));
		}

		int keyjoy = copies.FindIndex(file => file.Destination.Equals(KeyjoyPath, StringComparison.OrdinalIgnoreCase));
		if (keyjoy < 0 || !Has(installRoot, KeyjoyPath)) {
			return;
		}

		string players = File.ReadAllText(CaseInsensitivePath.Combine(installRoot, KeyjoyPath), Encoding.Latin1);
		if (Es1KeyjoyConfig.HasPedals(players)) {
			copies.RemoveAt(keyjoy);
			return;
		}

		var set = Es1KeyjoyConfig.Parse(players);
		if ((!set.TiltReversed && !set.BackturnReversed) || _source.OpenRead(copies[keyjoy].Source) is not { } stream) {
			return;
		}

		using var reader = new StreamReader(stream, Encoding.Latin1);
		string text = reader.ReadToEnd();
		if (set.TiltReversed) {
			text = Es1KeyjoyConfig.WithTilt(text, reversed: true, expansion: true);
		}

		if (set.BackturnReversed) {
			text = Es1KeyjoyConfig.WithBackturn(text, reversed: true, expansion: true);
		}

		writes.Add((copies[keyjoy].Destination, Encoding.Latin1.GetBytes(text)));
		copies.RemoveAt(keyjoy);
	}

	/// <summary>The bytes <see cref="Plan"/> copies for <paramref name="installRoot"/> (<see cref="DiscCopy.PlanBytes"/>).</summary>
	/// <param name="installRoot">The Metaltech: Earthsiege install the expansion goes over.</param>
	public long PlanBytes(string installRoot) => DiscCopy.PlanBytes(_source, Plan(installRoot).Copies);

	/// <summary>
	/// Puts <see cref="Plan"/> into <paramref name="installRoot"/>, staged (<see cref="DiscCopy.CopyOver"/>): a failure or a
	/// cancellation leaves the install as it was.
	/// </summary>
	/// <param name="installRoot">The Metaltech: Earthsiege install the expansion goes over.</param>
	/// <param name="progress">Told how far the copy has got.</param>
	/// <param name="cancellation">Stops the copy before anything in the install has changed.</param>
	/// <exception cref="InvalidOperationException">The folder has no <see cref="GameArchivePath"/>, a file the plan lists
	/// is not on the disc, or there is not room for it.</exception>
	public void Install(string installRoot, IProgress<InstallProgress>? progress = null, CancellationToken cancellation = default) =>
		DiscCopy.CopyOver(_source, installRoot, Plan(installRoot), progress, cancellation);

	private static bool Has(string installRoot, string relativePath) => File.Exists(CaseInsensitivePath.Combine(installRoot, relativePath));

	/// <summary>
	/// Whether a name matches a DOS wildcard: the name and the extension matched apart, <c>?</c> one character and
	/// <c>*</c> any run, ignoring case, so <c>*.*</c> takes a file with no extension too (<c>STUFF\M1</c>).
	/// </summary>
	/// <param name="name">The file's name.</param>
	/// <param name="pattern">The wildcard.</param>
	private static bool DosMatch(string name, string pattern) {
		static (string Stem, string Extension) Split(string s) {
			int dot = s.LastIndexOf('.');
			return dot < 0 ? (s, "") : (s[..dot], s[(dot + 1)..]);
		}

		static bool Part(string text, string wildcard) =>
			Regex.IsMatch(text, "^" + Regex.Escape(wildcard).Replace(@"\*", ".*").Replace(@"\?", ".") + "$", RegexOptions.IgnoreCase);

		var (stem, extension) = Split(name);
		var (stemPattern, extensionPattern) = Split(pattern);
		return Part(stem, stemPattern) && Part(extension, extensionPattern);
	}
}
