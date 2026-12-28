using System.Reflection;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// One edit of a <see cref="MissionDocument"/>'s <see cref="MissionFile"/> and <c>.ENG</c>: each row it changed, as the
/// row stood before and after, every record copied, and the <c>.ENG</c>'s records and HERCULAN's settings
/// (<see cref="MissionFile.Extensions"/>) the same way when it changed them.
/// <see cref="MissionDocument.Undo"/> and <see cref="MissionDocument.Redo"/> put a row back as one side left it. A history
/// of these is undone last first, so the rows an undo restores are the ones its edit left.
/// </summary>
public sealed class MsnEdit {
	private readonly SortedDictionary<int, (Array Before, Array After)> _rows;

	/// <summary>The <c>.ENG</c>'s records before and after, null on a side where the mission had no <c>.ENG</c>; null when the edit left the text alone.</summary>
	private readonly TextSides? _text;

	/// <summary><see cref="MissionFile.Extensions"/> before and after; null when the edit left it alone.</summary>
	private readonly ExtensionSides? _extensions;

	internal MsnEdit(SortedDictionary<int, (Array Before, Array After)> rows, TextSides? text = null, ExtensionSides? extensions = null) {
		_rows = rows;
		_text = text;
		_extensions = extensions;
	}

	/// <summary>The rows the edit changed.</summary>
	public IEnumerable<int> Rows => _rows.Keys;

	/// <summary>Whether the edit changed the mission's <c>.ENG</c>.</summary>
	public bool ChangesText => _text != null;

	/// <summary>
	/// Edits made one after another, as one: each row, and the text, as the first edit to
	/// change it found it, and as the last left it.
	/// </summary>
	/// <param name="edits">The edits, in the order they were made.</param>
	public static MsnEdit Combine(IEnumerable<MsnEdit> edits) {
		var rows = new SortedDictionary<int, (Array Before, Array After)>();
		TextSides? text = null;
		ExtensionSides? extensions = null;
		foreach (var edit in edits) {
			foreach (var (row, sides) in edit._rows) {
				rows[row] = rows.TryGetValue(row, out var first) ? (first.Before, sides.After) : sides;
			}

			if (edit._text is { } changed) {
				text = text == null ? changed : new TextSides(text.Before, changed.After);
			}

			if (edit._extensions is { } set) {
				extensions = extensions == null ? set : new ExtensionSides(extensions.Before, set.After);
			}
		}

		return new MsnEdit(rows, text, extensions);
	}

	/// <summary>
	/// Writes each changed row of a file, and its <see cref="MissionFile.Extensions"/> when the edit changed
	/// them, as the edit found them, or as it left them.
	/// </summary>
	/// <param name="file">The file to write to.</param>
	/// <param name="after">True for the rows as the edit left them, false for as it found them.</param>
	internal void WriteTo(MissionFile file, bool after) {
		foreach (var (row, sides) in _rows) {
			MsnRows.Set(file, row, MsnRows.Copy(after ? sides.After : sides.Before));
		}

		if (_extensions != null) {
			file.Extensions = after ? _extensions.After : _extensions.Before;
		}
	}

	/// <summary>
	/// The <c>.ENG</c>'s records as the edit found them, or as it left it, copied;
	/// null for a side where the mission had no <c>.ENG</c>. False when the edit left the text alone.
	/// </summary>
	/// <param name="after">True for the records as the edit left them, false for as it found them.</param>
	/// <param name="text">The copied records.</param>
	internal bool TextSide(bool after, out MissionStringFile.StringEntry[]? text) {
		text = _text == null ? null : MsnRows.CopyText(after ? _text.After : _text.Before);
		return _text != null;
	}
}

/// <summary>A <c>.ENG</c>'s records before and after an edit.</summary>
/// <param name="Before">The records before the edit, null where the mission had no <c>.ENG</c>.</param>
/// <param name="After">The records after the edit, null where the mission had no <c>.ENG</c>.</param>
internal sealed record TextSides(MissionStringFile.StringEntry[]? Before, MissionStringFile.StringEntry[]? After);

/// <summary>
/// A mission's <see cref="MissionFile.Extensions"/> before and after an edit; neither side is ever changed in place.
/// </summary>
/// <param name="Before">The extensions before the edit.</param>
/// <param name="After">The extensions after the edit.</param>
internal sealed record ExtensionSides(MissionExtensions? Before, MissionExtensions? After);

/// <summary>
/// A field of a GUID-keyed <c>.MSN</c> record that an edit writes through <see cref="MissionDocument.SetField"/>: its
/// row, its word (the model classes' <c>…Word</c> constants), and its unset value.
/// </summary>
public sealed class MsnField {
	private readonly Func<MapObject, short> _get;
	private readonly Action<MapObject, short> _set;

	private MsnField(int row, int word, Func<MapObject, short> get, Action<MapObject, short> set) {
		Row = row;
		Word = word;
		Unset = MergeRules.Unset(row, word);
		_get = get;
		_set = set;
	}

	public int Row { get; }

	public int Word { get; }

	/// <summary>The value the generator's overlay of a repeated GUID skips for this word (<see cref="MergeRules.Unset"/>).</summary>
	public short Unset { get; }

	/// <summary>A mech's own point, row 12's <see cref="MechRosterEntry144.PositionRef"/>.</summary>
	public static MsnField MechPosition { get; } = new(12, MechRosterEntry144.PositionRefWord,
		record => ((MechRosterEntry144)record).PositionRef, (record, value) => ((MechRosterEntry144)record).PositionRef = value);

	/// <summary>A flyer's own point, row 13's <see cref="FlyerRosterEntry102.PositionRef"/>.</summary>
	public static MsnField FlyerPosition { get; } = new(13, FlyerRosterEntry102.PositionRefWord,
		record => ((FlyerRosterEntry102)record).PositionRef, (record, value) => ((FlyerRosterEntry102)record).PositionRef = value);

	/// <summary>A structure's own point, row 14's <see cref="BaseRosterEntry62.PositionRef"/>.</summary>
	public static MsnField BasePosition { get; } = new(14, BaseRosterEntry62.PositionRefWord,
		record => ((BaseRosterEntry62)record).PositionRef, (record, value) => ((BaseRosterEntry62)record).PositionRef = value);

	/// <summary>A mech's chassis, row 12's <see cref="MechRosterEntry144.TypeIndex"/>.</summary>
	public static MsnField MechType { get; } = new(12, MechRosterEntry144.TypeIndexWord,
		record => ((MechRosterEntry144)record).TypeIndex, (record, value) => ((MechRosterEntry144)record).TypeIndex = value);

	/// <summary>A flyer's type, row 13's <see cref="FlyerRosterEntry102.TypeIndex"/>.</summary>
	public static MsnField FlyerType { get; } = new(13, FlyerRosterEntry102.TypeIndexWord,
		record => ((FlyerRosterEntry102)record).TypeIndex, (record, value) => ((FlyerRosterEntry102)record).TypeIndex = value);

	/// <summary>A structure's or ground vehicle's type, row 14's <see cref="BaseRosterEntry62.TypeIndex"/>.</summary>
	public static MsnField BaseType { get; } = new(14, BaseRosterEntry62.TypeIndexWord,
		record => ((BaseRosterEntry62)record).TypeIndex, (record, value) => ((BaseRosterEntry62)record).TypeIndex = value);

	/// <summary>A mech's standing radar setting, row 12's <see cref="MechRosterEntry144.AiRadarActive"/>.</summary>
	public static MsnField MechRadar { get; } = new(12, MechRosterEntry144.AiRadarActiveWord,
		record => ((MechRosterEntry144)record).AiRadarActive, (record, value) => ((MechRosterEntry144)record).AiRadarActive = value);

	/// <summary>A mech's AI cruise speed, row 12's <see cref="MechRosterEntry144.AiCruiseSpeed"/>.</summary>
	public static MsnField MechCruiseSpeed { get; } = new(12, MechRosterEntry144.AiCruiseSpeedWord,
		record => ((MechRosterEntry144)record).AiCruiseSpeed, (record, value) => ((MechRosterEntry144)record).AiCruiseSpeed = value);

	/// <summary>A weapon slot of a mech's fit, row 12's <see cref="MechRosterEntry144.WeaponRefs"/>.</summary>
	/// <param name="slot">The weapon slot.</param>
	public static MsnField MechWeapon(int slot) => new(12, MechRosterEntry144.WeaponRefsWord + slot,
		record => ((MechRosterEntry144)record).WeaponRefs[slot], (record, value) => ((MechRosterEntry144)record).WeaponRefs[slot] = value);

	/// <summary>
	/// The ammunition type of a weapon slot, row 12's <see cref="MechRosterEntry144.WeaponSecondary"/>.
	/// </summary>
	/// <param name="slot">The weapon slot.</param>
	public static MsnField MechAmmo(int slot) => new(12, MechRosterEntry144.WeaponSecondaryWord + slot,
		record => ((MechRosterEntry144)record).WeaponSecondary[slot],
		(record, value) => ((MechRosterEntry144)record).WeaponSecondary[slot] = value);

	/// <summary>A group's point, row 16's <see cref="MissionGroup164.PositionRef"/>.</summary>
	public static MsnField GroupPosition { get; } = new(16, MissionGroup164.PositionRefWord,
		record => ((MissionGroup164)record).PositionRef, (record, value) => ((MissionGroup164)record).PositionRef = value);

	/// <summary>A group's own route, row 16's <see cref="MissionGroup164.RouteRef"/>.</summary>
	public static MsnField GroupRoute { get; } = new(16, MissionGroup164.RouteRefWord,
		record => ((MissionGroup164)record).RouteRef, (record, value) => ((MissionGroup164)record).RouteRef = value);

	/// <summary>A group's own heading, row 16's <see cref="MissionGroup164.HeadingRef"/>.</summary>
	public static MsnField GroupHeading { get; } = new(16, MissionGroup164.HeadingRefWord,
		record => ((MissionGroup164)record).HeadingRef, (record, value) => ((MissionGroup164)record).HeadingRef = value);

	/// <summary>A group's side, row 16's <see cref="MissionGroup164.Side"/>.</summary>
	public static MsnField GroupSide { get; } = new(16, MissionGroup164.SideWord,
		record => ((MissionGroup164)record).Side, (record, value) => ((MissionGroup164)record).Side = value);

	/// <summary>Whether a structure group lays its base pad, row 16's <see cref="MissionGroup164.PaintsGround"/>.</summary>
	public static MsnField GroupPaintsGround { get; } = new(16, MissionGroup164.PaintsGroundWord,
		record => ((MissionGroup164)record).PaintsGround, (record, value) => ((MissionGroup164)record).PaintsGround = value);

	/// <summary>A group's formation, row 16's <see cref="MissionGroup164.FormationId"/>.</summary>
	public static MsnField GroupFormation { get; } = new(16, MissionGroup164.FormationIdWord,
		record => ((MissionGroup164)record).FormationId, (record, value) => ((MissionGroup164)record).FormationId = value);

	/// <summary>A member slot of a group, row 16's <see cref="MissionGroup164.MemberRefs"/>.</summary>
	/// <param name="slot">The member slot.</param>
	public static MsnField GroupMember(int slot) => new(16, MissionGroup164.MemberRefsWord + slot,
		record => ((MissionGroup164)record).MemberRefs[slot], (record, value) => ((MissionGroup164)record).MemberRefs[slot] = value);

	/// <summary>An order slot of a group, row 16's <see cref="MissionGroup164.OrderRefs"/>.</summary>
	/// <param name="slot">The order slot.</param>
	public static MsnField GroupOrder(int slot) => new(16, MissionGroup164.OrderRefsWord + slot,
		record => ((MissionGroup164)record).OrderRefs[slot], (record, value) => ((MissionGroup164)record).OrderRefs[slot] = value);

	/// <summary>An order's verb, row 15's <see cref="MissionOrder22.Verb"/>.</summary>
	public static MsnField OrderVerb { get; } = new(15, MissionOrder22.VerbWord,
		record => ((MissionOrder22)record).Verb, (record, value) => ((MissionOrder22)record).Verb = value);

	/// <summary>An order's route, row 15's <see cref="MissionOrder22.RouteRef"/>.</summary>
	public static MsnField OrderRoute { get; } = new(15, MissionOrder22.RouteRefWord,
		record => ((MissionOrder22)record).RouteRef, (record, value) => ((MissionOrder22)record).RouteRef = value);

	/// <summary>What an order's subject is, row 15's <see cref="MissionOrder22.SubjectKind"/>.</summary>
	public static MsnField OrderSubjectKind { get; } = new(15, MissionOrder22.SubjectKindWord,
		record => ((MissionOrder22)record).SubjectKind, (record, value) => ((MissionOrder22)record).SubjectKind = value);

	/// <summary>An order's subject, row 15's <see cref="MissionOrder22.SubjectRef"/>.</summary>
	public static MsnField OrderSubject { get; } = new(15, MissionOrder22.SubjectRefWord,
		record => ((MissionOrder22)record).SubjectRef, (record, value) => ((MissionOrder22)record).SubjectRef = value);

	/// <summary>An order's ending action, row 15's <see cref="MissionOrder22.ActionRef"/>.</summary>
	public static MsnField OrderAction { get; } = new(15, MissionOrder22.ActionRefWord,
		record => ((MissionOrder22)record).ActionRef, (record, value) => ((MissionOrder22)record).ActionRef = value);

	/// <summary>A group's deployment action, row 16's <see cref="MissionGroup164.DeploymentActionRef"/>.</summary>
	public static MsnField GroupDeployment { get; } = new(16, MissionGroup164.DeploymentActionRefWord,
		record => ((MissionGroup164)record).DeploymentActionRef,
		(record, value) => ((MissionGroup164)record).DeploymentActionRef = value);

	/// <summary>An action's type, row 10's <see cref="MissionAction82.Type"/>.</summary>
	public static MsnField ActionType { get; } = new(10, MissionAction82.TypeWord,
		record => ((MissionAction82)record).Type, (record, value) => ((MissionAction82)record).Type = value);

	/// <summary>An action's verb, row 10's <see cref="MissionAction82.Verb"/>.</summary>
	public static MsnField ActionVerb { get; } = new(10, MissionAction82.VerbWord,
		record => ((MissionAction82)record).Verb, (record, value) => ((MissionAction82)record).Verb = value);

	/// <summary>An area slot of an action, row 10's <see cref="MissionAction82.AreaRefs"/>.</summary>
	/// <param name="slot">The area slot.</param>
	public static MsnField ActionArea(int slot) => new(10, MissionAction82.AreaRefsWord + slot,
		record => ((MissionAction82)record).AreaRefs[slot], (record, value) => ((MissionAction82)record).AreaRefs[slot] = value);

	/// <summary>The counter of a pair of an action, in row 10's <see cref="MissionAction82.CounterPairs"/>.</summary>
	/// <param name="slot">The pair's slot.</param>
	public static MsnField ActionCounter(int slot) => new(10, MissionAction82.CounterPairsWord + slot * 2,
		record => ((MissionAction82)record).CounterPairs[slot * 2],
		(record, value) => ((MissionAction82)record).CounterPairs[slot * 2] = value);

	/// <summary>The operation of a pair of an action, in row 10's <see cref="MissionAction82.CounterPairs"/>.</summary>
	/// <param name="slot">The pair's slot.</param>
	public static MsnField ActionCounterOp(int slot) => new(10, MissionAction82.CounterPairsWord + slot * 2 + 1,
		record => ((MissionAction82)record).CounterPairs[slot * 2 + 1],
		(record, value) => ((MissionAction82)record).CounterPairs[slot * 2 + 1] = value);

	/// <summary>An action's message, plus one, row 10's <see cref="MissionAction82.MessageId"/>.</summary>
	public static MsnField ActionMessage { get; } = new(10, MissionAction82.MessageIdWord,
		record => ((MissionAction82)record).MessageId, (record, value) => ((MissionAction82)record).MessageId = value);

	/// <summary>An action's target, row 10's <see cref="MissionAction82.TargetRef"/>.</summary>
	public static MsnField ActionTarget { get; } = new(10, MissionAction82.TargetRefWord,
		record => ((MissionAction82)record).TargetRef, (record, value) => ((MissionAction82)record).TargetRef = value);

	/// <summary>The action that starts a timer, row 11's <see cref="ActionTimer30.PrimaryActionRef"/>.</summary>
	public static MsnField TimerStart { get; } = new(11, ActionTimer30.PrimaryActionRefWord,
		record => ((ActionTimer30)record).PrimaryActionRef, (record, value) => ((ActionTimer30)record).PrimaryActionRef = value);

	/// <summary>A timer's delay, row 11's <see cref="ActionTimer30.Delay"/>.</summary>
	public static MsnField TimerDelay { get; } = new(11, ActionTimer30.DelayWord,
		record => ((ActionTimer30)record).Delay, (record, value) => ((ActionTimer30)record).Delay = value);

	/// <summary>A fired slot of a timer, row 11's <see cref="ActionTimer30.SequenceRefs"/>.</summary>
	/// <param name="slot">The fired slot.</param>
	public static MsnField TimerFired(int slot) => new(11, ActionTimer30.SequenceRefsWord + slot,
		record => ((ActionTimer30)record).SequenceRefs[slot], (record, value) => ((ActionTimer30)record).SequenceRefs[slot] = value);

	/// <summary>
	/// The action a roster object (rows 12 to 14) fires when engaged, or when defeated: the records' <c>EngagementActionRef</c>
	/// and <c>DefeatActionRef</c>.
	/// </summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	/// <param name="defeated">True for the action fired when defeated, false for when engaged.</param>
	public static MsnField RosterAction(int row, bool defeated) => (row, defeated) switch {
		(12, false) => new(12, MechRosterEntry144.EngagementActionRefWord,
			record => ((MechRosterEntry144)record).EngagementActionRef,
			(record, value) => ((MechRosterEntry144)record).EngagementActionRef = value),
		(12, true) => new(12, MechRosterEntry144.DefeatActionRefWord,
			record => ((MechRosterEntry144)record).DefeatActionRef, (record, value) => ((MechRosterEntry144)record).DefeatActionRef = value),
		(13, false) => new(13, FlyerRosterEntry102.EngagementActionRefWord,
			record => ((FlyerRosterEntry102)record).EngagementActionRef,
			(record, value) => ((FlyerRosterEntry102)record).EngagementActionRef = value),
		(13, true) => new(13, FlyerRosterEntry102.DefeatActionRefWord,
			record => ((FlyerRosterEntry102)record).DefeatActionRef, (record, value) => ((FlyerRosterEntry102)record).DefeatActionRef = value),
		(14, false) => new(14, BaseRosterEntry62.EngagementActionRefWord,
			record => ((BaseRosterEntry62)record).EngagementActionRef,
			(record, value) => ((BaseRosterEntry62)record).EngagementActionRef = value),
		(14, true) => new(14, BaseRosterEntry62.DefeatActionRefWord,
			record => ((BaseRosterEntry62)record).DefeatActionRef, (record, value) => ((BaseRosterEntry62)record).DefeatActionRef = value),
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 are the rosters."),
	};

	/// <summary>The roster row's type field: <see cref="MechType"/>, <see cref="FlyerType"/> or <see cref="BaseType"/>.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public static MsnField RosterType(int row) => row switch {
		12 => MechType,
		13 => FlyerType,
		14 => BaseType,
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 are the rosters."),
	};

	/// <summary>The roster row's own-point field: <see cref="MechPosition"/>, <see cref="FlyerPosition"/> or <see
	/// cref="BasePosition"/>.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public static MsnField RosterPosition(int row) => row switch {
		12 => MechPosition,
		13 => FlyerPosition,
		14 => BasePosition,
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 are the rosters."),
	};

	/// <summary>The row-7 heading a roster object (rows 12 to 14) names: the records' <c>HeadingRef</c>.</summary>
	/// <param name="row">The roster row, 12 to 14.</param>
	public static MsnField RosterHeading(int row) => row switch {
		12 => new(12, MechRosterEntry144.HeadingRefWord,
			record => ((MechRosterEntry144)record).HeadingRef, (record, value) => ((MechRosterEntry144)record).HeadingRef = value),
		13 => new(13, FlyerRosterEntry102.HeadingRefWord,
			record => ((FlyerRosterEntry102)record).HeadingRef, (record, value) => ((FlyerRosterEntry102)record).HeadingRef = value),
		14 => new(14, BaseRosterEntry62.HeadingRefWord,
			record => ((BaseRosterEntry62)record).HeadingRef, (record, value) => ((BaseRosterEntry62)record).HeadingRef = value),
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 to 14 are the rosters."),
	};

	/// <summary>
	/// The starting condition of a HERC, row 12's <see cref="MechRosterEntry144.StartingCondition"/>, or of a structure or
	/// ground vehicle, row 14's <see cref="BaseRosterEntry62.StartingCondition"/>. A flyer's record has none.
	/// </summary>
	/// <param name="row">The roster row, 12 or 14.</param>
	public static MsnField StartingCondition(int row) => row switch {
		12 => new(12, MechRosterEntry144.StartingConditionWord,
			record => ((MechRosterEntry144)record).StartingCondition,
			(record, value) => ((MechRosterEntry144)record).StartingCondition = value),
		14 => new(14, BaseRosterEntry62.StartingConditionWord,
			record => ((BaseRosterEntry62)record).StartingCondition,
			(record, value) => ((BaseRosterEntry62)record).StartingCondition = value),
		_ => throw new ArgumentOutOfRangeException(nameof(row), row, "Rows 12 and 14 carry a starting condition."),
	};

	public short Get(MapObject record) => _get(record);

	public void Set(MapObject record, short value) => _set(record, value);
}

/// <summary>A <see cref="MissionFile"/>'s rows by number, and deep copies of them.</summary>
internal static class MsnRows {
	private static readonly MethodInfo ShallowCopy =
		typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;

	/// <summary>
	/// A row's records. Row 5 is kept raw (<see cref="MissionFile.DebriefBytes"/>): its array is the
	/// row's bytes, which an edit snapshots and puts back whole.
	/// </summary>
	/// <param name="file">The mission file.</param>
	/// <param name="row">The row.</param>
	public static Array Get(MissionFile file, int row) =>
		Find(file, row) ?? throw new InvalidOperationException($"The mission file has no row {row}.");

	/// <summary>A row's records, or null when the file has none (<see cref="Get"/>).</summary>
	/// <param name="file">The mission file.</param>
	/// <param name="row">The row.</param>
	public static Array? Find(MissionFile file, int row) =>
		row switch {
			1 => file.Conditions,
			2 => file.SettingsPatches,
			3 => file.MovieChoices,
			4 => file.Texts,
			5 => file.DebriefBytes,
			6 => file.Points,
			7 => file.Headings,
			8 => file.WaypointGroups,
			9 => file.TriggerAreas,
			10 => file.Actions,
			11 => file.ActionTimers,
			12 => file.Mechs,
			13 => file.Flyers,
			14 => file.Bases,
			15 => file.Orders,
			16 => file.Groups,
			17 => file.Objectives,
			_ => throw new ArgumentOutOfRangeException(nameof(row), row, "The mission file has rows 1 to 17."),
		};

	public static void Set(MissionFile file, int row, Array records) {
		switch (row) {
			case 1: file.Conditions = (MissionCondition14[])records; break;
			case 2: file.SettingsPatches = (MissionSettingsPatch[])records; break;
			case 3: file.MovieChoices = (MovieChoice8[])records; break;
			case 4: file.Texts = (MissionText144[])records; break;
			case 5: file.DebriefBytes = (byte[])records; break;
			case 6: file.Points = (MapPoint22[])records; break;
			case 7: file.Headings = (Heading10[])records; break;
			case 8: file.WaypointGroups = (WaypointGroup[])records; break;
			case 9: file.TriggerAreas = (TriggerArea12[])records; break;
			case 10: file.Actions = (MissionAction82[])records; break;
			case 11: file.ActionTimers = (ActionTimer30[])records; break;
			case 12: file.Mechs = (MechRosterEntry144[])records; break;
			case 13: file.Flyers = (FlyerRosterEntry102[])records; break;
			case 14: file.Bases = (BaseRosterEntry62[])records; break;
			case 15: file.Orders = (MissionOrder22[])records; break;
			case 16: file.Groups = (MissionGroup164[])records; break;
			case 17: file.Objectives = (MissionObjective58?[])records; break;
			default: throw new ArgumentOutOfRangeException(nameof(row), row, "The mission file has rows 1 to 17.");
		}
	}

	/// <summary>A copy of a <c>.ENG</c>'s records, or null for none.</summary>
	/// <param name="entries">The <c>.ENG</c>'s records, or null.</param>
	public static MissionStringFile.StringEntry[]? CopyText(MissionStringFile.StringEntry[]? entries) =>
		entries == null ? null : Array.ConvertAll(entries, entry => new MissionStringFile.StringEntry {
			Guid = entry.Guid, ConditionRef = entry.ConditionRef, ParentRef = entry.ParentRef, Len = entry.Len, Val = entry.Val,
		});

	/// <summary>A copy of an array of records sharing nothing with it: each record and each array it holds copied.</summary>
	/// <param name="records">The records to copy.</param>
	public static Array Copy(Array records) {
		if (records is byte[] bytes) {
			return (byte[])bytes.Clone();
		}

		var copy = Array.CreateInstance(records.GetType().GetElementType()!, records.Length);
		for (int i = 0; i < records.Length; i++) {
			copy.SetValue(records.GetValue(i) is { } record ? CopyRecord(record) : null, i);
		}

		return copy;
	}

	/// <summary>
	/// A record's copy: its fields copied, then each <see cref="short"/> array and row 17's
	/// <see cref="CounterPair"/> array replaced by a copy, the only reference-typed values the record classes hold.
	/// </summary>
	/// <param name="record">The record to copy.</param>
	public static object CopyRecord(object record) {
		object copy = ShallowCopy.Invoke(record, null)!;
		foreach (var property in record.GetType().GetProperties()) {
			if (!property.CanWrite) {
				continue;
			}

			if (property.PropertyType == typeof(short[]) && property.GetValue(record) is short[] words) {
				property.SetValue(copy, words.Clone());
			} else if (property.PropertyType == typeof(CounterPair[]) && property.GetValue(record) is CounterPair[] pairs) {
				property.SetValue(copy, Array.ConvertAll(pairs, pair => new CounterPair { CounterRef = pair.CounterRef, Op = pair.Op }));
			}
		}

		return copy;
	}

	/// <summary>
	/// Whether two records of one type hold the same values, each <see cref="short"/> array and row 17's
	/// <see cref="CounterPair"/> array compared element by element, as <see cref="CopyRecord"/> copies them.
	/// </summary>
	/// <param name="a">The first record.</param>
	/// <param name="b">The second record.</param>
	public static bool SameRecord(object a, object b) =>
		a.GetType() == b.GetType() && a.GetType().GetProperties().Where(property => property.CanWrite).All(property =>
			(property.GetValue(a), property.GetValue(b)) switch {
				(short[] x, short[] y) => x.AsSpan().SequenceEqual(y),
				(CounterPair[] x, CounterPair[] y) => x.Length == y.Length
					&& x.Zip(y).All(pair => pair.First.CounterRef == pair.Second.CounterRef && pair.First.Op == pair.Second.Op),
				var (x, y) => Equals(x, y),
			});
}
