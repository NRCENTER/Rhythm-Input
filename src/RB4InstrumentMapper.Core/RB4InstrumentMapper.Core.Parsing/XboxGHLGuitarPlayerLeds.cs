using System;

namespace RB4InstrumentMapper.Core.Parsing;

[Flags]
internal enum XboxGHLGuitarPlayerLeds : byte
{
	None = 0,
	Led1 = 1,
	Led2 = 2,
	Led3 = 4,
	Led4 = 8,
	All = 0xF,
	Player1 = 1,
	Player2 = 2,
	Player3 = 4,
	Player4 = 8,
	Player5 = 3,
	Player6 = 5,
	Player7 = 9,
	Player8 = 6,
	Player9 = 0xA,
	Player10 = 0xC,
	Player11 = 7,
	Player12 = 0xB,
	Player13 = 0xD,
	Player14 = 0xE,
	Player15 = 0xF,
	Player16 = 0xF
}
