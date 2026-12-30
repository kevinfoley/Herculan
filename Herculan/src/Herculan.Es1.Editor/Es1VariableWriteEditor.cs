using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Es1.Shell;
using Herculan.Es1.Sim;
using ImGuiNET;
using Es1ActionCode = Herculan.Es1.Sim.Es1Action;

namespace Herculan.Es1.Editor;

/// <summary>Sets the one campaign variable write a trigger, unit or group holds, each edit one step of the undo history.</summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
internal sealed class Es1VariableWriteEditor(Es1MissionDocument source, EditHistory history, SceneSync sync) : RecordEditTool(history, sync) {
	/// <summary>Why a record's write cannot be changed, or null when it can.</summary>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">The record's GUID.</param>
	public string? WhyFixed(int row, short guid) => source.Layout.Entry(row, guid) == null ? "It is not in the mission."
		: source.SuppliedByTemplate(Es1Field.VariableWrite(row).Variable, guid) ? "A random table supplies it."
		: null;

	/// <summary>Asks for a record's write to be a campaign variable and an operation.</summary>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">The record's GUID.</param>
	/// <param name="variable">The campaign variable, or <c>-1</c> for no write.</param>
	/// <param name="operation">The operation's code, or <c>-1</c>.</param>
	public void Request(int row, short guid, short variable, short operation) =>
		Ask(() => WhyFixed(row, guid) ?? Commit(() => source.Change(() => {
			var fields = Es1Field.VariableWrite(row);
			source.SetField(fields.Variable, guid, variable);
			source.SetField(fields.Operation, guid, operation);
		})));
}
