namespace Herculan.Engine.Editor;

/// <summary>What draws the scene's objects: each game's editor uploads and draws its own.</summary>
public interface ISceneDrawing {
	/// <summary>Draws an object where it stands. One with no model draws nothing.</summary>
	/// <param name="placed">The object.</param>
	void Add(PlacedObject placed);

	/// <summary>Draws an object where it now stands.</summary>
	/// <param name="placed">The object.</param>
	void Move(PlacedObject placed);

	/// <summary>Stops drawing an object, which may be added again.</summary>
	/// <param name="placed">The object.</param>
	void Remove(PlacedObject placed);
}
