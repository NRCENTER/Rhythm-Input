using System;

namespace RB4InstrumentMapper.Core.Parsing;

internal class XboxChunkBuffer
{
	public byte[] Buffer { get; private set; }

	public int BytesUsed { get; private set; }

	public int BytesRemaining
	{
		get
		{
			if (Buffer == null)
			{
				return 0;
			}
			return Buffer.Length - BytesUsed;
		}
	}

	public XboxResult ProcessChunk(ref XboxCommandHeader header, ref ReadOnlySpan<byte> chunkData)
	{
		int num = header.ChunkIndex;
		if (num <= 0)
		{
			if (num != 0)
			{
				return XboxResult.InvalidMessage;
			}
			return XboxResult.Success;
		}
		if (Buffer == null || (header.Flags & XboxCommandFlags.ChunkStart) != XboxCommandFlags.None)
		{
			if ((header.Flags & XboxCommandFlags.ChunkStart) == 0)
			{
				return XboxResult.InvalidMessage;
			}
			Buffer = new byte[num];
			num = 0;
			BytesUsed = 0;
		}
		if (num != BytesUsed)
		{
			return XboxResult.InvalidMessage;
		}
		if (num >= Buffer.Length)
		{
			if (num > Buffer.Length)
			{
				return XboxResult.InvalidMessage;
			}
			if (chunkData.Length != 0)
			{
				return XboxResult.InvalidMessage;
			}
			chunkData = Buffer;
			Buffer = null;
			BytesUsed = 0;
			header.DataLength = chunkData.Length;
			header.Flags &= ~(XboxCommandFlags.ChunkStart | XboxCommandFlags.ChunkPacket);
			return XboxResult.Success;
		}
		if (num + chunkData.Length > Buffer.Length)
		{
			return XboxResult.InvalidMessage;
		}
		chunkData.CopyTo(Buffer.AsSpan(num, chunkData.Length));
		BytesUsed = num + chunkData.Length;
		return XboxResult.Pending;
	}
}
