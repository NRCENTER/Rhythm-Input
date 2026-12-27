using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxGamepadInput
{
	public const byte CommandId = 32;

	public const ushort TriggerMax = 1023;

	public ushort Buttons;

	public ushort LeftTrigger;

	public ushort RightTrigger;

	public short LeftStickX;

	public short LeftStickY;

	public short RightStickX;

	public short RightStickY;

	public bool A => (Buttons & 0x10) != 0;

	public bool B => (Buttons & 0x20) != 0;

	public bool X => (Buttons & 0x40) != 0;

	public bool Y => (Buttons & 0x80) != 0;

	public bool DpadUp => (Buttons & 0x100) != 0;

	public bool DpadDown => (Buttons & 0x200) != 0;

	public bool DpadLeft => (Buttons & 0x400) != 0;

	public bool DpadRight => (Buttons & 0x800) != 0;

	public bool LeftBumper => (Buttons & 0x1000) != 0;

	public bool RightBumper => (Buttons & 0x2000) != 0;

	public bool LeftStickPress => (Buttons & 0x4000) != 0;

	public bool RightStickPress => (Buttons & 0x8000) != 0;

	public bool Menu => (Buttons & 4) != 0;

	public bool Options => (Buttons & 8) != 0;
}
