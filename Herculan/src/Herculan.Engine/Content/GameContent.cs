using HercWorks.Core.Io;
using HercWorks.Vol;
using HercWorks.Vol.Io;

namespace Herculan.Engine.Content;

/// <summary>
/// The engine's resource layer: mounts the game's own <c>.VOL</c> archives and resolves
/// <c>folder\name</c> lookups against them, which is how DBSIM addresses everything it loads
/// (<c>dat\zone504</c>, <c>dba\zone504.dba</c>, <c>dts\samson.dts</c>, ...). DBSIM builds each such
/// path with <c>ResourcePath_BuildFolderName</c> (<c>00492ae0</c>).
///
/// <para><see cref="MountInstall"/> mounts the archives the program would, in its search order
/// (docs/retail/formats/vol-archive.md, "Which archives are mounted").</para>
///
/// <para>A file on disk at <c>folder\name</c> under the install answers before any archive, as
/// <c>VolRStream_Open</c> (VSHELL <c>00402d25</c>, DBSIM <c>00472fdc</c>) tries <c>_open</c> on the relative path
/// first (docs/retail/formats/vol-archive.md#loose-files-on-disk-carry-no-prefix). Such a file is content-only, as
/// HercWorks saves it, and is looked for at every <see cref="Read"/> and <see cref="Contains"/>, as retail looks at
/// every open. Only the install is searched, never the disc. The path is matched ignoring case
/// (<see cref="CaseInsensitivePath"/>), as the DOS and Windows file systems retail ran on match it.</para>
///
/// <para>It also carries the program's <see cref="Language"/>, which the readers of translated resources take
/// their folder or extension from.</para>
///
/// <para>Parsing is <see cref="VolFileReader"/>'s, in HercWorks.Vol, and the search order and lookup are
/// <see cref="VolumeGroup"/>'s, in HercWorks.Core; this type adds the disc, the loose files and the language.</para>
/// </summary>
public sealed class GameContent {
	private readonly VolumeGroup _group;
	private readonly string _installRoot;

	private GameContent(string installRoot, VolumeGroup group, GameLanguage language) {
		_installRoot = installRoot;
		_group = group;
		Language = language;
	}

	/// <summary>The language the program runs in, which its caller worked out when mounting.</summary>
	public GameLanguage Language { get; }

	/// <summary>The install root the archives were mounted from.</summary>
	public string InstallRoot => _installRoot;

	/// <summary>Names of the archives mounted, in the order they are searched.</summary>
	public IReadOnlyList<string> MountedArchives =>
		_group.Archives.Select(v => v.FileName ?? "<unnamed>").ToList();

	/// <summary>
	/// Mounts what a program — <see cref="Voln.DbsimProgram"/> or
	/// <see cref="Voln.VshellProgram"/> — would of the install and of its open
	/// disc, which may be an image (<see cref="GameDisc"/>); null mounts the install alone. Every
	/// archive is read into memory, so the disc can be closed once this returns. The language becomes
	/// <see cref="Language"/>.
	///
	/// <para><c>VolumeGroup_SetGroup</c> (<c>00467bd4</c>) scans <c>vol\*.vol</c> under the current
	/// directory, which is the install, and then under the <c>drive.cfg</c> directory, here the disc:
	/// both programs pass 0 for its directory-first argument. The order and admission rules are
	/// <see cref="VolumeGroup"/>'s.</para>
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="disc">The open disc, or null to mount the install alone.</param>
	/// <param name="program">The program mounted: <see cref="Voln.DbsimProgram"/> or <see cref="Voln.VshellProgram"/>.</param>
	/// <param name="language">The game's language.</param>
	/// <param name="maxArchives">The most archives the program's group holds, ES2's <see cref="VolumeGroup.MaxArchives"/> unless given.</param>
	public static GameContent MountInstall(string installRoot, GameDisc? disc, uint program, GameLanguage language,
			int maxArchives = VolumeGroup.MaxArchives) {
		var builder = new VolumeGroup.Builder(maxArchives);
		string installArchives = VolumeGroup.ArchiveDirectory(installRoot);
		builder.AddDirectory(installArchives, program);

		if (disc != null) {
			foreach (string name in disc.ArchiveNames().Order(StringComparer.OrdinalIgnoreCase)) {
				string relative = Path.Combine(VolumeGroup.ArchiveFolderName, name);
				using var stream = disc.OpenRead(relative);
				if (stream == null || (VolFileReader.ReadProgramMask(stream) & program) is null or 0
						|| !builder.Admits(name, disc.Describe(relative))) {
					continue;
				}

				var bytes = new byte[stream.Length];
				stream.Position = 0;
				stream.ReadExactly(bytes);
				builder.Add(VolFileReader.ParseVolBytes(name, bytes, disc.Describe(relative)));
			}
		}

		if (builder.Count == 0) {
			throw new FileNotFoundException(
				$"No game archives for program mask 0x{program:x} in {installArchives}"
				+ (disc != null ? $" or {disc.Describe(VolumeGroup.ArchiveFolderName)}." : "."));
		}

		return new GameContent(installRoot, builder.Build(), language);
	}

	/// <summary>
	/// Reads one resource's bytes: the loose file in the install if there is one, else the first mounted archive's
	/// entry, else null. The folder and name are matched case-insensitively,
	/// matching the original's own <c>_stricmp</c>-based resource resolution.
	/// </summary>
	/// <param name="folder">The resource's folder.</param>
	/// <param name="name">The resource's name.</param>
	public byte[]? Read(string folder, string name) =>
		LooseFile(folder, name) is { } path ? File.ReadAllBytes(path)
		: _group.Find(folder, name)?.RawBytes;

	/// <summary>
	/// Reads one resource's bytes from the first mounted archive that holds it, passing over a loose file in the install,
	/// or null: the file as it shipped, for a reader that must not see what has been saved over it.
	/// </summary>
	public byte[]? ReadArchived(string folder, string name) =>
		_group.Find(folder, name)?.RawBytes;

	/// <summary>
	/// Same as <see cref="Read"/> but throws with the resolved resource path when the entry is
	/// missing — for callers where a missing file means the install is wrong, not a condition to
	/// handle.
	/// </summary>
	public byte[] ReadRequired(string folder, string name) =>
		Read(folder, name) ?? throw new FileNotFoundException(
			$"Resource '{Key(folder, name)}' not present in {_installRoot} or any mounted archive " +
			$"({string.Join(", ", MountedArchives)}).");

	/// <summary>Whether the install has this resource as a loose file or any mounted archive contains it.</summary>
	public bool Contains(string folder, string name) =>
		_group.Find(folder, name) != null || LooseFile(folder, name) != null;

	/// <summary>
	/// Every resource name the mounted archives hold in one folder, by name. Loose files are not listed: neither
	/// program enumerates a resource folder, so this serves tooling and probes.
	/// </summary>
	public IEnumerable<string> ListFolder(string folder) => _group.ListFolder(folder);

	// The install's file at folder\name, or null when there is none.
	private string? LooseFile(string folder, string name) {
		string path = CaseInsensitivePath.Combine(_installRoot, folder, name);
		return File.Exists(path) ? path : null;
	}

	private static string Key(string folder, string name) => $"{folder}\\{name}";
}
