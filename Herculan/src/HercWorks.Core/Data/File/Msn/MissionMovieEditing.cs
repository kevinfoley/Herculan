namespace HercWorks.Core.Data.File.Msn;

/// <summary>What plays a movie the mission chooses: its briefing (row 4) or its debrief (row 5).</summary>
public enum MissionMovie {
	Briefing,
	Debrief,
}

/// <summary>
/// The briefing's and the debrief's movies as record edits of a <see cref="Es2MissionDocument"/>
/// (docs/retail/formats/msn-mission-file.md#row-3-field-decode--the-movie-choice-record-dat_00470666-8-bytesrecord).
///
/// <list type="bullet">
/// <item>The text package and the debrief each reference one row-3 GUID. Its records are movie ids under conditions, and the
/// last to survive replaces the others, so an unconditioned record, the <b>base</b>, is kept before the conditioned ones.</item>
/// <item>For a GUID none of whose records survive the load takes the movie id from before the row's array, out of bounds
/// (<c>MsnGen_ParseMsnFile</c> (<c>00417b67</c>)), so an edit gives a GUID with no base one of <see cref="None"/>.</item>
/// <item>A GUID the briefing and the debrief share is copied before one of them is edited, so the other keeps its movie.</item>
/// </list>
/// </summary>
public static class MissionMovieEditing {
	/// <summary>The movie id that plays nothing (docs/retail/shell/movies-and-sound.md#the-shells-movies).</summary>
	public const short None = -1;

	private const int MovieRow = Es2MissionSchema.MovieRow;

	/// <summary>The row-3 GUID a mission's briefing or debrief references, <c>-1</c> for none.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="movie">The briefing's or the debrief's.</param>
	public static short RefOf(Es2MissionDocument document, MissionMovie movie) =>
		movie == MissionMovie.Debrief ? DebriefText.MovieRef(document)
		: Es2TextEditing.PackageRecord(document) is { } record ? document.Mission.Texts![record].MovieRef : (short)-1;

	/// <summary>The movie id under a condition, <see cref="None"/> for no movie; null when no record carries the condition.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="movie">The briefing's or the debrief's.</param>
	/// <param name="condition">The condition's GUID, <c>-1</c> for the base.</param>
	public static short? Under(Es2MissionDocument document, MissionMovie movie, short condition) =>
		RefOf(document, movie) is var guid && guid != -1 && LastIndex(document, guid, condition) is { } index
			? Records(document)[index].Value : null;

	/// <summary>The conditions under which another movie replaces the base, in the order the row first uses them.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="movie">The briefing's or the debrief's.</param>
	public static IReadOnlyList<short> Conditions(Es2MissionDocument document, MissionMovie movie) {
		short guid = RefOf(document, movie);
		return guid == -1 ? [] : Records(document).Where(record => record.GUID == guid && record.ConditionRef != -1)
			.Select(record => record.ConditionRef).Distinct().ToList();
	}

	/// <summary>
	/// Sets the movie under a condition, adding the text package or a debrief record with no lines when the mission has none. No movie at
	/// all, <see cref="None"/> as the base with no conditioned movie beside it, clears the reference, as the retail missions
	/// without a movie have it. A debrief movie under a new condition is placed by <see cref="DebriefText.Outcomes"/>' order.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="movie">The briefing's or the debrief's.</param>
	/// <param name="condition">The condition's GUID, <c>-1</c> for the base.</param>
	/// <param name="id">The movie id, <see cref="None"/> for no movie.</param>
	public static MsnEdit Set(Es2MissionDocument document, MissionMovie movie, short condition, short id) => document.Change(() => {
		if (condition == -1 && id == None && Conditions(document, movie).Count == 0) {
			ClearRef(document, movie);
			return;
		}

		short guid = OwnGuid(document, movie);
		if (LastIndex(document, guid, condition) is { } index) {
			document.RewriteAt<MovieChoice8>(MovieRow, index, record => record.Value = id);
		} else {
			document.Insert(MovieRow, PlaceFor(document, guid, condition), Record(guid, condition, id));
		}
	});

	/// <summary>Removes the movie under a condition, which then plays what the other records choose.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="movie">The briefing's or the debrief's.</param>
	/// <param name="condition">The condition's GUID, not <c>-1</c>.</param>
	public static MsnEdit Remove(Es2MissionDocument document, MissionMovie movie, short condition) {
		if (condition == -1 || Under(document, movie, condition) == null) {
			throw new InvalidOperationException("There is no movie of its own under that condition.");
		}

		return document.Change(() => {
			short guid = OwnGuid(document, movie);
			while (LastIndex(document, guid, condition) is { } index) {
				document.RemoveAt(MovieRow, index);
			}
		});
	}

	// Points the briefing or the debrief at no movie, and removes the records it alone referenced.
	private static void ClearRef(Es2MissionDocument document, MissionMovie movie) {
		short guid = RefOf(document, movie);
		if (guid == -1) {
			return;
		}

		SetRef(document, movie, -1);
		if (References(document, guid) == 0 && Records(document).Any(record => record.GUID == guid)) {
			document.Remove(MovieRow, guid);
		}
	}

	// The GUID the briefing or the debrief alone references, with a base record: its own, a copy of the one it shares, or a new one.
	private static short OwnGuid(Es2MissionDocument document, MissionMovie movie) {
		short guid = RefOf(document, movie);
		if (guid == -1 || Records(document).All(record => record.GUID != guid)) {
			document.Append(MovieRow, Record(-1, -1, None), out guid);
			SetRef(document, movie, guid);
			return guid;
		}

		if (References(document, guid) > 1) {
			document.AppendCopy(MovieRow, guid, out guid);
			SetRef(document, movie, guid);
		}

		if (LastIndex(document, guid, -1) == null) {
			document.Insert(MovieRow, Array.FindIndex(Records(document), record => record.GUID == guid), Record(guid, -1, None));
		}

		return guid;
	}

	private static void SetRef(Es2MissionDocument document, MissionMovie movie, short guid) {
		if (movie == MissionMovie.Debrief) {
			if (DebriefText.Record(document) == null) {
				document.AppendDebrief();
			}

			document.SetDebriefMovie(DebriefText.Record(document)!.Value, guid);
		} else {
			document.Rewrite<MissionText144>(4, Es2TextEditing.EnsurePackage(document), package => package.MovieRef = guid);
		}
	}

	// Where a debrief movie under a new condition goes: after the base, and before the first movie of a later outcome.
	private static int PlaceFor(Es2MissionDocument document, short guid, short condition) {
		var outcomes = DebriefText.Outcomes(document).ToList();
		int outcome = outcomes.IndexOf(condition);
		var records = Records(document);
		int later = Array.FindIndex(records, LastIndex(document, guid, -1)!.Value + 1,
			record => record.GUID == guid && outcomes.IndexOf(record.ConditionRef) > outcome);
		return later >= 0 ? later : Array.FindLastIndex(records, record => record.GUID == guid) + 1;
	}

	/// <summary>The row-3 GUID each record of rows 4 and 5 references, <c>-1</c> for none.</summary>
	/// <param name="document">The mission document.</param>
	internal static IEnumerable<short> References(Es2MissionDocument document) {
		var debrief = document.Mission.DebriefBytes ?? [];
		return (document.Mission.Texts ?? []).Select(package => package.MovieRef)
			.Concat(Enumerable.Range(0, debrief.Length / DebriefText.RecordLength)
				.Select(record => BitConverter.ToInt16(debrief, DebriefText.MovieOffset(record))));
	}

	// How many records of rows 4 and 5 reference a row-3 GUID.
	private static int References(Es2MissionDocument document, short guid) => References(document).Count(movie => movie == guid);

	private static int? LastIndex(Es2MissionDocument document, short guid, short condition) =>
		Array.FindLastIndex(Records(document), record => record.GUID == guid && record.ConditionRef == condition) is var index and >= 0
			? index : null;

	private static MovieChoice8[] Records(Es2MissionDocument document) => document.Mission.MovieChoices ?? [];

	private static MovieChoice8 Record(short guid, short condition, short id) => new() {
		GUID = guid, ConditionRef = condition, CompoundConditionPartner = (short)(condition == -1 ? -1 : -99), Value = id,
	};
}
