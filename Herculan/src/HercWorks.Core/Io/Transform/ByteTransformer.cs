namespace HercWorks.Core.Io.Transform;

/// <summary>
/// Transformer base for a single, statically known file model. <see cref="Parse"/> returns the model's own type, so the
/// model does not derive from <see cref="HercWorks.Vol.DataFile"/>, which the untyped
/// <see cref="ThreeSpaceByteTransformer.BytesToObject"/> / <see cref="ThreeSpaceByteTransformer.ObjectToBytes"/> pair requires.
///
/// <para>TransformerRegistry holds both kinds and reaches either through
/// <see cref="ThreeSpaceByteTransformer.ParseToObject"/>.</para>
///
/// <para>A format that must write back bytes it does not interpret keeps them as an explicit field on its own model, such as
/// <c>GAUFile.Remainder</c>.</para>
/// </summary>
public abstract class ByteTransformer<T> : ThreeSpaceByteTransformer where T : class {
	/// <summary>Parses bytes into the model, or null if they cannot be read.</summary>
	/// <param name="inputArray">The bytes to parse, or null for none.</param>
	public abstract T? Parse(byte[]? inputArray);

	/// <summary>Serializes the model back to bytes, or null if it cannot be written.</summary>
	public abstract byte[]? Write(T source);

	public sealed override object? ParseToObject(byte[]? inputArray) => Parse(inputArray);
}
