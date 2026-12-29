using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Es2.Editor;
using Herculan.Es2.World;
using Xunit;
using static Herculan.Engine.Tests.SyntheticMsn;

namespace Herculan.Engine.Tests;

/// <summary>
/// <see cref="RosterFit"/> over a small synthetic mission whose two hercs pick the one option of a table: an edit of that
/// option changes both, one given no option leaves the template and the other herc, and a chassis change writes the new
/// type's whole fit; and <see cref="UnitTypeCatalog"/> offers a structure no vehicle type.
/// </summary>
public class RosterFitTests {
	private const short Hercs = 0;
	private const short Squad = 9;
	private const short First = 10;
	private const short Second = 11;

	/// <summary>Catches an edit of a picked field written as an overlay of the one herc, where the view edits an option.</summary>
	[Fact]
	public void AnEditOfAPickedFieldChangesEveryHercPickingTheTemplate() {
		var document = Open();
		int records = document.Mission.Mechs!.Length;

		RosterFit.Write(document, First, [(Es2Field.MechWeapon(0), 8)], Option(document), _ => false);

		Assert.Equal(8, Weapons(document, First)[0]);
		Assert.Equal(8, Weapons(document, Second)[0]);
		Assert.Equal(records, document.Mission.Mechs!.Length);
	}

	/// <summary>
	/// Catches an edit given no option, as for a herc whose table the editor shows only, written in the template: it must
	/// leave the template, and so the other herc picking it, as they were.
	/// </summary>
	[Fact]
	public void AnEditOfOneHercAloneLeavesTheTemplateAndTheOtherHerc() {
		var document = Open();
		var template = document.TemplateOf(Es2Field.MechWeapon(0), First)!.Value;

		RosterFit.Write(document, First, [(Es2Field.MechWeapon(0), 8)], option: null, _ => false);

		Assert.Equal(8, Weapons(document, First)[0]);
		Assert.Equal(6, Weapons(document, Second)[0]);
		Assert.Equal(6, ((MechRosterEntry144)document.RecordAt(template)!).WeaponRefs[0]);
	}

	/// <summary>
	/// Catches a chassis change that keeps the old chassis's weapons in a slot the new type's fit leaves empty: written to the
	/// template, every slot takes the Cybrid fit a new herc of the type gets, its unset slots included.
	/// </summary>
	[Fact]
	public void AChassisChangeTakesTheNewTypesWholeFit() {
		var document = Open();
		var (weapons, ammo) = HercGroups.CybridFit(15)!.Value;

		RosterFit.Write(document, First, RosterFit.Chassis(Es2MissionSchema.Instance, 15, weapons, ammo), Option(document), _ => false);

		foreach (short herc in new[] { First, Second }) {
			Assert.Equal(15, document.Script.Mechs[Exported(document, 12, herc)!.Value].TypeIndex);
			Assert.Equal(weapons, Weapons(document, herc));
		}
	}

	/// <summary>Catches a structure offered a vehicle type, or a ground vehicle a structure type: a convoy turned into a building.</summary>
	[Fact]
	public void AStructureIsOfferedNoVehicleType() {
		var catalog = new UnitTypeCatalog([
			(UnitKind.Herc, 0, "APOC"), (UnitKind.Vehicle, 45, "Truck"), (UnitKind.Structure, 1, "Tower"),
			(UnitKind.Structure, 2, "Hangar"), (UnitKind.Vehicle, 46, "Tank"),
		]);

		Assert.Equal([1, 2], catalog.ChoicesFor(MissionUnitKind.Base, isVehicle: false));
		Assert.Equal([45, 46], catalog.ChoicesFor(MissionUnitKind.Base, isVehicle: true));
	}

	// Two hercs picking table 0's one option, a type 3 with weapon 6 in its first two slots; group 0 is the player's machine.
	private static Es2MissionDocument Open() {
		var squad = Group(Squad, Hercs, position: -1, condition: -1, 0);
		squad[MissionGroup164.HeadingRefWord] = 0;
		var msn = new SyntheticMsn()
			.Add(1, Condition(0, condition: -1, type: ConditionEditing.RandomTable, lower: 1, upper: 0, operand: 100))
			.Add(1, Condition(1, condition: 0, type: ConditionEditing.Range, lower: 0, upper: 99, operand: 0))
			.Add(7, Heading(0, 0))
			.Add(12, Mech(0, type: 0))
			.Add(12, Mech(-1, type: 3, condition: 1, weapons: [6, 6]))
			.Add(12, Mech(First, type: -1, tableKey: 1)).Add(12, Mech(Second, type: -1, tableKey: 1))
			.Add(16, squad)
			.Add(16, Group(20, Hercs, position: -1, condition: -1, First, Second));
		return Es2MissionDocument.Read(msn.Bytes(), null, new MissionGeneration(new short[MissionGenerator.CampaignFlagCount],
			new short?[MissionGeneration.HeaderWords], () => _ => 0));
	}

	// The template of the table's one option.
	private static MsnRecordId Option(Es2MissionDocument document) => document.TemplateOf(Es2Field.MechWeapon(0), First)!.Value;

	private static short[] Weapons(Es2MissionDocument document, short guid) =>
		document.Script.Mechs[Exported(document, 12, guid)!.Value].WeaponRefs;
}
