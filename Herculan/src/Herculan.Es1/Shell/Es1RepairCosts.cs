using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Io.Transform.Shell;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;

namespace Herculan.Es1.Shell;

/// <summary>
/// The shell's value tables, which <c>LoadDamageDat_Shell</c> (<c>000387a8</c>) expands from <c>cfg\damage.dat</c> into the
/// rows at <c>000a0580</c> and the weapon values at <c>000ab332</c> (docs/es1/formats/herc-catalogs.md#the-load), and the
/// functions that price a HERC from them: the after-mission repair's (docs/es1/shell/between-missions.md#repairs) and the
/// scrap value. The class is this engine's bundle of those globals; every member is retail's.
/// </summary>
public sealed class Es1RepairCosts {
	/// <summary>The chassis rows the base game's load fills, 0 to 7.</summary>
	public const int ChassisCount = 8;

	/// <summary>The chassis rows the expansion's load fills, 0 to 8, the APOCALYPSE's last.</summary>
	public const int ExpansionChassisCount = 9;

	/// <summary>The weapon values the expansion's load reads.</summary>
	public const int ExpansionWeaponCount = 22;

	/// <summary>The words of a row, <c>0x42</c> bytes, a status block's: six external values from word 0, internal values from word 13 (<c>+0x1a</c>).</summary>
	private const int RowWords = 33;

	/// <summary>The external areas and the internal words the costs read.</summary>
	private const int ExternalAreas = 6;

	/// <summary>The weapon an empty mount carries, <c>0x11</c>.</summary>
	private const short EmptyMount = Es1HercRecord.EmptyMount;

	/// <summary>The chassis prices in tons, the eight words at <c>000808b8</c> in the image.</summary>
	public static readonly short[] ChassisPrices = [50, 60, 80, 100, 120, 140, 170, 200];

	/// <summary>The expansion's <c>Chassis_PriceTable</c> (<c>ES1XGO 0007828c</c>): <see cref="ChassisPrices"/> and the APOCALYPSE's 190.</summary>
	public static readonly short[] ExpansionChassisPrices = [.. ChassisPrices, 190];

	/// <summary><c>RepairTargetTable</c> (<c>00081790</c>), six words: the condition each repair level brings a HERC to.</summary>
	public static readonly short[] RepairTargets = [100, 90, 74, 51, 0, 0];

	/// <summary><c>RepairLevelTable</c> (<c>0008179c</c>), five words: each repair level's lowest condition.</summary>
	public static readonly short[] RepairLevels = [91, 75, 52, 1, 0];

	/// <summary>
	/// The word after <see cref="RepairLevels"/>, at <c>000817a6</c>: the bytes "cf" that open the string
	/// <c>cfg\damage.dat</c>, which <see cref="LevelStepCost"/> and <see cref="FloorForLevel"/> read as level 5's floor.
	/// </summary>
	private const short WordPastLevels = 0x6663;

	/// <summary>The kinds <see cref="UnitValueCost"/> prices: internal parts, external areas, mounts.</summary>
	private const short InternalKind = 0x784, ExternalKind = 0x785, MountKind = 0x786;

	/// <summary>
	/// <c>Repair_StepCost</c> (<c>000ab212</c>), an <c>int16</c>: the cost of one level up of SYSTEM REPAIR's selected
	/// item, which <c>SystemRepairMenu_Ctor</c> and <c>SystemRepairMenu_Refresh</c> set, the + and − cases also set, and
	/// <c>Menu_Open</c> reads (docs/es1/shell/repair-and-build.md#system-repair--screen-1920).
	/// </summary>
	public short StepCost { get; set; }

	/// <summary>The base game's tables, zero as in the image.</summary>
	public Es1RepairCosts() : this(expansion: false) {
	}

	private Es1RepairCosts(bool expansion) {
		_rows = new short[expansion ? ExpansionChassisCount : ChassisCount, RowWords];
		_weapons = new short[expansion ? ExpansionWeaponCount : Es1DamageRepairCost.WeaponCount];
		_prices = expansion ? ExpansionChassisPrices : ChassisPrices;
		_expansion = expansion;
	}

	/// <summary>Whether the tables are the expansion's, whose readers take chassis 16 as row 8 (<see cref="RowOf"/>).</summary>
	private readonly bool _expansion;

	/// <summary>The APOCALYPSE's chassis, 16, and the expansion's row of it, 8.</summary>
	private const short ApocalypseChassis = 16, ApocalypseRow = 8;

	/// <summary>
	/// The row the expansion's <c>Repair_UnitValueCost</c> (<c>ES1XGO 00035f0c</c>), <c>Repair_HercCost</c>
	/// (<c>00035fa0</c>) and <c>Herc_FrameValue</c> (<c>000360c8</c>) read for <paramref name="chassis"/>: each first takes
	/// 16 as 8, so an APOCALYPSE is priced at row 8 whether it is given the chassis or its <c>cfg\herc_res.dat</c> index. The
	/// base game's take the chassis as the row.
	/// </summary>
	/// <param name="chassis">The chassis, or the index the caller passes.</param>
	private short RowOf(short chassis) => _expansion && chassis == ApocalypseChassis ? ApocalypseRow : chassis;

	/// <summary>The rows at <c>000a0580</c>, by chassis, the expansion's at <c>ES1XGO 0009348c</c>; zero until the load.</summary>
	private readonly short[,] _rows;

	/// <summary>The 18 weapon values at <c>000ab332</c>, the expansion's 22 at <c>ES1XGO 0009e80c</c>; zero until the load.</summary>
	private readonly short[] _weapons;

	/// <summary>The price table the load reads, the build's.</summary>
	private readonly short[] _prices;

	/// <summary>
	/// <c>LoadDamageDat_Shell</c> (<c>000387a8</c>), from <c>Shell_LoadData</c>: <c>cfg\damage.dat</c> from
	/// the content, and for each chassis <i>s</i>, its price <see cref="ChassisPrices"/>[<i>s</i>] × 1000,
	/// the six external words and the ten internal words from word 13 of row <i>s</i> each
	/// <c>Math_Q10Multiply</c>(<c>Math_Q10Multiply</c>(price, percentage), chassis scale), and each weapon value
	/// <c>Math_Q10Multiply</c>(value, weapon scale). Retail reads what a missing file's stream gives; here a file that is
	/// missing or does not read is reported and leaves the tables zero, an engine guard.
	/// <para>The expansion's (<c>ES1XGO 00035b98</c>) reads 22 weapon values, <c>0x2c</c> bytes, and fills 9 rows from
	/// <see cref="ExpansionChassisPrices"/>. A weapon value past a shorter file, the base game's 18 read by the
	/// expansion, is 0 here, an engine guard.</para>
	/// </summary>
	/// <param name="content">The game's content.</param>
	/// <param name="expansion">Whether the expansion's load runs.</param>
	public static Es1RepairCosts Load(GameContent content, bool expansion = false) {
		var costs = new Es1RepairCosts(expansion);
		Es1DamageRepairCost? file = null;
		try {
			file = content.Read("cfg", "DAMAGE.DAT") is { } bytes ? new Es1DamageRepairCostTransformer().Parse(bytes) : null;
		} catch (InvalidDataException ex) {
			Console.Error.WriteLine($"cfg\\damage.dat does not read ({ex.Message}).");
		}

		if (file == null) {
			Console.Error.WriteLine("cfg\\damage.dat is missing or unreadable: the shell's repair and scrap values are 0.");
			return costs;
		}

		for (int s = 0; s < costs._rows.GetLength(0); s++) {
			int price = costs._prices[s] * 1000;
			for (int g = 0; g < file.ExternalGroupPercent.Length; g++) {
				costs._rows[s, g] = Expand(price, file.ExternalGroupPercent[g], file.ChassisScale);
			}

			for (int i = 0; i < file.InternalPercent.Length; i++) {
				costs._rows[s, Es1HercRecord.FirstInternalWord + i] = Expand(price, file.InternalPercent[i], file.ChassisScale);
			}
		}

		for (int w = 0; w < costs._weapons.Length && w < file.WeaponValue.Length; w++) {
			costs._weapons[w] = (short)SimMath.Q10MultiplyRounded(file.WeaponValue[w], file.WeaponScale);
		}

		return costs;

		static short Expand(int price, short percent, short scale) =>
			(short)SimMath.Q10MultiplyRounded(SimMath.Q10MultiplyRounded(price, percent), scale);
	}

	/// <summary>
	/// A word of a chassis' row. Retail indexes with no bounds test, reading rows 8 to
	/// 15 of the 16 <c>00038e2f</c> builds and past them, and past a row's words; a chassis outside the rows (0 to 7, the
	/// expansion's 0 to 8) or a word outside the row reads 0 here, an engine guard.
	/// </summary>
	/// <param name="chassis">The chassis.</param>
	/// <param name="word">The word's index.</param>
	private short Row(short chassis, int word) =>
		chassis >= 0 && chassis < _rows.GetLength(0) && word is >= 0 and < RowWords ? _rows[chassis, word] : (short)0;

	/// <summary>
	/// The word of <c>000ab332</c> for the weapon. Retail reads past the 18 for a weapon past them; such a
	/// weapon is worth 0 here, an engine guard.
	/// </summary>
	/// <param name="weapon">The weapon.</param>
	public short WeaponValue(short weapon) => weapon >= 0 && weapon < _weapons.Length ? _weapons[weapon] : (short)0;

	/// <summary>
	/// <c>Repair_LevelForCondition</c> (<c>000389fb</c>): the first of the five
	/// <see cref="RepairLevels"/> at or below the condition, or 0 when none is.
	/// </summary>
	/// <param name="condition">The condition, 0 to 100.</param>
	public static short LevelForCondition(short condition) {
		for (short level = 0; level < RepairLevels.Length; level++) {
			if (RepairLevels[level] <= condition) {
				return level;
			}
		}

		return 0;
	}

	/// <summary>
	/// <c>Repair_TargetForLevel</c> (<c>00038a30</c>) (docs/es1/shell/repair-and-build.md#system-repair--screen-1920): 100, <see cref="RepairTargets"/>[0], for level 0,
	/// and <see cref="RepairTargets"/>[level] + 1, the floor of the level above, as a 16-bit add for any other. Retail
	/// indexes with no bounds test; a level outside the six words gives 0 here, an engine guard.
	/// </summary>
	/// <param name="level">The repair level.</param>
	public static short TargetForLevel(short level) {
		if (level is < 0 or >= 6) {
			return 0;
		}

		return level == 0 ? RepairTargets[0] : (short)(RepairTargets[level] + 1);
	}

	/// <summary>
	/// <c>Repair_FloorForLevel</c> (<c>00038a5c</c>): <see cref="RepairLevels"/>[level], the
	/// level's own floor, level 5 reading <see cref="WordPastLevels"/>. Retail indexes with no bounds test; any other level
	/// outside the table gives 0 here, an engine guard.
	/// </summary>
	/// <param name="level">The repair level.</param>
	public static short FloorForLevel(int level) => level switch {
		>= 0 and < 5 => RepairLevels[level],
		5 => WordPastLevels,
		_ => 0,
	};

	/// <summary>
	/// <c>Repair_LevelStepCost</c> (<c>00038a72</c>) (docs/es1/shell/repair-and-build.md#system-repair--screen-1920), with <i>L</i>
	/// <see cref="LevelForCondition"/>(condition): 0 for <i>L</i> below 0 or above 4; up, (100 − condition) × value / 100 at
	/// level 0 and (<see cref="FloorForLevel"/>(<i>L</i> − 1) − condition) × value / 100 at any other; down, (100 −
	/// <see cref="FloorForLevel"/>(<i>L</i>)) × value / 100 for a condition of 100 and (condition −
	/// <see cref="FloorForLevel"/>(<i>L</i> + 1)) × value / 100 for any other. Each product is 32-bit and each division
	/// truncates toward zero. ES1's port of the function ES2's shell ports in its own repair costs, as
	/// docs/herculan/planning.md#how-the-two-games-share-code has each game's shell ported apart.
	/// </summary>
	/// <param name="up">Whether the step is up a level, otherwise down.</param>
	/// <param name="condition">The condition, 0 to 100.</param>
	/// <param name="value">The item's value.</param>
	public static int LevelStepCost(bool up, short condition, short value) {
		short level = LevelForCondition(condition);
		if (level is < 0 or > 4) {
			return 0;
		}

		if (!up) {
			return condition == 100
				? (100 - FloorForLevel(level)) * value / 100
				: (condition - FloorForLevel(level + 1)) * value / 100;
		}

		return level == 0 ? (RepairTargets[0] - condition) * value / 100 : (FloorForLevel(level - 1) - condition) * value / 100;
	}

	/// <summary>
	/// <c>Repair_UnitValueCost</c> (<c>00038bb9</c>) (docs/es1/shell/repair-and-build.md#system-repair--screen-1920): <see cref="LevelStepCost"/> priced with the
	/// chassis row's internal word index for <c>0x784</c>, its word index for
	/// <c>0x785</c>, and <see cref="WeaponValue"/>(index) for <c>0x786</c>, so a weapon is priced by its
	/// mount's number, not by the weapon it carries; any other kind answers the kind.
	/// </summary>
	/// <param name="up">Whether the step is up a level, otherwise down.</param>
	/// <param name="condition">The condition, 0 to 100.</param>
	/// <param name="index">The unit's index, which is also the mount number for a weapon.</param>
	/// <param name="kind">The kind of unit, <c>0x784</c>, <c>0x785</c> or <c>0x786</c>.</param>
	/// <param name="chassis">The chassis row.</param>
	public int UnitValueCost(bool up, short condition, short index, short kind, short chassis) => kind switch {
		InternalKind => LevelStepCost(up, condition, Row(RowOf(chassis), Es1HercRecord.FirstInternalWord + index)),
		ExternalKind => LevelStepCost(up, condition, Row(RowOf(chassis), index)),
		MountKind => LevelStepCost(up, condition, WeaponValue(index)),
		_ => kind,
	};

	/// <summary>
	/// <c>Repair_ItemCost</c> (<c>00038b64</c>):
	/// 0 when the condition is at or above the target, otherwise (<see cref="RepairTargets"/>[<see cref="LevelForCondition"/>(target)]
	/// − the condition) × the value / 100, truncated. Its callers pass a level's target, so the first factor is the target.
	/// </summary>
	/// <param name="target">The condition repaired to.</param>
	/// <param name="condition">The condition, 0 to 100.</param>
	/// <param name="value">The item's value.</param>
	public static int ItemCost(short target, short condition, short value) =>
		target <= condition ? 0 : (RepairTargets[LevelForCondition(target)] - condition) * value / 100;

	/// <summary>
	/// <c>Repair_HercCost</c> (<c>00038c50</c>): the sum of
	/// <see cref="ItemCost"/> over the six external areas' averages (<see cref="Es1HercRecord.ExternalAverage"/>) with the
	/// row's first six words, internal words 0 to 8 with the row's words from 13, and each mount below the mount count whose
	/// weapon is not <see cref="EmptyMount"/> and whose per-mount word is not 0 with the weapon's value.
	/// </summary>
	/// <param name="target">The condition repaired to.</param>
	/// <param name="herc">The HERC.</param>
	public int HercCost(short target, Es1HercRecord herc) {
		int sum = 0;
		short row = RowOf(herc.Chassis);
		for (int area = 0; area < ExternalAreas; area++) {
			sum += ItemCost(target, herc.ExternalAverage(area), Row(row, area));
		}

		for (int i = 0; i < Es1HercRecord.InternalCount; i++) {
			int word = Es1HercRecord.FirstInternalWord + i;
			sum += ItemCost(target, herc.Status[word], Row(row, word));
		}

		for (int mount = 0; mount < herc.Weapons.Length; mount++) {
			short weapon = herc.Weapons[mount];
			if (weapon != EmptyMount && herc.MountStatus(mount) != 0) {
				sum += ItemCost(target, herc.MountStatus(mount), WeaponValue(weapon));
			}
		}

		return sum;
	}

	/// <summary>
	/// <c>00038d6c</c>(herc), what the HERC's frame is worth: over the six external areas, the row's word ×
	/// the area's average (<see cref="Es1HercRecord.ExternalAverage"/>) / 100, and over internal words 0 to 8, the row's word
	/// from 13 × the internal word / 100, each term truncated; the mounts are not counted. <c>Herc_ScrapToSalvage</c> adds it
	/// to <c>Career_Salvage</c> when it is given no value, and <c>Hangar_FormatScrapValue</c> (<see cref="Menus.Es1ScrapAlert.FormatValue"/>) prints it in tons.
	/// </summary>
	/// <param name="herc">The HERC.</param>
	public int ScrapValue(Es1HercRecord herc) {
		int sum = 0;
		short row = RowOf(herc.Chassis);
		for (int area = 0; area < ExternalAreas; area++) {
			sum += Row(row, area) * herc.ExternalAverage(area) / 100;
		}

		for (int i = 0; i < Es1HercRecord.InternalCount; i++) {
			int word = Es1HercRecord.FirstInternalWord + i;
			sum += Row(row, word) * herc.Status[word] / 100;
		}

		return sum;
	}
}
