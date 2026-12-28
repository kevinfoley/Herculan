namespace HercWorks.Core.Data.File.Dat.Shell;

/// <summary>
/// FILE - ES1's <c>car\CAR_INIT.DAT</c> (a new career) and <c>car\SM_INIT.DAT</c> (a single mission) in <c>SHELL0.VOL</c>: the
/// HERCs the player starts with, five header fields and a counted list of HERCs each with the hangar slot it goes in
/// (docs/es1/formats/car-hercs-and-stock.md#the-herc-lists). Read by <see cref="Io.Transform.Shell.Es1HercListTransformer"/>.
/// </summary>
public class Es1HercList {
	/// <summary>The number of hangar slots, the word <c>ES1GO 00080890</c>.</summary>
	public short SlotCount { get; set; }

	/// <summary>
	/// The word read into <c>ES1GO 00080894</c>, <c>Hangar_SelectedSlot</c> (<see cref="Es1Hangar.SelectedSlot"/>), which
	/// <c>Hangar_Write</c> writes back (docs/es1/formats/car-hercs-and-stock.md#the-herc-lists).
	/// </summary>
	public short Word1 { get; set; }

	/// <summary>The slot whose HERC is read with <see cref="MarkedSlotWord"/>, the word <c>ES1GO 00080896</c>; −1 in both retail files.</summary>
	public short MarkedSlot { get; set; }

	/// <summary>The word passed to the picture build of <see cref="MarkedSlot"/>'s HERC when it is not 0, <c>ES1GO 00080898</c>.</summary>
	public short MarkedSlotWord { get; set; }

	/// <summary>The dword read into <c>ES1GO 0008089c</c>.</summary>
	public int Dword { get; set; }

	/// <summary>The HERCs, in file order; the count word is their number.</summary>
	public Es1HercListEntry[] Hercs { get; set; } = [];
}

/// <summary>One HERC of an <see cref="Es1HercList"/> and its hangar slot.</summary>
public class Es1HercListEntry {
	/// <summary>The hangar slot, an index into <see cref="Es1HercList.SlotCount"/> slots with no bounds test.</summary>
	public short Slot { get; set; }

	public Es1HercRecord Herc { get; set; } = new();
}

/// <summary>
/// A HERC as <c>Herc_ReadFromStream</c> (<c>ES1GO 0002352f</c>) reads it and <c>Herc_Write</c> (<c>000233ce</c>) writes it
/// (docs/es1/formats/car-hercs-and-stock.md#the-herc-record).
/// </summary>
public class Es1HercRecord {
	/// <summary>The status block's length in <c>int16</c>, 66 bytes.</summary>
	public const int StatusLength = 33;

	/// <summary>The chassis, 0–7.</summary>
	public short Chassis { get; set; }

	/// <summary>Per mount, the weapon it carries; 17 (<c>0x11</c>) is an empty mount. The count word is their number.</summary>
	public short[] Weapons { get; set; } = [];

	/// <summary>Per mount, the word read after the weapons (docs/es1/formats/car-hercs-and-stock.md#open).</summary>
	public short[] MountWords { get; set; } = [];

	/// <summary>The word at the HERC's <c>+0x2c</c>; the constructor sets 2.</summary>
	public short Word { get; set; }

	/// <summary>The 66-byte block at the HERC's <c>+0x2e</c>, <see cref="StatusLength"/> <c>int16</c>.</summary>
	public short[] Status { get; set; } = new short[StatusLength];

	/// <summary>The weapon an empty mount carries, <c>0x11</c>.</summary>
	public const short EmptyMount = 17;

	/// <summary>The words at <c>ES1GO 000803c8</c>: each chassis' mount count.</summary>
	public static readonly short[] MountCounts = [3, 3, 4, 5, 6, 7, 8, 9];

	/// <summary>
	/// <c>Herc_Ctor</c> (<c>ES1GO 00022f5e</c>)(0, <i>chassis</i>)'s record fields
	/// (docs/es1/formats/car-hercs-and-stock.md#the-herc-record): the chassis; for −1 no mounts, otherwise the chassis'
	/// <see cref="MountCounts"/> mounts, each <see cref="EmptyMount"/> with word 0; <see cref="Word"/> 2; and the status
	/// block <c>HercStatus_Ctor</c>'s, every word 100 but internal word 9, which keeps what the allocation held: 0, as the
	/// shell's heap zero-fills its blocks (docs/es1/simulation/memory.md#the-heap). The constructor's other fields, the
	/// current mount and the diagram's, are not the record's. Retail reads the mount count past the table for a chassis past
	/// 7; such a chassis, like any other outside the table, gets no mounts here, an engine guard.
	/// </summary>
	/// <param name="chassis">The chassis.</param>
	public static Es1HercRecord Create(short chassis) =>
		Create(chassis, chassis >= 0 && chassis < MountCounts.Length ? MountCounts[chassis] : (short)0);

	/// <summary>
	/// <c>Herc_Ctor</c>(0, <i>chassis</i>)'s record fields as <see cref="Create(short)"/> gives them, with
	/// <paramref name="mounts"/> mounts. The expansion's <c>Herc_Ctor</c> (<c>ES1XGO 000226b8</c>) takes the mount count
	/// of the chassis' <c>cfg\HERC_RES.DAT</c> entry, and none for a chassis the file lacks
	/// (docs/es1/formats/herc-diagrams.md#the-expansions-resource-file); its caller looks the count up.
	/// </summary>
	/// <param name="chassis">The chassis.</param>
	/// <param name="mounts">The mount count.</param>
	public static Es1HercRecord Create(short chassis, short mounts) {
		mounts = Math.Max((short)0, mounts);
		var herc = new Es1HercRecord {
			Chassis = chassis,
			Weapons = Enumerable.Repeat(EmptyMount, mounts).ToArray(),
			MountWords = new short[mounts],
			Word = ConstructorWord,
			Status = Enumerable.Repeat(FullStatus, StatusLength).ToArray(),
		};

		herc.PilotCondition = 0;
		return herc;
	}

	/// <summary>The value <see cref="Create"/> gives <see cref="Word"/>.</summary>
	private const short ConstructorWord = 2;

	/// <summary>The status word every write sets in a single mission, and the value of every word <c>HercStatus_Ctor</c> sets.</summary>
	public const short FullStatus = 100;

	/// <summary><see cref="Status"/>' index of internal word 9 (<c>+0x5a</c> in the HERC), which carries the pilot's condition.</summary>
	public const int PilotConditionWord = 13 + 9;

	/// <summary><see cref="Status"/>' index of the first per-mount word (<c>+0x5c</c> in the HERC).</summary>
	public const int MountStatusWords = 13 + 10;

	/// <summary>The per-mount words the block has room for.</summary>
	private const int MountStatusCount = 10;

	/// <summary>Internal word 9, the pilot's condition: <c>Herc_GetStatus</c> (<c>00024b86</c>)(<i>h</i>, 9, <c>0x784</c>) and <c>Herc_SetStatus</c> (<c>00024c14</c>).</summary>
	public short PilotCondition {
		get => Status[PilotConditionWord];
		set => Status[PilotConditionWord] = value;
	}

	/// <summary>
	/// <c>Herc_SetAllStatus</c> (<c>00024c3c</c>)(<i>h</i>, <i>value</i>): the external words, internal words 0
	/// to 8 and the per-mount words of the mounts below the mount count set to the value, or to 100 for an empty mount;
	/// internal word 9 left as it is.
	/// </summary>
	/// <param name="value">The value the words are set to.</param>
	public void SetAllStatus(short value) {
		for (int word = 0; word < MountStatusWords; word++) {
			if (word != PilotConditionWord) {
				Status[word] = value;
			}
		}

		for (int mount = 0; mount < Weapons.Length && mount < MountStatusCount; mount++) {
			Status[MountStatusWords + mount] = Weapons[mount] == EmptyMount ? FullStatus : value;
		}
	}

	/// <summary>
	/// <c>Herc_IsUnarmed</c> (<c>00022ebf</c>): every mount below the mount count carries <see cref="EmptyMount"/>, so also
	/// a HERC with no mounts.
	/// </summary>
	public bool IsUnarmed() => Weapons.All(weapon => weapon == EmptyMount);

	/// <summary>The external words, 13, and the internal words the shell's sums read, 0 to 8.</summary>
	public const int ExternalCount = 13, InternalCount = 9;

	/// <summary>
	/// The −1-ended lists at <c>ES1GO 0007ef54</c>, 8 bytes each: the external words each of the six external areas
	/// averages (docs/es1/formats/car-hercs-and-stock.md#the-herc-record).
	/// </summary>
	public static readonly short[][] ExternalAreas = [[0, 1], [2, 4], [3, 5], [6], [7, 9, 11], [8, 10, 12]];

	/// <summary>
	/// <c>Herc_GetStatus</c> (<c>00024b86</c>)(<i>h</i>, <i>area</i>, <c>0x785</c>), <c>HercStatus_ExternalAverage</c>
	/// (<c>0001a3ba</c>): the external words <see cref="ExternalAreas"/> names for the area summed in an <c>int16</c> and
	/// divided by their count, truncated. Retail reads past the lists for an area outside the six; such an area is 0 here, an
	/// engine guard.
	/// </summary>
	/// <param name="area">The area.</param>
	public short ExternalAverage(int area) {
		if (area < 0 || area >= ExternalAreas.Length) {
			return 0;
		}

		short sum = 0;
		foreach (short word in ExternalAreas[area]) {
			sum += Status[word];
		}

		return (short)(sum / ExternalAreas[area].Length);
	}

	/// <summary>
	/// <c>Herc_GetStatus</c> (<c>00024b86</c>)(<i>h</i>, <i>mount</i>, <c>0x786</c>): the mount's per-mount word.
	/// Retail reads the HERC's fields past the block for a mount past its ten words; such a mount reads 0 here, an engine
	/// guard.
	/// </summary>
	/// <param name="mount">The mount's index.</param>
	public short MountStatus(int mount) => mount >= 0 && mount < MountStatusCount ? Status[MountStatusWords + mount] : (short)0;

	/// <summary>
	/// <c>Herc_OverallCondition</c> (<c>00024b6a</c>), <c>HercStatus_OverallCondition</c> (<c>0001a323</c>)(the block, the
	/// mount count) (docs/es1/shell/between-missions.md#repairs): the 13 external words, internal words 0 to 8 and the
	/// per-mount words of the mounts below the mount count summed in an <c>int16</c>, and divided by the mount count + 22,
	/// truncated. Mounts past the ten words read 0 (<see cref="MountStatus"/>).
	/// </summary>
	public short OverallCondition() {
		short sum = 0;
		for (int word = 0; word < FirstInternalWord + InternalCount; word++) {
			sum += Status[word];
		}

		for (int mount = 0; mount < Weapons.Length; mount++) {
			sum += MountStatus(mount);
		}

		return (short)(sum / (Weapons.Length + ExternalCount + InternalCount));
	}

	/// <summary><see cref="Status"/>' index of internal word 0, the first after the 13 external words.</summary>
	public const int FirstInternalWord = 13;

	/// <summary>The condition below which <see cref="IsDisabled"/> counts an internal word as disabled, 50 (<c>0x32</c>).</summary>
	private const short DisabledBelow = 50;

	/// <summary>
	/// <c>Herc_IsDisabled</c> (<c>00022f05</c>) (docs/es1/shell/between-missions.md#next-mission): internal word 0, 1 or 5
	/// (<c>Herc_GetStatus</c> (<c>00024b86</c>)(<i>h</i>, <i>i</i>, <c>0x784</c>)) below 50.
	/// </summary>
	public bool IsDisabled() =>
		Status[FirstInternalWord] < DisabledBelow || Status[FirstInternalWord + 1] < DisabledBelow || Status[FirstInternalWord + 5] < DisabledBelow;

	/// <summary>
	/// What <c>Herc_Write</c> (<c>000233ce</c>) does to the HERC before it writes the mount words: the word of each mount
	/// whose weapon is 9, 10 or 11 and whose word is 5 set to 0.
	/// </summary>
	public void PrepareWrite() {
		for (int mount = 0; mount < Weapons.Length; mount++) {
			if (Weapons[mount] is >= 9 and <= 11 && MountWords[mount] == 5) {
				MountWords[mount] = 0;
			}
		}
	}

	/// <summary>
	/// What <c>Herc_BuildDiagram</c> (<c>00023883</c>) does to the HERC's record as it builds the diagram, per mount below
	/// the mount count: a mount whose status word is 0 (<c>Herc_GetMountStatus</c>, <c>00024b23</c>) made empty, its
	/// status word set back to 100 (<c>Herc_SetStatus</c>(<i>h</i>, 100, mount, <c>0x786</c>)); and the word of a mount
	/// whose weapon is 9, 10 or 11 and whose word is 5 set to 0. The diagram itself is the shell's
	/// (docs/es1/formats/herc-diagrams.md#the-mount-pictures).
	/// </summary>
	public void BuildDiagramMounts() {
		for (int mount = 0; mount < Weapons.Length; mount++) {
			if (mount < MountStatusCount && Status[MountStatusWords + mount] == 0) {
				Weapons[mount] = EmptyMount;
				Status[MountStatusWords + mount] = FullStatus;
			}

			if (Weapons[mount] is >= 9 and <= 11 && MountWords[mount] == 5) {
				MountWords[mount] = 0;
			}
		}
	}

	/// <summary>A copy of the record, its arrays copied.</summary>
	public Es1HercRecord Clone() => new() {
		Chassis = Chassis,
		Weapons = (short[])Weapons.Clone(),
		MountWords = (short[])MountWords.Clone(),
		Word = Word,
		Status = (short[])Status.Clone(),
	};
}

/// <summary>
/// FILE - ES1's <c>car\C_ARMORY.DAT</c> (a new career) and <c>car\S_ARMORY.DAT</c> (a single mission) in <c>SHELL0.VOL</c>: the
/// weapon stock, a counted list of records each pushing words onto one slot's stack
/// (docs/es1/formats/car-hercs-and-stock.md#the-weapon-stock). Read by <see cref="Io.Transform.Shell.Es1InventoryTransformer"/>.
/// </summary>
public class Es1Inventory {
	public Es1InventoryRecord[] Records { get; set; } = [];
}

/// <summary>One record of an <see cref="Es1Inventory"/>.</summary>
public class Es1InventoryRecord {
	/// <summary>The slot, with no bounds test.</summary>
	public short Slot { get; set; }

	/// <summary>The words pushed onto the slot's stack, in file order, so the last is its head; 100 in every retail record.</summary>
	public short[] Values { get; set; } = [];
}

/// <summary>
/// A weapon stock as the shell holds it, one of the 41 the dwords from <c>ES1GO 000aad62</c> point to, which
/// <c>Inventory_AllocAll</c> (<c>00027c4c</c>) makes at the start-up with 17 slots each (<c>Inventory_Ctor</c>,
/// <c>00027d0d</c>(stock, <c>0x11</c>)): per slot a stack of words (docs/es1/formats/car-hercs-and-stock.md#the-weapon-stock).
/// The expansion's stock (<c>ES1XGO 00026a4c</c>) is 8 bytes: the slots in use <c>+0</c>
/// (<see cref="SlotsInUse"/>), the stacks <c>+2</c>, 22 for every Battleset (<c>Inventory_Ctor</c>,
/// <c>00026b34</c>(stock, <c>0x16</c>)), and the stack array <c>+4</c>. Its file form is <see cref="Es1Inventory"/>,
/// read with <see cref="Read"/> and written with <see cref="ToFile"/>. The class is this engine's form of the linked
/// stacks; every member is retail's.
/// </summary>
public class Es1WeaponStock {
	/// <summary>
	/// The slots the base game's <c>Inventory_AllocAll</c> gives each stock, and the expansion's in the original
	/// campaign.
	/// </summary>
	public const int SlotCount = 17;

	/// <summary>
	/// The stacks the expansion's <c>Inventory_AllocAll</c> gives each stock, and its slots in use outside the original
	/// campaign.
	/// </summary>
	public const int ExpansionSlotCount = 22;

	/// <summary>
	/// The slots the expansion's <c>Inventory_Add</c> (<c>ES1XGO 00027138</c>) pushes nothing onto: 14 to 16, the weapons
	/// SPECIAL EMP, SPECIAL PBW and SPECIAL ELF.
	/// </summary>
	private const short FirstRefusedSlot = 14, LastRefusedSlot = 16;

	/// <summary>A base game's stock, 17 empty slots.</summary>
	public Es1WeaponStock() : this(false, 0) {
	}

	/// <summary>
	/// A stock as <c>Inventory_AllocAll</c> makes it: the base game's 17 empty slots; the expansion's 22 empty stacks with
	/// <see cref="SlotsInUse"/> the Battleset's (<see cref="SetBattleSet"/>).
	/// </summary>
	/// <param name="expansion">Whether the stock is the expansion's.</param>
	/// <param name="battleSet"><c>BattleSet_Selected</c> (<c>ES1XGO 0009e5b8</c>); the base game's stock ignores it.</param>
	public Es1WeaponStock(bool expansion, short battleSet) {
		IsExpansion = expansion;
		Slots = Enumerable.Range(0, expansion ? ExpansionSlotCount : SlotCount).Select(_ => new List<short>()).ToArray();
		SlotsInUse = SlotCount;
		SetBattleSet(battleSet);
	}

	/// <summary>Whether the stock is the expansion's.</summary>
	public bool IsExpansion { get; }

	/// <summary>Per stack, its words from the head: the base game's 17, the expansion's 22.</summary>
	public List<short>[] Slots { get; }

	/// <summary>
	/// The slots in use, which <see cref="ToFile"/> writes and below which <see cref="CountIn"/> counts: the base game's
	/// <c>+0</c>, 17; the expansion's <c>+0</c>, which <see cref="SetBattleSet"/> sets.
	/// </summary>
	public short SlotsInUse { get; private set; }

	/// <summary>
	/// The expansion's <c>Inventory_SetBattleSetCount</c> (<c>ES1XGO 00026b0c</c>), which <c>Inventory_Ctor</c> calls and
	/// <c>Inventory_ResizeAll</c> (<c>00026a78</c>) calls on each stock after every change of the Battleset:
	/// <see cref="SlotsInUse"/> 17 for the original campaign and 22 for any other, the stacks left as they are. Nothing
	/// for a base game's stock, which has no such function.
	/// </summary>
	/// <param name="battleSet"><c>BattleSet_Selected</c> (<c>ES1XGO 0009e5b8</c>).</param>
	public void SetBattleSet(short battleSet) {
		if (IsExpansion) {
			SlotsInUse = battleSet == 0 ? (short)SlotCount : (short)ExpansionSlotCount;
		}
	}

	/// <summary>
	/// <c>Inventory_Read</c> (<c>00027e3c</c>) of a file: every stack emptied with <c>WordStack_Clear</c>
	/// (<see cref="ClearStack"/>), then each record's words pushed onto its slot's stack in file order, so the last is the
	/// head. The expansion's (<c>ES1XGO 00026c70</c>) empties all 22 stacks and pushes through <see cref="Add"/>, so a
	/// record of a slot from 14 to 16 pushes nothing. Retail pushes with no bounds test on the slot; a record outside the
	/// stacks is dropped here, an engine guard. <c>Inventory_TraceSlots</c>, before and after, calls a function that does
	/// nothing.
	/// </summary>
	/// <param name="file">The inventory file.</param>
	public void Read(Es1Inventory file) {
		foreach (var stack in Slots) {
			ClearStack(stack);
		}

		foreach (var record in file.Records) {
			foreach (short value in record.Values) {
				Add(record.Slot, value);
			}
		}
	}

	/// <summary>
	/// <c>Inventory_Write</c> (<c>00027f88</c>, the expansion's <c>ES1XGO 00026d80</c>)'s file: <see cref="SlotsInUse"/>
	/// records, each slot below it in order with its words from the head (<c>WordStack_Write</c>, <c>00040ca2</c>), so a
	/// write read back reverses each slot's words.
	/// </summary>
	public Es1Inventory ToFile() => new() {
		Records = Slots.Take(SlotsInUse).Select((stack, slot) => new Es1InventoryRecord { Slot = (short)slot, Values = stack.ToArray() }).ToArray(),
	};

	/// <summary>
	/// <c>Inventory_Add</c> (<c>00028311</c>)(stock, &amp;<i>value</i>, <i>slot</i>): the word pushed
	/// onto the slot's stack, its new head (<c>WordStack_Push</c>, <c>00040ba6</c>). The expansion's
	/// (<c>ES1XGO 00027138</c>) pushes nothing onto the slots 14 to 16. Retail pushes with no bounds test on the slot; a
	/// slot outside the stacks is dropped here, an engine guard.
	/// </summary>
	/// <param name="slot">The slot.</param>
	/// <param name="value">The word pushed.</param>
	public void Add(short slot, short value) {
		if (IsExpansion && slot is >= FirstRefusedSlot and <= LastRefusedSlot) {
			return;
		}

		if (slot >= 0 && slot < Slots.Length) {
			Slots[slot].Insert(0, value);
		}
	}

	/// <summary>
	/// <c>Inventory_SlotCount</c> (<c>000282eb</c>)(stock, <i>slot</i>): the count word of the slot's stack. The
	/// expansion's (<c>ES1XGO 00027100</c>) answers 0 for a slot not below <see cref="SlotsInUse"/>. Retail reads with no
	/// bounds test below; a slot below 0, or past the base game's 17, counts 0 here, an engine guard.
	/// </summary>
	/// <param name="slot">The slot.</param>
	public short CountIn(short slot) => slot >= 0 && slot < SlotsInUse ? StackCount(slot) : (short)0;

	/// <summary>The count of a stack, read with no test of <see cref="SlotsInUse"/>; 0 for one outside the stacks, an engine guard.</summary>
	private short StackCount(short slot) => slot >= 0 && slot < Slots.Length ? (short)Slots[slot].Count : (short)0;

	/// <summary>
	/// <c>Inventory_Take</c> (<c>0002833f</c>, the expansion's <c>ES1XGO 00027170</c>)(stock, <i>slot</i>):
	/// <c>WordStack_Pop</c> (<c>00040bfd</c>) of the slot's stack, −1 for an empty stack and otherwise its head, unlinked
	/// (docs/es1/shell/arming.md#fitting-a-weapon). Retail pops with no bounds test on the slot, the expansion's with no test
	/// of <see cref="SlotsInUse"/>; a slot outside the stacks answers −1 here, an engine guard.
	/// <c>Inventory_TraceSlots</c>, after the pop, calls a function that does nothing.
	/// </summary>
	/// <param name="slot">The slot.</param>
	public short Take(short slot) {
		if (slot < 0 || slot >= Slots.Length || Slots[slot].Count == 0) {
			return -1;
		}

		short word = Slots[slot][0];
		Slots[slot].RemoveAt(0);
		return word;
	}

	/// <summary>
	/// <c>Inventory_FormatCounts</c> (<c>00028242</c>, the expansion's <c>ES1XGO 00027054</c>)(stock, <i>lines</i>)
	/// (docs/es1/shell/arming.md#the-weapon-list): nothing in <c>Shell_Mode</c> 0; otherwise, for each line before the
	/// first null one that starts with <c>[</c>, the first two characters of <c>%2d</c> (<c>0008086d</c>) of the count word
	/// of the stack the weapon-at-list-position lookup gives for the line's index (<c>Arming_WeaponAtListPosition</c>,
	/// <c>0003714e</c>), read with no test of <see cref="SlotsInUse"/>, written over the line's characters 1 and 2 in place.
	/// Retail writes past the end of a line shorter than three characters; such a line is lengthened here, an engine guard.
	/// </summary>
	/// <param name="shellMode">The shell's mode.</param>
	/// <param name="lines">The list's lines, edited in place.</param>
	/// <param name="weaponAtListPosition">Gives the slot of the weapon at a list position.</param>
	public void FormatCounts(short shellMode, string?[] lines, Func<short, short> weaponAtListPosition) {
		if (shellMode == 0) {
			return;
		}

		for (short i = 0; i < lines.Length && lines[i] is { } line; i++) {
			if (!line.StartsWith('[')) {
				continue;
			}

			string count = StackCount(weaponAtListPosition(i)).ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(2);
			lines[i] = string.Concat("[", count.AsSpan(0, 2), line.Length > 3 ? line.AsSpan(3) : ReadOnlySpan<char>.Empty);
		}
	}

	/// <summary>
	/// <c>WordStack_Clear</c> (<c>00040d19</c>): pops until a pop returns −1, which <c>WordStack_Pop</c> (<c>00040bfd</c>)
	/// returns for an empty stack, so a stored −1 also ends it and leaves the words under it.
	/// </summary>
	/// <param name="stack">The stack to clear, its top at index 0.</param>
	private static void ClearStack(List<short> stack) {
		while (stack.Count > 0) {
			short word = stack[0];
			stack.RemoveAt(0);
			if (word == -1) {
				return;
			}
		}
	}
}

/// <summary>
/// FILE - ES1's <c>car\CAR_</c><i>n</i><c>.CAR</c>, a career file in the install: the roster's header and its 41 career
/// records, each followed by its weapon stock (docs/es1/shell/career.md#the-files). Read by
/// <see cref="Io.Transform.Shell.Es1CareerFileTransformer"/>.
/// </summary>
public class Es1CareerFile {
	/// <summary>The records a roster holds: the career and its 40 backups.</summary>
	public const int RecordCount = 41;

	/// <summary>The name groups, three rows of four.</summary>
	public const int NameGroupCount = 12;

	/// <summary>The roster's byte <c>+0</c>.</summary>
	public byte Byte0 { get; set; }

	/// <summary>The roster's word <c>+5</c>, the Battleset.</summary>
	public short BattleSet { get; set; }

	/// <summary>The roster's 12 words from <c>+0xb</c>, the squadmates' name groups of <c>car\names.dat</c>.</summary>
	public short[] NameGroups { get; set; } = new short[NameGroupCount];

	/// <summary>The 41 records, record 0 the career.</summary>
	public Es1CareerFileRecord[] Records { get; set; } = [];

	/// <summary>
	/// Bytes after the 41 records, which <c>Career_LoadCurrent</c> (<c>ES1GO 00016c1e</c>) does not read: what a longer
	/// earlier file left, since <c>Career_New</c>'s <c>FileRWStream</c> does not truncate. Empty in a file
	/// <c>Career_Save</c> wrote, which deletes the file first.
	/// </summary>
	public byte[] Tail { get; set; } = [];
}

/// <summary>One record of an <see cref="Es1CareerFile"/>: a <c>0x1f7</c>-byte career record and the stock after it.</summary>
public class Es1CareerFileRecord {
	public Es1CareerRecord Record { get; set; } = new();

	/// <summary>The record's weapon stock, as <c>Inventory_Write</c> writes it.</summary>
	public Es1Inventory Stock { get; set; } = new();
}

/// <summary>
/// FILE - ES1's <c>car\CAR_</c><i>n</i><c>.MEC</c>, a career's hangar file in the install: a hangar list for each of the
/// roster's 41 records, list <i>n</i> record <i>n</i>'s (docs/es1/shell/career.md#the-files). Read by
/// <see cref="Io.Transform.Shell.Es1CareerHangarFileTransformer"/>.
/// </summary>
public class Es1CareerHangarFile {
	/// <summary>The 41 lists.</summary>
	public Es1HercList[] Lists { get; set; } = [];

	/// <summary>
	/// Bytes after the 41 lists, which no reader reaches: what a longer earlier file left, since <c>Career_New</c>'s
	/// <c>FileRWStream</c> does not truncate.
	/// </summary>
	public byte[] Tail { get; set; } = [];
}

/// <summary>
/// FILE - ES1's <c>car\NAMES.LOG</c> in <c>SHELL0.VOL</c>: the careers log, a count, the current entry and that many
/// 100-byte entries each naming a career and its two files (docs/es1/formats/career-log-and-player-mec.md#the-careers-log).
/// Read by <see cref="Io.Transform.Shell.Es1CareerLogTransformer"/>.
/// </summary>
public class Es1CareerLog {
	/// <summary>
	/// The entry the log selects, written only when there are entries; <c>CareerLog_Load</c> (<c>ES1GO 00017e7f</c>) sets −1
	/// when there are none, and the parse does the same.
	/// </summary>
	public short Current { get; set; } = -1;

	/// <summary>The entries, in file order; the count word is their number.</summary>
	public Es1CareerLogEntry[] Entries { get; set; } = [];
}

/// <summary>
/// One 100-byte entry of an <see cref="Es1CareerLog"/>, written from memory whole: each name is NUL-terminated in its
/// buffer, and the buffer's bytes after the NUL are kept as read.
/// </summary>
public class Es1CareerLogEntry {
	/// <summary>An entry's length.</summary>
	public const int Length = 100;

	/// <summary>The career name's buffer length.</summary>
	public const int NameLength = 0x40;

	/// <summary>Each file path's buffer length.</summary>
	public const int PathLength = 17;

	/// <summary>The career's name, <c>+0x00</c>.</summary>
	public byte[] Name { get; set; } = new byte[NameLength];

	/// <summary>The word <c>+0x40</c>, which <c>CareerLog_FindOrAdd</c> (<c>ES1GO 00018099</c>) matches with the name.</summary>
	public short Word { get; set; }

	/// <summary>A NUL-terminated buffer's text up to its NUL, or the whole buffer with none.</summary>
	/// <param name="buffer">The buffer.</param>
	public static string Text(byte[] buffer) {
		int end = Array.IndexOf(buffer, (byte)0);
		return System.Text.Encoding.Latin1.GetString(buffer, 0, end < 0 ? buffer.Length : end);
	}

	/// <summary>The career file's path, <c>CAR\CAR_</c><i>n</i><c>.CAR</c>, <c>+0x42</c>.</summary>
	public byte[] CareerFile { get; set; } = new byte[PathLength];

	/// <summary>The hangar file's path, <c>CAR\CAR_</c><i>n</i><c>.MEC</c>, <c>+0x53</c>.</summary>
	public byte[] HangarFile { get; set; } = new byte[PathLength];
}

/// <summary>
/// FILE - ES1's <c>car\NAMES.DAT</c> in <c>SHELL0.VOL</c>: a count byte of groups, each a count byte of pilot names
/// (docs/es1/formats/bst-battlesets.md#battlesets). Read by <see cref="Io.Transform.Shell.Es1PilotNamesTransformer"/>.
/// </summary>
public class Es1PilotNames {
	/// <summary>The longest name, its NUL included: <c>PilotNames_Load</c> (<c>ES1GO 00015070</c>) reads each into 16 bytes.</summary>
	public const int NameBufferLength = 16;

	/// <summary>The groups, each its names in file order.</summary>
	public string[][] Groups { get; set; } = [];
}
