using System;

namespace RB4InstrumentMapper.Core.Parsing;

[Flags]
internal enum XboxGuitarButton : ushort
{
	StrumUp = 0x100,
	StrumDown = 0x200,
	GreenFret = 0x10,
	RedFret = 0x20,
	YellowFret = 0x80,
	BlueFret = 0x40,
	OrangeFret = 0x1000,
	LowerFretFlag = 0x4000
}
