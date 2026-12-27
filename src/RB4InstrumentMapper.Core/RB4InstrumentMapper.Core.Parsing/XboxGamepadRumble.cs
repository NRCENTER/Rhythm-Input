using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxGamepadRumble
{
	public enum Flags : byte
	{
		RightRumble = 1,
		LeftRumble = 2,
		RightTrigger = 4,
		LeftTrigger = 8
	}

	public const byte CommandId = 9;

	private byte unknown;

	private Flags flags;

	public byte leftTrigger;

	public byte rightTrigger;

	public byte leftRumble;

	public byte rightRumble;

	public byte duration;

	public byte delay;

	public byte repeat;

	public static XboxMessage<XboxGamepadRumble> Create(byte left, byte right)
	{
		return new XboxMessage<XboxGamepadRumble>
		{
			CommandId = 9,
			Flags = XboxCommandFlags.None,
			Data = new XboxGamepadRumble
			{
				flags = (Flags)3,
				leftRumble = left,
				rightRumble = right,
				duration = byte.MaxValue,
				repeat = 235
			}
		};
	}
}
