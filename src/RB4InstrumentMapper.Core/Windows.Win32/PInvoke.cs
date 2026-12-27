using System;
using System.CodeDom.Compiler;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;

namespace Windows.Win32;

[GeneratedCode("Microsoft.Windows.CsWin32", "0.3.183+73e6125f79.RR")]
internal static class PInvoke
{
	internal const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 2u;

	internal const uint INFINITE = uint.MaxValue;

	[DllImport("KERNEL32.dll", ExactSpelling = true, SetLastError = true)]
	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	internal static extern Windows.Win32.Foundation.BOOL CloseHandle(Windows.Win32.Foundation.HANDLE hObject);

	internal unsafe static SafeFileHandle CreateWaitableTimerEx(Windows.Win32.Security.SECURITY_ATTRIBUTES? lpTimerAttributes, string lpTimerName, uint dwFlags, uint dwDesiredAccess)
	{
		fixed (char* ptr = lpTimerName)
		{
			Windows.Win32.Security.SECURITY_ATTRIBUTES valueOrDefault = lpTimerAttributes.GetValueOrDefault();
			return new SafeFileHandle(CreateWaitableTimerEx(lpTimerAttributes.HasValue ? (&valueOrDefault) : null, ptr, dwFlags, dwDesiredAccess), ownsHandle: true);
		}
	}

	[DllImport("KERNEL32.dll", EntryPoint = "CreateWaitableTimerExW", ExactSpelling = true, SetLastError = true)]
	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	internal unsafe static extern Windows.Win32.Foundation.HANDLE CreateWaitableTimerEx([Optional] Windows.Win32.Security.SECURITY_ATTRIBUTES* lpTimerAttributes, Windows.Win32.Foundation.PCWSTR lpTimerName, uint dwFlags, uint dwDesiredAccess);

	internal unsafe static Windows.Win32.Foundation.BOOL SetWaitableTimer(SafeHandle hTimer, in long lpDueTime, int lPeriod, PTIMERAPCROUTINE pfnCompletionRoutine, void* lpArgToCompletionRoutine, Windows.Win32.Foundation.BOOL fResume)
	{
		bool success = false;
		try
		{
			fixed (long* lpDueTime2 = &lpDueTime)
			{
				if (hTimer != null)
				{
					hTimer.DangerousAddRef(ref success);
					Windows.Win32.Foundation.HANDLE hTimer2 = (Windows.Win32.Foundation.HANDLE)hTimer.DangerousGetHandle();
					return SetWaitableTimer(hTimer2, lpDueTime2, lPeriod, pfnCompletionRoutine, lpArgToCompletionRoutine, fResume);
				}
				throw new ArgumentNullException("hTimer");
			}
		}
		finally
		{
			if (success)
			{
				hTimer.DangerousRelease();
			}
		}
	}

	[DllImport("KERNEL32.dll", ExactSpelling = true, SetLastError = true)]
	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	internal unsafe static extern Windows.Win32.Foundation.BOOL SetWaitableTimer(Windows.Win32.Foundation.HANDLE hTimer, long* lpDueTime, int lPeriod, [MarshalAs(UnmanagedType.FunctionPtr)] PTIMERAPCROUTINE pfnCompletionRoutine, [Optional] void* lpArgToCompletionRoutine, Windows.Win32.Foundation.BOOL fResume);

	internal static WAIT_EVENT WaitForSingleObject(SafeHandle hHandle, uint dwMilliseconds)
	{
		bool success = false;
		try
		{
			if (hHandle != null)
			{
				hHandle.DangerousAddRef(ref success);
				Windows.Win32.Foundation.HANDLE hHandle2 = (Windows.Win32.Foundation.HANDLE)hHandle.DangerousGetHandle();
				return WaitForSingleObject(hHandle2, dwMilliseconds);
			}
			throw new ArgumentNullException("hHandle");
		}
		finally
		{
			if (success)
			{
				hHandle.DangerousRelease();
			}
		}
	}

	[DllImport("KERNEL32.dll", ExactSpelling = true, SetLastError = true)]
	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	internal static extern WAIT_EVENT WaitForSingleObject(Windows.Win32.Foundation.HANDLE hHandle, uint dwMilliseconds);
}
