using Herculan.Engine.Numerics;
using Herculan.Es1.EnergyShields;

namespace Herculan.Es1.Sim;

/// <summary>
/// A machine's shield block, the four <c>int16</c> at <c>+0x1b8</c> (docs/es1/simulation/shields-and-behaviour-states.md#the-shields):
/// the front and the rear charge, the balance between them and the capacity that caps the two together.
/// </summary>
public sealed class Es1Shields {
	/// <summary>The balance <c>Shield_Init</c> sets, even, and its top, all to the front.</summary>
	public const short EvenBalance = 0x200, FullBalance = 0x400;

	/// <summary>What <c>Shield_BalanceAdjust</c> moves the balance by.</summary>
	public const short BalanceStep = 0x66;

	/// <summary>The most <c>Shield_RechargeTick</c> grants a tick.</summary>
	public const short MaximumGrant = 4;

	/// <summary>The most the expansion's <c>Shield_RechargeTick</c> (<c>ES1XDBSIM 000115c8</c>) grants a tick, ES2's.</summary>
	public const short ExpansionMaximumGrant = 5;

	/// <summary>The step by which <c>Shield_RechargeTick</c> moves the front toward its share.</summary>
	public const short FrontSlew = 0x41;

	/// <summary>
	/// <c>Shield_Init</c> (<c>ES1DBSIM 0000fabc</c>), from <c>Mech_Constructor</c>'s step 6 with the type record's
	/// <c>+0xc0</c>: the capacity, the balance <see cref="EvenBalance"/>, and the front and the rear each half the
	/// capacity.
	/// </summary>
	/// <param name="capacity">The type record's shield capacity.</param>
	public Es1Shields(short capacity) {
		Capacity = capacity;
		Balance = EvenBalance;
		Rear = (short)(capacity >> 1);
		Front = (short)(capacity >> 1);
	}

	/// <summary><c>+0</c>, the front charge.</summary>
	public short Front { get; private set; }

	/// <summary><c>+2</c>, the rear charge.</summary>
	public short Rear { get; private set; }

	/// <summary><c>+4</c>, the balance, Q10 over 0 to <see cref="FullBalance"/>: the front's share of the charge.</summary>
	public short Balance { get; private set; }

	/// <summary><c>+6</c>, the capacity, which caps front + rear; nothing found writes it after <c>Shield_Init</c> (docs/es1/simulation/mech.md#open).</summary>
	public short Capacity { get; }

	/// <summary>
	/// <c>Shield_BalanceAdjust</c> (<c>0000fae4</c>)(block, direction): the balance moved <see cref="BalanceStep"/>
	/// toward the front when asked to, toward the rear otherwise, held to [0, <see cref="FullBalance"/>].
	/// </summary>
	/// <param name="towardFront">Whether the balance moves toward the front.</param>
	public void BalanceAdjust(bool towardFront) =>
		Balance = (short)Math.Clamp(Balance + (towardFront ? BalanceStep : -BalanceStep), 0, FullBalance);

	/// <summary>
	/// <c>Shield_RechargeTick</c> (<c>0000fb2c</c>)(block, <paramref name="request"/>), the shields' share of the systems
	/// tick's pool: the grant is the request held to at most <see cref="MaximumGrant"/>, or <see cref="ExpansionMaximumGrant"/>, and to the capacity less the
	/// charge, so a request below 0 would take charge back out of the shields, though the systems tick never passes one,
	/// its pool never falling under the reserve (docs/es1/simulation/mech-systems.md#the-systems-tick--mech_perticksystemsupdate-00014ee0); the front moves by
	/// <see cref="FrontSlew"/> toward its share, the charge plus the grant Q10 times the balance, and the rear holds the
	/// rest. Answers the request less the grant. Under the "Framerate-independent gameplay" setting the most granted and the
	/// slew are scaled by the tick (<see cref="Es1GameplayRate.Step"/>).
	/// </summary>
	/// <param name="request">What the pool offers the shields.</param>
	/// <param name="clock">The simulation clock.</param>
	/// <param name="expansion">Whether the simulator is the expansion's.</param>
	public short RechargeTick(short request, Es1SimClock clock, bool expansion) {
		short deficit = (short)(Capacity - (Front + Rear));
		short most = Es1GameplayRate.Step(expansion ? ExpansionMaximumGrant : MaximumGrant, clock);
		short granted = request > most - 1 ? most : request;
		if (deficit < granted) {
			granted = deficit;
		}

		short total = (short)(Front + Rear + granted);
		short front = Front;
		SimMath.RateLimitedMoveToward(ref front, (short)SimMath.Q10MultiplyRounded(total, Balance), Es1GameplayRate.Step(FrontSlew, clock));
		Front = front;
		Rear = (short)(total - front);
		return (short)(request - granted);
	}

	/// <summary>
	/// <c>Mech_ShieldAbsorb_DirectFire</c> (<c>0000fca8</c>)
	/// (docs/es1/simulation/shields-and-behaviour-states.md#the-shields): the point (0, 0, the center height) through
	/// the transform into the machine's frame in the ray's, where the ray runs along +Y. Its Y below the ray's length,
	/// unsigned, and its off-axis <c>Math_FastMagnitude2D</c> <i>m</i> plus the radius below twice the radius in their
	/// low 16 bits, unsigned, make a hit: the facing is the front, or the rear when the muzzle in the machine's frame
	/// has a Y below 1, and min(the damage, its charge) comes off both. Answers Y − (radius − <i>m</i>) + 1, or 1 when
	/// that is not past 1, the entry distance; 0 for a miss.
	/// </summary>
	/// <param name="damage">The damage, reduced by what the shields take.</param>
	/// <param name="length">The ray's length.</param>
	/// <param name="toMuzzle">The machine's frame in the ray's.</param>
	/// <param name="centerHeight">The shield center's height.</param>
	/// <param name="radius">The shield's radius.</param>
	public int AbsorbDirectFire(ref short damage, int length, in Transform3 toMuzzle, short centerHeight, short radius) {
		var center = toMuzzle.TransformPoint(0, 0, centerHeight);
		if ((uint)center.Y >= (uint)length) {
			return 0;
		}

		short m = (short)SimMath.FastMagnitude2D(center.X, center.Z);
		if (unchecked((ushort)(m + radius)) >= unchecked((ushort)(radius * 2))) {
			return 0;
		}

		bool rear = toMuzzle.Inverted().Y < 1;
		short charge = rear ? Rear : Front;
		short taken = damage < charge ? damage : charge;
		if (taken != 0) {
			damage -= taken;
			if (rear) {
				Rear -= taken;
			} else {
				Front -= taken;
			}
		}

		int inside = (short)(radius - m);
		return inside < center.Y ? center.Y - inside + 1 : 1;
	}

	/// <summary>
	/// The expansion's <c>Mech_ShieldAbsorb_Explosive</c> (<c>ES1XDBSIM 00011708</c>)(block, <paramref name="damage"/>,
	/// <paramref name="front"/>) (docs/es1/simulation/world.md#the-expansions-blasts): <c>Math_Q10Multiply</c>(1000,
	/// damage) off the front charge, or the rear's when <paramref name="front"/> is false; a charge taken below 0 is held
	/// at 0 and answers its overflow × <c>0x400</c> / 1000, and otherwise the answer is 0. The base game's
	/// (<c>0000fc6c</c>), which nothing reaches, answers nothing.
	/// </summary>
	/// <param name="front">Whether the blast's bearing picked the front.</param>
	/// <param name="damage">The blast's damage.</param>
	/// <returns>The damage that passes the shield.</returns>
	public short AbsorbExplosive(bool front, short damage) {
		int charge = (front ? Front : Rear) - (short)SimMath.Q10MultiplyRounded(1000, damage);
		short left = (short)charge;
		short passed = 0;
		if (left < 0) {
			passed = (short)(left * -0x400 / 1000);
			left = 0;
		}

		if (front) {
			Front = left;
		} else {
			Rear = left;
		}

		return passed;
	}

	/// <summary>
	/// <c>Shield_BalanceInputRead</c> (<c>0000fbb4</c>)(block), from <c>Player_PerFrameCockpitUpdate</c>, on the shield
	/// display at <c>CockpitViewInstance</c>'s <c>+0x1e5</c>: a copy of its state block; a front press moves the
	/// balance toward the front (<see cref="BalanceAdjust"/>) and is cleared, or else a rear press toward the rear;
	/// then the readings (front ≪ 10) / capacity and (rear ≪ 10) / capacity and the balance go into the copy, which is
	/// handed back (<see cref="Es1ShieldDisplay.SetStateBlock"/>). A capacity of 0, which retail's divide would fault
	/// on, reads 0, an engine guard.
	/// </summary>
	/// <param name="display">The shield display.</param>
	public void BalanceInputRead(Es1ShieldDisplay display) {
		var block = display.GetStateBlock();
		if (block.FrontPressed) {
			BalanceAdjust(true);
			block.FrontPressed = false;
		} else if (block.RearPressed) {
			BalanceAdjust(false);
			block.RearPressed = false;
		}

		block.FrontReading = Capacity == 0 ? 0 : (Front << 10) / Capacity;
		block.RearReading = Capacity == 0 ? 0 : (Rear << 10) / Capacity;
		block.Balance = Balance;
		display.SetStateBlock(block);
	}
}
