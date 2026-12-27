using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

internal static class ParsingUtils
{
	public static string ToHexString(ReadOnlySpan<byte> buffer)
	{
		if (buffer.IsEmpty)
		{
			return "";
		}
		Span<char> span = stackalloc char[buffer.Length * 3];
		for (int i = 0; i < buffer.Length; i++)
		{
			byte b = buffer[i];
			int num = i * 3;
			span[num] = "0123456789ABCDEF"[(b & 0xF0) >> 4];
			span[num + 1] = "0123456789ABCDEF"[b & 0xF];
			span[num + 2] = '-';
		}
		span = span.Slice(0, span.Length - 1);
		return span.ToString();
	}

	public static bool TryParseBytesFromHexString(ReadOnlySpan<char> input, out byte[] bytes)
	{
		bytes = Array.Empty<byte>();
		if (input.IsEmpty)
		{
			return false;
		}
		input = input.Trim();
		int result;
		int num = Math.DivRem(input.Length + 1, 3, out result);
		if (result != 0)
		{
			return false;
		}
		bytes = new byte[num];
		for (int i = 0; i < num; i++)
		{
			int num2 = i * 3;
			if (!HexCharToNumber(input[num2], out var b) || !HexCharToNumber(input[num2 + 1], out var b2))
			{
				return false;
			}
			bytes[i] = (byte)((b << 4) | (b2 & 0xF));
			int num3 = num2 + 2;
			if (num3 < input.Length)
			{
				char c = input[num3];
				if (c != '-' && c != ' ')
				{
					return false;
				}
			}
		}
		return true;
	}

	private static bool HexCharToNumber(char c, out byte b)
	{
		uint num = (uint)(c - 48);
		if (num > 9)
		{
			num = (uint)((c | 0x20) - 97 + 10);
			if (num > 15)
			{
				b = 0;
				return false;
			}
		}
		b = (byte)num;
		return true;
	}

	public static bool TryRead<T>(ReadOnlySpan<byte> source, out T value) where T : unmanaged
	{
		if (source.Length < Unsafe.SizeOf<T>())
		{
			Unsafe.SkipInit<T>(out value);
			return false;
		}
		value = Unsafe.ReadUnaligned<T>(ref MemoryMarshal.GetReference(source));
		return true;
	}

	public static short ScaleToInt16(this byte input)
	{
		return (short)(((input ^ 0x80) << 8) | input);
	}

	public static short ScaleToInt16_Positive(this byte input)
	{
		return (short)((input << 7) | (input >> 1));
	}

	public static ushort ScaleToUInt16(this byte input)
	{
		return (ushort)((input << 8) | input);
	}
}
