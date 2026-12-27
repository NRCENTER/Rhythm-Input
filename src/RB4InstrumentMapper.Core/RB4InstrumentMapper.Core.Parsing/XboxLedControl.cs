using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxLedControl
{
	public const byte CommandId = 10;

	private byte unknown;

	public XboxLedMode Mode;

	public byte Brightness;

	public static XboxMessage<XboxLedControl> EnableLed => new XboxMessage<XboxLedControl>
	{
		CommandId = 10,
		Flags = XboxCommandFlags.SystemCommand,
		Data = new XboxLedControl
		{
			Mode = XboxLedMode.On,
			Brightness = 20
		}
	};
}
