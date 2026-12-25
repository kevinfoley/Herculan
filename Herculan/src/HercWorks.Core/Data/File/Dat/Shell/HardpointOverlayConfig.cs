namespace HercWorks.Core.Data.File.Dat.Shell;

/// <summary>
/// FILE - <c>/SHELL/GAM/ARM_HOTS.DAT</c> and <c>/SHELL/GAM/RPR_HOTS.DAT</c> — the clickable regions laid over a chassis picture,
/// one group per chassis. <c>ARM_HOTS</c> covers the weapon hardpoints on the arming screen; <c>RPR_HOTS</c> covers the six
/// damage locations on the repair screen. Each area is an inclusive rect of two corners, not a position and a size.
///
/// <para>Layout and contents:
/// docs/retail/formats/herc-catalogs.md#gamarm_hotsdat-and-gamrpr_hotsdat--the-clickable-regions.</para>
/// </summary>
public class HardpointOverlayConfig {
	public Herc[]? Entries { get; set; }

	public Herc NewEntry() => new();

	public class Herc {
		/// <summary>Chassis index, 0-8. Sequential in both retail files, and read rather than assumed.</summary>
		public short HercId { get; set; }

		public OverlayArea[]? Areas { get; set; }

		public Herc() { }

		public Herc(short uid, int coordSize) {
			HercId = uid;
			Areas = new OverlayArea[coordSize];
		}

		public OverlayArea NewSegment() => new();

		/// <summary>
		/// One clickable box over the chassis picture, in the same inclusive-rect convention as every
		/// widget rect in the shell. Its index within the group is what selects the hotspot's handler,
		/// so <see cref="Id"/> is ordering rather than data — the file does not carry it.
		/// </summary>
		public class OverlayArea {
			public int Id { get; set; }
			public int X0 { get; set; }
			public int Y0 { get; set; }
			public int X1 { get; set; }
			public int Y1 { get; set; }

			/// <summary>Width in pixels, inclusive of both edges.</summary>
			public int Width => X1 - X0 + 1;

			/// <summary>Height in pixels, inclusive of both edges.</summary>
			public int Height => Y1 - Y0 + 1;
		}
	}
}
