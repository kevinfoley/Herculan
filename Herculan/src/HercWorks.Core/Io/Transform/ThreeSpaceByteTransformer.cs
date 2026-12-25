using HercWorks.Core.Util;
using HercWorks.Vol;

namespace HercWorks.Core.Io.Transform;

/// <summary>
/// Base class for the transformers that convert between a file's bytes and its <c>DataFile</c> model. It wraps the byte
/// array with a cursor and the operations that read and write values at it.
///
/// <para><b>Trap:</b> <see cref="IndexSegmentLE"/> does not reverse the bytes it returns. The numeric LE reads and
/// writes are little-endian, as their names say.</para>
/// </summary>
public abstract class ThreeSpaceByteTransformer {
	protected byte[]? Bytes;
	protected int Index;

	/// <summary>
	/// Legacy parse entry point, for transformers whose model still derives from
	/// <see cref="DataFile"/>. Virtual rather than abstract so a <see cref="ByteTransformer{T}"/>
	/// subclass — whose model is a plain class that does not derive from DataFile — can leave it
	/// alone; such a transformer exposes a typed <c>Parse</c> instead and reaches type-agnostic
	/// callers via <see cref="ParseToObject"/>.
	/// </summary>
	public virtual DataFile? BytesToObject(byte[]? inputArray) => null;

	/// <summary>Legacy write entry point. Virtual for the same reason as <see cref="BytesToObject"/>.</summary>
	public virtual byte[]? ObjectToBytes(DataFile? source) => null;

	/// <summary>
	/// Type-agnostic parse, for callers holding a transformer chosen at runtime that only need
	/// something to reflect over — chiefly <c>TransformerRegistry</c>'s consumer, the VOL browser's
	/// content tree. Defaults to the legacy <see cref="BytesToObject"/>;
	/// <see cref="ByteTransformer{T}"/> overrides it to return its own typed model.
	/// </summary>
	public virtual object? ParseToObject(byte[]? inputArray) => BytesToObject(inputArray);

	protected void SetBytes(byte[] src) {
		Bytes = src;
		Index = 0;
	}

	protected byte IndexByte() {
		byte b = Bytes![Index];
		Index += 1;
		return b;
	}

	protected short IndexShortLE() {
		short s = EndianOps.ToShort(Bytes!, Index, ByteOrder.LittleEndian);
		Index += 2;
		return s;
	}

	protected short IndexShort() {
		short s = EndianOps.ToShort(Bytes!, Index, ByteOrder.BigEndian);
		Index += 2;
		return s;
	}

	protected int IndexIntLE() {
		int i = EndianOps.ToInt(Bytes!, Index, ByteOrder.LittleEndian);
		Index += 4;
		return i;
	}

	/// <summary>
	/// Reads a little-endian int at the cursor <em>without</em> advancing it. For length-prefixed
	/// formats where a caller needs to validate a size field before the reader that owns it consumes
	/// it — see <see cref="Dbsim.DTSModelTransformer"/>'s chunk bracketing. The caller is responsible
	/// for there being 4 bytes left.
	/// </summary>
	protected int PeekIntLE() => EndianOps.ToInt(Bytes!, Index, ByteOrder.LittleEndian);

	protected int IndexInt() {
		// Original had no explicit byteOrder() call, so it used the library's default: BIG_ENDIAN.
		int i = EndianOps.ToInt(Bytes!, Index, ByteOrder.BigEndian);
		Index += 4;
		return i;
	}

	protected byte[] IndexSegment(int len) {
		var arr = Slice(Bytes!, Index, len);
		Index += len;
		return arr;
	}

	/// <summary>
	/// The next bytes in stored order, exactly as <c>IndexSegment</c> returns them: despite the name, nothing is reversed.
	/// </summary>
	/// <param name="len">How many bytes to read.</param>
	protected byte[] IndexSegmentLE(int len) {
		return IndexSegment(len);
	}

	protected string IndexString(int len) {
		byte[] segment = IndexSegment(len);
		var chars = new char[segment.Length];
		for (int i = 0; i < segment.Length; i++) {
			chars[i] = (char)segment[i];
		}
		return new string(chars);
	}

	protected short[] IndexShortLEArray(int len) {
		var arr = new short[len];
		for (int i = 0; i < len; i++) {
			arr[i] = IndexShortLE();
		}
		return arr;
	}

	protected int[] IndexIntLEArray(int len) {
		var arr = new int[len];
		for (int i = 0; i < len; i++) {
			arr[i] = IndexIntLE();
		}
		return arr;
	}

	protected byte[] WriteInt(int i) => EndianOps.GetIntBEBytes(i);

	protected byte[] WriteIntLE(int i) => EndianOps.GetIntLEBytes(i);

	protected byte[] WriteShort(short s) => EndianOps.GetShortBEBytes(s);

	protected byte[] WriteShortLE(short s) => EndianOps.GetShortLEBytes(s);

	protected byte[] WriteShortLESegment(short[] s) {
		var arr = new byte[s.Length * 2];

		int t = 0;
		for (int b = 0; b < s.Length; b++) {
			byte[] shortVal = WriteShortLE(s[b]);
			arr[t] = shortVal[0];
			arr[t + 1] = shortVal[1];
			t += 2;
		}

		return arr;
	}

	public void JumpTo(int jump) {
		if (jump < Bytes!.Length) {
			Index = jump;
		}
	}

	/// <summary>
	/// Advances the cursor. A skip that would run past the end is ignored rather than throwing; one that lands exactly on the end
	/// is allowed, since a trailing field can run to the end of the file.
	/// </summary>
	/// <param name="skip">How many bytes to skip.</param>
	public void Skip(int skip) {
		if (Index + (long)skip <= Bytes!.Length) {
			Index += skip;
		}
	}

	/// <summary>Reads the byte some bytes past the cursor, without advancing it.</summary>
	/// <param name="at">How many bytes past the cursor.</param>
	public int PeekAt(int at) => Bytes![Index + at];

	public void ResetIndex() => Index = 0;

	public byte[] GetBytes() => Bytes!;

	private static byte[] Slice(byte[] data, int offset, int length) {
		// Checked before allocating, so a length read from a file cannot claim more memory than the file holds.
		if (offset < 0 || length > data.Length - offset) {
			throw new ArgumentException($"{length} bytes at {offset} run past the end of {data.Length}.");
		}

		var result = new byte[length];
		Array.Copy(data, offset, result, 0, length);
		return result;
	}
}
