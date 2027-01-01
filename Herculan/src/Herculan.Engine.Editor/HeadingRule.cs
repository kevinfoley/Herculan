namespace Herculan.Engine.Editor;

/// <summary>How a game's simulator reads the value a heading record holds, and so which values the editor writes.</summary>
public abstract class HeadingRule {
	/// <summary>The values to choose among, one for each way the game can face a thing, or empty when any whole degree can be typed.</summary>
	public virtual IReadOnlyList<short> Choices => [];

	/// <summary>Why only <see cref="Choices"/> are offered, shown on hover, or null when any whole degree can be typed.</summary>
	public virtual string? Limit => null;

	/// <summary>The value that faces a thing nearest to a binary angle.</summary>
	/// <param name="binaryAngle">The binary angle.</param>
	public abstract short ValueFor(int binaryAngle);

	/// <summary>The degrees a thing with a value faces in the game.</summary>
	/// <param name="value">The value.</param>
	public abstract short DegreesOf(short value);
}
