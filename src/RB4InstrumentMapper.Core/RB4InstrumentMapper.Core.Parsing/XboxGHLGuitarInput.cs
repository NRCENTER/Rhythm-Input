using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Explicit, Pack = 1, Size = 27)]
internal struct XboxGHLGuitarInput
{
	public const byte CommandId = 33;

	public const byte StrumbarCenter = 128;

	[FieldOffset(0)]
	public XboxGHLGuitarButton Buttons;

	[FieldOffset(2)]
	public XboxGHLGuitarDpad Dpad;

	[FieldOffset(4)]
	public byte StrumBar;

	[FieldOffset(6)]
	public byte WhammyBar;

	[FieldOffset(19)]
	public byte Tilt;

	public bool Black1 => (Buttons & XboxGHLGuitarButton.Black1) != 0;

	public bool Black2 => (Buttons & XboxGHLGuitarButton.Black2) != 0;

	public bool Black3 => (Buttons & XboxGHLGuitarButton.Black3) != 0;

	public bool White1 => (Buttons & XboxGHLGuitarButton.White1) != 0;

	public bool White2 => (Buttons & XboxGHLGuitarButton.White2) != 0;

	public bool White3 => (Buttons & XboxGHLGuitarButton.White3) != 0;

	public bool HeroPower => (Buttons & XboxGHLGuitarButton.Select) != 0;

	public bool Pause => (Buttons & XboxGHLGuitarButton.Start) != 0;

	public bool GHTV => (Buttons & XboxGHLGuitarButton.GHTV) != 0;

	public bool DpadUp
	{
		get
		{
			if (Dpad != XboxGHLGuitarDpad.Up && Dpad != XboxGHLGuitarDpad.UpLeft)
			{
				return Dpad == XboxGHLGuitarDpad.UpRight;
			}
			return true;
		}
	}

	public bool DpadDown
	{
		get
		{
			if (Dpad != XboxGHLGuitarDpad.Down && Dpad != XboxGHLGuitarDpad.DownLeft)
			{
				return Dpad == XboxGHLGuitarDpad.DownRight;
			}
			return true;
		}
	}

	public bool DpadLeft
	{
		get
		{
			if (Dpad != XboxGHLGuitarDpad.Left && Dpad != XboxGHLGuitarDpad.UpLeft)
			{
				return Dpad == XboxGHLGuitarDpad.DownLeft;
			}
			return true;
		}
	}

	public bool DpadRight
	{
		get
		{
			if (Dpad != XboxGHLGuitarDpad.Right && Dpad != XboxGHLGuitarDpad.UpRight)
			{
				return Dpad == XboxGHLGuitarDpad.DownRight;
			}
			return true;
		}
	}

	public bool StrumUp => StrumBar < 128;

	public bool StrumDown => StrumBar > 128;
}
