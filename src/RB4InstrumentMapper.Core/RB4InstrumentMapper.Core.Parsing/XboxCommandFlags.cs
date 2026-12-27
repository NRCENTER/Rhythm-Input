using System;

namespace RB4InstrumentMapper.Core.Parsing;

[Flags]
internal enum XboxCommandFlags : byte
{
	None = 0,
	NeedsAcknowledgement = 0x10,
	SystemCommand = 0x20,
	ChunkStart = 0x40,
	ChunkPacket = 0x80
}
