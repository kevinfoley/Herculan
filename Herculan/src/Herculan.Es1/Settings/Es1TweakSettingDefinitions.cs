using Herculan.Engine.Settings;
using Herculan.Es1.Render;
using Herculan.Es1.Shell.Menus;
using Herculan.Es1.Sound;

namespace Herculan.Es1.Settings;

/// <summary>
/// Metaltech: Earthsiege's tweak settings, which a host gives <see cref="TweakSettings"/> beside the core's
/// <see cref="TweakSettingDefinitions"/>, kept in <see cref="FileName"/>. Schema only, as the core's catalog is. Each
/// is read through the switch its summary links.
/// </summary>
public static class Es1TweakSettingDefinitions {
	/// <summary>
	/// The file Metaltech: Earthsiege's tweak settings are kept in, apart from Earthsiege 2's
	/// (docs/herculan/planning.md#how-the-two-games-share-code).
	/// </summary>
	public const string FileName = "es1-tweak-settings.json";

	/// <summary>The reason a tweak the expansion makes unnecessary gives for being disabled (<see cref="ExpansionMakesUnnecessary"/>).</summary>
	private const string ExpansionReasonKey = "tweak.es1_unnecessary_with_expansion";

	/// <summary>
	/// The test of a tweak the expansion's programs make unnecessary: whether the running install runs the expansion
	/// (<see cref="Host.Es1GameModule.RunningBuild"/>). Such a tweak is disabled there and its code takes the expansion's
	/// retail path whatever its value.
	/// </summary>
	private static bool ExpansionMakesUnnecessary() => Host.Es1GameModule.RunningBuild?.IsExpansion == true;

	/// <summary>The reason a tweak that does nothing without the expansion gives for being disabled (<see cref="NeedsExpansion"/>).</summary>
	private const string NeedsExpansionReasonKey = "tweak.es1_needs_expansion";

	/// <summary>The test of a tweak that does nothing without the expansion: whether the running install runs the base game.</summary>
	private static bool NeedsExpansion() => Host.Es1GameModule.RunningBuild?.IsExpansion != true;

	#region PREFERENCES/BALANCE
	/// <summary>
	/// Metaltech: Earthsiege's maximum height, whose own height is the screen's 200 rows
	/// (<see cref="TweakSettingDefinitions.MaximumHeight"/>). It limits the world layers' scale
	/// (<see cref="View.Es1ScreenPresenter.Fit"/>).
	/// </summary>
	public static readonly TweakChoiceDefinition MaximumHeight = TweakSettingDefinitions.MaximumHeight(View.Es1VideoMemory.PageHeight);

	/// <summary>The frame rates <see cref="FrameRate"/> offers, each a whole number of the PC timer's 120 interrupts a frame.</summary>
	private static readonly TweakChoice[] FrameRates = [.. new[] { 15, 20, 24, 30, 40 }.Select(f => new TweakChoice(f, "tweak.choice.fps", f))];

	/// <summary>
	/// The frame rate the simulator runs at, as the interrupts a tick waits for: 120 / the rate. See
	/// <see cref="Sim.Es1SimClock.InterruptsPerTick"/>.
	/// <para>Defaults to 24, the user's choice.</para>
	/// </summary>
	public static readonly TweakChoiceDefinition FrameRate = new("tweak.es1_frame_rate", defaultValue: 24, recommendedValue: 24, () => FrameRates);

	/// <summary><see cref="WeaponRange"/>'s value for the base game's retail ranges, which follow the frame rate, on either build.</summary>
	public const int WeaponRangeFrameRate = 0;

	/// <summary><see cref="WeaponRange"/>'s and <see cref="ExpansionWeaponRange"/>'s value for the expansion's: gun rounds fly as at 10 frames a second, missiles follow the frame rate.</summary>
	public const int WeaponRangeExpansion = 1;

	/// <summary>The entries <see cref="WeaponRange"/> offers: the base game's retail, the expansion's, and a pin at each of <see cref="FrameRates"/>.</summary>
	private static readonly TweakChoice[] WeaponRanges = [
		new(WeaponRangeFrameRate, "tweak.es1_weapon_range.frame_rate"),
		new(WeaponRangeExpansion, "tweak.es1_weapon_range.expansion"),
		.. FrameRates.Select(f => new TweakChoice(f.Value, "tweak.es1_weapon_range.pinned", f.Value)),
	];

	/// <summary>
	/// How far gun rounds and missiles fly in the original campaign's Battleset, on either build: as the base game's,
	/// by the frame rate; as the expansion's, gun rounds as at 10 frames a second; or both as at a frame rate chosen
	/// apart from <see cref="FrameRate"/>. The first is the base game's retail and the second the expansion's; the pins
	/// are this engine's invention. It replaces the "Full cannon range" tweak, whose on reads as the expansion's. See
	/// <see cref="Projectiles.Es1WeaponRange"/>.
	/// <para><see cref="RangeTable"/> is the explanation's table: each pin's reach for an autocannon, an <c>EMP</c> and a HERC's missile flown straight,
	/// worked from docs/es1/simulation/projectiles.md#the-reach and docs/es1/simulation/rockets.md#the-reach.</para>
	/// </summary>
	public static readonly TweakChoiceDefinition WeaponRange = new("tweak.es1_weapon_range", defaultValue: 24,
		recommendedValue: 24, () => WeaponRanges, RangeTable("tweak.es1_weapon_range.expansion"),
		legacyId: "tweak.es1_real_time_round_life", fromLegacy: on => on ? WeaponRangeExpansion : WeaponRangeFrameRate);

	/// <summary>The entries <see cref="ExpansionWeaponRange"/> offers: the expansion's, which is its retail, and the pins.</summary>
	private static readonly TweakChoice[] ExpansionWeaponRanges = [
		new(WeaponRangeExpansion, "tweak.es1_weapon_range_battleset_2.expansion"),
		.. FrameRates.Select(f => new TweakChoice(f.Value, "tweak.es1_weapon_range.pinned", f.Value)),
	];

	/// <summary>
	/// <see cref="WeaponRange"/> for the expansion's own missions, Battleset 2. Its
	/// autocannon rounds lose damage as they fly (<see cref="Sim.Es1SimGlobals.GunRoundFalloff"/>), so the expansion's
	/// ranges are the default. A pin shortens the flight and leaves the falloff's rate as it is.
	/// <para>Disabled on an install that runs the base game (<see cref="NeedsExpansion"/>).</para>
	/// </summary>
	public static readonly TweakChoiceDefinition ExpansionWeaponRange = new("tweak.es1_weapon_range_battleset_2",
		defaultValue: WeaponRangeExpansion, recommendedValue: WeaponRangeExpansion, () => ExpansionWeaponRanges,
		RangeTable("tweak.es1_weapon_range_battleset_2.expansion"),
		disabledWhen: NeedsExpansion, disabledReasonKey: NeedsExpansionReasonKey);

	// The weapon range explanations' table, its last row labelled expansionKey.
	private static TweakExplanationTable RangeTable(string expansionKey) => new(
			["tweak.es1_weapon_range.table.pinned", "tweak.es1_weapon_range.table.autocannon", "tweak.es1_weapon_range.table.emp",
				"tweak.es1_weapon_range.table.missile"],
			[
				["15 FPS", "339 m", "239 m", "1,197 m"],
				["20 FPS", "255 m", "180 m", "723 m"],
				["24 FPS", "211 m", "149 m", "518 m"],
				["30 FPS", "169 m", "120 m", "344 m"],
				["40 FPS", "128 m", "90 m", "211 m"],
				[expansionKey, "510 m", "360 m", "tweak.es1_weapon_range.table.follows"],
			]);

	/// <summary><see cref="GameplayRate"/>'s value for retail's per-tick steps, which follow the frame rate.</summary>
	public const int GameplayRateFrameRate = 0;

	/// <summary>The entries <see cref="GameplayRate"/> offers: retail's, and a pin at each of <see cref="FrameRates"/>.</summary>
	private static readonly TweakChoice[] GameplayRates = [
		new(GameplayRateFrameRate, "tweak.es1_gameplay_rate.frame_rate"),
		.. FrameRates.Select(f => new TweakChoice(f.Value, "tweak.es1_gameplay_rate.pinned", f.Value)),
	];

	/// <summary>
	/// How fast what retail steps once a tick moves: as retail's, by the frame rate, or as at a frame rate chosen apart from
	/// <see cref="FrameRate"/>, so that of the frame rate's effects only the weapon ranges (<see cref="WeaponRange"/>) and,
	/// with <see cref="Es2FlyerSpeed"/> off, the flyers' flight remain. This engine's invention but for the first. See
	/// <see cref="Sim.Es1GameplayRate"/>.
	/// </summary>
	public static readonly TweakChoiceDefinition GameplayRate = new("tweak.es1_gameplay_rate", defaultValue: 24,
		recommendedValue: 24, () => GameplayRates);

	/// <summary>
	/// Every Metaltech: Earthsiege choice setting, the core's <see cref="TweakSettingDefinitions.AspectRatio"/> included,
	/// in the order the Tweaks menu's Preferences/Balance section lists them. The aspect ratio decides whether a window
	/// wider than 4:3 shows the canvas beside the screen (<see cref="View.Es1ScreenPresenter.ShowsCanvas"/>).
	/// </summary>
	public static readonly IReadOnlyList<TweakChoiceDefinition> Choices = [TweakSettingDefinitions.AspectRatio, MaximumHeight, FrameRate, WeaponRange, ExpansionWeaponRange, GameplayRate];
	#endregion

	#region COSMETIC
	/// <summary>
	/// Map the textures of the HERCs, flyers and structures with perspective, in place of retail's row walk in screen
	/// space. See <see cref="Es1MechModels.PerspectiveTextureMapping"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> PerspectiveTextureMapping = new("tweak.es1_perspective_textures", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The sound every flyer offers its position for plays from the nearest flyer; retail's plays from the first to move
	/// in the frame. See <see cref="Es1Sound.NearestOfferWins"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> NearestOfferWins = new("tweak.es1_nearest_flyer_sound", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// Placed sounds play in stereo, panned by where each lies across the camera's view. This engine's invention.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="Es1Sound.Stereo"/>.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> Stereo = new("tweak.es1_stereo_sound", TweakCategory.Cosmetic, defaultValue: true, recommendedValue: true);

	/// <summary>
	/// Every LOD switch, of a whole model's root and of each <c>TSDetailPart</c>'s level, lies three times further out than
	/// retail's. This engine's invention. See <see cref="Es1ShapeDetail.RangeFactor"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> ExtendedDetailRange = new("tweak.es1_extended_detail_range", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The skyline on the horizon turns at the world's rate, where retail's slides at a rate of its own in whole pixels of the
	/// 320-column screen. This engine's invention. See <see cref="Es1Backdrop.WorldRateSkyline"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> WorldRateSkyline = new("tweak.es1_world_rate_skyline", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The return from the external view copies the cockpit's page without retail's column past its edge, which moves the
	/// other page's left-most column by a row, so that column no longer flickers every frame after.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="View.Es1ViewManager.KeepCockpitEdge"/>.</para>
	/// <para>Disabled on an install that runs the expansion, whose copy stops at the page's last column
	/// (<see cref="ExpansionMakesUnnecessary"/>).</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixCockpitEdgeFlicker = new("tweak.es1_fix_cockpit_edge_flicker", TweakCategory.Cosmetic, defaultValue: true, recommendedValue: true,
		disabledWhen: ExpansionMakesUnnecessary, disabledReasonKey: ExpansionReasonKey);

	/// <summary>
	/// CREW's CANCEL puts the pilots' HERCs back before it makes the opening's pilot current again, so the bay selected is
	/// the one the service bay shows and its HERC is not drawn over itself.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="Es1CrewAssignMenu.CancelRestoresFirst"/>.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixCrewCancelBay = new("tweak.es1_fix_crew_cancel_bay", TweakCategory.Cosmetic, defaultValue: true, recommendedValue: true);

	/// <summary>
	/// The shell's song fades out behind the next screen rather than holding the shell until it ends. See
	/// <see cref="Shell.Es1ShellSound.SkipPause"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> SkipScreenPause = new("tweak.es1_skip_screen_pause", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// What the cockpit draws while the view shakes is cut where the shake has moved its picture to: the weapon rows at the
	/// top of the screen are drawn whole, and the energy meter's strips stay inside its clip shape. See
	/// <see cref="View.Es1Cockpit.DrawsFollowShake"/>.
	/// <para>The key keeps the name it had when the tweak covered the energy meter alone, so a saved choice carries over.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixHitShakeGlitches = new("tweak.es1_fix_energy_meter_shake", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The RHINO's jammer pod is drawn on its top centre mount where the other weapons of that mount sit, and its damaged EMP
	/// picture where its undamaged one sits.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="Shell.Hangar.Es1HercArt.FixRhinoTopMount"/>.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixRhinoTopMount = new("tweak.es1_fix_rhino_top_mount", TweakCategory.Cosmetic, defaultValue: true, recommendedValue: true);

	/// <summary>
	/// The damage drawn on the Colossus' and the APOCALYPSE's trunks and chassis is each part's own.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="Shell.Hangar.Es1HercDiagrams.FixDamageMarkParts"/>.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixDamageMarkParts = new("tweak.es1_fix_damage_mark_parts", TweakCategory.Cosmetic, defaultValue: true, recommendedValue: true);

	/// <summary>
	/// A HERC drawn into its bay shows each weapon damaged or whole by its condition as it now stands, so a repaired weapon
	/// no longer keeps its damaged picture. See
	/// <see cref="Shell.Hangar.Es1HercDiagrams.RefreshWeaponArt"/>.
	/// <para>Disabled on an install that runs the expansion, which sets each weapon's picture again on every draw
	/// (<see cref="ExpansionMakesUnnecessary"/>).</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> RefreshWeaponArt = new("tweak.es1_refresh_weapon_art", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true,
		disabledWhen: ExpansionMakesUnnecessary, disabledReasonKey: ExpansionReasonKey);

	/// <summary>
	/// In the expansion, each weapon on the HERC diagrams is drawn damaged or whole by its own mount's condition, where the
	/// expansion's code reads another mount's. See
	/// <see cref="Shell.Hangar.Es1HercDiagrams.FixExpansionMountCondition"/>.
	/// <para>Disabled on an install that runs the base game (<see cref="NeedsExpansion"/>).</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixExpansionMountCondition = new("tweak.es1_fix_expansion_mount_condition", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true,
		disabledWhen: NeedsExpansion, disabledReasonKey: NeedsExpansionReasonKey);

	/// <summary>
	/// In the expansion, a won career of the original campaign plays the base game's ending rather
	/// than the expansion's.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="Shell.Es1ShellScreens.OriginalCampaignEnding"/>.</para>
	/// <para>Disabled on an install that runs the base game (<see cref="NeedsExpansion"/>).</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> OriginalCampaignEnding = new("tweak.es1_original_campaign_ending", TweakCategory.Cosmetic, defaultValue: true, recommendedValue: true,
		disabledWhen: NeedsExpansion, disabledReasonKey: NeedsExpansionReasonKey);

	/// <summary>
	/// The debriefing shows the name of a recovered weapon the career has not made available yet, where retail's always
	/// says there is none. See <see cref="Shell.Es1ShellData.ShowRecoveredTechnology"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> ShowRecoveredTechnology = new("tweak.es1_show_recovered_technology", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The debriefing's text matches the damage to the squad: a failed attack on an untouched target no longer always
	/// reports heavy losses, and a mission whose file has one debriefing more or less than its kind picks among shows the
	/// one meant. See <see cref="Sim.Es1MissionGroup.ReportSquadUnhurt"/> and
	/// <see cref="Shell.Menus.Es1DebriefingMenu.MatchedBlock"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixDebriefings = new("tweak.es1_fix_debriefings", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The shell's text boxes show every line of a text, where retail's can leave out the last.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="Shell.MessageBox.Es1DialogBox.ShowEveryLine"/>.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixCutOffText = new("tweak.es1_fix_cut_off_text", TweakCategory.Cosmetic, defaultValue: true, recommendedValue: true);

	/// <summary>
	/// A career's service bay lights its scramble lights only for a scramble the career's own next mission is. See
	/// <see cref="Shell.Hangar.Es1HangarBay.ScrambleLightsFollowCareer"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixScrambleLights = new("tweak.es1_fix_scramble_lights", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The arming screen opens with its weapon text matching its picture, where retail's text is still the weapon last
	/// shown. See <see cref="Shell.Menus.Es1ArmingMenu.TextMatchesPictureOnOpening"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixArmingText = new("tweak.es1_fix_arming_text", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The status screen's shields-down line ignores a side the player's shield balance leaves without charge. See
	/// <see cref="Mfd.Es1MfdStatusScreen.IgnoreUnchargedSide"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixShieldsDownLine = new("tweak.es1_fix_shields_down_line", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The return from a glance makes the forward view's cursor slot the active one, as the pan up does. See
	/// <see cref="View.Es1ViewManager.ForwardCursorAfterGlance"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixGlanceCursor = new("tweak.es1_fix_glance_cursor", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The HERC on the service bay, arming and repair screens is drawn at 5/6 of its height about its feet, the shape its
	/// art has at 320 × 200 shown square, matching its 3D model. This engine's invention. See
	/// <see cref="Shell.Hangar.Es1HercSquash"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> SquashBayHercs = new("tweak.es1_herc_bay_aspect", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The digital sounds but a song's are silent while the mission is paused, behind <c>P</c>'s PAUSE panel or the host's
	/// pause menu, and heard again where they stand when it resumes. This engine's invention. See
	/// <see cref="Es1Sound.MuteWhilePaused"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> MuteWhilePaused = new("tweak.es1_mute_sfx_while_paused", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: false);
	#endregion

	#region FUNCTIONAL
	/// <summary>
	/// SYSTEM REPAIR's PROCEED keeps only the levels + and − paid for, where retail's raises the item one level further for
	/// nothing after a +. See
	/// <see cref="Es1SystemRepairMenu.ProceedKeepsLevels"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> ProceedKeepsLevels = new("tweak.es1_no_free_repair_level", TweakCategory.Functional, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// A flyer steps its type's speed along its nose per 40 ms rather than per tick, about Earthsiege 2's flyer speed at any
	/// frame rate. This engine's invention. See <see cref="Sim.Es1FlyerFlight.Es2Speed"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> Es2FlyerSpeed = new("tweak.es1_es2_flyer_speed", TweakCategory.Functional, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// A HERC of the player's side lets go of its group's order target once that target is disabled, as Earthsiege 2's
	/// human side does. See
	/// <see cref="Ai.Es1Targets.DropDisabledOrderTarget"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> DropDisabledOrderTarget = new("tweak.es1_drop_disabled_order_target", TweakCategory.Functional, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// A flight whose leader is destroyed is led by its first member still flying. See
	/// <see cref="Ai.Es1FlyerAi.LiveLeader"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> WingmanTakesLead = new("tweak.es1_wingman_takes_lead", TweakCategory.Functional, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// Flyers sent to destroy one of the player's squad's HERCs find it, where retail's loader gives them the mission's
	/// first HERC instead and that is on their own side. See <see cref="Sim.Es1World.FlyersFindSquadTargets"/>.
	/// <para>Read as a mission loads.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixFlyerTargets = new("tweak.es1_fix_flyer_targets", TweakCategory.Functional, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// A squadmate's line that is cancelled or dropped before it is shown, as one whose voice fails to play is, no longer
	/// silences every squadmate's line after it.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="Messages.Es1MessagePort.ClearDueOnRemoval"/>.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixUnresponsiveSquadmates = new("tweak.es1_fix_unresponsive_squadmates", TweakCategory.Functional, defaultValue: true, recommendedValue: true);

	/// <summary>
	/// A new career is numbered by the least pair of career files no other career uses, gets its own careers-log entry
	/// however many are made in one run of the shell, and is written to the log at once. See
	/// <see cref="Shell.Es1ShellData.FixCareerSaves"/>.
	/// <para>Disabled on an install that runs the expansion, whose careers logs number, add and write a new career so
	/// (<see cref="ExpansionMakesUnnecessary"/>).</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixCareerSaves = new("tweak.es1_fix_career_saves", TweakCategory.Functional, defaultValue: false, recommendedValue: true,
		disabledWhen: ExpansionMakesUnnecessary, disabledReasonKey: ExpansionReasonKey);

	/// <summary>
	/// NEXT MISSION > on a career at its end shows CAREER OVER rather than moving the career past its last campaign. See
	/// <see cref="Shell.Menus.Es1ServiceBayMenu.CareerOverStops"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> CareerOverStops = new("tweak.es1_career_over_stops", TweakCategory.Functional, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// BUILD opens on a chassis the current career has made available rather than on the one it last showed, which may be
	/// another career's. See
	/// <see cref="Es1FabricationMenu.ShownChassisFollowsCareer"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> ShownChassisFollowsCareer = new("tweak.es1_fix_build_exploit", TweakCategory.Functional, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// In the expansion, a hit that breaks through a part's armor passes its internals the damage left past the armor, where
	/// the expansion's code passes minus the armor that was left. See <see cref="Sim.Es1DamageHeader.FixExpansionSpill"/>.
	/// <para>Offered only on an install that runs the expansion (<see cref="OfferedFor"/>).</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixExpansionInternalDamage = new("tweak.es1_fix_expansion_internal_damage", TweakCategory.Functional, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// In the expansion, a weapon of the APOCALYPSE or the DIABLO is lost with the part of the HERC it is mounted on. See
	/// <see cref="Sim.Es1MountCorrections.AttachToOwnPart"/>.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. Read as a mission loads. Offered only
	/// on an install that runs the expansion (<see cref="OfferedFor"/>).</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixMountParts = new("tweak.es1_fix_mount_parts", TweakCategory.Functional, defaultValue: true, recommendedValue: true);

	/// <summary>
	/// In the expansion, the APOCALYPSE carries each weapon in a mission on the side the shell's screens show it. See
	/// <see cref="Sim.Es1MountCorrections.SwapSides"/>.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. Read as a mission loads. Offered only
	/// on an install that runs the expansion (<see cref="OfferedFor"/>).</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixApocalypseMountSides = new("tweak.es1_fix_apocalypse_mount_sides", TweakCategory.Functional, defaultValue: true, recommendedValue: true);
	#endregion

	/// <summary>Every Metaltech: Earthsiege tweak setting, listed after the core's in its file.</summary>
	public static readonly IReadOnlyList<TweakSettingDefinition<bool>> All = new[] {
		PerspectiveTextureMapping, NearestOfferWins, Stereo, ExtendedDetailRange, WorldRateSkyline, FixCockpitEdgeFlicker, FixCrewCancelBay, SkipScreenPause,
		FixHitShakeGlitches, FixRhinoTopMount, FixDamageMarkParts, RefreshWeaponArt, FixExpansionMountCondition, OriginalCampaignEnding, ShowRecoveredTechnology, FixDebriefings, FixCutOffText, FixScrambleLights, FixArmingText, FixShieldsDownLine, FixGlanceCursor, SquashBayHercs, MuteWhilePaused, ProceedKeepsLevels, Es2FlyerSpeed, DropDisabledOrderTarget, WingmanTakesLead, FixFlyerTargets, FixUnresponsiveSquadmates, FixCareerSaves, CareerOverStops, ShownChassisFollowsCareer,
		FixExpansionInternalDamage, FixMountParts, FixApocalypseMountSides,
	};

	/// <summary>The tweaks for bugs of the expansion's simulator and its chassis files alone, which <see cref="OfferedFor"/> leaves out of the base game's Tweaks menu.</summary>
	private static readonly TweakSettingDefinition<bool>[] ExpansionOnly = [FixExpansionInternalDamage, FixMountParts, FixApocalypseMountSides];

	/// <summary>
	/// The tweaks the Tweaks menu offers on an install that runs <paramref name="build"/>: <see cref="Offered"/>, less
	/// <see cref="ExpansionOnly"/> unless the build is the expansion's.
	/// </summary>
	/// <param name="build">The running install's build, or null with none running.</param>
	public static IReadOnlyList<TweakSettingDefinition<bool>> OfferedFor(Install.Es1Build? build) =>
		build?.IsExpansion == true ? Offered : [.. Offered.Except(ExpansionOnly)];

	/// <summary>
	/// The tweaks Metaltech: Earthsiege's Tweaks menu offers on the expansion, those its code reads: of the core's,
	/// <see cref="TweakSettingDefinitions.ShowCorrectStats"/> (<see cref="Shell.Es1WeaponStats.RangeText"/>),
	/// <see cref="TweakSettingDefinitions.RoundShieldBalance"/> (<see cref="EnergyShields.Es1ShieldDisplay.UpdateReadouts"/>),
	/// <see cref="TweakSettingDefinitions.FixEmptyHardpointNames"/> (<see cref="Hdd.Es1HddDamageScreen.BlankEmptyMounts"/>),
	/// <see cref="TweakSettingDefinitions.SmootherTurretMovement"/> (<see cref="Sim.Es1Turret.Rounding"/>),
	/// <see cref="TweakSettingDefinitions.FasterKeyboardAiming"/> (<see cref="Input.Es1KeyboardAxes.Build"/>),
	/// <see cref="TweakSettingDefinitions.MouseOutsideView"/> (<see cref="View.Es1MouseOrbit"/>),
	/// <see cref="TweakSettingDefinitions.PowerKeysKeepWeapon"/> (<see cref="Sim.Es1WeaponMounts.HandleCommand"/>) and
	/// <see cref="TweakSettingDefinitions.VariableRefreshPacing"/> (<see cref="Host.Es1SimulationRunner.NextStep"/>), then all of its own
	/// (docs/herculan/planning.md#how-the-two-games-share-code).
	/// </summary>
	public static readonly IReadOnlyList<TweakSettingDefinition<bool>> Offered = new[] {
		TweakSettingDefinitions.ShowCorrectStats, TweakSettingDefinitions.RoundShieldBalance, TweakSettingDefinitions.FixEmptyHardpointNames, TweakSettingDefinitions.SmootherTurretMovement,
		TweakSettingDefinitions.FasterKeyboardAiming, TweakSettingDefinitions.MouseOutsideView, TweakSettingDefinitions.PowerKeysKeepWeapon,
		TweakSettingDefinitions.VariableRefreshPacing, PerspectiveTextureMapping, NearestOfferWins, Stereo, ExtendedDetailRange, WorldRateSkyline, FixCockpitEdgeFlicker, FixCrewCancelBay, SkipScreenPause,
		FixHitShakeGlitches, FixRhinoTopMount, FixDamageMarkParts, RefreshWeaponArt, FixExpansionMountCondition, OriginalCampaignEnding, ShowRecoveredTechnology, FixDebriefings, FixCutOffText, FixScrambleLights, FixArmingText, FixShieldsDownLine, FixGlanceCursor, SquashBayHercs, MuteWhilePaused, ProceedKeepsLevels, Es2FlyerSpeed, DropDisabledOrderTarget, WingmanTakesLead, FixFlyerTargets, FixUnresponsiveSquadmates, FixCareerSaves, CareerOverStops, ShownChassisFollowsCareer,
		FixExpansionInternalDamage, FixMountParts, FixApocalypseMountSides,
	};
}
