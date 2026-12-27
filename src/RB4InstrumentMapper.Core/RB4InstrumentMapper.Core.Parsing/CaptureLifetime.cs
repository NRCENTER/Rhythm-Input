using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace RB4InstrumentMapper.Core.Parsing;

public static class CaptureLifetime
{
	// Application-owned files stay with the extracted app.

	public static readonly string DataFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RhythmInputData");

	public static readonly string Folder = Path.Combine(DataFolder, "Stability");

	private static readonly object fileLock = new object();

	private static readonly HashSet<string> active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private static readonly ManualResetEvent drained = new ManualResetEvent(initialState: true);

	private static volatile bool closing;

	public static bool UsesIsolatedData => true;

	public static bool Closing => closing;

	public static bool LoggingEnabled { get; set; }

	public static void Log(string text)
	{
		if (!LoggingEnabled)
		{
			return;
		}
		lock (fileLock)
		{
			try
			{
				Directory.CreateDirectory(Folder);
				string text2 = Path.Combine(Folder, "capture.log");
				if (File.Exists(text2) && new FileInfo(text2).Length >= 524288)
				{
					File.Delete(text2 + ".old");
					File.Move(text2, text2 + ".old");
				}
				File.AppendAllText(text2, DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz") + "  " + text + Environment.NewLine);
			}
			catch (Exception)
			{
			}
		}
	}

	internal static bool Enter(string key)
	{
		lock (active)
		{
			if (closing || !active.Add(key))
			{
				return false;
			}
			drained.Reset();
			return true;
		}
	}

	internal static void Leave(string key)
	{
		lock (active)
		{
			if (active.Remove(key) && active.Count == 0)
			{
				drained.Set();
			}
		}
	}

	public static void CloseAdmission()
	{
		lock (active)
		{
			closing = true;
		}
	}

	public static bool Drain(int milliseconds)
	{
		return drained.WaitOne(milliseconds);
	}
}
