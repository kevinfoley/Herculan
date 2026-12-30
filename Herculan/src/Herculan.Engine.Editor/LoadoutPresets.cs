using System.Text.Json;
using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Platform;

namespace Herculan.Engine.Editor;

/// <summary>
/// The editor's loadout presets, each a named weapon fit for one chassis:
/// the editor's own data, not a mission's, and this engine's invention, which no retail screen has. Kept in
/// a file of each game's own in <see cref="UserConfig.Folder"/>, read once per editor run (<see cref="Load"/>) and written
/// whole on every save, overwrite or delete. A preset belongs to a <c>MECHS.NAM</c> type, which the squad's chassis 0 to 8 share,
/// and its name is trimmed and unique within that type ignoring case.
/// </summary>
public sealed class LoadoutPresets {
	private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

	// The file's shape: the presets in the order they were saved.
	private sealed class PresetFile {
		public List<LoadoutPreset?>? Presets { get; set; }
	}

	private readonly string? _path;
	private List<LoadoutPreset> _presets;

	// Whether the file was there and could not be read, so the next write first keeps it under another name.
	private bool _unread;

	/// <summary>No presets, kept in memory only: what a test that opens a mission without an editor run has.</summary>
	public LoadoutPresets() : this(null, []) {
	}

	private LoadoutPresets(string? path, List<LoadoutPreset> presets) {
		_path = path;
		_presets = presets;
	}

	/// <summary>
	/// Reads the presets file: none when it is absent; none, reported, when it cannot be read or does not parse, the next write
	/// first renaming it to end in <c>.bad</c>; and
	/// a preset with no name, no slot, a slot past <see cref="RosterFit.Slots"/> or twice, or a name its chassis already has,
	/// left out and counted in a report.
	/// </summary>
	/// <param name="fileName">The game's presets file, a name in <see cref="UserConfig.Folder"/>.</param>
	public static LoadoutPresets Load(string fileName) {
		string path = UserConfig.PathOf(fileName);
		if (!File.Exists(path)) {
			return new LoadoutPresets(path, []);
		}

		try {
			var file = JsonSerializer.Deserialize<PresetFile>(File.ReadAllText(path), SerializerOptions);
			return new LoadoutPresets(path, Valid(file?.Presets ?? [], path));
		} catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) {
			Console.Error.WriteLine($"Could not read {path} ({ex.Message}); no loadout presets loaded.");
			return new LoadoutPresets(path, []) { _unread = true };
		}
	}

	/// <summary>The presets of a <c>MECHS.NAM</c> type, by name.</summary>
	/// <param name="chassis">The <c>MECHS.NAM</c> type.</param>
	public IReadOnlyList<LoadoutPreset> For(int chassis) =>
		_presets.Where(preset => preset.Chassis == chassis).OrderBy(preset => preset.Name, StringComparer.OrdinalIgnoreCase).ToList();

	/// <summary>The preset of a chassis of a name, trimmed and ignoring case, or null.</summary>
	/// <param name="chassis">The <c>MECHS.NAM</c> type.</param>
	/// <param name="name">The preset's name.</param>
	public LoadoutPreset? Find(int chassis, string name) {
		string trimmed = name.Trim();
		return _presets.FirstOrDefault(preset => preset.Chassis == chassis && SameName(preset.Name, trimmed));
	}

	/// <summary>
	/// Saves some slots as a chassis's preset of a name, trimmed, in place of one
	/// of that name, and writes the file. Answers why it could not be written, the presets then left as they were, or null.
	/// </summary>
	/// <param name="chassis">The <c>MECHS.NAM</c> type.</param>
	/// <param name="name">The preset's name.</param>
	/// <param name="slots">The slots.</param>
	public string? Save(int chassis, string name, IReadOnlyList<LoadoutPresetSlot> slots) {
		string trimmed = name.Trim();
		if (trimmed.Length == 0) {
			throw new ArgumentException("A preset needs a name.", nameof(name));
		}

		return Write([.. Without(chassis, trimmed), new LoadoutPreset(chassis, trimmed, slots.ToList())]);
	}

	/// <summary>
	/// Deletes a chassis's preset of a name, ignoring case, and writes the file. Answers why it could not be written, the
	/// presets then left as they were, or null.
	/// </summary>
	/// <param name="chassis">The <c>MECHS.NAM</c> type.</param>
	/// <param name="name">The preset's name.</param>
	public string? Delete(int chassis, string name) {
		var kept = Without(chassis, name.Trim()).ToList();
		return kept.Count < _presets.Count ? Write(kept) : null;
	}

	// Every preset but the one of <chassis> named <name>.
	private IEnumerable<LoadoutPreset> Without(int chassis, string name) =>
		_presets.Where(preset => preset.Chassis != chassis || !SameName(preset.Name, name));

	private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

	// Writes <presets> as the file and takes them as the presets; answers why it could not, or null.
	private string? Write(List<LoadoutPreset> presets) {
		if (_path != null) {
			if (_unread && KeepUnread(_path) is { } reason) {
				return reason;
			}

			if (!UserConfig.TryWrite(_path, JsonSerializer.Serialize(new PresetFile { Presets = [.. presets] }, SerializerOptions), out string? error)) {
				return error;
			}
		}

		_presets = presets;
		return null;
	}

	// Renames the file that could not be read, so writing the presets does not replace it; answers why it could not, or null.
	private string? KeepUnread(string path) {
		try {
			if (File.Exists(path)) {
				File.Move(path, path + ".bad", overwrite: true);
			}
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return ex.Message;
		}

		_unread = false;
		return null;
	}

	private static List<LoadoutPreset> Valid(IEnumerable<LoadoutPreset?> read, string path) {
		var kept = new List<LoadoutPreset>();
		int dropped = 0;
		foreach (var preset in read) {
			string name = preset?.Name?.Trim() ?? "";
			var slots = preset?.Slots;
			if (preset == null || name.Length == 0 || slots == null || slots.Count == 0
					|| slots.Any(slot => slot.Slot is < 0 or >= RosterFit.Slots)
					|| slots.Select(slot => slot.Slot).Distinct().Count() != slots.Count
					|| kept.Any(other => other.Chassis == preset.Chassis && SameName(other.Name, name))) {
				dropped++;
				continue;
			}

			kept.Add(preset with { Name = name });
		}

		if (dropped > 0) {
			Console.Error.WriteLine($"Left out {dropped} loadout preset{(dropped == 1 ? "" : "s")} of {path} with no name, no "
				+ "usable slots or a name its chassis already has.");
		}

		return kept;
	}
}

/// <summary>
/// A loadout preset: <c>MECHS.NAM</c> type <see cref="Chassis"/>'s fit named <see cref="Name"/>, its weapon and ammunition
/// type in each fit slot the HERC's view edited when it was saved (<see cref="LoadoutPresets"/>).
/// </summary>
public sealed record LoadoutPreset(int Chassis, string Name, IReadOnlyList<LoadoutPresetSlot> Slots);

/// <summary>
/// Fit slot <see cref="Slot"/>, from 0 (shown as "Hardpoint" <see cref="Slot"/> + 1), holding weapon id <see cref="Weapon"/>
/// with ammunition type <see cref="Ammo"/>, as row 12 carries them.
/// </summary>
public readonly record struct LoadoutPresetSlot(int Slot, short Weapon, short Ammo);
