using System.Collections;
using System.Reflection;

namespace HercWorks.UI;

/// <summary>
/// Turns any parsed object graph (a DataFile subclass from HercWorks.Core and everything it references) into a read-only
/// TreeView for the VOL browser's Content panel. It works by reflection, so a new file type needs no code here. Every node
/// starts expanded.
///
/// <para>A value is one leaf line if it is a primitive, enum or string, a byte[] (shown as a length and a hex preview), or a
/// type that overrides ToString(), as the lookup classes (WeaponLUT, HercLUT, MissileType) do to return their display name.
/// Anything else is expanded into its public instance properties, recursively.</para>
/// </summary>
public static class ContentTreeRenderer {
	private const int MaxDepth = 20;
	private const int MaxCollectionItems = 500;
	private const int BytePreviewLength = 24;

	// Base DataFile plumbing already shown in the browser's Metadata list — skip to keep the
	// Content panel focused on the file's actual parsed data.
	private static readonly HashSet<string> SkippedPropertyNames = new(StringComparer.OrdinalIgnoreCase) {
		"RawBytes", "Header", "FileSize", "GameDirPath", "FilePath"
	};

	public static void Populate(TreeView tree, string rootLabel, object value) {
		tree.Nodes.Clear();
		var node = BuildNode(rootLabel, value, 0, new HashSet<object>(ReferenceEqualityComparer.Instance));
		tree.Nodes.Add(node);
		tree.ExpandAll();

		// ExpandAll() tends to leave the scroll position wherever the last-expanded node ended
		// up (often the bottom of a large tree) — force it back to showing the root at the top.
		node.EnsureVisible();
	}

	private static TreeNode BuildNode(string label, object? value, int depth, HashSet<object> ancestors) {
		if (value == null) {
			return new TreeNode($"{label}: null");
		}

		if (depth > MaxDepth) {
			return new TreeNode($"{label}: ... (max depth reached)");
		}

		if (value is byte[] byteArr) {
			return new TreeNode($"{label}: byte[{byteArr.Length}] {SummarizeBytes(byteArr)}");
		}

		var type = value.GetType();

		if (IsSimpleLeaf(type) || OverridesToString(type)) {
			return new TreeNode($"{label}: {value}");
		}

		if (!ancestors.Add(value)) {
			return new TreeNode($"{label}: (already shown above an ancestor node — circular reference)");
		}

		try {
			if (value is IDictionary dict) {
				var node = new TreeNode($"{label} ({dict.Count} entries)");
				foreach (DictionaryEntry kv in dict) {
					node.Nodes.Add(BuildNode(kv.Key?.ToString() ?? "null", kv.Value, depth + 1, ancestors));
				}
				return node;
			}

			if (value is IEnumerable enumerable) {
				var node = new TreeNode(label);
				int i = 0;
				foreach (var item in enumerable) {
					if (i >= MaxCollectionItems) {
						node.Nodes.Add(new TreeNode($"... (truncated after {MaxCollectionItems} items)"));
						break;
					}
					node.Nodes.Add(BuildNode($"[{i}]", item, depth + 1, ancestors));
					i++;
				}
				node.Text = $"{label} ({i} item{(i == 1 ? "" : "s")})";
				return node;
			}

			// Catch-all: display values of public properties on the value using reflection.
			var objNode = new TreeNode(label);
			foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)) {
				if (prop.GetIndexParameters().Length > 0 || SkippedPropertyNames.Contains(prop.Name)) {
					continue;
				}

				object? propValue;
				try {
					propValue = prop.GetValue(value);
				} catch (Exception ex) {
					objNode.Nodes.Add(new TreeNode($"{prop.Name}: (error reading property: {ex.Message})"));
					continue;
				}

				// Display the property as a new node on the tree.
				if (propValue is TimeSpan ts) {
					// A TimeSpan is shown as minutes, seconds and hundredths rather than in its default format.
					objNode.Nodes.Add(BuildNode(prop.Name, ts.ToString(@"mm\:ss\.ff"), depth + 1, ancestors));
				} else {
					// Anything else.
					objNode.Nodes.Add(BuildNode(prop.Name, propValue, depth + 1, ancestors));
				}
			}
			return objNode;
		} finally {
			ancestors.Remove(value);
		}
	}

	private static bool IsSimpleLeaf(Type type) {
		return type.IsEnum
			|| type == typeof(string)
			|| type == typeof(bool)
			|| type == typeof(byte) || type == typeof(sbyte)
			|| type == typeof(short) || type == typeof(ushort)
			|| type == typeof(int) || type == typeof(uint)
			|| type == typeof(long) || type == typeof(ulong)
			|| type == typeof(float) || type == typeof(double) || type == typeof(decimal)
			|| type == typeof(char)
			|| type == typeof(DateTime) || type == typeof(Guid);
	}

	/// <summary>
	/// Whether a type provides its own ToString() (a lookup class such as WeaponLUT, or a struct such as
	/// System.Drawing.Point) rather than inheriting the default from object or ValueType.
	/// </summary>
	/// <param name="type">The type.</param>
	private static bool OverridesToString(Type type) {
		var method = type.GetMethod("ToString", Type.EmptyTypes);
		return method != null && method.DeclaringType != typeof(object) && method.DeclaringType != typeof(ValueType);
	}

	private static string SummarizeBytes(byte[] bytes) {
		if (bytes.Length == 0) {
			return "(empty)";
		}

		int previewLen = Math.Min(bytes.Length, BytePreviewLength);
		string hex = Convert.ToHexString(bytes, 0, previewLen);
		string spaced = string.Join(' ', Enumerable.Range(0, previewLen).Select(i => hex.Substring(i * 2, 2)));

		return bytes.Length > previewLen ? $"{spaced} ..." : spaced;
	}
}
