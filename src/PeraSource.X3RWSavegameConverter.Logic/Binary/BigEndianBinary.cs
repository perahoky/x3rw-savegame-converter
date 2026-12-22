using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace PeraSource.X3RWSavegameConverter.Logic.Binary;

public static class BigEndianBinary
{
	public static uint ReadU32(ReadOnlySpan<byte> data, int offset) =>
		BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset, 4));

	public static int ReadI32(ReadOnlySpan<byte> data, int offset) =>
		BinaryPrimitives.ReadInt32BigEndian(data.Slice(offset, 4));

	public static ushort ReadU16(ReadOnlySpan<byte> data, int offset) =>
		BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset, 2));

	public static short ReadI16(ReadOnlySpan<byte> data, int offset) =>
		BinaryPrimitives.ReadInt16BigEndian(data.Slice(offset, 2));

	public static sbyte ReadI8(ReadOnlySpan<byte> data, int offset) =>
		unchecked((sbyte)data[offset]);

	public static void WriteU32(Span<byte> data, int offset, uint value)
	{
		BinaryPrimitives.WriteUInt32BigEndian(data.Slice(offset, 4), value);
	}

	public static void WriteI32(Span<byte> data, int offset, int value)
	{
		BinaryPrimitives.WriteInt32BigEndian(data.Slice(offset, 4), value);
	}

	public static bool HasTag(ReadOnlySpan<byte> data, int offset, ReadOnlySpan<byte> tag) =>
		offset >= 0
		&& offset + tag.Length <= data.Length
		&& data.Slice(offset, tag.Length).SequenceEqual(tag);

	public static int IndexOf(ReadOnlySpan<byte> data, ReadOnlySpan<byte> needle, int startIndex)
	{
		if (startIndex < 0 || startIndex > data.Length)
		{
			return -1;
		}

		var idx = data.Slice(startIndex).IndexOf(needle);
		return idx < 0 ? -1 : startIndex + idx;
	}

	public static int IndexOf(ReadOnlySpan<byte> data, ReadOnlySpan<byte> needle, int startIndex, int endIndex)
	{
		if (startIndex < 0 || endIndex < startIndex || endIndex > data.Length)
		{
			return -1;
		}

		var idx = data.Slice(startIndex, endIndex - startIndex).IndexOf(needle);
		return idx < 0 ? -1 : startIndex + idx;
	}

	public static int LastIndexOf(ReadOnlySpan<byte> data, ReadOnlySpan<byte> needle, int startIndex, int endIndex)
	{
		if (startIndex < 0 || endIndex < startIndex || endIndex > data.Length)
		{
			return -1;
		}

		var idx = data.Slice(startIndex, endIndex - startIndex).LastIndexOf(needle);
		return idx < 0 ? -1 : startIndex + idx;
	}

	public static void AppendU32(Stream stream, uint value)
	{
		Span<byte> buf = stackalloc byte[4];
		BinaryPrimitives.WriteUInt32BigEndian(buf, value);
		stream.Write(buf);
	}

	public static void AppendI32(Stream stream, int value)
	{
		Span<byte> buf = stackalloc byte[4];
		BinaryPrimitives.WriteInt32BigEndian(buf, value);
		stream.Write(buf);
	}

	public static void AppendCell5(Stream stream, byte tag, uint value)
	{
		Span<byte> buf = stackalloc byte[5];
		buf[0] = tag;
		BinaryPrimitives.WriteUInt32BigEndian(buf.Slice(1, 4), value);
		stream.Write(buf);
	}

	public static byte[] ReadGzipAllBytes(string path)
	{
		using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
		using var gz = new GZipStream(fs, CompressionMode.Decompress);
		using var ms = new MemoryStream();
		gz.CopyTo(ms);
		return ms.ToArray();
	}

	public static byte[] ReadGzipPrefix(string path, int maxBytes)
	{
		using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
		using var gz = new GZipStream(fs, CompressionMode.Decompress);
		var buf = new byte[maxBytes];
		var total = 0;
		while (total < maxBytes)
		{
			var read = gz.Read(buf, total, maxBytes - total);
			if (read == 0)
			{
				break;
			}

			total += read;
		}

		if (total == maxBytes)
		{
			return buf;
		}

		var trimmed = new byte[total];
		Buffer.BlockCopy(buf, 0, trimmed, 0, total);
		return trimmed;
	}

	public static void WriteGzipAllBytes(string path, ReadOnlySpan<byte> data)
	{
		var fullPath = Path.GetFullPath(path);
		var dir = Path.GetDirectoryName(fullPath);
		if (!string.IsNullOrEmpty(dir))
		{
			Directory.CreateDirectory(dir);
		}

		using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
		using var gz = new GZipStream(fs, CompressionLevel.Optimal);
		gz.Write(data);
	}

	public static string ReadUtf8Lossy(ReadOnlySpan<byte> data) =>
		Encoding.UTF8.GetString(data);
}