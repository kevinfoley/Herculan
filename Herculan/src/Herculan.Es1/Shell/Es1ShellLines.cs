namespace Herculan.Es1.Shell;

/// <summary>
/// The numbers of the <c>eng\watext.bin</c> lines the shell reads, per build (<see cref="Es1ShellData.Lines"/>). The
/// expansion's <c>PSHELL2.VOL</c> copy of the file has 310 lines where the base game's has 272, every line from
/// <c>0x23</c> on moved by +1 to +<c>0x23</c>, and the expansion's shell reads every line at its new number whatever
/// the battle set. Each member names the base function or table it was read at and the expansion's (<c>ES1XGO</c>).
/// The lists end with −1; the lines the two builds share stay with their readers (<c>Es1PrefsMenu</c>'s, MISSION
/// PARAMS' and the battle-set picker's).
/// </summary>
public sealed class Es1ShellLines {
	private Es1ShellLines() {
	}

	/// <summary>The base game's lines.</summary>
	public static Es1ShellLines Base { get; } = new() {
		KindLines = [0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x29, -1],
		ChassisLines = [0x1b, 0x1c, 0x1d, 0x1e, 0x1f, 0x20, 0x21, 0x22, -1],
		PilotLines = Range(0x55, 0x7a),
		MissileTypeLines = [0x40, 0x41, 0x42, 0x44, -1],
		LevelLines = Range(0x7b, 0x7f),
		SalvageNumberLine = 0xb9, CostNumberLine = 0xba, AllocatedNumberLine = 0xbb,
		ProceedLine = 0xbe, NewMoreLine = 0xbd, ProceedMoreLine = 0xbf, NewLine = 0xbc,
		BeginLine = 0xc0, BriefingMoreLine = 0xc3, BeginMoreLine = 0xc1, BriefingLine = 0xc2,
		ScrapLine = 0xcd, BuildLine = 0xce,
		WeaponNames = 0xd5,
		StatsLines = 0xa7, DifficultyLabel = -1,
		RankLines = 0xa1, UnassignedLine = 0xa6,
		FabricationLines = 0xc4, UnitLines = -1,
		InternalLines = Range(0x80, 0x88)[..^1], ExternalLines = Range(0x89, 0x8e)[..^1], EmptyMountLine = 0xa0, FirstWeaponLine = 0x8f,
		ArmingLabels = 0xcf, SizeLines = 0xf8, WeaponRangeLines = 0xea, MissileTypeNames = 0x106, MissileRangeLines = 0x10b,
		NoMissileTypeLine = 0x10a,
		CareerWeaponLines = [0x2e, 0x2f, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3a, 0x3b, 0x3c, 0x3d, 0x3e, 0x2d],
		SingleWeaponLines = [0x47, 0x48, 0x49, 0x4a, 0x4b, 0x4c, 0x4d, 0x4e, 0x4f, 0x50, 0x51, 0x52, 0x53, 0x54, 0x3c, 0x3d, 0x3e, 0x2d],
		WeaponCount = 17,
	};

	/// <summary>The expansion's lines.</summary>
	public static Es1ShellLines Expansion { get; } = new() {
		KindLines = [0x24, 0x25, 0x26, 0x27, 0x28, 0x29, 0x2a, -1],
		ChassisLines = [0x1b, 0x1c, 0x1d, 0x1e, 0x1f, 0x20, 0x21, 0x22, 0x23, -1],
		PilotLines = Range(0x5e, 0x83),
		MissileTypeLines = [0x45, 0x46, 0x47, 0x49, -1],
		LevelLines = Range(0x84, 0x88),
		SalvageNumberLine = 0xc7, CostNumberLine = 0xc8, AllocatedNumberLine = 0xc9,
		ProceedLine = 0xcc, NewMoreLine = 0xcb, ProceedMoreLine = 0xcd, NewLine = 0xca,
		BeginLine = 0xce, BriefingMoreLine = 0xd1, BeginMoreLine = 0xcf, BriefingLine = 0xd0,
		ScrapLine = 0xdb, BuildLine = 0xdc,
		WeaponNames = 0xe3,
		StatsLines = 0xb4, DifficultyLabel = 0xc5,
		RankLines = 0xae, UnassignedLine = 0xb3,
		FabricationLines = 0xd2, UnitLines = 0x133,
		InternalLines = Range(0x89, 0x91)[..^1], ExternalLines = Range(0x92, 0x97)[..^1], EmptyMountLine = 0xa9, FirstWeaponLine = 0x98,
		ArmingLabels = 0xdd, SizeLines = 0x113, WeaponRangeLines = 0xfd, MissileTypeNames = 0x129, MissileRangeLines = 0x12e,
		NoMissileTypeLine = 0x12d,
		CareerWeaponLines = [
			0x2f, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3a, 0x3b, 0x3c, 0x3d, 0x3e, 0x3f, 0x2e,
			0x40, 0x41, 0x42, 0x43, -1,
		],
		SingleWeaponLines = [
			0x4c, 0x4d, 0x4e, 0x4f, 0x50, 0x51, 0x52, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x3d, 0x3e, 0x3f, 0x2e,
			0x5a, 0x5b, 0x5c, 0x5d, -1,
		],
		WeaponCount = 22,
	};

	/// <summary>A run of consecutive lines and −1.</summary>
	/// <param name="first">The first line.</param>
	/// <param name="last">The last line.</param>
	private static short[] Range(int first, int last) => [.. Enumerable.Range(first, last - first + 1).Select(line => (short)line), -1];

	/// <summary>The SINGLE MISSION menu's mission types, list 1101: the base game's <c>00081264</c>, the expansion's <c>00078d4c</c>.</summary>
	public required short[] KindLines { get; init; }

	/// <summary>ARMING's chassis list 1903: the base game's <c>00081250</c>, the eight chassis' names; the expansion's <c>00078d38</c>, nine, the APOCALYPSE last.</summary>
	public required short[] ChassisLines { get; init; }

	/// <summary>ARMING's pilot list 1904, PLAYER, the 36 squadmates' names and UNASSIGNED: the base game's <c>000811e8</c>, the expansion's <c>00078cd0</c>.</summary>
	public required short[] PilotLines { get; init; }

	/// <summary>The missile types' list 1809, SARH, ARH, ARM and EO: the base game's <c>000812c4</c>, the expansion's <c>00078dbc</c>.</summary>
	public required short[] MissileTypeLines { get; init; }

	/// <summary>
	/// The five repair levels, NOMINAL to DESTROYED, the lists 1905 and 1922: the base game's <c>00081238</c>, the
	/// expansion's <c>00078d20</c>.
	/// </summary>
	public required short[] LevelLines { get; init; }

	/// <summary>
	/// The lines <c>WaText_NumberLine</c> prints into for the number lists, salvage 1907, cost 1906 and 1927, allocated
	/// 1923: <c>Menu_ListLines</c> (<c>0003750d</c>, the expansion's <c>00034674</c>) and <c>Menu_NumberLines</c>
	/// (<c>000374af</c>, the expansion's <c>0003461c</c>, ids at <c>00078dcc</c>).
	/// </summary>
	public required short SalvageNumberLine { get; init; }

	/// <inheritdoc cref="SalvageNumberLine"/>
	public required short CostNumberLine { get; init; }

	/// <inheritdoc cref="SalvageNumberLine"/>
	public required short AllocatedNumberLine { get; init; }

	/// <summary>
	/// The career menu's buttons as <c>Menu_Open</c> (<c>0003969e</c>, the expansion's <c>00036878</c>) sets them: with
	/// no careers PROCEED and NEW..., otherwise PROCEED... and NEW.
	/// </summary>
	public required short ProceedLine { get; init; }

	/// <inheritdoc cref="ProceedLine"/>
	public required short NewMoreLine { get; init; }

	/// <inheritdoc cref="ProceedLine"/>
	public required short ProceedMoreLine { get; init; }

	/// <inheritdoc cref="ProceedLine"/>
	public required short NewLine { get; init; }

	/// <summary>The service bay's BEGIN MISSION and BRIEFING buttons as <c>Menu_Open</c> sets them for screen 1700.</summary>
	public required short BeginLine { get; init; }

	/// <inheritdoc cref="BeginLine"/>
	public required short BriefingMoreLine { get; init; }

	/// <inheritdoc cref="BeginLine"/>
	public required short BeginMoreLine { get; init; }

	/// <inheritdoc cref="BeginLine"/>
	public required short BriefingLine { get; init; }

	/// <summary>
	/// BUILD's button, SCRAP HERC and BUILD HERC: <c>Menu_Open</c>'s for screen 2000 with a marked HERC, and BUILD's
	/// handler's (<c>00030c86</c>; the expansion's SCRAP at <c>0002ebe3</c>, BUILD at <c>0002eb44</c>).
	/// </summary>
	public required short ScrapLine { get; init; }

	/// <inheritdoc cref="ScrapLine"/>
	public required short BuildLine { get; init; }

	/// <summary>The first weapon's name, TECH RELEASE's (<c>Menu_BuildFromDlg</c>, the expansion's at <c>00037438</c>) and ARMING's.</summary>
	public required short WeaponNames { get; init; }

	/// <summary>
	/// The first of the career stats' and the debriefing results' labels, NAME:, from which their readers count
	/// (<c>CareerStatsHotspot_Draw</c> <c>0001705e</c>, the expansion's <c>00017d34</c>; <c>DebriefingResultsHotspot_Draw</c>
	/// <c>000175d7</c>, the expansion's <c>000181c8</c>).
	/// </summary>
	public required short StatsLines { get; init; }

	/// <summary>The expansion's career stats' DIFFICULTY: (<c>ES1XGO 00018134</c>); −1 in the base game, whose stats have none.</summary>
	public required short DifficultyLabel { get; init; }

	/// <summary>CREW's pilot lines' first rank and UNASSIGNED (<c>PilotLinesHotspot_Draw</c> <c>00017b4a</c>, the expansion's <c>00018688</c>).</summary>
	public required short RankLines { get; init; }

	/// <inheritdoc cref="RankLines"/>
	public required short UnassignedLine { get; init; }

	/// <summary>
	/// BUILD's panel's TYPE:, from which its labels count (<c>FabricationMenu_DrawPanel</c> <c>0002845c</c>, the
	/// expansion's <c>000272a0</c>).
	/// </summary>
	public required short FabricationLines { get; init; }

	/// <summary>The expansion's TONS, then KPH and WEAPONS, which its BUILD panel prints after the values; −1 in the base game, whose formats hold the words.</summary>
	public required short UnitLines { get; init; }

	/// <summary>
	/// <c>Herc_BuildStatusLines</c>' (<c>00024d99</c>, the expansion's <c>000241a8</c>) internal words' and external
	/// areas' lines, the base game's <c>0007ff6c</c> and <c>0007ff80</c>, the expansion's <c>00077ec4</c> and
	/// <c>00077ed8</c>, here without their ends.
	/// </summary>
	public required short[] InternalLines { get; init; }

	/// <inheritdoc cref="InternalLines"/>
	public required short[] ExternalLines { get; init; }

	/// <summary><c>Herc_BuildStatusLines</c>' line for an empty mount, <c>---- NONE</c>, and its first weapon's.</summary>
	public required short EmptyMountLine { get; init; }

	/// <inheritdoc cref="EmptyMountLine"/>
	public required short FirstWeaponLine { get; init; }

	/// <summary>
	/// ARMING's panels' TYPE:, from which RANGE:, MISSILES:, POWER: and SIZE: count (<c>Arming_DrawWeaponInfo</c>
	/// <c>0002d5bf</c>, the expansion's <c>0002bef8</c>; <c>Arming_DrawMissileInfo</c> <c>0002dacf</c>, the expansion's
	/// <c>0002c2a0</c>).
	/// </summary>
	public required short ArmingLabels { get; init; }

	/// <summary>ARMING's panels' first weapon's size or power, first weapon's range, first missile type's name and range, and NONE for a rack with no type.</summary>
	public required short SizeLines { get; init; }

	/// <inheritdoc cref="SizeLines"/>
	public required short WeaponRangeLines { get; init; }

	/// <inheritdoc cref="SizeLines"/>
	public required short MissileTypeNames { get; init; }

	/// <inheritdoc cref="SizeLines"/>
	public required short MissileRangeLines { get; init; }

	/// <inheritdoc cref="SizeLines"/>
	public required short NoMissileTypeLine { get; init; }

	/// <summary>
	/// ARMING's career weapon table, per weapon its line, the bracketed lines whose count
	/// <see cref="Menus.Es1ArmingGlobals.FormatCounts"/> writes, and 17's NONE: the base game's
	/// <c>Arming_CareerWeaponLines</c> (<c>00081274</c>), <c>0x2e</c> + the weapon for 0 to 16 and <c>0x2d</c> for 17,
	/// 18 words; the expansion's <c>00078d5c</c>, <c>0x2f</c> + the weapon for 0 to 16, <c>0x2e</c> for 17,
	/// <c>0x40</c> to <c>0x43</c> for 18 to 21, and −1, 23 words.
	/// </summary>
	public required short[] CareerWeaponLines { get; init; }

	/// <summary>
	/// ARMING's single-mission weapon table: the base game's <c>Arming_SingleWeaponLines</c> (<c>0008129c</c>),
	/// <c>0x47</c> to <c>0x54</c> for 0 to 13, the career's lines <c>0x3c</c> to <c>0x3e</c> for 14 to 16 and
	/// <c>0x2d</c> for 17; the expansion's <c>00078d8c</c>, <c>0x4c</c> to <c>0x59</c>, <c>0x3d</c> to <c>0x3f</c>,
	/// <c>0x2e</c>, then <c>0x5a</c> to <c>0x5d</c> for 18 to 21, and −1.
	/// </summary>
	public required short[] SingleWeaponLines { get; init; }

	/// <summary>
	/// The weapons ARMING's list offers and the list positions its position lookup scans: the base game's 17
	/// (<c>Arming_WeaponListPosition</c> <c>000370ec</c>, <c>Arming_BuildWeaponList</c> <c>000371ad</c>), the
	/// expansion's 22 (<c>0003421c</c>, <c>000342d0</c>).
	/// </summary>
	public required short WeaponCount { get; init; }
}
