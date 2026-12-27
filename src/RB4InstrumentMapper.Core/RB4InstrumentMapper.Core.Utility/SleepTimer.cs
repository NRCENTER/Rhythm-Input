using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;

namespace RB4InstrumentMapper.Core.Utility;

public class SleepTimer : IDisposable
{
	private SafeFileHandle _timerHandle;

	private long next;

	private uint previous;

	public SleepTimer()
	{
		_timerHandle = Windows.Win32.PInvoke.CreateWaitableTimerEx((Windows.Win32.Security.SECURITY_ATTRIBUTES?)null, (string)null, 2u, 1114114u);
		if (_timerHandle == null || _timerHandle.IsInvalid)
		{
			throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to create thread sleep timer");
		}
	}

	public void Dispose()
	{
		_timerHandle?.Dispose();
		_timerHandle = null;
	}

	public void WaitForPoll(uint frequency)
	{
		long timestamp = Stopwatch.GetTimestamp();
		long frequency2 = Stopwatch.Frequency;
		long num = frequency2 / frequency;
		if (previous != frequency || next == 0L || timestamp - next >= num)
		{
			next = timestamp;
		}
		previous = frequency;
		next += num;
		if (next > timestamp)
		{
			Sleep((double)(next - timestamp) / (double)frequency2);
		}
	}

	public unsafe void Sleep(double seconds)
	{
		if (_timerHandle == null || _timerHandle.IsInvalid)
		{
			throw new ObjectDisposedException("_timerHandle");
		}
		if (seconds < 0.0)
		{
			throw new ArgumentOutOfRangeException();
		}
		seconds -= Math.Min(1E-05, seconds * 0.05);
		if (!Windows.Win32.PInvoke.SetWaitableTimer(_timerHandle, -(long)(seconds * 1000.0 * 1000.0 * 10.0), 0, null, null, false))
		{
			throw new Win32Exception(Marshal.GetLastWin32Error());
		}
		if (Windows.Win32.PInvoke.WaitForSingleObject(_timerHandle, uint.MaxValue) != WAIT_EVENT.WAIT_OBJECT_0)
		{
			throw new Win32Exception(Marshal.GetLastWin32Error());
		}
	}
}
