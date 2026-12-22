using HercWorks.Core.Data.File;
using Herculan.Engine.Content;

namespace Herculan.Es1;

/// <summary>
/// The simulator's string tables by language, with the English entry standing in where a French or German table lacks one.
/// The stand-in is this engine's own: retail reads memory it never set for the entries the expansion added to its English
/// tables alone (docs/es1/formats/str-strings.md#what-the-french-and-german-tables-lack). A table that holds an entry
/// keeps it, so a release whose tables are whole is read as it is.
/// </summary>
public static class Es1LanguageStrings {
	/// <summary>
	/// The table in the content's language, each group followed by the English table's entries past its own count, and the
	/// English table's groups past its own.
	/// </summary>
	/// <param name="content">The install's files.</param>
	/// <param name="name">The table's file name.</param>
	/// <returns>The table, the English one when the language has none, or null when neither reads.</returns>
	public static StringFile? Load(GameContent content, string name = SimStrings.SimulatorStrings) {
		var table = SimStrings.Load(content, name);
		if (content.Language == GameLanguage.English) {
			return table;
		}

		var english = SimStrings.LoadUntranslated(content, name);
		if (table == null || english == null) {
			return table ?? english;
		}

		return new StringFile {
			Groups = Enumerable.Range(0, Math.Max(table.GroupCount, english.GroupCount))
				.Select(group => table.Group(group).Concat(english.Group(group).Skip(table.Group(group).Count)).ToArray())
				.ToArray(),
		};
	}

	/// <summary>
	/// The sound catalog's rows with each row that has no name, or lies past the table's end, taken from the English table.
	/// Such a row's volume, attribute byte 1, is scaled by row 0's volumes, since the retail French and German tables play
	/// every sound at half the English volume (docs/es1/simulation/sound-catalog.md#the-expansions-french-and-german-sounds).
	/// </summary>
	/// <param name="rows">The language's rows.</param>
	/// <param name="english">The English table's rows.</param>
	public static IReadOnlyList<StringFile.Entry> SoundRows(IReadOnlyList<StringFile.Entry> rows, IReadOnlyList<StringFile.Entry> english) {
		int volume = Volume(rows), englishVolume = Volume(english);
		return Enumerable.Range(0, Math.Max(rows.Count, english.Count)).Select(row => {
			if (row >= english.Count || (row < rows.Count && rows[row].Text.Length != 0)) {
				return rows[row];
			}

			byte[] attributes = [.. english[row].Attributes];
			if (attributes.Length > 1 && volume > 0 && englishVolume > 0) {
				attributes[1] = (byte)Math.Min(attributes[1] * volume / englishVolume, sbyte.MaxValue);
			}

			return new StringFile.Entry(english[row].Text, attributes);
		}).ToArray();

		static int Volume(IReadOnlyList<StringFile.Entry> table) =>
			table.Count > 0 && table[0].Attributes.Length > 1 ? table[0].Attributes[1] : 0;
	}
}
