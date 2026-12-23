using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Io.Transform.Common;
using HercWorks.Core.Io.Transform.Shell;
using Herculan.Engine.Content;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell.Hangar;

/// <summary>
/// What the HERC diagrams are built from (docs/es1/formats/herc-diagrams.md): the three <c>cfg\</c> table families
/// <c>Shell_LoadData</c> (<c>00020630</c>) loads, the per-chassis art banks and the lookups and tables the HERC's file
/// reads them through. Retail keeps them as statics of the HERC's file; here they are one object of the shared data
/// (<see cref="Es1HercDiagrams.Art"/> of <see cref="Es1ShellData.HercDiagrams"/>), every member retail's.
/// <para>Each chassis' paths, mount drawing order and body and building points are an entry: the base game's image
/// tables (<see cref="BaseEntries"/>), or the expansion's <c>cfg\HERC_RES.DAT</c>
/// (docs/es1/formats/herc-diagrams.md#the-expansions-resource-file). The tables loaded from an entry's paths are kept at
/// its index, and every member that takes a chassis reads them at <see cref="Index"/>'s, which for the base game's
/// entries is the chassis itself.</para>
/// </summary>
public sealed class Es1HercArt {
	/// <summary>The weapon an empty mount carries, 17.</summary>
	public const short EmptyMount = Es1HercRecord.EmptyMount;

	/// <summary><c>Herc_MountDrawOrder</c> (<c>000803d8</c>), nine words per chassis, the mounts in the order the diagram draws them; a place past the chassis' mounts holds 0.</summary>
	private static readonly short[][] BaseMountDrawOrder = [
		[1, 2, 0], [1, 2, 0], [3, 2, 1, 0], [4, 3, 2, 1, 0], [5, 2, 4, 1, 3, 0], [1, 6, 4, 3, 5, 2, 0],
		[1, 6, 4, 3, 7, 5, 2, 0], [1, 8, 3, 6, 4, 2, 5, 7, 0],
	];

	/// <summary>The layout files, the table at <c>000804d0</c>, in <c>cfg\</c>.</summary>
	private static readonly string[] BaseLayoutFiles = ["ROAD", "GUNS", "RAPT", "TOMA", "PATR", "PANT", "HERC", "COLO"];

	/// <summary>The damage-mark files, the table at <c>0008057c</c>, in <c>cfg\</c>, less <c>DMG1.DAT</c>.</summary>
	private static readonly string[] BaseDamageFiles = ["ROAD", "GUNN", "RAPT", "TOMA", "PATR", "PNTH", "HERC", "COLO"];

	/// <summary>The chassis names the <c>WEP1</c>, <c>OUTL</c> and <c>WEPD</c> path tables (<c>000800f4</c>, <c>00080264</c>, <c>000801ac</c>) put before the bank's kind.</summary>
	private static readonly string[] BaseBankNames = ["ROAD", "GUNS", "RAPT", "TOMA", "PATR", "PNTH", "HERC", "COLL"];

	/// <summary>The chassis names of the <c>DMG1</c> path table <c>0008031c</c>.</summary>
	private static readonly string[] BaseDamageBankNames = ["ROAD", "GUNN", "RAPT", "TOMA", "PATR", "PNTH", "HERC", "COLO"];

	/// <summary>The chassis names of the <c>BILD</c> path table <c>000803b0</c>, for chassis 2 to 7 (none for 0 and 1).</summary>
	private static readonly string?[] BaseBuildingBankNames = [null, null, "RAPT", "TOMA", "PATR", "PNTH", "HERC", "COLO"];

	/// <summary><c>Herc_BodyPositions</c> (<c>000a0398</c>), which <c>Herc_StaticInit</c> (<c>00025090</c>) fills: each chassis' body point.</summary>
	private static readonly int[][] BaseBodyPositions = [[77, 99], [77, 89], [83, 64], [86, 53], [75, 57], [73, 37], [72, 37], [58, 26]];

	/// <summary><c>Herc_BuildPositions</c> (<c>000a03d8</c>), which <c>Herc_StaticInit</c> fills: the <c>BILD</c> frames' points, one for chassis 2 to 4 and two for 5 to 7.</summary>
	private static readonly int[][][] BaseBuildPositions = [
		[], [], [[84, 97]], [[86, 94]], [[84, 92]], [[78, 50], [78, 85]], [[78, 51], [78, 91]], [[74, 41], [74, 82]],
	];

	/// <summary>
	/// The base game's image tables as entries, one per chassis 0 to 7 in that order: the path tables' names, the mount
	/// counts of <c>000803c8</c> (<see cref="Es1HercRecord.MountCounts"/>), <c>Herc_MountDrawOrder</c>,
	/// <c>Herc_BodyPositions</c> and <c>Herc_BuildPositions</c>.
	/// </summary>
	public static readonly IReadOnlyList<Es1HercResourceRecord> BaseEntries = [.. Enumerable.Range(0, BaseMountDrawOrder.Length).Select(chassis => new Es1HercResourceRecord {
		Chassis = (short)chassis,
		MountDrawOrder = BaseMountDrawOrder[chassis][..Es1HercRecord.MountCounts[chassis]],
		WeaponBank = $@"RES32\{BaseBankNames[chassis]}WEP1.DBA",
		DamagedWeaponBank = $@"RES32\{BaseBankNames[chassis]}WEPD.DBA",
		OutlineBank = $@"RES32\{BaseBankNames[chassis]}OUTL.DBA",
		DamageMarkBank = $@"RES32\{BaseDamageBankNames[chassis]}DMG1.DBA",
		BuildBank = BaseBuildingBankNames[chassis] is { } building ? $@"RES32\{building}BILD.DBA" : "",
		BodyPoint = BaseBodyPositions[chassis],
		BuildPoints = BaseBuildPositions[chassis],
		LayoutFile = $@"CFG\{BaseLayoutFiles[chassis]}.DAT",
		DamageMarksFile = $@"CFG\{BaseDamageFiles[chassis]}DMG1.DAT",
	})];

	/// <summary>The kinds of art bank, each a table of a bank per entry.</summary>
	public enum Bank {
		/// <summary><c>&lt;chassis&gt;WEP1.DBA</c>, the table <c>0007ff9c</c> (<c>ES1XGO 00077ef0</c>): the body and the weapons' pictures.</summary>
		Weapons,

		/// <summary><c>&lt;chassis&gt;OUTL.DBA</c>, <c>0007ffbc</c> (<c>ES1XGO 00077ef4</c>): the mounts' outlines.</summary>
		Outlines,

		/// <summary><c>&lt;chassis&gt;DMG1.DBA</c>, <c>0007ffdc</c> (<c>ES1XGO 00077ef8</c>): the damage marks.</summary>
		DamageMarks,

		/// <summary><c>&lt;chassis&gt;WEPD.DBA</c>, <c>0007fffc</c> (<c>ES1XGO 00077efc</c>): the damaged weapons' pictures.</summary>
		DamagedWeapons,

		/// <summary><c>&lt;chassis&gt;BILD.DBA</c>, <c>0008001c</c> (<c>ES1XGO 00077f00</c>): the body being built.</summary>
		Building,
	}

	private readonly GameContent? _content;

	/// <summary>The chassis' entries, the base game's or <c>cfg\HERC_RES.DAT</c>'s.</summary>
	private readonly IReadOnlyList<Es1HercResourceRecord> _entries;

	/// <summary>Per kind of <see cref="Bank"/>, each entry's bank; null a bank not loaded.</summary>
	private readonly IReadOnlyList<DynamixBitmap>?[][] _banks;

	/// <summary>The tables as the image holds them before <c>Shell_LoadData</c>: none, and no archive to load a bank from.</summary>
	public static Es1HercArt Empty() => new(null, [], expansion: false);

	private Es1HercArt(GameContent? content, IReadOnlyList<Es1HercResourceRecord> entries, bool expansion) {
		_content = content;
		_entries = entries;
		IsExpansion = expansion;
		_banks = [.. Enumerable.Range(0, Enum.GetValues<Bank>().Length).Select(_ => new IReadOnlyList<DynamixBitmap>?[entries.Count])];
		Layouts = new Es1HercLayout?[entries.Count];
		DamageMarks = new Es1HercDamageMarks?[entries.Count];
	}

	/// <summary>Whether the entries are the expansion's <c>cfg\HERC_RES.DAT</c>, whose diagram code differs (<see cref="Es1HercDiagrams"/>).</summary>
	public bool IsExpansion { get; }

	/// <summary>The chassis' entries, the base game's (<see cref="BaseEntries"/>) or <c>cfg\HERC_RES.DAT</c>'s; the expansion's word <c>ES1XGO 00077ee8</c> is their count.</summary>
	public IReadOnlyList<Es1HercResourceRecord> Entries => _entries;

	/// <summary>
	/// The words <c>000aae0e</c> + 6 × chassis and the mount arrays at <c>000aae0a</c> (the expansion's at
	/// <c>ES1XGO 0009e662</c>): each entry's layout file; null one that did not read.
	/// </summary>
	private Es1HercLayout?[] Layouts { get; }

	/// <summary>The lists at <c>000aae3a</c> (the expansion's at <c>ES1XGO 0009e666</c>): each entry's damage-marks file; null one that did not read.</summary>
	private Es1HercDamageMarks?[] DamageMarks { get; }

	/// <summary>
	/// The area arrays at <c>0008003c</c> (the expansion's at <c>ES1XGO 00077f04</c>), one per chassis <c>cfg\hotspot.dat</c>
	/// holds, in the file's order, each area's rect at its <c>+0</c> with the smaller corner first; the dword
	/// <c>0007fce4</c> (<c>ES1XGO 00077c20</c>) points at them while a hangar screen tests the mouse against them
	/// (<see cref="Menus.Es1MenuGlobals.HangarAreas"/>). Empty when the file does not read.
	/// </summary>
	public Es1Rect[][] Hotspots { get; private set; } = [];

	/// <summary>
	/// <c>Shell_LoadData</c>'s loads of the HERC diagrams (docs/es1/formats/herc-diagrams.md): <c>HercLayout_Load</c>
	/// (<c>00021d0c</c>), <c>HercDamageMarks_Load</c> (<c>00022252</c>), <c>HercHotspots_Load</c> (<c>00022404</c>) and
	/// <c>HercArt_LoadAllBanks</c> (<c>0002280f</c>), in that order; <c>LoadDamageDat_Shell</c> runs between the second and
	/// the third, in <see cref="Es1RepairCosts.Load"/>. The expansion's <c>Shell_LoadData</c> runs <c>HercResources_Load</c>
	/// (<c>ES1XGO 00020dc0</c>) first and each of the four twins over its entries. Retail reads whatever a missing file's
	/// stream gives; such a file is reported and left null here, and an expansion whose <c>cfg\HERC_RES.DAT</c> does not
	/// read has no entries, engine guards.
	/// </summary>
	/// <param name="content">The game's content.</param>
	/// <param name="expansion">Whether the build is the expansion's, whose entries are <c>cfg\HERC_RES.DAT</c>'s.</param>
	public static Es1HercArt Load(GameContent content, bool expansion) {
		var entries = expansion ? ReadTable(content, @"CFG\HERC_RES.DAT", new Es1HercResourcesTransformer())?.Chassis ?? [] : BaseEntries;
		var art = new Es1HercArt(content, entries, expansion);
		for (int index = 0; index < entries.Count; index++) {
			art.Layouts[index] = ReadTable(content, entries[index].LayoutFile, new Es1HercLayoutTransformer());
			art.DamageMarks[index] = ReadTable(content, entries[index].DamageMarksFile, new Es1HercDamageMarksTransformer());
		}

		if (ReadTable(content, @"CFG\HOTSPOT.DAT", new Es1HercHotspotsTransformer()) is { } hotspots) {
			art.Hotspots = [.. hotspots.Chassis.Select(chassis => chassis.Areas.Select(area => new Es1Rect(
				Math.Min(area.X0, area.X1), Math.Min(area.Y0, area.Y1), Math.Max(area.X0, area.X1), Math.Max(area.Y0, area.Y1))).ToArray())];
		}

		art.LoadAllBanks();
		return art;
	}

	/// <summary>
	/// A content file by its path, a folder, a backslash and a name; the whole path a name in no folder when it has no
	/// backslash.
	/// </summary>
	/// <param name="content">The game content.</param>
	/// <param name="path">The file's path.</param>
	private static byte[]? ReadPath(GameContent content, string path) {
		int slash = path.LastIndexOf('\\');
		return content.Read(slash < 0 ? "" : path[..slash], path[(slash + 1)..]);
	}

	private static T? ReadTable<T>(GameContent content, string path, Es1WalkedFileTransformer<T> transformer) where T : class {
		try {
			if (ReadPath(content, path) is { } bytes && transformer.Parse(bytes) is { } table) {
				return table;
			}
		} catch (InvalidDataException ex) {
			Console.Error.WriteLine($"{path} does not read ({ex.Message}).");
			return null;
		}

		Console.Error.WriteLine($"{path} is missing or unreadable: the HERC diagrams lack it.");
		return null;
	}

	/// <summary>
	/// <c>HercResources_ChassisIndex</c> (<c>ES1XGO 000225cc</c>): the index of the first entry whose chassis is
	/// <paramref name="chassis"/>, or −1. For the base game's entries that is the chassis itself, 0 to 7, which is how its
	/// code indexes its tables.
	/// </summary>
	/// <param name="chassis">The chassis.</param>
	public short Index(short chassis) {
		for (short index = 0; index < _entries.Count; index++) {
			if (_entries[index].Chassis == chassis) {
				return index;
			}
		}

		return -1;
	}

	/// <summary>The entry of <paramref name="chassis"/> (<see cref="Index"/>), or null for −1.</summary>
	/// <param name="chassis">The chassis.</param>
	public Es1HercResourceRecord? Entry(short chassis) => Index(chassis) is >= 0 and var index ? _entries[index] : null;

	/// <summary>
	/// The mount count of entry <paramref name="index"/>: the base game's words at <c>000803c8</c>, the expansion's
	/// <c>[ES1XGO 00077f28]</c>. Retail reads outside the table for an index outside it, 0 here, an engine guard.
	/// </summary>
	/// <param name="index">The entry's index.</param>
	public short MountCountAt(int index) => index >= 0 && index < _entries.Count ? (short)_entries[index].MountDrawOrder.Length : (short)0;

	/// <summary>The mount count of <paramref name="chassis"/>'s entry (<see cref="MountCountAt"/> of <see cref="Index"/>).</summary>
	/// <param name="chassis">The chassis.</param>
	public short MountCount(short chassis) => MountCountAt(Index(chassis));

	/// <summary>The layout file of <paramref name="chassis"/>'s entry; null for none or one that did not read.</summary>
	/// <param name="chassis">The chassis.</param>
	public Es1HercLayout? Layout(short chassis) => Index(chassis) is >= 0 and var index ? Layouts[index] : null;

	/// <summary>The damage-marks file of <paramref name="chassis"/>'s entry; null for none or one that did not read.</summary>
	/// <param name="chassis">The chassis.</param>
	public Es1HercDamageMarks? DamageMarksOf(short chassis) => Index(chassis) is >= 0 and var index ? DamageMarks[index] : null;

	/// <summary>
	/// <c>HercArt_LoadAllBanks</c> (<c>0002280f</c>, the expansion's <c>ES1XGO 00021f7c</c>): for each entry its
	/// <c>WEP1</c>, <c>OUTL</c>, <c>DMG1</c> and <c>WEPD</c> banks, and for an index above 1 its <c>BILD</c> bank, each
	/// loaded over what the table held.
	/// </summary>
	private void LoadAllBanks() {
		for (int index = 0; index < _entries.Count; index++) {
			foreach (var bank in new[] { Bank.Weapons, Bank.Outlines, Bank.DamageMarks, Bank.DamagedWeapons }) {
				_banks[(int)bank][index] = LoadBank(bank, index);
			}

			if (index > 1) {
				_banks[(int)Bank.Building][index] = LoadBank(Bank.Building, index);
			}
		}
	}

	/// <summary>The <paramref name="bank"/> of <paramref name="chassis"/>' entry as its table holds it; null when it is not loaded or the chassis has no entry.</summary>
	/// <param name="bank">The kind of bank.</param>
	/// <param name="chassis">The chassis.</param>
	public IReadOnlyList<DynamixBitmap>? Loaded(Bank bank, short chassis) =>
		Index(chassis) is >= 0 and var index ? _banks[(int)bank][index] : null;

	/// <summary>
	/// The <paramref name="bank"/> of <paramref name="chassis"/>' entry, loaded with <c>Resource_LoadBitmapArray</c>
	/// (<c>0004b7df</c>) from the entry's path into its table when the table holds none, as <c>Herc_BuildDiagram</c>,
	/// <c>Herc_SetBodyPicture</c>, <c>MountPicture_Set</c> and <c>Herc_DrawDamageMarks</c> each do the first time a chassis
	/// needs one. Retail indexes the tables with no bounds test; a chassis with no entry, or an entry with no path for the
	/// bank, has none here, an engine guard.
	/// </summary>
	/// <param name="bank">The kind of bank.</param>
	/// <param name="chassis">The chassis.</param>
	public IReadOnlyList<DynamixBitmap>? Need(Bank bank, short chassis) =>
		Index(chassis) is >= 0 and var index ? _banks[(int)bank][index] ??= LoadBank(bank, index) : null;

	/// <summary>
	/// <c>HercArt_FreeChassisBanks</c> (<c>000228aa</c>, the expansion's <c>ES1XGO 00022044</c>, which takes the index):
	/// each of the entry's five banks that is loaded destroyed and its table's entry nulled, so the next <see cref="Need"/>
	/// loads it again. <c>HercArt_FreeAllBanks</c> (<c>00022981</c>) runs it for every entry.
	/// </summary>
	/// <param name="chassis">The chassis whose banks are freed.</param>
	public void FreeChassisBanks(short chassis) {
		if (Index(chassis) is not (>= 0 and var index)) {
			return;
		}

		foreach (var table in _banks) {
			table[index] = null;
		}
	}

	private IReadOnlyList<DynamixBitmap>? LoadBank(Bank bank, int index) {
		var entry = _entries[index];
		string path = bank switch {
			Bank.Weapons => entry.WeaponBank,
			Bank.Outlines => entry.OutlineBank,
			Bank.DamagedWeapons => entry.DamagedWeaponBank,
			Bank.DamageMarks => entry.DamageMarkBank,
			_ => entry.BuildBank,
		};

		if (path.Length == 0 || _content == null) {
			return null;
		}

		var frames = ReadPath(_content, path) is { } bytes ? new DynamixBitmapArrayTransformer().Parse(bytes)?.Images : null;
		if (frames == null) {
			Console.Error.WriteLine($"{path} is missing or unreadable: the HERC diagrams draw without it.");
		}

		return frames;
	}

	/// <summary>
	/// A bank's frame, the frame pointers at its <c>+8</c> read with no bounds test in retail; null here for no bank or
	/// a frame outside it, an engine guard.
	/// </summary>
	/// <param name="bank">The frames, or null.</param>
	/// <param name="frame">The frame's number.</param>
	public static DynamixBitmap? Frame(IReadOnlyList<DynamixBitmap>? bank, int frame) =>
		bank != null && frame >= 0 && frame < bank.Count ? bank[frame] : null;

	/// <summary>
	/// <c>HercLayout_Find</c> (<c>00022024</c>, the expansion's <c>ES1XGO 000216e8</c>, which takes the index): the first
	/// of the chassis' mount's records whose weapon is the weapon, or null. Retail tests neither the mount nor the chassis;
	/// a mount or chassis the tables do not hold has no records here, an engine guard. With <see cref="FixRhinoTopMount"/>,
	/// a record of <see cref="RhinoTopMountPoints"/> comes back with its points moved.
	/// </summary>
	/// <param name="weapon">The weapon number.</param>
	/// <param name="mount">The mount number.</param>
	/// <param name="chassis">The chassis number.</param>
	public Es1HercLayoutItem? Find(short weapon, short mount, short chassis) {
		if (Layout(chassis) is not { } layout || mount < 0 || mount >= layout.Mounts.Length) {
			return null;
		}

		var item = Array.Find(layout.Mounts[mount].Items, item => item.Weapon == weapon);
		if (item == null || chassis != RhinoChassis || mount != RhinoTopMount || !FixRhinoTopMount
				|| Array.FindIndex(RhinoTopMountPoints, fix => fix.Weapon == weapon) is not (>= 0 and var index)) {
			return item;
		}

		var (_, x, y) = RhinoTopMountPoints[index];
		return new Es1HercLayoutItem {
			Frame = item.Frame,
			Weapon = item.Weapon,
			FirstX = x,
			FirstY = y,
			SecondX = (short)(item.SecondX + x - item.FirstX),
			SecondY = (short)(item.SecondY + y - item.FirstY),
		};
	}

	/// <summary>The RHINO's chassis and its top centre mount, whose <c>cfg\PANT.DAT</c> records <see cref="RhinoTopMountPoints"/> corrects.</summary>
	public const short RhinoChassis = 5, RhinoTopMount = 3;

	/// <summary>
	/// <b>This engine's own</b> point for one of <c>cfg\PANT.DAT</c>'s mount 3 records, the picture's top-left: the jammer
	/// pod (weapon 13), which the file puts at (84, 63), on the chest, moved to the top of the torso where the missile racks
	/// sit. Its outline moves with it. Chosen by eye against the body.
	/// </summary>
	public static readonly (short Weapon, short X, short Y)[] RhinoTopMountPoints = [(13, 102, 24)];

	/// <summary>
	/// <b>This engine's own</b> point for the damaged picture of one of <c>cfg\PANT.DAT</c>'s mount 3 records: the EMP
	/// (weapon 4), whose <c>WEPD</c> frame 17 is a 48×29 drawing of the cannon angled up where its <c>WEP1</c> frame 18 is a
	/// 56×20 one, both drawn at the record's (88, 27). The outline, which doesn't match, stays the record's.
	/// </summary>
	public static readonly (short Weapon, short X, short Y)[] RhinoTopMountDamagedPoints = [(4, 93, 22)];

	/// <summary>
	/// The point a mount's damaged picture is drawn at: the record's first point, retail's, or with
	/// <see cref="FixRhinoTopMount"/> a point of <see cref="RhinoTopMountDamagedPoints"/>.
	/// </summary>
	/// <param name="record">The record <see cref="Find"/> gave.</param>
	/// <param name="mount">The mount the record was found for.</param>
	/// <param name="chassis">The chassis.</param>
	public static (int X, int Y) DamagedPicturePoint(Es1HercLayoutItem record, short mount, short chassis) {
		if (chassis == RhinoChassis && mount == RhinoTopMount && FixRhinoTopMount
				&& Array.FindIndex(RhinoTopMountDamagedPoints, fix => fix.Weapon == record.Weapon) is >= 0 and var index) {
			return (RhinoTopMountDamagedPoints[index].X, RhinoTopMountDamagedPoints[index].Y);
		}

		return (record.FirstX, record.FirstY);
	}

	/// <summary>
	/// Whether <see cref="Find"/> answers <see cref="RhinoTopMountPoints"/>' points for the RHINO's top centre mount. Off,
	/// the file's (docs/es1/formats/herc-diagrams.md#the-mount-pictures). <b>This engine's own</b>, from
	/// <see cref="Settings.Es1TweakSettingDefinitions.FixRhinoTopMount"/>.
	/// </summary>
	public static bool FixRhinoTopMount =>
		Engine.Settings.TweakSettings.Current.GetSettingValue(Settings.Es1TweakSettingDefinitions.FixRhinoTopMount);

	/// <summary><c>HercLayout_FindFrame</c> (<c>00022086</c>): the frame of <see cref="Find"/>'s record, or −1.</summary>
	public short FindFrame(short weapon, short mount, short chassis) => Find(weapon, mount, chassis)?.Frame ?? -1;

	/// <summary>
	/// <c>HercLayout_FindSecondPoint</c> (<c>0002219f</c>): the second point of <see cref="Find"/>'s record, which places
	/// the mount's outline, or (0, 0). <c>HercLayout_FindFirstPoint</c> (<c>000220ec</c>), its sibling for the first point,
	/// has no caller <c>es2_xref.py</c> finds (herc-diagrams.md's Open) and is not ported.
	/// </summary>
	public (int X, int Y) FindSecondPoint(short weapon, short mount, short chassis) =>
		Find(weapon, mount, chassis) is { } item ? (item.SecondX, item.SecondY) : (0, 0);
}
