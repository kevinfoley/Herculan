using HercWorks.Core.Data.File.Msn;

namespace Herculan.Engine.Editor;

/// <summary>
/// What the editor has selected. Most of a mission is not an object in the world — a trigger area,
/// an action, a route — so the selection is one of several kinds, each addressed the way the
/// mission file addresses it: a GUID of its row, by ES2's row numbers, which ES1's rows keep; an object by the roster record it
/// stands for. A selection so names a <c>.MSN</c> record, and survives every edit that keeps that record;
/// every view reads that record from the layout. A game's editor adds the kinds only its missions have.
/// </summary>
public abstract record EditorSelection;

/// <summary>
/// One placed object, by the roster record it stands for: its row (12 a herc, the squad's included, 13 a flyer, 14 a
/// structure or ground vehicle) and GUID.
/// </summary>
public sealed record ObjectSelection(int Row, short Guid) : EditorSelection;

/// <summary>One mission group, by its row-16 GUID.</summary>
public sealed record GroupSelection(short Guid) : EditorSelection;

/// <summary>One trigger area, by its row-9 GUID.</summary>
public sealed record AreaSelection(short Guid) : EditorSelection;

/// <summary>One mission action, by its row-10 GUID.</summary>
public sealed record ActionSelection(short Guid) : EditorSelection;

/// <summary>
/// One route, by its row-8 GUID, and optionally one of its waypoints, by its index in the route
/// (-1 for the route as a whole).
/// </summary>
public sealed record RouteSelection(short Guid, int Waypoint = -1) : EditorSelection;

/// <summary>One condition, by its row-1 GUID.</summary>
public sealed record ConditionSelection(short Guid) : EditorSelection;

/// <summary>Finds what a selection of a kind both games have names in a mission file.</summary>
public static class SelectedRecord {
	/// <summary>
	/// Whether a mission still has the record a selection names, by a record of its row carrying its GUID, since GUIDs are per
	/// row. Any kind only one game has answers false.
	/// </summary>
	/// <param name="schema">The game's schema.</param>
	/// <param name="mission">The mission.</param>
	/// <param name="selection">The selection.</param>
	public static bool InFile(MissionSchema schema, MissionRecords mission, EditorSelection selection) {
		var (row, guid) = selection switch {
			GroupSelection group => (MissionSchema.GroupRow, group.Guid),
			AreaSelection area => (MissionSchema.AreaRow, area.Guid),
			ActionSelection action => (MissionSchema.ActionRow, action.Guid),
			RouteSelection route => (MissionSchema.RouteRow, route.Guid),
			ConditionSelection condition => (MissionSchema.ConditionRow, condition.Guid),
			ObjectSelection { Row: >= MissionSchema.MechRow and <= MissionSchema.StructureRow } placed => (placed.Row, placed.Guid),
			_ => (0, (short)-1)
		};

		// GUID -1 is a template's, which no selection names.
		return guid != -1 && schema.Row(row).Find(mission) is IEnumerable<MapObject> records && records.Any(record => record.GUID == guid);
	}
}

/// <summary>
/// The editor's one current selection, shared by everything that can change it: a click in the
/// viewport, the outliner and the links in the Properties panel.
/// </summary>
public sealed class SelectionState {
	public EditorSelection? Current {
		get => _current;
		set {
			if (Equals(_current, value)) {
				return;
			}

			_current = value;
			Changed?.Invoke();
		}
	}

	private EditorSelection? _current;

	/// <summary>Raised once <see cref="Current"/> is another selection.</summary>
	public event Action? Changed;

	/// <summary>Raised by <see cref="Focus"/>, for the camera to frame the selection.</summary>
	public event Action<EditorSelection>? FocusRequested;

	/// <summary>Selects a selection and asks for the view to frame it, as a double-click does.</summary>
	/// <param name="selection">The selection.</param>
	public void Focus(EditorSelection selection) {
		Current = selection;
		FocusRequested?.Invoke(selection);
	}

	/// <summary>
	/// Whether a selection is the current selection. A route counts as selected when
	/// any of its waypoints is.
	/// </summary>
	/// <param name="selection">The selection to test.</param>
	public bool Is(EditorSelection selection) => selection switch {
		RouteSelection { Waypoint: < 0 } route => Current is RouteSelection current && current.Guid == route.Guid,
		_ => Equals(Current, selection)
	};
}
