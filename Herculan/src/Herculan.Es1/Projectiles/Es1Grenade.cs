using Herculan.Engine.Numerics;
using Herculan.Es1.Sim;

namespace Herculan.Es1.Projectiles;

/// <summary>
/// The grenade (<c>GrenadeVtable</c>, <c>ES1DBSIM 00090b7e</c>) (docs/es1/simulation/projectiles.md#the-grenade). The
/// launcher's dispatch calls <see cref="FireNoOp"/>, which launches nothing, and no reference to the constructor,
/// <c>Grenade_Construct</c> (<c>000078c4</c>), was found, so only the two stubs are here.
/// </summary>
public static class Es1Grenade {
	/// <summary><c>Grenade_FireNoOp</c> (<c>00007b44</c>): does nothing, as retail's.</summary>
	/// <param name="throwDistance">The throw distance.</param>
	/// <param name="machine">The firing machine.</param>
	/// <param name="angles">The launch angles.</param>
	/// <param name="muzzle">The muzzle's position.</param>
	/// <param name="subtype">The projectile subtype.</param>
	public static void FireNoOp(int throwDistance, IEs1SimObject machine, (short Pitch, short Roll, short Heading) angles,
			Vec3i muzzle, short subtype) {
		_ = (throwDistance, machine, angles, muzzle, subtype);
	}

	/// <summary><c>Grenade_TickNoOp</c> (<c>00007b47</c>): 0, so a grenade would never end.</summary>
	public static short TickNoOp() => 0;
}
