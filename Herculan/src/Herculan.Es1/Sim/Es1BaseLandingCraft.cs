using HercWorks.Core.Data.Struct.Dbsim;
using HercWorks.Core.Io.Transform.Dbsim;
using Herculan.Engine.Content;
using Herculan.Engine.Numerics;
using Herculan.Es1.Ai;
using Herculan.Es1.Panels;
using Herculan.Es1.Projectiles;

namespace Herculan.Es1.Sim;

/// <summary>
/// What the expansion's landing craft fire, resolved once per mission: the weapon slots of <c>dat\lc_wpns</c>, which
/// <c>Base_LoadResources</c> (<c>ES1XDBSIM 00005000</c>) reads (docs/es1/formats/bases-dat.md#the-expansions-copy), and
/// the range and power of the weapon template the beam slots fire by.
/// </summary>
/// <param name="Slots">The <c>LC_WPNS.DAT</c> records; slot 0 is the launcher, slots 1 and 2 the beams.</param>
/// <param name="BeamRange">The template's range <c>+0x30</c>, the ray a beam slot fires.</param>
/// <param name="BeamPower">The template's <c>+0x38</c>, the power a beam slot fires at.</param>
public sealed record Es1LandingCraftArmament(IReadOnlyList<LcWeaponSlot> Slots, int BeamRange, short BeamPower) {
	/// <summary>The weapon id whose template the beam slots fire by, <c>WeaponMountTemplate_GetByWeaponId</c>'s literal 6, <c>LAS100</c>.</summary>
	public const int BeamTemplate = 6;

	/// <summary>
	/// <c>dat\lc_wpns</c> parsed, with <see cref="BeamTemplate"/>'s range and power. Null when the file is missing or holds
	/// fewer than <see cref="Es1BaseLandingCraft.SlotCount"/> records, where retail reads past the table, and the stations
	/// then fire nothing, an engine guard.
	/// </summary>
	/// <param name="content">The simulator's volumes.</param>
	/// <param name="templates">The weapon templates.</param>
	public static Es1LandingCraftArmament? Load(GameContent content,
			IReadOnlyList<HercWorks.Core.Data.File.Dat.Sim.Weapons.WeaponMountTemplate> templates) {
		if (new LcWeaponDataTransformer().Parse(content.Read("dat", "LC_WPNS.DAT"))
				is not { Entries: { Length: >= Es1BaseLandingCraft.SlotCount } slots }) {
			return null;
		}

		var template = BeamTemplate < templates.Count ? templates[BeamTemplate] : null;
		return new Es1LandingCraftArmament(slots, template?.Range ?? 0, template?.ShotCost ?? 0);
	}
}

/// <summary>One of the landing craft's three <c>0x1f</c>-byte station records at <c>+0x1c0</c>.</summary>
public sealed class Es1LandingCraftStation {
	/// <summary><c>+0x00</c>, three 8-byte slot records, one a weapon.</summary>
	public Es1LandingCraftSlot[] Slots { get; } = [new(), new(), new()];

	/// <summary><c>+0x19</c>, the counter of the retarget countdown record <c>+0x18</c>.</summary>
	public short RetargetCountdown;

	/// <summary><c>+0x1b</c>, the station's target.</summary>
	public IEs1SimObject? Target { get; set; }
}

/// <summary>One weapon slot's 8-byte record in a station.</summary>
public sealed class Es1LandingCraftSlot {
	/// <summary><c>+0x01</c>, the counter of the refire countdown record <c>+0x00</c>.</summary>
	public short RefireCountdown;

	/// <summary><c>+0x04</c>, the counter of the firing window's countdown record <c>+0x03</c>.</summary>
	public short WindowCountdown;

	/// <summary><c>+0x06</c>, the firing window's flag: set while the slot may fire.</summary>
	public bool WindowOpen { get; set; }
}

/// <summary>
/// The expansion's landing craft, type 10, a landed craft with three weapon stations round it that fire from one object
/// by turning its heading (docs/es1/simulation/structures.md#the-landing-craft--base_landingcraftthinktick-00003760).
/// </summary>
public static class Es1BaseLandingCraft {
	/// <summary>How many weapon slots a station runs, and so how many records <c>dat\lc_wpns</c> must hold.</summary>
	public const int SlotCount = 3;

	/// <summary>The first station's bearing off the heading, <c>0x1555</c> (30°), and the bearing between stations, <c>0x5554</c> (120°).</summary>
	public const short FirstStationBearing = 0x1555, StationSpacing = 0x5554;

	/// <summary>The cone either side of a station's heading its retarget passes, about 67°.</summary>
	public const short StationCone = 0x3000;

	/// <summary>The retarget's mask, <see cref="Es1Targets.OtherClassOnly"/>.</summary>
	public const short TargetMask = Es1Targets.OtherClassOnly;

	/// <summary>What a station's retarget countdown reloads with, about 3.9 s.</summary>
	public const short RetargetInterval = 10000;

	/// <summary>
	/// The firing window's reload by the flag it has just taken, shut then open, the pair at <c>00096d0c</c>, each plus
	/// <c>Math_RandomBelow</c> of the pair at <c>00096d10</c>: 5000 to 9999 counts, about 2 to 3.9 s.
	/// </summary>
	public static readonly short[] WindowBase = [5000, 5000], WindowSpread = [5000, 5000];

	/// <summary>The rocket subtype the launcher slot fires, the <c>EO</c> round, and the beam subtype the other two fire.</summary>
	public const short MissileSubtype = 3, BeamSubtype = 3;

	/// <summary>
	/// <c>Base_LandingCraftThinkTick</c> (<c>ES1XDBSIM 00003760</c>), slot <c>+0x1c</c> of the landing craft's table, for
	/// a standing craft (<see cref="Es1Base.Tick"/> hands a destroyed one to <c>Base_ThinkTick</c>): the heading turned by
	/// <see cref="FirstStationBearing"/>; each station's tick (<see cref="StationTick"/>), the heading then turned by
	/// <see cref="StationSpacing"/>; and the heading restored. Each turn clears the rotation word <c>+0x2c</c>.
	/// </summary>
	/// <param name="craft">The landing craft.</param>
	/// <param name="globals">The simulation's globals.</param>
	public static void ThinkTick(Es1Base craft, Es1SimGlobals globals) {
		short heading = craft.Heading;
		Turn(craft, (short)(heading + FirstStationBearing));
		var stations = craft.Stations ?? [];
		for (int index = 0; index < stations.Length; index++) {
			StationTick(craft, index, stations[index], globals);
			Turn(craft, (short)(craft.Heading + StationSpacing));
		}

		Turn(craft, heading);
	}

	/// <summary>
	/// One station:
	/// <list type="number">
	/// <item>on each expiry of its retarget countdown, its target <see cref="Es1Targets.SelectTargetExpansion"/>(craft,
	/// <see cref="StationCone"/>, <see cref="TargetMask"/>), off the heading as this station has turned it, and the
	/// countdown reloaded with <see cref="RetargetInterval"/>;</item>
	/// <item>with a target: the range <i>r</i> from the target's position to the craft's; the aim point, the target's
	/// position plus its slot <c>+0x34</c>'s offset (<see cref="IEs1SimObject.AimOffset"/>); the error,
	/// <c>Math_EulerToward</c> from the craft's position to it less the craft's angles;</item>
	/// <item>for each slot <i>s</i>, its component (<i>s</i> ≠ 0) + 2 × the station's index + 1. A component at its
	/// maximum skips the slot, and for the launcher, <i>s</i> = 0, sets the cell of sequence the station's index + 2,
	/// or 1 for station 2, to 1. Otherwise, on each expiry of the slot's window countdown its flag flips and the countdown
	/// reloads with <see cref="WindowBase"/> + <c>Math_RandomBelow</c>(<see cref="WindowSpread"/>) by the new flag; then the
	/// refire countdown is stepped, and at 0, with the window open, the yaw error in [−yaw arc, yaw arc), the pitch error in
	/// [−pitch arc, pitch arc) and <i>r</i> below the slot's range, the slot fires from its muzzle, its offset's X and Y
	/// turned by the heading (<c>Math_BuildRotation2D</c>, <c>Math_Rotate2DPoint</c>) and its Z as it stands, and the
	/// refire countdown reloads with the record's delay.</item>
	/// </list>
	/// The launcher (<see cref="FireLauncher"/>) and the beams (<see cref="FireBeam"/>) fire by the slot records of
	/// <see cref="Es1BasePool.LandingCraftArmament"/>; with none, which retail always has, no slot fires. A cell past the
	/// shape's sequences, which retail writes past its cell array, is not written, an engine guard.
	/// </summary>
	/// <param name="craft">The landing craft.</param>
	/// <param name="index">The station's index.</param>
	/// <param name="station">The station's state.</param>
	/// <param name="globals">The simulation's globals.</param>
	private static void StationTick(Es1Base craft, int index, Es1LandingCraftStation station, Es1SimGlobals globals) {
		var clock = globals.Clock;
		if (clock.CountdownTimerTick(ref station.RetargetCountdown) == 0) {
			station.Target = Es1Targets.SelectTargetExpansion(craft, StationCone, TargetMask, globals);
			station.RetargetCountdown = RetargetInterval;
		}

		if (station.Target is not { } target) {
			return;
		}

		int range = target.Position.ApproxDistanceTo(craft.Position);
		var aim = target.Position + target.AimOffset;
		var (pitch, _, yaw) = SimTrig.EulerToward(aim, craft.Position);
		short pitchError = (short)(pitch - craft.Rotation.X);
		short yawError = (short)(yaw - craft.Heading);
		var armament = globals.Structures.LandingCraftArmament;

		for (int s = 0; s < SlotCount; s++) {
			int component = (s != 0 ? 1 : 0) + index * 2 + 1;
			if (craft.ComponentDamage[component] == craft.Type.ComponentMaximum(component)) {
				int cell = index + 2 > 3 ? 1 : index + 2;
				if (s == 0 && cell < craft.CellFrames.Length) {
					craft.CellFrames[cell] = 1;
				}

				continue;
			}

			var slot = station.Slots[s];
			if (clock.CountdownTimerTick(ref slot.WindowCountdown) == 0) {
				slot.WindowOpen = !slot.WindowOpen;
				int phase = slot.WindowOpen ? 1 : 0;
				slot.WindowCountdown = (short)(WindowBase[phase] + globals.Random.NextBelow(WindowSpread[phase]));
			}

			if (armament is not { } fit) {
				continue;
			}

			var weapon = fit.Slots[s];
			if (clock.CountdownTimerTick(ref slot.RefireCountdown) != 0 || !slot.WindowOpen
					|| (ushort)(yawError + weapon.YawArc) >= (ushort)(weapon.YawArc * 2)
					|| (ushort)(pitchError + weapon.PitchArc) >= (ushort)(weapon.PitchArc * 2)
					|| range >= weapon.Range) {
				continue;
			}

			var (x, y) = Es1BitmapFill.Rotate2DPoint((weapon.OffsetX, weapon.OffsetY), Es1BitmapFill.Rotation2D(craft.Heading, shell: false));
			var muzzle = new Vec3i(craft.Position.X + x, craft.Position.Y + y, craft.Position.Z + weapon.OffsetZ);
			if (s == 0) {
				FireLauncher(craft, target, muzzle, globals);
			} else {
				FireBeam(craft, fit, aim, muzzle, globals);
			}

			slot.RefireCountdown = weapon.RefireDelay;
		}
	}

	/// <summary>
	/// The launcher slot: the station's target installed as the craft's <see cref="Es1Base.Target"/>, with the holder
	/// counts and <c>+0x97</c> as a HERC's install keeps them; <c>Rocket_Fire</c>(0, craft, the craft's angles, muzzle,
	/// <see cref="MissileSubtype"/>), which hands a subtype-3 round from a machine not the player's the machine's target;
	/// then the target uninstalled. The round leaves along the station's facing, and its lock brings it round.
	/// </summary>
	private static void FireLauncher(Es1Base craft, IEs1SimObject target, Vec3i muzzle, Es1SimGlobals globals) {
		craft.InstallTarget(target);
		Es1Rocket.Fire(globals, 0, craft, craft.Rotation, muzzle, MissileSubtype);
		craft.InstallTarget(null);
	}

	/// <summary>
	/// A beam slot: <c>Bullet_FireBurst</c>(the template's power, craft, its range, a frame at the muzzle pointed at the
	/// aim point by <c>Math_EulerToward</c> and <c>BuildEulerRotationMatrixQ14</c>, <see cref="BeamSubtype"/>).
	/// </summary>
	private static void FireBeam(Es1Base craft, Es1LandingCraftArmament armament, Vec3i aim, Vec3i muzzle, Es1SimGlobals globals) {
		var (pitch, roll, yaw) = SimTrig.EulerToward(aim, muzzle);
		var frame = Transform3.FromEuler(pitch, roll, yaw);
		frame.X = muzzle.X;
		frame.Y = muzzle.Y;
		frame.Z = muzzle.Z;
		Es1BeamTracer.FireBurst(globals, armament.BeamPower, craft, armament.BeamRange, frame, BeamSubtype);
	}

	/// <summary>The heading <c>+0xa</c> set and the rotation word <c>+0x2c</c> cleared.</summary>
	private static void Turn(Es1Base craft, short heading) {
		craft.Rotation = (craft.Rotation.X, craft.Rotation.Y, heading);
		craft.RotationWord = 0;
	}
}
