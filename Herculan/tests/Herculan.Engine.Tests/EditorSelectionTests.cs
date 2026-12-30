using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;
using Herculan.Engine.Editor;
using Herculan.Es2.Editor;
using Xunit;
using static Herculan.Engine.Tests.SyntheticMsn;

namespace Herculan.Engine.Tests;

/// <summary>
/// The editor's selections over a small synthetic mission: a selection names a <c>.MSN</c> record and is kept while the file
/// has it (<see cref="Es2SelectedRecord.InFile"/>).
/// </summary>
public class EditorSelectionTests {
	private const short Structures = 2;
	private const short Squad = 9;

	// Condition 0 tests flag 5 = 1, which fails with every flag 0.
	private const short Fails = 0;

	/// <summary>
	/// Catches a selection checked against another row than its own (GUIDs are per row, so an action selection must not be
	/// kept by a group or an area of the same GUID), kept after its own record is deleted, or cleared by an unrelated add.
	/// </summary>
	[Fact]
	public void ASelectionIsKeptWhileItsOwnRowCarriesItsGuid() {
		var document = Open(Mission()
			.Add(6, Point(5, 1000))
			.Add(9, Circle(10, 5))
			.Add(14, Base(1))
			.Add(16, Group(10, Structures, position: -1, condition: -1, 1))
			.Add(17, Objective(-1, kind: 0, subject: 10)));
		var group = new GroupSelection(10);
		Assert.True(Es2SelectedRecord.InFile(document.Mission, group));
		Assert.True(Es2SelectedRecord.InFile(document.Mission, new AreaSelection(10)));
		Assert.False(Es2SelectedRecord.InFile(document.Mission, new ActionSelection(10)));
		Assert.True(Es2SelectedRecord.InFile(document.Mission, new ObjectiveSelection(0)));
		Assert.False(Es2SelectedRecord.InFile(document.Mission, new ObjectiveSelection(1)));

		TriggerAreaEditing.CreateCircle(document, (5000, 5000), 1000, out _);
		Assert.True(Es2SelectedRecord.InFile(document.Mission, group));

		document.Remove(16, 10);
		Assert.False(Es2SelectedRecord.InFile(document.Mission, group));
		Assert.True(Es2SelectedRecord.InFile(document.Mission, new AreaSelection(10)));
	}

	// Condition 0, which fails, and group 0, the squad: the player's machine, facing a heading of its own.
	private static SyntheticMsn Mission() {
		var squad = Group(Squad, 0, position: -1, condition: -1, 0);
		squad[MissionGroup164.HeadingRefWord] = 0;
		return new SyntheticMsn()
			.Add(1, Condition(guid: Fails, condition: -1, type: 0, lower: 5, upper: MissionGenerator.OpEqual, operand: 1))
			.Add(7, Heading(0, 0))
			.Add(12, Mech(0, type: 0))
			.Add(16, squad);
	}

	private static Es2MissionDocument Open(SyntheticMsn msn) =>
		Es2MissionDocument.Read(msn.Bytes(), null, new MissionGeneration(new short[MissionGenerator.CampaignFlagCount],
			new short?[MissionGeneration.HeaderWords], () => _ => 0));
}
