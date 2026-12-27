using System;
using System.Threading;

namespace RB4InstrumentMapper.Core.Parsing;

internal sealed class CaptureWorker : IDisposable
{
	private readonly object gate = new object();

	private readonly Action read;

	private readonly Action release;

	internal readonly ManualResetEvent Stop = new ManualResetEvent(initialState: false);

	private bool enabled;

	private bool running;

	private bool disposed;

	internal CaptureWorker(Action read, Action release)
	{
		this.read = read;
		this.release = release;
	}

	internal void Enable(bool value)
	{
		lock (gate)
		{
			if (!disposed && enabled != value)
			{
				enabled = value;
				if (!value)
				{
					Stop.Set();
				}
				else if (!running)
				{
					Start();
				}
			}
		}
	}

	private void Start()
	{
		Stop.Reset();
		running = true;
		Thread thread = new Thread(Run);
		thread.IsBackground = true;
		thread.Start();
	}

	private void Run()
	{
		try
		{
			read();
		}
		finally
		{
			bool flag;
			lock (gate)
			{
				running = false;
				flag = disposed;
				if (!disposed && enabled && Stop.WaitOne(0))
				{
					Start();
				}
			}
			if (flag)
			{
				Release();
			}
		}
	}

	public void Dispose()
	{
		lock (gate)
		{
			if (disposed)
			{
				return;
			}
			disposed = true;
			Stop.Set();
			if (running)
			{
				return;
			}
		}
		Release();
	}

	private void Release()
	{
		Stop.Dispose();
		release();
	}
}
