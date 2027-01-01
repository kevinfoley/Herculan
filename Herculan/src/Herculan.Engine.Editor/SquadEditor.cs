using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// The player's squad as the layout holds it, by GUID (<see cref="SquadRoster"/>), and its squadmates added and removed, as
/// one step of the <see cref="EditHistory">undo history</see> each, through <see cref="SquadRoster"/>'s record edits; the editor's
/// state is then built again (<see cref="SceneSync"/>).
///
/// <para>A new squadmate is the player's HERC's chassis as the mission holds it now (<see cref="NewSquadmate"/>). An add is
/// refused past <see cref="SquadRoster.MaxSquadmates"/> and past the simulator's HERC slots (<see cref="WhyNoRoom"/>).</para>
///
/// <para>The edits run when <see cref="RecordEditTool.RunRequest"/> is called, once the frame's ImGui is rendered, since the rebuild
/// changes what the panels list.</para>
/// </summary>
/// <param name="source">The mission.</param>
/// <param name="history">The undo history.</param>
/// <param name="sync">What syncs the scene with the document.</param>
/// <param name="fitter">Reads the player's HERC's chassis.</param>
/// <param name="referrers">Names what references a squadmate.</param>
public abstract class SquadEditor(MissionDocument source, EditHistory history, SceneSync sync, MachineFitter fitter, ReferrerReader referrers)
		: RecordEditTool(history, sync) {
	/// <summary>The roster GUID of the player's HERC, group 0's first member, or null when it names none.</summary>
	public short? Player => SquadRoster.Member(source.Layout, 0) is var guid and not -1 ? guid : null;

	/// <summary>
	/// The squadmates' roster GUIDs, in squad order: group 0's member slots from 1 up to the first unset one. Squadmate
	/// <c>k</c>, from 1, is the <c>k</c>th.
	/// </summary>
	public IReadOnlyList<short> Squadmates {
		get {
			var layout = source.Layout;
			return Enumerable.Range(1, SquadRoster.Positions(layout) - 1).Select(slot => SquadRoster.Member(layout, slot)).ToList();
		}
	}

	/// <summary>Why a squadmate cannot be added, or null when one can.</summary>
	public string? WhyNoAdd => SquadRoster.WhyNoAdd(source) ?? WhyNoRoom
		?? (PlayerChassis is { } chassis && NewSquadmate(chassis) == null ? NoSquadmate(chassis) : null);

	/// <summary>Why the simulator has no HERC slot for another squadmate, or null when it has.</summary>
	protected abstract string? WhyNoRoom { get; }

	/// <summary>A new squadmate's record with no GUID, or null for a chassis none can be made of.</summary>
	/// <param name="chassis">The chassis.</param>
	protected abstract MapObject? NewSquadmate(short chassis);

	/// <summary>Why no squadmate can be made of a chassis.</summary>
	/// <param name="chassis">The chassis.</param>
	protected abstract string NoSquadmate(short chassis);

	private short? PlayerChassis => Player is { } player && fitter.Fit(player, null) is { } fit ? (short)fit.Type : null;

	/// <summary>
	/// Why a squadmate cannot be removed, or null when it can, with what references or
	/// needs it.
	/// </summary>
	/// <param name="number">The squadmate's number, from 1.</param>
	public (string? Fixed, Referrers Names, bool OwnActions) WhyNoRemove(int number) {
		if (SquadRoster.Check(source, number) is not var (_, check)) {
			return ("Its record is also another squad member's, or it is the only HERC the squad has.", Referrers.None, false);
		}

		var names = referrers.Of(check.Namers);
		return (null, names, check.FiredActions.Count > 0);
	}

	/// <summary>Asks for a squadmate to be added after the last.</summary>
	public void RequestAdd() => Ask(Add);

	/// <summary>Asks for a squadmate to be removed.</summary>
	/// <param name="number">The squadmate's number, from 1.</param>
	public void RequestRemove(int number) => Ask(() => Remove(number));

	private string? Add() {
		if (WhyNoAdd is { } reason) {
			return reason;
		}

		if (PlayerChassis is not { } chassis || NewSquadmate(chassis) is not { } record) {
			return "The player's squad has no HERC for the player, whose chassis a new squadmate takes.";
		}

		return Commit(() => SquadRoster.Add(source, record, out _));
	}

	private string? Remove(int number) {
		var (reason, names, ownActions) = WhyNoRemove(number);
		if (reason != null) {
			return reason;
		}

		if (names.Any || ownActions) {
			return "The mission references or needs it; its view says what.";
		}

		return Commit(() => SquadRoster.Remove(source, number));
	}
}
