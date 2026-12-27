namespace RB4InstrumentMapper.Core.Parsing;

internal static class XboxGHLGuitarSetPlayerLeds
{
	public const byte SubCommand = 1;

	public unsafe static XboxMessage<XboxGHLGuitarOutput> Create(XboxGHLGuitarPlayerLeds leds)
	{
		XboxGHLGuitarOutput data = new XboxGHLGuitarOutput
		{
			SubCommand = 1
		};
		data.Data[0] = 8;
		data.Data[1] = (byte)leds;
		return new XboxMessage<XboxGHLGuitarOutput>
		{
			CommandId = 34,
			Flags = XboxCommandFlags.None,
			Data = data
		};
	}
}
