using HercWorks.Core.Data.Struct;

namespace HercWorks.Core.Data.File.Gau;

/// <summary>
/// The HUD shield-status display, the block <c>ShieldsGauge_Ctor</c> (<c>004434fc</c>) reads. Layout:
/// docs/retail/formats/gau-cockpit-layout.md#gau-block-at-616.
///
/// <list type="bullet">
/// <item><see cref="FrontBox"/> and <see cref="RearBox"/> — the two facings' meter bodies, stacked. The rings inside them are
/// part of the canopy art and are lit by palette changes, so the widget draws no geometry of its own.</item>
/// <item><see cref="FrontLabel"/> and <see cref="RearLabel"/> — the rects the two numeric readouts center in.</item>
/// </list>
///
/// <para>RAZOR's cockpit has an altimeter here instead of a shield display: its bytes parse through this class but do not mean
/// the same thing.</para>
///
/// <para>Rects are kept as raw int arrays, which are what is written back. The derived origin and size accessors take the min
/// and max of the corners, though every retail file puts the top-left first.</para>
/// </summary>
public class HShieldDisplay : WidgetBase {
	/// <summary>The block header at 616 — first two ints are an origin offset added to every rect. All-zero in retail data.</summary>
	public int[] HeaderRaw { get; set; } = new int[4];

	/// <summary>Front facing's meter body, content offset 632.</summary>
	public int[] FrontBoxRaw { get; set; } = new int[4];

	/// <summary>Rear facing's meter body, content offset 648.</summary>
	public int[] RearBoxRaw { get; set; } = new int[4];

	/// <summary>Front facing's numeric readout rect, content offset 664.</summary>
	public int[] FrontLabelRaw { get; set; } = new int[4];

	/// <summary>Rear facing's numeric readout rect, content offset 680.</summary>
	public int[] RearLabelRaw { get; set; } = new int[4];

	public PixelPoint FrontBox => RectOrigin(FrontBoxRaw);
	public PixelSize FrontBoxSize => RectSize(FrontBoxRaw);
	public PixelPoint RearBox => RectOrigin(RearBoxRaw);
	public PixelSize RearBoxSize => RectSize(RearBoxRaw);
	public PixelPoint FrontLabel => RectOrigin(FrontLabelRaw);
	public PixelSize FrontLabelSize => RectSize(FrontLabelRaw);
	public PixelPoint RearLabel => RectOrigin(RearLabelRaw);
	public PixelSize RearLabelSize => RectSize(RearLabelRaw);

	private static PixelPoint RectOrigin(int[] raw) => new(Math.Min(raw[0], raw[2]), Math.Min(raw[1], raw[3]));

	private static PixelSize RectSize(int[] raw) =>
		new(Math.Abs(raw[2] - raw[0]), Math.Abs(raw[3] - raw[1]));

	public override string ToString() {
		string name = HWidgetId != null ? HWidgetId.Name : GetType().Name;
		return $"{name} [front=({FrontBox.X},{FrontBox.Y}) {FrontBoxSize.Width}x{FrontBoxSize.Height}, " +
			$"rear=({RearBox.X},{RearBox.Y}) {RearBoxSize.Width}x{RearBoxSize.Height}, " +
			$"frontLabel=({FrontLabel.X},{FrontLabel.Y}), rearLabel=({RearLabel.X},{RearLabel.Y})]";
	}
}
