namespace HercWorks.Core.Data.File.Gau;

/// <summary>
/// One 16-byte rect of ES1's cockpit layout (<see cref="Es1GauFile"/>): four <c>int32</c>, in the file's order.
/// </summary>
/// <param name="X0">The top-left corner's X.</param>
/// <param name="Y0">The top-left corner's Y.</param>
/// <param name="X1">The bottom-right corner's X.</param>
/// <param name="Y1">The bottom-right corner's Y.</param>
public readonly record struct Es1GauRect(int X0, int Y0, int X1, int Y1);
