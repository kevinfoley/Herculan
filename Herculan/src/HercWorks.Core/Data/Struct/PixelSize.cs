namespace HercWorks.Core.Data.Struct;

/// <summary>
/// A 2D integer size, standing in for System.Drawing.Size — see <see cref="PixelPoint"/>'s doc
/// comment for why. Field names match System.Drawing.Size's.
/// </summary>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct PixelSize(int Width, int Height);
