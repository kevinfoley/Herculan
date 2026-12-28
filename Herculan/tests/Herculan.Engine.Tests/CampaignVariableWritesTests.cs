using Herculan.Engine.Editor;
using Herculan.Es2.Editor;
using Herculan.Es2.Sim;
using Herculan.Es2.Terrain;
using Herculan.Es2.World;
using Xunit;

namespace Herculan.Engine.Tests;

/// <summary>
/// The editor's sentence for a campaign variable write against what the simulation does with it: the codes of each kind of
/// record, those the editor offers and the ones around them, run through that kind's own runtime walk on a variable holding 5. Fails when
/// <see cref="Es2CampaignVariableWrites"/> reads a code as the wrong operation (an action's 5 and 6 swapped, an
/// objective's 4 read as a clear), or when a code the editor writes (<c>ActionEditing</c>, <c>ObjectiveEditing</c>)
/// stops being the one the runtime applies.
/// </summary>
public class CampaignVariableWritesTests {
	private const short Variable = 30;
	private const short Start = 5;
	private const string Trigger = "Trigger";
	private const string Objective = "Objective";
	private const string OutOfAction = "Out of action";

	[Fact]
	public void EveryCodeDoesWhatItsSentenceSays() {
		(string Record, CampaignVariableWrites Writes)[] kinds = [
			(Trigger, Es2CampaignVariableWrites.Trigger),
			(Objective, Es2CampaignVariableWrites.Objective),
			(OutOfAction, Es2CampaignVariableWrites.OutOfAction),
		];
		foreach (var (record, writes) in kinds) {
			for (short code = -1; code <= 0x12; code++) {
				var operation = writes.Operation(code);
				int expected = operation.Kind switch {
					WriteKind.Add => Start + operation.Value,
					WriteKind.Subtract => Start - operation.Value,
					WriteKind.Set => operation.Value,
					_ => Start,
				};

				Assert.True(expected == Applied(record, code),
					$"{record} code {code}: \"{writes.Sentence(Variable, code)}\", but the variable ends at {Applied(record, code)}.");
			}
		}
	}

	// Variable <Variable>, holding <Start>, after one write of <code> by the runtime walk of <record>'s kind.
	private static short Applied(string record, short code) {
		var world = new SimWorld(FlatTerrain());
		var counters = new short[MissionRuntime.CounterSlots];
		counters[Variable] = Start;
		world.Mission.LoadCounters(counters);
		switch (record) {
			case Trigger:
				new MissionActionState(new MissionAction(0, 0, [], [Variable], [code], -1, -1)).Activate(world);
				break;
			case Objective:
				new MissionObjectiveState(new MissionObjective(MissionObjective.Mandatory, 1, MissionObjectiveSubject.Group, 0, null,
					-1, -1, [Variable], [code])).ApplyCounters(world);
				break;
			default:
				world.Mission.ApplyOutOfActionReport(new OutOfActionReport([Variable], [code]));
				break;
		}

		return world.Mission.Counters[Variable];
	}

	private static HeightGrid FlatTerrain() {
		const int widthShift = 4;
		const int cellCount = 1 << (widthShift * 2);
		return new HeightGrid(widthShift, widthShift, 12, 16, 10, new byte[cellCount], new byte[cellCount]);
	}
}
