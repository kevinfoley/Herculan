using System.Reflection;

namespace HercWorks.Core.Data.File.Msn;

/// <summary>Deep copies and comparison of <c>.MSN</c> records.</summary>
internal static class MsnRows {
	private static readonly MethodInfo ShallowCopy =
		typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;

	/// <summary>A copy of an array of records sharing nothing with it: each record and each array it holds copied.</summary>
	/// <param name="records">The records to copy.</param>
	public static Array Copy(Array records) {
		if (records is byte[] bytes) {
			return (byte[])bytes.Clone();
		}

		var copy = Array.CreateInstance(records.GetType().GetElementType()!, records.Length);
		for (int i = 0; i < records.Length; i++) {
			copy.SetValue(records.GetValue(i) is { } record ? CopyRecord(record) : null, i);
		}

		return copy;
	}

	/// <summary>
	/// A record's copy: its fields copied, then each <see cref="short"/> array and row 17's
	/// <see cref="CounterPair"/> array replaced by a copy, the only reference-typed values the record classes hold.
	/// </summary>
	/// <param name="record">The record to copy.</param>
	public static object CopyRecord(object record) {
		object copy = ShallowCopy.Invoke(record, null)!;
		foreach (var property in record.GetType().GetProperties()) {
			if (!property.CanWrite) {
				continue;
			}

			if (property.PropertyType == typeof(short[]) && property.GetValue(record) is short[] words) {
				property.SetValue(copy, words.Clone());
			} else if (property.PropertyType == typeof(CounterPair[]) && property.GetValue(record) is CounterPair[] pairs) {
				property.SetValue(copy, Array.ConvertAll(pairs, pair => new CounterPair { CounterRef = pair.CounterRef, Op = pair.Op }));
			}
		}

		return copy;
	}

	/// <summary>Gives a record every value of another of its type, which is not used again: they share its arrays.</summary>
	/// <param name="from">The record to take the values of.</param>
	/// <param name="to">The record to write.</param>
	public static void Assign(object from, object to) {
		foreach (var property in from.GetType().GetProperties().Where(property => property.CanWrite)) {
			property.SetValue(to, property.GetValue(from));
		}
	}

	/// <summary>
	/// Whether two records of one type hold the same values, each <see cref="short"/> array and row 17's
	/// <see cref="CounterPair"/> array compared element by element, as <see cref="CopyRecord"/> copies them.
	/// </summary>
	/// <param name="a">The first record.</param>
	/// <param name="b">The second record.</param>
	public static bool SameRecord(object a, object b) =>
		a.GetType() == b.GetType() && a.GetType().GetProperties().Where(property => property.CanWrite).All(property =>
			(property.GetValue(a), property.GetValue(b)) switch {
				(short[] x, short[] y) => x.AsSpan().SequenceEqual(y),
				(CounterPair[] x, CounterPair[] y) => x.Length == y.Length
					&& x.Zip(y).All(pair => pair.First.CounterRef == pair.Second.CounterRef && pair.First.Op == pair.Second.Op),
				var (x, y) => Equals(x, y),
			});
}
