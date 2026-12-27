using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxRiffmasterInput
{
	public const byte CommandId = 32;

	public XboxGuitarInput Base;

	public short JoystickX;

	public short JoystickY;

	private byte systemButtons;

	public bool ShareButton => (systemButtons & 1) != 0;

	public bool JoystickClick
	{
		get
		{
			if ((Base.Buttons & 0x4000) != 0)
			{
				return !Base.LowerFretsPressed;
			}
			return false;
		}
	}
}
