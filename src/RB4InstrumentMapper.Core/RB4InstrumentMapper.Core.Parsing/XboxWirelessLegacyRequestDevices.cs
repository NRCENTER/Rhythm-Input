namespace RB4InstrumentMapper.Core.Parsing;

internal static class XboxWirelessLegacyRequestDevices
{
	public const byte CommandId = 36;

	public static XboxMessage RequestDevices => new XboxMessage
	{
		CommandId = 36,
		Flags = XboxCommandFlags.None
	};
}
