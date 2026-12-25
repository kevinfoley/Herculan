namespace HercWorks.Core.Util;

/// <summary>The byte order a value is stored in.</summary>
public enum ByteOrder {
	BigEndian,
	LittleEndian
}

/// <summary>Primitive readers that take the byte order explicitly.</summary>
public static class EndianOps {
	public static short ToShort(byte[] data, int offset, ByteOrder order) {
		return order == ByteOrder.BigEndian
			? (short)((data[offset] << 8) | (data[offset + 1] & 0xFF))
			: (short)((data[offset + 1] << 8) | (data[offset] & 0xFF));
	}

	public static int ToInt(byte[] data, int offset, ByteOrder order) {
		return order == ByteOrder.BigEndian
			? (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3]
			: (data[offset + 3] << 24) | (data[offset + 2] << 16) | (data[offset + 1] << 8) | data[offset];
	}

	public static byte[] GetShortBEBytes(short s) => new byte[] { (byte)((s >> 8) & 0xFF), (byte)(s & 0xFF) };
	public static byte[] GetShortLEBytes(short s) => new byte[] { (byte)(s & 0xFF), (byte)((s >> 8) & 0xFF) };

	public static byte[] GetIntBEBytes(int i) => new byte[]
	{
		(byte)((i >> 24) & 0xFF), (byte)((i >> 16) & 0xFF), (byte)((i >> 8) & 0xFF), (byte)(i & 0xFF)
	};

	public static byte[] GetIntLEBytes(int i) => new byte[]
	{
		(byte)(i & 0xFF), (byte)((i >> 8) & 0xFF), (byte)((i >> 16) & 0xFF), (byte)((i >> 24) & 0xFF)
	};
}
