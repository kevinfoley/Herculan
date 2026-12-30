using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The Properties panel's view of a trigger (a row-10 mission action), from the <c>.MSN</c>'s layout and
/// <see cref="MissionIndex"/> by GUID, read as "when this happens, do that": whose position its areas test, picked as one
/// choice; the areas; what else fires it, as links; with no area, what fires it in place of the three, and an area to add; the
/// Then list (<see cref="TriggerThenList"/>); Delete, with what references it as identity links; and what the game puts under Advanced. Every choice is an edit
/// (<see cref="ActionEditor"/>). <see cref="DrawSummary"/> is the same read-only, as a trigger area's view lists each trigger
/// testing it. A game's editor derives its own, which draws the parts that only its records hold.
/// </summary>
/// <param name="index">The mission's index.</param>
/// <param name="editor">Edits the trigger.</param>
/// <param name="selection">The selection.</param>
/// <param name="links">Draws the links to the areas and to what fires or references the trigger.</param>
/// <param name="then">Draws the Then list.</param>
public abstract class TriggerView(MissionIndex index, ActionEditor editor, SelectionState selection, PanelLinks links, TriggerThenList then) {
	/// <summary>Whose position the areas of a trigger of a type test, as the subject of "enters".</summary>
	/// <param name="type">The type.</param>
	protected abstract string Subject(short type);

	/// <summary>What to know of a type's choice of who, or null for nothing.</summary>
	/// <param name="type">The type.</param>
	protected abstract string? SubjectNote(short type);

	/// <summary>Draws which record a type that tests a particular one tests, as a choice; nothing for a game without such types.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="type">Its type.</param>
	/// <param name="locked">Whether every control is disabled.</param>
	protected virtual void DrawTarget(short guid, short type, bool locked) {
	}

	/// <summary>Draws the same as a link.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="type">Its type.</param>
	protected virtual void DrawTargetLink(short guid, short type) {
	}

	/// <summary>Draws the records of the kinds only the game has that fire a trigger, before the objects that do.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="alone">Whether the trigger has no area, so these say when it fires rather than what else fires it.</param>
	protected virtual void DrawOtherSources(short guid, bool alone) {
	}

	/// <summary>What a trigger that nothing fires says, with how to have something fire it.</summary>
	protected abstract string NothingFires { get; }

	/// <summary>Draws what references a trigger, one link per line.</summary>
	/// <param name="blockers">What keeps the trigger from being deleted.</param>
	protected virtual void DrawBlockers(TriggerDeleteBlockers blockers) {
		foreach (short group in blockers.Groups) {
			ImGui.PushID($"group{group}");
			links.ShortLayoutGroup(group);
			ImGui.PopID();
		}

		foreach (var key in blockers.Objects) {
			ImGui.PushID($"object{key.Row}.{key.Guid}");
			links.Object(key);
			ImGui.PopID();
		}
	}

	/// <summary>Draws the counts of what references a trigger and has no link: the templates of random tables.</summary>
	/// <param name="blockers">What keeps the trigger from being deleted.</param>
	protected virtual void DrawBlockerCounts(TriggerDeleteBlockers blockers) {
		if (blockers.Templates > 0) {
			ImGui.TextWrapped(blockers.Templates == 1 ? "1 template of a random table" : $"{blockers.Templates} templates of random tables");
		}
	}

	/// <summary>Draws what ends the view, under a collapsed header of its own; nothing for a game with nothing to put there.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	protected virtual void DrawAdvanced(short guid) {
	}

	/// <summary>A row-10 trigger's view; nothing for a GUID the layout has no trigger for.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public void Draw(short guid) {
		if (TypeOf(guid) is not { } type) {
			return;
		}

		bool locked = editor.WhyFixed(guid) != null;
		var name = links.Names.Trigger(guid);
		EditorText.Wrapped(name.Text);
		if (name.Number is { } number) {
			ImGui.TextDisabled(number);
		}

		ImGui.Separator();
		if (FilledAreas(guid).Count > 0) {
			DrawWho(guid, type, locked);
			DrawAreas(guid, locked);
			DrawFiredBy(guid);
		} else {
			DrawFiredWithoutArea(guid, locked);
		}

		ImGui.Separator();
		then.Draw(guid, locked);
		DrawDelete(guid);
		EditorText.Reason(editor.Failure);
		DrawAdvanced(guid);
	}

	/// <summary>A row-10 trigger's wiring, read-only, every record it mentions a link: what fires it, and what follows.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public void DrawSummary(short guid) {
		if (TypeOf(guid) is not { } type) {
			return;
		}

		ImGui.AlignTextToFramePadding();
		if (selection.Is(new ActionSelection(guid))) {
			NameText.Draw(links.Names.Trigger(guid));
		} else {
			links.Trigger(guid);
		}

		ImGui.Indent();
		EditorText.Wrapped($"Activates when {Subject(type)} enters:");
		DrawTargetLink(guid, type);

		foreach (short area in FilledAreas(guid)) {
			ImGui.PushID(area);
			links.LayoutArea(area);
			ImGui.PopID();
		}

		DrawFiredBy(guid);
		then.DrawSummary(guid);
		ImGui.Unindent();
	}

	// A trigger's type, or null for a GUID the layout has no trigger for.
	private short? TypeOf(short guid) => index.Layout.Entry(MissionSchema.ActionRow, guid) is { } entry
		? index.Layout.Schema.ActionType.Get(entry.Fields)
		: null;

	// "Activates when", whose position its areas test as one choice of the kinds, and for a kind that tests a particular record,
	// which one, in a second choice under it.
	private void DrawWho(short guid, short type, bool locked) {
		ImGui.Text("Activates when:");
		ImGui.SetNextItemWidth(-1f);
		ImGui.BeginDisabled(locked);
		if (EditorText.BeginCombo("##who", Who(type))) {
			for (short choice = 0; choice <= editor.LastType; choice++) {
				string? why = choice == type ? null : editor.WhyNoType(guid, choice);
				var flags = why != null ? ImGuiSelectableFlags.Disabled : ImGuiSelectableFlags.None;
				if (ImGui.Selectable(Who(choice), choice == type, flags) && choice != type) {
					editor.RequestType(guid, choice);
				}

				if (why != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
					ImGui.SetTooltip(why);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		DrawTarget(guid, type, locked);
		if (SubjectNote(type) is { } note) {
			EditorText.Note(note);
		}
	}

	// The subject of a type as a choice names it, capitalized.
	private string Who(short type) {
		string subject = Subject(type);
		return char.ToUpperInvariant(subject[0]) + subject[1..];
	}

	// "enters one of these areas:", each a choice of any area of the mission with Remove and a link, and Add after the last.
	private void DrawAreas(short guid, bool locked) {
		ImGui.Text("enters one of these areas:");
		ImGui.Indent();
		var areas = FilledAreas(guid);
		for (int slot = 0; slot < areas.Count; slot++) {
			short area = areas[slot];
			ImGui.PushID($"area{slot}");
			ImGui.BeginDisabled(locked);
			ImGui.SetNextItemWidth(ScaledImGui.Scaled(170f));
			if (AreaCombo("##area", links.Names.Area(area)) is { } chosen && chosen != area) {
				editor.RequestArea(guid, slot, chosen);
			}

			ImGui.SameLine();
			if (ImGui.SmallButton("Remove")) {
				editor.RequestRemoveArea(guid, slot);
			}

			ImGui.EndDisabled();
			links.LayoutArea(area);
			ImGui.PopID();
		}

		DrawAddArea(guid, locked);
		ImGui.Unindent();
	}

	// "Add an area", a choice of any area of the mission, with why it is disabled.
	private void DrawAddArea(short guid, bool locked) {
		string? why = editor.WhyNoAddArea(guid);
		ImGui.BeginDisabled(locked || why != null);
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(170f));
		if (AreaCombo("##addarea", new RecordName("Add an area")) is { } added) {
			editor.RequestAddArea(guid, added);
		}

		ImGui.EndDisabled();
		EditorText.Reason(why);
	}

	// With no area, "Activates when" is what fires it, in place of whose position its areas test: the game's own kinds of record, and
	// each object firing it when engaged or defeated, as links; with nothing, an emphasized note that nothing does. Then "Add an
	// area", whose first area brings in the choice of whose position (DrawWho). The stored kind and target are left as they are.
	private void DrawFiredWithoutArea(short guid, bool locked) {
		ImGui.Text("Activates when:");
		ImGui.Indent();
		var sources = index.Links(guid);
		DrawOtherSources(guid, alone: true);
		DrawFiringObjects(sources, " is ");
		if (!sources.FiredOtherwise) {
			EditorText.Emphasis(NothingFires);
		}

		ImGui.Spacing();
		DrawAddArea(guid, locked);
		EditorText.Note("With an area, it also activates when someone enters it, and \"Activates when\" then chooses who.");
		ImGui.Unindent();
	}

	// The objects firing a trigger when engaged, then those when defeated, each a link and <joint> before which.
	private void DrawFiringObjects(TriggerLinks sources, string joint) {
		foreach (var (key, when) in sources.Engaged.Select(key => (key, "engaged")).Concat(sources.Defeated.Select(key => (key, "defeated")))) {
			ImGui.PushID($"{when}{key.Row}.{key.Guid}");
			links.Object(key, EditorText.AfterRoom(joint + when));
			EditorText.After(joint + when);
			ImGui.PopID();
		}
	}

	// The areas it tests, up to the first empty slot or one naming no area, where the load stops.
	private IReadOnlyList<short> FilledAreas(short guid) {
		var areas = ActionEditing.Areas(editor.Source, guid);
		return areas.Take(ActionEditing.FilledAreas(areas)).ToList();
	}

	// A combo of every area of the mission, in layout order; answers the row-9 GUID of the one chosen, or null.
	private short? AreaCombo(string id, RecordName preview) {
		short? chosen = null;
		if (NameText.BeginCombo(id, preview)) {
			foreach (var area in index.Layout.Entries<TriggerArea12>()) {
				if (NameText.Selectable(links.Names.Area(area.Guid), $"area{area.Guid}", false)) {
					chosen = area.Guid;
				}
			}

			ImGui.EndCombo();
		}

		return chosen;
	}

	// What else fires it besides its areas, as links.
	private void DrawFiredBy(short guid) {
		var sources = index.Links(guid);
		if (!sources.FiredOtherwise) {
			return;
		}

		ImGui.Spacing();
		ImGui.Text("Also activated by:");
		ImGui.Indent();
		DrawOtherSources(guid, alone: false);
		DrawFiringObjects(sources, ", when ");
		ImGui.Unindent();
	}

	// A Delete button, or why the trigger cannot be deleted, with what references it as short identity links, one per line.
	private void DrawDelete(short guid) {
		ImGui.Separator();
		var blockers = editor.BlockersOf(guid);
		if (blockers.None) {
			if (ImGui.Button("Delete")) {
				editor.RequestDelete(guid);
			}

			return;
		}

		if (blockers.Fixed is { } reason) {
			EditorText.Reason(reason, "Cannot be deleted: ");
			return;
		}

		ImGui.PushID("delete");
		ImGui.TextWrapped("Cannot be deleted while these reference it:");
		DrawBlockers(blockers);
		DrawBlockerCounts(blockers);
		ImGui.PopID();
	}
}
