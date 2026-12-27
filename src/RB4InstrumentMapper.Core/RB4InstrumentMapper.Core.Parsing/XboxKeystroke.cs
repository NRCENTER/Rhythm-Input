using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxKeystroke
{
	public const byte CommandId = 7;

	public XboxKeystrokeFlags Flags;

	public XboxKeyCode Keycode;

	public bool Pressed => (Flags & XboxKeystrokeFlags.Pressed) != 0;
}
