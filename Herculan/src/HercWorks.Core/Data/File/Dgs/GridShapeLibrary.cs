using HercWorks.Core.Data.File.Dts;
using HercWorks.Core.Data.Struct;

namespace HercWorks.Core.Data.File.Dgs;

/// <summary>
/// A structure shape's collision volume: a coarse height field over the shape's footprint, stored as a grid of byte codes into a
/// 256-entry table of heights. DBSIM tests shots and walking machines against this grid, not the drawn geometry
/// (docs/retail/simulation/hit-detection.md#the-collision-volume--the-dgs-records-height-field). Read by
/// <c>GridShape_ReadFromStream</c> (<c>0042762c</c>); layout: docs/retail/formats/dgs-hd0-notes.md#the-collision-volume.
/// </summary>
/// <param name="Columns">Cells across, the grid's X extent.</param>
/// <param name="Rows">Cells down, the grid's Y extent.</param>
/// <param name="OriginColumn">
/// The cell the shape's own origin sits in, X. A query point is shifted by this times the cell size before it is divided down, so
/// the grid straddles the model.
/// </param>
/// <param name="OriginRow">The same, Y.</param>
/// <param name="CellSizeShift">Log2 of the cell size in world units.</param>
/// <param name="Heights">
/// The 256-entry height table each cell's byte indexes. Its last entry is the grid's ceiling (<see cref="MaxHeight"/>).
/// </param>
/// <param name="Cells"><see cref="Rows"/> rows of <see cref="Columns"/> height codes, row-major with Y outermost.</param>
public readonly record struct GridShapeCollision(
	short Columns, short Rows, short OriginColumn, short OriginRow, short CellSizeShift,
	int[] Heights, byte[][] Cells) {

	/// <summary>
	/// The grid's ceiling: <see cref="Heights"/>'s last entry, the tallest because the table is authored ascending. A ray passing
	/// entirely above it is rejected before the march.
	/// </summary>
	public int MaxHeight => Heights.Length == 256 ? Heights[255] : 0;

	/// <summary>Whether this shape has a collision volume at all — the original's own <c>grid.Columns != 0</c> test.</summary>
	public bool IsSolid => Columns > 0 && Rows > 0 && Cells.Length > 0;
}

/// <summary>
/// One record of a <c>.DGS</c> shape library: <c>dat\BASES.DAT</c>'s <c>ShapeIndex</c> field indexes into this list.
/// <see cref="Geometry"/> is the embedded DTS subtree the record wraps; <see cref="Io.Transform.Dbsim.BasesDgsTransformer"/>
/// walks the rest of the record's bytes.
/// </summary>
/// <param name="BoundingRadius">
/// The shape's coarse bounding radius, in world units, which the LOD selector and the hit tests' coarse rejects use
/// (docs/retail/formats/dgs-hd0-notes.md#the-bounding-radius--shape8).
/// </param>
/// <param name="Center">
/// The centre of the shape's bounds, the base part's <see cref="TSBasePart.Center"/>: a shape renderer's bounds test projects
/// the bounding radius about it.
/// </param>
/// <param name="Geometry">The shape's drawable geometry, or null for the rare record with no child object.</param>
/// <param name="SequenceList">
/// Frame count per cell-animation sequence, the same field <see cref="TSShape.SequenceList"/> carries for a <c>.DTS</c> root.
/// Its length is also the size of the cell-frame array a shape instance built on this shape gets.
/// </param>
/// <param name="NodeTransforms">The shape's own node transforms; empty in every retail record.</param>
/// <param name="Collision">The shape's collision volume.</param>
public readonly record struct GridShape(
	short BoundingRadius, Vec3Short Center, TSObject? Geometry, short[]? SequenceList, TSShapeNodeTransform[]? NodeTransforms,
	GridShapeCollision Collision);

/// <summary>
/// <c>dgs\BASES.DGS</c> / <c>dgs\BHULKS.DGS</c> — the static-structure shape library <c>dat\BASES.DAT</c>
/// selects into by index. See <see cref="Io.Transform.Dbsim.BasesDgsTransformer"/> for the format.
/// </summary>
public class GridShapeLibrary {
	public GridShape[]? Shapes { get; set; }
}
