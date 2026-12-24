using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Dbsim;
using Herculan.Engine.Numerics;

namespace Herculan.Es1.Sim;

/// <summary>
/// One component's 18-byte piece of a machine's <c>.DMG</c> table, the machine's own copy
/// (docs/es1/formats/dmg-damage-file.md#the-damage-header): the file's eight bytes and dependent list, and the anchor
/// <c>HercPiece_BindComponentAnchors</c> (<c>00009b28</c>) binds from the <c>.COL</c> model.
/// </summary>
public sealed class Es1DamagePiece {
	/// <summary><c>+0</c>, the armor.</summary>
	public short Armor { get; init; }

	/// <summary><c>+3</c>, the shape's cell sequence the component drives, negative for none.</summary>
	public sbyte Sequence { get; init; }

	/// <summary><c>+4</c>, the component it hangs off, which its loss cascades from; −1 for none.</summary>
	public sbyte Parent { get; init; }

	/// <summary><c>+5</c>, the flags: bit 0 cascades the loss, bit 1 lights smoke, bit 2 is the cascade's big explosion.</summary>
	public byte Flags { get; init; }

	/// <summary><c>+6</c> and <c>+8</c>, the dependents: each internal's spill weight and index.</summary>
	public (short Weight, short Internal)[] Dependents { get; init; } = [];

	/// <summary><c>+0xc</c>, the part id of the node the anchor rides; 0 until bound.</summary>
	public short AnchorPart { get; set; }

	/// <summary><c>+0xe</c>, the anchor, its cluster's bound center; null until bound, where retail holds a null pointer.</summary>
	public (short X, short Y, short Z)? AnchorPoint { get; set; }

	/// <summary>
	/// A copy of a piece, as <c>HercPiece_ReadRecord</c> reads it and <c>HercPiece_CopyRecord</c> (<c>000098e8</c>)
	/// copies it, with its parent replaced by the new one when one is given. A dependent whose index
	/// <c>HercWorks.Core</c> has no name for reads as internal −1, which no array holds.
	/// </summary>
	/// <param name="piece">The record copied.</param>
	/// <param name="parent">The new parent, or null to keep the record's.</param>
	public static Es1DamagePiece From(HercSimDamage.HercPiece piece, sbyte? parent = null) => new() {
		Armor = piece.Armor,
		Sequence = (sbyte)(piece.DebrisFlags >> 8),
		Parent = parent ?? (sbyte)piece.ParentComponent,
		Flags = piece.DestructionFlags,
		Dependents = (piece.MappedInternals ?? []).Select(d => (d.SpillWeight, d.InternalsId?.Id ?? (short)-1)).ToArray(),
	};
}

/// <summary>
/// A machine's damage header, <c>+0x19c</c> (docs/es1/formats/dmg-damage-file.md#the-damage-header), with the
/// functions of the damage arrays' object file (docs/es1/simulation/component-damage.md): the internals' and the
/// components' damage, the occupancy flags, the <c>.DMG</c> table's pieces and maxima and the <c>.COL</c> model. Damage
/// counts up from 0; −1 is a destroyed entry.
/// </summary>
public sealed class Es1DamageHeader {
	/// <summary>The counts <c>Mech_Constructor</c> passes <c>Component_AllocDamageArrays</c>: 21 internals and 28 components.</summary>
	public const int InternalCount = 21, ComponentCount = 28;

	/// <summary>A destroyed entry.</summary>
	public const short Destroyed = -1;

	/// <summary>What <c>Component_DestroyAndCascade</c> gives a lost component's dependents.</summary>
	public const short FinishOff = 32000;

	/// <summary>A full reading, Q8.</summary>
	public const short Full = 0x100;

	/// <summary>The cell a component whose armor is gone with dependents standing shows, and a lost component's.</summary>
	public const short ArmorGoneCell = 1, LostCell = 2;

	/// <summary>The explosion types a lost component makes: the ordinary one and its flags' bit 2's, the cascade's big one.</summary>
	public const short ComponentExplosion = 10, BigExplosion = 0x11;

	/// <summary>The debris group of <c>000bc1c0</c> every lost component throws.</summary>
	public const int LostDebrisGroup = 3;

	/// <summary>The smoke kind a lost component whose flags' bit 1 is set lights.</summary>
	public const short LostSmokeKind = 0;

	private readonly Es1DamagePiece[] _pieces;
	private readonly short[] _maxima;
	private readonly List<short> _queue = new();

	/// <summary>
	/// <c>Component_AllocDamageArrays</c> (<c>00009b8c</c>) and <c>Component_LinkMaxRefData</c> (<c>00009c28</c>)
	/// (docs/es1/formats/dmg-damage-file.md#the-damage-header): the damage zeroed, every occupancy flag set, and the
	/// table and model bound to the owner.
	/// </summary>
	/// <param name="owner">The object the header belongs to.</param>
	/// <param name="table">The damage table.</param>
	/// <param name="model">The collision model.</param>
	/// <param name="internals">The internal count.</param>
	/// <param name="components">The component count.</param>
	/// <remarks>
	/// Engine guard: retail's maxima array holds only the file's entries, so on a file with fewer than
	/// <paramref name="internals"/> (<c>SPIDER</c>) it reads and writes past it
	/// (docs/es1/simulation/damage-readouts.md#the-tenth-mount-pair). This one is padded with zeros to take both.
	/// </remarks>
	public Es1DamageHeader(IEs1SimObject owner, HercSimDamage table, ColliderNode[] model, int internals = InternalCount,
			int components = ComponentCount) {
		Owner = owner;
		Model = model;
		Internals = internals;
		Components = components;
		InternalDamage = new short[internals];
		ComponentDamage = new short[components];
		Occupied = new bool[components];
		_pieces = (table.ComponentData ?? []).Select(piece => Es1DamagePiece.From(piece)).ToArray();
		var maxima = (table.Internals ?? []).Select(i => i.Armor).ToArray();
		_maxima = new short[Math.Max(maxima.Length, internals)];
		maxima.CopyTo(_maxima, 0);
		Array.Fill(Occupied, true);
	}

	/// <summary><c>+0x1a</c>, the internals' count.</summary>
	public int Internals { get; }

	/// <summary><c>+0x18</c>, the components' count.</summary>
	public int Components { get; }

	/// <summary><c>+0</c>, the internals' damage.</summary>
	public short[] InternalDamage { get; }

	/// <summary><c>+4</c>, the components' damage.</summary>
	public short[] ComponentDamage { get; }

	/// <summary><c>+8</c>, the occupancy flags: a component whose flag is clear is not struck, placed or written.</summary>
	public bool[] Occupied { get; }

	/// <summary><c>+0x10</c>, the <c>.COL</c> model, the machine's own; the loadout's join replaces the mounts' clusters.</summary>
	public ColliderNode[] Model { get; private set; }

	/// <summary><c>+0x14</c>, the object the header belongs to.</summary>
	public IEs1SimObject Owner { get; }

	/// <summary>
	/// <see cref="Owner"/> as a HERC, which the cascade's cell frames, smoke and part nodes are read on. A flyer's
	/// cascade reaches none of them on <c>SKIMMER</c> (docs/es1/simulation/flyers.md#hits-and-death); a flyer type
	/// that would, which no retail file has, still reaches none here, an engine guard.
	/// </summary>
	private Es1Mech? Machine => Owner as Es1Mech;

	/// <summary>
	/// <c>ComponentCascade_EffectLatch</c> (<c>000af140</c>): one fire and one explosion a cascade. Retail's is one global;
	/// <see cref="ApplyDamageAndCascade"/> clears it at each cascade's head and nothing else is known to read it, so one per
	/// header holds the same.
	/// </summary>
	public bool EffectLatch { get; private set; }

	/// <summary>A component's piece, or null past the table, where retail reads past it.</summary>
	/// <param name="component">The component.</param>
	public Es1DamagePiece? Piece(int component) =>
		component >= 0 && component < _pieces.Length ? _pieces[component] : null;

	/// <summary>An internal's maximum, the table's <c>+4</c> array; 0 outside it, an engine guard.</summary>
	/// <param name="index">The internal.</param>
	public short Maximum(int index) => index >= 0 && index < _maxima.Length ? _maxima[index] : (short)0;

	/// <summary>
	/// Whether the expansion's <see cref="AddDamage"/> passes on the damage left past the maximum, ES2's excess, in place
	/// of the expansion's entry less the maximum. <b>This engine's own</b>, from
	/// <see cref="Settings.Es1TweakSettingDefinitions.FixExpansionInternalDamage"/>; the base game's path does not read it.
	/// </summary>
	public static bool FixExpansionSpill =>
		Engine.Settings.TweakSettings.Current.GetSettingValue(Settings.Es1TweakSettingDefinitions.FixExpansionInternalDamage);

	private bool IsOccupied(int component) => component >= 0 && component < Components && Occupied[component];

	private short Internal(int index) => index >= 0 && index < Internals ? InternalDamage[index] : (short)0;

	private short Component(int index) => index >= 0 && index < Components ? ComponentDamage[index] : (short)0;

	/// <summary>
	/// <c>Component_AddDamage</c> (<c>00009c88</c>) (docs/es1/formats/dmg-damage-file.md#the-damage-header): adds
	/// damage to an entry not already destroyed; one that reaches the maximum becomes <see cref="Destroyed"/> and passes
	/// the excess back. Answers whether the entry is negative. The expansion's, <c>ES1XDBSIM 0000b2f8</c>, passes back a
	/// spill that is never positive (docs/es1/simulation/component-damage.md#the-expansions-damage-add), unless
	/// <paramref name="fixSpill"/>.
	/// </summary>
	/// <param name="damage">The damage added; receives the excess when the entry reaches the maximum.</param>
	/// <param name="maximum">The entry's maximum.</param>
	/// <param name="entry">The entry's damage word.</param>
	/// <param name="expansion">Whether the expansion's code runs.</param>
	/// <param name="fixSpill">Whether the expansion's excess includes the damage (<see cref="FixExpansionSpill"/>).</param>
	public static bool AddDamage(ref short damage, short maximum, ref short entry, bool expansion = false, bool fixSpill = false) {
		if (entry >= 0) {
			if (expansion) {
				if (entry + damage < maximum) {
					entry += damage;
				} else {
					damage = unchecked((short)((fixSpill ? entry + damage : entry) - maximum));
					entry = Destroyed;
				}
			} else {
				entry = unchecked((short)(entry + damage));
				if (maximum <= entry) {
					damage = unchecked((short)(entry - maximum));
					entry = Destroyed;
				}
			}
		}

		return entry < 0;
	}

	/// <summary>
	/// <c>Component_SpillIntoDependents</c> (<c>0000979c</c>) (docs/es1/formats/dmg-damage-file.md#the-damage-header):
	/// gives the damage to a weighted draw among the dependents still standing, drawing again with the excess while that
	/// destroys one; answers whether none was left standing.
	/// </summary>
	/// <param name="piece">The damaged piece.</param>
	/// <param name="damage">The damage spilled.</param>
	/// <param name="random">The simulation's generator.</param>
	/// <param name="expansion">Whether the expansion's <see cref="AddDamage"/> runs.</param>
	/// <param name="fixSpill">Whether its excess includes the damage (<see cref="FixExpansionSpill"/>).</param>
	private bool SpillIntoDependents(Es1DamagePiece piece, short damage, SimRandom random, bool expansion, bool fixSpill) {
		while (true) {
			short sum = 0;
			foreach (var (weight, index) in piece.Dependents) {
				if (Internal(index) >= 0) {
					sum = unchecked((short)(sum + weight));
				}
			}

			if (sum == 0) {
				return true;
			}

			short draw = (short)random.NextBelow(sum);
			int chosen = -1;
			foreach (var (weight, index) in piece.Dependents) {
				if (Internal(index) >= 0) {
					draw = unchecked((short)(draw - weight));
					if (draw < 0) {
						chosen = index;
						break;
					}
				}
			}

			// Retail's walk always ends on an entry, the draw being under the sum; an index outside the array stops here.
			if (chosen < 0 || chosen >= Internals
					|| !AddDamage(ref damage, Maximum(chosen), ref InternalDamage[chosen], expansion, fixSpill)) {
				return false;
			}
		}
	}

	/// <summary>
	/// <c>Component_ApplyDamageAndCascade</c> (<c>00009f7c</c>)
	/// (docs/es1/simulation/component-damage.md#write-and-cascade--component_applydamageandcascade-00009f7c):
	/// damages the component against its armor, and once that is gone spills the excess into its dependents. While one
	/// stands the component shows its armor-gone cell; when none does, flags bit 0 loses the component and everything
	/// hanging off it, answering true. The occupancy flag is not tested.
	/// </summary>
	/// <param name="damage">The damage dealt.</param>
	/// <param name="component">The component struck.</param>
	/// <param name="globals">The simulation's globals.</param>
	public bool ApplyDamageAndCascade(short damage, short component, Es1SimGlobals globals) {
		var random = globals.Random;
		if (Piece(component) is not { } piece || component >= Components) {
			return false;
		}

		bool expansion = globals.Build.IsExpansion;
		bool fixSpill = expansion && FixExpansionSpill;
		if (!AddDamage(ref damage, piece.Armor, ref ComponentDamage[component], expansion, fixSpill)) {
			return false;
		}

		if (!SpillIntoDependents(piece, damage, random, expansion, fixSpill)) {
			if (piece.Sequence >= 0) {
				Machine?.SetCellFrame(piece.Sequence, ArmorGoneCell);
			}

			return false;
		}

		if ((piece.Flags & 1) == 0) {
			return false;
		}

		EffectLatch = false;
		DestroyAndCascade(component, globals);
		while (_queue.Count > 0) {
			short next = _queue[^1];
			_queue.RemoveAt(_queue.Count - 1);
			DestroyAndCascade(next, globals);
		}

		return true;
	}

	/// <summary>
	/// <c>Component_DestroyAndCascade</c> (<c>00009cd4</c>)
	/// (docs/es1/simulation/component-damage.md#losing-a-component--component_destroyandcascade-00009cd4): destroys an
	/// occupied component and its dependents, shows its lost cell, smokes, explodes and throws debris at its anchor, and
	/// queues the components hanging off it. Retail's queue of 10 has no bounds check; this list grows.
	/// </summary>
	/// <param name="component">The component lost.</param>
	/// <param name="globals">The simulation's globals.</param>
	private void DestroyAndCascade(short component, Es1SimGlobals globals) {
		var random = globals.Random;
		var (cluster, part) = Es1HitSpheres.FindClusterForComponent(Model, component);
		if (!IsOccupied(component) || Piece(component) is not { } piece) {
			return;
		}

		ComponentDamage[component] = Destroyed;
		Occupied[component] = false;
		bool expansion = globals.Build.IsExpansion;
		SpillIntoDependents(piece, FinishOff, random, expansion, expansion && FixExpansionSpill);

		// Retail reads the bound of a component with no cluster through a null pointer; (0, 0, 0) here, an engine guard.
		var center = cluster?.Bound ?? default;
		if (piece.Sequence >= 0) {
			if (!EffectLatch && (piece.Flags & 2) != 0 && Machine is { } machine) {
				// Smoke_Construct (000069ec)
				globals.Smoke.Construct(LostSmokeKind, (center.X, center.Y, center.Z), part, machine, globals.PresentationRandom);
			}

			Machine?.SetCellFrame(piece.Sequence, LostCell);
		}

		// The anchor: the bound center, through the part's node unless the part id is negative, then the machine's frame.
		var anchor = new Vec3i(center.X, center.Y, center.Z);
		if (part >= 0) {
			// Retail passes a null node for a part the shape lacks; the frame alone here, an engine guard.
			anchor = (Machine?.PartNodeTransform(part) ?? Transform3.Identity).TransformPoint(center.X, center.Y, center.Z);
		}

		anchor = Owner.Frame.TransformPoint(anchor.X, anchor.Y, anchor.Z);
		if (!EffectLatch) {
			short type = ComponentExplosion;
			if ((piece.Flags & 4) != 0) {
				EffectLatch = true;
				type = BigExplosion;
			}

			// Explosion_Construct (00005af0)
			globals.Explosions.Construct(anchor, type, globals.Random, globals.Sound);
		}

		globals.Debris.ThrowGroup(LostDebrisGroup, anchor, random);

		for (short i = 0; i < Components; i++) {
			if (Occupied[i] && Piece(i)?.Parent == component) {
				_queue.Add(i);
			}
		}
	}

	/// <summary>
	/// <c>Component_IsFullyDestroyed</c> (<c>00009f30</c>): the component's entry negative and every dependent's too
	/// (<c>Component_AllDependentsDestroyed</c>, <c>00009734</c>).
	/// </summary>
	public bool IsFullyDestroyed(int component) =>
		Component(component) < 0 && Piece(component) is { } piece && piece.Dependents.All(d => Internal(d.Internal) < 0);

	/// <summary>
	/// <c>Component_ReadOverallDamage</c> (<c>0000a07c</c>, docs/es1/simulation/component-damage.md#the-readings): the
	/// damage of every component and internal over the sum of the armors and maxima, Q8, a destroyed entry counting in
	/// full. A sum of 0, which retail divides by, reads 0, an engine guard.
	/// </summary>
	public short ReadOverallDamage() {
		int damage = 0, maximum = 0;
		for (int i = 0; i < Components; i++) {
			short armor = Piece(i)?.Armor ?? 0;
			damage += ComponentDamage[i] < 0 ? armor : ComponentDamage[i];
			maximum += armor;
		}

		for (int i = 0; i < Internals; i++) {
			damage += InternalDamage[i] < 0 ? Maximum(i) : InternalDamage[i];
			maximum += Maximum(i);
		}

		return maximum == 0 ? (short)0 : (short)((damage << 8) / maximum);
	}

	/// <summary>
	/// <c>Component_ReadDamagePercent</c> (<c>0000a16c</c>): the component and its dependents together, Q8. Only −1
	/// counts in full; another negative entry is added as it stands
	/// (docs/es1/simulation/component-damage.md#the-readings). A total of 0 reads 0, an engine guard.
	/// </summary>
	public short ReadDamagePercent(int component) {
		if (Piece(component) is not { } piece) {
			return 0;
		}

		int maximum = piece.Armor;
		int damage = Component(component) == Destroyed ? maximum : Component(component);
		foreach (var (_, index) in piece.Dependents) {
			short entry = Internal(index);
			damage += entry == Destroyed ? Maximum(index) : entry;
			maximum += Maximum(index);
		}

		return maximum == 0 ? (short)0 : (short)((damage << 8) / maximum);
	}

	/// <summary>
	/// <c>Component_TotalArmor</c> (<c>0000a24c</c>): the component's armor and its dependents' maxima, an <c>int16</c> sum.
	/// </summary>
	public short TotalArmor(int component) {
		if (Piece(component) is not { } piece) {
			return 0;
		}

		short total = piece.Armor;
		foreach (var (_, index) in piece.Dependents) {
			total = unchecked((short)(total + Maximum(index)));
		}

		return total;
	}

	/// <summary>
	/// An internal's own reading as <c>Mech_ComponentDamageWrite</c> works it in line: <see cref="Full"/> for a
	/// negative entry, otherwise the entry over its maximum, Q8. A maximum of 0 reads 0, an engine guard.
	/// </summary>
	/// <param name="index">The internal.</param>
	public short InternalReading(int index) {
		short entry = Internal(index);
		short maximum = Maximum(index);
		return entry < 0 ? Full : maximum == 0 ? (short)0 : (short)((entry << 8) / maximum);
	}

	/// <summary>
	/// <c>Component_FillDamageReadouts</c> (<c>000109bc</c>) (docs/es1/simulation/damage-readouts.md#the-functions):
	/// every component, internal and mount pair as a Q8 damage fraction, a destroyed entry reading full. Entry 41, the
	/// tenth mount pair, lies past ES1's arrays (docs/es1/simulation/damage-readouts.md#the-tenth-mount-pair); it and
	/// every division by 0 read 0 here, an engine guard.
	/// </summary>
	/// <param name="buffer">The readouts filled.</param>
	public void FillDamageReadouts(short[] buffer) {
		for (int i = 0; i < 19; i++) {
			short armor = Piece(i)?.Armor ?? 0;
			buffer[1 + i] = ComponentDamage[i] < 0 ? Full : armor == 0 ? (short)0 : (short)((ComponentDamage[i] << 8) / armor);
		}

		for (int n = 0; n < 10; n++) {
			int component = 19 + n, index = 12 + n;
			int armor = Piece(component)?.Armor ?? 0;
			short maximum = Maximum(index);
			int taken = (Component(component) < 0 ? armor : Component(component))
				+ (Internal(index) < 0 ? maximum : Internal(index));
			int total = armor + maximum;
			buffer[32 + n] = total == 0 ? (short)0 : (short)(taken * 0x100 / total);
		}

		for (int i = 0; i < 12; i++) {
			short maximum = Maximum(i);
			buffer[20 + i] = maximum == 0 ? (short)0 : InternalDamage[i] < 0 ? Full : (short)((InternalDamage[i] << 8) / maximum);
		}
	}

	/// <summary>
	/// <c>Component_ReadEntryDamage</c> (<c>00010b7c</c>): kind 0 internal <paramref name="index"/> against its maximum; 1 component <paramref name="index"/>
	/// against its armor; 2 component <paramref name="index"/> + 19 against component <paramref name="index"/>'s armor. A negative entry or a zero maximum reads
	/// full. Retail reads through unset pointers for another kind; full here, an engine guard.
	/// </summary>
	/// <param name="index">The entry's index.</param>
	/// <param name="kind">Which entries are read.</param>
	public short ReadEntryDamage(int index, int kind) {
		(short entry, short maximum) = kind switch {
			0 => (Internal(index), Maximum(index)),
			1 => (Component(index), Piece(index)?.Armor ?? 0),
			2 => (Component(index + 19), Piece(index)?.Armor ?? 0),
			_ => (Destroyed, (short)0),
		};
		return entry < 0 || maximum == 0 ? Full : (short)((entry << 8) / maximum);
	}

	/// <summary><c>SalvageComponentWeights</c> (<c>000918e8</c>), components 0 to 18's weights in <see cref="WeightedArmorRemaining"/>.</summary>
	private static readonly short[] SalvageComponentWeights =
		[3000, 3000, 1000, 1000, 2000, 2000, 1000, 2000, 2000, 1000, 1000, 500, 500, 2000, 2000, 1000, 1000, 500, 500];

	/// <summary><c>SalvageInternalWeights</c> (<c>00091910</c>), internals 0 to 11's weights in <see cref="WeightedArmorRemaining"/>.</summary>
	private static readonly short[] SalvageInternalWeights = [1500, 1500, 0, 0, 1000, 3000, 1000, 1000, 1000, 0, 1500, 1500];

	/// <summary>The damage at which an entry stops counting in <see cref="WeightedArmorRemaining"/>, <c>0x96</c>.</summary>
	public const short SalvageDamageLimit = 0x96;

	/// <summary>
	/// <c>Mech_WeightedArmorRemaining</c> (<c>00010c38</c>) (docs/es1/simulation/damage-readouts.md#the-functions): what
	/// survives of each component and internal, times its salvage weight, a destroyed entry or one at
	/// <see cref="SalvageDamageLimit"/> or more adding nothing. Retail divides by a component's armor unchecked; an armor
	/// of 0 adds nothing here, an engine guard.
	/// </summary>
	public int WeightedArmorRemaining() {
		int total = 0;
		for (int i = 0; i < SalvageComponentWeights.Length; i++) {
			short damage = Component(i);
			int armor = Piece(i)?.Armor ?? 0;
			if (IsOccupied(i) && damage >= 0 && damage < SalvageDamageLimit && armor != 0) {
				total += (armor - damage) * SalvageComponentWeights[i] / armor;
			}
		}

		for (int i = 0; i < SalvageInternalWeights.Length; i++) {
			short damage = Internal(i);
			int maximum = Maximum(i);
			if (maximum != 0 && damage >= 0 && damage < SalvageDamageLimit) {
				total += (maximum - damage) * SalvageInternalWeights[i] / maximum;
			}
		}

		return total;
	}

	/// <summary>
	/// <c>Mech_ApplySquadCondition</c> (<c>000107f0</c>) (docs/es1/simulation/damage-readouts.md#the-functions): writes a
	/// squad HERC's career condition into its damage arrays, the share of a mount past its armor going to the internal
	/// behind it. Engine guards: the tenth mount pair, past ES1's arrays, is not written, and a condition past the end of
	/// its span reads 100, intact.
	/// </summary>
	/// <param name="hardpoints">Each hardpoint's condition.</param>
	/// <param name="internals">Each internal's condition.</param>
	/// <param name="external">Each external component's condition.</param>
	public void ApplySquadCondition(IReadOnlyList<short> hardpoints, IReadOnlyList<short> internals,
			IReadOnlyList<short> external) {
		static short At(IReadOnlyList<short> span, int i) => i < span.Count ? span[i] : (short)100;
		static short Share(short condition, int maximum) => (short)((100 - condition) * maximum / 100);

		for (int i = 0; i < 19; i++) {
			ComponentDamage[i] = i < 13 ? Share(At(external, i), Piece(i)?.Armor ?? 0) : (short)0;
		}

		for (int i = 0; i < 12; i++) {
			InternalDamage[i] = i == 9 || i >= 10 ? (short)0 : Share(At(internals, i), Maximum(i));
		}

		for (int n = 0; n < 10; n++) {
			int component = 19 + n, index = 12 + n;
			short armor = Piece(component)?.Armor ?? 0;
			short maximum = Maximum(index);
			short taken = Share(At(hardpoints, n), unchecked((short)(maximum + armor)));
			if (component >= Components || index >= Internals) {
				continue;
			}

			if (armor < taken) {
				ComponentDamage[component] = Destroyed;
				InternalDamage[index] = maximum < (short)(taken - armor) ? Destroyed : (short)(taken - armor);
			} else {
				ComponentDamage[component] = taken;
			}
		}
	}

	/// <summary>
	/// The damage half of <c>Mech_ConfigureLoadout</c>'s join for a mount on a hardpoint slot
	/// (docs/es1/formats/dmg-damage-file.md#the-loadouts-join): the slot's component takes the template's piece and its
	/// internal the template's maximum, and the template's spheres replace the component's cluster.
	/// </summary>
	/// <param name="slot">The hardpoint slot.</param>
	/// <param name="template">The weapon's mount template.</param>
	/// <param name="offset">The mount's offset.</param>
	public void FitWeapon(int slot, Weapons.WeaponMountTemplate template, Vec3i offset) {
		short component = (short)(slot + 19);
		short index = (short)(slot + 12);
		if (component >= 0 && component < _pieces.Length) {
			var piece = Es1DamagePiece.From(template.Piece, _pieces[component].Parent);
			if (piece.Dependents.Length > 0) {
				piece.Dependents[0] = (piece.Dependents[0].Weight, index);
			}

			_pieces[component] = piece;
		}

		if (index >= 0 && index < _maxima.Length) {
			_maxima[index] = template.InternalMaximum;
		}

		Model = Es1HitSpheres.ReplaceCluster(Model, component, template.Cluster.Spheres ?? [], offset);
	}

	/// <summary>
	/// The end of <c>Mech_ConfigureLoadout</c>: each cluster's node part id and bound center bound to its component's piece,
	/// in the model's order, so the last cluster of a component wins (<c>Collision_CollectComponentAnchors</c>,
	/// <c>000092e4</c>, and <c>HercPiece_BindComponentAnchors</c>); then the occupancy flag of each component whose piece
	/// lists no internal cleared.
	/// </summary>
	public void BindAnchorsAndClearUnoccupied() {
		foreach (var node in Model) {
			foreach (var cluster in node.Clusters ?? []) {
				if (Piece(cluster.ComponentIndex) is { } piece) {
					piece.AnchorPart = node.NodeIndex;
					piece.AnchorPoint = (cluster.Bound.X, cluster.Bound.Y, cluster.Bound.Z);
				}
			}
		}

		for (int i = 0; i < Components; i++) {
			if ((Piece(i)?.Dependents.Length ?? 0) == 0) {
				Occupied[i] = false;
			}
		}
	}
}
