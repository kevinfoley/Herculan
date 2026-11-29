using Herculan.Engine.Settings;
using Herculan.Es1.Render;
using Herculan.Es1.Shell.Menus;
using Herculan.Es1.Sound;

namespace Herculan.Es1.Settings;

/// <summary>
/// Metaltech: Earthsiege's tweak settings, which a host gives <see cref="TweakSettings"/> beside the core's
/// <see cref="TweakSettingDefinitions"/>, kept in <see cref="FileName"/>. Schema only, as the core's catalog is. Each
/// is read through the switch its summary names.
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
	/// retail path whatever its value (docs/herculan/plan-es1-expansion.md, decision 5).
	/// </summary>
	private static bool ExpansionMakesUnnecessary() => Host.Es1GameModule.RunningBuild?.IsExpansion == true;

	#region COSMETIC
	/// <summary>
	/// Map the textures of the HERCs, flyers and structures with perspective, in place of retail's row walk in screen
	/// space (plan decision 8, docs/herculan/plan-es1-first-mission.md#decisions). See
	/// <see cref="Es1MechModels.PerspectiveTextureMapping"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> PerspectiveTextureMapping = new("tweak.es1_perspective_textures", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The sound every flyer offers its position for plays from the nearest flyer; retail's plays from the first to move
	/// in the frame. See <see cref="Es1Sound.NearestOfferWins"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> NearestOfferWins = new("tweak.es1_nearest_flyer_sound", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// Placed sounds play in stereo, panned by where each lies across the camera's view. This engine's invention.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice (plan decision 29,
	/// docs/herculan/plan-es1-first-mission.md#decisions). See <see cref="Es1Sound.Stereo"/>.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> Stereo = new("tweak.es1_stereo_sound", TweakCategory.Cosmetic, defaultValue: true, recommendedValue: true);

	/// <summary>
	/// Every LOD switch, of a whole model's root and of each <c>TSDetailPart</c>'s level, lies three times further out than
	/// retail's. This engine's invention. See <see cref="Es1ShapeDetail.RangeFactor"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> ExtendedDetailRange = new("tweak.es1_extended_detail_range", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// The return from the external view copies the cockpit's page without retail's column past its edge, which moves the
	/// other page's left-most column by a row, so that column no longer flickers every frame after.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="View.Es1ViewManager.KeepCockpitEdge"/>.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixCockpitEdgeFlicker = new("tweak.es1_fix_cockpit_edge_flicker", TweakCategory.Cosmetic, defaultValue: true, recommendedValue: true);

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
	/// A HERC drawn into its bay shows each weapon damaged or whole by its condition as it now stands, so a repaired weapon
	/// no longer keeps its damaged picture. See
	/// <see cref="Shell.Hangar.Es1HercDiagrams.RefreshWeaponArt"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> RefreshWeaponArt = new("tweak.es1_refresh_weapon_art", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

	/// <summary>
	/// A career's service bay lights its scramble lights only for a scramble the career's own next mission is. See
	/// <see cref="Shell.Hangar.Es1HangarBay.ScrambleLightsFollowCareer"/>.
	/// </summary>
	public static readonly TweakSettingDefinition<bool> FixScrambleLights = new("tweak.es1_fix_scramble_lights", TweakCategory.Cosmetic, defaultValue: false, recommendedValue: true);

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
	/// A gun round's lifetime counts time rather than ticks, so its reach no longer falls with the frame rate. This engine's
	/// invention.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="Projectiles.Es1Bullet.RealTimeLife"/>.</para>
	/// <para>Disabled on an install that runs the expansion, whose gun rounds age in time (<see cref="ExpansionMakesUnnecessary"/>).</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> RealTimeRoundLife = new("tweak.es1_real_time_round_life", TweakCategory.Functional, defaultValue: true, recommendedValue: true,
		disabledWhen: ExpansionMakesUnnecessary, disabledReasonKey: ExpansionReasonKey);

	/// <summary>
	/// A flyer steps its type's speed along its nose per 40 ms rather than per tick, about Earthsiege 2's flyer speed at any
	/// frame rate. This engine's invention.
	/// <para>Defaults on, an exception to the retail-by-default rule, the user's choice. See
	/// <see cref="Sim.Es1FlyerFlight.Es2Speed"/>.</para>
	/// </summary>
	public static readonly TweakSettingDefinition<bool> Es2FlyerSpeed = new("tweak.es1_es2_flyer_speed", TweakCategory.Functional, defaultValue: true, recommendedValue: true);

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
	#endregion

	/// <summary>Every Metaltech: Earthsiege tweak setting, listed after the core's in its file.</summary>
	public static readonly IReadOnlyList<TweakSettingDefinition<bool>> All = new[] {
		PerspectiveTextureMapping, NearestOfferWins, Stereo, ExtendedDetailRange, FixCockpitEdgeFlicker, FixCrewCancelBay, SkipScreenPause,
		FixHitShakeGlitches, FixRhinoTopMount, RefreshWeaponArt, FixScrambleLights, FixGlanceCursor, SquashBayHercs, MuteWhilePaused, ProceedKeepsLevels, RealTimeRoundLife, Es2FlyerSpeed, DropDisabledOrderTarget, WingmanTakesLead, FixUnresponsiveSquadmates, FixCareerSaves, CareerOverStops, ShownChassisFollowsCareer,
	};

	/// <summary>
	/// The tweaks Metaltech: Earthsiege's Tweaks menu offers, those its code reads: of the core's,
	/// <see cref="TweakSettingDefinitions.HighResolutionWidescreen"/> (<see cref="View.Es1ScreenPresenter.Fit"/>),
	/// <see cref="TweakSettingDefinitions.SmootherTurretMovement"/> (<see cref="Sim.Es1Turret.Rounding"/>),
	/// <see cref="TweakSettingDefinitions.FasterKeyboardAiming"/> (<see cref="Input.Es1KeyboardAxes.Build"/>) and
	/// <see cref="TweakSettingDefinitions.MouseOutsideView"/> (<see cref="View.Es1MouseOrbit"/>), then all of its own
	/// (docs/herculan/planning.md#how-the-two-games-share-code).
	/// </summary>
	public static readonly IReadOnlyList<TweakSettingDefinition<bool>> Offered = new[] {
		TweakSettingDefinitions.HighResolutionWidescreen, TweakSettingDefinitions.SmootherTurretMovement,
		TweakSettingDefinitions.FasterKeyboardAiming, TweakSettingDefinitions.MouseOutsideView,
		PerspectiveTextureMapping, NearestOfferWins, Stereo, ExtendedDetailRange, FixCockpitEdgeFlicker, FixCrewCancelBay, SkipScreenPause,
		FixHitShakeGlitches, FixRhinoTopMount, RefreshWeaponArt, FixScrambleLights, FixGlanceCursor, SquashBayHercs, MuteWhilePaused, ProceedKeepsLevels, RealTimeRoundLife, Es2FlyerSpeed, DropDisabledOrderTarget, WingmanTakesLead, FixUnresponsiveSquadmates, FixCareerSaves, CareerOverStops, ShownChassisFollowsCareer,
	};
}
