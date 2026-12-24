using Herculan.Engine.Numerics;

namespace Herculan.Es1.Sim;

/// <summary>
/// What the simulator leaves the shell as the mission ends: <c>data\results.dat</c> and the flags written back over
/// <c>data\mission.var</c>, both by <c>Mission_WriteResults</c> (<c>ES1DBSIM 0001d698</c>), with the two functions of
/// the groups' module it calls, <c>Mission_TotalSalvage</c> and <c>Group_WriteStatusBlocks</c>
/// (docs/es1/simulation/world.md#writing-the-results--mission_writeresults-0001d698,
/// docs/es1/simulation/mission-groups.md#what-the-results-read). <c>HercWorks.Core</c> has no model of
/// <c>results.dat</c>, so the bytes are built here, each from the doc.
/// </summary>
public static class Es1MissionResults {
	/// <summary>The results file, entry 7 of the shell's file-name table (docs/es1/formats/eng-mission-text.md#the-debriefing).</summary>
	public const string ResultsName = "results.dat";

	/// <summary>The Q10 scale <c>Mission_WriteResults</c> puts on the wrecks' total, the literal <c>0x9c4</c>.</summary>
	public const short SalvageScale = 0x9c4;

	/// <summary>What each unit of flag 7 adds to the award.</summary>
	public const int SalvageBonusPerFlag = 25000;

	/// <summary>The flag whose units add <see cref="SalvageBonusPerFlag"/> each, <c>000bc4c6</c>.</summary>
	public const int SalvageBonusFlag = 7;

	/// <summary>A status block's three runs of readings: entries 1 to 13, 20 to 29 and 32 to 41.</summary>
	private static readonly (int First, int Count)[] StatusBlockRuns = [(1, 13), (20, 10), (32, 10)];

	/// <summary>The kill tallies a status block carries, the 6 bytes at <c>+0x23a</c>.</summary>
	private const int StatusBlockTallies = 3;

	/// <summary>
	/// <c>Mission_WriteResults</c>: <c>data\results.dat</c> written and the mission flags back over <c>data\mission.var</c>
	/// (docs/es1/simulation/world.md#writing-the-results--mission_writeresults-0001d698). Returns false with the assert named
	/// in the error when a file does not open, where retail asserts, so the second file is not written after the first fails.
	/// </summary>
	/// <param name="player">The player's machine.</param>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="error">The assert's name when a file does not open, or null.</param>
	/// <remarks>
	/// Retail reads the player's group unchecked; with none nothing is written and the answer is true, an engine guard.
	/// </remarks>
	public static bool Write(Es1Mech player, Es1SimGlobals globals, string installRoot, out string? error) {
		error = null;
		if (player.Group is not { } group) {
			return true;
		}

		var results = new MemoryStream();
		var writer = new BinaryWriter(results);
		writer.Write(group.StatusLineIndex(globals.HeaderWord3, globals));
		int total = TotalSalvage(group, globals);
		short flag = SalvageBonusFlag < globals.MissionVars.Length ? globals.MissionVars[SalvageBonusFlag] : (short)0;
		writer.Write(SimMath.Q10MultiplyRounded(total, SalvageScale) + flag * SalvageBonusPerFlag);
		writer.Write((short)globals.SalvagePairs.Count);
		foreach (var (weapon, condition) in globals.SalvagePairs) {
			writer.Write(weapon);
			writer.Write(condition);
		}

		WriteStatusBlocks(group, writer);
		writer.Flush();
		if (!TryWrite(installRoot, ResultsName, results.ToArray())) {
			error = $"data\\{ResultsName} does not open for writing in {installRoot} (world.cpp line 0x58 asserts here).";
			return false;
		}

		var flags = new byte[Es1MissionFiles.MissionVarLength];
		Buffer.BlockCopy(globals.MissionVars, 0, flags, 0, Math.Min(globals.MissionVars.Length * 2, flags.Length));
		if (!TryWrite(installRoot, Es1MissionFiles.MissionVarName, flags)) {
			error = $"data\\{Es1MissionFiles.MissionVarName} does not open for writing in {installRoot} (world.cpp line 0x6d asserts here).";
			return false;
		}

		return true;
	}

	/// <summary>
	/// <paramref name="bytes"/> written over the install's <c>data\</c><paramref name="name"/> under that name as
	/// <c>FileWStream_Ctor</c> opens it and the stream writes it; false when it does not open.
	/// </summary>
	/// <param name="installRoot">The install's root folder.</param>
	/// <param name="name">The file's name within <c>data\</c>.</param>
	/// <param name="bytes">The bytes written.</param>
	internal static bool TryWrite(string installRoot, string name, byte[] bytes) {
		try {
			File.WriteAllBytes(Es1MissionFiles.DataPath(installRoot, name), bytes);
			return true;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return false;
		}
	}

	/// <summary>
	/// <c>Mission_TotalSalvage</c> (<c>0001d434</c>): <see cref="SalvageValue"/> summed over the wrecks of the sides other
	/// than the group's (docs/es1/simulation/mission-groups.md#what-the-results-read). Retail reads each machine's group
	/// unchecked; a machine with none is passed over here, an engine guard.
	/// </summary>
	/// <param name="group">The group whose opponents' salvage is totaled.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static int TotalSalvage(Es1MissionGroup group, Es1SimGlobals globals) {
		int total = 0;
		foreach (var machine in globals.MechPool) {
			if (machine.Group is { } own && own.Side != group.Side && (machine.Immobilized || machine.Destroyed)) {
				total += SalvageValue(machine, globals);
			}
		}

		return total;
	}

	/// <summary>
	/// <c>Mech_SalvageValue</c> (<c>00014034</c>): what a wreck is worth, its sound enough weapons queued for salvage on the
	/// way (docs/es1/simulation/mission-groups.md#what-the-results-read). Retail reads the manager and the damage header
	/// unchecked; a machine with neither answers 0 and queues nothing here, an engine guard.
	/// </summary>
	/// <param name="machine">The machine.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static int SalvageValue(Es1Mech machine, Es1SimGlobals globals) {
		if (machine.WorthNoSalvage || machine.Damage is not { } header) {
			return 0;
		}

		if (machine.Mounts is { } manager) {
			foreach (var mount in manager.Mounts) {
				if (mount == null) {
					continue;
				}

				short reading = header.ReadDamagePercent(FirstMountComponent + (sbyte)mount.Hardpoint.LoadoutSlot);
				if (reading < 0x80) {
					globals.QueueSalvage(mount.WeaponId, Condition(reading));
				}
			}
		}

		short scale = machine.Type.Chassis.SalvageScale;
		if (header.ReadDamagePercent(0) == Es1DamageHeader.Full) {
			scale >>= 1;
		}

		return SimMath.Q10MultiplyRounded(header.WeightedArmorRemaining(), scale);
	}

	/// <summary>The component of hardpoint slot 0, 19.</summary>
	private const int FirstMountComponent = 0x13;

	/// <summary>
	/// <c>Group_WriteStatusBlocks</c> (<c>0001d2c8</c>): each member's conditions and kill tallies
	/// (docs/es1/simulation/mission-groups.md#what-the-results-read). Retail reads every member as a HERC; a member that is
	/// none, which no player's group holds, writes a block of zero readings and tallies here, an engine guard.
	/// </summary>
	/// <param name="group">The group written.</param>
	/// <param name="writer">The stream written to.</param>
	public static void WriteStatusBlocks(Es1MissionGroup group, BinaryWriter writer) {
		foreach (var member in group.Members) {
			var machine = member as Es1Mech;
			short[] readings = machine?.ReadDamageReadouts() ?? new short[Es1Mech.DamageReadingCount];
			foreach (var (first, count) in StatusBlockRuns) {
				for (int i = first; i < first + count; i++) {
					writer.Write(Condition(readings[i]));
				}
			}

			for (int i = 0; i < StatusBlockTallies; i++) {
				writer.Write(machine != null ? machine.KillTallies[i] : (short)0);
			}
		}
	}

	/// <summary>
	/// A reading as the condition the results carry, ((<c>0x100</c> − reading) × 100) &gt;&gt; 8.
	/// </summary>
	/// <param name="reading">The reading.</param>
	private static short Condition(short reading) => (short)((uint)((0x100 - reading) * 100) >> 8);
}
