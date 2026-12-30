using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Vol;
using Herculan.Engine.Content;
using Herculan.Engine.Editor;
using Herculan.Es1.Editor;
using Herculan.Es1.Install;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using Xunit;
using MechRecord = HercWorks.Core.Data.File.Msn.Es1.Es1Mech;

namespace Herculan.Engine.Tests;

/// <summary>
/// The two sets of ES1's rules that the mission editor has a copy of, each against the game code it restates, over every mission
/// in the archives of <c>ES1</c> and <c>ES1Expansion</c> beside the repo. Each test passes vacuously when the install is absent,
/// so the suite does not depend on the installs.
/// </summary>
public class Es1EditorRulesTests {
	/// <summary>
	/// The mission laid out by <see cref="Es1MissionSchema"/>'s merge tables exports the same <c>script.dat</c> as
	/// <see cref="Es1MissionLoad"/> makes of the mission itself. Every condition is dropped first, so that all the records of a GUID
	/// merge, and every random table rolls its first option. Catches a span changed in the schema and not in the
	/// load, or the other way round, and an unset value where a retail record has it.
	/// </summary>
	/// <param name="install">The install's folder.</param>
	[Theory]
	[InlineData("ES1")]
	[InlineData("ES1Expansion")]
	public void TheLayoutMergesRecordsAsTheLoadDoes(string install) {
		if (Find(install) is not { } root) {
			return;
		}

		var differ = new List<string>();
		foreach (var (name, bytes) in Missions(root)) {
			var mission = new Es1MissionFileTransformer().Parse(bytes)!;
			DropConditions(mission);
			var layout = Es1MissionDocument.Read(new Es1MissionFileTransformer().Write(mission)!, null).Layout;
			var (loaded, laidOut) = (Export(mission), Export(FileOf(layout)));
			if (!loaded.AsSpan().SequenceEqual(laidOut)) {
				differ.Add($"{name}: from byte {loaded.AsSpan().CommonPrefixLength(laidOut)} of {loaded.Length} and {laidOut.Length}");
			}
		}

		Assert.Empty(differ);
	}

	/// <summary>
	/// <see cref="Es1LayoutPlacement"/> stands every unit where <see cref="Es1World.Spawn"/> spawns it, facing the same way in the
	/// same member slot. Catches a change to the second pass, or to how a unit joins its group, made on one side only.
	/// </summary>
	/// <param name="install">The install's folder.</param>
	[Theory]
	[InlineData("ES1")]
	[InlineData("ES1Expansion")]
	public void TheLayoutPlacesUnitsWhereTheSimulatorSpawnsThem(string install) {
		if (Find(install) is not { } root) {
			return;
		}

		var build = Es1Build.Of(root);
		var content = GameContent.MountInstall(root, null, Voln.DbsimProgram, default, build.MaxArchives);
		var tables = Es1PlacementTables.Load(content, Es1UnitBuilder.Load(content, build, new Es1SimGlobals()));
		var differ = new List<string>();
		foreach (var (name, bytes) in Missions(root)) {
			var layout = Es1MissionDocument.Read(bytes, null).Layout;
			var plan = Es1LayoutPlacement.Place(layout, tables);
			var squad = plan.Objects.Where(placed => placed.Squad).ToList();
			var script = Load(FileOf(layout));
			var world = Es1World.Spawn(Es1MissionScript.Read(new Es1MissionFiles(new short[Es1MissionLoad.FlagCount], PlayerOf(squad), script) { Build = build }),
				content, tables.Mechs, tables.Flyers);

			foreach (int row in new[] { MissionSchema.MechRow, MissionSchema.FlyerRow, MissionSchema.StructureRow }) {
				var roster = row == MissionSchema.MechRow ? world.Script.Mechs : row == MissionSchema.FlyerRow ? world.Script.Flyers : world.Script.Bases;
				var entries = layout.Entries(row);
				for (int i = 0; i < entries.Count; i++) {
					var placed = plan.Objects.FirstOrDefault(each => each.Key == new ObjectKey(row, entries[i].Guid));
					if (placed is not { Squad: true }) {
						Compare(placed, roster.Live[i] ? Unit(world, row, roster.Map[i]) : null, $"{name} row {row} GUID {entries[i].Guid}");
					}
				}
			}

			// The squad's HERCs are built from player.mec, after the mission's own.
			foreach (var placed in squad) {
				Compare(placed, world.MechPool[world.Script.Mechs.Map[script.Mechs.Length + placed.MemberIndex]], $"{name} squad HERC {placed.MemberIndex}");
			}
		}

		Assert.Empty(differ);

		void Compare(Es1PlannedObject? placed, IEs1SimObject? unit, string what) {
			(object, int, int)? expected = unit switch {
				Herculan.Es1.Sim.Es1Mech mech => (mech.Position, mech.Rotation.Z, mech.MemberSlot),
				Herculan.Es1.Sim.Es1Flyer flyer => (flyer.Position, flyer.Rotation.Z, flyer.MemberSlot),
				Herculan.Es1.Sim.Es1Base structure => (structure.Position, structure.Rotation.Z, structure.MemberSlot),
				_ => null,
			};
			(object, int, int)? actual = placed == null ? null : (placed.Position, placed.Heading, placed.MemberIndex);
			if (!Equals(expected, actual)) {
				differ.Add($"{what}: spawned {expected}, placed {actual}");
			}
		}
	}

	private static IEs1SimObject? Unit(Es1World world, int row, int index) =>
		row == MissionSchema.MechRow ? world.MechPool[index]
		: row == MissionSchema.FlyerRow ? world.Globals.Flyers.Nth(index)
		: world.Globals.Structures.Nth(index);

	// A player.mec whose HERCs are the squad's records', which decide how high each one's position stands.
	private static Es1PlayerMec PlayerOf(List<Es1PlannedObject> squad) => new() {
		Entries = Enumerable.Range(0, squad.Count == 0 ? 0 : squad[^1].MemberIndex + 1).Select(slot => {
			var mech = (MechRecord)(squad.Find(placed => placed.MemberIndex == slot) ?? squad[0]).Fields;
			return new Es1PlayerMecEntry {
				Herc = new Es1HercRecord { Chassis = mech.Type, Weapons = mech.Weapons, MountWords = [.. mech.Ammunition, 5, 5, 5] },
			};
		}).ToArray(),
	};

	// Drops the condition of every record but the random tables' templates, and has each table's first option hold every roll.
	private static void DropConditions(Es1MissionFile mission) {
		var tables = mission.Conditions.Where(condition => condition.Type == 3).Select(condition => condition.GUID).ToHashSet();
		var ranges = mission.Conditions.Where(condition => condition.Type == 2 && tables.Contains(condition.ConditionRef)).ToList();
		foreach (var first in ranges.DistinctBy(range => range.ConditionRef)) {
			(first.FlagIndexOrRangeLower, first.OperatorOrRangeUpperOrResult) = (0, -1);
		}

		foreach (var table in mission.Conditions.Where(condition => condition.Type == 3)) {
			table.ConditionRef = -1;
		}

		foreach (var patch in mission.HeaderPatches) {
			patch.ConditionRef = -1;
		}

		var options = ranges.Select(range => range.GUID).ToHashSet();
		foreach (var row in Es1MissionSchema.Instance.Rows.Where(row => row.Merged)) {
			var kept = new List<MapObject>();
			var seen = new HashSet<short>();
			bool unnamed = false;
			foreach (var record in row.Get(mission).Cast<MapObject>()) {
				if (record is IConditioned conditioned && !(record.GUID == -1 && options.Contains(conditioned.ConditionRef))) {
					conditioned.ConditionRef = -1;
				}

				// The one case the schema leaves out: a repeat after a record without a GUID.
				bool repeats = record.GUID != -1 && !seen.Add(record.GUID);
				if (repeats && unnamed && row.Number is not (MissionSchema.MechRow or MissionSchema.FlyerRow or MissionSchema.StructureRow)) {
					continue;
				}

				unnamed |= record.GUID == -1;
				kept.Add(record);
			}

			Set(row, mission, kept);
		}
	}

	// A layout's merged records as a mission of their own, with no condition, random table or repeat left for the load to apply.
	private static Es1MissionFile FileOf(Es1MissionLayout layout) {
		var mission = new Es1MissionFile {
			HeaderPatches = [new Es1HeaderPatch { ConditionRef = -1, HeaderWords = layout.HeaderWords.ToArray() }],
		};
		foreach (var row in Es1MissionSchema.Instance.Rows.Where(row => row.Merged)) {
			var records = layout.Entries(row.Number).Select(entry => entry.Fields).ToList();
			foreach (var record in records) {
				if (record is IConditioned conditioned) {
					conditioned.ConditionRef = -1;
				}

				if (record is IRandomPicker picker) {
					picker.RandomTableKey = -1;
				}
			}

			Set(row, mission, records);
		}

		return mission;
	}

	private static void Set(MissionRow row, Es1MissionFile mission, List<MapObject> records) {
		var array = Array.CreateInstance(row.RecordType, records.Count);
		for (int i = 0; i < records.Count; i++) {
			array.SetValue(records[i], i);
		}

		row.Set(mission, array);
	}

	private static Es1ScriptDat Load(Es1MissionFile mission) =>
		Es1MissionLoad.LoadCareer(mission, new short[Es1MissionLoad.FlagCount], 0, new Es1CareerRecord { Campaign = -1 }, new Es1Hangar(), 0, _ => 0).Script;

	// The script.dat a mission loads to, without the groups that groups target: the load finds one only among the groups read so
	// far (docs/es1/formats/msn-mission-file.md#filtering-random-tables-and-repeats), which merging a group's records changes.
	private static byte[] Export(Es1MissionFile mission) {
		var script = Load(mission);
		foreach (var group in script.Groups.Where(group => group.TargetKind == 0)) {
			group.TargetRef = -1;
		}

		return new Es1ScriptDatTransformer().Write(script)!;
	}

	// The archives' missions, but for the two in the layout that the document refuses
	// (docs/es1/formats/msn-mission-file.md#a-file-in-another-layout).
	private static IEnumerable<(string Name, byte[] Bytes)> Missions(string root) {
		var shell = Es1SingleMission.MountShell(root, Es1Build.Of(root), GameLanguage.English, null);
		var missions = shell.ListFolder(Es1MissionFiles.MissionFolder)
			.Where(name => name.EndsWith(Es1SavedMissions.MissionExtension, StringComparison.OrdinalIgnoreCase))
			.Select(name => (Name: name, Bytes: shell.ReadArchived(Es1MissionFiles.MissionFolder, name)))
			.Where(mission => mission.Bytes != null && new Es1MissionFileTransformer().Parse(mission.Bytes)!.HeaderWords == null)
			.Select(mission => (mission.Name, mission.Bytes!))
			.ToList();
		Assert.NotEmpty(missions);
		return missions;
	}

	private static string? Find(string install) {
		for (var at = new DirectoryInfo(AppContext.BaseDirectory); at != null; at = at.Parent) {
			string candidate = Path.Combine(at.FullName, install);
			if (Directory.Exists(Path.Combine(candidate, "VOL"))) {
				return candidate;
			}
		}

		return null;
	}
}
