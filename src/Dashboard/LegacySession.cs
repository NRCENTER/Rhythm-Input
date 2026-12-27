using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class LegacySession : IDisposable
{
	private static readonly Dictionary<string, LegacySession> sessions = new Dictionary<string, LegacySession>(StringComparer.OrdinalIgnoreCase);

	private const string Prefix = "Local\\Rhythm Input.Legacy.";

	private readonly string nonce = Guid.NewGuid().ToString("N");

	private readonly EventWaitHandle ready;

	private readonly EventWaitHandle release;

	private readonly EventWaitHandle stop;

	private Process helper;

	private LegacySession()
	{
		ready = new EventWaitHandle(initialState: false, EventResetMode.ManualReset, "Local\\Rhythm Input.Legacy." + nonce + ".ready", out var createdNew);
		if (!createdNew)
		{
			throw new InvalidOperationException("Session already exists.");
		}
		release = new EventWaitHandle(initialState: false, EventResetMode.ManualReset, "Local\\Rhythm Input.Legacy." + nonce + ".release", out createdNew);
		if (!createdNew)
		{
			throw new InvalidOperationException("Session already exists.");
		}
		stop = new EventWaitHandle(initialState: false, EventResetMode.ManualReset, "Local\\Rhythm Input.Legacy." + nonce + ".stop", out createdNew);
		if (!createdNew)
		{
			throw new InvalidOperationException("Session already exists.");
		}
	}

	public static bool Matches(string id)
	{
		if (id != null && (id.StartsWith("USB\\VID_0738&PID_4164\\", StringComparison.OrdinalIgnoreCase) || id.StartsWith("USB\\VID_1430&PID_079B\\", StringComparison.OrdinalIgnoreCase)))
		{
			return Adapter.Model(id) != null;
		}
		return false;
	}

	public static async Task<int> Bind(string id)
	{
		if (!Matches(id))
		{
			return 10;
		}
		if (sessions.TryGetValue(id, out var value))
		{
			if (!value.helper.HasExited)
			{
				return 12;
			}
			sessions.Remove(id);
			value.Dispose();
		}
		LegacySession session = new LegacySession();
		bool registered = false;
		try
		{
			using (Process process = Process.GetCurrentProcess())
			{
				string arguments = "--legacy-session " + Adapter.Encode(id) + " " + process.Id + " " + process.StartTime.ToUniversalTime().Ticks + " " + session.nonce;
				session.helper = Process.Start(new ProcessStartInfo(Application.ExecutablePath, arguments)
				{
					UseShellExecute = true,
					Verb = "runas",
					WindowStyle = ProcessWindowStyle.Hidden
				});
			}
			int num = await Task.Run(() => session.WaitReady());
			if (num != 0)
			{
				return num;
			}
			if (Adapter.Current(id) != Binding.WinUSB)
			{
				return 13;
			}
			sessions.Add(id, session);
			registered = true;
			return 0;
		}
		finally
		{
			if (!registered)
			{
				session.stop.Set();
				session.Dispose();
			}
		}
	}

	private int WaitReady()
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		while (stopwatch.ElapsedMilliseconds < 45000)
		{
			if (ready.WaitOne(100))
			{
				if (!helper.HasExited)
				{
					return 0;
				}
				return 13;
			}
			if (helper.HasExited)
			{
				if (helper.ExitCode != 0)
				{
					return helper.ExitCode;
				}
				return 13;
			}
		}
		return 13;
	}

	public static bool Owns(string id)
	{
		return sessions.ContainsKey(id);
	}

	public static async Task<int> Revert(string id)
	{
		if (!sessions.TryGetValue(id, out var session))
		{
			return 10;
		}
		session.release.Set();
		if (!(await Task.Run(() => session.helper.WaitForExit(30000))))
		{
			return 13;
		}
		int exitCode = session.helper.ExitCode;
		sessions.Remove(id);
		session.Dispose();
		return exitCode;
	}

	public static void EndAll()
	{
		foreach (LegacySession value in sessions.Values)
		{
			value.stop.Set();
			value.Dispose();
		}
		sessions.Clear();
	}

	public void Dispose()
	{
		ready.Dispose();
		release.Dispose();
		stop.Dispose();
		helper?.Dispose();
	}

	public static int Run(string[] args)
	{
		string id = null;
		try
		{
			if (args.Length != 5 || !int.TryParse(args[2], out var result) || result <= 0 || !long.TryParse(args[3], out var result2) || !Guid.TryParseExact(args[4], "N", out var result3))
			{
				return 10;
			}
			id = Encoding.Unicode.GetString(Convert.FromBase64String(args[1]));
			if (!Matches(id))
			{
				return 10;
			}
			string text = "Local\\Rhythm Input.Legacy." + result3.ToString("N");
			using Process process = Process.GetProcessById(result);
			using Process process2 = Process.GetCurrentProcess();
			using EventWaitHandle eventWaitHandle = EventWaitHandle.OpenExisting(text + ".ready");
			using EventWaitHandle eventWaitHandle2 = EventWaitHandle.OpenExisting(text + ".release");
			using EventWaitHandle eventWaitHandle3 = EventWaitHandle.OpenExisting(text + ".stop");
			if (process.Id == process2.Id || process.Handle == IntPtr.Zero || process.SessionId != process2.SessionId || process.StartTime.ToUniversalTime().Ticks != result2 || !string.Equals(process.MainModule.FileName, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) || process.HasExited || eventWaitHandle3.WaitOne(0) || eventWaitHandle2.WaitOne(0))
			{
				return 10;
			}
			int num = Adapter.Apply("--bind-winusb", args[1]);
			if (num != 0)
			{
				return num;
			}
			eventWaitHandle.Set();
			WaitHandle[] waitHandles = new WaitHandle[2] { eventWaitHandle3, eventWaitHandle2 };
			while (!process.HasExited)
			{
				int num2 = WaitHandle.WaitAny(waitHandles, 300);
				if (num2 == 0)
				{
					return 0;
				}
				if (num2 == 1)
				{
					break;
				}
			}
			if (process.HasExited)
			{
				return 0;
			}
		}
		catch (Exception)
		{
			return 13;
		}
		try
		{
			for (int i = 0; i < 12; i++)
			{
				if (!Array.Exists(Adapter.Present(), (string x) => string.Equals(x, id, StringComparison.OrdinalIgnoreCase)))
				{
					Thread.Sleep(250);
					continue;
				}
				switch (Adapter.Current(id))
				{
				case Binding.Xbox:
					return 0;
				case Binding.Other:
					Thread.Sleep(250);
					continue;
				default:
					switch (Adapter.Apply("--restore-xbox", args[1]))
					{
					case 12:
						Thread.Sleep(250);
						continue;
					case 0:
						if (Adapter.Current(id) == Binding.Xbox)
						{
							return 0;
						}
						break;
					}
					break;
				}
				break;
			}
		}
		catch (Exception)
		{
		}
		DarkPrompt.Show("Rhythm Input could not verify restoration of the Xbox driver for the " + Adapter.Model(id) + ".\n\nReconnect the adapter and choose REVERT TO XBOX DRIVER in Rhythm Input.", "Driver restoration", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
		return 13;
	}
}
