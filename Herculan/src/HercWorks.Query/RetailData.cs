using HercWorks.Core.Data.File;
using HercWorks.Core.Data.File.Cfg;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Gau;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io;
using HercWorks.Core.Io.Transform;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Dbsim;
using HercWorks.Vol;
using HercWorks.Vol.Io;

namespace HercWorks.Query;

/// <summary>One retail mission: its <c>.MSN</c> and the <c>.ENG</c> beside it.</summary>
/// <param name="Name">The file name without its extension, <c>C4_09</c>.</param>
/// <param name="File">The parsed <c>.MSN</c>.</param>
/// <param name="Text">The parsed <c>.ENG</c>.</param>
/// <param name="MsnBytes">The <c>.MSN</c> as stored, for a query that runs the mission load over it.</param>
/// <param name="EngBytes">The <c>.ENG</c> as stored, or null when the mission has none.</param>
internal sealed record Mission(string Name, MissionFile File, MissionStringFile? Text, byte[] MsnBytes, byte[]? EngBytes);

/// <summary>
/// One retail ES1 mission, its <c>.MSN</c> read by <see cref="Es1MissionFileTransformer"/> and the
/// <c>.ENG</c> beside it by <see cref="Es1MissionTextTransformer"/>.
/// </summary>
/// <param name="Name">The file name without its extension, <c>SM_SCR01</c>.</param>
/// <param name="File">The parsed <c>.MSN</c>.</param>
/// <param name="Text">The shell's briefing, objectives and debriefings, or null when the mission has no <c>.ENG</c>.</param>
internal sealed record Es1Mission(string Name, Es1MissionFile File, Es1MissionText? Text) {
	/// <summary>Whether the file is in the other layout (<see cref="Es1MissionFile.HeaderWords"/> set).</summary>
	public bool OtherLayout => File.HeaderWords != null;
}

/// <summary>One mission's record counts, for <c>missions</c>.</summary>
/// <param name="Mission">The mission's name.</param>
/// <param name="Conditions">Its row-1 record count.</param>
/// <param name="Mechs">Its row #12 record count.</param>
/// <param name="Flyers">Its row #13 record count.</param>
/// <param name="Bases">Its row #14 record count.</param>
/// <param name="Groups">Its row #16 record count.</param>
/// <param name="TextRecords">The <c>.ENG</c>'s record count, null when the mission has none.</param>
internal sealed record MissionSummary(string Mission, int Conditions, int Mechs, int Flyers, int Bases, int Groups, int? TextRecords);

/// <summary>One ES1 mission's record count in each of its eleven rows, in file order, for <c>missions</c>.</summary>
internal sealed record Es1MissionSummary(string Mission, bool OtherLayout, IReadOnlyList<int> Rows);

/// <summary>One chassis: a <c>MECHS.NAM</c> entry and the <c>dat\&lt;name&gt;.DAT</c> type record it names.</summary>
/// <param name="Index">Its position in <c>MECHS.NAM</c>, which is its mech type index.</param>
/// <param name="Name">The chassis' <c>MECHS.NAM</c> name.</param>
/// <param name="Record">
/// The parsed record, of the install's <see cref="ChassisModel"/>: a <see cref="HercSimDat"/> or an
/// <see cref="Es1HercSimDat"/>. Null when the archive has no such file.
/// </param>
/// <param name="Bytes">The record as stored, null when the archive has no such file.</param>
internal sealed record Chassis(int Index, string Name, object? Record, byte[]? Bytes);

/// <summary>One ES1 chassis' cockpit layout: a <c>MECHS.NAM</c> entry and the <c>gau\&lt;name&gt;.GAU</c> it names.</summary>
/// <param name="Index">Its position in <c>MECHS.NAM</c>, which is its mech type index.</param>
/// <param name="Name">The chassis' <c>MECHS.NAM</c> name.</param>
/// <param name="File">The parsed layout, as read; null when the archive has no such file.</param>
internal sealed record CockpitLayout(int Index, string Name, Es1GauFile? File);

/// <summary>
/// Everything a query reads out of an install, parsed by HercWorks.Core: every <c>MSN\*.MSN</c> and its
/// <c>.ENG</c>, and the type tables that name what the rosters place — <c>dat\BASES.DAT</c>, <c>nam\MECHS.NAM</c>,
/// <c>nam\FLYERS.NAM</c> and <c>str\STRINGS0.STR</c> — and the <c>dat\&lt;name&gt;.DAT</c> chassis record of every
/// <c>MECHS.NAM</c> name; for ES1 also every name's <c>gau\&lt;name&gt;.GAU</c> cockpit layout.
///
/// <para>The install's game is <see cref="RetailGameDetector.Detect"/>'s. An ES1 install's missions are
/// read by <see cref="Es1MissionFileTransformer"/> into <see cref="Es1Missions"/>, each with its
/// <c>.ENG</c>, which holds the shell's briefing rather than rows the load reads
/// (docs/es1/formats/eng-mission-text.md); its <c>BASES.DAT</c> by <see cref="Es1BasesDatTransformer"/>.
/// <see cref="Missions"/> then is empty.</para>
///
/// <para>Each file is the one the simulator reads: the simulator's <see cref="VolumeGroup"/>, mounted out of the install's
/// <c>VOL</c> folder and then out of the <c>VOL</c> folder of the directory its <c>DATA\drive.cfg</c> names, which is
/// where a v1.10 Minimum install leaves them, and searched in its order. So an expansion's <c>PZONES1.VOL</c> missions and
/// its <c>SIMPATCH.VOL</c> chassis are read, and of two archives holding one name, the one of higher precedence answers.</para>
/// </summary>
internal sealed class RetailData {
	/// <summary>The archive <see cref="FindDefaultInstall"/> looks for.</summary>
	public const string MissionArchive = "ZONES.VOL";
	public const string ArchiveFolder = VolumeGroup.ArchiveFolderName;

	/// <summary>The <c>STRINGS0.STR</c> groups holding the structure and vehicle type names.</summary>
	public const int StructureNameGroup = 23;
	public const int VehicleNameGroup = 24;

	/// <summary>ES1's <c>STRINGS0.STR</c> group of structure type names (docs/es1/formats/bases-dat.md#the-type-record).</summary>
	public const int Es1StructureNameGroup = 20;

	private RetailData(RetailGame game, string installRoot, IReadOnlyList<string> missionArchives, IReadOnlyList<Mission> missions,
			IReadOnlyList<Es1Mission> es1Missions, BasesDat? bases, Es1BasesDat? es1Bases, NameList? mechs, NameList? flyers,
			StringFile? strings, IReadOnlyList<Chassis> chassis, IReadOnlyList<CockpitLayout> cockpitLayouts) {
		Game = game;
		InstallRoot = installRoot;
		MissionArchives = missionArchives;
		Missions = missions;
		Es1Missions = es1Missions;
		Bases = bases;
		Es1Bases = es1Bases;
		MechNames = mechs;
		FlyerNames = flyers;
		SimStrings = strings;
		Chassis = chassis;
		CockpitLayouts = cockpitLayouts;
	}

	/// <summary>The game the install holds, which decides whether <see cref="Missions"/> or <see cref="Es1Missions"/> is filled.</summary>
	public RetailGame Game { get; }

	public string InstallRoot { get; }
	/// <summary>The archives the missions were read from, in search order.</summary>
	public IReadOnlyList<string> MissionArchives { get; }

	/// <summary>An ES2 install's missions, ordered by name; empty for an ES1 install.</summary>
	public IReadOnlyList<Mission> Missions { get; }

	/// <summary>An ES1 install's missions, ordered by name; empty for an ES2 install.</summary>
	public IReadOnlyList<Es1Mission> Es1Missions { get; }

	/// <summary>Every mission's name, of whichever game the install holds.</summary>
	public IEnumerable<string> MissionNames => Game == RetailGame.Earthsiege1 ? Es1Missions.Select(m => m.Name) : Missions.Select(m => m.Name);

	public BasesDat? Bases { get; }
	public Es1BasesDat? Es1Bases { get; }

	/// <summary>Whether an ES1 install has the Expansion Pack, whose <c>BASES.DAT</c> comes from its own archive.</summary>
	public bool Es1Expansion { get; private init; }
	public NameList? MechNames { get; }
	public NameList? FlyerNames { get; }
	public StringFile? SimStrings { get; }

	/// <summary>One per <c>MECHS.NAM</c> entry, in its order; empty when the simulator's archives have no <c>MECHS.NAM</c>.</summary>
	public IReadOnlyList<Chassis> Chassis { get; }

	/// <summary>The reader of the install's <see cref="Chassis"/> records.</summary>
	public ChassisModel ChassisModel => Game == RetailGame.Earthsiege1 ? ChassisModel.Es1 : ChassisModel.Es2;

	/// <summary>An ES1 install's cockpit layouts, one per <c>MECHS.NAM</c> entry, in its order; empty for an ES2 install.</summary>
	public IReadOnlyList<CockpitLayout> CockpitLayouts { get; }

	/// <summary>
	/// The install to read when none is given: the nearest <c>ES2</c> folder holding
	/// <c>VOL\ZONES.VOL</c>, looking up from the working directory and then from this binary.
	/// </summary>
	public static string? FindDefaultInstall() {
		foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory }) {
			for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent) {
				string candidate = CaseInsensitivePath.Combine(directory.FullName, "ES2");
				if (FindArchive(candidate, MissionArchive) != null) {
					return candidate;
				}
			}
		}

		return null;
	}

	/// <param name="installRoot">The install's folder.</param>
	/// <param name="missionFiles">
	/// Loose <c>.MSN</c> files read as missions beside the archive's, each named by its file name and
	/// with the <c>.ENG</c> next to it, if any — a custom mission in the install's <c>MSN</c> folder.
	/// </param>
	/// <exception cref="FileNotFoundException">The install has no simulator archive, or a mission file does not exist.</exception>
	/// <exception cref="InvalidDataException">A mission file shares its name with a mission already read.</exception>
	public static RetailData Load(string installRoot, IReadOnlyList<string>? missionFiles = null) {
		var group = VolumeGroup.Mount(Voln.DbsimProgram, installRoot, DiscDirectory(installRoot));
		var game = RetailGameDetector.Detect(installRoot);
		var msnTransformer = new MissionFileTransformer();
		var es1MsnTransformer = new Es1MissionFileTransformer();
		var engTransformer = new MissionStringFileTransformer();
		var es1EngTransformer = new Es1MissionTextTransformer();
		var missions = new List<Mission>();
		var es1Missions = new List<Es1Mission>();
		var missionArchives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string fileName in group.ListFolder("MSN")) {
			if (!fileName.EndsWith(".MSN", StringComparison.OrdinalIgnoreCase)) {
				continue;
			}

			var entry = group.Find("MSN", fileName)!;
			missionArchives.Add(entry.ArchiveName ?? "");
			string name = Path.GetFileNameWithoutExtension(fileName);
			byte[] msn = entry.RawBytes ?? throw new InvalidDataException($"{fileName} is empty.");
			if (game == RetailGame.Earthsiege1) {
				byte[]? es1Eng = group.Find("MSN", name + ".ENG")?.RawBytes;
				es1Missions.Add(new Es1Mission(name.ToUpperInvariant(), es1MsnTransformer.Parse(msn)
					?? throw new InvalidDataException($"{fileName} is empty."), es1Eng != null ? es1EngTransformer.Parse(es1Eng) : null));
				continue;
			}

			var file = msnTransformer.Parse(msn)
				?? throw new InvalidDataException($"{fileName} is empty.");
			byte[]? eng = group.Find("MSN", name + ".ENG")?.RawBytes;
			var text = eng != null ? engTransformer.Parse(eng) : null;
			missions.Add(new Mission(name.ToUpperInvariant(), file, text, msn, eng));
		}

		foreach (string path in missionFiles ?? []) {
			if (!File.Exists(path)) {
				throw new FileNotFoundException($"No mission file {path}.");
			}

			string name = Path.GetFileNameWithoutExtension(path).ToUpperInvariant();
			if (missions.Any(m => m.Name == name)) {
				throw new InvalidDataException($"{path} has the name of a mission already read, {name}.");
			}

			byte[] msn = File.ReadAllBytes(path);
			var file = msnTransformer.Parse(msn)
				?? throw new InvalidDataException($"{path} is empty.");
			string engPath = Path.ChangeExtension(path, ".ENG");
			byte[]? eng = File.Exists(engPath) ? File.ReadAllBytes(engPath) : null;
			var text = eng != null ? engTransformer.Parse(eng) : null;
			missions.Add(new Mission(name, file, text, msn, eng));
		}

		missions.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
		es1Missions.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

		BasesDat? bases = null;
		Es1BasesDat? es1Bases = null;
		bool es1Expansion = false;
		if (group.Find("DAT", "BASES.DAT") is { RawBytes: { } b } basesEntry) {
			try {
				if (game == RetailGame.Earthsiege1) {
					es1Expansion = TransformerRegistry.IsEs1Patch(basesEntry);
					es1Bases = new Es1BasesDatTransformer(es1Expansion).Parse(b);
				} else {
					bases = new BasesDatTransformer().Parse(b);
				}
			} catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException) {
				Console.Error.WriteLine($"Structure names unavailable: {basesEntry.ArchiveName}'s BASES.DAT does not read ({ex.Message}).");
			}
		}

		var mechs = group.Find("NAM", "MECHS.NAM") is { RawBytes: { } m } ? new NameListTransformer().Parse(m) : null;
		var flyers = group.Find("NAM", "FLYERS.NAM") is { RawBytes: { } f } ? new NameListTransformer().Parse(f) : null;
		var strings = group.Find("STR", "STRINGS0.STR") is { RawBytes: { } s } ? new StringFileTransformer().Parse(s) : null;
		var model = game == RetailGame.Earthsiege1 ? ChassisModel.Es1 : ChassisModel.Es2;
		var chassis = new List<Chassis>();
		var cockpitLayouts = new List<CockpitLayout>();
		string[] names = mechs?.Names ?? [];
		for (int i = 0; i < names.Length; i++) {
			byte[]? record = group.Find("DAT", names[i] + ".DAT")?.RawBytes;
			chassis.Add(new Chassis(i, names[i], record != null ? model.Parse(record) : null, record));
			if (game == RetailGame.Earthsiege1) {
				byte[]? layout = group.Find("GAU", names[i] + ".GAU")?.RawBytes;
				cockpitLayouts.Add(new CockpitLayout(i, names[i], layout != null ? new Es1GauFileTransformer().Parse(layout) : null));
			}
		}

		var archiveOrder = group.Archives.Select(v => v.FileName ?? "").Where(missionArchives.Contains).ToList();
		return new RetailData(game, Path.GetFullPath(installRoot), archiveOrder, missions, es1Missions,
			bases, es1Bases, mechs, flyers, strings, chassis, cockpitLayouts) { Es1Expansion = es1Expansion };
	}

	/// <summary>A string table of the simulator's archives, from the one of highest precedence that holds it, or null when none does.</summary>
	/// <param name="installRoot">The install.</param>
	/// <param name="name">
	/// The table's file name in the <c>str</c> folder, or <c>folder\name</c>; <c>.STR</c> is added when it has no extension.
	/// </param>
	public static StringFile? LoadSimStrings(string installRoot, string name) {
		int slash = name.LastIndexOf('\\');
		string folder = slash < 0 ? "STR" : name[..slash];
		string file = name[(slash + 1)..];
		file = Path.HasExtension(file) ? file : file + ".STR";
		return VolumeGroup.Mount(Voln.DbsimProgram, installRoot, DiscDirectory(installRoot)).Find(folder, file) is { RawBytes: { } bytes }
			? new StringFileTransformer().Parse(bytes)
			: null;
	}

	/// <summary>
	/// The name a structure type's MFD readout gives it. ES2's: <c>STRINGS0.STR</c> group 23 or 24, picked
	/// by its texture selector, at its silhouette index (docs/retail/simulation/mfd.md#viewport-and-condition-per-class).
	/// ES1's: group 20 at the type record's index (docs/es1/formats/bases-dat.md#the-type-record).
	/// </summary>
	public string? StructureName(int typeIndex) {
		if (SimStrings is not { } strings || typeIndex < 0) {
			return null;
		}

		if (Es1Bases is { } es1Bases) {
			return typeIndex < es1Bases.Types.Length ? strings.Text(Es1StructureNameGroup, es1Bases.Types[typeIndex].TypeIndex) : null;
		}

		if (Bases is not { } bases || typeIndex >= bases.Types.Length) {
			return null;
		}

		var type = bases.Types[typeIndex];
		return strings.Text(type.TextureSelector == 0 ? StructureNameGroup : VehicleNameGroup, type.SilhouetteIndex);
	}

	/// <summary>How many types a roster's type table holds, or 0 when it was not read.</summary>
	public int TypeCount(RosterKind kind) => kind switch {
		RosterKind.Mech => MechNames?.Names.Length ?? 0,
		RosterKind.Flyer => FlyerNames?.Names.Length ?? 0,
		_ => Bases?.Types.Length ?? Es1Bases?.Types.Length ?? 0,
	};

	/// <summary>A roster type's name, or null when the table has none for it.</summary>
	public string? TypeName(RosterKind kind, int typeIndex) => kind switch {
		RosterKind.Mech => MechNames?[typeIndex],
		RosterKind.Flyer => FlyerNames?[typeIndex],
		_ => StructureName(typeIndex),
	};

	/// <summary>An archive in the install's <c>VOL</c> folder, else in the drive.cfg directory's; null when neither has it.</summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="archive">The archive's file name.</param>
	internal static string? FindArchive(string installRoot, string archive) {
		foreach (string? root in new[] { installRoot, DiscDirectory(installRoot) }) {
			if (root == null) {
				continue;
			}

			string path = CaseInsensitivePath.Combine(root, ArchiveFolder, archive);
			if (File.Exists(path)) {
				return path;
			}
		}

		return null;
	}

	/// <summary>The first token of <c>DATA\drive.cfg</c>, resolved against the install; null when there is none.</summary>
	internal static string? DiscDirectory(string installRoot) {
		string path = CaseInsensitivePath.Combine(installRoot, "DATA", Drive.FileName);
		if (!File.Exists(path) || new DriveTransformer().Parse(File.ReadAllBytes(path))?.Directory is not { } directory) {
			return null;
		}

		return Path.GetFullPath(Path.Combine(installRoot, directory));
	}

	internal static IEnumerable<VolEntry> EntriesIn(Voln vol, string folder) =>
		vol.FilesSet.Where(e => e.FileName != null
			&& vol.Folders.TryGetValue(e.DirIdx, out var dir)
			&& string.Equals(dir.Label, folder, StringComparison.OrdinalIgnoreCase));
}
