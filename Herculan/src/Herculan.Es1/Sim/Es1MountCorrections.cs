using HercWorks.Core.Data.File.Dbsim;
using Herculan.Engine.Settings;
using Herculan.Es1.Settings;

namespace Herculan.Es1.Sim;

/// <summary>
/// Corrections to the mounts of two of the expansion's chassis, made to the parsed files as a mission loads them
/// (docs/es1/formats/chassis-dat.md#the-new-types-mounts). <b>This engine's own</b>: retail uses the files as they are.
/// </summary>
public static class Es1MountCorrections {
	/// <summary>The <c>MECHS.NAM</c> names of the chassis corrected.</summary>
	private const string Apocalypse = "APOCA", Diablo = "DIABLO";

	/// <summary>The components a mount hangs from: the front cockpit, the left shoulder and the right.</summary>
	private const byte Cockpit = 0, LeftShoulder = 4, RightShoulder = 5;

	/// <summary>The APOCALYPSE's side mounts, slots 0 to 7, each even slot paired with the next; slot 8 is the center's.</summary>
	private const int ApocalypseSideSlots = 8;

	/// <summary>Whether <see cref="AttachToOwnPart"/> is made, from <see cref="Es1TweakSettingDefinitions.FixMountParts"/>.</summary>
	public static bool FixMountParts => TweakSettings.Current.GetSettingValue(Es1TweakSettingDefinitions.FixMountParts);

	/// <summary>Whether <see cref="SwapSides"/> is made, from <see cref="Es1TweakSettingDefinitions.FixApocalypseMountSides"/>.</summary>
	public static bool FixApocalypseMountSides =>
		TweakSettings.Current.GetSettingValue(Es1TweakSettingDefinitions.FixApocalypseMountSides);

	/// <summary>
	/// Makes the corrections whose tweaks are on. The parts go first, on the files' own slots; the swap then moves each
	/// mount's part with it, so neither tweak changes what the other corrects.
	/// </summary>
	/// <param name="name">The chassis' <c>MECHS.NAM</c> name.</param>
	/// <param name="gunLayout">The chassis' gun layout, changed in place.</param>
	/// <param name="damage">The chassis' damage table, changed in place.</param>
	/// <param name="paperDoll">The chassis' paper doll, changed in place.</param>
	public static void Apply(string name, GunLayout? gunLayout, HercSimDamage? damage, PaperDollGraphic? paperDoll) {
		bool apocalypse = name.Equals(Apocalypse, StringComparison.OrdinalIgnoreCase);
		if ((apocalypse || name.Equals(Diablo, StringComparison.OrdinalIgnoreCase)) && FixMountParts) {
			AttachToOwnPart(gunLayout, damage);
		}

		if (apocalypse && FixApocalypseMountSides) {
			SwapSides(gunLayout, damage, paperDoll);
		}
	}

	/// <summary>
	/// Gives each mount's component the parent on the mount's own side: the left or right shoulder by the sign of the
	/// hardpoint's X, the cockpit for one on the center line.
	/// </summary>
	/// <param name="gunLayout">The gun layout read.</param>
	/// <param name="damage">The damage table changed.</param>
	internal static void AttachToOwnPart(GunLayout? gunLayout, HercSimDamage? damage) {
		foreach (var hardpoint in gunLayout?.Hardpoints ?? []) {
			if (Piece(damage, hardpoint.LoadoutSlot) is { } piece) {
				piece.ParentComponent = hardpoint.Offset[0] switch {
					< 0 => LeftShoulder,
					> 0 => RightShoulder,
					_ => Cockpit,
				};
			}
		}
	}

	/// <summary>
	/// Exchanges the slots of each left and right pair of the APOCALYPSE's mounts, which the shell's pictures place on the
	/// other side: the hardpoints' slots, and with them the parents and the paper doll's places, which go by slot.
	/// </summary>
	/// <param name="gunLayout">The gun layout changed.</param>
	/// <param name="damage">The damage table changed.</param>
	/// <param name="paperDoll">The paper doll changed.</param>
	internal static void SwapSides(GunLayout? gunLayout, HercSimDamage? damage, PaperDollGraphic? paperDoll) {
		foreach (var hardpoint in gunLayout?.Hardpoints ?? []) {
			if (hardpoint.LoadoutSlot < ApocalypseSideSlots) {
				hardpoint.LoadoutSlot ^= 1;
			}
		}

		for (int slot = 0; slot < ApocalypseSideSlots; slot += 2) {
			if (Piece(damage, slot) is { } first && Piece(damage, slot + 1) is { } second) {
				(first.ParentComponent, second.ParentComponent) = (second.ParentComponent, first.ParentComponent);
			}

			if (paperDoll?.Hardpoints is { } places && slot + 1 < places.Length) {
				(places[slot], places[slot + 1]) = (places[slot + 1], places[slot]);
			}
		}
	}

	/// <summary>The damage piece of a loadout slot's component, or null when the table has none.</summary>
	/// <param name="damage">The damage table.</param>
	/// <param name="slot">The loadout slot.</param>
	private static HercSimDamage.HercPiece? Piece(HercSimDamage? damage, int slot) =>
		damage?.ComponentData is { } pieces && Es1MechDamage.FirstMountComponent + slot < pieces.Length
			? pieces[Es1MechDamage.FirstMountComponent + slot]
			: null;
}
