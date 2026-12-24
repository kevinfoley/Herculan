using HercWorks.Core.Data.File.Dts;
using HercWorks.Core.Data.File.Dts.Part;
using HercWorks.Core.Data.File.Dts.Poly;
using HercWorks.Core.Io.Transform.Dbsim;
using HercWorks.Vol.Io;

namespace HercWorks.Query;

/// <summary>The faces of one file that share a poly type and all four surface flags, for <c>faces</c>.</summary>
/// <param name="Type">The poly type's class name, <c>TSShadedPoly</c>.</param>
/// <param name="Flags">
/// The flags of the front fill, front line, back fill and back line, in hex (<see cref="TSSurfaceEntry"/>); empty for a
/// type with no surface, <c>none</c> for a face whose surface index is outside its group's list.
/// </param>
/// <param name="Count">How many faces.</param>
/// <param name="VertexCounts">The different vertex counts, ascending.</param>
/// <param name="FrontFill">The different front fill values, ascending.</param>
/// <param name="FrontLine">The different front line values, ascending.</param>
/// <param name="BackFill">The different back fill values, ascending.</param>
/// <param name="BackLine">The different back line values, ascending.</param>
internal sealed record FaceRow(string Type, string Flags, int Count, IReadOnlyList<short> VertexCounts,
	IReadOnlyList<short> FrontFill, IReadOnlyList<short> FrontLine, IReadOnlyList<short> BackFill,
	IReadOnlyList<short> BackLine);

/// <summary>One shape file's faces.</summary>
/// <param name="Archive">The archive's file name.</param>
/// <param name="Shapes">How many root shapes the file holds.</param>
internal sealed record FaceFile(string Archive, string Folder, string Name, int Shapes, IReadOnlyList<FaceRow> Rows);

/// <summary>What <c>faces</c> found.</summary>
internal sealed record FacesReport(IReadOnlyList<FaceFile> Files, IReadOnlyList<SncRefused> Refused);

/// <summary>
/// <c>faces</c>: the faces of every <c>.DTS</c> model and <c>.DGS</c> shape library in an install's archives
/// (<see cref="Census.Archives"/>), read through HercWorks.Core and counted by poly type and surface flags
/// (docs/es1/rendering/polygon-shading.md#the-four-poly-types).
/// </summary>
internal static class FacesQuery {
	/// <summary>Every shape file of the archives, each archive's in folder and name order.</summary>
	/// <param name="archivePaths">The archives to search.</param>
	/// <param name="pattern">The name pattern, as <see cref="VolQuery.Run"/> takes it; null for every file.</param>
	public static FacesReport Run(IReadOnlyList<string> archivePaths, string? pattern) {
		var matches = VolQuery.Matcher(pattern);
		var files = new List<FaceFile>();
		var refused = new List<SncRefused>();
		foreach (string path in archivePaths) {
			var vol = VolFileReader.ParseVolFile(path);
			string archive = Path.GetFileName(path).ToUpperInvariant();
			var entries = vol.FilesSet
				.Where(e => e.FileName != null)
				.Select(e => (Folder: vol.Folders.TryGetValue(e.DirIdx, out var dir) ? dir.Label : "", Name: e.FileName!.Trim(),
					Bytes: e.RawBytes))
				.Where(e => matches(e.Name) || matches(e.Folder + "\\" + e.Name))
				.OrderBy(e => e.Folder, StringComparer.OrdinalIgnoreCase)
				.ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
			foreach (var (folder, name, bytes) in entries) {
				bool library = name.EndsWith(".DGS", StringComparison.OrdinalIgnoreCase);
				if (!library && !name.EndsWith(".DTS", StringComparison.OrdinalIgnoreCase)) {
					continue;
				}

				try {
					var roots = library
						? new BasesDgsTransformer().Parse(bytes)?.Shapes?.Select(shape => shape.Geometry).ToList()
						: new DTSModelTransformer().Parse(bytes)?.Roots?.Select(root => (TSObject?)root).ToList();
					if (roots == null) {
						refused.Add(new SncRefused(archive, folder, name, "empty"));
						continue;
					}

					var faces = new List<(TSPoly Poly, TSSurfaceEntry? Surface)>();
					foreach (var root in roots) {
						Collect(root, faces);
					}

					files.Add(new FaceFile(archive, folder, name, roots.Count, Tally(faces)));
				} catch (InvalidDataException ex) {
					refused.Add(new SncRefused(archive, folder, name, ex.Message));
				}
			}
		}

		return new FacesReport(files, refused);
	}

	/// <summary>Adds every face under a node, each with the surface it names, or null.</summary>
	/// <param name="node">The node.</param>
	/// <param name="faces">Receives the faces.</param>
	private static void Collect(TSObject? node, List<(TSPoly Poly, TSSurfaceEntry? Surface)> faces) {
		if (node is TSPartList list) {
			foreach (var part in list.Parts ?? []) {
				Collect(part, faces);
			}
		} else if (node is TSGroup group) {
			foreach (var poly in (group.Polys ?? []).OfType<TSPoly>()) {
				// The index is stored four times over, as a dword offset (TSSolidPoly.ColorIndexId).
				int surface = poly is TSSolidPoly solid ? solid.ColorIndexId / 4 : -1;
				faces.Add((poly, group.Surfaces is { } surfaces && surface >= 0 && surface < surfaces.Length
					? surfaces[surface]
					: null));
			}
		}
	}

	private static List<FaceRow> Tally(List<(TSPoly Poly, TSSurfaceEntry? Surface)> faces) =>
		faces
			.GroupBy(f => (Type: f.Poly.GetType().Name, Flags: FlagsOf(f.Poly, f.Surface)))
			.OrderBy(g => g.Key.Type, StringComparer.Ordinal)
			.ThenByDescending(g => g.Count())
			.Select(g => new FaceRow(g.Key.Type, g.Key.Flags, g.Count(),
				Distinct(g.Select(f => f.Poly.VertexCount)),
				Distinct(g.Where(f => f.Surface != null).Select(f => f.Surface!.FrontColor)),
				Distinct(g.Where(f => f.Surface != null).Select(f => f.Surface!.FrontLineColor)),
				Distinct(g.Where(f => f.Surface != null).Select(f => f.Surface!.BackColor)),
				Distinct(g.Where(f => f.Surface != null).Select(f => f.Surface!.BackLineColor))))
			.ToList();

	private static string FlagsOf(TSPoly poly, TSSurfaceEntry? surface) =>
		poly is not TSSolidPoly ? ""
		: surface == null ? "none"
		: $"{(ushort)surface.FrontFlag:x4} {(ushort)surface.FrontLineFlag:x4} {(ushort)surface.BackFlag:x4} {(ushort)surface.BackLineFlag:x4}";

	private static List<short> Distinct(IEnumerable<short> values) => values.Distinct().Order().ToList();

	public static void Write(TextWriter o, FacesReport report) {
		o.WriteLine($"{report.Files.Count} shape file{(report.Files.Count == 1 ? "" : "s")}, {report.Refused.Count} refused. " +
			"Flags: front fill, front line, back fill, back line.");
		foreach (var file in report.Files) {
			o.WriteLine();
			o.WriteLine($"{file.Archive} {file.Folder}\\{file.Name}: {file.Shapes} shape{(file.Shapes == 1 ? "" : "s")}, " +
				$"{file.Rows.Sum(r => r.Count)} faces.");
			foreach (var row in file.Rows) {
				o.WriteLine($"  {row.Type,-14} {row.Count,5}  {row.Flags}  corners {Values(row.VertexCounts)}" +
					(row.FrontFill.Count == 0 ? "" : $"  fill {Values(row.FrontFill)}, line {Values(row.FrontLine)}; " +
						$"back {Values(row.BackFill)}, line {Values(row.BackLine)}"));
			}
		}

		foreach (var r in report.Refused) {
			o.WriteLine($"Refused {r.Archive} {r.Folder}\\{r.Name}: {r.Reason}");
		}
	}

	/// <summary>The values, a run of three or more as its ends.</summary>
	/// <param name="values">The values, ascending.</param>
	private static string Values(IReadOnlyList<short> values) {
		var parts = new List<string>();
		for (int i = 0; i < values.Count;) {
			int end = i;
			while (end + 1 < values.Count && values[end + 1] == values[end] + 1) {
				end++;
			}

			parts.Add(end - i >= 2 ? $"{values[i]}..{values[end]}" : string.Join(" ", values.Skip(i).Take(end - i + 1)));
			i = end + 1;
		}

		return string.Join(" ", parts);
	}
}
