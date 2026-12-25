namespace HercWorks.Vol.Util;

/// <summary>
/// Little-endian byte-array helpers: every numeric field of a VOL is little-endian, whatever the host's byte order is.
/// </summary>
public static class ByteOps {
	/// <summary>Copies a run of bytes out of an array.</summary>
	/// <param name="data">The array to copy from.</param>
	/// <param name="offset">The index of the first byte to copy.</param>
	/// <param name="length">The number of bytes to copy.</param>
	public static byte[] Slice(byte[] data, int offset, int length) {
		var result = new byte[length];
		Array.Copy(data, offset, result, 0, length);
		return result;
	}

	public static int ReadUInt16LE(byte[] data, int offset) {
		return data[offset] | (data[offset + 1] << 8);
	}

	public static int ReadInt32LE(byte[] data, int offset) {
		return data[offset]
			 | (data[offset + 1] << 8)
			 | (data[offset + 2] << 16)
			 | (data[offset + 3] << 24);
	}

	public static byte[] GetUInt16LEBytes(int value) {
		return new byte[] { (byte)(value & 0xFF), (byte)((value >> 8) & 0xFF) };
	}

	public static byte[] GetInt32LEBytes(int value) {
		return new byte[]
		{
			(byte)(value & 0xFF),
			(byte)((value >> 8) & 0xFF),
			(byte)((value >> 16) & 0xFF),
			(byte)((value >> 24) & 0xFF)
		};
	}

	public static string ToHex(byte[]? data) {
		return data == null ? string.Empty : Convert.ToHexString(data);
	}
}
