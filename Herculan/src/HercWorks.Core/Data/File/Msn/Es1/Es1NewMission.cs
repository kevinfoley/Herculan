namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// The least an ES1 mission needs to load, play and be won, for the mission editor's File &gt; New mission: the player's HERC
/// alone on a route of two waypoints. It follows the retail single mission <c>SM_ESC50</c>: type 1 (Scout), which needs no target
/// and is won at the route's last waypoint (docs/es1/simulation/mission-status.md), a squad on side 0 with order 8 and formation 0,
/// and no target, heading or trigger. The simulator faces the squad along the route's first leg
/// (docs/es1/formats/script-dat.md#the-second-pass).
/// </summary>
public static class Es1NewMission {
	/// <summary>From the start to the waypoint, <c>SM_ESC50</c>'s own first leg, about 560 m.</summary>
	public static readonly (int X, int Y) Leg = (79687, 49804);

	/// <summary>Chassis 0, the first the base game's player has.</summary>
	private const short PlayerChassis = 0;

	private const short HumanSide = 0, Scout = 1, ScoutBriefingLine = 1;

	// PLACEHOLDER: plain English for the author to replace, in no retail mission.
	private const string Briefing = "Go to the waypoint.";
	private const string Objective = "Reach the waypoint.";
	private const string Success = "You reached the waypoint.";
	private const string Failure = "You did not reach the waypoint.";

	/// <summary>How many of a type 1 mission's nine debriefings are of a success and of a failure, in that order (docs/es1/shell/debriefing.md#which-text).</summary>
	private const int Successes = 5, Failures = 4;

	/// <summary>A new mission.</summary>
	/// <param name="theater">The theater.</param>
	/// <param name="zone">The zone.</param>
	/// <param name="time">The time of day.</param>
	/// <param name="visibility">The visibility.</param>
	/// <param name="start">Where the player starts; the waypoint is <see cref="Leg"/> from it. Both are best clear of the zone's shapes.</param>
	public static Es1MissionDocument Build(short theater, short zone, short time, short visibility, (int X, int Y) start) {
		// 5 is every retail file's revision.
		var document = new Es1MissionDocument(new Es1MissionFile { Revision = 5 }, Text());
		document.Change(() => {
			document.SetHeaderWord(Es1HeaderWords.Zone, zone);
			document.SetHeaderWord(Es1HeaderWords.Theater, theater);
			document.SetHeaderWord(Es1HeaderWords.Type, Scout);
			document.SetHeaderWord(Es1HeaderWords.BriefingLine, ScoutBriefingLine);
			document.SetHeaderWord(Es1HeaderWords.TimeOfDay, time);
			document.SetHeaderWord(Es1HeaderWords.Visibility, visibility);
			document.Append(MissionSchema.MechRow, Es1UnitGroups.Unit(MissionSchema.MechRow, PlayerChassis), out short herc);
			short squad = Es1UnitGroups.AppendGroup(document, MissionSchema.MechRow, herc, HumanSide, (start.X, start.Y, 0), heading: -1);
			short route = document.Layout.Entry<Es1Group>(squad)!.Fields.WaypointGroupRef;
			document.Append(MissionSchema.PointRow, new MapPoint22 {
				GUID = -1, ConditionRef = -1, RandomTableKey = -1, Unk06 = -1, X = start.X + Leg.X, Y = start.Y + Leg.Y, Z = 0,
			}, out short waypoint);
			document.SetWaypoints(route, [.. document.Waypoints(route), waypoint]);
		});
		return document;
	}

	private static Es1MissionText Text() => new() {
		Blocks = [
			Block(Es1MissionText.BriefingTag, Briefing),
			Block(Es1MissionText.ObjectivesTag, Objective),
			.. Enumerable.Range(0, Successes).Select(_ => Block(Es1MissionText.DebriefingTag, Success)),
			.. Enumerable.Range(0, Failures).Select(_ => Block(Es1MissionText.DebriefingTag, Failure)),
		],
	};

	private static Es1TextBlock Block(string tag, string text) => new() { Tag = tag, Pieces = [new Es1TextLiteral { Text = text }] };
}
