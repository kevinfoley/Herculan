namespace Herculan.Engine.Settings;

/// <summary>
/// The core's catalog of tweak settings, those every game's host honors: one static, shared
/// <see cref="TweakSettingDefinition{T}"/> per setting. This is schema only (ID, category, default, recommended,
/// hidden) — the values a player has chosen live in a <see cref="TweakSettings"/> instance instead, keyed by the
/// definition. A game's own tweaks are a catalog of its own, which its host hands <see cref="TweakSettings"/>.
/// </summary>
public static class TweakSettingDefinitions {
	#region PREFERENCES/BALANCE
	/// <summary>The ID of the <c>bool</c> tweak <see cref="AspectRatio"/> and each game's <see cref="MaximumHeight"/> replace.</summary>
	private const string HighResolutionWidescreenId = "tweak.high_resolution_widescreen";

	/// <summary><see cref="AspectRatio"/>'s value for the game's own 4:3.</summary>
	public const int AspectVanilla = 0;

	/// <summary><see cref="AspectRatio"/>'s value for the window's own shape.</summary>
	public const int AspectWidescreen = 1;

	private static readonly TweakChoice[] AspectRatios = [
		new(AspectVanilla, "tweak.aspect_ratio.vanilla"),
		new(AspectWidescreen, "tweak.aspect_ratio.widescreen"),
	];

	/// <summary>
	/// The shape a mission is drawn at: the game's own 4:3, with bars at the sides of a wider window, or the window's own
	/// shape. Each game reads it through <see cref="Widescreen"/>, where it lays out its frame and wherever a wider view
	/// draws more than retail's. It replaces half of the "High resolution widescreen" tweak, whose on reads as widescreen.
	/// <para>Defaults to widescreen, an exception to the retail-by-default rule.</para>
	/// </summary>
	public static readonly TweakChoiceDefinition AspectRatio = new("tweak.aspect_ratio", defaultValue: AspectWidescreen,
		recommendedValue: AspectWidescreen, () => AspectRatios, legacyId: HighResolutionWidescreenId,
		fromLegacy: on => on ? AspectWidescreen : AspectVanilla);

	/// <summary>Whether <see cref="AspectRatio"/> is set to the window's own shape.</summary>
	public static bool Widescreen => TweakSettings.Current.GetChoiceValue(AspectRatio) == AspectWidescreen;

	/// <summary>
	/// A <see cref="MaximumHeight"/>'s value for the monitor's own height, which sets no limit: the window can be no
	/// taller. Kept apart from the height itself so a choice follows the monitor the game is on.
	/// </summary>
	public const int MaximumHeightMonitor = 0;

	/// <summary>The heights every <see cref="MaximumHeight"/> offers, besides the monitor's and the game's own.</summary>
	private static readonly int[] StandardHeights = [240, 360, 480, 720, 1080, 1440, 2160];

	/// <summary>
	/// The height of the monitor the game's window is on, in pixels, which a <see cref="MaximumHeight"/>'s list shows
	/// its <see cref="MaximumHeightMonitor"/> entry at; null until the Tweaks menu has read it.
	/// </summary>
	public static int? MonitorHeight { get; set; }

	/// <summary>
	/// A game's setting for the most pixel rows a mission is drawn at, each frame drawn no taller and scaled up to fill
	/// its place in the window, so a large window can be drawn at a low resolution. It offers 240, 360, 480, 720, 1080,
	/// 1440 and 2160 rows, the game's own height, and the monitor's (<see cref="MaximumHeightMonitor"/>), in order; the
	/// monitor's entry stands in for a listed height it equals, and so does the game's. Each game holds its own, which
	/// it reads through <see cref="HeightLimit"/>. It replaces half of the "High resolution widescreen" tweak, whose on
	/// reads as the monitor's height and off as the game's.
	/// <para>Defaults to the monitor's height, an exception to the retail-by-default rule.</para>
	/// </summary>
	/// <param name="vanillaHeight">The game's own height in rows: 480 for Earthsiege 2, 200 for Metaltech: Earthsiege.</param>
	public static TweakChoiceDefinition MaximumHeight(int vanillaHeight) {
		// Built again only when the monitor's height changes: the renderers read the setting several times a frame.
		int? builtFor = null;
		List<TweakChoice>? heights = null;
		return new TweakChoiceDefinition("tweak.maximum_height", defaultValue: MaximumHeightMonitor,
			recommendedValue: MaximumHeightMonitor, Choices, legacyId: HighResolutionWidescreenId,
			fromLegacy: on => on ? MaximumHeightMonitor : vanillaHeight);

		IReadOnlyList<TweakChoice> Choices() {
			if (heights == null || builtFor != MonitorHeight) {
				builtFor = MonitorHeight;
				heights = Heights(vanillaHeight);
			}

			return heights;
		}
	}

	/// <summary>
	/// The most rows <paramref name="maximumHeight"/> lets a mission be drawn at; null for the monitor's height, which
	/// sets no limit.
	/// </summary>
	/// <param name="maximumHeight">The running game's <see cref="MaximumHeight"/>.</param>
	public static int? HeightLimit(TweakChoiceDefinition maximumHeight) =>
		TweakSettings.Current.GetChoiceValue(maximumHeight) is var rows and not MaximumHeightMonitor ? rows : null;

	/// <summary>
	/// The entries a <see cref="MaximumHeight"/> offers, in order of height: the monitor's height, when known, labelled as
	/// the monitor's, the game's own labelled as its own, and the standard heights; the monitor's entry goes last when its
	/// height is not known.
	/// </summary>
	/// <param name="vanillaHeight">The game's own height.</param>
	private static List<TweakChoice> Heights(int vanillaHeight) {
		int? monitor = MonitorHeight;
		var heights = new SortedSet<int>(StandardHeights) { vanillaHeight };
		if (monitor is { } known) {
			heights.Add(known);
		}

		var choices = new List<TweakChoice>(heights.Count + 1);
		foreach (int height in heights) {
			choices.Add(height == monitor ? new TweakChoice(MaximumHeightMonitor, "tweak.maximum_height.monitor", height)
				: height == vanillaHeight ? new TweakChoice(height, "tweak.maximum_height.vanilla", height)
				: new TweakChoice(height, "tweak.maximum_height.rows", height));
		}

		if (monitor == null) {
			choices.Add(new TweakChoice(MaximumHeightMonitor, "tweak.maximum_height.monitor_unknown"));
		}

		return choices;
	}
	#endregion

	#region COSMETIC
	/// <summary>
	/// The shell shows HERC and weapon stats as they are in a mission, where retail's text misstates them. Each game
	/// corrects its own: Earthsiege 2 the walkers' top speeds, the Raptor II's hardpoint count and its weapon texts,
	/// Metaltech: Earthsiege the weapon ranges its arming screen gives.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> ShowCorrectStats = new("tweak.show_correct_stats", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// Round the shield balance readout to the nearest multiple of 20, so each press of <c>[</c> or <c>]</c> moves it by
	/// exactly 20. Retail truncates, and a press is slightly less than 20 points, so a forward press from centre reads
	/// 119/81. Each game's shield display reads it through <see cref="Content.ShieldBalanceReadout.Of(int)"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> RoundShieldBalance = new("tweak.show_even_shield_balance", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The Heads-Down Display's weapon damage view leaves an empty hardpoint's row blank. Retail can name a weapon of a HERC
	/// viewed earlier there. Each game reads it where it builds that view's names.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixEmptyHardpointNames = new("tweak.fix_empty_hardpoint_names", TweakCategory.Cosmetic, defaultValue: true, recommendedValue: true);

	/// <summary>
	/// Time frames to the game's steps, for a monitor with a variable refresh rate (<see cref="Platform.FramePacer"/>). This
	/// engine's invention. Each game says when its steps are due through <see cref="Platform.EngineWindow.NextStep"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> VariableRefreshPacing = new("tweak.variable_refresh_pacing", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: false);
	#endregion

	#region FUNCTIONAL
	/// <summary>
	/// A seek of a turret's animation thread keeps the sub-tick remainder retail's scale-down drops, so a turret aimed
	/// slowly, as with a joystick or other analog input, moves every tick rather than in whole animation ticks. Each game
	/// reads it where it seeks a turret's thread.
	/// <para>Defaults on, an exception to the retail-by-default rule. See <see cref="Anim.SeekRounding.KeepRemainder"/>.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> SmootherTurretMovement = new("tweak.smoother_turret_movement", TweakCategory.Functional, defaultValue: true, recommendedValue: true);

	/// <summary>
	/// A held key aims the turret as fast as a stick pushed all the way. Retail's key is worth less than a full stick:
	/// half of one in Earthsiege 2, and a quarter in Metaltech: Earthsiege unless <c>Alt</c> is held. Each game reads it
	/// where it builds its keyboard axes.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FasterKeyboardAiming = new("tweak.faster_keyboard_aiming", TweakCategory.Functional, defaultValue: false, recommendedValue: false);

	/// <summary>
	/// Drive the outside view with the mouse instead of the controls: drag with the left button to swing the camera round
	/// the HERC, which stays under the player's control throughout, and the cockpit's keys keep working. Retail hands the
	/// stick and arrow keys to the camera and makes <c>Enter</c> swap them back. Each game turns its own orbit by the
	/// <see cref="View.MouseOrbitDrag"/> it reads.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> MouseOutsideView = new("tweak.mouse_external_view", TweakCategory.Functional, defaultValue: false, recommendedValue: false);

	/// <summary>
	/// Raising the selected weapon's power level by key keeps it selected while it charges to the new level, as arming it
	/// by its number key does. Retail's fire chain moves to the next ready weapon, since a PBW, EMP, ELF or PLAS is not
	/// ready until it holds the charge its power level asks for. Each game reads it where its weapon manager takes the
	/// power keys.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> PowerKeysKeepWeapon = new("tweak.power_keys_keep_weapon", TweakCategory.Functional, defaultValue: false, recommendedValue: true);
	#endregion

	/// <summary>Every core tweak setting, listed before a game's own in the Tweaks menu.</summary>
	public static readonly IReadOnlyList<TweakSettingDefinition<bool>> All = new[] {
		ShowCorrectStats, RoundShieldBalance, FixEmptyHardpointNames, VariableRefreshPacing, SmootherTurretMovement, FasterKeyboardAiming, MouseOutsideView,
		PowerKeysKeepWeapon,
	};
}
