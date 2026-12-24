using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Data.File.Dyn;

namespace Herculan.Es1.Shell.Menus;

/// <summary>
/// ARMING's statics, which keep their values from one visit to the next (docs/es1/shell/arming.md#entering-it), and the
/// weapon list's functions (docs/es1/shell/arming.md#the-weapon-list). This engine's bundle of those globals, one per
/// menu context (<see cref="Es1MenuContext.Arming"/>). The expansion's functions read its tables of 22 weapons
/// (<see cref="Es1ShellLines.CareerWeaponLines"/>).
/// </summary>
/// <param name="lines">The build's lines, whose weapon tables the list reads.</param>
public sealed class Es1ArmingGlobals(Es1ShellLines lines) {
	/// <summary>The weapon an empty mount carries, 17, whose line in either table is NONE.</summary>
	public const short EmptyMount = Es1HercRecord.EmptyMount;

	/// <summary>
	/// The word before each table, which <see cref="WeaponListPosition"/> reads for weapon −1: <c>00081272</c>, the −1
	/// ending the SINGLE MISSION menu's list <c>00081264</c>, before the career table, and <c>0008129a</c>, 0, before the
	/// single mission's. The expansion's are the same words, <c>00078d5a</c> ending its list <c>00078d4c</c>, and
	/// <c>00078d8a</c>.
	/// </summary>
	private const short CareerLineBefore = -1, SingleLineBefore = 0;

	/// <summary>The words <see cref="ListLines"/> has room for here; retail's static runs on unchecked.</summary>
	private const int ListRoom = 0x20;

	/// <summary>
	/// <c>Arming_ListLines</c> (<c>000ab30c</c>), zeroes in the image: the line numbers <see cref="BuildWeaponList"/>
	/// last wrote, ended by −1, with the words past the end as earlier builds left them, which the two position lookups
	/// read.
	/// </summary>
	public short[] ListLines { get; } = new short[ListRoom];

	/// <summary><c>Arming_ShownWeapon</c> (<c>00080d64</c>), 0 in the image: the weapon the panel describes.</summary>
	public short ShownWeapon { get; set; }

	/// <summary><c>Arming_ShownMissileType</c> (<c>00080d66</c>), 0 in the image: the missile type the panel describes.</summary>
	public short ShownMissileType { get; set; }

	/// <summary><c>Arming_AnimatedWeapon</c> (<c>00080d68</c>), 0 in the image: the weapon last shown, against which a pick is a change.</summary>
	public short AnimatedWeapon { get; set; }

	/// <summary><c>Arming_LowMemPictures</c> (<c>00080d6c</c>): <c>res32\allweap.dba</c> while memory is low, none otherwise.</summary>
	public IReadOnlyList<DynamixBitmap>? LowMemPictures { get; set; }

	/// <summary><c>Arming_WeaponLines</c> (<c>00080d60</c>): the lines <c>Arming_SelectWeapon</c> and <c>Arming_Refresh</c> last gave the list.</summary>
	public string?[]? WeaponLines { get; set; }

	/// <summary>
	/// The byte <c>Shell_LowMemory</c> (<c>0007fd09</c>), which the start-up sets when the heap is short; this engine's
	/// memory is never that short, so it stays clear (<see cref="Es1ShellHost"/>'s step 6).
	/// </summary>
	public static bool LowMemory => false;

	/// <summary>The table <see cref="WeaponListPosition"/> and the others read: the single mission's in <c>Shell_Mode</c> 0, the career's in any other.</summary>
	/// <param name="mode"><c>Shell_Mode</c>.</param>
	private short[] Table(short mode) => mode == 0 ? lines.SingleWeaponLines : lines.CareerWeaponLines;

	/// <summary>
	/// The table's word for a weapon, the word before it for −1; retail reads further outside unchecked, which reads 0
	/// here, an engine guard.
	/// </summary>
	/// <param name="mode">The list mode whose table is read.</param>
	/// <param name="weapon">The weapon, -1 and up.</param>
	private short LineOf(short mode, short weapon) {
		if (weapon == -1) {
			return mode == 0 ? SingleLineBefore : CareerLineBefore;
		}

		short[] table = Table(mode);
		return weapon >= 0 && weapon < table.Length ? table[weapon] : (short)0;
	}

	/// <summary>
	/// <c>Arming_WeaponListPosition</c> (<c>000370ec</c>): the first <i>i</i> below the build's
	/// <see cref="Es1ShellLines.WeaponCount"/>, 17 or 22, whose word of <see cref="ListLines"/> is not 0 and equals the
	/// weapon's line, or 17. The words past the list's end take part as they stand.
	/// </summary>
	/// <param name="mode">The arming mode whose list is searched.</param>
	/// <param name="weapon">The weapon number.</param>
	public short WeaponListPosition(short mode, short weapon) {
		short line = LineOf(mode, weapon);
		for (short i = 0; i < lines.WeaponCount; i++) {
			if (ListLines[i] != 0 && ListLines[i] == line) {
				return i;
			}
		}

		return EmptyMount;
	}

	/// <summary>
	/// <c>Arming_WeaponAtListPosition</c> (<c>0003714e</c>): the first weapon of the table, 0 to 17, whose
	/// line equals word <paramref name="position"/> of <see cref="ListLines"/>, or 17. The expansion's scans its 23
	/// words, the −1 that ends the table among them, so a position holding the list's −1 answers 22 there. Retail reads
	/// a position past the list's room unchecked; such a position answers 17 here, an engine guard.
	/// </summary>
	/// <param name="mode">The arming mode whose list is read.</param>
	/// <param name="position">The position in the weapon list.</param>
	public short WeaponAtListPosition(short mode, short position) {
		if (position < 0 || position >= ListLines.Length) {
			return EmptyMount;
		}

		short[] table = Table(mode);
		for (short weapon = 0; weapon < table.Length; weapon++) {
			if (ListLines[position] == table[weapon]) {
				return weapon;
			}
		}

		return EmptyMount;
	}

	/// <summary>
	/// <c>Arming_BuildWeaponList</c> (<c>000371ad</c>, the expansion's <c>ES1XGO 000342d0</c>)
	/// (docs/es1/shell/arming.md#the-weapon-list). With no record nothing is available, a layout the tables lack has no
	/// records, and the list stops at its room, engine guards. The expansion's takes the chassis' index, which
	/// <see cref="Hangar.Es1HercArt.Layout"/> looks up.
	/// </summary>
	/// <param name="context">The menu context.</param>
	/// <param name="mount">The mount, or −1 for every weapon.</param>
	/// <param name="chassis">The chassis number.</param>
	public short[] BuildWeaponList(Es1MenuContext context, short mount, short chassis) {
		var mission = context.Mission;
		var equipment = mission.CurrentRecord?.Equipment;
		var stock = mission.Roster.Stocks[0];
		short[] table = Table(mission.Mode);
		int count = 0;
		bool Offered(short weapon) => (equipment?.IsAvailable(weapon, 1) ?? 0) != 0 || stock.CountIn(weapon) != 0;
		void Add(short weapon) {
			if (count < ListLines.Length - 1) {
				ListLines[count++] = weapon >= 0 && weapon < table.Length ? table[weapon] : (short)0;
			}
		}

		if (mount == -1) {
			for (short weapon = 0; weapon < lines.WeaponCount; weapon++) {
				if (weapon != EmptyMount && Offered(weapon)) {
					Add(weapon);
				}
			}
		} else {
			Add(EmptyMount);
			var layout = context.Data.HercDiagrams.Art.Layout(chassis);
			var records = layout != null && mount >= 0 && mount < layout.Mounts.Length ? layout.Mounts[mount].Items : [];
			for (int record = 1; record < records.Length; record++) {
				short weapon = records[record].Weapon;
				if (Offered(weapon) || weapon == SelectedMountWeapon(context)) {
					Add(weapon);
				}
			}
		}

		ListLines[count] = -1;
		return ListLines;
	}

	/// <summary><c>Herc_CurrentMountWeapon</c> of the HERC in <c>Hangar_SelectedSlot</c>, −1 with none.</summary>
	/// <param name="context">The menu context.</param>
	private static short SelectedMountWeapon(Es1MenuContext context) =>
		context.Screens.Bay is { } bay && bay.SelectedHerc is { } herc ? bay.Diagrams.CurrentMountWeapon(herc) : (short)-1;

	/// <summary>
	/// <c>Inventory_FormatCounts</c> (<c>00028242</c>) on the stock <c>[000aad62]</c>
	/// (<see cref="Es1WeaponStock.FormatCounts"/>), each line's weapon <see cref="WeaponAtListPosition"/>. Retail's
	/// lines are the text table's own, so a count stays written in <c>eng\watext.bin</c>'s line until the next; here
	/// each changed line is written back to <see cref="Es1ShellData.Text"/> at the number <see cref="ListLines"/> gives
	/// it.
	/// </summary>
	/// <param name="context">The menus' shared context.</param>
	/// <param name="lines">The list's lines, whose counts are written.</param>
	public void FormatCounts(Es1MenuContext context, string?[] lines) {
		short mode = context.Mission.Mode;
		context.Mission.Roster.Stocks[0].FormatCounts(mode, lines, position => WeaponAtListPosition(mode, position));
		if (context.Data.Text is not { } text) {
			return;
		}

		for (int i = 0; i < lines.Length && i < ListLines.Length && lines[i] is { } line; i++) {
			short number = ListLines[i];
			if (number >= 0 && number < text.Length) {
				text[number] = line;
			}
		}
	}
}
