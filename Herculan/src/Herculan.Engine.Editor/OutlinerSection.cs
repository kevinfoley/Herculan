using HercWorks.Core.Data.File.Msn;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// One collapsing section of the Mission panel (<see cref="MissionOutliner"/>), listing one kind of what a mission holds. Each
/// game's editor supplies its own list of them.
/// </summary>
/// <param name="index">The mission's index.</param>
/// <param name="selection">What is selected, which a listed record's row sets.</param>
public abstract class OutlinerSection(MissionIndex index, SelectionState selection) {
	/// <summary>
	/// What a row whose record is present only under a condition carries after its text, the words the "Present when" field
	/// every view opens with uses for the other case.
	/// </summary>
	protected const string NotAlways = " (not always present)";

	/// <summary>What every selectable row is drawn with, so the second click of a double-click presses it (<see cref="Choose"/>).</summary>
	protected const ImGuiSelectableFlags DoubleClick = ImGuiSelectableFlags.AllowDoubleClick;

	/// <summary>What is selected.</summary>
	protected SelectionState Selection { get; } = selection;

	/// <summary>Draws the section.</summary>
	public abstract void Draw();

	/// <summary>
	/// Selects a selection when the item just drawn was clicked, and frames it in the
	/// view when that click was the second of a double-click. The click is the row's own, not a hover test after it: a
	/// selectable row's last item is the text drawn over it, never hovered while the selectable is, so a row's selectable
	/// carries <see cref="DoubleClick"/> to press on the second click.
	/// </summary>
	/// <param name="chosen">The selection.</param>
	/// <param name="clicked">Whether the item just drawn was clicked.</param>
	protected void Choose(EditorSelection chosen, bool clicked) {
		if (clicked && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left)) {
			Selection.Focus(chosen);
		} else if (clicked) {
			Selection.Current = chosen;
		}
	}

	/// <summary>
	/// A row naming a record of a row's GUID (<see cref="NameText.Selectable"/>), marked
	/// <see cref="NotAlways"/> when it is not always present, which selects it.
	/// </summary>
	/// <param name="name">The record's name.</param>
	/// <param name="row">The record's row.</param>
	/// <param name="guid">The record's GUID.</param>
	/// <param name="id">The row's ImGui id.</param>
	/// <param name="chosen">The selection the row selects.</param>
	protected void Row(RecordName name, int row, short guid, string id, EditorSelection chosen) => Choose(chosen,
		NameText.Selectable(name with { Text = name.Text + Marker(row, guid) }, id, Selection.Is(chosen), flags: DoubleClick));

	/// <summary><see cref="NotAlways"/> when a row's entry for a GUID is present only under a condition, else nothing.</summary>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	protected string Marker(int row, short guid) => index.Layout.Entry(row, guid)?.Presence.Always == false ? NotAlways : string.Empty;
}

/// <summary>Every record of one row keyed by GUID, in layout order, each by its name, a conditional one included.</summary>
/// <param name="index">The mission's index.</param>
/// <param name="selection">What is selected.</param>
/// <param name="title">The section's title, which its count follows.</param>
/// <param name="id">The section's ImGui id.</param>
/// <param name="row">The row.</param>
/// <param name="name">Names a record by its GUID.</param>
/// <param name="select">The selection of a record by its GUID.</param>
/// <param name="drawNew">Draws the buttons that start a new one, above the list.</param>
public sealed class RecordSection(MissionIndex index, SelectionState selection, string title, string id, int row,
		Func<short, RecordName> name, Func<short, EditorSelection> select, Action drawNew) : OutlinerSection(index, selection) {
	private readonly MissionIndex _index = index;

	/// <summary>A button that asks for a new record, for a section's <c>drawNew</c>.</summary>
	/// <param name="label">What it reads.</param>
	/// <param name="create">Asks for the record.</param>
	public static Action NewButton(string label, Action create) => () => {
		if (ImGui.SmallButton(label)) {
			create();
		}
	};

	/// <inheritdoc/>
	public override void Draw() {
		var entries = _index.Layout.Entries(row);
		if (!ImGui.CollapsingHeader($"{title} ({entries.Count})###{id}")) {
			return;
		}

		drawNew();
		foreach (var entry in entries) {
			Row(name(entry.Guid), row, entry.Guid, $"{id}{entry.Guid}", select(entry.Guid));
		}
	}
}

/// <summary>
/// Every row-16 group with its members, filtered by kind: HERCs, flyers, and structures with whatever else the game puts in
/// their groups.
/// </summary>
/// <param name="index">The mission's index.</param>
/// <param name="selection">What is selected.</param>
/// <param name="names">What the groups and members are named by.</param>
/// <param name="structures">What the game calls the units of a structure group.</param>
public sealed class GroupSection(MissionIndex index, SelectionState selection, MissionNames names, string structures)
		: OutlinerSection(index, selection) {
	private readonly MissionIndex _index = index;

	// Which kinds of group the list shows, by its filter checkboxes.
	private bool _showHercs = true;
	private bool _showFlyers = true;
	private bool _showStructures = true;

	/// <inheritdoc/>
	public override void Draw() {
		var groups = _index.Groups;
		if (!ImGui.CollapsingHeader($"Groups ({groups.Count})###groups")) {
			return;
		}

		ImGui.PushID("groupFilter");
		FilterCheckbox("HERCs", ref _showHercs, first: true);
		FilterCheckbox("Flyers", ref _showFlyers, first: false);
		FilterCheckbox(structures, ref _showStructures, first: false);
		ImGui.PopID();

		foreach (var group in groups) {
			bool listed = group.MemberRow switch {
				MissionSchema.MechRow => _showHercs,
				MissionSchema.FlyerRow => _showFlyers,
				_ => _showStructures,
			};

			if (listed) {
				DrawGroup(group);
			}
		}
	}

	private void DrawGroup(PlannedGroup group) {
		var members = _index.MembersOf(group.Guid);
		string waiting = group.Waiting && _index.Action(group.DeploymentAction) is { } action
			? $", arrives when trigger {action.Number} activates"
			: string.Empty;

		var flags = ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.SpanAvailWidth;
		var chosen = new GroupSelection(group.Guid);
		if (Selection.Is(chosen)) {
			flags |= ImGuiTreeNodeFlags.Selected;
		}

		if (members.Count == 0) {
			flags |= ImGuiTreeNodeFlags.Leaf;
		}

		string full = $"{names.Group(group.Guid).Full}{waiting}{Marker(MissionSchema.GroupRow, group.Guid)}";
		// "###": the node's open state is stored under its ID, which must not change with the cut label. A "##" ID hashes
		// the label too, so a scrollbar appearing re-cuts it, the node reads as closed, the scrollbar goes, and so on.
		string shown = NameText.Fit(full, ImGui.GetContentRegionAvail().X - ImGui.GetTreeNodeToLabelSpacing());
		bool open = ImGui.TreeNodeEx($"{shown}###group{group.Guid}", flags);
		if (shown != full && ImGui.IsItemHovered()) {
			EditorText.PlainTooltip(full);
		}

		Choose(chosen, ImGui.IsItemClicked() && !ImGui.IsItemToggledOpen());

		if (!open) {
			return;
		}

		foreach (var member in members) {
			if (_index.Planned(member) is { Key: var key }) {
				Row(new RecordName(names.MemberName(key)), key.Row, key.Guid, $"m{key.Row}.{key.Guid}", new ObjectSelection(key.Row, key.Guid));
			}
		}

		ImGui.TreePop();
	}

	// A filter checkbox, on the same line as the one before it when it fits there.
	private static void FilterCheckbox(string label, ref bool shown, bool first) {
		if (!first) {
			float width = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(label).X;
			ImGui.SameLine();
			if (ImGui.GetContentRegionAvail().X < width) {
				ImGui.NewLine();
			}
		}

		ImGui.Checkbox(label, ref shown);
	}
}
