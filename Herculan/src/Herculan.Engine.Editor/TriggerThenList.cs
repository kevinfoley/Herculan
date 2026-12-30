using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>
/// The trigger view's Then list: what happens when the trigger activates, every entry editable and an Add menu over them. The
/// groups it brings in, with how every such group arrives, then what else a game's triggers do, which the game's editor draws in
/// its own. Each entry that waits on the trigger is written in the record that holds the link (<see cref="TriggerFollower"/>), so
/// removing a group clears that link alone; the arrival is the trigger's own.
/// </summary>
/// <param name="index">The mission's index.</param>
/// <param name="editor">Edits the trigger and what waits on it.</param>
/// <param name="links">Draws the links to what follows the trigger.</param>
public abstract class TriggerThenList(MissionIndex index, ActionEditor editor, PanelLinks links) {
	/// <summary>The widest a menu entry is drawn, in pixels: the Properties panel's width.</summary>
	protected static float MenuWidth => ScaledImGui.Scaled(EditorPanels.Width);

	/// <summary>The arrivals the Arrives choice offers, in its order, as a trigger's verb holds them.</summary>
	protected abstract IReadOnlyList<short> Arrivals { get; }

	/// <summary>An arrival in a word or two, after "arrives".</summary>
	/// <param name="verb">The trigger's verb.</param>
	protected abstract string ArrivalKind(short verb);

	/// <summary>
	/// An arrival as the Arrives choice names it. A verb no arrival is offered for reads as the one the game takes it for.
	/// </summary>
	/// <param name="verb">The trigger's verb.</param>
	protected abstract string ArrivalChoice(short verb);

	/// <summary>What an arrival does, for the Arrives choice's tooltip.</summary>
	/// <param name="verb">The trigger's verb.</param>
	protected abstract string ArrivalNote(short verb);

	/// <summary>Draws what a trigger does besides bringing in groups; answers whether there was anything.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="follows">What waits on it.</param>
	/// <param name="locked">Whether every control is disabled.</param>
	protected abstract bool DrawOthers(short guid, IReadOnlyList<TriggerFollower> follows, bool locked);

	/// <summary>Draws the line of something other than a group that waits on a trigger, read-only.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="follower">What waits on it.</param>
	protected virtual void DrawSummaryEntry(short guid, TriggerFollower follower) {
	}

	/// <summary>Draws what a trigger's own record does, read-only, after what waits on it; answers whether there was anything.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	protected abstract bool DrawSummaryOwn(short guid);

	/// <summary>Draws the Add menu's entries after "Bring in a group".</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="follows">What waits on it, which the menu leaves out.</param>
	protected abstract void DrawAddOthers(short guid, IReadOnlyList<TriggerFollower> follows);

	/// <summary>A row-10 trigger's Then list; every control disabled when locked.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="locked">Whether every control is disabled.</param>
	public void Draw(short guid, bool locked) =>
		DrawList(guid, locked, "Then:", "Nothing happens when it activates yet: Add... lists what can.");

	/// <summary>A row-10 trigger's Then list, read-only, each record a link, as a trigger area's view lists it.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	public void DrawSummary(short guid) {
		ImGui.Text("Then:");
		ImGui.Indent();
		if (!DrawSummaryEntries(guid)) {
			EditorText.Note("nothing happens when it activates");
		}

		ImGui.Unindent();
	}

	/// <summary>Draws a trigger's list under a heading, with Add... beside it.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="locked">Whether every control is disabled.</param>
	/// <param name="heading">The heading.</param>
	/// <param name="none">What an empty list says.</param>
	protected void DrawList(short guid, bool locked, string heading, string none) {
		var follows = index.Links(guid).Follows;
		ImGui.AlignTextToFramePadding();
		ImGui.Text(heading);
		ImGui.SameLine();
		DrawAddMenu(guid, follows, locked);
		ImGui.Indent();
		bool any = DrawGroups(guid, follows.OfType<BringsInGroup>().ToList(), locked);
		any |= DrawOthers(guid, follows, locked);
		if (!any) {
			EditorText.Note(none);
		}

		ImGui.Unindent();
	}

	/// <summary>Draws the read-only list's entries, one line each; answers whether there was any.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	protected bool DrawSummaryEntries(short guid) {
		var follows = index.Links(guid).Follows;
		foreach (var follower in follows) {
			ImGui.PushID(follower.GetHashCode());
			if (follower is BringsInGroup bring) {
				string arrives = $" arrives {ArrivalKind(Verb(guid))}";
				links.ShortLayoutGroup(bring.Group, EditorText.AfterRoom(arrives));
				EditorText.After(arrives);
			} else {
				DrawSummaryEntry(guid, follower);
			}

			ImGui.PopID();
		}

		return DrawSummaryOwn(guid) || follows.Count > 0;
	}

	/// <summary>Draws a Remove button that takes something off a trigger.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	/// <param name="follower">What waits on it.</param>
	/// <param name="locked">Whether the button is disabled.</param>
	/// <param name="consequence">What removing it does, on hover, or null for nothing to say.</param>
	protected void RemoveButton(short guid, TriggerFollower follower, bool locked, string? consequence) {
		ImGui.BeginDisabled(locked);
		if (ImGui.SmallButton("Remove")) {
			editor.RequestUnfollow(guid, follower);
		}

		ImGui.EndDisabled();
		EditorText.Tooltip(consequence);
	}

	/// <summary>A trigger by its number alone, for a note that a link already names in full.</summary>
	/// <param name="guid">The trigger's row-10 GUID.</param>
	protected string TriggerNumber(short guid) =>
		RecordName.NumberIn(index.Layout, MissionSchema.ActionRow, guid) is { } number ? $"trigger {number}" : "a trigger";

	// How the groups waiting on a trigger the layout has arrive, as its base says it.
	private short Verb(short guid) => index.Layout.Schema.ActionVerb.Get(index.Layout.Entry(MissionSchema.ActionRow, guid)!.Fields);

	// The groups it brings in, each a link with Remove, then how every one of them arrives; whether there was any.
	private bool DrawGroups(short guid, IReadOnlyList<BringsInGroup> groups, bool locked) {
		if (groups.Count == 0) {
			return false;
		}

		ImGui.Text("Brings in:");
		ImGui.Indent();
		foreach (var bring in groups) {
			ImGui.PushID($"bring{bring.Group}");
			links.LayoutGroup(bring.Group, EditorText.ButtonRoom("Remove"));
			ImGui.SameLine();
			RemoveButton(guid, bring, locked, "Removing it puts the group in the mission from the start.");
			ImGui.PopID();
		}

		DrawArrival(guid, groups.Count, locked);
		ImGui.Unindent();
		return true;
	}

	// "Arrives:", how the <groups> groups it brings in arrive, one choice for all of them.
	private void DrawArrival(short guid, int groups, bool locked) {
		short verb = Verb(guid);
		ImGui.AlignTextToFramePadding();
		ImGui.Text("Arrives:");
		ImGui.SameLine();
		ImGui.SetNextItemWidth(-1f);
		ImGui.BeginDisabled(locked);
		string current = ArrivalChoice(verb);

		// What the arrival does on hover of the closed choice, not under it: open, the last item is the list's.
		if (!EditorText.BeginCombo("##arrives", current)) {
			EditorText.Tooltip(ArrivalNote(verb) + "\n\n" + (groups > 1
				? "These groups arrive the same way: the arrival is set on the trigger, for every group it brings in."
				: "The arrival is set on the trigger: every group it brings in arrives the same way."));
		} else {
			foreach (short offered in Arrivals) {
				string choice = ArrivalChoice(offered);
				if (ImGui.Selectable(choice, choice == current) && choice != current) {
					editor.RequestVerb(guid, offered);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		if (verb is < 0 or > ActionEditing.LastVerb) {
			EditorText.Note($"Stored as {verb}: the group arrives in place.");
		}
	}

	// The Add... button and its menu: bring in a group, then what else the game's triggers do.
	private void DrawAddMenu(short guid, IReadOnlyList<TriggerFollower> follows, bool locked) {
		ImGui.BeginDisabled(locked);
		if (ImGui.SmallButton("Add...")) {
			ImGui.OpenPopup("thenAdd");
		}

		ImGui.EndDisabled();
		if (!ImGui.BeginPopup("thenAdd")) {
			return;
		}

		if (ImGui.BeginMenu("Bring in a group")) {
			foreach (var group in index.Groups) {
				var follower = new BringsInGroup(group.Guid);
				if (follows.Contains(follower)) {
					continue;
				}

				string? why = editor.WhyNoFollow(follower);
				string now = group.Waiting ? $" (now waits on {TriggerNumber(group.DeploymentAction)})" : "";
				if (ImGui.MenuItem($"{NameText.Fit(links.Names.Group(group.Guid).Full + now, MenuWidth)}##{group.Guid}", string.Empty, false, why == null)) {
					editor.RequestFollow(guid, follower);
				}

				EditorText.Tooltip(why);
			}

			ImGui.EndMenu();
		}

		DrawAddOthers(guid, follows);
		ImGui.EndPopup();
	}
}
