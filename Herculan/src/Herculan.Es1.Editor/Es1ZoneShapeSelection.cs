using System.Numerics;
using HercWorks.Core.Data.File.Dat.Sim;
using HercWorks.Core.Data.File.Msn;
using HercWorks.Core.Data.File.Msn.Es1;
using Herculan.Engine.Numerics;
using Herculan.Engine.Render;

namespace Herculan.Es1.Editor;

/// <summary>One of the zone's shapes, by its place in the zone's file. A shape has no GUID, so adding or deleting one can give another its place.</summary>
/// <param name="Index">Its place.</param>
internal sealed record Es1ZoneShapeSelection(int Index) : EditorSelection;

/// <summary>One of the zone's shapes, moved by its record.</summary>
/// <param name="Index">Its place in the zone's file.</param>
internal sealed record Es1ZoneShapeTarget(int Index) : MoveTarget;
