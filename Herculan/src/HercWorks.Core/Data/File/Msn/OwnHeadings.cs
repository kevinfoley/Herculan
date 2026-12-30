namespace HercWorks.Core.Data.File.Msn;

/// <summary>A record of a GUID under a condition other than its base's that names a heading.</summary>
/// <param name="Condition">The record's condition, a row-1 GUID.</param>
/// <param name="Degrees">The heading in degrees, or null for a heading the mission does not have, which resolves to none.</param>
public sealed record HeadingOverride(short Condition, short? Degrees);

/// <summary>
/// The own heading of a structure or ground vehicle (row 14) or of a group (row 16), in whole degrees, as the row-7 record its
/// GUID's base names (docs/retail/formats/msn-mission-file.md, "Row #7 field decode"), and the edit of it. With none, a
/// structure faces its group's heading turned by its formation slot's own turn, and one of its own replaces both
/// (docs/retail/formats/script-dat.md, "A base formation slot also turns the structure"); a group faces along its first
/// order's route's first leg, or 0 with no leg, and its heading turns its formation and every member with none of its own
/// (docs/retail/formats/script-dat.md#placement--the-actual-rule, rules 4 and 7).
///
/// <para>An edit leaves the records under other conditions alone. A heading is written into the row-7 record the base names
/// when nothing else names that record (<see cref="Private"/>) and the base's own record does, not a template that others can
/// pick; otherwise the base is pointed at a shareable heading of the same
/// degrees (<see cref="MissionDocument.ShareableHeading"/>) or at one appended. Taking it away unsets the base's own records
/// only (<see cref="MissionDocument.UnsetBaseField"/>) and removes a heading record nothing else names.</para>
/// </summary>
public static class OwnHeadings {
	private const int StructureRow = MissionSchema.StructureRow;
	private const int GroupRow = MissionSchema.GroupRow;
	private const int HeadingRow = MissionSchema.HeadingRow;

	/// <summary>Whether a row has a heading of its own that is edited here: the structures' and the groups'.</summary>
	/// <param name="row">The row.</param>
	public static bool Carries(int row) => row is StructureRow or GroupRow;

	/// <summary>A GUID's own heading in degrees; null when its base names none, or one the mission lacks.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	public static short? Degrees(MissionDocument document, int row, short guid) =>
		DegreesOf(document, Field(document, row).Get(Entry(document, row, guid).Fields));

	/// <summary>
	/// Each condition other than the base's under which a record of the GUID names a heading, in file order, with the heading
	/// the last such record names.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The records' row.</param>
	/// <param name="guid">The GUID.</param>
	public static IReadOnlyList<HeadingOverride> Overrides(MissionDocument document, int row, short guid) {
		var field = Field(document, row);
		var overrides = new List<HeadingOverride>();
		foreach (var variation in Entry(document, row, guid).Variations.Where(variation => variation.Words.Contains(field.Word))) {
			var set = new HeadingOverride(variation.Condition, DegreesOf(document, field.Get(variation.Fields)));
			int at = overrides.FindIndex(known => known.Condition == variation.Condition);
			if (at >= 0) {
				overrides[at] = set;
			} else {
				overrides.Add(set);
			}
		}

		return overrides;
	}

	/// <summary>
	/// Why a GUID's heading cannot be taken away, or null when it can: a
	/// group that the game cannot do without one (<see cref="MissionSchema.WhyGroupNeedsHeading"/>), or a structure whose
	/// random table would supply one in its place (<see cref="MissionDocument.TemplateSets"/>).
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	public static string? WhyNoNone(MissionDocument document, int row, short guid) =>
		row == GroupRow ? document.Schema.WhyGroupNeedsHeading(document.Layout, Entry(document, row, guid).Fields)
			: document.TemplateSets(Field(document, row), guid) ? MissionDocument.TemplateSupplies
			: null;

	/// <summary>
	/// Sets a GUID's own heading, taken to 0
	/// to 359, or with null takes it away, by the rules in the class summary. Throws <see cref="InvalidOperationException"/>
	/// for a GUID no record carries, and for null where <see cref="WhyNoNone"/> answers.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="row">The row.</param>
	/// <param name="guid">The GUID.</param>
	/// <param name="degrees">The heading in degrees, taken to 0 to 359, or null to take it away.</param>
	public static MsnEdit Set(MissionDocument document, int row, short guid, short? degrees) {
		var field = Field(document, row);
		short named = field.Get(Entry(document, row, guid).Fields);
		bool ownsNamed = named != -1 && !document.SuppliedByTemplate(field, guid) && Private(document, named);
		if (degrees == null && WhyNoNone(document, row, guid) is { } reason) {
			throw new InvalidOperationException(reason);
		}

		return document.Change(() => {
			if (degrees is not { } wanted) {
				document.UnsetBaseField(field, guid);
				if (ownsNamed) {
					document.Remove(HeadingRow, named);
				}

				return;
			}

			short turned = (short)((wanted % 360 + 360) % 360);
			if (ownsNamed) {
				document.RewriteEvery<Heading10>(HeadingRow, named, heading => heading.Degrees = turned);
				return;
			}

			document.SetField(field, guid, Shared(document, turned));
		});
	}

	/// <summary>
	/// The GUID of a shareable row-7 heading of a number of degrees (<see cref="MissionDocument.ShareableHeading"/>), appended
	/// when there is none, inside the caller's <see cref="MissionDocument.Change"/>.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="degrees">The heading in degrees, 0 to 359.</param>
	internal static short Shared(MissionDocument document, short degrees) {
		short shared = document.ShareableHeading(degrees);
		if (shared == -1) {
			document.Append(HeadingRow, new Heading10 { ConditionRef = -1, RandomTableKey = -1, Unk06 = -1, Degrees = degrees }, out shared);
		}

		return shared;
	}

	/// <summary>
	/// Whether a row-7 GUID is one record, unconditioned and picking from no random table, that one field alone
	/// names (<see cref="MissionDocument.Namers"/>), every record counted whatever its condition, templates included. Such a record can be rewritten without turning anything else.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="heading">The row-7 GUID.</param>
	public static bool Private(MissionDocument document, short heading) {
		var records = (document.Mission.Headings ?? []).Where(record => record.GUID == heading).ToList();
		return records is [{ ConditionRef: -1, RandomTableKey: -1 }] && document.Namers(HeadingRow, heading).Count == 1;
	}

	private static MsnField Field(MissionDocument document, int row) => row switch {
		StructureRow => document.Schema.RosterHeading(StructureRow),
		GroupRow => document.Schema.GroupHeading,
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 14 and 16 carry a heading edited here."),
	};

	private static short? DegreesOf(MissionDocument document, short heading) =>
		heading != -1 && document.Layout.Entry<Heading10>(heading)?.Fields is { } record ? record.Degrees : null;

	private static LayoutEntry Entry(MissionDocument document, int row, short guid) =>
		document.Layout.Entry(row, guid) ?? throw new InvalidOperationException($"Row {row} has no record with GUID {guid}.");
}
