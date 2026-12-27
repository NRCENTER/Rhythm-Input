using System;
using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

internal static class XboxProtocolControl
{
	[StructLayout(LayoutKind.Sequential, Pack = 1)]
	public struct Acknowledge
	{
		public const byte ControlCodeId = 0;

		public byte ControlCode;

		public byte RefMessageType;

		public byte RefFlags_Expansion;

		public uint BytesReceived;

		public uint RemainingBuffer;

		public XboxCommandFlags RefFlags
		{
			get
			{
				return (XboxCommandFlags)(RefFlags_Expansion & 0x20);
			}
			set
			{
				RefFlags_Expansion = (byte)((uint)(value & XboxCommandFlags.SystemCommand) | (uint)RefExpansion);
			}
		}

		public byte RefExpansion
		{
			get
			{
				return (byte)(RefFlags_Expansion & 7);
			}
			set
			{
				RefFlags_Expansion = (byte)((uint)RefFlags | (uint)(value & 7));
			}
		}
	}

	public const byte CommandId = 1;

	public static (XboxCommandHeader ackHeader, Acknowledge ack) MakeAck(XboxCommandHeader originalHeader)
	{
		XboxCommandHeader item = new XboxCommandHeader
		{
			CommandId = 1,
			Flags = XboxCommandFlags.SystemCommand,
			Client = originalHeader.Client,
			SequenceCount = originalHeader.SequenceCount
		};
		Acknowledge item2 = new Acknowledge
		{
			ControlCode = 0,
			RefMessageType = originalHeader.CommandId,
			RefFlags = originalHeader.Flags,
			RefExpansion = originalHeader.Client,
			BytesReceived = 0u,
			RemainingBuffer = 0u
		};
		return (ackHeader: item, ack: item2);
	}

	public static (XboxCommandHeader ackHeader, Acknowledge ack) MakeAck(XboxCommandHeader originalHeader, ReadOnlySpan<byte> messageBuffer)
	{
		(XboxCommandHeader ackHeader, Acknowledge ack) tuple = MakeAck(originalHeader);
		XboxCommandHeader item = tuple.ackHeader;
		Acknowledge item2 = tuple.ack;
		item2.BytesReceived = (uint)messageBuffer.Length;
		return (ackHeader: item, ack: item2);
	}

	public static (XboxCommandHeader ackHeader, Acknowledge ack) MakeAck(XboxCommandHeader originalHeader, XboxChunkBuffer chunkBuffer = null)
	{
		var (item, item2) = MakeAck(originalHeader);
		if (chunkBuffer?.Buffer != null)
		{
			item2.BytesReceived = (uint)chunkBuffer.BytesUsed;
			item2.RemainingBuffer = (ushort)chunkBuffer.BytesRemaining;
		}
		return (ackHeader: item, ack: item2);
	}
}
