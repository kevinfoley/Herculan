using HercWorks.Core.Data.File;
using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Content;
using Herculan.Es2.Cockpit;
using Herculan.Es2.World;

namespace Herculan.Es2.Editor;

/// <summary>
/// A roster record's type by name: a herc's chassis and a flyer's type as <c>nam\MECHS.NAM</c> and <c>nam\FLYERS.NAM</c> list
/// them, a structure's or ground vehicle's the name the MFD's status screen prints for it
/// (<see cref="MfdStatusSubject.BaseName"/>); a type a table lacks by its kind and number.
/// </summary>
internal sealed class RosterTypeNames {
	private readonly UnitTypeNames? _mechs;
	private readonly UnitTypeNames? _flyers;
	private readonly BaseTypeTable? _bases;
	private readonly StringFile? _strings;

	public RosterTypeNames(UnitTypeNames? mechs, UnitTypeNames? flyers, BaseTypeTable? bases, StringFile? strings) {
		_mechs = mechs;
		_flyers = flyers;
		_bases = bases;
		_strings = strings;
	}

	/// <summary>No tables: every type by its kind and number.</summary>
	public static RosterTypeNames None { get; } = new(null, null, null, null);

	/// <summary>The tables of DBSIM's mount.</summary>
	public static RosterTypeNames Load(GameContent content) => new(UnitTypeNames.LoadMechs(content),
		UnitTypeNames.LoadFlyers(content), BaseTypeTable.Load(content), SimStrings.Load(content));

	/// <summary>A record's type by name, or by its kind and type number for one no table names.</summary>
	/// <param name="record">The record.</param>
	public string Name(MapObject? record) => record switch {
		MechRosterEntry144 herc => _mechs?[herc.TypeIndex] ?? $"HERC type {herc.TypeIndex}",
		FlyerRosterEntry102 flyer => _flyers?[flyer.TypeIndex] ?? $"Flyer type {flyer.TypeIndex}",
		BaseRosterEntry62 structure when _bases?[structure.TypeIndex] is { } type
				&& MfdStatusSubject.BaseName(type, _strings) is { } name && !string.IsNullOrWhiteSpace(name) => name,
		BaseRosterEntry62 structure => $"{(IsVehicle(structure) ? "Ground vehicle" : "Structure")} type {structure.TypeIndex}",
		_ => "A record",
	};

	/// <summary>
	/// What a structure or ground vehicle is titled by: its kind and the name the MFD's status screen prints for it
	/// (<see cref="MfdStatusSubject.BaseName"/>), or its kind alone when the MFD has no name for it; its type number is under
	/// Advanced.
	/// </summary>
	public string StructureTitle(BaseRosterEntry62 structure) {
		string kind = IsVehicle(structure) ? "Ground vehicle" : "Structure";
		string? name = _bases?[structure.TypeIndex] is { } type ? MfdStatusSubject.BaseName(type, _strings) : null;
		return string.IsNullOrWhiteSpace(name) ? $"{kind} with no name on the MFD" : $"{kind}: {name}";
	}

	/// <summary>Whether a structure's type is a ground vehicle, which drives.</summary>
	/// <param name="structure">The structure.</param>
	public bool IsVehicle(BaseRosterEntry62 structure) => _bases?[structure.TypeIndex]?.IsVehicle == true;

	/// <summary>
	/// Whether a <c>BASES.DAT</c> type is invulnerable (<see cref="BaseType.Invulnerable"/>), so a
	/// structure of it takes no damage and is never destroyed (docs/retail/formats/bases-dat.md).
	/// </summary>
	/// <param name="type">The <c>BASES.DAT</c> type.</param>
	public bool IsInvulnerable(int type) => _bases?[type]?.Invulnerable == true;

	/// <summary>Whether a <c>BASES.DAT</c> type is armed (<see cref="BaseType.Armament"/>).</summary>
	/// <param name="type">The <c>BASES.DAT</c> type.</param>
	public bool IsArmed(int type) => _bases?[type] is { } record && record.Armament != BaseArmament.None;
}
