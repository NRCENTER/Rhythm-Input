using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

internal class XboxDescriptor
{
	[StructLayout(LayoutKind.Sequential, Pack = 1)]
	private struct Header
	{
		public ushort HeaderLength;

		private int unk1;

		private ulong unk2;

		public ushort DataLength;
	}

	[StructLayout(LayoutKind.Sequential, Pack = 1)]
	private struct Offsets
	{
		public ushort CustomCommands;

		public ushort FirmwareVersions;

		public ushort AudioFormats;

		public ushort InputCommands;

		public ushort OutputCommands;

		public ushort ClassNames;

		public ushort InterfaceGuids;

		public ushort HidDescriptor;

		private ushort unk1;

		private ushort unk2;

		private ushort unk3;
	}

	public const byte CommandId = 4;

	public static XboxMessage GetDescriptor => new XboxMessage
	{
		CommandId = 4,
		Flags = XboxCommandFlags.SystemCommand
	};

	public HashSet<byte> InputCommands { get; private set; }

	public HashSet<byte> OutputCommands { get; private set; }

	public HashSet<string> ClassNames { get; private set; }

	public HashSet<Guid> InterfaceGuids { get; private set; }

	public static bool Parse(ReadOnlySpan<byte> data, out XboxDescriptor descriptor)
	{
		descriptor = new XboxDescriptor();
		return descriptor.Parse(data);
	}

	private unsafe bool Parse(ReadOnlySpan<byte> data)
	{
		if (data.IsEmpty)
		{
			throw new ArgumentNullException("data");
		}
		if (!ParsingUtils.TryRead<ushort>(data, out var value))
		{
			return false;
		}
		if (value != sizeof(Header))
		{
			return false;
		}
		if (!ParsingUtils.TryRead<Header>(data, out var value2))
		{
			return false;
		}
		if (data.Length < value2.DataLength)
		{
			return false;
		}
		data = data.Slice(value2.HeaderLength);
		if (!ParsingUtils.TryRead<Offsets>(data, out var value3))
		{
			return false;
		}
		InputCommands = ParseUnique<byte>(data, value3.InputCommands, "InputCommands");
		OutputCommands = ParseUnique<byte>(data, value3.OutputCommands, "OutputCommands");
		ClassNames = ParseStrings(data, value3.ClassNames, "ClassNames");
		InterfaceGuids = ParseUnique<Guid>(data, value3.InterfaceGuids, "InterfaceGuids");
		return true;
	}

	private static bool VerifyOffset(ReadOnlySpan<byte> buffer, ushort offset, int elementSize, out byte count, string elementName)
	{
		if (offset == 0)
		{
			count = 0;
			return false;
		}
		if (buffer.Length <= offset)
		{
			count = 0;
			return false;
		}
		count = buffer[offset];
		if (count == 0)
		{
			return false;
		}
		if (elementSize == 0)
		{
			return true;
		}
		ReadOnlySpan<byte> readOnlySpan = buffer.Slice(offset);
		int num = elementSize * count;
		if (readOnlySpan.Length < num)
		{
			count = 0;
			return false;
		}
		return true;
	}

	private unsafe static HashSet<T> ParseUnique<T>(ReadOnlySpan<byte> buffer, ushort offset, string elementName) where T : unmanaged
	{
		if (!VerifyOffset(buffer, offset, sizeof(T), out var count, elementName) || count == 0)
		{
			return null;
		}
		buffer = buffer.Slice(offset + 1, count * sizeof(T));
		HashSet<T> hashSet = new HashSet<T>();
		ReadOnlySpan<T> readOnlySpan = MemoryMarshal.Cast<byte, T>(buffer);
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			T item = readOnlySpan[i];
			hashSet.Add(item);
		}
		return hashSet;
	}

	private unsafe static HashSet<string> ParseStrings(ReadOnlySpan<byte> buffer, ushort offset, string elementName)
	{
		if (!VerifyOffset(buffer, offset, 0, out var count, elementName) || count == 0)
		{
			return null;
		}
		HashSet<string> hashSet = new HashSet<string>();
		buffer = buffer.Slice(offset + 1);
		for (byte b = 0; b < count; b++)
		{
			if (!ParsingUtils.TryRead<ushort>(buffer, out var value))
			{
				hashSet.TrimExcess();
				break;
			}
			buffer = buffer.Slice(2);
			if (buffer.Length < value)
			{
				hashSet.TrimExcess();
				break;
			}
			fixed (byte* ptr = buffer)
			{
				sbyte* value2 = (sbyte*)ptr;
				string item = new string(value2, 0, value);
				hashSet.Add(item);
			}
			buffer = buffer.Slice(value);
		}
		return hashSet;
	}
}
