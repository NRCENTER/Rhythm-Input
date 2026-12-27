using RB4InstrumentMapper.Core.Mapping;

namespace RB4InstrumentMapper.Core;

public static class BackendSettings
{
	private static volatile uint _pollingFrequency = 60u;

	public static volatile DrumMapping DrumMode;

	public static volatile bool GuitarRpcS3;

	public static MappingMode MapperMode { get; set; } = MappingMode.NotSet;

	public static uint PollingFrequency
	{
		get
		{
			return _pollingFrequency;
		}
		set
		{
			_pollingFrequency = ClampPollingFrequency(value);
		}
	}

	public static bool UseAccurateDrumMappings
	{
		get
		{
			return DrumMode == DrumMapping.Hardware;
		}
		set
		{
			DrumMode = (value ? DrumMapping.Hardware : DrumMapping.Standard);
		}
	}

	public static bool LogPackets { get; set; } = false;

	public static uint ClampPollingFrequency(uint frequency)
	{
		if (frequency > 1000)
		{
			return 1000u;
		}
		if (frequency < 60)
		{
			return 60u;
		}
		return frequency;
	}
}
