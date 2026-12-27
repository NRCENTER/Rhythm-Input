using System;
using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxCommandHeader
{
	public const int MinimumByteLength = 4;

	public const byte PrimaryClient = 0;

	public byte CommandId;

	public byte Flags_Client;

	public byte? SequenceCount;

	public int DataLength;

	public int ChunkIndex;

	public XboxCommandFlags Flags
	{
		get
		{
			return (XboxCommandFlags)(Flags_Client & 0xF0);
		}
		set
		{
			Flags_Client = (byte)((uint)(value & (XboxCommandFlags.NeedsAcknowledgement | XboxCommandFlags.SystemCommand | XboxCommandFlags.ChunkStart | XboxCommandFlags.ChunkPacket)) | (uint)Client);
		}
	}

	public byte Client
	{
		get
		{
			return (byte)(Flags_Client & 7);
		}
		set
		{
			Flags_Client = (byte)((uint)Flags | (uint)(value & 7));
		}
	}

	public static bool TryParse(ReadOnlySpan<byte> data, out XboxCommandHeader header, out int bytesRead)
	{
		if (data.Length < 4)
		{
			if (data.Length == 1)
			{
				header = new XboxCommandHeader
				{
					CommandId = data[0],
					Client = 0
				};
				bytesRead = 1;
				return true;
			}
			header = default(XboxCommandHeader);
			bytesRead = 0;
			return false;
		}
		header = new XboxCommandHeader
		{
			CommandId = data[0],
			Flags_Client = data[1],
			SequenceCount = data[2]
		};
		bytesRead = 3;
		if (!DecodeLEB128(data.Slice(bytesRead), out var result, out var byteLength))
		{
			return false;
		}
		header.DataLength = result;
		bytesRead += byteLength;
		if ((header.Flags & XboxCommandFlags.ChunkPacket) != XboxCommandFlags.None)
		{
			if (!DecodeLEB128(data.Slice(bytesRead), out var result2, out byteLength))
			{
				return false;
			}
			header.ChunkIndex = result2;
			bytesRead += byteLength;
		}
		return true;
	}

	public bool TryWriteToBuffer(Span<byte> buffer, out int bytesWritten)
	{
		bytesWritten = 0;
		if (buffer.Length < GetByteLength())
		{
			return false;
		}
		byte? sequenceCount = SequenceCount;
		if (sequenceCount.HasValue)
		{
			byte valueOrDefault = sequenceCount.GetValueOrDefault();
			buffer[0] = CommandId;
			buffer[1] = Flags_Client;
			buffer[2] = valueOrDefault;
			bytesWritten += 3;
			if (!EncodeLEB128(buffer.Slice(bytesWritten), DataLength, out var byteLength))
			{
				return false;
			}
			bytesWritten += byteLength;
			if ((Flags & XboxCommandFlags.ChunkPacket) != XboxCommandFlags.None)
			{
				if (!EncodeLEB128(buffer.Slice(bytesWritten), ChunkIndex, out byteLength))
				{
					return false;
				}
				bytesWritten += byteLength;
			}
			return true;
		}
		return false;
	}

	public int GetByteLength()
	{
		int num = 3;
		Span<byte> buffer = stackalloc byte[4];
		EncodeLEB128(buffer, DataLength, out var byteLength);
		num += byteLength;
		if ((Flags & XboxCommandFlags.ChunkPacket) != XboxCommandFlags.None)
		{
			EncodeLEB128(buffer, ChunkIndex, out byteLength);
			num += byteLength;
		}
		return num;
	}

	private static bool DecodeLEB128(ReadOnlySpan<byte> data, out int result, out int byteLength)
	{
		byteLength = 0;
		result = 0;
		if (data.IsEmpty)
		{
			return false;
		}
		byte b;
		do
		{
			b = data[byteLength];
			result |= (b & 0x7F) << byteLength * 7;
			byteLength++;
		}
		while ((b & 0x80) != 0 && byteLength < 4);
		if ((b & 0x80) != 0)
		{
			byteLength = 0;
			result = 0;
			return false;
		}
		return true;
	}

	private static bool EncodeLEB128(Span<byte> buffer, int value, out int byteLength)
	{
		byteLength = 0;
		if (buffer.IsEmpty)
		{
			return false;
		}
		do
		{
			byte b = (byte)(value & 0x7F);
			if (value > 127)
			{
				b |= 0x80;
				value >>= 7;
			}
			buffer[byteLength] = b;
			byteLength++;
		}
		while (value > 127 && byteLength < 4);
		if (value > 127)
		{
			return false;
		}
		return true;
	}
}
