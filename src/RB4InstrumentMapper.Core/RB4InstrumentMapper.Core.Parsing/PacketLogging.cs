using System;

namespace RB4InstrumentMapper.Core.Parsing;

internal static class PacketLogging
{
	private const string inStr = "->";

	private const string outStr = "<-";

	public static void WriteLine(string message)
	{
		Console.WriteLine(message);
		Logging.Packet_WriteLine(message);
	}

	public static void WritePacket(ReadOnlySpan<byte> header, ReadOnlySpan<byte> data, PacketDirection direction)
	{
		if (BackendSettings.LogPackets)
		{
			DateTime now = DateTime.Now;
			int num = header.Length + data.Length;
			string text = ParsingUtils.ToHexString(header);
			string text2 = ParsingUtils.ToHexString(data);
			string text3 = ((direction == PacketDirection.In) ? "->" : "<-");
			WriteLine($"[{now:yyyy-MM-dd hh:mm:ss.fff}] [{num:D2}] {text3} {text} | {text2}");
		}
	}

	public static bool TryParsePacket(ReadOnlySpan<char> input, out byte[] header, out byte[] data, out PacketDirection direction)
	{
		header = Array.Empty<byte>();
		data = Array.Empty<byte>();
		direction = PacketDirection.In;
		if (input.IsEmpty)
		{
			return false;
		}
		int num = input.LastIndexOf(']');
		if (num >= 0)
		{
			input = input.Slice(++num).TrimStart();
		}
		if (input.StartsWith("->".AsSpan()))
		{
			direction = PacketDirection.In;
			input = input.Slice("->".Length).TrimStart();
		}
		else if (input.StartsWith("<-".AsSpan()))
		{
			input = input.Slice("<-".Length).TrimStart();
			direction = PacketDirection.Out;
		}
		int num2 = input.LastIndexOf('|');
		if (num2 >= 0)
		{
			if (ParsingUtils.TryParseBytesFromHexString(input.Slice(num2 + 1), out var bytes))
			{
				data = bytes;
			}
			input = input.Slice(0, num2);
		}
		if (!ParsingUtils.TryParseBytesFromHexString(input, out header))
		{
			return false;
		}
		return true;
	}
}
