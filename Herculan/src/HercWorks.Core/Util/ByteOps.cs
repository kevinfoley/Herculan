namespace HercWorks.Core.Util;

/// <summary>Little-endian byte conversions.</summary>
public static class ByteOps {
	/// <summary>The value's least significant byte.</summary>
	/// <param name="i">The value.</param>
	public static byte Int4ToByteLittleEndian(int i) {
		return unchecked((byte)i);
	}

	/// <summary>The value's low 16 bits with their two bytes swapped.</summary>
	/// <param name="i">The value.</param>
	public static char Int4ToCharLittleEndian(int i) {
		return (char)(((i & 0xFF) << 8) | ((i >> 8) & 0xFF));
	}

	/// <summary>Reads two bytes as a little-endian unsigned value: the first is the low byte.</summary>
	/// <param name="data">The two bytes.</param>
	public static int Bytes2LEToInt(byte[] data) {
		return (data[1] << 8) | data[0];
	}

	/// <summary>Zero-extends a byte to an <c>int</c>.</summary>
	/// <param name="b">The byte.</param>
	public static int ByteLEToInt(byte b) {
		return b & 0xFF;
	}

	/// <summary>Writes a <c>short</c> little-endian.</summary>
	/// <param name="arr">The array to write into.</param>
	/// <param name="index">Where in the array the low byte goes.</param>
	/// <param name="v">The value.</param>
	public static void ShortLEToByteArr(byte[] arr, int index, short v) {
		arr[index] = (byte)(v & 0xFF);
		arr[index + 1] = (byte)((v >> 8) & 0xFF);
	}
}
