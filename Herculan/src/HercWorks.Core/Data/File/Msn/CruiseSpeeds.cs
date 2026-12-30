namespace HercWorks.Core.Data.File.Msn;

/// <summary>
/// The AI cruise speed of a HERC (<see cref="MechRosterEntry144.AiCruiseSpeed"/>) as its GUID's base states it, the values
/// records under other conditions set over it, and the edit of the base's value, by <see cref="BaseFieldValues"/>' rules: 0,
/// the AI's own default, is the field's unset value. What the speed does is
/// docs/retail/simulation/ai-navigation.md#drive-to-a-point--ai_drivetopoint-0041fac4.
/// </summary>
public static class CruiseSpeeds {
	private const int HercRow = MissionSchema.MechRow;

	private const string TemplateRefusal =
		"The random table it picks from gives it a cruise speed of its own, so it can't be set back to the default here.";

	/// <summary>A HERC's cruise speed in its base, 0 for the default; throws for a GUID no record carries.</summary>
	/// <param name="document">The mission document.</param>
	/// <param name="guid">The HERC's GUID.</param>
	public static short Current(MissionDocument document, short guid) => BaseFieldValues.Current(document, document.Schema.HercCruiseSpeed, guid);

	/// <inheritdoc cref="BaseFieldValues.Overrides"/>
	public static IReadOnlyList<FieldOverride> Overrides(MissionDocument document, short guid) =>
		BaseFieldValues.Overrides(document, document.Schema.HercCruiseSpeed, guid);

	/// <summary>
	/// Why a HERC's cruise speed cannot be set, or null when it can: as for its radar setting
	/// (<see cref="RadarSettings.WhyFixed"/>), a machine of the player's squad is built from <c>player.mec</c>, not its record.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="guid">The HERC's GUID.</param>
	public static string? WhyFixed(MissionDocument document, short guid) => ActionWiring.WhyNoObjectAction(document, HercRow, guid);

	/// <summary>
	/// Sets a HERC's cruise speed in its base (<see cref="BaseFieldValues.Set"/>). Throws
	/// <see cref="InvalidOperationException"/> where <see cref="WhyFixed"/> answers, and for 0 where a template the base picks
	/// supplies another speed.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="guid">The HERC's GUID.</param>
	/// <param name="speed">The cruise speed, 0 for the default.</param>
	public static MsnEdit Set(MissionDocument document, short guid, short speed) => SetEach(document, [guid], speed);

	/// <summary>
	/// Sets several HERCs' cruise speeds in their bases to one speed, as one edit (<see cref="BaseFieldValues.SetEach"/>); none
	/// is set when one is refused, as <see cref="Set"/> refuses it.
	/// </summary>
	/// <param name="document">The mission document.</param>
	/// <param name="guids">The HERCs' GUIDs.</param>
	/// <param name="speed">The cruise speed, 0 for the default.</param>
	public static MsnEdit SetEach(MissionDocument document, IReadOnlyList<short> guids, short speed) {
		foreach (short guid in guids) {
			if (WhyFixed(document, guid) is { } reason) {
				throw new InvalidOperationException(reason);
			}
		}

		return BaseFieldValues.SetEach(document, document.Schema.HercCruiseSpeed, guids, speed, TemplateRefusal);
	}
}
