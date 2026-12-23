using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Dbsim;
using HercWorks.Core.Data.File.Dts;
using Herculan.Engine.Anim;
using Herculan.Es1.Input;
using Herculan.Es1.View;
using Herculan.Es1.WeaponRows;

namespace Herculan.Es1.Sim;

/// <summary>
/// The machine's mount manager at <c>+0x198</c> (docs/es1/simulation/weapon-mounts.md#the-manager): the mount array with
/// its holes, and for the player's machine the three chains and the armed mount. Built by
/// <c>MechLoadout_ConstructWeaponMounts</c> (<c>0000c31c</c>) and, for the local manager, <c>WeaponMounts_CtorLocal</c>
/// (<c>0000c808</c>).
/// </summary>
public sealed class Es1WeaponMounts {
	/// <summary>
	/// The weapon id that builds no mount and leaves the slot empty: one past the base game's 17, and what a negative id
	/// becomes. The expansion keeps it, so its template 17 builds no mount.
	/// </summary>
	public const short NoWeapon = 17;

	/// <summary>The base game's projectile index meaning no record, which <c>ECM</c> carries.</summary>
	public const short NoProjectile = 20;

	/// <summary>The base game's projectile index meaning a rocket record looked up by the hardpoint's ammunition type.</summary>
	public const short RocketByAmmunition = 21;

	/// <summary>The expansion's <see cref="NoProjectile"/>, ES2's 33.</summary>
	public const short ExpansionNoProjectile = 33;

	/// <summary>The expansion's <see cref="RocketByAmmunition"/>, ES2's 34.</summary>
	public const short ExpansionRocketByAmmunition = 34;

	/// <summary>The ECM's weapon id, which no chain takes.</summary>
	public const short EcmWeapon = 13;

	/// <summary>The value <c>+0x1d</c> holds with no mount armed.</summary>
	public const int NoneArmed = 0xff;

	private Es1WeaponMounts(Es1WeaponMount?[] mounts, bool local, bool expansion) {
		Mounts = mounts;
		IsLocal = local;
		Expansion = expansion;
		Chains = local ? [new bool[mounts.Length], new bool[mounts.Length], new bool[mounts.Length]] : [];
	}

	/// <summary>Whether the expansion's manager code runs (docs/es1/simulation/weapon-mounts.md#the-expansions-manager).</summary>
	public bool Expansion { get; }

	/// <summary><c>+0x00</c> and <c>+0x04</c>, a mount per hardpoint record, null where none was built.</summary>
	public IReadOnlyList<Es1WeaponMount?> Mounts { get; }

	/// <summary>Whether this is the local manager (vptr <c>0009158a</c>), the player's; otherwise the base (<c>000912f2</c>).</summary>
	public bool IsLocal { get; }

	/// <summary><c>+0x1f</c>, <c>+0x25</c>, <c>+0x2b</c>: per chain, whether each mount is in it. Empty for the base manager.</summary>
	public IReadOnlyList<bool[]> Chains { get; }

	/// <summary><c>+0x1c</c>, the current chain.</summary>
	public int CurrentChain { get; private set; }

	/// <summary><c>+0x1d</c>, the armed mount, <see cref="NoneArmed"/> for none.</summary>
	public int Armed { get; private set; } = NoneArmed;

	/// <summary><c>+0x16</c>, the chain-changed byte.</summary>
	public bool ChainChanged { get; private set; }

	/// <summary>
	/// <c>+0x14</c>, TRACK's latch, which the turret's tracking and <c>Player_PerFrameCockpitUpdate</c> read
	/// (docs/es1/simulation/weapon-mounts.md#the-manager), and <see cref="PerFrameUpdate"/> copies from the console's
	/// <c>TRACK</c> each frame.
	/// </summary>
	public bool TrackLatch { get; private set; }

	/// <summary><c>+0x18</c>, single fire, which arming a row sets.</summary>
	public bool SingleFire { get; private set; }

	/// <summary><c>+0x31</c>, the range to the selected target the per-frame pass stores.</summary>
	public int Range { get; private set; }

	/// <summary>The rocket subtypes, which the lock flags and the rounds' counts are kept by.</summary>
	public const int MissileSubtypes = 5;

	/// <summary>
	/// <c>+0x06</c>, the five <c>int16</c> missile-lock flags, one per rocket subtype, which <see cref="MountIsReady"/> reads
	/// and the systems tick's lock (<see cref="Es1MechSystems"/>) clears and sets each tick.
	/// </summary>
	public short[] MissileLocks { get; } = new short[MissileSubtypes];

	/// <summary>
	/// The electro-optical launch's hold on the chain, <c>maybe_WeaponChain_EoHold</c> (<c>000b5bc6</c>) and
	/// <c>maybe_WeaponChain_EoStepPending</c> (<c>000b5bc8</c>), two globals in retail, which the simulation hands the
	/// player's manager. A manager with none reads both as clear and writes neither.
	/// </summary>
	public Es1ControlsState? ChainHold { get; set; }

	/// <summary><see cref="Armed"/> as the signed byte retail reads, −1 for none.</summary>
	public int ArmedIndex => (sbyte)Armed;

	/// <summary>
	/// <c>WeaponMounts_RoundsByMissileType</c> (<c>0000be6c</c>): the five counts zeroed, then each mount's rounds
	/// (<see cref="Es1WeaponMount.AmmunitionSubtype"/>) added to its subtype's count unless the subtype is
	/// <see cref="Es1WeaponMount.NotALauncher"/>. A subtype past the counts, which no retail record has, adds nothing,
	/// an engine guard.
	/// </summary>
	/// <param name="rounds">The counts filled.</param>
	public void RoundsByMissileType(short[] rounds) {
		Array.Clear(rounds);
		foreach (var mount in Mounts) {
			if (mount == null) {
				continue;
			}

			short subtype = mount.AmmunitionSubtype(out short count);
			if (subtype != Es1WeaponMount.NotALauncher && subtype >= 0 && subtype < rounds.Length) {
				rounds[subtype] += count;
			}
		}
	}

	/// <summary>
	/// <c>WeaponMounts_FindEcmMount</c> (<c>0000be04</c>)(manager): the first mount whose weapon is the ECM
	/// (<see cref="EcmWeapon"/>), or null.
	/// </summary>
	public Es1WeaponMount? FindEcmMount() => Mounts.FirstOrDefault(mount => mount?.WeaponId == EcmWeapon);

	/// <summary>
	/// <c>WeaponMounts_BuildGauges</c> (<c>0000c9b0</c>)(manager), from <c>Sim_StartMission</c>'s step 13: each mount's
	/// gauge factory (<see cref="Es1WeaponMount.CreateGauge"/>) on <c>CockpitViewInstance</c>.
	/// </summary>
	/// <param name="cockpit">The cockpit, <c>CockpitViewInstance</c>.</param>
	public void BuildGauges(Es1Cockpit cockpit) {
		foreach (var mount in Mounts) {
			mount?.CreateGauge(cockpit);
		}
	}

	/// <summary>
	/// <c>WeaponMounts_SelectByGauge</c> (<c>0000ca70</c>): the first mount whose gauge match passes; false when none
	/// does or it cannot be armed (<see cref="Es1WeaponMount.Selectable"/> clear); otherwise it is armed
	/// (<see cref="SetSelection"/>), single fire set, and true.
	/// </summary>
	/// <param name="gauge">The gauge.</param>
	public bool SelectByGauge(Es1WeaponGauge gauge) {
		for (int i = 0; i < Mounts.Count; i++) {
			if (Mounts[i] is { } mount && mount.MatchesGauge(gauge)) {
				if (!mount.Selectable) {
					return false;
				}

				SetSelection(i);
				SingleFire = true;
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// <c>WeaponMounts_SetSelection</c> (<c>0000cb00</c>): when the index is not the armed one, a linked mount whose
	/// hardpoint's partner offset is negative hands it to its partner, it is stored, and the electro-optical launch's
	/// pending step (<see cref="Es1ControlsState.MissileStepPending"/>) is cleared.
	/// </summary>
	/// <param name="index">The mount's index.</param>
	public void SetSelection(int index) {
		if (index == ArmedIndex) {
			return;
		}

		if (Mounts[index] is { Linked: true } mount && (sbyte)mount.Hardpoint.LinkPartnerOffset is < 0 and var offset) {
			index += offset;
		}

		Armed = (byte)index;
		if (ChainHold != null) {
			ChainHold.MissileStepPending = false;
		}
	}

	/// <summary>
	/// <c>WeaponMounts_StepSelection</c> (<c>0000cb54</c>): with a mount armed, from it by the step, wrapping below 0
	/// to the last mount and past the last to 0, to the first mount that can be armed, is unlinked or the first half of
	/// a pair (a positive partner offset), and is in the current chain, or back to the armed one; then
	/// <see cref="SetSelection"/>.
	/// </summary>
	/// <param name="step">The step.</param>
	public void StepSelection(int step) {
		int start = ArmedIndex;
		if (start < 0) {
			return;
		}

		int index = start;
		bool found;
		do {
			index += step;
			if (index < 0) {
				index = Mounts.Count - 1;
			} else if (index >= Mounts.Count) {
				index = 0;
			}

			found = Mounts[index] is { Selectable: true } mount
				&& (!mount.Linked || (sbyte)mount.Hardpoint.LinkPartnerOffset > 0)
				&& Chains[CurrentChain][index];
		} while (!found && index != start);

		SetSelection(index);
	}

	/// <summary>
	/// <c>WeaponMounts_SetChain</c> (<c>0000cf10</c>): when the chain is not the current one, it is stored, the
	/// selection stepped when the armed mount is not in it, and the chain handed to <c>CockpitViewInstance</c>'s
	/// console at <c>+0x1dd</c> (<see cref="Es1ConsoleButtons.SetChainNumber"/>).
	/// </summary>
	/// <param name="chain">The chain.</param>
	/// <param name="console">The console's buttons, or null.</param>
	public void SetChain(short chain, Es1ConsoleButtons? console) {
		if (chain == CurrentChain) {
			return;
		}

		CurrentChain = (sbyte)chain;
		if (ArmedIndex >= 0 && !Chains[CurrentChain][ArmedIndex]) {
			StepSelection(1);
		}

		console?.SetChainNumber(chain);
	}

	/// <summary>
	/// <c>WeaponMounts_XorChainBit</c> (<c>0000d180</c>): the mount's entry in the current chain flipped.
	/// </summary>
	/// <param name="index">The mount's index.</param>
	public void XorChainBit(int index) => Chains[CurrentChain][index] = !Chains[CurrentChain][index];

	/// <summary>
	/// <c>WeaponMounts_ToggleChainMember</c> (<c>0000d5e4</c>): the first mount whose hardpoint's row (signed byte
	/// <c>+7</c>) is the row and whose template's <c>int32</c> <c>+0x30</c> is above 0 has its chain entry flipped and,
	/// when its energy priority is 0, its wake slot called; true, or false when none matches.
	/// </summary>
	/// <param name="row">The hardpoint's row.</param>
	public bool ToggleChainMember(short row) {
		for (int i = 0; i < Mounts.Count; i++) {
			if (Mounts[i] is { } mount && (sbyte)mount.Hardpoint.FireChainNumber == row && mount.Template.Range > 0) {
				XorChainBit(i);
				if (mount.EnergyPriority == 0) {
					mount.Wake();
				}

				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// <c>WeaponMounts_ToggleLink</c> (<c>0000d41c</c>)(manager): with a mount armed, the link flipped on it and on the
	/// mount its hardpoint's partner offset names, when the offset is not 0, the partner exists and the two are the same
	/// weapon (the templates' <c>+0x56</c>, the weapon id). A partner index outside the array, which retail reads past
	/// and no retail <c>.GL</c> holds, is no partner, an engine guard.
	/// </summary>
	public void ToggleLink() {
		if (ArmedIndex < 0 || Mounts[ArmedIndex] is not { } armed) {
			return;
		}

		int offset = (sbyte)armed.Hardpoint.LinkPartnerOffset;
		int partner = ArmedIndex + offset;
		if (offset != 0 && partner >= 0 && partner < Mounts.Count && Mounts[partner] is { } other
				&& other.WeaponId == armed.WeaponId) {
			armed.Linked = !armed.Linked;
			other.Linked = !other.Linked;
		}
	}

	/// <summary><c>WeaponMounts_SetTrackLatch</c> (<c>0000d408</c>)(manager): <see cref="TrackLatch"/> set.</summary>
	public void SetTrackLatch() => TrackLatch = true;

	/// <summary>
	/// <c>WeaponMounts_IdleAllCapacitors</c> (<c>0000d1c4</c>)(manager): each mount's wake (<see cref="Es1WeaponMount.Wake"/>).
	/// </summary>
	public void IdleAllCapacitors() {
		foreach (var mount in Mounts) {
			mount?.Wake();
		}
	}

	/// <summary>The codes <see cref="HandleCommand"/> takes, set-1 scancodes from <c>WeaponMounts_CommandCodes</c> (<c>00091598</c>): <c>Z</c>, <c>B</c>, <c>W</c> and <c>Alt+W</c>.</summary>
	public const ushort IdleKey = 0x2c, NextChainKey = 0x30, NextWeaponKey = 0x11, PreviousWeaponKey = 0x211;

	/// <summary>The power-level codes: <c>-</c> and <c>=</c>, keypad <c>-</c> and keypad <c>+</c>; the second of each pair raises.</summary>
	public const ushort PowerDownKey = 0x0c, PowerUpKey = 0x0d, KeypadPowerDownKey = 0x4a, KeypadPowerUpKey = 0x4e;

	/// <summary><c>Alt+1</c> to <c>Alt+9</c>, which toggle rows 0 to 8 in the current chain.</summary>
	public const ushort FirstRowToggleKey = 0x202, LastRowToggleKey = 0x20a;

	/// <summary>
	/// <c>WeaponMounts_HandleCommand</c> (<c>0000d4b4</c>)
	/// (docs/es1/simulation/weapon-mounts.md#arming-chaining-and-linking): <see cref="IdleKey"/> runs
	/// <see cref="IdleAllCapacitors"/>; <see cref="NextChainKey"/> steps the current chain, 0 past 2, and sets the
	/// chain-changed byte; <see cref="NextWeaponKey"/> and <see cref="PreviousWeaponKey"/> step the selection by +1 and
	/// −1 and clear single fire; the power-level codes, with a mount armed, adjust its power level
	/// (<see cref="Es1WeaponMount.AdjustPowerLevel"/>), up on <see cref="PowerUpKey"/> and
	/// <see cref="KeypadPowerUpKey"/>; <see cref="FirstRowToggleKey"/> to <see cref="LastRowToggleKey"/> run
	/// <see cref="ToggleChainMember"/> with the row. True for those codes whatever they did, false for any other.
	/// </summary>
	/// <param name="code">The command code.</param>
	public bool HandleCommand(ushort code) {
		// Retail runs it on the player's local manager alone; a base manager has no chains, an engine guard.
		if (!IsLocal) {
			return false;
		}

		switch (code) {
			case IdleKey:
				IdleAllCapacitors();
				return true;
			case NextChainKey:
				// Retail steps +0x1c itself before it calls WeaponMounts_SetChain with the new chain, so SetChain finds the
				// chain unchanged and does nothing: no step off an armed mount the new chain leaves out, and no console
				// update until the per-frame pass copies the chain into the console's block on the chain-changed byte.
				CurrentChain = CurrentChain + 1 > 2 ? 0 : CurrentChain + 1;
				ChainChanged = true;
				return true;
			case NextWeaponKey or PreviousWeaponKey:
				StepSelection(code == NextWeaponKey ? 1 : -1);
				SingleFire = false;
				return true;
			case PowerDownKey or PowerUpKey or KeypadPowerDownKey or KeypadPowerUpKey:
				// A hole at the armed index, which retail calls through and the selection never rests on, is skipped, an
				// engine guard.
				if (ArmedIndex >= 0) {
					Mounts[ArmedIndex]?.AdjustPowerLevel(code is PowerUpKey or KeypadPowerUpKey);
				}

				return true;
			case >= FirstRowToggleKey and <= LastRowToggleKey:
				ToggleChainMember((short)(code - FirstRowToggleKey));
				return true;
			default:
				return false;
		}
	}

	/// <summary>
	/// <c>WeaponMounts_PerFrameUpdate</c> (<c>0000cf78</c>), from <c>Player_PerFrameCockpitUpdate</c>
	/// (docs/es1/simulation/weapon-mounts.md#the-per-frame-pass--weaponmounts_perframeupdate-0000cf78): with the
	/// electro-optical launch's step pending and its missile no longer flown, the selection stepped on and single fire
	/// cleared; the range stored and <see cref="AdvanceToReady"/>; then the console's block
	/// (<see cref="Es1ConsoleButtons.GetStateBlock"/>): with the chain-changed byte set it is cleared and the manager's
	/// chain put in the block, otherwise <see cref="SetChain"/> takes the block's; the block's tracking byte sets
	/// <see cref="TrackLatch"/> or clears it; its link byte runs <see cref="ToggleLink"/>; the link byte cleared and
	/// the block written back (<see cref="Es1ConsoleButtons.SetStateBlock"/>). Then for each mount, armed when it is
	/// the armed one, or when it is linked, neither destroyed nor unselectable, and its partner is the armed one; a
	/// linked mount that is destroyed or unselectable has its and its partner's link flipped and hands the selection to
	/// its partner; then its gauge push (<see cref="Es1WeaponMount.PushGaugeState"/>) with whether it is ready
	/// (<see cref="MountIsReady"/>), in the current chain and armed.
	/// </summary>
	/// <param name="range">The range to the target.</param>
	/// <param name="console"><c>CockpitViewInstance</c>'s <c>+0x1dd</c>; with none, which retail always has, the block's part is skipped.</param>
	/// <param name="clock">The sim clock.</param>
	public void PerFrameUpdate(int range, Es1ConsoleButtons? console, Es1SimClock clock) {
		// Retail calls it on the player's local manager alone; a base manager has no chains, an engine guard.
		if (!IsLocal) {
			return;
		}

		if (ChainHold is { MissileStepPending: true, MissileFlown: false }) {
			StepSelection(1);
			SingleFire = false;
		}

		Range = range;
		AdvanceToReady();

		if (console != null) {
			var block = console.GetStateBlock();
			if (!ChainChanged) {
				SetChain(block.Chain, console);
			} else {
				ChainChanged = false;
				block.Chain = (short)CurrentChain;
			}

			if (block.Tracking) {
				SetTrackLatch();
			} else {
				TrackLatch = false;
			}

			if (block.Link) {
				ToggleLink();
			}

			block.Link = false;
			console.SetStateBlock(block);
		}

		for (int i = 0; i < Mounts.Count; i++) {
			if (Mounts[i] is not { } mount) {
				continue;
			}

			bool armed = i == ArmedIndex;
			if (mount.Linked) {
				int partner = i + (sbyte)mount.Hardpoint.LinkPartnerOffset;
				if (!mount.Destroyed && mount.Selectable) {
					if (partner == ArmedIndex) {
						armed = true;
					}
				} else if (partner >= 0 && partner < Mounts.Count && Mounts[partner] is { } other) {
					// A partner outside the array or missing, which retail writes through and no retail .GL holds, is
					// skipped, an engine guard.
					mount.Linked = !mount.Linked;
					other.Linked = !other.Linked;
					SetSelection(partner);
				}
			}

			mount.PushGaugeState(MountIsReady(i, mount), Chains[CurrentChain][i], armed, clock);
		}
	}

	/// <summary>
	/// <c>WeaponMounts_MountIsReady</c> (<c>0000cdb0</c>)(manager, <paramref name="mount"/>)
	/// (docs/es1/simulation/weapon-mounts.md#readiness): the mount's ready slot (<see cref="Es1WeaponMount.CanFire"/>);
	/// then, with a range stored, <see cref="Es1WeaponMount.RangeAllows"/>; then its ammunition subtype is
	/// <see cref="Es1WeaponMount.NotALauncher"/>, the electro-optical 3, or one whose <see cref="MissileLocks"/> flag is
	/// set. A subtype past the five flags, which no retail record has, is not ready, an engine guard. The expansion's
	/// (<c>ES1XDBSIM 0000e618</c>) then answers a linked mount's partner's readiness, asked without following its link, so
	/// a linked pair is ready only together; a partner outside the array or missing, which retail asks through a null and
	/// no retail <c>.GL</c> holds, leaves the mount's own answer, an engine guard.
	/// </summary>
	/// <param name="index">The mount's index in <see cref="Mounts"/>.</param>
	/// <param name="mount">The mount.</param>
	/// <param name="partner">Whether this is the expansion's question to the partner, which follows no link.</param>
	public bool MountIsReady(int index, Es1WeaponMount mount, bool partner = false) {
		if (!mount.CanFire() || (Range != 0 && !mount.RangeAllows(Range))) {
			return false;
		}

		short subtype = mount.AmmunitionSubtype(out _);
		if (subtype != Es1WeaponMount.NotALauncher && subtype != Projectiles.Es1Rocket.ElectroOpticalSubtype
				&& !(subtype >= 0 && subtype < MissileLocks.Length && MissileLocks[subtype] != 0)) {
			return false;
		}

		if (!Expansion || partner || !mount.Linked) {
			return true;
		}

		int at = index + (sbyte)mount.Hardpoint.LinkPartnerOffset;
		return at < 0 || at >= Mounts.Count || Mounts[at] is not { } other || MountIsReady(at, other, partner: true);
	}

	/// <summary>
	/// <c>WeaponMounts_ChainReady</c> (<c>0000ce1c</c>)(manager, mount): ready without asking while single fire or the
	/// electro-optical hold (<see cref="Es1ControlsState.MissileFlown"/>) is set, otherwise <see cref="MountIsReady"/>. No
	/// mount, a hole the selection never rests on, is not ready, an engine guard. The expansion's (<c>ES1XDBSIM 0000e6e0</c>)
	/// also takes the mount's index, which it hands on.
	/// </summary>
	/// <param name="index">The mount's index in <see cref="Mounts"/>.</param>
	private bool ChainReady(int index) =>
		SingleFire || ChainHold?.MissileFlown == true || (Mounts[index] is { } mount && MountIsReady(index, mount));

	/// <summary>
	/// <c>WeaponMounts_AdvanceToReady</c> (<c>0000ce54</c>)(manager) (docs/es1/simulation/weapon-mounts.md#readiness): with a
	/// mount armed that <see cref="ChainReady"/> refuses, the selection stepped by +1 until a mount passes, which clears
	/// single fire; when the steps come back to the start, or pass the mount count by one, the original is put back.
	/// </summary>
	private void AdvanceToReady() {
		int start = ArmedIndex;
		if (start < 0 || ChainReady(start)) {
			return;
		}

		int steps = 0;
		do {
			StepSelection(1);
			if (ChainReady(ArmedIndex)) {
				SingleFire = false;
				return;
			}

			if (ArmedIndex == start) {
				break;
			}
		} while (steps++ <= Mounts.Count);

		Armed = (byte)start;
		SetSelection(start);
	}

	/// <summary>
	/// <c>WeaponMounts_FireTrigger</c> (<c>0000d2bc</c>)(manager, <paramref name="machine"/>, <paramref name="input"/>), from
	/// <c>Sim_PollPlayerInput</c> with the camera not driven
	/// (docs/es1/simulation/weapon-mounts.md#firing--weaponmounts_firetrigger-0000d2bc): with a mount armed, it and, when
	/// linked, the partner its hardpoint's offset names must both answer ready (<see cref="Es1WeaponMount.CanFire"/>) and
	/// then both take the trigger (<see cref="Es1WeaponMount.TriggerHeld"/>); then the armed mount fires
	/// (<see cref="Es1WeaponMount.Fire"/>) with <see cref="Es1SimGlobals.FreeShots"/>, single fire is cleared when it no
	/// longer answers ready, an electro-optical launcher (subtype 3) sets <see cref="Es1ControlsState.MissileStepPending"/>
	/// and <see cref="Es1ControlsState.MissileFlown"/>, and the partner fires the same way, single fire again cleared on the
	/// armed mount's answer. A partner outside the array, which retail reads past and no retail <c>.GL</c> holds, is none,
	/// an engine guard. The expansion's (<c>ES1XDBSIM 0000eb9c</c>) answers whether the armed mount fired, which its
	/// <c>Mech_PlayerFireTick</c> reads (<see cref="Es1PlayerFiringLine.FireTick"/>); the base game's answers nothing.
	/// </summary>
	/// <param name="globals">The simulation's globals.</param>
	/// <param name="machine">The machine firing.</param>
	/// <param name="input">The player's input block.</param>
	/// <returns>Whether the armed mount fired.</returns>
	public bool FireTrigger(Es1SimGlobals globals, Es1Mech machine, Es1PlayerInputBlock input) {
		if (ArmedIndex < 0 || Mounts[ArmedIndex] is not { } armed) {
			return false;
		}

		bool freeShot = globals.FreeShots;
		int at = ArmedIndex + (sbyte)armed.Hardpoint.LinkPartnerOffset;
		var partner = armed.Linked && at >= 0 && at < Mounts.Count ? Mounts[at] : null;
		if (!armed.CanFire() || (partner != null && !partner.CanFire())) {
			return false;
		}

		var latches = ChainHold?.Latches;
		if (!armed.TriggerHeld(input, latches) || (partner != null && !partner.TriggerHeld(input, latches))) {
			return false;
		}

		armed.Fire(freeShot, machine, globals);
		if (!armed.CanFire()) {
			SingleFire = false;
		}

		if (armed.AmmunitionSubtype(out _) == Projectiles.Es1Rocket.ElectroOpticalSubtype && ChainHold != null) {
			ChainHold.MissileStepPending = true;
			ChainHold.MissileFlown = true;
		}

		if (partner != null) {
			partner.Fire(freeShot, machine, globals);
			if (!armed.CanFire()) {
				SingleFire = false;
			}
		}

		return true;
	}

	/// <summary>
	/// The manager's energy slot, the weapons' share of the systems tick's pool
	/// (docs/es1/simulation/weapon-mounts.md#the-manager): the local manager's
	/// <c>WeaponMounts_ArbitrateEnergyWithSelection</c> (<c>0000c994</c>) serves the armed mount first, the base's
	/// <c>WeaponMounts_ArbitrateEnergyNoSelection</c> (<c>0000c5bc</c>) none, through <see cref="ArbitrateEnergy"/>.
	/// Answers the budget left. The expansion's two (<c>ES1XDBSIM 0000e1b8</c>, <c>0000dddc</c>) also take the machine,
	/// which they hand on.
	/// </summary>
	/// <param name="budget">The weapons' share of the pool.</param>
	/// <param name="machine">The machine.</param>
	/// <param name="globals">The simulation's globals.</param>
	public short EnergyTurn(short budget, Es1Mech machine, Es1SimGlobals globals) =>
		ArbitrateEnergy(IsLocal ? ArmedIndex : -1, budget, machine, globals);

	/// <summary>
	/// <c>WeaponMounts_ArbitrateEnergy</c> (<c>0000cc2c</c>)(manager, <paramref name="selection"/>, <paramref name="budget"/>)
	/// (docs/es1/simulation/weapon-mounts.md#energy--weaponmounts_arbitrateenergy-0000cc2c): up to the mount count of
	/// turns, each serving the selection while it is not negative and not yet served, otherwise the unserved mount whose
	/// energy priority (<see cref="Es1WeaponMount.EnergyPriority"/>) is highest, the first of equals; a served mount's pool
	/// turn (<see cref="Es1WeaponMount.PoolTurn"/>) is told whether a mount served before it ended its turn mid-charge
	/// and takes the budget, its answer the budget for the next; the walk stops at the first turn with no mount. With
	/// <see cref="Es1SimGlobals.FreeShots"/> the budget it was given is answered instead. The expansion's
	/// (<c>ES1XDBSIM 0000e454</c>, docs/es1/simulation/weapon-mounts.md#the-expansions-manager) fires a served mount whose
	/// <see cref="Es1WeaponMount.AutoFireDue"/> is set after its pool turn, a free shot under
	/// <see cref="Es1SimGlobals.FreeShots"/> on the player's machine, and answers the given budget only for that machine.
	/// </summary>
	/// <param name="selection">The mount served first, or negative for none.</param>
	/// <param name="budget">The weapons' share of the pool.</param>
	/// <param name="machine">The machine the mounts are on.</param>
	/// <param name="globals">The simulation's globals.</param>
	public short ArbitrateEnergy(int selection, short budget, Es1Mech machine, Es1SimGlobals globals) {
		bool refund = globals.FreeShots && (!Expansion || machine.IsPlayer);
		short given = budget;
		var served = new bool[Mounts.Count];
		bool midChargeSeen = false;
		for (int turn = 0; turn < Mounts.Count; turn++) {
			Es1WeaponMount? mount = null;
			int pick = -1;
			if (selection >= 0 && selection < Mounts.Count && !served[selection]) {
				pick = selection;
				mount = Mounts[selection];
			} else {
				for (int i = 0; i < Mounts.Count; i++) {
					if (!served[i] && Mounts[i] is { } candidate
							&& (mount == null || candidate.EnergyPriority > mount.EnergyPriority)) {
						mount = candidate;
						pick = i;
					}
				}
			}

			if (mount == null) {
				break;
			}

			served[pick] = true;
			budget = mount.PoolTurn(midChargeSeen, budget, globals.Clock);
			if (Expansion && mount.AutoFireDue) {
				mount.Fire(refund, machine, globals);
			}

			if (mount.MidCharge) {
				midChargeSeen = true;
			}
		}

		return refund ? given : budget;
	}

	/// <summary>
	/// The factory and, when <paramref name="local"/>, <c>WeaponMounts_CtorLocal</c>'s chains: for each hardpoint record in
	/// file order the weapon and ammunition type its <c>+0x17</c> slot indexes in <paramref name="fit"/> and
	/// <paramref name="ammunition"/>, and the class the weapon id picks
	/// (docs/es1/formats/weapons-dat-sim.md#the-projectile-index). The expansion's factory, <c>ES1XDBSIM 0000db3c</c>,
	/// builds ids 18 to 21 too and takes ES2's projectile codes (docs/es1/formats/weapons-dat-sim.md#the-expansions-load).
	/// </summary>
	/// <param name="local">Whether this is the player's machine, whose manager holds the chains.</param>
	/// <param name="hardpoints">The chassis' gun layout.</param>
	/// <param name="fit">The weapon in each loadout slot.</param>
	/// <param name="ammunition">The ammunition type in each loadout slot.</param>
	/// <param name="weapons">The weapon tables.</param>
	/// <param name="modelFor">The weapon model for a template and mounting code.</param>
	/// <param name="addThread">Adds an animation thread to the machine's shape.</param>
	/// <param name="expansion">Whether the expansion's factory builds the mounts.</param>
	public static Es1WeaponMounts Build(bool local, GunLayout? hardpoints, Func<int, short> fit, Func<int, short> ammunition,
			Es1Weapons weapons, Func<Weapons.WeaponMountTemplate, int, TSObject?> modelFor,
			Func<int, AnimationThread> addThread, bool expansion = false) {
		var records = hardpoints?.Hardpoints ?? [];
		var mounts = new Es1WeaponMount?[records.Length];
		for (int i = 0; i < records.Length; i++) {
			var hardpoint = records[i];
			short weapon = fit(hardpoint.LoadoutSlot);
			if (weapon < 0) {
				weapon = NoWeapon;
			}

			// The base game's ids past its 17 templates index the table past its end; the engine builds no mount for them.
			if (weapon == NoWeapon || weapon >= weapons.Templates.Length) {
				continue;
			}

			var template = weapons.Templates[weapon];
			var kind = weapon switch {
				3 or 18 => Es1MountKind.Elf,
				4 or 6 or 7 or 8 or 12 or 14 or 15 or 19 or 20 or 21 => Es1MountKind.Energy,
				5 => Es1MountKind.Grenade,
				13 => Es1MountKind.Ecm,
				_ => Es1MountKind.Ammunition,
			};

			var projectile = kind == Es1MountKind.Ecm
				? null
				: Projectile(weapons, template.ProjDatIndex, ammunition(hardpoint.LoadoutSlot), expansion);
			var model = hardpoint.MountingCode < Es1MechType.InvisibleMounting ? modelFor(template, hardpoint.MountingCode) : null;
			mounts[i] = new Es1WeaponMount(kind, weapon, hardpoint, template, projectile, model, addThread, expansion);
		}

		var manager = new Es1WeaponMounts(mounts, local, expansion);
		if (local) {
			manager.BuildChains();
		}

		return manager;
	}

	/// <summary>
	/// The projectile record the template's index names: none for <see cref="NoProjectile"/>,
	/// <c>Proj_LookupRecord</c>(ammunition type, rocket) for <see cref="RocketByAmmunition"/> with 5 read as 0, otherwise
	/// <c>Proj_LookupRecordByIndex</c>; null for an index past the records, where retail reads past the table
	/// (docs/es1/formats/weapons-dat-sim.md#open). The expansion's codes are ES2's.
	/// </summary>
	private static ProjectileData.Projectile? Projectile(Es1Weapons weapons, short index, short ammunition, bool expansion) {
		if (index == (expansion ? ExpansionNoProjectile : NoProjectile)) {
			return null;
		}

		if (index == (expansion ? ExpansionRocketByAmmunition : RocketByAmmunition)) {
			short subtype = ammunition == 5 ? (short)0 : ammunition;
			return Projectiles.Es1ProjectilePool.LookupRecord(weapons.Projectiles, subtype, Projectiles.Es1Rocket.RecordType);
		}

		return index >= 0 && index < weapons.Projectiles.Length ? weapons.Projectiles[index] : null;
	}

	/// <summary>
	/// <c>WeaponMounts_CtorLocal</c>'s chains: no mount armed, every mount but the ECM in chain I alone and the first of them
	/// armed, then <c>WeaponMounts_SetChain</c>(0) and the chain-changed byte set. The manager is a fresh zeroed allocation,
	/// so its current chain is already 0 and the set changes nothing.
	/// </summary>
	private void BuildChains() {
		Armed = NoneArmed;
		for (int i = 0; i < Mounts.Count; i++) {
			if (Mounts[i] is not { } mount || mount.WeaponId == EcmWeapon) {
				continue;
			}

			Chains[0][i] = true;
			if (Armed == NoneArmed) {
				Armed = i;
			}
		}

		CurrentChain = 0;
		ChainChanged = true;
	}
}
