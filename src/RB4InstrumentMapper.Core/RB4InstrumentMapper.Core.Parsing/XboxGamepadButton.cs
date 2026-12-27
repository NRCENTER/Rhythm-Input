using System;

namespace RB4InstrumentMapper.Core.Parsing;

[Flags]
internal enum XboxGamepadButton : ushort
{
	Sync = 1,
	Menu = 4,
	Options = 8,
	A = 0x10,
	B = 0x20,
	X = 0x40,
	Y = 0x80,
	DpadUp = 0x100,
	DpadDown = 0x200,
	DpadLeft = 0x400,
	DpadRight = 0x800,
	LeftBumper = 0x1000,
	RightBumper = 0x2000,
	LeftStickPress = 0x4000,
	RightStickPress = 0x8000
}
