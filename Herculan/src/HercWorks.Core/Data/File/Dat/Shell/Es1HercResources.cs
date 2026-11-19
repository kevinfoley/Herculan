namespace HercWorks.Core.Data.File.Dat.Shell;

/// <summary>
/// FILE - the ES1 expansion's cfg\HERC_RES.DAT, in PSHELL0.VOL and PSHELL2.VOL: per chassis, the diagram's art banks,
/// table files, mount drawing order and body and building points, which the base game's shell holds as tables in its
/// image. Layout: docs/es1/formats/herc-diagrams.md#the-expansions-resource-file. Read by
/// <see cref="Io.Transform.Shell.Es1HercResourcesTransformer"/>.
/// </summary>
public class Es1HercResources {
	/// <summary>The bytes <c>Stream_ReadCString</c> reads a path into.</summary>
	public const int PathBufferLength = 0x14;

	public Es1HercResourceRecord[] Chassis { get; set; } = [];
}

/// <summary>One chassis' entry (docs/es1/formats/herc-diagrams.md#the-expansions-resource-file).</summary>
public class Es1HercResourceRecord {
	/// <summary>The chassis, as a HERC record's chassis field: 0 to 7, and 16 for the APOCALYPSE.</summary>
	public short Chassis { get; set; }

	/// <summary>The mounts in the order the diagram draws them; its length is the chassis' mount count.</summary>
	public short[] MountDrawOrder { get; set; } = [];

	/// <summary>The <c>WEP1</c> bank's path: the body and the weapons' pictures.</summary>
	public string WeaponBank { get; set; } = "";

	/// <summary>The <c>WEPD</c> bank's path: the damaged weapons' pictures.</summary>
	public string DamagedWeaponBank { get; set; } = "";

	/// <summary>The <c>OUTL</c> bank's path: the mount outlines.</summary>
	public string OutlineBank { get; set; } = "";

	/// <summary>The <c>DMG1</c> bank's path: the damage marks.</summary>
	public string DamageMarkBank { get; set; } = "";

	/// <summary>The <c>BILD</c> bank's path: the building pictures; empty for a chassis without one.</summary>
	public string BuildBank { get; set; } = "";

	/// <summary>The finished body's point, two <c>int32</c>.</summary>
	public int[] BodyPoint { get; set; } = new int[2];

	/// <summary>The building pictures' points, two <c>int32</c> each, one per building frame.</summary>
	public int[][] BuildPoints { get; set; } = [];

	/// <summary>The mount pictures' layout file (docs/es1/formats/herc-diagrams.md#the-mount-pictures).</summary>
	public string LayoutFile { get; set; } = "";

	/// <summary>The damage marks' file (docs/es1/formats/herc-diagrams.md#the-damage-marks).</summary>
	public string DamageMarksFile { get; set; } = "";
}
