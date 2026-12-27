using System;

namespace RB4InstrumentMapper.Core.Parsing;

[Flags]
internal enum XboxGuitarFret : byte
{
	Green = 1,
	Red = 2,
	Yellow = 4,
	Blue = 8,
	Orange = 0x10
}
