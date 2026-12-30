using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Script;

namespace Herculan.Es2.Editor;

/// <summary>
/// The player's squad as the layout holds it, by GUID (<see cref="SquadRoster"/>), and its squadmates added and removed, as
/// one step of the <see cref="EditHistory">undo history</see> each, through <see cref="SquadRoster"/>'s record edits; the editor's
/// state is then built again (<see cref="SceneSync"/>).
///
/// <para>A new squadmate is the player's HERC's chassis as the mission holds it now, with that chassis's stock fit
/// (<see cref="Es2MachineFitter.StockFit"/>), as a Herc Type choice gives it. An add is refused past
/// <see cref="SquadRoster.MaxSquadmates"/> and past DBSIM's block-7 slots (<see cref="ScriptDatLint.MechSlotCap"/>),
/// which the squad's machines share with the roster, counted over every version of the mission
/// (<see cref="RosterLimits.WhyNoRoom"/>), the add taking one more of each: a row-12 GUID and a squad position.</para>
///
/// <para>The edits run when <see cref="RecordEditTool.RunRequest"/> is called, once the frame's ImGui is rendered, since the rebuild
/// changes what the panels list.</para>
/// </summary>
internal sealed class SquadEditor : RecordEditTool {
	private readonly Es2MissionDocument _source;
	private readonly Es2MachineFitter _fitter;
	private readonly ReferrerReader _referrers;

	public SquadEditor(Es2MissionDocument source, EditHistory history, SceneSync sync, Es2MachineFitter fitter, ReferrerReader referrers)
			: base(history, sync) {
		_source = source;
		_fitter = fitter;
		_referrers = referrers;
	}

	/// <summary>The row-12 GUID of the player's HERC, group 0's first member, or null when it names none.</summary>
	public short? Player => SquadRoster.Member(_source.Layout, 0) is var guid and not -1 ? guid : null;

	/// <summary>
	/// The squadmates' row-12 GUIDs, in squad order: group 0's member slots from 1 up to the first unset one. Squadmate
	/// <c>k</c>, from 1, is the <c>k</c>th.
	/// </summary>
	public IReadOnlyList<short> Squadmates {
		get {
			var layout = _source.Layout;
			return Enumerable.Range(1, SquadRoster.Positions(layout) - 1).Select(slot => SquadRoster.Member(layout, slot)).ToList();
		}
	}

	/// <summary>Why a squadmate cannot be added, or null when one can.</summary>
	public string? WhyNoAdd {
		get {
			if (SquadRoster.WhyNoAdd(_source) is { } reason) {
				return reason;
			}

			if (RosterLimits.WhyNoRoom(_source.Layout, MissionSchema.MechRow, 2) is { } full) {
				return full;
			}

			return Player is { } player && _fitter.Record(player) is { } record && _fitter.StockFit(record.TypeIndex) == null
				? $"The install has no stock fit for chassis {record.TypeIndex}."
				: null;
		}
	}

	/// <summary>
	/// Why a squadmate cannot be removed, or null when it can, with what references or
	/// needs it.
	/// </summary>
	/// <param name="number">The squadmate's number, from 1.</param>
	public (string? Fixed, Referrers Names, bool OwnActions) WhyNoRemove(int number) {
		if (SquadRoster.Check(_source, number) is not var (_, check)) {
			return ("Its record is also another squad member's, or it is the only HERC the squad has.", Referrers.None, false);
		}

		var names = _referrers.Of(check.Namers);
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

		if (Player is not { } player || _fitter.Record(player) is not { } herc || _fitter.StockFit(herc.TypeIndex) is not var (weapons, guidance)) {
			return "The player's squad has no HERC for the player, whose chassis a new squadmate takes.";
		}

		return Commit(() => SquadRoster.Add(_source, SquadRoster.Machine(herc.TypeIndex, weapons, guidance), out _));
	}

	private string? Remove(int number) {
		var (reason, names, ownActions) = WhyNoRemove(number);
		if (reason != null) {
			return reason;
		}

		if (names.Any || ownActions) {
			return "The mission references or needs it; its view says what.";
		}

		return Commit(() => SquadRoster.Remove(_source, number));
	}
}
