using System;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal abstract class DeviceMapper : IDisposable
{
	protected readonly IBackendClient client;

	protected readonly bool mapGuideButton;

	internal Bindings bindings;

	protected bool disposed;

	public DeviceMapper(IBackendClient client)
	{
		this.client = client;
		mapGuideButton = client.MapGuideButton;
	}

	~DeviceMapper()
	{
		Dispose(disposing: false);
	}

	public virtual XboxResult HandleMessage(byte command, ReadOnlySpan<byte> data)
	{
		CheckDisposed();
		XboxResult xboxResult;
		if (bindings != null && command == ((this is GHLGuitarViGEmMapper) ? 33 : 32) && data.Length <= 256)
		{
			Span<byte> span = stackalloc byte[data.Length];
			bindings.Apply(data, span);
			xboxResult = OnMessageReceived(command, span);
		}
		else
		{
			xboxResult = OnMessageReceived(command, data);
		}
		if (this is ViGEmMapper && command == ((this is GHLGuitarViGEmMapper) ? 33 : 32) && xboxResult == XboxResult.Success)
		{
			Instruments.Report(this, data);
		}
		return xboxResult;
	}

	public virtual XboxResult HandleKeystroke(XboxKeystroke key)
	{
		CheckDisposed();
		if (key.Keycode == XboxKeyCode.LeftWindows && mapGuideButton)
		{
			MapGuideButton(key.Pressed);
		}
		return XboxResult.Success;
	}

	protected abstract XboxResult OnMessageReceived(byte command, ReadOnlySpan<byte> data);

	protected abstract void MapGuideButton(bool pressed);

	public abstract void ResetReport();

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}

	private void Dispose(bool disposing)
	{
		if (disposing)
		{
			DisposeManagedResources();
		}
		DisposeUnmanagedResources();
		disposed = true;
	}

	protected void CheckDisposed()
	{
		if (disposed)
		{
			throw new ObjectDisposedException("this");
		}
	}

	protected virtual void DisposeManagedResources()
	{
	}

	protected virtual void DisposeUnmanagedResources()
	{
	}
}
