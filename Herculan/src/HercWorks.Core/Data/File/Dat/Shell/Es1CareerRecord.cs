namespace HercWorks.Core.Data.File.Dat.Shell;

/// <summary>
/// FILE - ES1's career record, <c>0x1f7</c> bytes: a career's position, its four pilot entries, its equipment state and its
/// flags (docs/es1/formats/bst-battlesets.md#the-career-record). A single mission's, <c>SingleMission_Record</c>
/// (<c>ES1GO 0009b014</c>), is written whole to <c>car\sm_play.gam</c> by <c>SingleMission_SaveRecord</c> (<c>00014f54</c>)
/// and read back by <c>SingleMission_RestoreRecord</c> (<c>00014fd6</c>). Read and written by
/// <see cref="Io.Transform.Shell.Es1CareerRecordTransformer"/>. Every byte is kept, the fields the doc does not explain as
/// raw words, so a read and a write give back the file.
///
/// <para>The expansion's record is <c>0x219</c> bytes, its equipment state the expansion's (<see cref="Es1EquipmentState"/>)
/// and the fields after it moved by <c>0x22</c>; its file form is written field by field, the state's entries as many as
/// the state's counts (docs/es1/formats/bst-battlesets.md#the-expansions-equipment).</para>
///
/// <para>The methods are the shell's functions on a record, each citing its retail symbol; the hangar they select slots in
/// is <see cref="Es1Hangar"/>.</para>
/// </summary>
public class Es1CareerRecord {
	/// <summary>A record's length.</summary>
	public const int Length = 0x1f7;

	/// <summary>The expansion's record's length in memory.</summary>
	public const int ExpansionLength = 0x219;

	/// <summary>
	/// The length of a record's file form: the base game's <see cref="Length"/>; the expansion's with the state's entries as
	/// many as the counts, <see cref="Length"/> for 8 and 17 and <c>0x215</c> for 9 and 22.
	/// </summary>
	/// <param name="expansionCounts">The expansion's counts, or null for the base game's record.</param>
	public static int FileLength(Es1EquipmentCounts? expansionCounts) => expansionCounts is { } counts
		? Length - Es1EquipmentState.Length + 4 + 5 * (counts.Chassis + counts.Weapons)
		: Length;

	/// <summary>The base game's record, with the base game's equipment state.</summary>
	public Es1CareerRecord() : this(expansion: false) {
	}

	/// <summary>The base game's record or the expansion's, all zero as the image's static records are but for the state's counts.</summary>
	/// <param name="expansion">Whether the record is the expansion's.</param>
	public Es1CareerRecord(bool expansion) {
		Equipment = new Es1EquipmentState(expansion);
	}

	/// <summary>The pilot entries a record holds.</summary>
	public const int PilotCount = 4;

	/// <summary>The flags a record holds, each an <c>int16</c>, from <c>+0x12d</c>.</summary>
	public const int FlagCount = 100;

	/// <summary><c>+0x00</c>, nonzero for a record in use.</summary>
	public byte InUse { get; set; }

	/// <summary><c>+0x01</c>, which <see cref="InitSingleMission"/> zeroes.</summary>
	public byte Byte1 { get; set; }

	/// <summary><c>+0x02</c>, which <see cref="InitSingleMission"/> zeroes.</summary>
	public short Word2 { get; set; }

	/// <summary><c>+0x04</c>: <c>0x6a4</c> after the init, <c>0x6ae</c> after each career mission.</summary>
	public short Word4 { get; set; }

	/// <summary><c>+0x06</c>, the campaign.</summary>
	public short Campaign { get; set; }

	/// <summary><c>+0x08</c>, the position in the campaign.</summary>
	public short Position { get; set; }

	/// <summary><c>+0x0a</c>, the missions played.</summary>
	public short MissionsPlayed { get; set; }

	/// <summary><c>+0x0c</c>, header word 3 of the career mission last started; the init leaves it.</summary>
	public short LastMissionKind { get; set; }

	/// <summary><c>+0x0e</c>, the player's pilot entry.</summary>
	public short PlayerEntry { get; set; }

	/// <summary><c>+0x10</c>, the pilot count, 4 after the init.</summary>
	public short PilotCountWord { get; set; }

	/// <summary><c>+0x12</c>, the current pilot entry, whose slot is the hangar's selected slot.</summary>
	public short CurrentPilot { get; set; }

	/// <summary><c>+0x14</c>, the four pilot entries.</summary>
	public Es1PilotEntry[] Pilots { get; set; } = NewPilots();

	/// <summary><c>+0xa8</c>, the equipment state.</summary>
	public Es1EquipmentState Equipment { get; set; }

	/// <summary>
	/// <c>+0x129</c>, the expansion's <c>+0x14b</c>, a dword set to <c>0007fcf0</c> when a career starts; the init leaves it.
	/// </summary>
	public int Dword129 { get; set; }

	/// <summary>
	/// <c>+0x12d</c>, the expansion's <c>+0x14f</c>, 100 <c>int16</c> a career starts its flags from; the init zeroes them.
	/// </summary>
	public short[] Flags { get; set; } = new short[FlagCount];

	/// <summary>
	/// <c>+0x1f5</c>, the expansion's <c>+0x217</c>, the saved <c>Career_AutoRepairMode</c> (<c>0007fcf8</c>): which HERCs the
	/// shell repairs on its own after a mission, 0 none, 1 the squadmates', 2 all
	/// (docs/es1/shell/between-missions.md#repairs); the init leaves it.
	/// </summary>
	public short AutoRepairMode { get; set; }

	private static Es1PilotEntry[] NewPilots() => Enumerable.Range(0, PilotCount).Select(_ => new Es1PilotEntry()).ToArray();

	/// <summary>The record's <c>memmove</c>: a copy of every field, its pilot entries' and its state's.</summary>
	public Es1CareerRecord Clone() {
		var copy = (Es1CareerRecord)MemberwiseClone();
		copy.Pilots = Pilots.Select(pilot => pilot.Clone()).ToArray();
		copy.Equipment = Equipment.Clone();
		copy.Flags = (short[])Flags.Clone();
		return copy;
	}

	/// <summary>
	/// <c>CareerRecord_Init</c> (<c>000158ff</c>) in <c>Shell_Mode</c> 0, on the record as it stands: <see cref="InUse"/>,
	/// <see cref="Byte1"/>, <see cref="Word2"/>, <see cref="Campaign"/>, <see cref="Position"/>, <see
	/// cref="MissionsPlayed"/>, <see cref="PlayerEntry"/> and <see cref="CurrentPilot"/> zeroed, <see cref="Word4"/>
	/// <c>0x6a4</c>, the flags zeroed (<c>CareerRecord_ClearWords</c>, <c>000161ae</c>), the equipment state loaded from the
	/// tech file, <c>bst\tech_sng.dat</c> (<see cref="Es1EquipmentState.LoadTech"/>) and its last kind and index set to −1,
	/// the pilot count 4 and every pilot entry set up with <see cref="Es1PilotEntry.Init"/>. The init also zeroes the shell's
	/// word <c>000aad58</c>, the outcome, which the shell holds, not the record. Mode 1's is <see cref="InitCareer"/>. The
	/// expansion's (<c>ES1XGO 00015c68</c>) is the same on its record.
	/// </summary>
	/// <param name="tech">The tech file.</param>
	/// <param name="battleSet">The expansion's <c>BattleSet_Selected</c> (<c>ES1XGO 0009e5b8</c>), which its <c>Tech_Unlock</c> tests.</param>
	public void InitSingleMission(Es1TechFile tech, short battleSet = 0) {
		InitFields(tech, battleSet);
		foreach (var pilot in Pilots) {
			pilot.Init();
		}
	}

	/// <summary>
	/// <c>CareerRecord_Init</c> (<c>000158ff</c>) in <c>Shell_Mode</c> 1, as <c>Career_New</c> runs it on each roster record
	/// (docs/es1/shell/career.md#career_new): as <see cref="InitSingleMission"/>, the equipment state loaded from
	/// the tech file, <c>bst\tech_0.dat</c>, and every pilot entry but the one <see cref="PlayerEntry"/> names (0,
	/// as the init leaves it) set up with <see cref="Es1PilotEntry.InitRandom"/>'s draws on the random function,
	/// <c>Math_RandomBelow</c> on <c>Shell_RandomState</c>, in entry order. The expansion's (<c>ES1XGO 00015c68</c>) loads
	/// <c>bst\tech_0.dat</c> in the original campaign, <c>bst\tech_1.dat</c> in Battleset 2 and no file in any other,
	/// which leaves the state's entries and counts as they stand
	/// (docs/es1/formats/bst-battlesets.md#the-expansions-equipment). The expansion's takes two more byte arguments,
	/// which <c>Career_New</c> passes as 0 and <c>Career_Transfer</c> (<c>ES1XGO 00016c38</c>) as 1 and its keep: the
	/// first passed on to <see cref="Es1PilotEntry.Init"/>, the second leaving every pilot entry untouched when set.
	/// </summary>
	/// <param name="tech">The tech file, or null for none.</param>
	/// <param name="randomBelow">Draws a number below its argument.</param>
	/// <param name="battleSet">The expansion's <c>BattleSet_Selected</c> (<c>ES1XGO 0009e5b8</c>), which its <c>Tech_Unlock</c> tests.</param>
	/// <param name="keepKills">The expansion's second argument: whether the player's entry keeps its kills.</param>
	/// <param name="skipPilots">The expansion's third argument: whether the pilot entries are left as they stand.</param>
	public void InitCareer(Es1TechFile? tech, Func<short, int> randomBelow, short battleSet = 0, bool keepKills = false, bool skipPilots = false) {
		InitFields(tech, battleSet);
		if (skipPilots) {
			return;
		}

		for (int i = 0; i < PilotCountWord; i++) {
			if (i == PlayerEntry) {
				Pilots[i].Init(keepKills);
			} else {
				Pilots[i].InitRandom(randomBelow);
			}
		}
	}

	/// <summary>
	/// The tech file <c>CareerRecord_Init</c> loads in a career: <c>bst\tech_0.dat</c>; the expansion's
	/// (<c>ES1XGO 00015cac</c>) <c>bst\tech_0.dat</c> in the original campaign, <c>bst\tech_1.dat</c> in Battleset 2
	/// and none in any other.
	/// </summary>
	/// <param name="expansion">Whether the shell is the expansion's.</param>
	/// <param name="battleSet">The expansion's <c>BattleSet_Selected</c> (<c>ES1XGO 0009e5b8</c>).</param>
	/// <returns>The file's name in <c>bst\</c>, or null.</returns>
	public static string? CareerTechFile(bool expansion, short battleSet) => !expansion ? "TECH_0.DAT" : battleSet switch {
		0 => "TECH_0.DAT",
		1 => "TECH_1.DAT",
		_ => null,
	};

	/// <summary><c>CareerRecord_Init</c>'s fields before its pilot entries, which its two modes share.</summary>
	/// <param name="tech">The tech file the equipment state is loaded from, or null for none.</param>
	/// <param name="battleSet">The expansion's <c>BattleSet_Selected</c> (<c>ES1XGO 0009e5b8</c>), which its <c>Tech_Unlock</c> tests.</param>
	private void InitFields(Es1TechFile? tech, short battleSet) {
		InUse = 0;
		Byte1 = 0;
		Word2 = 0;
		Word4 = 0x6a4;
		Campaign = 0;
		Position = 0;
		MissionsPlayed = 0;
		PlayerEntry = 0;
		CurrentPilot = 0;
		ClearWords();
		if (tech != null) {
			Equipment.LoadTech(tech, battleSet);
		}

		Equipment.LastKind = -1;
		Equipment.LastIndex = -1;
		PilotCountWord = PilotCount;
	}

	/// <summary><c>CareerRecord_ClearWords</c> (<c>000161ae</c>): the 100 words <see cref="Flags"/> zeroed.</summary>
	public void ClearWords() => Array.Clear(Flags);

	/// <summary>Whether an entry is on strength with a hangar slot, the test the pilot functions share.</summary>
	/// <param name="index">The entry's index.</param>
	public bool OnStrengthWithSlot(int index) => Pilots[index].OnStrength != 0 && Pilots[index].Slot != -1;

	/// <summary><c>CareerRecord_CountPilots</c> (<c>00015bfb</c>): the entries on strength with a slot.</summary>
	public short CountPilots() => (short)Enumerable.Range(0, PilotCount).Count(OnStrengthWithSlot);

	/// <summary>
	/// <c>CareerRecord_FindPilotBySlot</c> (<c>00015c39</c>)(record, <i>slot</i>): −1 for a slot of −1, otherwise
	/// the first entry, 0 to 3, whose slot is that slot, or −1.
	/// </summary>
	/// <param name="slot">The slot.</param>
	public short FindPilotBySlot(short slot) {
		if (slot == -1) {
			return -1;
		}

		for (short i = 0; i < PilotCount; i++) {
			if (Pilots[i].Slot == slot) {
				return i;
			}
		}

		return -1;
	}

	/// <summary>
	/// <c>CareerRecord_SelectPilot</c> (<c>00015ad4</c>)(record, <i>entry</i>): <see cref="CurrentPilot"/> set to
	/// it and, when it is not −1, the hangar's selected slot to its slot. Retail reads the entry with no bounds
	/// test; an entry past the four leaves the slot here, an engine guard.
	/// </summary>
	/// <param name="entry">The entry.</param>
	/// <param name="hangar">The hangar.</param>
	public void SelectPilot(short entry, Es1Hangar hangar) {
		CurrentPilot = entry;
		if (entry >= 0 && entry < PilotCount) {
			hangar.SelectedSlot = Pilots[entry].Slot;
		}
	}

	/// <summary>
	/// <c>CareerRecord_NextPilot</c> (<c>00015b0a</c>): <see cref="CurrentPilot"/> stepped by 1, modulo 4, until it names an
	/// entry on strength with a slot, which can be the one it started from, and the hangar's selected slot
	/// set to that entry's when it changed. Retail loops for ever when no entry qualifies; here the current pilot then stays,
	/// an engine guard.
	/// </summary>
	/// <param name="hangar">The hangar.</param>
	public void NextPilot(Es1Hangar hangar) {
		short start = CurrentPilot;
		for (int step = 1; step <= PilotCount; step++) {
			int index = ((start + step) % PilotCount + PilotCount) % PilotCount;
			if (OnStrengthWithSlot(index)) {
				CurrentPilot = (short)index;
				if (CurrentPilot != start) {
					hangar.SelectedSlot = Pilots[index].Slot;
				}

				return;
			}
		}
	}

	/// <summary>
	/// <c>CareerRecord_PrevPilot</c> (<c>00015b85</c>) (docs/es1/shell/repair-and-build.md#the-hangars-selection):
	/// <see cref="CurrentPilot"/> stepped back by 1, from 0 to 3, until it names an entry on strength with a slot, which can
	/// be the one it started from, and the hangar's selected slot set to that entry's when it changed. Retail
	/// loops for ever when no entry qualifies, and reads past the entries from a current pilot past 4; here the current
	/// pilot then stays, and the step is taken modulo 4, engine guards.
	/// </summary>
	/// <param name="hangar">The hangar.</param>
	public void PrevPilot(Es1Hangar hangar) {
		short start = CurrentPilot;
		for (int step = 1; step <= PilotCount; step++) {
			int index = ((start - step) % PilotCount + PilotCount) % PilotCount;
			if (OnStrengthWithSlot(index)) {
				CurrentPilot = (short)index;
				if (CurrentPilot != start) {
					hangar.SelectedSlot = Pilots[index].Slot;
				}

				return;
			}
		}
	}

	/// <summary>
	/// <c>CareerRecord_PlayerHasNoHerc</c> (<c>000161dc</c>): the player's entry <see cref="PlayerEntry"/> has no slot. Retail
	/// reads the entry with no bounds test; an entry past the four answers true here, an engine guard.
	/// </summary>
	public bool PlayerHasNoHerc() => PlayerEntry is < 0 or >= PilotCount || Pilots[PlayerEntry].Slot == -1;

	/// <summary>
	/// <c>CareerRecord_AnyPilotUnarmed</c> (<c>0001620d</c>): as many times as <see cref="CountPilots"/> counts, the current
	/// pilot's slot tested with <see cref="Es1Hangar.SlotIsUnarmed"/> and the current pilot stepped with
	/// <see cref="NextPilot"/>, which moves the current pilot and the hangar's selected slot as retail's does; true when any
	/// test was. An entry past the four tests a slot of −1 here, an engine guard where retail reads past the entries.
	/// </summary>
	/// <param name="hangar">The hangar whose slots are tested, and whose selected slot is stepped.</param>
	public bool AnyPilotUnarmed(Es1Hangar hangar) {
		bool any = false;
		int count = CountPilots();
		for (int i = 0; i < count; i++) {
			short slot = CurrentPilot is >= 0 and < PilotCount ? Pilots[CurrentPilot].Slot : (short)-1;
			any |= hangar.SlotIsUnarmed(slot);
			NextPilot(hangar);
		}

		return any;
	}

	/// <summary>
	/// <c>CareerRecord_PlayerHercDisabled</c> (<c>0001626d</c>) (docs/es1/shell/between-missions.md#next-mission):
	/// <see cref="Es1Hangar.SlotIsDisabled"/> of the slot of the player's entry <see cref="PlayerEntry"/>. Retail reads the
	/// entry with no bounds test; an entry past the four tests a slot of −1 here, an engine guard.
	/// </summary>
	/// <param name="hangar">The hangar whose slot is tested.</param>
	public bool PlayerHercDisabled(Es1Hangar hangar) =>
		hangar.SlotIsDisabled(PlayerEntry is >= 0 and < PilotCount ? Pilots[PlayerEntry].Slot : (short)-1);

	/// <summary>
	/// <c>CareerRecord_AnyHercDisabled</c> (<c>00016294</c>) (docs/es1/shell/between-missions.md#next-mission): as
	/// <see cref="AnyPilotUnarmed"/>, each current pilot's slot tested with <see cref="Es1Hangar.SlotIsDisabled"/>, the current
	/// pilot and the hangar's selected slot stepped as retail's are; true when any test was.
	/// </summary>
	/// <param name="hangar">The hangar whose slots are tested, and whose selected slot is stepped.</param>
	public bool AnyHercDisabled(Es1Hangar hangar) {
		bool any = false;
		int count = CountPilots();
		for (int i = 0; i < count; i++) {
			short slot = CurrentPilot is >= 0 and < PilotCount ? Pilots[CurrentPilot].Slot : (short)-1;
			any |= hangar.SlotIsDisabled(slot);
			NextPilot(hangar);
		}

		return any;
	}

	/// <summary>
	/// <c>CareerRecord_CountLostPilots</c> (<c>00015db7</c>): the entries on strength with a slot whose condition
	/// (<c>PilotEntry_Condition</c>, <c>0001618d</c>) is 0, which retail adds to the word <c>0007ebca</c>.
	/// </summary>
	public short CountLostPilots() =>
		(short)Enumerable.Range(0, PilotCount).Count(i => OnStrengthWithSlot(i) && Pilots[i].Condition == 0);

	/// <summary>
	/// <c>CareerRecord_MarkTopPilots</c> (<c>00015cbb</c>) (docs/es1/shell/career.md#a-careers-next-mission): the entries
	/// 1, 2 and 3 (the table at <c>0007ec9c</c>) bubble-sorted by their rank, greatest first, a pair swapped only when the
	/// first's rank is the smaller; then the entry in place <i>p</i> put on strength when <i>p</i> + 1 is below
	/// the squad member count, <c>Squad_MemberCount</c> (<c>0007ebc8</c>), and off strength otherwise.
	/// </summary>
	/// <param name="squadMemberCount">The number of squad members.</param>
	public void MarkTopPilots(int squadMemberCount) {
		short[] order = [1, 2, 3];
		int end = order.Length;
		bool swapped = true;
		while (swapped) {
			end--;
			swapped = false;
			for (int i = 0; i < end; i++) {
				if (Pilots[order[i]].Rank < Pilots[order[i + 1]].Rank) {
					(order[i], order[i + 1]) = (order[i + 1], order[i]);
					swapped = true;
				}
			}
		}

		for (int place = 0; place < order.Length; place++) {
			Pilots[order[place]].OnStrength = place + 1 < squadMemberCount ? (byte)1 : (byte)0;
		}
	}
}

/// <summary>
/// A <c>0x25</c>-byte pilot entry of an <see cref="Es1CareerRecord"/>
/// (docs/es1/formats/bst-battlesets.md#pilot-entries).
/// </summary>
public class Es1PilotEntry {
	/// <summary>An entry's length.</summary>
	public const int Length = 0x25;

	/// <summary>The three gains and their sums.</summary>
	public const int GainCount = 3;

	/// <summary>
	/// <c>PilotRankThresholds</c> (<c>0007ebd4</c>), ended by −1: the rank is the number of them below
	/// <see cref="GainSums"/>' first, at most 4.
	/// </summary>
	public static readonly short[] RankThresholds = [0, 1, 5, 15, 30, -1];

	/// <summary><c>+0x00</c>, the name's group in <c>car\names.dat</c>.</summary>
	public short NameGroup { get; set; }

	/// <summary><c>+0x02</c>, the name within the group, 0 to 2.</summary>
	public short Name { get; set; }

	/// <summary><c>+0x04</c>.</summary>
	public short Word4 { get; set; }

	/// <summary><c>+0x06</c>.</summary>
	public short Word6 { get; set; }

	/// <summary><c>+0x08</c>, the hangar slot of the pilot's HERC, −1 for none.</summary>
	public short Slot { get; set; }

	/// <summary><c>+0x0a</c>, nonzero on strength.</summary>
	public byte OnStrength { get; set; }

	/// <summary><c>+0x0b</c>.</summary>
	public short WordB { get; set; }

	/// <summary><c>+0x0d</c>, the rank.</summary>
	public short Rank { get; set; }

	/// <summary><c>+0x0f</c>, the pilot's condition, 100 at the init; 0 a pilot lost.</summary>
	public short Condition { get; set; }

	/// <summary>
	/// <c>+0x11</c>, <c>+0x13</c>, <c>+0x15</c>: a mission's gains, which the debriefing shows as the player's HERC,
	/// structure and flyer kills (docs/es1/shell/debriefing.md#the-results-panel).
	/// </summary>
	public short[] Gains { get; set; } = new short[GainCount];

	/// <summary><c>+0x17</c>, <c>+0x19</c>, <c>+0x1b</c>: the gains' sums; the rank is read from the first.</summary>
	public short[] GainSums { get; set; } = new short[GainCount];

	/// <summary><c>+0x1d</c>.</summary>
	public short Word1D { get; set; }

	/// <summary><c>+0x1f</c>.</summary>
	public short Word1F { get; set; }

	/// <summary><c>+0x21</c>, the pilot's pay share.</summary>
	public int PayShare { get; set; }

	/// <summary>A copy of the entry.</summary>
	public Es1PilotEntry Clone() {
		var copy = (Es1PilotEntry)MemberwiseClone();
		copy.Gains = (short[])Gains.Clone();
		copy.GainSums = (short[])GainSums.Clone();
		return copy;
	}

	/// <summary>
	/// <c>PilotEntry_Init</c> (<c>000151c8</c>): the name words −1, <c>+4</c> and <c>+6</c> 0, no slot, on strength,
	/// <c>+0xb</c>, the gains, their sums, <c>+0x1d</c>, <c>+0x1f</c> and the pay share 0, the condition 100; then
	/// <see cref="ApplyGains"/>, which sets the rank to 0. The expansion's (<c>ES1XGO 00015620</c>) takes a byte that, when
	/// set, keeps the kills (<see cref="GainSums"/>), from which <see cref="ApplyGains"/> then sets the rank.
	/// </summary>
	/// <param name="keepKills">The expansion's byte: whether the kills are kept.</param>
	public void Init(bool keepKills = false) {
		NameGroup = -1;
		Name = -1;
		Word4 = 0;
		Word6 = 0;
		Slot = -1;
		Condition = 100;
		OnStrength = 1;
		Word1D = 0;
		WordB = 0;
		Word1F = 0;
		Array.Clear(Gains);
		if (!keepKills) {
			Array.Clear(GainSums);
		}

		PayShare = 0;
		ApplyGains(null);
	}

	/// <summary>
	/// <c>PilotEntry_InitRandom</c> (<c>00015228</c>) (docs/es1/formats/bst-battlesets.md#pilot-entries): the name
	/// words −1, <c>+4</c> and <c>+6</c> 0, no slot, the condition 100, on strength, the gains and the pay share 0;
	/// then, by draws on the random function in this order, <i>d</i> below 2 into <see cref="Word1D"/> and
	/// <see cref="WordB"/>, <see cref="Word1F"/> a draw below 5 plus 5<i>d</i>, the HERC kills (a draw below 3 + 1) ×
	/// <see cref="Word1F"/>, the flyer kills (a draw below 2 + 1) × <see cref="Word1F"/> and the structure kills a draw
	/// below 2 × <see cref="Word1F"/>; then <see cref="ApplyGains"/>, which with the gains 0 sets the rank from the
	/// HERC kills.
	/// </summary>
	/// <param name="randomBelow">Draws a number below its argument.</param>
	public void InitRandom(Func<short, int> randomBelow) {
		NameGroup = -1;
		Name = -1;
		Word4 = 0;
		Word6 = 0;
		Slot = -1;
		Condition = 100;
		OnStrength = 1;
		short d = (short)randomBelow(2);
		Word1D = d;
		WordB = d;
		Word1F = (short)(randomBelow(5) + d * 5);
		Array.Clear(Gains);
		GainSums[0] = (short)((randomBelow(3) + 1) * Word1F);
		GainSums[2] = (short)((randomBelow(2) + 1) * Word1F);
		GainSums[1] = (short)(randomBelow(2) * Word1F);
		PayShare = 0;
		ApplyGains(null);
	}

	/// <summary>
	/// <c>PilotEntry_ApplyGains</c> (<c>00015317</c>): when on strength, each gain added to its sum and to
	/// the totals' word, the words <c>0009ae5c</c>, <c>0009ae5e</c> and <c>0009ae60</c> (none when the
	/// caller's gains are all 0); then the rank set from <see cref="RankThresholds"/>.
	/// </summary>
	/// <param name="totals">The totals the gains are added to, if any.</param>
	public void ApplyGains(short[]? totals) {
		if (OnStrength != 0) {
			for (int i = 0; i < GainCount; i++) {
				GainSums[i] += Gains[i];
				if (totals != null) {
					totals[i] += Gains[i];
				}
			}
		}

		short rank = 0;
		while (RankThresholds[rank] != -1 && RankThresholds[rank] < GainSums[0]) {
			rank++;
		}

		Rank = RankThresholds[rank] == -1 ? (short)(rank - 1) : rank;
	}

	/// <summary><c>PilotEntry_NameIndex</c> (<c>00015f50</c>) for an entry: 3 × the name group plus the name, −1 for entry 0.</summary>
	/// <param name="index">The entry's index.</param>
	public short NameIndex(int index) => index == 0 ? (short)-1 : (short)(3 * NameGroup + Name);
}

/// <summary>
/// The equipment state at a career record's <c>+0xa8</c>: the item last made available and an entry per chassis and per
/// weapon (docs/es1/formats/bst-battlesets.md#equipment-availability). The base game's is <c>0x81</c> bytes, 8 chassis
/// and 17 weapon entries; the expansion's is <c>0xa3</c>, room for 9 chassis entries from <c>+4</c> and 22 weapon entries
/// from <c>+0x31</c>, and the two counts of those in use at <c>+0x9f</c> and <c>+0xa1</c>
/// (docs/es1/formats/bst-battlesets.md#the-expansions-equipment).
/// </summary>
public class Es1EquipmentState {
	/// <summary>The base game's state's length.</summary>
	public const int Length = 0x81;

	/// <summary>The expansion's state's length.</summary>
	public const int ExpansionLength = 0xa3;

	/// <summary>The base game's chassis entries.</summary>
	public const int ChassisCount = 8;

	/// <summary>The base game's weapon entries.</summary>
	public const int WeaponCount = 17;

	/// <summary>The chassis entries the expansion's state has room for.</summary>
	public const int ExpansionChassisCount = 9;

	/// <summary>The weapon entries the expansion's state has room for.</summary>
	public const int ExpansionWeaponCount = 22;

	/// <summary>
	/// The APOCALYPSE's chassis, 16, which the expansion's <c>Tech_Read</c> (<c>ES1XGO 000045c0</c>) reads into chassis entry
	/// <see cref="ApocalypseEntry"/> and its <c>Tech_Unlock</c> (<c>000049c4</c>) stores at <c>+2</c> for that entry.
	/// </summary>
	public const short ApocalypseChassis = 0x10;

	/// <summary>The expansion's chassis entry of <see cref="ApocalypseChassis"/>.</summary>
	public const short ApocalypseEntry = 8;

	/// <summary>The base game's state, 8 chassis and 17 weapon entries.</summary>
	public Es1EquipmentState() : this(expansion: false) {
	}

	/// <summary>The base game's state, or the expansion's with its counts at the base game's 8 and 17.</summary>
	/// <param name="expansion">Whether the state is the expansion's.</param>
	public Es1EquipmentState(bool expansion) {
		IsExpansion = expansion;
		Chassis = NewEntries(expansion ? ExpansionChassisCount : ChassisCount);
		Weapons = NewEntries(expansion ? ExpansionWeaponCount : WeaponCount);
	}

	/// <summary>Whether the state is the expansion's, with room for 9 and 22 entries and the two counts.</summary>
	public bool IsExpansion { get; }

	/// <summary><c>+0</c>, the kind of the item last made available, −1 once the init has loaded the file.</summary>
	public short LastKind { get; set; }

	/// <summary>
	/// <c>+2</c>, its index; in the expansion <see cref="ApocalypseChassis"/> for chassis entry <see cref="ApocalypseEntry"/>.
	/// </summary>
	public short LastIndex { get; set; }

	/// <summary><c>+4</c>, the chassis entries: the base game's 8, the expansion's room for 9.</summary>
	public Es1EquipmentEntry[] Chassis { get; set; }

	/// <summary><c>+0x2c</c>, the base game's 17 weapon entries; <c>+0x31</c>, the expansion's room for 22.</summary>
	public Es1EquipmentEntry[] Weapons { get; set; }

	/// <summary>
	/// The expansion's <c>+0x9f</c>, the chassis entries in use: the tech file's chassis count at the load, and
	/// <see cref="Es1EquipmentCounts.Chassis"/> after a read from a record's file form. The base game's state has no such word;
	/// its entries in use are its 8.
	/// </summary>
	public short ChassisInUse { get; set; } = ChassisCount;

	/// <summary>
	/// The expansion's <c>+0xa1</c>, the weapon entries in use, as <see cref="ChassisInUse"/>; the base game's are its 17.
	/// </summary>
	public short WeaponsInUse { get; set; } = WeaponCount;

	/// <summary>The chassis entries in use, the count held to the room the state has.</summary>
	public IEnumerable<Es1EquipmentEntry> ChassisEntriesInUse => Chassis.Take(IsExpansion ? Math.Max((int)ChassisInUse, 0) : Chassis.Length);

	/// <summary>The weapon entries in use, the count held to the room the state has.</summary>
	public IEnumerable<Es1EquipmentEntry> WeaponEntriesInUse => Weapons.Take(IsExpansion ? Math.Max((int)WeaponsInUse, 0) : Weapons.Length);

	private static Es1EquipmentEntry[] NewEntries(int count) => Enumerable.Range(0, count).Select(_ => new Es1EquipmentEntry()).ToArray();

	/// <summary>A copy of the state, every entry and both counts.</summary>
	public Es1EquipmentState Clone() => new(IsExpansion) {
		LastKind = LastKind, LastIndex = LastIndex, ChassisInUse = ChassisInUse, WeaponsInUse = WeaponsInUse,
		Chassis = Chassis.Select(entry => entry.Clone()).ToArray(), Weapons = Weapons.Select(entry => entry.Clone()).ToArray(),
	};

	/// <summary>
	/// <c>Tech_Clear</c> (<c>00001ee3</c>), <c>Tech_Read</c> (<c>00001e16</c>) and <c>Tech_Unlock</c> (<c>00001f78</c>)(state,
	/// 0), as <c>CareerRecord_Init</c> runs them on <c>bst\tech_sng.dat</c> or, in a career, <c>bst\tech_0.dat</c>: the
	/// available bytes cleared, the counts left; each of the tech file's records' counts copied into the entry its
	/// kind and index name; then <see cref="Unlock"/>(0) with the grade test passing, as it passes for a mission count of 0
	/// in either mode. Retail writes an index past the entries unchecked; such a record is dropped here, an engine guard.
	/// <para>The expansion's (<c>ES1XGO 0000457c</c>): <c>Tech_Clear</c> (<c>00004708</c>) clears all 9 and 22 bytes, and
	/// <c>Tech_Read</c> (<c>000045c0</c>) takes the file's first list as the weapons, its count into
	/// <see cref="WeaponsInUse"/>, and the second as the chassis, its count into <see cref="ChassisInUse"/>, each record's kind
	/// read and dropped and a chassis index of <see cref="ApocalypseChassis"/> read as <see cref="ApocalypseEntry"/>. The
	/// expansion reads every file as two lists; a file of one, which no expansion archive holds, is read by its kinds here
	/// with the counts left, an engine guard.</para>
	/// </summary>
	/// <param name="tech">The tech file.</param>
	/// <param name="battleSet">The expansion's <c>BattleSet_Selected</c> (<c>ES1XGO 0009e5b8</c>), which its <see cref="Unlock"/> tests.</param>
	public void LoadTech(Es1TechFile tech, short battleSet = 0) {
		foreach (var entry in Chassis.Concat(Weapons)) {
			entry.Available = 0;
		}

		if (IsExpansion && tech.WeaponListLength is { } weaponRecords) {
			WeaponsInUse = (short)weaponRecords;
			ChassisInUse = (short)(tech.Records.Length - weaponRecords);
			for (int i = 0; i < tech.Records.Length; i++) {
				var record = tech.Records[i];
				bool weapon = i < weaponRecords;
				int index = !weapon && record.Index == ApocalypseChassis ? ApocalypseEntry : record.Index;
				Copy(weapon ? Weapons : Chassis, index, record);
			}
		} else {
			foreach (var record in tech.Records) {
				if (record.Kind switch { 0 => Chassis, 1 => Weapons, _ => null } is { } entries) {
					Copy(entries, record.Index, record);
				}
			}
		}

		Unlock(0, gradePasses: true, battleSet);

		static void Copy(Es1EquipmentEntry[] entries, int index, Es1TechRecord record) {
			if (index >= 0 && index < entries.Length) {
				entries[index].GoodGradeMissions = record.GoodGradeMissions;
				entries[index].AnyGradeMissions = record.AnyGradeMissions;
			}
		}
	}

	/// <summary>
	/// <c>Tech_Unlock</c> (<c>00001f78</c>)(state, <i>missions</i>)
	/// (docs/es1/formats/bst-battlesets.md#equipment-availability): each chassis entry not yet available and holding no
	/// −1 made available when its good-grade count is at or below the missions and the grade test passes, or its
	/// any-grade count is; then each weapon entry the same with "equal to" for "at or below". Each item made available stores
	/// its kind (0 a chassis, 1 a weapon) and index at <c>+0</c> and <c>+2</c>, so the last one's stay. The grade test is the
	/// shell's: it passes but in <c>Shell_Mode</c> 1 with missions not 0, where it is <c>Mission_OutcomeGrade</c> below 2.
	/// <c>Tech_Unlock</c>'s copies of <c>NONE</c> and of each item's name into <c>0007d7e0</c> are the shell's text, not the
	/// state's.
	/// <para>The expansion's (<c>ES1XGO 000049c4</c>, docs/es1/formats/bst-battlesets.md#the-expansions-equipment)
	/// walks the entries in use, <see cref="ChassisInUse"/> and <see cref="WeaponsInUse"/>, and tests the Battleset: in
	/// the original campaign a chassis as the base game's, in any other when either count equals the missions and the
	/// grade test passes; a weapon as the base game's, but outside the original campaign its any-grade count also needs
	/// the grade test. A chassis made available stores <see cref="ApocalypseChassis"/> at <c>+2</c> for entry
	/// <see cref="ApocalypseEntry"/>.</para>
	/// </summary>
	/// <param name="missions">The number of missions.</param>
	/// <param name="gradePasses">Whether the grade test passes.</param>
	/// <param name="battleSet">The expansion's <c>BattleSet_Selected</c> (<c>ES1XGO 0009e5b8</c>); the base game's ignores it.</param>
	public void Unlock(short missions, bool gradePasses, short battleSet = 0) {
		bool baseRules = !IsExpansion || battleSet == 0;
		for (short kind = 0; kind <= 1; kind++) {
			var entries = (kind == 0 ? ChassisEntriesInUse : WeaponEntriesInUse).ToArray();
			for (short i = 0; i < entries.Length; i++) {
				var entry = entries[i];
				short good = entry.GoodGradeMissions, any = entry.AnyGradeMissions;
				bool holdsNoMinusOne = good != -1 && any != -1;
				bool reached = kind == 0
					? baseRules ? (good <= missions && gradePasses) || any <= missions : (good == missions || any == missions) && gradePasses
					: (good == missions && gradePasses) || (any == missions && (baseRules || gradePasses));
				if (entry.Available == 0 && holdsNoMinusOne && reached) {
					entry.Available = 1;
					LastKind = kind;
					LastIndex = IsExpansion && kind == 0 && i == ApocalypseEntry ? ApocalypseChassis : i;
				}
			}
		}
	}

	/// <summary>
	/// <c>Tech_IsAvailable</c> (<c>00028409</c>)(state, <i>index</i>, <i>kind</i>)
	/// (docs/es1/shell/between-missions.md#resupply): the available byte of chassis entry <i>index</i> for kind
	/// 0, of the weapon entry for kind 1, and the kind itself for any other. Retail reads with no bounds test; an index
	/// outside the entries answers 0 here, an engine guard.
	/// <para>The expansion's (<c>ES1XGO 00027228</c>), and its copies for ARMING (<c>000344f8</c>) and BUILD
	/// (<c>0002ec94</c>), read the weapon entries from <c>+0x31</c> and a chassis index of <see cref="ApocalypseChassis"/>
	/// as <see cref="ApocalypseEntry"/>.</para>
	/// </summary>
	/// <param name="index">The entry's index.</param>
	/// <param name="kind">The kind: 0 a chassis, 1 a weapon.</param>
	public short IsAvailable(short index, short kind) {
		var entries = kind switch { 0 => Chassis, 1 => Weapons, _ => null };
		if (entries == null) {
			return kind;
		}

		if (IsExpansion && kind == 0 && index == ApocalypseChassis) {
			index = ApocalypseEntry;
		}

		return index >= 0 && index < entries.Length ? entries[index].Available : (short)0;
	}

	/// <summary>
	/// <c>Tech_WriteWeaponFlags</c> (<c>00001f2b</c>)'s bytes: each weapon's available byte. The expansion's
	/// (<c>ES1XGO 00004744</c>) writes <see cref="WeaponsInUse"/> as an <c>int16</c> before as many bytes
	/// (<see cref="Es1PlayerMec.WeaponCountWord"/>); these are those bytes.
	/// </summary>
	public byte[] WeaponsAvailable() => WeaponEntriesInUse.Select(entry => entry.Available).ToArray();
}

/// <summary>
/// The counts the expansion's <c>Tech_ReadState</c> (<c>ES1XGO 000047c8</c>) sets in an equipment state before it reads
/// the state's part of a career record's file form, which then holds that many chassis and weapon entries
/// (docs/es1/formats/bst-battlesets.md#the-expansions-equipment).
/// </summary>
/// <param name="Chassis">The chassis entries, <see cref="Es1EquipmentState.ChassisInUse"/>.</param>
/// <param name="Weapons">The weapon entries, <see cref="Es1EquipmentState.WeaponsInUse"/>.</param>
public readonly record struct Es1EquipmentCounts(short Chassis, short Weapons) {
	/// <summary>
	/// <c>Tech_ReadState</c>'s counts: in the original campaign, 17 weapons and the word <c>00077ee8</c> less 1
	/// chassis; in any other, 22 weapons and the word itself.
	/// </summary>
	/// <param name="battleSet"><c>BattleSet_Selected</c> (<c>ES1XGO 0009e5b8</c>).</param>
	/// <param name="hercResourceChassis">
	/// The word <c>00077ee8</c>, the chassis count <c>HercResources_Load</c> (<c>ES1XGO 00020dc0</c>) reads from
	/// <c>cfg\herc_res.dat</c>.
	/// </param>
	public static Es1EquipmentCounts ForBattleSet(short battleSet, short hercResourceChassis) => battleSet == 0
		? new((short)(hercResourceChassis - 1), Es1EquipmentState.WeaponCount)
		: new(hercResourceChassis, Es1EquipmentState.ExpansionWeaponCount);
}

/// <summary>One chassis or weapon entry of an <see cref="Es1EquipmentState"/>, 5 bytes.</summary>
public class Es1EquipmentEntry {
	/// <summary>A copy of the entry.</summary>
	public Es1EquipmentEntry Clone() => (Es1EquipmentEntry)MemberwiseClone();

	/// <inheritdoc cref="Es1TechRecord.GoodGradeMissions"/>
	public short GoodGradeMissions { get; set; }

	/// <inheritdoc cref="Es1TechRecord.AnyGradeMissions"/>
	public short AnyGradeMissions { get; set; }

	/// <summary>1 when the item is available.</summary>
	public byte Available { get; set; }
}

/// <summary>
/// The shell's hangar, <c>mechman.cpp</c>'s globals: the slot array <c>000808a0</c> and the header words its files carry
/// (docs/es1/formats/car-hercs-and-stock.md#the-herc-lists). Its file form is <see cref="Es1HercList"/>: read with
/// <see cref="Read"/> and written in a single mission's form with <see cref="SingleMissionSave"/>. The class is this
/// engine's bundle of those globals; every member is retail's.
/// </summary>
public class Es1Hangar {
	/// <summary>The slots the base game's single-mission save writes, 0 to 7.</summary>
	public const int SingleMissionSlots = 8;

	/// <summary>The slots the expansion's single-mission save writes outside the original campaign, 0 to 8.</summary>
	public const int ExpansionSingleMissionSlots = 9;

	/// <summary>
	/// The slots <c>Hangar_Write</c> writes in <c>Shell_Mode</c> 0: the base game's (<c>00029107</c>)
	/// <see cref="SingleMissionSlots"/>; the expansion's (<c>ES1XGO 00027dd4</c>) the same in the original campaign and
	/// <see cref="ExpansionSingleMissionSlots"/> in any other.
	/// </summary>
	/// <param name="expansion">Whether the expansion's shell runs.</param>
	/// <param name="battleSet">The expansion's <c>BattleSet_Selected</c> (<c>ES1XGO 0009e5b8</c>).</param>
	public static int SingleMissionSlotCount(bool expansion, short battleSet) =>
		expansion && battleSet != 0 ? ExpansionSingleMissionSlots : SingleMissionSlots;

	/// <summary>The slot count, the word <c>00080890</c>.</summary>
	public short SlotCount { get; set; }

	/// <summary><c>Hangar_SelectedSlot</c> (<c>00080894</c>), the slot of the career record's current pilot.</summary>
	public short SelectedSlot { get; set; }

	/// <inheritdoc cref="Es1HercList.MarkedSlot"/>
	public short MarkedSlot { get; set; }

	/// <inheritdoc cref="Es1HercList.MarkedSlotWord"/>
	public short MarkedSlotWord { get; set; }

	/// <inheritdoc cref="Es1HercList.Dword"/>
	public int Dword { get; set; }

	/// <summary>The HERC count, the word <c>00080892</c>.</summary>
	public short HercCount { get; set; }

	/// <summary>The slot array <c>000808a0</c>, <see cref="SlotCount"/> long; null an empty slot.</summary>
	public Es1HercRecord?[] Slots { get; set; } = [];

	/// <summary>
	/// <c>Hangar_Read</c> (<c>00028c50</c>) over a hangar list: the header and the count as the file holds them,
	/// each HERC copied into its slot, and <c>Herc_Read</c>'s diagram build's changes to its mounts
	/// (<see cref="Es1HercRecord.BuildDiagramMounts"/>). Retail stores a slot with no bounds test; a slot outside the array
	/// is dropped here, an engine guard. The build runs unless the byte <c>Shell_LowMemory</c> (<c>0007fd09</c>) is set,
	/// which this engine does not set.
	/// </summary>
	/// <param name="list">The hangar list.</param>
	public static Es1Hangar Read(Es1HercList list) {
		var hangar = new Es1Hangar {
			SlotCount = list.SlotCount, SelectedSlot = list.Word1, MarkedSlot = list.MarkedSlot, MarkedSlotWord = list.MarkedSlotWord,
			Dword = list.Dword, HercCount = (short)list.Hercs.Length, Slots = new Es1HercRecord?[Math.Max((int)list.SlotCount, 0)],
		};

		foreach (var entry in list.Hercs) {
			if (entry.Slot >= 0 && entry.Slot < hangar.Slots.Length) {
				var herc = entry.Herc.Clone();
				herc.BuildDiagramMounts();
				hangar.Slots[entry.Slot] = herc;
			}
		}

		return hangar;
	}

	/// <summary>The HERC in a slot, or null for −1, an empty slot or one outside the array.</summary>
	/// <param name="slot">The slot.</param>
	public Es1HercRecord? HercIn(short slot) => slot >= 0 && slot < Slots.Length ? Slots[slot] : null;

	/// <summary>
	/// <c>Hangar_AddHerc</c> (<c>00029d0f</c>): a HERC stored in the first empty slot
	/// (<c>Hangar_FindFreeSlot</c>, <c>0002983a</c>), its diagram's changes to its mounts made
	/// (<see cref="Es1HercRecord.BuildDiagramMounts"/>, as <see cref="Read"/>'s), the HERC count raised by 1 and the slot
	/// returned; −1 with nothing stored when no slot is empty.
	/// </summary>
	/// <param name="herc">The HERC.</param>
	public short AddHerc(Es1HercRecord herc) {
		int slot = Array.IndexOf(Slots, null);
		if (slot < 0) {
			return -1;
		}

		Slots[slot] = herc;
		herc.BuildDiagramMounts();
		HercCount++;
		return (short)slot;
	}

	/// <summary>
	/// <c>Hangar_FindFreeSlot</c> (<c>0002983a</c>): the first slot below <see cref="SlotCount"/> that holds no HERC, or −1.
	/// </summary>
	public short FindFreeSlot() {
		for (short slot = 0; slot < SlotCount; slot++) {
			if (HercIn(slot) == null) {
				return slot;
			}
		}

		return -1;
	}

	/// <summary>
	/// <c>Hangar_NextHercSlot</c> (<c>00029729</c>) (docs/es1/shell/repair-and-build.md#the-hangars-selection):
	/// <see cref="SelectedSlot"/> plus 1 modulo <see cref="SlotCount"/> until the slot holds a HERC and is not
	/// <see cref="MarkedSlot"/>, or is the slot it started from. Retail divides by a slot count of 0, and loops for ever from
	/// a slot outside the count when no slot qualifies; here a count of 0 changes nothing and the walk stops after
	/// <see cref="SlotCount"/> steps, engine guards.
	/// </summary>
	public void NextHercSlot() {
		short start = SelectedSlot;
		for (int step = 0; step < SlotCount; step++) {
			SelectedSlot = (short)((SelectedSlot + 1) % SlotCount);
			if ((HercIn(SelectedSlot) != null && SelectedSlot != MarkedSlot) || SelectedSlot == start) {
				return;
			}
		}
	}

	/// <summary>
	/// <c>Hangar_PrevHercSlot</c> (<c>000296c9</c>): <see cref="SelectedSlot"/> less 1, from a slot below 1 to
	/// <see cref="SlotCount"/> − 1, until the slot holds a HERC and is not <see cref="MarkedSlot"/>, or is the slot it
	/// started from. The walk stops after <see cref="SlotCount"/> steps, an engine guard as <see cref="NextHercSlot"/>'s.
	/// </summary>
	public void PrevHercSlot() {
		short start = SelectedSlot;
		for (int step = 0; step < SlotCount; step++) {
			if (SelectedSlot < 1) {
				SelectedSlot = SlotCount;
			}

			SelectedSlot--;
			if ((HercIn(SelectedSlot) != null && SelectedSlot != MarkedSlot) || SelectedSlot == start) {
				return;
			}
		}
	}

	/// <summary>
	/// <c>Hangar_NextUnpilotedHercSlot</c> (<c>0002978c</c>): <see cref="NextHercSlot"/> until
	/// <see cref="Es1CareerRecord.FindPilotBySlot"/> of the career record, <c>CareerRecord_Current</c>'s, answers −1
	/// for the slot, or the selection is back where it started. The walk stops after <see cref="SlotCount"/> + 1 steps, an
	/// engine guard where retail loops for ever from a slot the steps never reach.
	/// </summary>
	/// <param name="record">The career record.</param>
	public void NextUnpilotedHercSlot(Es1CareerRecord record) {
		short start = SelectedSlot;
		for (int step = 0; step <= SlotCount; step++) {
			NextHercSlot();
			if (record.FindPilotBySlot(SelectedSlot) == -1 || SelectedSlot == start) {
				return;
			}
		}
	}

	/// <summary>
	/// <c>Hangar_PrevUnpilotedHercSlot</c> (<c>000297cb</c>): <see cref="NextUnpilotedHercSlot"/> stepping with
	/// <see cref="PrevHercSlot"/>, with the same guard.
	/// </summary>
	/// <param name="record">The career record whose pilots hold the slots to step past.</param>
	public void PrevUnpilotedHercSlot(Es1CareerRecord record) {
		short start = SelectedSlot;
		for (int step = 0; step <= SlotCount; step++) {
			PrevHercSlot();
			if (record.FindPilotBySlot(SelectedSlot) == -1 || SelectedSlot == start) {
				return;
			}
		}
	}

	/// <summary>
	/// <c>Hangar_SelectMarkedSlot</c> (<c>0002980a</c>): <see cref="MarkedSlot"/> given <see cref="FindFreeSlot"/>'s answer
	/// when it is −1, then selected.
	/// </summary>
	public void SelectMarkedSlot() {
		if (MarkedSlot == -1) {
			MarkedSlot = FindFreeSlot();
		}

		SelectedSlot = MarkedSlot;
	}

	/// <summary>
	/// <c>Hangar_SlotIsUnarmed</c> (<c>0002a354</c>): false for −1 or a slot holding no HERC, otherwise
	/// <see cref="Es1HercRecord.IsUnarmed"/>.
	/// </summary>
	/// <param name="slot">The hangar slot, or −1 for none.</param>
	public bool SlotIsUnarmed(short slot) => HercIn(slot) is { } herc && herc.IsUnarmed();

	/// <summary>
	/// <c>Hangar_SlotIsDisabled</c> (<c>0002a395</c>) (docs/es1/shell/between-missions.md#next-mission): false for −1 or a
	/// slot holding no HERC, otherwise <see cref="Es1HercRecord.IsDisabled"/>.
	/// </summary>
	/// <param name="slot">The hangar slot, or −1 for none.</param>
	public bool SlotIsDisabled(short slot) => HercIn(slot) is { } herc && herc.IsDisabled();

	/// <summary>
	/// <c>Hangar_HasMarkedHerc</c> (<c>0002a277</c>) (docs/es1/shell/between-missions.md#the-bars-buttons): <see cref="MarkedSlot"/>
	/// is not −1 and holds a HERC. Retail reads the array with no bounds test; a slot outside it holds none here, an engine
	/// guard.
	/// </summary>
	public bool HasMarkedHerc() => MarkedSlot != -1 && HercIn(MarkedSlot) != null;

	/// <summary>
	/// <c>Hangar_Write</c> (<c>00029107</c>) in <c>Shell_Mode</c> 0, as <c>Hangar_SaveFile</c> (<c>0002909c</c>) writes
	/// <c>car\sm_play.mec</c>: the header with <see cref="SelectedSlot"/> as its second word, then each slot below
	/// <paramref name="slots"/> that holds a HERC, in slot order, written by <c>Herc_Write</c> (<c>000233ce</c>), which
	/// changes the HERC's mount words first (<see cref="Es1HercRecord.PrepareWrite"/>); the list holds copies. Retail
	/// writes <paramref name="slots"/> as the count whatever the slots hold; the list's count is the HERCs it holds, the
	/// same for a hangar <c>sm_init.dat</c> fills, and one that reads back for a hangar with an empty slot among them, an
	/// engine guard.
	/// </summary>
	/// <param name="slots">The slots written, <see cref="SingleMissionSlotCount"/>'s answer.</param>
	public Es1HercList SingleMissionSave(int slots) {
		var hercs = new List<Es1HercListEntry>();
		for (short slot = 0; slot < slots; slot++) {
			if (HercIn(slot) is { } herc) {
				herc.PrepareWrite();
				hercs.Add(new Es1HercListEntry { Slot = slot, Herc = herc.Clone() });
			}
		}

		return new Es1HercList {
			SlotCount = SlotCount, Word1 = SelectedSlot, MarkedSlot = MarkedSlot, MarkedSlotWord = MarkedSlotWord, Dword = Dword,
			Hercs = hercs.ToArray(),
		};
	}

	/// <summary>
	/// <c>Hangar_Write</c> (<c>00029107</c>) outside <c>Shell_Mode</c> 0, as a career's files take it
	/// (docs/es1/shell/career.md#the-files): the header with <see cref="SelectedSlot"/> as its second word, then each slot
	/// below <see cref="SlotCount"/> that holds a HERC, in slot order, its HERC's mount words changed first
	/// (<see cref="Es1HercRecord.PrepareWrite"/>); the list holds copies. Retail writes <see cref="HercCount"/> as the count;
	/// the list's count is the HERCs it holds, the same while <see cref="Read"/> and <see cref="AddHerc"/> keep the count,
	/// an engine guard that keeps the file readable.
	/// </summary>
	public Es1HercList CareerSave() {
		var hercs = new List<Es1HercListEntry>();
		for (short slot = 0; slot < SlotCount && slot < Slots.Length; slot++) {
			if (HercIn(slot) is { } herc) {
				herc.PrepareWrite();
				hercs.Add(new Es1HercListEntry { Slot = slot, Herc = herc.Clone() });
			}
		}

		return new Es1HercList {
			SlotCount = SlotCount, Word1 = SelectedSlot, MarkedSlot = MarkedSlot, MarkedSlotWord = MarkedSlotWord, Dword = Dword,
			Hercs = hercs.ToArray(),
		};
	}
}
