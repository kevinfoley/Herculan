using System.Numerics;
using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The Properties panel's links: a clickable label per kind of record that selects it, so a view is also how a mission's
/// wiring is walked. Each record is named by <see cref="MissionNames"/>, from the layout by its GUID, its text cut to fit the
/// line and its number dimmed after it (<see cref="NameText"/>). Each label is its own ImGui ID, unique within a view's ID
/// scope (the views push one per repeated block). A game's editor derives its own for the records only its missions have.
/// </summary>
public class PanelLinks {
	private static readonly Vector4 LinkColor = new(0.55f, 0.78f, 1f, 1f);

	private readonly MissionIndex _index;
	private readonly SelectionState _selection;

	/// <param name="index">The mission's index.</param>
	/// <param name="names">What the links name records by.</param>
	/// <param name="selection">The selection a link sets.</param>
	public PanelLinks(MissionIndex index, MissionNames names, SelectionState selection) {
		_index = index;
		Names = names;
		_selection = selection;
	}

	/// <summary>What the links name records by.</summary>
	public MissionNames Names { get; }

	/// <summary>A clickable label that selects a target, cut to fit as a name is.</summary>
	/// <param name="label">The label.</param>
	/// <param name="target">The selection.</param>
	/// <param name="reserve">The width kept free after it for what the caller draws on the same line.</param>
	public void Link(string label, EditorSelection target, float reserve = 0f) => Link(new RecordName(label), target, reserve);

	/// <summary>
	/// A clickable name that selects a target: its text cut to the space left on the line
	/// and its number dimmed after it, the whole name on hover when cut.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <param name="target">The selection.</param>
	/// <param name="reserve">The width kept free after it for what the caller draws on the same line (<see cref="EditorText.ButtonRoom"/>, <see cref="EditorText.AfterRoom"/>):
	/// without it, that runs past the panel's edge.</param>
	public void Link(RecordName name, EditorSelection target, float reserve = 0f) {
		string text = NameText.FitText(name, ImGui.GetContentRegionAvail().X - reserve);
		ImGui.PushStyleColor(ImGuiCol.Text, LinkColor);
		if (ImGui.Selectable($"{text}##{name.Full}", false, ImGuiSelectableFlags.None, ImGui.CalcTextSize(text))) {
			_selection.Current = target;
		}

		ImGui.PopStyleColor();
		NameText.Hover(name, text);
		if (name.Number is { } number) {
			ImGui.SameLine(0f, ImGui.GetStyle().ItemInnerSpacing.X);
			ImGui.TextDisabled(number);
		}
	}

	// Each record's link below keeps <reserve> pixels free after it, as Link does.

	/// <summary>A row-10 trigger; a note when the layout has none.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="reserve">The width kept free after it.</param>
	public void Trigger(short guid, float reserve = 0f) {
		if (_index.Action(guid) != null) {
			Link(Names.Trigger(guid), new ActionSelection(guid), reserve);
		} else {
			EditorText.Note("A trigger not in the mission");
		}
	}

	/// <summary>A row-16 group, by its team, roster and members.</summary>
	/// <param name="guid">The group's row-16 GUID.</param>
	/// <param name="reserve">The width kept free after it.</param>
	public void LayoutGroup(short guid, float reserve = 0f) {
		if (_index.Group(guid) != null) {
			Link(Names.Group(guid), new GroupSelection(guid), reserve);
		}
	}

	/// <summary>A group by its team and roster alone, as a reference list or a sentence shows it: "Cybrid hercs (group 5)".</summary>
	public void ShortLayoutGroup(short guid, float reserve = 0f) {
		if (_index.Group(guid) != null) {
			Link(Names.GroupBrief(guid), new GroupSelection(guid), reserve);
		}
	}

	/// <summary>
	/// A roster record by <see cref="MissionNames.Object"/>, a link when the scene has its object;
	/// plain text otherwise, a record no group places included.
	/// </summary>
	/// <param name="key">The roster record.</param>
	/// <param name="reserve">The width kept free after it.</param>
	public void Object(ObjectKey key, float reserve = 0f) {
		var name = Names.Object(key);
		if (_index.ObjectOf(key) != null) {
			Link(name, new ObjectSelection(key.Row, key.Guid), reserve);
		} else {
			NameText.Draw(name, reserve);
		}
	}

	/// <summary>A scene object, by the record it stands for.</summary>
	/// <param name="placed">The object.</param>
	/// <param name="reserve">The width kept free after it.</param>
	public void Object(PlacedObject placed, float reserve = 0f) {
		if (_index.KeyOf(placed) is { } key) {
			Object(key, reserve);
		}
	}

	/// <summary>A row-9 trigger area, by its shape and who enters it.</summary>
	/// <param name="guid">The area's row-9 GUID.</param>
	public void LayoutArea(short guid) => Link(Names.Area(guid), new AreaSelection(guid));

	/// <summary>A row-8 route, by its shape and who walks it.</summary>
	/// <param name="guid">The route's row-8 GUID.</param>
	public void LayoutRoute(short guid) => Link(Names.Route(guid), new RouteSelection(guid));

	/// <summary>What references something, one short line per record: its link and what of it makes the reference; then the counts.</summary>
	/// <param name="names">What references it.</param>
	public void References(Referrers names) {
		for (int i = 0; i < names.Records.Count; i++) {
			var (target, what) = names.Records[i];
			ImGui.PushID($"referrer{i}");
			if (what == null) {
				Record(target, 0f);
			} else {
				string after = $": {what}";
				Record(target, EditorText.AfterRoom(after));
				EditorText.After(after);
			}

			ImGui.PopID();
		}

		foreach (string count in names.Counts) {
			ImGui.TextWrapped(count);
		}
	}

	/// <summary>The link of a record that references another; a game's editor adds the kinds only its missions have.</summary>
	/// <param name="target">What the link selects.</param>
	/// <param name="reserve">The width kept free after it.</param>
	protected virtual void Record(EditorSelection target, float reserve) {
		switch (target) {
			case ActionSelection action:
				Trigger(action.Guid, reserve);
				break;
			case GroupSelection group:
				ShortLayoutGroup(group.Guid, reserve);
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(target), target, "No link lists such a record.");
		}
	}
}
