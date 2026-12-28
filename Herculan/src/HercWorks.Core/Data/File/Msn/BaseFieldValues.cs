namespace HercWorks.Core.Data.File.Msn;

/// <summary>A record of a roster object's GUID under a condition other than its base's that sets a field.</summary>
/// <param name="Condition">The record's condition, a row-1 GUID.</param>
/// <param name="Value">The value the field takes when that condition holds.</param>
public sealed record FieldOverride(short Condition, short Value);

/// <summary>
/// A roster field as a GUID's base states it, the values records under other conditions set over it, and the edit of the
/// base's value, which leaves those records alone: the shared half of <see cref="StartingConditions"/>,
/// <see cref="RadarSettings"/> and <see cref="CruiseSpeeds"/>.
///
/// <para>A value other than the field's unset value is written in the base's supplier (<see cref="Es2MissionDocument.SetField"/>);
/// the unset value is written in the base's records only (<see cref="Es2MissionDocument.UnsetBaseField"/>), where
/// <see cref="Es2MissionDocument.SetField"/> would unset it in every record of the GUID and take the other versions' values with
/// it.</para>
/// </summary>
public static class BaseFieldValues {
	/// <summary>A field of its row's GUID in its base; throws for a GUID no record carries.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="field">The field.</param>
	/// <param name="guid">The GUID.</param>
	public static short Current(Es2MissionDocument document, MsnField field, short guid) => field.Get(Entry(document, field.Row, guid).Fields);

	/// <summary>
	/// Each condition other than the base's under which a record of the GUID sets the field, in file order, with
	/// the value the last such record sets.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="field">The field.</param>
	/// <param name="guid">The GUID.</param>
	public static IReadOnlyList<FieldOverride> Overrides(Es2MissionDocument document, MsnField field, short guid) {
		var overrides = new List<FieldOverride>();
		foreach (var variation in Entry(document, field.Row, guid).Variations.Where(variation => variation.Words.Contains(field.Word))) {
			var set = new FieldOverride(variation.Condition, field.Get(variation.Fields));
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
	/// Sets a field of its row's GUID in its base to a value, by the
	/// rules in the class summary. Throws <see cref="InvalidOperationException"/> with the template refusal for
	/// the unset value where a template the base picks supplies another value, which an overlay cannot unset.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="field">The field.</param>
	/// <param name="guid">The GUID.</param>
	/// <param name="value">The value.</param>
	/// <param name="templateRefusal">The message thrown when the unset value is refused.</param>
	public static MsnEdit Set(Es2MissionDocument document, MsnField field, short guid, short value, string templateRefusal) =>
		document.Change(() => Apply(document, field, guid, value, templateRefusal));

	/// <summary>
	/// Sets a field of several GUIDs of its row in their bases to one value, as one edit, by <see cref="Set"/>'s rules. When
	/// one is refused, none is set.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="field">The field.</param>
	/// <param name="guids">The GUIDs.</param>
	/// <param name="value">The value.</param>
	/// <param name="templateRefusal">The message thrown when the unset value is refused.</param>
	public static MsnEdit SetEach(Es2MissionDocument document, MsnField field, IEnumerable<short> guids, short value, string templateRefusal) =>
		document.Change(() => {
			foreach (short guid in guids) {
				Apply(document, field, guid, value, templateRefusal);
			}
		});

	// One GUID's part of Set, inside a change. UnsetBaseField puts back what it wrote before it throws, so Current reads the
	// value the base had.
	private static void Apply(Es2MissionDocument document, MsnField field, short guid, short value, string templateRefusal) {
		if (value != field.Unset) {
			document.SetField(field, guid, value);
			return;
		}

		try {
			document.UnsetBaseField(field, guid);
		} catch (InvalidOperationException) when (Current(document, field, guid) != value) {
			throw new InvalidOperationException(templateRefusal);
		}
	}

	private static LayoutEntry Entry(Es2MissionDocument document, int row, short guid) =>
		document.Layout.Entry(row, guid) ?? throw new InvalidOperationException($"Row {row} has no record with GUID {guid}.");
}
