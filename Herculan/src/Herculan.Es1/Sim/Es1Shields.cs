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
	/// <c>Shield_Init</c> (<c>ES1DBSIM 0000fabc</c>): the capacity, an even balance, and the charge split between front and rear.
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
	/// Whether a side that the balance would charge above <paramref name="level"/> at full capacity holds no more than it.
	/// This engine's own, for <see cref="Mfd.Es1MfdStatusScreen.IgnoreUnchargedSide"/>.
	/// </summary>
	/// <param name="level">The charge a side must hold above.</param>
	public bool ChargedSideIsLow(short level) {
		int frontShare = SimMath.Q10MultiplyRounded(Capacity, Balance);
		return (frontShare > level && Front <= level) || (Capacity - frontShare > level && Rear <= level);
	}

	/// <summary>
	/// <c>Shield_BalanceAdjust</c> (<c>0000fae4</c>)(block, direction): the balance moved <see cref="BalanceStep"/>
	/// toward the front when asked to, toward the rear otherwise, held to [0, <see cref="FullBalance"/>].
	/// </summary>
	/// <param name="towardFront">Whether the balance moves toward the front.</param>
	public void BalanceAdjust(bool towardFront) =>
		Balance = (short)Math.Clamp(Balance + (towardFront ? BalanceStep : -BalanceStep), 0, FullBalance);

	/// <summary>
	/// <c>Shield_RechargeTick</c> (<c>0000fb2c</c>), the shields' share of the systems tick's pool: a grant added to the
	/// charge and the front slewed toward its share; answers the request less the grant
	/// (docs/es1/simulation/shields-and-behaviour-states.md#the-shields). Under the "Framerate-independent gameplay" setting
	/// the most granted and the slew are scaled by the tick (<see cref="Es1GameplayRate.Step"/>).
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
	/// <c>Mech_ShieldAbsorb_DirectFire</c> (<c>0000fca8</c>): the hit cylinder's test against the ray, and the facing
	/// shield's share of a hit; answers the entry distance, 0 for a miss
	/// (docs/es1/simulation/shields-and-behaviour-states.md#the-shields).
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
	/// The expansion's <c>Mech_ShieldAbsorb_Explosive</c> (<c>ES1XDBSIM 00011708</c>): the blast taken off one facing
	/// (docs/es1/simulation/world.md#the-expansions-blasts). The base game's (<c>0000fc6c</c>), with no known caller, answers
	/// nothing.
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
	/// <c>Shield_BalanceInputRead</c> (<c>0000fbb4</c>): one press of the shield display taken, and the readings written back
	/// to it (<see cref="Es1ShieldDisplay.SetStateBlock"/>)
	/// (docs/es1/simulation/shields-and-behaviour-states.md#the-shields). A capacity of 0, which retail's divide would fault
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
