using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Io.Transform.Common;

namespace Herculan.Engine.Editor;

/// <summary>
/// Sets or takes away the own heading of a structure, a ground vehicle or a group (<see cref="OwnHeadings.Set"/>), as one step
/// of the <see cref="EditHistory">undo history</see> each; the records that name another heading under other conditions are left as
/// they are. Each edit builds the editor's state again (<see cref="SceneSync"/>), which turns the object where it stands, or
/// a group's formation and every member that faces with it.
///
/// <para>The edits run when <see cref="RecordEditTool.RunRequest"/> is called, once the frame's ImGui is rendered.</para>
/// </summary>
public sealed class HeadingEditor : RecordEditTool {
	private const int GroupRow = MissionSchema.GroupRow;

	private readonly MissionDocument _source;

	public HeadingEditor(MissionDocument source, HeadingRule rule, EditHistory history, SceneSync sync)
			: base(history, sync) {
		_source = source;
		Rule = rule;
	}

	/// <summary>How the mission's game reads a heading's value.</summary>
	public HeadingRule Rule { get; }

	/// <summary>The mission as its <c>.MSN</c>, whose conditions the views read the other records' headings under.</summary>
	public MissionDocument Source => _source;

	/// <summary>Why a row's GUID's heading cannot be set, or null when it can.</summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	public string? WhyFixed(int row, short guid) =>
		_source.Layout.Entry(row, guid) != null ? null
			: row == GroupRow ? "That group is not in the mission." : PointMover.ObjectGone;

	/// <summary>Why a row's GUID's heading cannot be taken away, or null when it can.</summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	public string? WhyNoNone(int row, short guid) => WhyFixed(row, guid) ?? OwnHeadings.WhyNoNone(_source, row, guid);

	/// <summary>
	/// Asks for a row's GUID to face a heading, or with null to
	/// have no heading of its own.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	/// <param name="value">The heading's value, as <see cref="Rule"/> reads it, or null for none of its own.</param>
	public void Request(int row, short guid, short? value) => Ask(() => {
		if (WhyFixed(row, guid) is { } reason) {
			return reason;
		}

		if (OwnHeadings.Degrees(_source, row, guid) == value) {
			return null;
		}

		return Commit(() => OwnHeadings.Set(_source, row, guid, value));
	});
}
