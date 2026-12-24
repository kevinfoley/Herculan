using HercWorks.Core.Data.File.Dat.Shell;
using HercWorks.Core.Io.Transform.Shell;
using Herculan.Es1.Panels;
using Herculan.Es1.Ttm;

namespace Herculan.Es1.Shell.Hangar;

/// <summary>
/// The service bay's display and the hangar's selection (docs/es1/shell/hangar.md#the-service-bays-display,
/// docs/es1/shell/repair-and-build.md#the-hangars-selection): the bay's scripts given their bays and run, the selected
/// bay's HERC drawn into the backdrop and taken out of it, the HERCS arrows' steps with their wipes, and the mount
/// selectors, on the hangar <see cref="Es1ShellMission.Hangar"/> and <c>CareerRecord_Current</c>
/// (<see cref="Es1ShellMission.CurrentRecord"/>). The page words <c>000aa7b0</c> and <c>000aa7c0</c> are its own. The class
/// is this engine's bundle of the scripts' object file and <c>mechman.cpp</c>'s display functions; every member is
/// retail's. Each method that runs a script answers the waits of the script's fades.
/// </summary>
public sealed class Es1HangarBay {
	/// <summary>The bay slots the base game's page words have room for, eight words each.</summary>
	private const int PageSlots = 8;

	/// <summary>The bay slots the expansion's page words <c>ES1XGO 0009dff6</c> and <c>0009e008</c> have room for, nine words each.</summary>
	private const int ExpansionPageSlots = 9;

	/// <summary>The words <c>0007e700</c> + 2 × chassis: the script entry a HERC being built under 51% shows, chassis −1 reading the word before them, 0.</summary>
	private static readonly short[] BuildingEntries = [22, 17, 20, 23, 20, 21, 18, 24];

	/// <summary>
	/// The expansion's words <c>ES1XGO 00076550</c> + 2 × the chassis' <c>cfg\herc_res.dat</c> index: each of
	/// <see cref="BuildingEntries"/> one higher, as the expansion's <c>cfg\tm_files.dat</c> list 4000 holds a second
	/// <c>FLIP2.TTM</c> at 17 before the welding scripts. Index −1 reads the word before them, 0; index 8, the APOCALYPSE's,
	/// reads the low word of the dword after them, <c>00076560</c>, the pointer <c>000124d8</c> stores to the lists it reads
	/// from <c>cfg\tm_files.dat</c>, an entry that depends on where the allocator put them. Here the APOCALYPSE gets no
	/// building script, an engine choice (KNOWN_ISSUES_ES1.md).
	/// </summary>
	private static readonly short[] ExpansionBuildingEntries = [23, 18, 21, 24, 21, 22, 19, 25];

	/// <summary>The expansion's index below which <see cref="AssignSlotScripts"/> treats a chassis as the base game's, 8.</summary>
	private const short ExpansionBaseChassis = 8;

	/// <summary>The build progress below which the bay adds the chassis' building script, <c>0x33</c>.</summary>
	private const short BuildingBelow = 0x33;

	private readonly Es1ShellBackdrop _backdrop;
	private readonly Func<Es1TtmManager?> _scripts;
	private readonly Es1ShellMission _mission;
	private readonly Es1ShellData _data;
	private readonly Es1SpriteSurface _surface;
	private readonly Es1ScreenBlinds _blinds;
	private readonly Func<short> _backdropId;

	/// <param name="backdropId"><c>Shell_BackdropId</c> (<see cref="Es1ShellScreens.BackdropId"/>), which picks how the scripts run.</param>
	/// <param name="fullScreenContext">The render context <c>0007fcd8</c> as it stands, which the wipes copy through.</param>
	public Es1HangarBay(Es1ShellBackdrop backdrop, Func<Es1TtmManager?> scripts, Es1ShellMission mission, Es1ShellData data,
			Es1ShellDevices devices, Es1DirtyList dirty, Func<short> backdropId, Func<Es1PanelCanvas> fullScreenContext) {
		_backdrop = backdrop;
		_scripts = scripts;
		_mission = mission;
		_data = data;
		_surface = new Es1SpriteSurface(devices.Display, dirty);
		_blinds = new Es1ScreenBlinds(devices, fullScreenContext);
		_backdropId = backdropId;
	}

	/// <summary>The HERCs' diagrams, the shared data's (<see cref="Es1ShellData.HercDiagrams"/>).</summary>
	public Es1HercDiagrams Diagrams => _data.HercDiagrams;

	/// <summary>The display and dirty list the HERC's sprites draw with.</summary>
	public Es1SpriteSurface Surface => _surface;

	/// <summary>The wipes the HERCS arrows run (<see cref="SelectNext"/>, <see cref="SelectPrev"/>).</summary>
	public Es1ScreenBlinds Blinds => _blinds;

	/// <summary>
	/// The words <c>000aa7b0</c>[slot], 0 in the image: the page, less 1, <see cref="ShowSelectedHerc"/> sets group script
	/// 0 to for the slot; <see cref="AssignSlotScripts"/> draws them. The array has the expansion's nine; the base game's
	/// eight are its first eight (<see cref="PageSlotCount"/>).
	/// </summary>
	public short[] FirstPages { get; } = new short[ExpansionPageSlots];

	/// <summary>The words <c>000aa7c0</c>[slot], 0 in the image: as <see cref="FirstPages"/>, for group script 1.</summary>
	public short[] SecondPages { get; } = new short[ExpansionPageSlots];

	/// <summary>The slots the build's page words hold: <see cref="ExpansionPageSlots"/> on the expansion, <see cref="PageSlots"/> on the base game.</summary>
	private int PageSlotCount => _data.Build.IsExpansion ? ExpansionPageSlots : PageSlots;

	private Es1Hangar? Hangar => _mission.Hangar;

	private Es1TtmEntry[]? Entries => _backdrop.GroupTtms;

	/// <summary><c>Math_RandomBelow</c>(<c>Shell_RandomState</c>, bound); a draw with no generator, before the data's load, is 0, an engine guard.</summary>
	/// <param name="bound">The bound.</param>
	private short RandomBelow(short bound) => (short)(_data.Random?.Below(bound) ?? 0);

	/// <summary>The handle of group script entry; retail reads past the entries unchecked, none here, an engine guard.</summary>
	/// <param name="entry">The entry.</param>
	public byte Handle(int entry) => Entries is { } entries && entry >= 0 && entry < entries.Length ? entries[entry].Handle : Es1TtmManager.NoHandle;

	/// <summary>The HERC in the selected slot <c>Hangar_SelectedSlot</c> (<c>00080894</c>), or null for −1, an empty slot or no hangar.</summary>
	public Es1HercRecord? SelectedHerc => Hangar is { } hangar ? hangar.HercIn(hangar.SelectedSlot) : null;

	/// <summary>The chassis of the selected HERC, −1 for none, the type the hangar's tests read.</summary>
	public short SelectedHercType => SelectedHerc?.Chassis ?? -1;

	/// <summary>The diagram of the selected HERC, built the first time (<see cref="Es1HercDiagrams.Of"/>); null for none.</summary>
	public Es1HercDiagram? SelectedDiagram => Hangar is { } hangar && SelectedHerc is { } herc ? Diagrams.Of(hangar, hangar.SelectedSlot, herc) : null;

	/// <summary>
	/// <c>TtmEntry_AssignSlot</c> (<c>00012047</c>): the slot stored in
	/// the entry's word <c>+1</c> when that is −99, answering true; otherwise false with nothing changed. Retail writes past
	/// the entries unchecked; such an entry answers false here, an engine guard.
	/// </summary>
	/// <param name="slot">The slot stored.</param>
	/// <param name="entry">The script entry's index.</param>
	public bool AssignSlot(short slot, short entry) {
		if (Entries is not { } entries || entry < 0 || entry >= entries.Length || entries[entry].Slot != Es1TtmEntry.NoSlot) {
			return false;
		}

		entries[entry].Slot = slot;
		return true;
	}

	/// <summary><c>TtmEntry_FreeAll</c> (<c>0001208e</c>): every entry's word <c>+1</c> −99.</summary>
	public void FreeAll() {
		foreach (var entry in Entries ?? []) {
			entry.Slot = Es1TtmEntry.NoSlot;
		}
	}

	/// <summary><c>TtmEntry_FreeSlot</c> (<c>000120ba</c>): −99 in every entry holding the slot.</summary>
	/// <param name="slot">The slot freed.</param>
	public void FreeSlot(short slot) {
		foreach (var entry in Entries ?? []) {
			if (entry.Slot == slot) {
				entry.Slot = Es1TtmEntry.NoSlot;
			}
		}
	}

	/// <summary>
	/// <c>HangarBay_AssignSlotScripts</c> (<c>000120f9</c>) (docs/es1/shell/repair-and-build.md#the-hangars-selection): the slot given its scripts and its two page words, by
	/// mode, the draws on <c>Shell_RandomState</c> in this order. 0: entry 6; <see cref="FirstPages"/> a draw below 5,
	/// <see cref="SecondPages"/> 2. 2: entry slot + 9; the first page 3 plus a draw below 2 for slot 0 and a draw below 5
	/// for any other, the second a draw below 5 for the slot's chassis below 5 (−1 for none) and below 3 for the others.
	/// 1: the slot's entries freed; with no marked HERC, or the selected HERC 0% built
	/// (<see cref="SelectedBuildProgress"/>), entry 8 and the first page 3 plus a draw below 2; otherwise entry 7, while the
	/// selected HERC is below 51% built the entry <see cref="BuildingEntries"/> names for its chassis, and the first page a
	/// draw below 3; then the second page a draw below 5. Any other mode does nothing. Retail writes the page words of a
	/// slot past the eight, or the expansion's nine, unchecked; such a slot's words are not kept here, an engine guard, its
	/// draws still made.
	/// <para>The expansion's (<c>ES1XGO 000127b4</c>) tests the chassis' <c>cfg\herc_res.dat</c> index
	/// (<see cref="Es1ShellData.ChassisTableIndex"/>): mode 0 sets the second page to 2 below index 8 and to 0 from it, after
	/// the first page's draw; mode 2 draws the second page below 2 from index 8, and below 5 or 3 by the index below it;
	/// mode 1 takes the entry from <see cref="ExpansionBuildingEntries"/> at the index. Its page words have a ninth slot,
	/// whose mode 2 entry, 17, is the second <c>FLIP2.TTM</c> of the expansion's <c>cfg\tm_files.dat</c> list 4000.</para>
	/// </summary>
	/// <param name="slot">The hangar slot.</param>
	/// <param name="mode">The mode, 0 to 2.</param>
	public void AssignSlotScripts(short slot, short mode) {
		bool expansion = _data.Build.IsExpansion;
		switch (mode) {
			case 0:
				AssignSlot(slot, 6);
				SetPage(FirstPages, slot, RandomBelow(5));
				SetPage(SecondPages, slot, !expansion || SlotIndex(slot) < ExpansionBaseChassis ? (short)2 : (short)0);
				break;
			case 2:
				AssignSlot(slot, (short)(slot + 9));
				SetPage(FirstPages, slot, slot == 0 ? (short)(RandomBelow(2) + 3) : RandomBelow(5));
				short chassis = SlotIndex(slot);
				SetPage(SecondPages, slot, RandomBelow(expansion && chassis >= ExpansionBaseChassis ? (short)2 : chassis < 5 ? (short)5 : (short)3));
				break;
			case 1:
				FreeSlot(slot);
				if (Hangar?.HasMarkedHerc() != true || SelectedBuildProgress() == 0) {
					AssignSlot(slot, 8);
					SetPage(FirstPages, slot, (short)(RandomBelow(2) + 3));
				} else {
					AssignSlot(slot, 7);
					if (SelectedBuildProgress() < BuildingBelow) {
						short type = _data.ChassisTableIndex(SelectedHercType);
						short[] entries = expansion ? ExpansionBuildingEntries : BuildingEntries;
						if (type < entries.Length) {
							AssignSlot(slot, type >= 0 ? entries[type] : (short)0);
						}
					}

					SetPage(FirstPages, slot, RandomBelow(3));
				}

				SetPage(SecondPages, slot, RandomBelow(5));
				break;
		}

		short SlotIndex(short bay) => _data.ChassisTableIndex(Hangar?.HercIn(bay)?.Chassis ?? -1);

		void SetPage(short[] pages, short slot, short page) {
			if (slot >= 0 && slot < PageSlotCount) {
				pages[slot] = page;
			}
		}
	}

	/// <summary>
	/// <c>Hangar_SelectedBuildProgress</c> (<c>0002a2a1</c>, the expansion's <c>ES1XGO 00028e48</c>): (<i>c</i> −
	/// <see cref="Es1Hangar.MarkedSlotWord"/>) × 100 / <i>c</i>, <i>c</i> the word of <c>Chassis_BuildMissions</c>
	/// (<see cref="Es1ChassisTables.BuildMissions"/>) at the selected HERC's chassis' index
	/// (<see cref="Es1ShellData.ChassisTableIndex"/>). Retail reads the word before the table for no HERC, and past it for
	/// an index past the table; either answers 0 here, an engine guard.
	/// </summary>
	public short SelectedBuildProgress() {
		if (Hangar is not { } hangar) {
			return 0;
		}

		int missions = Es1ChassisTables.Word(_data.ChassisTables.BuildMissions, _data.ChassisTableIndex(SelectedHercType));
		return missions == 0 ? (short)0 : (short)((missions - hangar.MarkedSlotWord) * 100 / missions);
	}

	/// <summary>
	/// <c>HangarBay_AssignScripts</c> (<c>000122e0</c>) (docs/es1/shell/hangar.md#giving-the-scripts-their-bays), which
	/// <see cref="Es1ShellBackdrop.Show"/> runs for group 4000: every entry freed (<see cref="FreeAll"/>) and the slot of the
	/// current record's player entry taken; entries 0 to 3 given 99, and entry 4 when <c>Mission_Kind</c> is 4, in
	/// <c>Shell_Mode</c> 0 at once and in any other only while the roster's current record's byte <c>+1</c> is set; for
	/// each of the hangar's HERCs the selected slot stepped (<see cref="Es1Hangar.NextHercSlot"/>) and given its scripts,
	/// mode 0 for the player's slot and 2 for any other; the player's entry made the current pilot
	/// (<see cref="Es1CareerRecord.SelectPilot"/>), which puts the selection back on its slot; and the scripts run
	/// (<see cref="RunScripts"/>). Retail reads the player's entry with no bounds test, and the hangar and the record as
	/// they lie; an entry past the four reads slot −1, and with no record or hangar only the scripts run, engine guards.
	/// With <see cref="ScrambleLightsFollowCareer"/> a career's entry 4 also needs its own mission loaded
	/// (<see cref="Es1ShellMission.CareerMissionCurrent"/>).
	/// </summary>
	public IEnumerable<Es1ShellWait> AssignScripts() {
		FreeAll();
		if (_mission.CurrentRecord is { } record && Hangar is { } hangar) {
			short playerSlot = PlayerSlot(record);
			for (short entry = 0; entry < 4; entry++) {
				AssignSlot(Es1TtmEntry.Always, entry);
			}

			if (_mission.MissionKind == 4 && (_mission.Mode == 0 || (_mission.Roster.CurrentRecord.Byte1 != 0
					&& (!ScrambleLightsFollowCareer || _mission.CareerMissionCurrent)))) {
				AssignSlot(Es1TtmEntry.Always, 4);
			}

			for (int i = 0; i < hangar.HercCount; i++) {
				hangar.NextHercSlot();
				AssignSlotScripts(hangar.SelectedSlot, hangar.SelectedSlot == playerSlot ? (short)0 : (short)2);
			}

			record.SelectPilot(record.PlayerEntry, hangar);
		}

		foreach (var wait in RunScripts()) {
			yield return wait;
		}
	}

	/// <summary>
	/// Whether a career's scramble lights, entry 4 in <see cref="AssignScripts"/>, light only for a mission
	/// <c>Career_StartMission</c> loaded for the career now current. Off, retail's: <c>Mission_Kind</c> is the last mission
	/// the shell loaded, which loading a career standing at screen 1710 does not replace, so the lights can show for a
	/// scramble that is no longer the career's next mission (docs/es1/shell/hangar.md#giving-the-scripts-their-bays).
	/// <b>This engine's own</b>, from <see cref="Settings.Es1TweakSettingDefinitions.FixScrambleLights"/>.
	/// </summary>
	public static bool ScrambleLightsFollowCareer =>
		Engine.Settings.TweakSettings.Current.GetSettingValue(Settings.Es1TweakSettingDefinitions.FixScrambleLights);

	/// <summary>The slot <c>+8</c> of the record's player entry <c>+0xe</c>; −1 for an entry past the four, an engine guard.</summary>
	/// <param name="record">The career record.</param>
	private static short PlayerSlot(Es1CareerRecord record) =>
		record.PlayerEntry is >= 0 and < Es1CareerRecord.PilotCount ? record.Pilots[record.PlayerEntry].Slot : (short)-1;

	/// <summary>
	/// <c>ShellBackdrop_PlayAllScripts</c> (<c>0001240b</c>) (docs/es1/shell/hangar.md#running-the-scripts): each group
	/// script set playing (<c>Ttm_SetMode</c>(0)) and run once (<c>Ttm_RunScript</c>).
	/// </summary>
	public IEnumerable<Es1ShellWait> PlayAllScripts() {
		var scripts = _scripts();
		foreach (var entry in Entries ?? []) {
			scripts?.SetMode(Es1TtmPlayer.Playing, entry.Handle);
			foreach (var wait in Run(entry.Handle)) {
				yield return wait;
			}
		}
	}

	/// <summary>
	/// <c>ShellBackdrop_RunAllScripts</c> (<c>000126c9</c>): each group script run once, no mode set. <c>es2_xref.py</c>
	/// finds no caller (hangar.md's Open).
	/// </summary>
	public IEnumerable<Es1ShellWait> RunAllScripts() {
		foreach (var entry in Entries ?? []) {
			foreach (var wait in Run(entry.Handle)) {
				yield return wait;
			}
		}
	}

	/// <summary>
	/// <c>ShellBackdrop_RunScripts</c> (<c>00012467</c>, the expansion's <c>ES1XGO 00012bac</c>)
	/// (docs/es1/shell/hangar.md#running-the-scripts): by the group <c>Shell_BackdropId</c> / 1000 × 1000, each group script
	/// set playing or stopped (<c>Ttm_SetMode</c>(0 or 2)) and run once: 3000, for <i>k</i> 0 to 3, on the expansion to 4, the pair 2<i>k</i>,
	/// 2<i>k</i> + 1 both set, then both run, playing when <i>k</i> is the roster's current record's
	/// <c>CareerRecord_CampaignWord</c> (<see cref="Es1ShellData.CampaignWord"/>) in <c>Shell_Mode</c> 1 and 0 in any other
	/// mode; 5000, script
	/// <c>Shell_BackdropId</c> mod 1000 playing; 4000, each script whose slot word is the selected slot or 99 playing; any
	/// other <see cref="PlayAllScripts"/>. Retail reads past the entries for a group 3000 list shorter than its pairs; such an
	/// entry has no script here, an engine guard.
	/// </summary>
	public IEnumerable<Es1ShellWait> RunScripts() {
		var scripts = _scripts();
		short backdrop = _backdropId();
		int group = backdrop / 1000 * 1000;
		var entries = Entries ?? [];
		switch (group) {
			case 3000:
				int pairs = _data.Build.IsExpansion ? 5 : 4;
				short campaign = _mission.Mode == 1 ? _data.CampaignWord(_mission.Roster.CurrentRecord) : (short)0;
				for (short k = 0; k < pairs; k++) {
					int mode = k == campaign ? Es1TtmPlayer.Playing : Es1TtmPlayer.Hidden;
					scripts?.SetMode(mode, Handle(2 * k));
					scripts?.SetMode(mode, Handle(2 * k + 1));
					foreach (var wait in Run(Handle(2 * k)).Concat(Run(Handle(2 * k + 1)))) {
						yield return wait;
					}
				}

				break;
			case 5000:
				int playing = backdrop % 1000;
				for (int i = 0; i < entries.Length; i++) {
					scripts?.SetMode(i == playing ? Es1TtmPlayer.Playing : Es1TtmPlayer.Hidden, entries[i].Handle);
					foreach (var wait in Run(entries[i].Handle)) {
						yield return wait;
					}
				}

				break;
			case 4000:
				for (int i = 0; i < entries.Length; i++) {
					short slot = entries[i].Slot;
					bool shown = (Hangar != null && slot == Hangar.SelectedSlot) || slot == Es1TtmEntry.Always;
					scripts?.SetMode(shown ? Es1TtmPlayer.Playing : Es1TtmPlayer.Hidden, entries[i].Handle);
					foreach (var wait in Run(entries[i].Handle)) {
						yield return wait;
					}
				}

				break;
			default:
				foreach (var wait in PlayAllScripts()) {
					yield return wait;
				}

				break;
		}
	}

	/// <summary><c>Ttm_RunScript</c>(handle), nothing without the scripts.</summary>
	/// <param name="handle">The script's handle.</param>
	private IEnumerable<Es1ShellWait> Run(byte handle) => _scripts()?.RunScript(handle) ?? [];

	/// <summary>
	/// <c>Herc_DrawInBay</c> (<c>000241f9</c>) (docs/es1/shell/hangar.md#drawing-the-herc-into-its-bay): the body drawn, the damage marks
	/// (<see cref="Es1HercDiagrams.DrawDamageMarks"/>), one run of group script 1, the mounts
	/// (<see cref="Es1HercDiagrams.DrawMounts"/>), and one run each of scripts 0 and 2. With <c>Shell_LowMemory</c>
	/// (<c>0007fd09</c>) set it first builds the diagram with remaining; this engine never sets that
	/// byte, so the diagram drawn is the one the hangar keeps (<see cref="Es1HercDiagrams.Of"/>). With
	/// <see cref="Es1HercDiagrams.RefreshWeaponArt"/> the base game's mount pictures are set again from the HERC's status
	/// first (<see cref="Es1HercDiagrams.RefreshMountPictures"/>); the expansion's <see cref="Es1HercDiagrams.DrawMounts"/>
	/// sets them itself.
	/// </summary>
	/// <param name="herc">The HERC.</param>
	/// <param name="slot">The HERC's slot.</param>
	/// <param name="remaining">The remaining build stage, as <see cref="Es1HercDiagrams.Build"/> takes it.</param>
	public IEnumerable<Es1ShellWait> DrawInBay(Es1HercRecord herc, short slot, short remaining) {
		_ = remaining;
		var diagram = Hangar is { } hangar ? Diagrams.Of(hangar, slot, herc) : null;
		if (Es1HercDiagrams.RefreshWeaponArt && !_data.Build.IsExpansion) {
			Diagrams.RefreshMountPictures(herc);
		}

		_inBay = (herc, slot);
		_drawnSquashed = Es1HercSquash.On;
		diagram?.Body.Draw(_surface);
		Diagrams.DrawDamageMarks(herc, _surface);
		foreach (var wait in Run(Handle(1))) {
			yield return wait;
		}

		Diagrams.DrawMounts(herc, _surface);
		foreach (var wait in Run(Handle(0)).Concat(Run(Handle(2)))) {
			yield return wait;
		}
	}

	/// <summary>
	/// <c>Herc_EraseFromBay</c> (<c>000241cd</c>): the mounts erased
	/// (<see cref="Es1HercDiagrams.EraseMounts"/>) and the body. With <c>Shell_LowMemory</c> set it then frees the
	/// diagram, which this engine never does.
	/// </summary>
	/// <param name="herc">The HERC.</param>
	/// <param name="slot">The HERC's slot.</param>
	public void EraseFromBay(Es1HercRecord herc, short slot) {
		var diagram = Hangar is { } hangar ? Diagrams.Of(hangar, slot, herc) : null;
		Diagrams.EraseMounts(herc, _surface);
		diagram?.Body.Erase(_surface);
		_inBay = null;
	}

	/// <summary>The HERC <see cref="DrawInBay"/> last drew and its slot, until <see cref="EraseFromBay"/> takes it out. <b>This engine's own.</b></summary>
	private (Es1HercRecord Herc, short Slot)? _inBay;

	/// <summary>Whether <see cref="Es1HercSquash.On"/> was set when the HERC in the bay was drawn. <b>This engine's own.</b></summary>
	private bool _drawnSquashed;

	/// <summary>
	/// The HERC in the bay drawn again when <see cref="Es1HercSquash.On"/> has changed since it was drawn, so the tweak
	/// shows at once: its mounts and body erased, then its body, damage marks and mounts drawn, without the run of
	/// script 1 that <see cref="DrawInBay"/> puts between them. Nothing on a backdrop outside group 4000, which keeps the
	/// HERC drawn before it on a page since replaced, or while the message box is up over the bay. <b>This engine's
	/// own</b>; the shell's frame loop runs it once a pass, and draws the menu's window again after a redraw, since the
	/// HERC is drawn under it and reaches into it (<see cref="Es1ShellScreens.RedrawMenuWindow"/>).
	/// </summary>
	/// <param name="messageBoxUp">Whether the message box is up.</param>
	/// <returns>Whether the HERC was drawn again.</returns>
	public bool RedrawForSquash(bool messageBoxUp) {
		bool on = Es1HercSquash.On;
		if (on == _drawnSquashed || _inBay is not var (herc, slot) || Hangar is not { } hangar
				|| _backdropId() / 1000 * 1000 != 4000 || messageBoxUp) {
			return false;
		}

		_drawnSquashed = on;
		var diagram = Diagrams.Of(hangar, slot, herc);
		Diagrams.EraseMounts(herc, _surface);
		diagram.Body.Erase(_surface);
		diagram.Body.Draw(_surface);
		Diagrams.DrawDamageMarks(herc, _surface);
		Diagrams.DrawMounts(herc, _surface);
		return true;
	}

	/// <summary><c>Hangar_LeaveSelectedHerc</c> (<c>000295e7</c>): the selected HERC, when there is one, taken out of the bay (<see cref="EraseFromBay"/>).</summary>
	public void LeaveSelectedHerc() {
		if (Hangar is { } hangar && hangar.HercIn(hangar.SelectedSlot) is { } herc) {
			EraseFromBay(herc, hangar.SelectedSlot);
		}
	}

	/// <summary>
	/// <c>Hangar_ShowSelectedHerc</c> (<c>000294d8</c>): for a selected slot other than −1, group scripts 0, 1 and 2 moved
	/// to the pages <see cref="FirstPages"/>[slot] + 1, <see cref="SecondPages"/>[slot] + 1 and slot mod 8 + 1
	/// (<c>Ttm_SetPage</c>), and the slot's HERC, when there is one, drawn into the bay (<see cref="DrawInBay"/>) with the
	/// marked slot's word for the marked slot and 0 for any other; then the scripts run (<see cref="RunScripts"/>). Retail
	/// reads the page words of a slot past the eight, or the expansion's nine, unchecked; such a slot reads page 1 here, an
	/// engine guard.
	/// <para>The expansion's (<c>ES1XGO 00028140</c>) reads its nine page words, and sets script 2's page to the slot mod
	/// <see cref="Es1Hangar.HercCount"/> + 1 in <c>Shell_Mode</c> 0 and to the slot + 1 in any other, so a career's ninth
	/// slot shows bay page 9 (docs/es1/formats/herc-diagrams.md#the-expansions-resource-file). Retail divides by a HERC count
	/// of 0 unchecked, a fault; such a count takes the slot + 1 here, an engine guard.</para>
	/// </summary>
	public IEnumerable<Es1ShellWait> ShowSelectedHerc() {
		if (Hangar is { } hangar && hangar.SelectedSlot != -1) {
			short slot = hangar.SelectedSlot;
			var scripts = _scripts();
			bool kept = slot >= 0 && slot < PageSlotCount;
			scripts?.SetPage((short)((kept ? FirstPages[slot] : 0) + 1), Handle(0));
			scripts?.SetPage((short)((kept ? SecondPages[slot] : 0) + 1), Handle(1));
			scripts?.SetPage((short)(BayPage(hangar, slot) + 1), Handle(2));
			if (hangar.HercIn(slot) is { } herc) {
				foreach (var wait in DrawInBay(herc, slot, slot == hangar.MarkedSlot ? hangar.MarkedSlotWord : (short)0)) {
					yield return wait;
				}
			}
		}

		foreach (var wait in RunScripts()) {
			yield return wait;
		}
	}

	/// <summary>
	/// The page, less 1, <see cref="ShowSelectedHerc"/> sets group script 2 to: the slot mod 8 in the base game; in the
	/// expansion the slot mod <see cref="Es1Hangar.HercCount"/> in <c>Shell_Mode</c> 0 and the slot in any other.
	/// </summary>
	/// <param name="hangar">The hangar.</param>
	/// <param name="slot">The selected slot.</param>
	private short BayPage(Es1Hangar hangar, short slot) {
		if (!_data.Build.IsExpansion) {
			return (short)(slot % 8);
		}

		return _mission.Mode == 0 && hangar.HercCount != 0 ? (short)(slot % hangar.HercCount) : slot;
	}

	/// <summary>
	/// <c>Hangar_ScrapSelectedHerc</c> (<c>0002a046</c>) (docs/es1/shell/between-missions.md#lost-squadmates): nothing
	/// unless the selected slot holds a HERC. The marked slot's HERC is scrapped
	/// (<see cref="Es1CareerAfterMission.ScrapToSalvage"/>) with <see cref="Es1Hangar.Dword"/> × 1000 and any other with
	/// 0, its frame's value; the HERC is taken out of the bay (<see cref="LeaveSelectedHerc"/>); for any other slot the slot
	/// of the pilot <see cref="Es1CareerRecord.FindPilotBySlot"/> finds for it is set to −1; the HERC is destroyed
	/// (<c>Herc_Dtor</c> (<c>000232a4</c>)(HERC, 3), which frees its diagram, <see cref="Es1HercDiagrams.Destroy"/>), the
	/// slot emptied and the HERC count down 1. Then, for the marked slot, <see cref="Es1Hangar.MarkedSlotWord"/> and
	/// <see cref="Es1Hangar.Dword"/> are set to 0 and the slot given its scripts (<see cref="AssignSlotScripts"/>(slot, 1)),
	/// the marked slot keeping its number and the selection staying on it; for any other the selection steps on
	/// (<see cref="Es1Hangar.NextHercSlot"/>). Both close with the screen wiped to color 0
	/// (<see cref="Es1ScreenBlinds.Clear"/>(8, 0)) and the selection shown (<see cref="ShowSelectedHerc"/>). Retail reads
	/// <c>CareerRecord_Current</c> with no test; with no record no pilot is changed here, an engine guard.
	/// </summary>
	public IEnumerable<Es1ShellWait> ScrapSelectedHerc() {
		if (Hangar is not { } hangar || hangar.HercIn(hangar.SelectedSlot) is not { } herc) {
			yield break;
		}

		short slot = hangar.SelectedSlot;
		bool marked = slot == hangar.MarkedSlot;
		new Es1CareerAfterMission(_mission, _data).ScrapToSalvage(herc, marked ? hangar.Dword * 1000 : 0);
		LeaveSelectedHerc();
		if (!marked && _mission.CurrentRecord is { } record && record.FindPilotBySlot(slot) is var entry and not -1) {
			record.Pilots[entry].Slot = -1;
		}

		_data.HercDiagrams.Destroy(herc);
		hangar.Slots[slot] = null;
		hangar.HercCount--;
		if (marked) {
			hangar.MarkedSlotWord = 0;
			hangar.Dword = 0;
			AssignSlotScripts(slot, 1);
		} else {
			hangar.NextHercSlot();
		}

		foreach (var wait in _blinds.Clear(8, 0)) {
			yield return wait;
		}

		foreach (var wait in ShowSelectedHerc()) {
			yield return wait;
		}
	}

	/// <summary>
	/// <c>Hangar_BuildIntoSelected</c> (<c>00029d68</c>, the expansion's <c>ES1XGO 00028928</c>)
	/// (docs/es1/shell/repair-and-build.md#build--screen-2000), nothing for a selected slot of −1:
	/// <see cref="Es1Hangar.MarkedSlotWord"/> set to the choice's word of <c>Chassis_BuildMissions</c>
	/// (<see cref="Es1ChassisTables.BuildMissions"/>) and <see cref="Es1Hangar.Dword"/> to its price in tons
	/// (<see cref="Es1ChassisTables.Prices"/>); a HERC of the choice's chassis (<see cref="Es1ChassisTables.BuildNumbers"/>,
	/// the choice itself in the base game) with every mount empty (<c>Herc_Ctor</c> (<c>00022f5e</c>)(0, chassis),
	/// <see cref="Es1HercRecord.Create(short, short)"/> with the chassis' entry's mount count) stored in the selected slot
	/// over whatever it held; the price × 1000 taken from <c>Career_Salvage</c>; its diagram built
	/// (<see cref="Es1HercDiagrams.Build"/>(HERC, the word)) unless <c>Shell_LowMemory</c> is set, which this engine does
	/// not set; and the HERC count up 1. Retail reads the tables and stores the slot with no bounds test; a choice outside
	/// the tables or a slot outside the array builds nothing here, engine guards.
	/// </summary>
	/// <param name="choice">BUILD's choice, <c>Fabrication_Chassis</c>.</param>
	public void BuildIntoSelected(short choice) {
		if (Hangar is not { } hangar || hangar.SelectedSlot == -1) {
			return;
		}

		short slot = hangar.SelectedSlot;
		var tables = _data.ChassisTables;
		if (choice < 0 || choice >= tables.BuildNumbers.Count || slot >= hangar.Slots.Length || slot < 0) {
			return;
		}

		short chassis = tables.BuildNumbers[choice];
		hangar.MarkedSlotWord = tables.BuildMissions[choice];
		hangar.Dword = tables.Prices[choice];
		var herc = Es1HercRecord.Create(chassis, _data.HercDiagrams.Art.MountCount(chassis));
		hangar.Slots[slot] = herc;
		_mission.Roster.Salvage -= hangar.Dword * 1000;
		_data.HercDiagrams.Build(herc, hangar.MarkedSlotWord);
		hangar.HercCount++;
	}

	/// <summary>
	/// <c>Hangar_ShowSlot</c> (<c>00029651</c>) (docs/es1/shell/hangar.md#showing-a-bay): the
	/// selected HERC taken out (<see cref="LeaveSelectedHerc"/>); the marked slot −1 when it is the selected slot and that
	/// holds no HERC; for slot −1 the first empty slot (<see cref="Es1Hangar.FindFreeSlot"/>), and with none the selection
	/// stepped to a HERC no pilot holds (<see cref="Es1Hangar.NextUnpilotedHercSlot"/>) and taken; the slot selected and
	/// shown (<see cref="ShowSelectedHerc"/>); then no mount selected (<see cref="SelectMount"/>(−1)). With no hangar
	/// nothing is shown here, an engine guard.
	/// </summary>
	/// <param name="slot">The slot shown, or −1 for the first empty one.</param>
	public IEnumerable<Es1ShellWait> ShowSlot(short slot) {
		if (Hangar is not { } hangar) {
			yield break;
		}

		LeaveSelectedHerc();
		if (hangar.SelectedSlot == hangar.MarkedSlot && hangar.HercIn(hangar.SelectedSlot) == null) {
			hangar.MarkedSlot = -1;
		}

		if (slot == -1) {
			slot = hangar.FindFreeSlot();
		}

		if (slot == -1) {
			if (_mission.CurrentRecord is { } record) {
				hangar.NextUnpilotedHercSlot(record);
			}

			slot = hangar.SelectedSlot;
		}

		hangar.SelectedSlot = slot;
		foreach (var wait in ShowSelectedHerc()) {
			yield return wait;
		}

		SelectMount(-1);
	}

	/// <summary>
	/// <c>Shell_DrawScreen</c>'s HERC diagram (docs/es1/shell/menus.md#drawing-a-screen): for a new backdrop 4000
	/// (newBackdrop), <see cref="PlayAllScripts"/> and the player's slot shown
	/// (<see cref="ShowSlot"/>); on screens 1700 and 1710 with no new backdrop the same slot shown, between
	/// <c>Screen_BlindsClear</c>(8, 0, 1) and <c>Screen_BlindsCopy</c>(8, the visible page, the draw page, 1) when the
	/// record's current pilot <c>+0x12</c> is not its player entry <c>+0xe</c> and the message box is not up
	/// (messageBoxUp); then, either way, the player's entry made the current pilot
	/// (<see cref="Es1CareerRecord.SelectPilot"/>). With no record nothing is drawn here, an engine guard.
	/// </summary>
	/// <param name="newBackdrop">Whether the backdrop is new.</param>
	/// <param name="messageBoxUp">Whether the message box is up.</param>
	public IEnumerable<Es1ShellWait> ShowPlayerBay(bool newBackdrop, bool messageBoxUp) {
		if (newBackdrop) {
			foreach (var wait in PlayAllScripts()) {
				yield return wait;
			}
		}

		if (_mission.CurrentRecord is not { } record) {
			yield break;
		}

		bool blinds = !newBackdrop && record.CurrentPilot != record.PlayerEntry && !messageBoxUp;
		if (blinds) {
			foreach (var wait in _blinds.Clear(8, 0)) {
				yield return wait;
			}
		}

		foreach (var wait in ShowSlot(PlayerSlot(record))) {
			yield return wait;
		}

		if (blinds) {
			var display = _surface.Display;
			foreach (var wait in _blinds.Copy(8, display.VisiblePage, display.DrawPage)) {
				yield return wait;
			}
		}

		if (Hangar is { } hangar) {
			record.SelectPilot(record.PlayerEntry, hangar);
		}
	}

	/// <summary>
	/// <c>Hangar_SelectNext</c> (<c>0002986f</c>) (docs/es1/shell/repair-and-build.md#the-hangars-selection):
	/// the selected HERC taken out; by mode, 0 <see cref="Es1Hangar.NextHercSlot"/>, 1 <see cref="Es1CareerRecord.NextPilot"/>
	/// of the roster's current record, 2 <see cref="Es1Hangar.NextUnpilotedHercSlot"/>, 3
	/// <see cref="Es1Hangar.SelectMarkedSlot"/> and, with a marked slot then, <see cref="AssignSlotScripts"/>(it, 1); then the
	/// screen wiped to color 0 (<see cref="Es1ScreenBlinds.Clear"/>(8, 0)), the new HERC shown
	/// (<see cref="ShowSelectedHerc"/>), no mount selected and the picture wiped in (<see cref="Es1ScreenBlinds.Copy"/>(8,
	/// the visible page, the draw page)).
	/// </summary>
	/// <param name="mode">The selection mode: 0 the next HERC, 1 the next pilot, 2 the next unpiloted HERC, 3 the marked slot.</param>
	public IEnumerable<Es1ShellWait> SelectNext(short mode) {
		LeaveSelectedHerc();
		if (Hangar is { } hangar) {
			switch (mode) {
				case 0:
					hangar.NextHercSlot();
					break;
				case 1:
					_mission.Roster.CurrentRecord.NextPilot(hangar);
					break;
				case 2:
					if (_mission.CurrentRecord is { } record) {
						hangar.NextUnpilotedHercSlot(record);
					}

					break;
				case 3:
					hangar.SelectMarkedSlot();
					if (hangar.MarkedSlot != -1) {
						AssignSlotScripts(hangar.MarkedSlot, 1);
					}

					break;
			}
		}

		foreach (var wait in WipeToSelected()) {
			yield return wait;
		}
	}

	/// <summary>
	/// <c>Hangar_SelectPrev</c> (<c>00029946</c>): <see cref="SelectNext"/> stepping back for modes 0
	/// to 2 (<see cref="Es1Hangar.PrevHercSlot"/>, <see cref="Es1CareerRecord.PrevPilot"/> of the roster's current record,
	/// <see cref="Es1Hangar.PrevUnpilotedHercSlot"/>), with no mode 3, and wiping and showing only when the selected slot
	/// is then not −1.
	/// </summary>
	/// <param name="mode">The selection mode, 0 to 2, as for <see cref="SelectNext"/>.</param>
	public IEnumerable<Es1ShellWait> SelectPrev(short mode) {
		LeaveSelectedHerc();
		if (Hangar is not { } hangar) {
			yield break;
		}

		switch (mode) {
			case 0:
				hangar.PrevHercSlot();
				break;
			case 1:
				_mission.Roster.CurrentRecord.PrevPilot(hangar);
				break;
			case 2:
				if (_mission.CurrentRecord is { } record) {
					hangar.PrevUnpilotedHercSlot(record);
				}

				break;
		}

		if (hangar.SelectedSlot != -1) {
			foreach (var wait in WipeToSelected()) {
				yield return wait;
			}
		}
	}

	/// <summary><c>Hangar_SelectNext</c>'s and <c>Hangar_SelectPrev</c>'s close: the wipe out, the HERC shown, no mount selected, the wipe in.</summary>
	private IEnumerable<Es1ShellWait> WipeToSelected() {
		foreach (var wait in _blinds.Clear(8, 0)) {
			yield return wait;
		}

		foreach (var wait in ShowSelectedHerc()) {
			yield return wait;
		}

		SelectMount(-1);
		var display = _surface.Display;
		foreach (var wait in _blinds.Copy(8, display.VisiblePage, display.DrawPage)) {
			yield return wait;
		}
	}

	/// <summary>
	/// <c>Hangar_SelectMount</c> (<c>00029a14</c>): on the selected HERC, when there is one,
	/// <see cref="Es1HercDiagrams.HighlightMount"/>(HERC, mount).
	/// </summary>
	/// <param name="mount">The mount, or −1 for none.</param>
	public void SelectMount(short mount) {
		if (SelectedHerc is { } herc && SelectedDiagram != null) {
			Diagrams.HighlightMount(herc, mount, _surface);
		}
	}

	/// <summary><c>Hangar_NextMount</c> (<c>00029a52</c>): on the selected HERC, when there is one, <see cref="Es1HercDiagrams.HighlightNextMount"/>.</summary>
	public void NextMount() {
		if (SelectedHerc is { } herc && SelectedDiagram != null) {
			Diagrams.HighlightNextMount(herc, _surface);
		}
	}

	/// <summary><c>Hangar_PrevMount</c> (<c>00029a87</c>): on the selected HERC, when there is one, <see cref="Es1HercDiagrams.HighlightPreviousMount"/>.</summary>
	public void PrevMount() {
		if (SelectedHerc is { } herc && SelectedDiagram != null) {
			Diagrams.HighlightPreviousMount(herc, _surface);
		}
	}

	/// <summary><c>Hangar_ClearSelectedMount</c> (<c>0002961c</c>): on the selected HERC, when there is one, <see cref="Es1HercDiagrams.HideMountHighlight"/>.</summary>
	public void ClearSelectedMount() {
		if (SelectedHerc is { } herc && SelectedDiagram != null) {
			Diagrams.HideMountHighlight(herc, _surface);
		}
	}

	/// <summary>The condition an empty mount's unit counts as when <see cref="FitWeapon"/> fits 17, 100.</summary>
	private const short EmptyMountUnit = 100;

	/// <summary>
	/// <c>Hangar_FitWeapon</c> (<c>00029abc</c>) (docs/es1/shell/arming.md#fitting-a-weapon), on
	/// the selected HERC's current mount and the stock <c>[000aad62]</c>, the roster's stock 0: nothing when the mount
	/// carries the weapon already; the incoming unit 100 for 17 and otherwise <see cref="Es1WeaponStock.Take"/> of the
	/// weapon's stack, nothing when that is −1; the mounts erased; unless the mount was empty, its condition
	/// (<see cref="Es1HercDiagrams.CurrentMountStatus"/>) pushed onto the old weapon's stack
	/// (<see cref="Es1WeaponStock.Add"/>); the mount's condition set to the unit and its weapon to the weapon
	/// (<see cref="Es1HercDiagrams.SetCurrentMountWeapon"/>, which makes it 17 for a unit of 0); the mounts drawn. Retail
	/// reads the selected slot's HERC before testing it and pops the unit before it finds the slot empty; with no HERC
	/// nothing is done here, an engine guard.
	/// </summary>
	/// <param name="weapon">The weapon fitted.</param>
	public void FitWeapon(short weapon) {
		if (SelectedHerc is not { } herc || SelectedDiagram == null) {
			return;
		}

		short current = Diagrams.CurrentMountWeapon(herc);
		if (current == weapon) {
			return;
		}

		var stock = _mission.Roster.Stocks[0];
		short unit = weapon == Es1HercArt.EmptyMount ? EmptyMountUnit : stock.Take(weapon);
		if (unit == -1) {
			return;
		}

		Diagrams.EraseMounts(herc, _surface);
		if (current != Es1HercArt.EmptyMount) {
			stock.Add(current, Diagrams.CurrentMountStatus(herc));
		}

		Diagrams.SetCurrentMountStatus(herc, unit);
		Diagrams.SetCurrentMountWeapon(herc, weapon);
		Diagrams.DrawMounts(herc, _surface);
	}

	/// <summary>The entry of the file-name table <c>0009afb8</c> that names <c>car\sm_play.mec</c>.</summary>
	private const int SavedHangarEntry = 10;

	/// <summary>
	/// <c>Hangar_ReloadSelectedLoadout</c> (<c>00028ec9</c>) (docs/es1/shell/repair-and-build.md#the-hangars-selection):
	/// nothing in <c>Shell_Mode</c> 1; otherwise the file-name table's entry 10, <c>car\sm_play.mec</c>, through
	/// <c>Path_ApplyAltDrive</c>, opened as a <c>FileRStream</c> and read with <see cref="RefitSelectedFrom"/>.
	/// <c>es2_xref.py</c> finds no caller (repair-and-build.md's Open). Retail reads a file that does not open from the
	/// failed stream; with no table, no entry or a file that does not read nothing is done here, an engine guard. The
	/// expansion's (<c>ES1XGO 00027b98</c>) puts the entry in the battle set's folder
	/// (<see cref="Es1ShellData.BattleSetFileName"/>).
	/// </summary>
	public void ReloadSelectedLoadout() {
		if (_mission.Mode == 1 || _data.BattleSetFileName(SavedHangarEntry) is not { } name) {
			return;
		}

		string path = Es1ShellData.InstallPath(_mission.InstallRoot, name);
		if (File.Exists(path) && new Es1HercListTransformer().Parse(File.ReadAllBytes(path)) is { } list) {
			RefitSelectedFrom(list);
		}
	}

	/// <summary>
	/// <c>HercList_RefitSelectedFromStream</c> (<c>00028f16</c>)(stream), over the HERC list the stream holds: for every
	/// HERC whose slot is <c>Hangar_SelectedSlot</c>, read as it stands in the file into a HERC of its own, each mount below
	/// its count selected (<see cref="SelectMount"/>) and given that HERC's weapon (<c>Herc_MountWeapon</c>,
	/// <see cref="FitWeapon"/>); the other HERCs are passed over.
	/// </summary>
	public void RefitSelectedFrom(Es1HercList list) {
		if (Hangar is not { } hangar) {
			return;
		}

		foreach (var entry in list.Hercs) {
			if (entry.Slot != hangar.SelectedSlot) {
				continue;
			}

			for (short mount = 0; mount < entry.Herc.Weapons.Length; mount++) {
				SelectMount(mount);
				FitWeapon(entry.Herc.Weapons[mount]);
			}
		}
	}
}
