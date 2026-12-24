using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Content;

namespace Herculan.Es1.Shell.Menus;

/// <summary>
/// The bitmap arrays the menus' picture tiles, CREW and BUILD draw from, retail's statics
/// (docs/es1/shell/menu-controls.md#the-picture-tile, docs/es1/shell/hangar.md#the-screen,
/// docs/es1/shell/repair-and-build.md#build--screen-2000). The class is this engine's bundle of those globals, one per
/// menu context. A bank is a <c>.DBA</c>'s frames, none when the file does not read.
/// </summary>
public sealed class Es1MenuBanks {
	/// <summary>The kind-16 ids <see cref="ForControl"/> loads <c>res32\insignia.dba</c> for: CREW's insignia tile.</summary>
	private const short InsigniaTile = 1611;

	/// <summary>The kind-16 ids <see cref="ForControl"/> loads <see cref="Mechs"/> for: CREW's four HERC tiles.</summary>
	private const short FirstHercTile = 1615, LastHercTile = 1618;

	/// <summary>The id <see cref="ForControl"/> loads <c>res32\allweap.dba</c> for: ARMING's animation, 1803.</summary>
	private const short ArmingAnimation = 1803;

	/// <summary>The kind-16 ids <see cref="ForControl"/> loads <c>res32\check.dba</c> for: PREFERENCES' three tiles, 1914 to 1916.</summary>
	private const short FirstCheckTile = Es1RepairPrefsAlert.FirstTile, LastCheckTile = Es1RepairPrefsAlert.LastTile;

	private readonly GameContent _content;

	public Es1MenuBanks(GameContent content) {
		_content = content;
	}

	/// <summary>
	/// <c>000813d4</c>, the bank <see cref="ForControl"/> fills for 1611, 1803 and 1914 to 1916; each of those ids loads its
	/// file only while this is empty and otherwise gets what it holds.
	/// </summary>
	public IReadOnlyList<DynamixBitmap>? SharedBank { get; private set; }

	/// <summary><c>000813dc</c>, <c>res32\mechs.dba</c> once <see cref="ForControl"/> has loaded it.</summary>
	public IReadOnlyList<DynamixBitmap>? Mechs { get; private set; }

	/// <summary><c>CrewAssignMenu_Portraits</c> (<c>0007ebcc</c>), <c>res32\pilots.dba</c> from CREW's opening to its closing (<see cref="Es1CrewAssignMenu"/>).</summary>
	public IReadOnlyList<DynamixBitmap>? CrewPortraits { get; set; }

	/// <summary><c>CrewAssignMenu_Mesh</c> (<c>0007ebd0</c>), <c>res32\mesh.dba</c> from CREW's opening to its closing.</summary>
	public IReadOnlyList<DynamixBitmap>? CrewMesh { get; set; }

	/// <summary><c>Fabrication_ChassisArt</c> (<c>000ab20e</c>), <c>res32\blueherx.dba</c> from BUILD's opening to its closing (<see cref="Es1FabricationMenu"/>).</summary>
	public IReadOnlyList<DynamixBitmap>? ChassisArt { get; set; }

	/// <summary>
	/// <c>Resource_LoadBitmapArray</c> (<c>0004b7df</c>) of <c>res32\</c><paramref name="name"/>: the file's frames. A file
	/// that does not read gives none here; what retail's load returns then is dlg-menu-dialogs.md's Open.
	/// </summary>
	/// <param name="name">The file's name within <c>res32\</c>.</param>
	public IReadOnlyList<DynamixBitmap>? Load(string name) =>
		_content.Read("res32", name) is { } bytes ? new DynamixBitmapArrayTransformer().Parse(bytes)?.Images : null;

	/// <summary>
	/// <c>Menu_LoadControlBitmaps</c> (<c>00037827</c>): the bank of a picture tile's id, also taken by ARMING while memory is
	/// low (docs/es1/shell/menu-controls.md#the-picture-tile). Null for any other id.
	/// </summary>
	/// <param name="id">The id looked up.</param>
	public IReadOnlyList<DynamixBitmap>? ForControl(short id) {
		if (id == InsigniaTile) {
			return SharedBank ??= Load("INSIGNIA.DBA");
		}

		if (id == ArmingAnimation) {
			return SharedBank ??= Load("ALLWEAP.DBA");
		}

		if (id is >= FirstCheckTile and <= LastCheckTile) {
			return SharedBank ??= Load("CHECK.DBA");
		}

		if (id is >= FirstHercTile and <= LastHercTile) {
			return Mechs ??= Load("MECHS.DBA");
		}

		// The two other ids at 0008144c, 1321 (00037890, res32\controls.dba) and 1316 (000378b3, res32\bluebar.dba), each
		// load their file into 000813d4 as 1611's case does. Of the 39 .DLG files of SHELL0.VOL none has a kind-16 record
		// of either (1316 is PREFERENCES' list box, docs/es1/shell/options.md#opening-it), so those cases are unported and
		// the ids get none here.
		return null;
	}

	/// <summary>
	/// Whether <see cref="ForControl"/> gives a bank of its own for an id, the ids whose cases are ported.
	/// </summary>
	/// <param name="id">The id looked up.</param>
	public static bool HasBankFor(short id) =>
		id is InsigniaTile or ArmingAnimation || id is >= FirstHercTile and <= LastHercTile || id is >= FirstCheckTile and <= LastCheckTile;

	/// <summary>
	/// <c>Shell_FreeBitmapArraySlot</c> (<c>00037924</c>): whichever bank holds the array is cleared, and any other array
	/// left. So the first of the four HERC tiles destroyed frees <see cref="Mechs"/>. No id loads <c>000813d8</c>, which has
	/// no member here.
	/// </summary>
	/// <param name="bank">The bitmap bank freed.</param>
	public void Free(IReadOnlyList<DynamixBitmap>? bank) {
		if (bank == null) {
			return;
		}

		if (ReferenceEquals(SharedBank, bank)) {
			SharedBank = null;
		} else if (ReferenceEquals(Mechs, bank)) {
			Mechs = null;
		}
	}
}
