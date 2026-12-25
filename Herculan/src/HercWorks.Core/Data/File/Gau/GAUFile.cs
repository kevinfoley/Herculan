using HercWorks.Core.Data.Struct;
using HercWorks.Vol;

namespace HercWorks.Core.Data.File.Gau;

/// <summary>
/// <c>SIMVOL0\GAU\&lt;herc&gt;.GAU</c> — one HERC's cockpit widget layout, a fixed 1700-byte
/// (<c>0x6a4</c>) record of rects in the 320-wide HUD space. A rect is four <c>int32</c>s
/// <c>X1,Y1,X2,Y2</c> (top-left, bottom-right), which
/// <see cref="Io.Transform.Dbsim.GauFileTransformer"/> converts to each widget's Origin/Size. What each
/// block holds and which widget reads it: docs/retail/formats/gau-cockpit-layout.md#block-map.
///
/// <para>The properties by content offset; the bytes between them are zero in every retail file unless a remainder keeps them:</para>
/// <list type="bullet">
/// <item>0 <see cref="HudOrigin"/>, 8 <see cref="HudScreenSize"/>, 16 <see cref="WeaponListTotal"/>, 20 <see cref="Weapons"/></item>
/// <item>484 <see cref="ChainButton"/>, 500 <see cref="LinkButton"/>, 516 <see cref="AutoTrackButton"/>, 564 <see cref="EnergyMeter"/></item>
/// <item>616 <see cref="ShieldDisplay"/>; RAZOR's cockpit has an altimeter here instead</item>
/// <item>696 <see cref="RemainderBeforeMfdPanel"/>, 952 <see cref="MfdPanel"/></item>
/// <item>1016 <see cref="Throttle"/>, 1064 <see cref="RemainderBeforeHeadingTape"/>, which holds <see cref="GunsightComplex"/> at 1088</item>
/// <item>1104 <see cref="HeadingTape"/>, 1120 <see cref="RemainderBeforeReticle"/>, 1136 <see cref="Reticle"/></item>
/// <item>1144 <see cref="Remainder"/>, which holds <see cref="GunsightArea"/> at 1148, <see cref="AutoTrackLegend"/> at 1164,
/// <see cref="HudScanner"/> at 1196, <see cref="PilotMessagePort"/> at 1668 and <see cref="MessageTicker"/> at 1684</item>
/// </list>
///
/// <para>The three remainders are written back verbatim. The widgets surfaced from inside them are copies: editing one does
/// not change what is written.</para>
/// </summary>
public class GAUFile {
	public PixelPoint HudOrigin { get; set; }
	public PixelSize HudScreenSize { get; set; }

	public int WeaponListTotal { get; set; }
	public HWeaponPanelItem[]? Weapons { get; set; }

	public HButtonBasic? ChainButton { get; set; }
	public HButtonBasic? LinkButton { get; set; }
	public HButtonBasic? AutoTrackButton { get; set; }
	public HMeter? EnergyMeter { get; set; }
	public HShieldDisplay? ShieldDisplay { get; set; }

	/// <summary>Content offsets 696-951, kept raw — see the class doc comment.</summary>
	public byte[]? RemainderBeforeMfdPanel { get; set; }

	public HMfdPanel? MfdPanel { get; set; }

	public HThrottle? Throttle { get; set; }

	/// <summary>Content offsets 1064-1103, kept raw — see the class doc comment.</summary>
	public byte[]? RemainderBeforeHeadingTape { get; set; }

	/// <summary>
	/// The gunsight complex's own rect at content offset 1088 - see <see cref="HGunsightComplex"/>. Surfaced from
	/// <see cref="RemainderBeforeHeadingTape"/>, which still carries the same bytes and is what the write path emits.
	/// </summary>
	public HGunsightComplex? GunsightComplex { get; set; }

	public HHeadingTape? HeadingTape { get; set; }

	/// <summary>Content offsets 1120-1135, kept raw — see the class doc comment.</summary>
	public byte[]? RemainderBeforeReticle { get; set; }

	public HReticle? Reticle { get; set; }

	/// <summary>Content offset 1144 to the end of the file, kept raw — see the class doc comment.</summary>
	public byte[]? Remainder { get; set; }

	/// <summary>
	/// The gunsight complex's target-indicator area at content offset 1148 - see
	/// <see cref="HGunsightArea"/>. Surfaced from <see cref="Remainder"/>, which still carries the
	/// same bytes and is what the write path emits.
	/// </summary>
	public HGunsightArea? GunsightArea { get; set; }

	/// <summary>
	/// The ATT legend's box at content offset 1164 - see <see cref="HAutoTrackLegend"/>. Surfaced from
	/// <see cref="Remainder"/> the same way <see cref="GunsightArea"/> is.
	/// </summary>
	public HAutoTrackLegend? AutoTrackLegend { get; set; }

	/// <summary>
	/// The floating scanner repeater's top-left at content offset 1196 - see
	/// <see cref="HHudScanner"/>. Surfaced from <see cref="Remainder"/> the same way
	/// <see cref="GunsightArea"/> is.
	/// </summary>
	public HHudScanner? HudScanner { get; set; }

	/// <summary>
	/// The pilot and squad channel's message box at content offset 1668 - see
	/// <see cref="HPilotMessagePort"/>. Surfaced from <see cref="Remainder"/> the same way
	/// <see cref="GunsightArea"/> is.
	/// </summary>
	public HPilotMessagePort? PilotMessagePort { get; set; }

	/// <summary>
	/// The cockpit message ticker's box at content offset 1684, the file's last field - see
	/// <see cref="HMessageTicker"/>. Surfaced from <see cref="Remainder"/> the same way
	/// <see cref="GunsightArea"/> is.
	/// </summary>
	public HMessageTicker? MessageTicker { get; set; }
}
