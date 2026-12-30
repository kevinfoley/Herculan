using HercWorks.Core.Data.File.Msn;
using Herculan.Engine.Platform;
using ImGuiNET;

namespace Herculan.Engine.Editor;

/// <summary>A type offered in a member slot's choice.</summary>
/// <param name="Type">The type's index.</param>
/// <param name="Name">The name it is offered under.</param>
/// <param name="WhyNot">Why it cannot be picked there, or null when it can.</param>
public readonly record struct SlotType(int Type, string Name, string? WhyNot = null);

/// <summary>The types one part of an empty slot's choice offers.</summary>
/// <param name="Heading">What heads them, or null where the choice has one part.</param>
/// <param name="Types">The types.</param>
public sealed record SlotTypes(string? Heading, IEnumerable<SlotType> Types);

/// <summary>A member's type as its slot's choice shows it.</summary>
/// <param name="Type">The type's index.</param>
/// <param name="Name">The type's name.</param>
/// <param name="Types">The types it can become, its own included.</param>
/// <param name="WhyFixed">Why its type cannot be changed, or null when it can.</param>
/// <param name="Drawn">Whether a random table picks its type, so its own view sets it.</param>
public sealed record SlotMember(int Type, string Name, IEnumerable<SlotType> Types, string? WhyFixed, bool Drawn);

/// <summary>
/// The members of a herc, flyer or structure group outside the player's squad in its view, one row per member slot, which is
/// its place in the group's formation: slot 0 stands on the group's position and each later slot on its formation's spot for
/// it. A slot past the places the group offers (<see cref="Places"/>) stands on the group's position again. The rows run to the
/// last slot a record of the group fills, and one more while the group has a place for it, so a lone member shows one empty
/// slot rather than its formation's every one.
///
/// <para>Each row has the member's link and a choice: a member's type (<see cref="Member"/>), changed in the member's own record
/// (<see cref="RequestType"/>); or "Empty", which deletes it as its own Delete does (<see cref="ObjectDeleter"/>), refused as
/// that is. An empty slot's choice (<see cref="Addable"/>) adds a unit there (<see cref="MemberPlacer.RequestJoin"/>). A member
/// whose type is picked by a random table keeps that type here: its own view sets it. Every edit waits for the frame's ImGui to
/// be rendered.</para>
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="index">The mission's index.</param>
/// <param name="links">Draws the links to the members.</param>
/// <param name="deleter">Deletes the member of a slot set to "Empty".</param>
public abstract class GroupSlotsView(MissionDocument source, MissionIndex index, PanelLinks links, ObjectDeleter deleter) {
	// In pixels on a 100% display (ScaledImGui.Scaled).
	private const float NumberWidth = 24f;
	private const float TypeWidth = 200f;

	/// <summary>How many slots a group offers members.</summary>
	/// <param name="group">The group.</param>
	protected abstract int Places(PlannedGroup group);

	/// <summary>What adds a member to a group.</summary>
	/// <param name="group">The group.</param>
	protected abstract MemberPlacer Placer(PlannedGroup group);

	/// <summary>The types an empty slot of a group can be filled with.</summary>
	/// <param name="group">The group.</param>
	/// <param name="slot">The member slot.</param>
	protected abstract IEnumerable<SlotTypes> Addable(PlannedGroup group, int slot);

	/// <summary>A member's type and what it can become.</summary>
	/// <param name="group">The group.</param>
	/// <param name="member">The member.</param>
	protected abstract SlotMember Member(PlannedGroup group, PlannedObject member);

	/// <summary>Asks for a member to become a type.</summary>
	/// <param name="key">The member's record.</param>
	/// <param name="type">The type.</param>
	protected abstract void RequestType(ObjectKey key, int type);

	/// <summary>Why the last change of a member's type could not be made, or null.</summary>
	/// <param name="group">The group.</param>
	protected abstract string? TypeFailure(PlannedGroup group);

	/// <summary>Draws a group's slots.</summary>
	/// <param name="group">The group, not the player's squad.</param>
	public void Draw(PlannedGroup group) {
		int places = Places(group);
		int most = source.Schema.MembersPerGroup;
		int last = -1;
		for (int slot = 0; slot < most; slot++) {
			if (!source.MemberSlotFree(group.Guid, slot)) {
				last = slot;
			}
		}

		var placed = new Dictionary<int, PlannedObject>();
		foreach (var key in group.Members) {
			if (index.Plan.Object(key) is { } member) {
				placed.TryAdd(member.MemberIndex, member);
			}
		}

		var shown = index.Layout.Entry(MissionSchema.GroupRow, group.Guid)?.Fields;
		int rows = Math.Min(most, Math.Max(1, last + 1 < places ? last + 2 : last + 1));
		ImGui.TextUnformatted($"Members: {group.Members.Count}");
		EditorText.Tooltip("Each unit in the group has its own slot in the formation, though a unit may override its starting position.");
		ImGui.PushID("slots");
		for (int slot = 0; slot < rows; slot++) {
			ImGui.PushID(slot);
			float start = ImGui.GetCursorPosX();
			ImGui.AlignTextToFramePadding();
			ImGui.TextUnformatted($"{slot + 1}");
			ImGui.SameLine(start + ScaledImGui.Scaled(NumberWidth));
			if (placed.TryGetValue(slot, out var member)) {
				DrawMember(group, member);
			} else if (shown != null && source.Schema.GroupMember(slot).Get(shown) is var guid and not -1) {
				DrawUnplaced(group, guid);
			} else {
				DrawEmpty(group, slot);
			}

			if (group.MemberRow == MissionSchema.StructureRow && slot > 0 && slot >= places) {
				EditorText.Note(places <= 1
					? "Stands on the group's position: its formation has one slot."
					: $"Stands on the group's position: its formation has {places} slots.");
			}

			ImGui.PopID();
		}

		ImGui.PopID();
		var placer = Placer(group);
		if (rows > placed.Count) {
			EditorText.Reason(placer.WhyNoAdd);
		}

		EditorText.Reason(TypeFailure(group), "Not changed: ");
		EditorText.Reason(placer.Failure, "Not added: ");
		EditorText.Reason(deleter.Failure, "Not deleted: ");
	}

	// A member this group slots: its type, a choice within its kind or Empty, which deletes it, and its link.
	private void DrawMember(PlannedGroup group, PlannedObject member) {
		var key = member.Key;
		var sceneObject = index.ObjectOf(key);
		var current = Member(group, member);
		string? drawn = current.Drawn ? "Its type is picked by a random table: change it in its own view." : null;
		var blockers = sceneObject != null ? deleter.BlockersOf(sceneObject) : null;
		string? noEmpty = blockers == null ? "It is not in the scene."
			: blockers.None ? null
			: blockers.Fixed ?? "The mission references or needs it; its own view says what.";
		string? goes = blockers?.RemovedGroups.Any(removed => removed.Group == group.Guid) == true
			? "It is the group's last member; removing it also removes the group."
			: null;

		ImGui.SetNextItemWidth(ScaledImGui.Scaled(TypeWidth));
		ImGui.BeginDisabled(current.WhyFixed != null);
		if (EditorText.BeginCombo("##type", current.Name)) {
			if (Entry("Empty: delete it", false, noEmpty, goes) && sceneObject != null) {
				deleter.Request(sceneObject);
			}

			ImGui.Separator();
			foreach (var type in current.Types) {
				if (Entry(type.Name, type.Type == current.Type, drawn ?? type.WhyNot) && type.Type != current.Type) {
					RequestType(key, type.Type);
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		ImGui.SameLine();
		if (sceneObject != null) {
			links.Link(new RecordName(links.Names.MemberName(key)), new ObjectSelection(key.Row, key.Guid));
		} else {
			NameText.Draw(new RecordName(links.Names.MemberName(key)));
		}

		EditorText.Reason(current.WhyFixed);
		if (OwnPoint(key)) {
			EditorText.Note("Stands at its own position, not on this slot's position.");
		}
	}

	// A slot whose record this group does not place: one referencing no record the mission has, or one an earlier group slots.
	private void DrawUnplaced(PlannedGroup group, short guid) {
		var key = new ObjectKey(group.MemberRow, guid);
		var planned = index.Plan.Object(key);
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(TypeWidth));
		ImGui.BeginDisabled();
		if (EditorText.BeginCombo("##type", planned != null ? links.Names.TypeName(key) : "Missing")) {
			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		if (planned != null) {
			ImGui.SameLine();
			links.Object(key);
			EditorText.Note(planned.Group != group.Guid
				? "An earlier group also references it, and places it."
				: "It is not in the scene.");
		} else {
			EditorText.Note(group.MemberRow switch {
				MissionSchema.MechRow => "References a missing HERC.",
				MissionSchema.FlyerRow => "References a missing flyer.",
				_ => "References a missing structure.",
			});
		}
	}

	// An empty slot: a choice of the types the group's kind takes, which adds one there. Why none can be added to the group at
	// all is said once, under the rows.
	private void DrawEmpty(PlannedGroup group, int slot) {
		var placer = Placer(group);
		string? why = placer.WhyNotFillSlot(group.Guid, slot);
		ImGui.SetNextItemWidth(ScaledImGui.Scaled(TypeWidth));
		ImGui.BeginDisabled(why != null);
		if (EditorText.BeginCombo("##type", "Empty")) {
			bool first = true;
			foreach (var part in Addable(group, slot)) {
				if (!first) {
					ImGui.Separator();
				}

				first = false;
				if (part.Heading != null) {
					ImGui.TextDisabled(part.Heading);
				}

				foreach (var type in part.Types) {
					if (Entry(type.Name, false, type.WhyNot)) {
						placer.RequestJoin(group.Guid, slot, type.Type);
					}
				}
			}

			ImGui.EndCombo();
		}

		ImGui.EndDisabled();
		if (why != placer.WhyNoAdd) {
			EditorText.Reason(why);
		}
	}

	// One choice of a list: disabled, saying <why> on hover, when <why> is set; else saying <hover> on hover, if set.
	private static bool Entry(string label, bool selected, string? why, string? hover = null) {
		bool chosen = ImGui.Selectable(label, selected, why != null ? ImGuiSelectableFlags.Disabled : ImGuiSelectableFlags.None);
		if ((why ?? hover) is { } tip && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
			ImGui.SetTooltip(tip);
		}

		return chosen && why == null;
	}

	// Whether <key>'s record names a point of its own the layout has, which it stands on.
	private bool OwnPoint(ObjectKey key) =>
		index.Layout.Entry(key.Row, key.Guid) is { } entry
			&& source.Schema.RosterPosition(key.Row).Get(entry.Fields) is var point and not -1
			&& index.Layout.Entry<MapPoint22>(point) != null;
}
