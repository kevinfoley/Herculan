using HercWorks.Core.Data.File.Msn;

namespace Herculan.Es2.Editor;

/// <summary><see cref="FormationField"/> for ES2, whose structure formations turn the structures on them and may have a base pad.</summary>
/// <param name="editor">Sets the formation.</param>
internal sealed class Es2FormationField(Es2FormationEditor editor) : FormationField(editor) {
	/// <inheritdoc/>
	protected override string LabelEnd(int memberRow, int formation) => editor.HasPad(memberRow, formation) ? ", base pad" : "";

	/// <inheritdoc/>
	protected override void DrawNotes(PlannedGroup group, IReadOnlyList<FormationPlace> places) {
		if (group.MemberRow != MissionSchema.StructureRow) {
			return;
		}

		if (places.Count > 0) {
			EditorText.Note("A structure standing on a place faces the way its line points.");
		}

		if (((Es2PlannedGroup)group).Setup.PaintsGround) {
			EditorText.Note("Picking a formation with no base pad also stops the group laying one.");
		}
	}
}
