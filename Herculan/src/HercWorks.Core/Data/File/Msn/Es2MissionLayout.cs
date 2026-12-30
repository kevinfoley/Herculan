namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// A <see cref="MissionLayout"/> of an ES2 mission and its <c>.ENG</c>, which adds what ES2's files alone hold: the objectives,
/// by their index in row 17, the text lines, by <c>.ENG</c> id, and HERCULAN's own setting.
/// </summary>
public sealed class Es2MissionLayout : MissionLayout {
	private readonly List<LayoutLine> _lines = new();
	private readonly Dictionary<short, LayoutLine> _lineOf = new();
	private readonly List<LayoutObjective> _objectives = new();

	private Es2MissionLayout(MissionFile file, MissionStringFile? text) : base(Es2MissionSchema.Instance, file) {
		AddObjectives(file);
		AddLines(text);
		HasText = text != null;
		HerculanOnly = file.Extensions?.HerculanOnly == true;
	}

	/// <summary>The layout of a mission file, with its <c>.ENG</c> for the lines.</summary>
	/// <param name="file">The mission file.</param>
	/// <param name="text">The mission's <c>.ENG</c>, or null for none.</param>
	public static Es2MissionLayout Build(MissionFile file, MissionStringFile? text = null) => new(file, text);

	/// <inheritdoc cref="MissionExtensions.HerculanOnly"/>
	public bool HerculanOnly { get; }

	/// <summary>Row 17's objectives, by index; an entry the file ends inside of (<see cref="MissionFile.Objectives"/>) is left out.</summary>
	public IReadOnlyList<LayoutObjective> Objectives => _objectives;

	/// <summary>Whether the layout was built with the mission's <c>.ENG</c>.</summary>
	public bool HasText { get; }

	/// <summary>Every <c>.ENG</c> id but <c>-1</c>, in the order of its first record; empty without a <c>.ENG</c>.</summary>
	public IReadOnlyList<LayoutLine> Lines => _lines;

	/// <summary>The line of an <c>.ENG</c> id, or null when no record carries it.</summary>
	/// <param name="id">The <c>.ENG</c> id.</param>
	public LayoutLine? Line(short id) => _lineOf.GetValueOrDefault(id);

	private void AddObjectives(MissionFile file) {
		var objectives = file.Objectives ?? [];
		for (int i = 0; i < objectives.Length; i++) {
			if (objectives[i] is { } objective) {
				_objectives.Add(new LayoutObjective(i, (MissionObjective58)MsnRows.CopyRecord(objective),
					Presence(objective.ConditionRef, null, [])));
			}
		}
	}

	private void AddLines(MissionStringFile? text) {
		var strings = text?.Strings ?? [];
		var records = new Dictionary<short, List<int>>();
		var order = new List<short>();
		for (int i = 0; i < strings.Length; i++) {
			short id = strings[i].Guid;
			if (id == -1) {
				continue;
			}

			if (!records.TryGetValue(id, out var list)) {
				records[id] = list = new();
				order.Add(id);
			}

			list.Add(i);
		}

		foreach (short id in order) {
			var indices = records[id];
			short condition = strings[indices[0]].ConditionRef;
			int supplier = indices.Last(i => strings[i].ConditionRef == condition);
			var variations = indices.Where(i => strings[i].ConditionRef != condition)
				.Select(i => new LayoutTextVariation(i, strings[i].ConditionRef, strings[i].Val ?? "")).ToList();
			var line = new LayoutLine(id, indices, strings[supplier].Val ?? "", supplier, Presence(condition, null, []), variations);
			_lines.Add(line);
			_lineOf[id] = line;
		}
	}
}
