using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Editor;

/// <summary>A zone the install has.</summary>
/// <param name="Zone">Its number, header word 1.</param>
/// <param name="Shapes">Where each of its shapes stands, in world units.</param>
/// <param name="UsedBy">The archives' missions set in it, by name.</param>
internal sealed record Es1ZoneChoice(short Zone, IReadOnlyList<(int X, int Y)> Shapes, IReadOnlyList<string> UsedBy) {
	/// <summary>The zone, how many shapes stand on it and the missions set in it: "Zone 12 (31 shapes): used by B0_C0_1A".</summary>
	public string Label => $"Zone {Zone} ({Shapes.Count} shapes): "
		+ (UsedBy.Count > 0 ? $"used by {string.Join(", ", UsedBy)}" : "used by no vanilla mission");
}

/// <summary>
/// The install's zones, the simulator's <c>dat\zoneN</c> files (docs/es1/formats/zone-terrain.md), each with the missions of
/// the archives set in it. It is read once per editor run, the first time a window asks. A zone names no theater: the header
/// does, and any zone goes with any theater, since every theater's library holds the shapes the retail zones place.
/// </summary>
/// <param name="shellContent">The shell's volumes, which hold the missions.</param>
/// <param name="simulatorContent">The simulator's volumes, which hold the zones.</param>
internal sealed class Es1ZoneCatalog(GameContent shellContent, GameContent simulatorContent) {
	private const string Folder = "dat", Prefix = "ZONE", Extension = ".DAT";

	// The highest zone number of four digits, the most that any retail zone's name has.
	private const short HighestNumber = 9999;

	private IReadOnlyList<Es1ZoneChoice>? _zones;

	/// <summary>Every zone the install holds that reads, in number order.</summary>
	public IReadOnlyList<Es1ZoneChoice> Zones => _zones ??= Build();

	/// <summary>A zone, or null for one the install does not have.</summary>
	/// <param name="zone">The zone's number.</param>
	public Es1ZoneChoice? Find(short zone) => Zones.FirstOrDefault(choice => choice.Zone == zone);

	/// <summary>The highest number to 9999 that no zone file of the install has, one that does not read included; or null for none.</summary>
	public short? FreeNumber {
		get {
			var taken = Files().Select(file => file.Zone).ToHashSet();
			for (short number = HighestNumber; number >= 0; number--) {
				if (!taken.Contains(number)) {
					return number;
				}
			}

			return null;
		}
	}

	private IEnumerable<(short Zone, string Name)> Files() {
		foreach (string name in simulatorContent.ListFolder(Folder)) {
			if (name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
					&& name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)
					&& short.TryParse(name[Prefix.Length..^Extension.Length], out short zone)) {
				yield return (zone, name);
			}
		}
	}

	private List<Es1ZoneChoice> Build() {
		var usedBy = UsedBy().ToLookup(use => use.Zone, use => use.Mission);
		var zones = new List<Es1ZoneChoice>();
		foreach (var (zone, name) in Files()) {
			if (ReadZone(name) is { } file) {
				zones.Add(new Es1ZoneChoice(zone, file.Shapes.Select(shape => (shape.X, shape.Y)).ToList(),
					usedBy[zone].Order(StringComparer.Ordinal).ToList()));
			}
		}

		return zones.DistinctBy(choice => choice.Zone).OrderBy(choice => choice.Zone).ToList();
	}

	// A zone's file, or null for one that does not read.
	private Es1ZoneDat? ReadZone(string name) {
		try {
			return simulatorContent.Read(Folder, name) is { } bytes ? new Es1ZoneDatTransformer().Parse(bytes) : null;
		} catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) {
			return null;
		}
	}

	// The zone of each mission in the archives, as they hold it, whatever is saved over it. The two that the editor does not open are set in none.
	private IEnumerable<(short Zone, string Mission)> UsedBy() {
		foreach (string file in Es1EditorMission.List(shellContent)) {
			if (shellContent.ReadArchived(Es1MissionFiles.MissionFolder, file) is not { } bytes) {
				continue;
			}

			short zone;
			try {
				zone = Es1MissionDocument.Read(bytes, null).Layout.HeaderWords[Es1HeaderWords.Zone];
			} catch (InvalidDataException) {
				continue;
			}

			yield return (zone, Path.GetFileNameWithoutExtension(file).ToUpperInvariant());
		}
	}
}
