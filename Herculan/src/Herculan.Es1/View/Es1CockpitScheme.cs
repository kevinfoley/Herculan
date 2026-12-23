using HercWorks.Core.Data.File.Dyn;
using HercWorks.Core.Data.Struct;

namespace Herculan.Es1.View;

/// <summary>
/// The chassis' colour scheme <c>CockpitViewManager_LoadViews</c> installs into the live palette when the cockpit is
/// built. The base game's (<c>ES1DBSIM 00021fb0</c>, docs/es1/simulation/cockpit-views.md#the-color-scheme): live
/// entries <c>0x20</c>–<c>0x2f</c> and <c>0x40</c>–<c>0x4f</c> take <c>dpl\cockpit</c> entries 32<i>s</i> to
/// 32<i>s</i> + 31, then entry <c>0x40</c> the live colour <c>CockpitScheme_ColorIndices</c> (<c>000925dc</c>) names
/// for <i>s</i>. The expansion's (<c>ES1XDBSIM 00024728</c>,
/// docs/es1/simulation/cockpit-views.md#the-expansions-color-scheme): <i>s</i> less 8 above 15, live entries
/// <c>0x20</c>–<c>0x2f</c> alone take entries 16<i>s</i> to 16<i>s</i> + 15, then entry <c>0x40</c> the live colour
/// its table <c>00099208</c> names.
/// </summary>
/// <param name="Cockpit"><c>CockpitPaletteSingleton</c>, <c>dpl\cockpit</c>.</param>
/// <param name="Scheme"><i>s</i>, the manager's <c>+0x23</c>: the player chassis' type number.</param>
/// <param name="Expansion">Whether the install runs the expansion (<see cref="Install.Es1Build.IsExpansion"/>).</param>
public readonly record struct Es1CockpitScheme(DynamixPalette Cockpit, int Scheme, bool Expansion = false) {
	/// <summary>The colours each window takes.</summary>
	public const int WindowLength = 16;

	/// <summary>Step 1's window, which takes the scheme's first 16 colours.</summary>
	public const int FirstWindow = 0x20;

	/// <summary>The base game's step 2 window, which takes the scheme's last 16; its first entry is step 3's.</summary>
	public const int SecondWindow = 0x40;

	/// <summary>The colours of <c>dpl\cockpit</c> each of the base game's schemes reads.</summary>
	public const int SchemeLength = 2 * WindowLength;

	/// <summary><c>CockpitScheme_ColorIndices</c>: per scheme, the live entry whose colour entry <see cref="SecondWindow"/> takes.</summary>
	public static IReadOnlyList<short> ColorIndices { get; } = [0x2c, 0x25, 0x2d, 0x27, 0x2d, 0x2d, 0x2d, 0x28];

	/// <summary>The expansion's table at <c>00099208</c>: <see cref="ColorIndices"/> and the APOCALYPSE's <c>0x28</c>.</summary>
	public static IReadOnlyList<short> ExpansionColorIndices { get; } = [0x2c, 0x25, 0x2d, 0x27, 0x2d, 0x2d, 0x2d, 0x28, 0x28];

	/// <summary>The expansion's scheme: the type number, less 8 above 15, so the APOCALYPSE's 16 is 8.</summary>
	private int ExpansionScheme => Scheme > 15 ? Scheme - 8 : Scheme;

	/// <summary>
	/// The live palette after the install: a copy of the one passed with the scheme's steps applied, the base
	/// game's or the expansion's by <see cref="Expansion"/>. Its ramps are that palette's, which the install
	/// does not touch.
	/// <para>An entry <c>dpl\cockpit</c> lacks is not copied and the live entry keeps its colour: an engine guard for a
	/// short file, where retail reads past the colours.</para>
	/// </summary>
	/// <param name="live">The live palette before the install.</param>
	public DynamixPalette Install(DynamixPalette live) {
		var colors = new Dictionary<int, ColorBytes>(live.Colors);
		int scheme = Expansion ? ExpansionScheme : Scheme;
		int first = (Expansion ? WindowLength : SchemeLength) * scheme;
		for (int k = 0; k < WindowLength; k++) {
			if (Cockpit.Colors.TryGetValue(first + k, out var low)) {
				colors[FirstWindow + k] = low;
			}

			if (!Expansion && Cockpit.Colors.TryGetValue(first + WindowLength + k, out var high)) {
				colors[SecondWindow + k] = high;
			}
		}

		// Retail reads a scheme past the table from the data after it: the base game's CockpitViewShakeArmed and the
		// globals after it, the expansion's the word 0 at 0009921a and the cockpit palette's pointer. The player pilots
		// only types 0 to 7, and in the expansion type 16, so only a hand-made data\player.mec gets here: the last step
		// is skipped and entry 0x40 keeps its colour, an engine guard.
		var indices = Expansion ? ExpansionColorIndices : ColorIndices;
		if (scheme >= 0 && scheme < indices.Count && colors.TryGetValue(indices[scheme], out var named)) {
			colors[SecondWindow] = named;
		}

		return new DynamixPalette {
			ColorCount = live.ColorCount,
			Scalar = live.Scalar,
			PaletteSizeByte = live.PaletteSizeByte,
			RawIndexBytes = live.RawIndexBytes,
			Colors = colors,
			Index0AlphaKey = live.Index0AlphaKey,
			ShadeRamps = live.ShadeRamps,
			ShadeRampBytes = live.ShadeRampBytes,
		};
	}
}
