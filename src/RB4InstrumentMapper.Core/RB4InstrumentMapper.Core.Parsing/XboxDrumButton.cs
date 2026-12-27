using System;

namespace RB4InstrumentMapper.Core.Parsing;

[Flags]
internal enum XboxDrumButton : ushort
{
	KickOne = 0x1000,
	KickTwo = 0x2000
}
