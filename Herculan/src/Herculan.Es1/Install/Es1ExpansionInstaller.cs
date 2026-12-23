using System.Text;
using System.Text.RegularExpressions;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform;
using Herculan.Engine.Content;
using Herculan.Engine.Install;

namespace Herculan.Es1.Install;

/// <summary>
/// Installs the expansion pack, Earthsiege Battleset 1, from its CD, the <c>ESMD</c> disc, over a Metaltech: Earthsiege
/// install: what the disc's <c>INSTALL\ENGLISH\INSTALL.SCR</c> copies, deletes and writes in the layout it takes by the
/// install it finds, its <c>minInst</c>, <c>medInst</c> and <c>maxInst</c> branches
/// (docs/es1/shell/launcher.md#the-expansions-installer). Nothing on the disc is run, and the script is not parsed:
/// <see cref="Plan"/> is this engine's encoding of it.
///
/// <para>This engine's choices (docs/herculan/plan-es1-expansion.md, decisions 9, 11, 15, 16 and 18): the
/// <c>maxInst</c> branch for an install without <c>data\addr.bat</c>, which retail takes for a floppy one, is left out;
/// the full layout also copies the six French and German archives retail's leaves on the disc
/// (<see cref="LanguageArchives"/>), where the minimum and medium layouts read them from the disc; <c>INSTALL.BAT</c>'s
/// <c>soundset</c> is not stood in for, so <c>RESOURCE.CFG</c> stays as the install has it; and the copy is staged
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
	/// disc and under the install:
	/// <list type="bullet">
	/// <item>in the minimum and medium layouts, for an install with <c>vol\simpatch.vol</c>, which the script takes for a
	/// patched one: <c>vol\simpatch.vol</c>, <c>vol\pshell1.vol</c>, <c>dbsim.exe</c>, <c>escd.exe</c> and
	/// <c>go.exe</c> deleted where they are, and <c>ES.BAT</c> written as the base installer's minimum and medium sizes
	/// write it (<see cref="Es1Installer.EsBat"/>); in the maximum layout, <c>ES.BAT</c> written as the base's full size
	/// writes it;</item>
	/// <item>every file of the disc's <c>BAR</c> and <c>DATA</c>, <c>SOS\DRUM32.DIG</c> and <c>TAPES\DEMO?.TAP</c>;</item>
	/// <item>in the medium and maximum layouts <c>VOL\SIMLANG.VOL</c> and <c>VOL\SIMPATCH.VOL</c>, and in the maximum
	/// <c>PSHELL0</c>–<c>2</c>, <c>PZONES</c>, <c>PZONES1</c> and <c>PSPEECH</c>; then <c>vol\t.vol</c> deleted; then in
	/// the maximum <c>SIMVOICE.VOL</c> and <c>SPEECH.VOL</c> where the install lacks them, and the
	/// <see cref="LanguageArchives"/>;</item>
	/// <item>the files of <c>INSTALL\ENGLISH</c> into <c>INSTALL</c> and of <c>STUFF</c> into the root, <c>M1</c> among
	/// them;</item>
	/// <item>in the maximum layout the four programs.</item>
	/// </list>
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
			// :maxInst. With data\addr.bat it goes on at once to ES.BAT; without it, the floppy upgrade is left out (decision 9).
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

		deletes.RemoveAll(path => copies.Any(file => file.Destination.Equals(path, StringComparison.OrdinalIgnoreCase)));
		return new DiscCopy.OverPlan(copies, writes, deletes);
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
	/// <exception cref="InvalidOperationException">The folder has no <see cref="GameArchivePath"/>, a file the plan names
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
