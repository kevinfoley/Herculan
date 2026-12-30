namespace Herculan.Engine.Editor;

/// <summary>The number a mission's own zone is played under, which its header names it by.</summary>
public static class OwnZoneNumber {
	/// <summary>The highest: four digits, the most that keep a zone file's name to 8.3.</summary>
	public const short Highest = 9999;

	/// <summary>The highest number to <see cref="Highest"/> that no zone of the install has, or null when each is taken.</summary>
	/// <param name="taken">The numbers the install's zones have.</param>
	public static short? Free(IEnumerable<short> taken) {
		var numbers = taken.ToHashSet();
		for (short number = Highest; number >= 0; number--) {
			if (!numbers.Contains(number)) {
				return number;
			}
		}

		return null;
	}
}
