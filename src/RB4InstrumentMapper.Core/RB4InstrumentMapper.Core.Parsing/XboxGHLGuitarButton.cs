using System;

namespace RB4InstrumentMapper.Core.Parsing;

[Flags]
internal enum XboxGHLGuitarButton : ushort
{
	White1 = 1,
	Black1 = 2,
	Black2 = 4,
	Black3 = 8,
	White2 = 0x10,
	White3 = 0x20,
	Select = 0x100,
	Start = 0x200,
	GHTV = 0x400
}
