namespace RB4InstrumentMapper.Core.Parsing;

internal static class XboxAuthentication
{
	public struct Success
	{
		public byte subcommand;

		public byte unknown;
	}

	public const byte CommandId = 6;

	public static XboxMessage<Success> SuccessMessage => new XboxMessage<Success>
	{
		CommandId = 6,
		Flags = XboxCommandFlags.SystemCommand,
		Data = new Success
		{
			subcommand = 1,
			unknown = 0
		}
	};
}
