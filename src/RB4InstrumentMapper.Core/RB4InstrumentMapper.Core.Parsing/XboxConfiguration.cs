using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxConfiguration
{
	public const byte CommandId = 5;

	public XboxConfigurationCommand SubCommand;

	public static XboxMessage<XboxConfiguration> PowerOnDevice => new XboxMessage<XboxConfiguration>
	{
		CommandId = 5,
		Flags = XboxCommandFlags.SystemCommand,
		Data = new XboxConfiguration
		{
			SubCommand = XboxConfigurationCommand.PowerOn
		}
	};

	public static XboxMessage<XboxConfiguration> PowerOffDevice => new XboxMessage<XboxConfiguration>
	{
		CommandId = 5,
		Flags = XboxCommandFlags.SystemCommand,
		Data = new XboxConfiguration
		{
			SubCommand = XboxConfigurationCommand.PowerOff
		}
	};

	public static XboxMessage<XboxConfiguration> ResetDevice => new XboxMessage<XboxConfiguration>
	{
		CommandId = 5,
		Flags = XboxCommandFlags.SystemCommand,
		Data = new XboxConfiguration
		{
			SubCommand = XboxConfigurationCommand.Reset
		}
	};
}
[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxConfiguration<TSub> where TSub : unmanaged
{
	public XboxConfigurationCommand SubCommand;

	public TSub SubData;
}
