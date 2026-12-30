namespace HercWorks.Core.Data.File.Msn.Es1;

/// <summary>
/// The indices of the <see cref="Es1HeaderPatch.HeaderWords"/> a patch can set
/// (docs/es1/formats/msn-mission-file.md#header-patches). The load writes over the others: word 2 with its mode, and
/// words 5 to 7 with the AMMO, DAMAGE and DIFFICULTY settings, or a career's own values.
/// </summary>
public static class Es1HeaderWords {
	/// <summary>The theater. The load takes a single mission's from a draw and a career mission's from the campaign.</summary>
	public const int Theater = 0;

	/// <summary>The zone, whose shapes stand on the ground.</summary>
	public const int Zone = 1;

	/// <summary>The mission type, 0 to 9, which decides how the mission is won (docs/es1/simulation/mission-status.md).</summary>
	public const int Type = 3;

	/// <summary>
	/// The line the talking head speaks before the war map (docs/es1/shell/message-box.md#the-kinds). The expansion's status
	/// also reads it, for the value <see cref="NotCompleteStatus"/>.
	/// </summary>
	public const int BriefingLine = 4;

	/// <summary>
	/// The <see cref="BriefingLine"/> that makes the expansion say that the mission is not complete
	/// (docs/es1/simulation/mission-status.md).
	/// </summary>
	public const short NotCompleteStatus = 8;

	/// <summary>The visibility: 0 normal, 1 low.</summary>
	public const int Visibility = 8;

	/// <summary>The time of day: 0 day, 1 dusk, 2 night.</summary>
	public const int TimeOfDay = 9;
}
