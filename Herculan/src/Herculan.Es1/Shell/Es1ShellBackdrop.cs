using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;
using Herculan.Es1.View;

namespace Herculan.Es1.Shell;

/// <summary>
/// <c>Shell_Backdrop</c> (<c>000a09a0</c>), the full-screen picture behind every menu, with its own palette and music,
/// one for each group of screens (docs/es1/shell/menus.md#the-backdrop).
/// </summary>
public sealed class Es1ShellBackdrop {
	/// <summary>The background page, <c>0007fccc</c>.</summary>
	public const int BackgroundPage = 2;

	/// <summary>The music track of each group, 1000 to 8000.</summary>
	private static readonly short[] GroupTracks = [1, 1, 3, 4, 3, 3, 1, 0];

	/// <summary>
	/// <c>CareerRecord_Current</c> (<see cref="Es1ShellMission.CurrentRecord"/>), handed over once the mission globals exist.
	/// With none, and in mode 0 before a single mission's record is made, the campaign reads as retail's zeroed records' 0.
	/// </summary>
	public Func<HercWorks.Core.Data.File.Dat.Shell.Es1CareerRecord?>? CurrentRecord { get; set; }

	/// <summary>The campaign word table (<see cref="Es1ShellData.CampaignWords"/>), handed over with <see cref="CurrentRecord"/>; none reads as 0.</summary>
	public Func<IReadOnlyList<short>>? CampaignWords { get; set; }

	/// <summary>
	/// The campaign word table's word at the current record's campaign (docs/es1/shell/menus.md#the-backdrop). Retail indexes
	/// the table with no bounds test; a campaign outside it reads 0 here, an engine guard.
	/// </summary>
	internal short CampaignWord => CurrentRecord?.Invoke()?.Campaign is { } campaign && CampaignWords?.Invoke() is { } words
		&& campaign >= 0 && campaign < words.Count
		? words[campaign]
		: (short)0;

	private readonly Es1VideoMemory _display;
	private readonly GameContent _content;
	private readonly Es1DirtyList _dirty;

	public Es1ShellBackdrop(Es1VideoMemory display, GameContent content, Es1DirtyList dirty) {
		_display = display;
		_content = content;
		_dirty = dirty;
	}

	/// <summary>The region's rect, inclusive; zero until a picture is set.</summary>
	public (int X0, int Y0, int X1, int Y1) Rect { get; private set; }

	/// <summary><c>ShellBackdrop_Picture</c> (<c>000aa7ac</c>).</summary>
	public DynamixBitmap? Picture { get; private set; }

	/// <summary>
	/// The palette <c>0007fcd0</c>, which <c>Shell_PresentFrame</c> uploads while <see cref="PaletteDue"/> is set: the
	/// backdrop's, or the one a script's palette command left (<see cref="Ttm.Es1TtmManager.PresentPalette"/>), which
	/// <c>Shell_PlayTtm</c> clears.
	/// </summary>
	public DynamixPalette? Palette { get; set; }

	/// <summary>The byte <c>0007fcd4</c>: <see cref="Palette"/> is to be uploaded.</summary>
	public bool PaletteDue { get; set; }

	/// <summary><c>Shell_MusicTrack</c> (<c>00081938</c>), −1 in the image; <see cref="Show"/> and <c>Shell_HandleMessage</c> set it.</summary>
	public short MusicTrack { get; set; } = -1;

	/// <summary>The word <c>00081936</c>, the track last asked for, −1 in the image.</summary>
	public short LastTrack { get; private set; } = -1;

	/// <summary>The byte <c>0007fcd5</c>: the next frame starts <see cref="MusicTrack"/>.</summary>
	public bool MusicDue { get; set; }

	/// <summary><c>ShellBackdrop_Show</c> (<c>000395a0</c>) (docs/es1/shell/menus.md#the-backdrop).</summary>
	/// <param name="group">The group.</param>
	public void Show(short group) {
		MusicTrack = GroupTracks[group / 1000 - 1];
		if (MusicTrack != LastTrack) {
			MusicDue = true;
			LastTrack = MusicTrack;
		}

		Picture = null;
		LoadPalette(group);
		string name = $"REGN{group}.DBM";
		var picture = _content.Read("res32", name) is { } bytes ? new DynamixBitmapTransformer().Parse(bytes) : null;
		if (picture == null) {
			Console.Error.WriteLine($"res32\\{name} is missing or unreadable: the backdrop is not drawn.");
		}

		Picture = picture;
		SetPicture(0, 0, picture);
		OpenGroupTtms(group);
		if (group == HangarGroup && AssignHangarScripts?.Invoke() is { } waits) {
			// HangarBay_AssignScripts (000122e0). Show is no iterator; a fade's retrace waits in its script runs are passed
			// over, as Es1TtmPlayer.Run passes them, an engine reading.
			foreach (var _ in waits) {
			}
		}
	}

	/// <summary>The service bay's group, whose show gives the scripts their bays.</summary>
	public const short HangarGroup = 4000;

	/// <summary>
	/// <c>HangarBay_AssignScripts</c> (<see cref="Hangar.Es1HangarBay.AssignScripts"/>), which <see cref="Show"/> runs for
	/// <see cref="HangarGroup"/>; set by the screens once the bay exists, none before.
	/// </summary>
	public Func<IEnumerable<Es1ShellWait>>? AssignHangarScripts { get; set; }

	/// <summary>The shell's scripts (<see cref="Es1ShellScreens.Scripts"/>), which the group's scripts open in; none before the first screen.</summary>
	public Func<Ttm.Es1TtmManager?>? Scripts { get; set; }

	/// <summary><c>TtmLists_Load</c>'s lists (<see cref="Es1ShellScreens.TtmLists"/>), the array at <c>0007e710</c>.</summary>
	public Func<HercWorks.Core.Data.File.Dat.Shell.Es1NameList[]?>? TtmLists { get; set; }

	/// <summary>
	/// <c>ShellBackdrop_GroupTtms</c> (<c>0007e718</c>), the entries of the group's scripts
	/// (docs/es1/shell/menus.md#the-backdrop). The message box hides entries 3 and 6 while some of its kinds are up
	/// (<see cref="MessageBox.Es1MessageBox"/>), and the bay gives the entries their slots (<see cref="Hangar.Es1HangarBay"/>).
	/// </summary>
	public Es1TtmEntry[]? GroupTtms { get; private set; }

	/// <summary><c>ShellBackdrop_GroupTtmList</c> (<c>0007e716</c>), −1 in the image: the list of <c>cfg\tm_files.dat</c> the group's scripts came from.</summary>
	public short GroupTtmList { get; private set; } = -1;

	/// <summary>
	/// <c>ShellBackdrop_OpenGroupTtms</c> (<c>00011f19</c>) (docs/es1/shell/menus.md#the-backdrop). Retail indexes the lists
	/// with no bounds test; a group past them opens none here, an engine guard.
	/// </summary>
	/// <param name="group">The backdrop group.</param>
	private void OpenGroupTtms(short group) {
		var scripts = Scripts?.Invoke();
		if (GroupTtms is { } entries) {
			foreach (var entry in entries) {
				if (entry.Handle != Ttm.Es1TtmManager.NoHandle) {
					scripts?.Close(entry.Handle);
					entry.Handle = Ttm.Es1TtmManager.NoHandle;
				}

				entry.Slot = Es1TtmEntry.NoSlot;
			}

			GroupTtms = null;
		}

		GroupTtmList = (short)(group / 1000 - 1);
		if (TtmLists?.Invoke() is not { Length: > 0 } lists || GroupTtmList < 0 || GroupTtmList >= lists.Length) {
			return;
		}

		string[] names = lists[GroupTtmList].Names;
		if (names.Length == 0) {
			return;
		}

		GroupTtms = names.Select(name => new Es1TtmEntry {
			Handle = scripts?.Open(Ttm.Es1TtmPlayer.Playing, 0, null, name) ?? Ttm.Es1TtmManager.NoHandle,
		}).ToArray();
	}

	/// <summary>
	/// <c>ShellBackdrop_LoadPalette</c> (<c>0003950a</c>, the expansion's <c>ES1XGO 00036718</c>)
	/// (docs/es1/shell/menus.md#the-backdrop). Group 3000's palette is 3000 plus <see cref="CampaignWord"/>.
	/// </summary>
	/// <param name="group">The group.</param>
	public void LoadPalette(short group) {
		Palette = null;
		string name = $"REGN{(group == 3000 ? group + CampaignWord : group)}.DPL";
		Palette = _content.Read("res32", name) is { } bytes ? new DynamixPaletteTransformer().Parse(bytes) : null;
		if (Palette == null) {
			Console.Error.WriteLine($"res32\\{name} is missing or unreadable: the palette is not changed.");
		}

		PaletteDue = true;
	}

	/// <summary>
	/// <c>ShellBackdrop_SetPicture</c> (<c>00021334</c>): the bitmap drawn on the background page and the rect set to it; with
	/// none, the rect's right zeroed.
	/// </summary>
	/// <param name="x">The picture's x.</param>
	/// <param name="y">The picture's y.</param>
	/// <param name="bitmap">The picture, or null.</param>
	public void SetPicture(int x, int y, DynamixBitmap? bitmap) {
		if (bitmap == null) {
			Rect = (x, y, 0, Rect.Y1);
			return;
		}

		int kept = _display.DrawPage;
		_display.DrawPage = BackgroundPage;
		// Bitmap_Blit with flags 0 at (0, 0), the one point ShellBackdrop_Show passes.
		_display.Blit(bitmap, mirrored: false);
		_display.DrawPage = kept;
		Rect = (x, y, x + bitmap.Cols - 1, y + bitmap.Rows - 1);
	}

	/// <summary>
	/// <c>ShellBackdrop_Draw</c> (<c>0002141c</c>): the rect copied from the background page, and a dirty box for it, which
	/// retail gives the rect's right and bottom as its width and height.
	/// </summary>
	public void Draw() {
		int kept = _display.SourcePage;
		_display.SourcePage = BackgroundPage;
		var (x0, y0, x1, y1) = Rect;
		_display.CopyRect(x0, y0, x1, y1, 0, 0);
		_display.SourcePage = kept;
		_dirty.Add(x0, y0, x1, y1, 0);
	}

	/// <summary>
	/// <c>Shell_BackdropForScreen</c> (<c>00040afa</c>): the screen's group, and <paramref name="current"/> for a screen not
	/// listed (docs/es1/shell/menus.md#the-backdrop).
	/// </summary>
	/// <param name="current">The current backdrop group.</param>
	/// <param name="screen">The screen number.</param>
	public short ForScreen(short current, short screen) => screen switch {
		1000 or 1200 or 1100 or 1310 or 1320 or 9999 => 1000,
		1490 => 7000,
		1499 => 3000,
		1500 or 1501 => 6000,
		1510 or 1520 => (short)(5000 + CampaignWord),
		1700 or 1710 or 1900 or 1800 or 1820 or 2000 or 1610 or 5555 => 4000,
		_ => current,
	};
}

/// <summary>
/// An entry of <see cref="Es1ShellBackdrop.GroupTtms"/> (docs/es1/shell/menus.md#the-backdrop): the script's handle and
/// the hangar slot it stands for (docs/es1/shell/hangar.md#the-service-bays-display).
/// </summary>
public sealed class Es1TtmEntry {
	/// <summary>The slot of an entry that shows nothing yet.</summary>
	public const short NoSlot = -99;

	/// <summary>The slot of an entry that always plays.</summary>
	public const short Always = 99;

	/// <summary>The script's handle, <see cref="Ttm.Es1TtmManager.NoHandle"/> for none.</summary>
	public byte Handle { get; set; } = Ttm.Es1TtmManager.NoHandle;

	/// <summary>The hangar slot.</summary>
	public short Slot { get; set; } = NoSlot;
}
