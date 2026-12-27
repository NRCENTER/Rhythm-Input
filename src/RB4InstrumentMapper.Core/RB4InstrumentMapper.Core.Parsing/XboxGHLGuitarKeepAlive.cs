using System;
using System.Threading;

namespace RB4InstrumentMapper.Core.Parsing;

internal class XboxGHLGuitarKeepAlive : IDisposable
{
	public const byte SubCommand = 2;

	public const int SendPeriodMilliseconds = 8000;

	private readonly IBackendClient client;

	private readonly Timer sendTimer;

	public XboxGHLGuitarKeepAlive(IBackendClient client)
	{
		this.client = client;
		sendTimer = new Timer(SendKeepAlive, null, 0, 8000);
	}

	~XboxGHLGuitarKeepAlive()
	{
		Dispose(disposing: false);
	}

	private unsafe static XboxMessage<XboxGHLGuitarOutput> CreateMessage()
	{
		XboxGHLGuitarOutput data = new XboxGHLGuitarOutput
		{
			SubCommand = 2
		};
		data.Data[0] = 8;
		data.Data[1] = 10;
		return new XboxMessage<XboxGHLGuitarOutput>
		{
			CommandId = 34,
			Flags = XboxCommandFlags.None,
			Data = data
		};
	}

	private void SendKeepAlive(object _)
	{
		client.SendMessage<XboxGHLGuitarOutput>(CreateMessage());
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}

	private void Dispose(bool disposing)
	{
		if (disposing)
		{
			sendTimer.Dispose();
		}
	}
}
