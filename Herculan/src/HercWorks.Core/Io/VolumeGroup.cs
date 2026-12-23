using HercWorks.Vol;
using HercWorks.Vol.Io;

namespace HercWorks.Core.Io;

/// <summary>
/// The archives a program mounts, in its search order, and the <c>folder\name</c> lookup over them: what
/// <c>VolumeGroup_SetGroup</c> (<c>00467bd4</c>) and <c>VolumeGroup_AddVolume</c> (<c>00467e90</c>) build
/// (docs/retail/formats/vol-archive.md, "Which archives are mounted"; ES1's in docs/es1/formats/streams.md#the-volume-group).
/// A <see cref="Builder"/> loads the archives; <see cref="Find"/> answers from the first in search order that holds the
/// entry.
///
/// <para>Archives are added in load order. The search order is by descending <see cref="Voln.VolOrderNum"/>, and of two
/// equal archives the first loaded is searched first, as <c>VolumeGroup_AddVolume</c> inserts each loaded archive after
/// every one of equal or higher precedence. A directory is listed by name where <c>findfirst</c> lists it in the file
/// system's order; <see cref="Builder.AddDirectory"/> says what that changes. Names are compared ignoring case, where
/// retail's comparison is exact.</para>
/// </summary>
public sealed class VolumeGroup {
	/// <summary>
	/// The most archives an ES2 program's volume group holds (<c>VolumeGroup_SetGroup</c>, <c>00467bd4</c>). An ES1 program
	/// gives its own to the <see cref="Builder"/> (docs/es1/formats/streams.md#the-volume-group).
	/// </summary>
	public const int MaxArchives = 0x1e;

	/// <summary>The archive file pattern both games' programs scan for.</summary>
	public const string ArchivePattern = "*.vol";

	/// <summary>The archive subfolder inside an install root, and on a disc.</summary>
	public const string ArchiveFolderName = "VOL";

	private readonly Dictionary<string, VolEntry> _entries = new(StringComparer.OrdinalIgnoreCase);

	private VolumeGroup(IReadOnlyList<Voln> searchOrder) {
		Archives = searchOrder;
		foreach (var vol in searchOrder) {
			foreach (var entry in vol.FilesSet) {
				// Folder labels come out of the VOL header already stripped of their '\' separator
				// (see VolFileReader.GenerateFolderList), so the key is just "dir\name".
				if (entry.FileName != null && vol.Folders.TryGetValue(entry.DirIdx, out var folder)) {
					_entries.TryAdd(Key(folder.Label, entry.FileName.Trim()), entry);
				}
			}
		}
	}

	/// <summary>The archives mounted, in the order they are searched.</summary>
	public IReadOnlyList<Voln> Archives { get; }

	/// <summary>The <see cref="ArchiveFolderName"/> directory inside an install root or a disc's root.</summary>
	public static string ArchiveDirectory(string root) => CaseInsensitivePath.Combine(root, ArchiveFolderName);

	/// <summary>
	/// The entry the program reads at a folder and name: the first in search order, or null when no archive holds one. Its
	/// <see cref="VolEntry.ArchiveName"/> names the archive that answered.
	/// </summary>
	/// <param name="folder">The folder half of the <c>folder\name</c> the program asks for.</param>
	/// <param name="name">The entry's file name within <paramref name="folder"/>.</param>
	public VolEntry? Find(string folder, string name) => _entries.GetValueOrDefault(Key(folder, name));

	/// <summary>
	/// Every resource name the archives hold in one folder, by name, each once. Neither game's programs enumerate a
	/// resource folder, so this serves tooling and probes.
	/// </summary>
	public IEnumerable<string> ListFolder(string folder) {
		string prefix = folder + "\\";
		return _entries.Keys
			.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			.Select(k => k.Substring(prefix.Length))
			.OrderBy(n => n, StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Mounts the archives a program would mount out of each root's <see cref="ArchiveFolderName"/> folder in turn.
	/// </summary>
	/// <param name="program"><see cref="Voln.DbsimProgram"/> or <see cref="Voln.VshellProgram"/>.</param>
	/// <param name="roots">The roots, in mount order; a null root, or one without the folder, is passed over.</param>
	/// <exception cref="FileNotFoundException">No root holds an archive for <paramref name="program"/>.</exception>
	public static VolumeGroup Mount(uint program, params string?[] roots) {
		var builder = new Builder();
		foreach (string? root in roots) {
			if (root != null) {
				builder.AddDirectory(ArchiveDirectory(root), program);
			}
		}

		return builder.Count > 0 ? builder.Build() : throw new FileNotFoundException(
			$"No game archives for program mask 0x{program:x} in {string.Join(" or ", roots.OfType<string>().Select(ArchiveDirectory))}.");
	}

	private static string Key(string folder, string name) => $"{folder}\\{name}";

	/// <summary>Loads archives in load order, then <see cref="Build"/>s the group.</summary>
	/// <param name="maxArchives">The most archives the group holds: <see cref="MaxArchives"/>, or the program's own.</param>
	public sealed class Builder(int maxArchives = MaxArchives) {
		private readonly List<Voln> _loaded = [];

		/// <summary>How many archives have been added.</summary>
		public int Count => _loaded.Count;

		/// <summary>
		/// Whether an archive would be added. <c>VolumeGroup_SetGroup</c> skips a file whose name an archive already loaded
		/// carries. Retail stops before scanning when the group already holds its limit, but adding past that during a scan
		/// writes beyond its array; this refuses at the limit and says so.
		/// </summary>
		/// <param name="name">The archive's name.</param>
		/// <param name="where">What the refusal names the archive by.</param>
		public bool Admits(string name, string where) {
			if (_loaded.Any(vol => string.Equals(vol.FileName, name, StringComparison.OrdinalIgnoreCase))) {
				return false;
			}

			if (_loaded.Count == maxArchives) {
				Console.Error.WriteLine($"Not mounting {where}: a program holds at most {maxArchives} archives.");
				return false;
			}

			return true;
		}

		/// <summary>Adds an archive <see cref="Admits"/> accepted, after every one added before it.</summary>
		public void Add(Voln vol) => _loaded.Add(vol);

		/// <summary>
		/// Adds every archive in a directory that a program mounts, by name. Name order changes nothing for ES2's retail data:
		/// every <c>folder\name</c> two equal-precedence archives of one program share has the same content in both, in v1.0 and
		/// in v1.10. ES1's simulator's <c>SIMVOL0</c> and <c>ZONES</c> differ in <c>ZONE6</c> and <c>ZONE8</c>, and name order is
		/// the order each of ES1's install layouts loads them in (docs/es1/formats/streams.md#the-volume-group).
		/// </summary>
		/// <param name="directory">The directory to scan; a missing one adds nothing.</param>
		/// <param name="program">The program bit an archive's program mask must have.</param>
		public void AddDirectory(string directory, uint program) {
			if (!Directory.Exists(directory)) {
				return;
			}

			var options = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive };
			foreach (string path in Directory.GetFiles(directory, ArchivePattern, options)
					.OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)) {
				if ((VolFileReader.ReadProgramMask(path) & program) is not (null or 0) && Admits(Path.GetFileName(path), path)) {
					Add(VolFileReader.ParseVolFile(path));
				}
			}
		}

		/// <summary>The group of the archives added, in search order.</summary>
		// OrderByDescending is stable, which keeps load order among equal precedences.
		public VolumeGroup Build() => new(_loaded.OrderByDescending(vol => vol.VolOrderNum).ToList());
	}
}
