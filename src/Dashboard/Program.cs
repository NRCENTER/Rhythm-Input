using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using RB4InstrumentMapper.Core;
using RB4InstrumentMapper.Core.Mapping;
using RB4InstrumentMapper.Core.Parsing;

internal static class Program
{
	private const string adapter = "AB23300D4344A3E4D55F64DC9AA1899B42632465CAA52902561E1B818407ED1E";

	private const string inbox = "A2F282F02A49007BE0F4F8427F5AB742E209DA3BB8497387FC0AB71F1550700F";

	private const string installer = "89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A";

	public static string Root = AppDomain.CurrentDomain.BaseDirectory;

	public static string Version;

	private static FileStream guard;

	[DllImport("gameinput.dll")]
	private static extern int GameInputCreate(out IntPtr instance);

	private static string Hash(Stream stream)
	{
		using SHA256 sHA = SHA256.Create();
		return BitConverter.ToString(sHA.ComputeHash(stream)).Replace("-", "");
	}

	private static void CheckInput()
	{
		string text = Path.Combine(Environment.SystemDirectory, "GameInputInbox.dll");
		Version = FileVersionInfo.GetVersionInfo(text).FileVersion.Split(' ')[0];
		using (FileStream stream = File.OpenRead(text))
		{
			if (Hash(stream) != "A2F282F02A49007BE0F4F8427F5AB742E209DA3BB8497387FC0AB71F1550700F")
			{
				throw new Exception("Windows GameInput " + Version + " has not been verified for this adapter. Rhythm Input needs a compatibility update. No system files were changed.");
			}
		}
		string text2 = Path.Combine(Root, "gameinput.dll");
		if (!File.Exists(text2))
		{
			string text3 = Path.Combine(Root, Path.GetRandomFileName());
			try
			{
				using (Stream stream2 = Assembly.GetExecutingAssembly().GetManifestResourceStream("adapter"))
				{
					using FileStream fileStream = new FileStream(text3, FileMode.CreateNew, FileAccess.ReadWrite);
					stream2.CopyTo(fileStream);
					fileStream.Position = 0L;
					if (Hash(fileStream) != "AB23300D4344A3E4D55F64DC9AA1899B42632465CAA52902561E1B818407ED1E")
					{
						throw new Exception("Adapter backup validation failed.");
					}
				}
				try
				{
					File.Move(text3, text2);
				}
				catch (IOException) when (File.Exists(text2))
				{
				}
			}
			finally
			{
				File.Delete(text3);
			}
		}
		guard = File.OpenRead(text2);
		if (Hash(guard) != "AB23300D4344A3E4D55F64DC9AA1899B42632465CAA52902561E1B818407ED1E")
		{
			throw new Exception("Different local gameinput.dll detected. Extract Rhythm Input into a clean folder. The existing file was left untouched.");
		}
		IntPtr instance;
		int num = GameInputCreate(out instance);
		if (num != 0 || instance == IntPtr.Zero)
		{
			throw new Exception("GameInput initialization failed (0x" + num.ToString("X8") + ").");
		}
		try
		{
			long num2 = Marshal.ReadIntPtr(instance).ToInt64();
			bool flag = false;
			bool flag2 = false;
			using (Process process = Process.GetCurrentProcess())
			{
				foreach (ProcessModule module in process.Modules)
				{
					long num3 = num2 - module.BaseAddress.ToInt64();
					if (num3 >= 0 && num3 < module.ModuleMemorySize && string.Equals(module.FileName, text, StringComparison.OrdinalIgnoreCase))
					{
						flag = true;
					}
					if (string.Equals(module.FileName, text2, StringComparison.OrdinalIgnoreCase))
					{
						flag2 = true;
					}
				}
			}
			if (!flag || !flag2)
			{
				throw new Exception("Unexpected GameInput provider. Rhythm Input did not start mapping.");
			}
		}
		finally
		{
			Marshal.Release(instance);
		}
	}

	private static bool Connect()
	{
		bool flag = false;
		while (!ViGEmInstance.TryInitialize())
		{
			bool flag2;
			using (RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services\\ViGEmBus"))
			{
				flag2 = registryKey != null;
			}
			if (flag2 || flag)
			{
				if (DarkPrompt.Show("ViGEmBus is unavailable!\r\n\r\n\r\n1. Check that the driver is functioning properly\r\n2. Restart Windows\r\n\r\n\r\nAfter completing those steps, attempt to open Rhythm Input again! If the same message is displayed, consider reinstalling ViGEmBus!", "Rhythm Input", MessageBoxButtons.RetryCancel, MessageBoxIcon.Exclamation) != DialogResult.Retry)
				{
					return false;
				}
				continue;
			}
			if (DarkPrompt.Show("Rhythm Input uses ViGEmBus to pass your instruments inputs through to a virtual XBOX 360 controller. This allows your instruments to be recognized by a wide variety of programs. It is a necessary component for Rhythm Input to function...\r\n\r\nPermission to install ViGEmBus?", "Install ViGEmBus?", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
			{
				return false;
			}
			flag = true;
			string text = Path.Combine(Root, "ViGEmBusSetup.exe");
			using FileStream stream = File.OpenRead(text);
			if (Hash(stream) != "89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A")
			{
				throw new Exception("Installer verification failed. Extract the complete ZIP again.");
			}
			using Process process = Process.Start(new ProcessStartInfo(text)
			{
				UseShellExecute = true,
				Verb = "runas"
			});
			process.WaitForExit();
			if (process.ExitCode == 3010 || process.ExitCode == 1641)
			{
				throw new Exception("Restart Windows before reopening Rhythm Input.");
			}
			if (process.ExitCode != 0)
			{
				throw new Exception("Setup did not finish. Reopen Rhythm Input to retry.");
			}
		}
		return true;
	}

	[STAThread]
	private static int Main(string[] args)
	{
		Application.EnableVisualStyles();
		if (args.Length != 0 && args[0] == "--legacy-session")
		{
			return LegacySession.Run(args);
		}
		InstrumentTiming.Load();
		if (args.Length == 1 && args[0] == "--debug")
		{
			Application.Run(new Dashboard(minimized: false, preview: true));
			return 0;
		}
		if (args.Length == 2 && (args[0] == "--bind-winusb" || args[0] == "--restore-xbox"))
		{
			return Adapter.Apply(args[0], args[1]);
		}
		try
		{
			if (args.Length == 1 && args[0] == "--drivers")
			{
				Application.Run(new UsbManager());
				return 0;
			}
			if (Array.IndexOf(args, "--diagnostics") >= 0 && !Stability.Configure())
			{
				return 0;
			}
			CaptureLifetime.LoggingEnabled = true;
			CaptureLifetime.Log("Start " + Stability.Modes[Stability.Mode] + " per-instrument timing");
			if (Stability.Xbox)
			{
				CheckInput();
			}
			if (!Connect())
			{
				return 2;
			}
			BackendSettings.MapperMode = MappingMode.ViGEmBus;
			if (Stability.Xbox && !GameInputBackend.Initialize())
			{
				throw new Exception("GameInput device registration failed.");
			}
			if (Stability.Usb && !WinUsbBackend.Initialize())
			{
				throw new Exception("WinUSB initialization failed.");
			}
			if (Stability.Usb)
			{
				WinUsbBackend.StartCapture();
			}
			if (Stability.Xbox)
			{
				GameInputBackend.StartCapture();
			}
			Application.Run(new Dashboard(args.Length != 0 && args[0] == "--minimized"));
			return 0;
		}
		catch (Exception ex)
		{
			DarkPrompt.Show(ex.Message, "Rhythm Input", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
			return 3;
		}
		finally
		{
			CaptureLifetime.CloseAdmission();
			if (!Task.Run(delegate
			{
				try
				{
					if (Stability.Xbox)
					{
						GameInputBackend.StopCapture();
						GameInputBackend.Uninitialize();
					}
					if (Stability.Usb)
					{
						WinUsbBackend.StopCapture();
						WinUsbBackend.Uninitialize();
					}
					if (!CaptureLifetime.Drain(1800))
					{
						CaptureLifetime.Log("Timeout draining readers. Deferring native cleanup to process exit.");
					}
					else
					{
						ViGEmInstance.Dispose();
						guard?.Dispose();
						CaptureLifetime.Log("Shutdown complete");
					}
				}
				catch (Exception ex2)
				{
					CaptureLifetime.Log("Shutdown " + ex2.GetType().Name);
				}
			}).Wait(2500))
			{
				CaptureLifetime.Log("Shutdown exceeded 2500 ms");
			}
			LegacySession.EndAll();
		}
	}
}
