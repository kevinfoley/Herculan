using Herculan.Engine.Numerics;
using Herculan.Es1.Projectiles;

namespace Herculan.Es1.Sim;

/// <summary>
/// The simulator's globals a machine's tick reads and writes: the clock, the generator, the dwell jitter, the turret's
/// servo latches, the live object list, the structures, the zone's shapes and the pixel pick. Retail keeps each at a fixed address; the world owns one of these.
/// </summary>
public sealed class Es1SimGlobals {
	/// <summary>The tick length and the helpers that scale by it (<see cref="Es1SimClock"/>).</summary>
	public Es1SimClock Clock { get; } = new();

	/// <summary>
	/// The build the install runs (<see cref="Install.Es1Build"/>), which the host puts here before the first tick; the base
	/// game's until then.
	/// </summary>
	public Install.Es1Build Build { get; set; } = Install.Es1Build.Base;

	/// <summary>
	/// <c>Prefs_Options</c>, the simulator's options, which the host puts here before the first tick; none until then, when
	/// every option reads 0.
	/// </summary>
	public Input.Es1Preferences? Preferences { get; set; }

	/// <summary><c>DemoMode</c>, which <c>-D</c> sets when its tape opens; the host puts it here before the first tick.</summary>
	public bool DemoMode { get; set; }

	/// <summary>
	/// The battle set of the mission the command line names (<see cref="Shell.Es1SingleMission.BattleSetOf"/>), which
	/// <see cref="BattleSet"/> gives in place of option 17; null without one. <b>This engine's own:</b> it is kept apart
	/// from <see cref="Preferences"/> so that saving them never stores it as the picker's choice.
	/// </summary>
	public short? NamedMissionBattleSet { get; set; }

	/// <summary>
	/// The battle set the expansion's simulator runs in: option 17, which the shell's picker sets, unless
	/// <see cref="NamedMissionBattleSet"/> holds one.
	/// </summary>
	public byte BattleSet => (byte?)NamedMissionBattleSet ?? Preferences?[Input.Es1Preferences.BattleSetOption] ?? 0;

	/// <summary>
	/// The expansion's gun-round falloff gate, <see cref="BattleSet"/> not 0 or <see cref="DemoMode"/>
	/// (docs/es1/simulation/projectiles.md#the-expansions-gun-rounds).
	/// </summary>
	public bool GunRoundFalloff => BattleSet != 0 || DemoMode;

	/// <summary>
	/// The armour and shield <c>Bullet_StashDirectFireDamage</c> (<c>ES1XDBSIM 00004094</c>) stores at <c>000b6282</c> and
	/// <c>000b6284</c> for a subtype-9 round (docs/es1/simulation/projectiles.md#the-expansions-gun-rounds).
	/// </summary>
	public (short Armor, short Shield) DirectFireStash { get; set; }

	/// <summary>
	/// The simulation's generator at <c>000b5bd4</c>, which <c>Main_StaticInit</c> (<c>00057414</c>) seeds with
	/// <c>Math_RandomSeed</c> (<c>00063aa4</c>) from ES2's table and cursors, so it starts in the state ES2's port starts in
	/// (docs/es1/simulation/fixed-point-math.md#helpers-that-match, docs/es1/simulation/main-loop.md#functions).
	/// </summary>
	public SimRandom Random { get; } = new();

	/// <summary>
	/// The simulator's second generator at <c>000b5c48</c>, which <c>Main_StaticInit</c> seeds as it seeds
	/// <see cref="Random"/>, so it starts in the same state (docs/es1/simulation/main-loop.md#functions); a message post
	/// rolls its variant on it (docs/es1/simulation/cockpit-messages.md#posting). The clouds and the ground's specks,
	/// which retail also draws on it (docs/es1/formats/wld-world.md), draw on their own in this engine
	/// (<see cref="Scene.Es1Clouds"/>), so its state at a post is not retail's.
	/// </summary>
	public SimRandom PresentationRandom { get; } = new();

	/// <summary>
	/// <c>CockpitViewInstance</c> (<c>00092d1c</c>), the first cockpit built, which <c>ColorSchemePanels_LoadAll</c>
	/// stores when it is none (docs/es1/simulation/cockpit-panel.md#building-it); none before one is built.
	/// </summary>
	public View.Es1Cockpit? CockpitViewInstance { get; set; }

	/// <summary>
	/// <c>HddDisplayInstance</c> (<c>000944cc</c>), the Heads-Down Display last built, which <c>HddDisplay_Ctor</c> stores
	/// and <c>HddGauge_Name</c> reads (docs/es1/simulation/heads-down-display.md#the-display-object--hdddisplay_ctor-0003c258);
	/// none before one is built.
	/// </summary>
	public Hdd.Es1HddDisplay? HddDisplayInstance { get; set; }

	/// <summary>The speech slots and the lip-sync player (<see cref="Sound.Es1VoiceLines"/>), with no slots until the mission start's <see cref="Sound.Es1VoiceLines.InitSlots"/>.</summary>
	public Sound.Es1VoiceLines VoiceLines { get; } = new();

	/// <summary>
	/// The sound file's globals (<see cref="Sound.Es1Sound"/>), with no manager until the mission start's
	/// <see cref="Sound.Es1Sound.Init"/>. The host puts here the one the preferences' handlers were given at their load
	/// (<see cref="Input.Es1Preferences.Sound"/>), which comes before the world is built.
	/// </summary>
	public Sound.Es1Sound Sound { get; set; } = new();

	/// <summary><c>Music_Tick</c>'s song and its switch (<see cref="Es1Music"/>), with no song until the first frame's call.</summary>
	public Es1Music Music { get; } = new();

	/// <summary><c>Behaviour_DwellJitter</c> (<c>000bc426</c>).</summary>
	public Es1DwellJitter DwellJitter { get; } = new();

	/// <summary>The servo-sound helpers' latches and last angles (<see cref="Es1TurretServos"/>).</summary>
	public Es1TurretServos TurretServos { get; }

	/// <summary>The expansion's line of fire (<see cref="Es1PlayerFiringLine"/>), empty on a base install.</summary>
	public Es1PlayerFiringLine PlayerFiringLine { get; } = new();

	/// <summary><c>LiveObjectList</c>, the objects <see cref="AddLiveObject"/> has added, in the order added.</summary>
	public List<IEs1SimObject> LiveObjects { get; } = new();

	/// <summary>
	/// Script.dat header word 8 (<c>000bc4ac</c>), which picks the world file (docs/es1/formats/wld-world.md#which-file) and
	/// <c>Detection_ContactScanRange</c>'s range (docs/es1/simulation/world.md#small-functions).
	/// </summary>
	public short HeaderWord8 { get; set; }

	/// <summary>
	/// Script.dat header word 3 (<c>000bc4a2</c>), the mission's selector: the arm the player's think runs
	/// (docs/es1/simulation/mech-ai.md#the-players-think--mech_behaviourplayerthink-00015f80) and the question the status
	/// asks (docs/es1/simulation/mission-status.md#the-status--mission_status-0000f4e8).
	/// </summary>
	public short HeaderWord3 { get; set; }

	/// <summary>
	/// Script.dat header word 4 (<c>ES1XDBSIM 000c3fec</c>), which the expansion's status reads
	/// (docs/es1/simulation/mission-status.md#the-expansions-status); the base game's status does not.
	/// </summary>
	public short HeaderWord4 { get; set; }

	/// <summary>
	/// <c>MissionModeFlag</c> (<c>000bc4a0</c>), script.dat header word 2, the load's mode
	/// (docs/es1/formats/script-dat.md#the-header), which <see cref="FreeShots"/> tests for 0.
	/// </summary>
	public short MissionModeFlag { get; set; }

	/// <summary><c>UnlimitedAmmoFlag</c> (<c>000bc4a6</c>), script.dat header word 5, which <see cref="FreeShots"/> tests for 1.</summary>
	public short UnlimitedAmmoFlag { get; set; }

	/// <summary>
	/// Script.dat header word 6 (<c>000bc4a8</c>), which with <see cref="MissionModeFlag"/> 0 refuses the player's damage at
	/// 1 (docs/es1/simulation/mech-damage.md#the-damage-write--mech_componentdamagewrite-00013250).
	/// </summary>
	public short HeaderWord6 { get; set; }

	/// <summary>
	/// Script.dat header word 7 (<c>000bc4aa</c>), the difficulty <c>Damage_ScaleByDifficulty</c> reads
	/// (docs/es1/simulation/world.md#the-difficulty-scale--damage_scalebydifficulty-0001f82c).
	/// </summary>
	public short HeaderWord7 { get; set; }

	/// <summary>The difficulty <see cref="DifficultyIndex"/> takes in the base game while <see cref="MissionModeFlag"/> is not 0.</summary>
	public const int ModeDifficulty = 3;

	/// <summary>
	/// The difficulty the tables of <c>Damage_ScaleByDifficulty</c> and <c>Ai_FireAtPoint</c> are indexed by:
	/// <see cref="HeaderWord7"/>, or in the base game <see cref="ModeDifficulty"/> while <see cref="MissionModeFlag"/> is
	/// not 0 (docs/es1/simulation/world.md#the-difficulty-scale--damage_scalebydifficulty-0001f82c,
	/// docs/es1/simulation/ai-weapons.md, docs/es1/simulation/world.md#the-expansions-difficulty).
	/// </summary>
	public int DifficultyIndex => MissionModeFlag != 0 && !Build.IsExpansion ? ModeDifficulty : HeaderWord7;

	/// <summary>
	/// Whether the player's machine takes no damage: with <see cref="MissionModeFlag"/> 0 when <see cref="HeaderWord6"/> is
	/// 1, and otherwise, in the expansion only (<c>ES1XDBSIM 0001fcc8</c>), when <see cref="HeaderWord7"/> is 0
	/// (docs/es1/simulation/mech-damage.md#the-damage-write--mech_componentdamagewrite-00013250,
	/// docs/es1/simulation/world.md#the-expansions-difficulty).
	/// </summary>
	public bool PlayerTakesNoDamage => MissionModeFlag == 0 ? HeaderWord6 == 1 : Build.IsExpansion && HeaderWord7 == 0;

	/// <summary>
	/// The counter of <c>MissionPollTimer</c> (<c>000af79d</c>), the status poll's interval, which
	/// <see cref="Es1MissionStatus.Poll"/> counts down and reloads
	/// (docs/es1/simulation/mission-status.md#the-poll--mission_pollstatus-0000f454) and a machine running out of weapons
	/// raises (<see cref="Ai.Es1AiWeapons.ChooseWeapon"/>). It lies past the image's file bytes, so it starts at 0.
	/// </summary>
	public short MissionPollCountdown;

	/// <summary>
	/// The counter of <c>MissionAlertTimer</c> (<c>000af7a1</c>), the alert delay, which <see cref="Es1MissionStatus.Poll"/>
	/// counts down and loads when it arms the delay; 0 at load.
	/// </summary>
	public short MissionAlertCountdown;

	/// <summary>
	/// <c>MissionAlertArmed</c> (<c>000bc4b0</c>, an <c>int16</c> retail stores 1 and 0 in): set when the poll arms the
	/// alert delay, cleared by <c>Q</c>'s case (docs/es1/simulation/main-loop.md#commands--sim_dispatchcommand-00059df8);
	/// clear at load.
	/// </summary>
	public bool MissionAlertArmed { get; set; }

	/// <summary>
	/// <c>Mission_StatusRaised</c> (<c>000bc49a</c>), the status the poll last passed on, which <c>DBSim_SpawnMissionObjects</c>
	/// sets to −1 (<see cref="Es1World.StatusRaisedAtStart"/>).
	/// </summary>
	public short MissionStatusRaised;

	/// <summary><c>Mission_Box</c> (<c>000af7a4</c>), which the load fills from block 1's points (<see cref="Es1MissionScript.Box"/>).</summary>
	public Es1MissionBox MissionBox { get; set; }

	/// <summary>The palette module's cross fade (<see cref="View.Es1PaletteFade"/>).</summary>
	public View.Es1PaletteFade PaletteFade { get; } = new();

	/// <summary>The pitch gradient's colors and flags (<see cref="View.Es1PitchGradient"/>).</summary>
	public View.Es1PitchGradient PitchGradient { get; } = new();

	/// <summary>The impact palette and its switches (<see cref="View.Es1ImpactPalette"/>).</summary>
	public View.Es1ImpactPalette ImpactPalette { get; } = new();

	/// <summary><c>LiftStart_Pending</c> (<c>000b5bb0</c>), which <c>Sim_StartMission</c>'s step 14 sets (<see cref="Host.Es1LiftStart"/>).</summary>
	public bool LiftStartPending { get; set; }

	/// <summary>
	/// <c>LiftStart_FadeRemaining</c> (<c>00096cec</c>), 1 in the image: while set the ride steps the cross fade and keeps
	/// its answer here.
	/// </summary>
	public short LiftStartFadeRemaining { get; set; } = 1;

	/// <summary>
	/// <c>PitchGradient_Enabled</c> (<c>000928ec</c>), 1 in the image, which the lift start clears for its ride: the pitch
	/// gradient runs only while it is set (<see cref="View.Es1PitchGradient.Blend"/>).
	/// </summary>
	public bool PitchGradientEnabled { get; set; } = true;

	/// <summary>
	/// <c>PitchGradient_ForcedStep</c> (<c>000928ee</c>), which <c>Sim_StartMission</c> sets to 8 on both of step 14's
	/// branches: when not negative, the pitch gradient's next step, after which it is −1
	/// (<see cref="View.Es1PitchGradient.Blend"/>).
	/// </summary>
	public short PitchGradientForcedStep { get; set; }

	/// <summary><c>LocalPlayerMech</c> (<c>000b5b86</c>), which the simulation stores; none before it is built.</summary>
	public Es1Mech? LocalPlayerMech { get; set; }

	/// <summary><c>PlayerMech</c> (<c>000bc42a</c>), which the simulation stores; none before it is built.</summary>
	public Es1Mech? PlayerMech { get; set; }

	/// <summary>
	/// <c>MissionVars</c> (<c>000bc4b8</c>), the mission's flags (<see cref="Es1MissionScript.Flags"/>), which the
	/// out-of-action reports write (<see cref="Es1MissionGroup.ApplyOutOfAction"/>); empty until a world is spawned.
	/// </summary>
	public short[] MissionVars { get; set; } = [];

	/// <summary>
	/// <c>Salvage_Pairs</c> (<c>000bc4b4</c>) up to <c>Salvage_PairCount</c> (<c>000bc4b2</c>): the {weapon id, condition}
	/// pairs <see cref="QueueSalvage"/> has queued, which the results write (<see cref="Es1MissionResults.Write"/>);
	/// empty at load, as <c>DBSim_LoadScriptDat</c> zeroes the count.
	/// </summary>
	public List<(short Weapon, short Condition)> SalvagePairs { get; } = new();

	/// <summary>
	/// <c>Salvage_QueueWeapon</c> (<c>0001f7e8</c>)(pair) (docs/es1/simulation/world.md#small-functions): the pair stored at
	/// the count's place and the count up by 1, with no bound. Retail's array holds 50 pairs and a 51st is stored past it;
	/// the list here grows, so the results read back every pair queued, as retail's write reads them back from past the
	/// array.
	/// </summary>
	public void QueueSalvage(short weapon, short condition) => SalvagePairs.Add((weapon, condition));

	/// <summary>
	/// <c>MissionActions</c> (<c>000bc496</c>), block 5's actions (<see cref="Es1MissionScript.Actions"/>), which
	/// <see cref="Es1Actions.EvaluateTriggers"/> walks; empty until a world is spawned.
	/// </summary>
	public IReadOnlyList<Es1Action> MissionActions { get; set; } = [];

	/// <summary>
	/// <c>dat\MFORMS</c>'s formations, the table at <c>000bc44a</c> that <c>Mech_ApplyFormationOffset</c> reads
	/// (docs/es1/formats/formations-dat.md#where-a-member-stands), for <see cref="Ai.Es1Navigation.KeepFormation"/>; none
	/// until a world is spawned.
	/// </summary>
	public HercWorks.Core.Data.File.Dat.Sim.Es1MechFormations MechFormations { get; set; } = new();

	/// <summary><c>g_MechPool</c>'s machines in build order, which the blasts and the outnumbered damage walk from the end.</summary>
	public IReadOnlyList<Es1Mech> MechPool { get; set; } = [];

	/// <summary><c>g_FlyerPool</c> and its delete queue, empty until a world is spawned.</summary>
	public Es1FlyerPool Flyers { get; } = new();

	/// <summary>
	/// <c>dat\FFORMS</c>'s formations, the array at <c>000bc472</c> that <c>Flyer_ApplyFormationOffset</c> reads
	/// (docs/es1/formats/formations-dat.md#where-a-member-stands); none until a world is spawned.
	/// </summary>
	public HercWorks.Core.Data.File.Dat.Sim.Es1FlyerFormations FlyerFormations { get; set; } = new();

	/// <summary>
	/// <see cref="MissionModeFlag"/> 0 with <see cref="UnlimitedAmmoFlag"/> 1: the trigger's free-shot flag, which spares
	/// the rounds, and the energy turn's refund of the budget (docs/es1/simulation/weapon-mounts.md#energy--weaponmounts_arbitrateenergy-0000cc2c).
	/// </summary>
	public bool FreeShots => MissionModeFlag == 0 && UnlimitedAmmoFlag == 1;

	/// <summary>The player's think's latch and data link (<see cref="Es1PlayerThinkGlobals"/>).</summary>
	public Es1PlayerThinkGlobals PlayerThink { get; } = new();

	/// <summary>The enemy-sighted callout's globals (<see cref="Es1SensorGlobals"/>).</summary>
	public Es1SensorGlobals Sensors { get; } = new();

	/// <summary>
	/// <c>g_CenterTurretMode</c> (<c>000b5ba4</c>): the turret centres instead of following the twist and pitch. The tick's
	/// controls and <c>Player_PerFrameCockpitUpdate</c> both set it, so it lives with the globals both reach.
	/// </summary>
	public bool CenterTurretMode { get; set; }

	/// <summary>
	/// <c>EnergyMeter_Value</c> (<c>000af6fc</c>), the energy pool as <c>Player_PerFrameCockpitUpdate</c> hands it to the
	/// energy meter: (pool &lt;&lt; 10) / 10000.
	/// </summary>
	public int EnergyMeterValue { get; set; }

	/// <summary><c>Mech_LockTonePlay</c>'s latches (<see cref="Es1LockTone"/>).</summary>
	public Es1LockTone LockTone { get; } = new();

	/// <summary>
	/// <c>ObjectList_Add</c> (<c>0000db10</c>) on <c>LiveObjectList</c>: the object stored at the count's place and given
	/// that slot at <c>+0x45</c> (docs/es1/simulation/sim-object-base.md#the-live-object-list).
	/// </summary>
	public void AddLiveObject(IEs1SimObject simObject) {
		simObject.ListSlot = (short)LiveObjects.Count;
		LiveObjects.Add(simObject);
	}

	/// <summary><c>g_BasePool</c>, its delete queue and the structures' tables, empty until a world is spawned.</summary>
	public Es1BasePool Structures { get; } = new();

	/// <summary><c>Zone_ShapeCount</c> and <c>Zone_ShapeObjects</c>, the zone's placed shapes; empty until the zone is loaded.</summary>
	public Es1ZoneShapes ZoneShapes { get; set; } = Es1ZoneShapes.Empty;

	/// <summary>The pixel pick, which the gunsight's click arms and the 3D pass answers (<see cref="Es1ObjectPick"/>).</summary>
	public Es1ObjectPick ObjectPick { get; } = new();

	/// <summary>
	/// <c>g_ProjectilePool</c> and the rounds' type tables (<see cref="Es1ProjectilePool"/>); a pool with no tables until
	/// the world's load gives it its own.
	/// </summary>
	public Es1ProjectilePool Projectiles { get; set; } = new();

	/// <summary>The effect light manager (<see cref="Effects.Es1EffectLights"/>).</summary>
	public Effects.Es1EffectLights EffectLights { get; } = new();

	/// <summary><c>g_FlatObjPool</c> and <c>g_FlatShapes</c>, the ground shapes' places and shapes (<see cref="Effects.Es1FlatObjPool"/>).</summary>
	public Effects.Es1FlatObjPool FlatObjects { get; } = new();

	/// <summary>
	/// <c>g_ExplosionPool</c> and the impact effects' tables (<see cref="Effects.Es1ExplosionPool"/>); a pool with no
	/// tables until the world's load gives it its own, on <see cref="EffectLights"/> and <see cref="FlatObjects"/>.
	/// </summary>
	public Effects.Es1ExplosionPool Explosions { get; set; }

	/// <summary>
	/// <c>g_DebrisPool</c> and <c>DEBRIS.DAT</c>'s groups and shapes (<see cref="Effects.Es1DebrisPool"/>); a pool with no
	/// groups or shapes until the world's load gives it its own.
	/// </summary>
	public Effects.Es1DebrisPool Debris { get; set; } = new();

	/// <summary>
	/// The expansion's drop pods and their shapes (<see cref="Effects.Es1DropPodPool"/>); an empty pool with no shapes in the
	/// base game, and until the world's load gives the expansion its own.
	/// </summary>
	public Effects.Es1DropPodPool DropPods { get; set; } = new();

	/// <summary>
	/// The smoke emitters' and balls' pools and the balls' shapes (<see cref="Effects.Es1SmokePool"/>); with no shapes
	/// until the world's load gives it its own.
	/// </summary>
	public Effects.Es1SmokePool Smoke { get; set; } = new();

	/// <summary>
	/// <c>g_TSDetailBiasForMounts</c> (<c>000bc2b8</c>) as <c>ShapeDetail_ApplyDetailSetting</c> last set it, which a thrown
	/// gun keeps (<see cref="Es1WeaponMount.Destroy"/>): the host hands the applied detail setting's in; 0 until it does.
	/// </summary>
	public Func<int> MountDetailBias { get; set; } = () => 0;

	public Es1SimGlobals() {
		TurretServos = new Es1TurretServos(() => Sound);
		Explosions = new Effects.Es1ExplosionPool(EffectLights, FlatObjects);
	}
}

/// <summary>
/// <c>Behaviour_DwellJitter</c> (<c>000bc426</c>), the <c>int16</c> <c>Behaviour_SetState</c> steps by 13 a state change
/// (docs/es1/simulation/shields-and-behaviour-states.md#the-behaviour-block). It lies past the image's file bytes
/// (<c>0xadcd8</c> of <c>0xbdd40</c>), so it starts at 0, as ES2's does.
/// </summary>
public sealed class Es1DwellJitter {
	public short Value { get; private set; }

	/// <summary>The step <c>Behaviour_SetState</c> takes: 13 added, then the low four bits.</summary>
	public short Next() {
		Value += 0xd;
		return (short)(Value & 0xf);
	}
}

/// <summary>
/// An object with its orientation block at <c>+6</c> and its position at <c>+0x20</c>: a simulated object or a zone shape,
/// either of which the shot sweep can hand a shot's owner as the blocker of its line of fire
/// (docs/es1/simulation/world.md#shots-against-objects--sim_raycastobjectlist-0001f1d0).
/// </summary>
public interface IEs1Placed {
	/// <summary><c>+0x20</c>, the position.</summary>
	Vec3i Position { get; }
}

/// <summary>
/// An object of <c>LiveObjectList</c>, as far as <c>Mech_CollisionTest</c> (<c>00014174</c>,
/// docs/es1/simulation/mech-locomotion.md#collision--mech_collisiontest-00014174) and the sensor model
/// (docs/es1/simulation/sensor-model.md#the-fields) read and write it: the fields every simulated object shares and the
/// vtable slots they call, with the object base's answer (docs/es1/simulation/sim-object-base.md#the-base-classs-own-functions)
/// for a slot a class leaves to it.
/// </summary>
public interface IEs1SimObject : IEs1Placed {
	/// <summary><c>+0xa</c>, the heading.</summary>
	short Heading { get; }

	/// <summary><c>+0x45</c>, the slot <c>ObjectList_Add</c> gave it, which indexes the per-object byte tables.</summary>
	short ListSlot { get; set; }

	/// <summary><c>+0x8f</c>, radar-visible: an active radar has shown it up.</summary>
	bool RadarVisible { get; set; }

	/// <summary><c>+0x90</c>, the radar: the object emits while it is set.</summary>
	bool RadarOn { get; }

	/// <summary><c>+0x93</c>, destroyed.</summary>
	bool Destroyed { get; }

	/// <summary><c>+0x98</c>, engaged, which the sensor model sets for an enemy known within 50000.</summary>
	bool Engaged { get; set; }

	/// <summary><c>+0x9c</c>, the per-tick gate: while set, the sensor model runs none of the object's engagement action; its tick clears it last.</summary>
	bool EngagementGate { get; set; }

	/// <summary><c>+0x9d</c>, the player's machine.</summary>
	bool IsPlayer { get; }

	/// <summary><c>+0x9e</c>, immobilized.</summary>
	bool Immobilized { get; }

	/// <summary><c>+0xae</c>, collapsed: the death sequence has played out.</summary>
	bool Collapsed { get; }

	/// <summary>
	/// <c>+0xa0</c>, ES2's "scored a kill", which <see cref="Es1MissionGroup.AnyMemberScoredAKill"/> reads
	/// (docs/es1/simulation/mission-status.md#the-fields). Only the expansion's kill credit sets it, on a HERC
	/// (<see cref="Es1MechOutOfAction.CreditNeutralisedTarget"/>); every other object's stays clear.
	/// </summary>
	bool ScoredAKill => false;

	/// <summary>The descriptor of the behaviour block at <c>+0x47</c>, or null with none.</summary>
	Es1BehaviourDescriptor? BehaviourDescriptor { get; }

	/// <summary><c>+0x15c</c>, how many objects hold it as their target.</summary>
	short TargetHolders { get; set; }

	/// <summary>
	/// Its shape's radius, the <c>int16</c> <c>+8</c> of the dword <c>+4</c> of its instance <c>+0x2e</c>, which the gunsight's
	/// update reads for the target box (docs/es1/simulation/cockpit-gunsight-hud.md#the-state-block).
	/// </summary>
	short ShapeRadius { get; }

	/// <summary>Slot <c>+0x34</c>'s first triple, the point an aim at the object is taken to, from its position.</summary>
	Vec3i AimOffset { get; }

	/// <summary><c>+0x16c</c>, the engagement action, or null.</summary>
	Es1Action? EngagementAction { get; }

	/// <summary>The contacts <c>+0xbc</c>, the line-of-sight cache <c>+0x10c</c> and the two countdowns <c>+0x178</c> and <c>+0x17b</c>.</summary>
	Es1SensorTables Sensors { get; }

	/// <summary>Slot <c>+0x40</c>, the turret twist: the base's <c>SimObject_GetTorsoTwistAngleZero</c> (<c>0000d6d0</c>) answers 0.</summary>
	short TorsoTwistAngle => 0;

	/// <summary>
	/// Slot <c>+0x38</c>, the shield facing a bearing, which the AI's weapon choice weighs: the base's
	/// <c>SimObject_GetShieldByHeadingZero</c> (<c>0000d6c0</c>) answers 0.
	/// </summary>
	/// <param name="bearing">The bearing.</param>
	short GetShieldByHeading(short bearing) => 0;

	/// <summary>Slot <c>+0x3c</c>, the speed the AI's shot leads by: the base's <c>SimObject_GetSpeedZero</c> (<c>0000d6c8</c>) answers 0.</summary>
	short GetSpeed() => 0;

	/// <summary>
	/// Slot <c>+0x50</c>, how a candidate's combat rating compares with the object's, 0 to 2, which
	/// <see cref="Ai.Es1Targets.SelectTarget"/> indexes its weights by: the base's
	/// <c>SimObject_CompareCombatRatingStub</c> (<c>0000d730</c>) answers 1
	/// (docs/es1/simulation/sim-object-base.md#the-base-classs-own-functions).
	/// </summary>
	/// <param name="candidate">The object compared.</param>
	/// <param name="globals">The simulation's globals.</param>
	short CompareCombatRating(IEs1SimObject candidate, Es1SimGlobals globals) => 1;

	/// <summary>
	/// <c>+0x94</c>, do not take the player's selection, which <see cref="Ai.Es1Targets.IsTargetable"/> reads; only a
	/// HERC's squad orders write it, so it is clear on any other object.
	/// </summary>
	bool IgnorePlayerSelection => false;

	/// <summary>Slot <c>+0x48</c>, the sensor arc: the base's <see cref="Es1SensorModel.BearingInSensorArc"/>.</summary>
	bool BearingInSensorArc(short bearing) => Es1SensorModel.BearingInSensorArc(Heading, bearing);

	/// <summary>
	/// Slot <c>+0x4c</c>, the enemy-sighted callout, with the globals it reads and <c>PlayerMech</c>: the base's
	/// <c>SimObject_AiEnemySightedNoOp</c> (<c>0000e75c</c>) does nothing.
	/// </summary>
	/// <param name="sighted">The enemy sighted.</param>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="playerMech">The player's machine.</param>
	void AiEnemySighted(IEs1SimObject sighted, Es1SimGlobals globals, Es1Mech playerMech) {
	}

	/// <summary>
	/// Slot <c>+0x54</c>, taking fire, , which the shot sweep calls on an object a shot strikes: the base's
	/// <c>Mech_ShareContact</c> (<c>0000d760</c>), which leaves the damage unread and shares the attacker as a contact
	/// (<see cref="Es1SensorModel.ShareContact"/>,
	/// docs/es1/simulation/sim-object-base.md#the-base-classs-own-functions).
	/// </summary>
	/// <param name="damage">The damage.</param>
	/// <param name="attacker">The attacker.</param>
	/// <param name="globals">The simulation's globals.</param>
	void AiOnTakingFire(short damage, IEs1SimObject attacker, Es1SimGlobals globals) =>
		Es1SensorModel.ShareContact(this, attacker, globals);

	/// <summary>
	/// Slot <c>+0x68</c>, , which the shot sweep calls on a shot's owner when a zone shape or an object on its own side
	/// stops the shot short of its target
	/// (docs/es1/simulation/world.md#shots-against-objects--sim_raycastobjectlist-0001f1d0): the base's
	/// <c>SimObject_AiOnLineOfFireBlockedNoOp</c> (<c>0000d778</c>) does nothing
	/// (docs/es1/simulation/sim-object-base.md#the-base-classs-own-functions).
	/// </summary>
	/// <param name="blocker">What blocks the line of fire.</param>
	void AiOnLineOfFireBlocked(IEs1Placed blocker) {
	}

	/// <summary><c>+0x3f</c>, the group.</summary>
	Es1MissionGroup? Group { get; }

	/// <summary><c>+0x162</c>, the target class, 0 for a HERC.</summary>
	short TargetClass { get; }

	/// <summary>Slot <c>+0x60</c>, the body radius; an object whose radius is 0 blocks nothing.</summary>
	short BodyRadius { get; }

	/// <summary>Slot <c>+0x6c</c>: something ran into it.</summary>
	void RunInto();

	/// <summary>
	/// Slot <c>+0x64</c>, what the damage write tells the attacker that put the victim out of the fight: the base's
	/// <c>SimObject_CreditNeutralisedTargetNoOp</c> (<c>0000d774</c>) does nothing.
	/// </summary>
	/// <param name="alreadyImmobilized">Whether the victim was already immobilized.</param>
	/// <param name="victim">The object put out of the fight.</param>
	/// <param name="globals">The simulation's globals.</param>
	void CreditNeutralisedTarget(bool alreadyImmobilized, IEs1SimObject victim, Es1SimGlobals globals) {
	}

	/// <summary><c>+0x96</c>, the ECM spoof, which turns the missiles it fires off their aim (docs/es1/simulation/rockets.md#homing--rocket_homingsteer-00006eb4).</summary>
	bool EcmSpoofed { get; }

	/// <summary><c>+0x9b</c>, jamming, which an anti-radiation missile steers at.</summary>
	bool Jamming { get; }

	/// <summary><c>+0x9f</c>, disarmed, which keeps a shot that strikes it from the side that is not the shooter's off its slot <c>+0x54</c>.</summary>
	bool Disarmed { get; }

	/// <summary><c>+0xaf</c>, skip one weapon choice, which a flying electro-optical missile sets on the machine that fired it.</summary>
	bool SkipWeaponChoice { get; set; }

	/// <summary><c>+0x15e</c>, its own target, or null.</summary>
	IEs1SimObject? Target { get; }

	/// <summary><c>Context_GetTransform</c> of <c>+6</c>: the rotation from its angles, at its position.</summary>
	Transform3 Frame { get; }

	/// <summary>
	/// Slot <c>+0x24</c>, the hit test: the distance along the shot's ray at which it is struck, 0 for a miss.
	/// </summary>
	/// <param name="shot">The shot.</param>
	/// <param name="globals">The simulation's globals.</param>
	int HitTest(Es1Shot shot, Es1SimGlobals globals);

	/// <summary>
	/// Slot <c>+0x74</c> of the expansion's tables, the blast its <c>Damage_ExplosiveBlastSweep</c> hands each object in
	/// range (docs/es1/simulation/world.md#the-expansions-blasts). The default, <c>SimObject_ApplyExplosiveDamage</c>
	/// (<c>ES1XDBSIM 0000f0e0</c>): <see cref="DamageWrite"/>(<paramref name="attacker"/>, (radius − (distance − body
	/// radius)) × damage / radius, component 0), the distance <c>Math_DistanceBetweenPoints</c> from the position to the
	/// point, the figure an <c>int16</c> as the write takes it.
	/// </summary>
	/// <param name="attacker">The object that set the blast off, or null.</param>
	/// <param name="radius">The blast's radius.</param>
	/// <param name="point">The blast's center.</param>
	/// <param name="damage">The blast's damage.</param>
	/// <param name="globals">The simulation's globals.</param>
	void ApplyExplosiveDamage(IEs1SimObject? attacker, short radius, Vec3i point, short damage, Es1SimGlobals globals) =>
		ApplyDefaultExplosiveDamage(this, attacker, radius, point, damage, globals);

	/// <summary><c>SimObject_ApplyExplosiveDamage</c> (<c>ES1XDBSIM 0000f0e0</c>) on <paramref name="subject"/>, the default of <see cref="ApplyExplosiveDamage"/>.</summary>
	/// <param name="subject">The object the blast reaches.</param>
	/// <param name="attacker">The object that set the blast off, or null.</param>
	/// <param name="radius">The blast's radius.</param>
	/// <param name="point">The blast's center.</param>
	/// <param name="damage">The blast's damage.</param>
	/// <param name="globals">The simulation's globals.</param>
	static void ApplyDefaultExplosiveDamage(IEs1SimObject subject, IEs1SimObject? attacker, short radius, Vec3i point,
			short damage, Es1SimGlobals globals) {
		int distance = subject.Position.ApproxDistanceTo(point) - subject.BodyRadius;
		subject.DamageWrite(attacker, (short)((radius - distance) * damage / radius), 0, globals);
	}

	/// <summary>
	/// Slot <c>+0x78</c> of the expansion's tables, the damage write: <paramref name="damage"/> to
	/// <paramref name="component"/> (docs/es1/simulation/world.md#the-expansions-blasts).
	/// </summary>
	/// <param name="attacker">The object the damage is credited to, or null.</param>
	/// <param name="damage">The damage.</param>
	/// <param name="component">The component.</param>
	/// <param name="globals">The simulation's globals.</param>
	void DamageWrite(IEs1SimObject? attacker, short damage, short component, Es1SimGlobals globals);

	/// <summary>Slot <c>+0x44</c>, the damage, Q8 from 0, intact, to <c>0x100</c>.</summary>
	short OverallDamage { get; }

	/// <summary>
	/// Slot <c>+0x28</c>, the aim node: the node transform, in the object's own frame, whose translation a missile with no
	/// component steers at; null for none, which steers it at the position.
	/// </summary>
	Transform3? AimNodeTransform();

	/// <summary>
	/// The posed node, in the object's own frame, of a part, found through slot <c>+0x24</c> of the shape its instance
	/// holds; null for none, and for an object whose parts nothing reads by id.
	/// </summary>
	/// <param name="partId">The part's id.</param>
	Transform3? PartNodeTransform(int partId) => null;

	/// <summary>
	/// Slot <c>+0x58</c>: the component a missile fired from a point at given angles steers at, or −1.
	/// </summary>
	/// <param name="from">The point the missile fires from.</param>
	/// <param name="angles">The angles it fires at.</param>
	short ComponentNearestAim(Vec3i from, (short Pitch, short Roll, short Heading) angles);

	/// <summary>Slot <c>+0x5c</c>: where a component stands in the world.</summary>
	/// <param name="component">The component.</param>
	Vec3i ComponentPosition(short component);

	/// <summary>Slot <c>+0x70</c>: whether a missile of a subtype it fires has lock, so takes its target.</summary>
	/// <param name="subtype">The missile subtype.</param>
	bool MissileLockState(short subtype);
}
