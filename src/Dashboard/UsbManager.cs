using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using RB4InstrumentMapper.Core.Parsing;

internal sealed class UsbManager : DarkWindow
{
	internal const string SwitchDirection = "The change requested is from XBOX to WinUSB.";

	internal const string ApprovalQuestion = "Do you approve?";

	internal const string DriverChangeWarning = "DO NOT SHUTDOWN THIS PROGRAM WHILE DRIVER CHANGE IS ACTIVELY OCCURING!!!";

	private readonly ComboBox devices = new DarkCombo
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Left = 24,
		Top = 75,
		Width = 523
	};

	private readonly Label details = new Label
	{
		Left = 24,
		Top = 119,
		Width = 525,
		Height = 114
	};

	private readonly Button action = new AppButton
	{
		Left = 290,
		Top = 245,
		Width = 257,
		Height = 39
	};

	private readonly Button scan = new AppButton
	{
		Text = "Refresh",
		Left = 24,
		Top = 245,
		Width = 128,
		Height = 39
	};

	private bool working;

	public UsbManager()
	{
		Text = "Rhythm Input   /   USB adapters";
		Font = new Font("Segoe UI", 10f);
		base.FormBorderStyle = FormBorderStyle.FixedDialog;
		base.ClientSize = new Size(574, 309);
		base.MaximizeBox = (base.MinimizeBox = false);
		base.StartPosition = FormStartPosition.CenterScreen;
		base.Controls.Add(new Label
		{
			Text = "Guitar Hero Live and Mad Catz Wireless Legacy Game Controller Adapter only.\r\nThe RiffMaster and other Xbox receivers are excluded.",
			Left = 24,
			Top = 16,
			Width = 530,
			Height = 54
		});
		base.Controls.AddRange(new Control[4] { devices, details, action, scan });
		devices.SelectedIndexChanged += delegate
		{
			Describe();
		};
		scan.Click += delegate
		{
			RefreshList();
		};
		action.Click += async delegate
		{
			if (!(devices.SelectedItem is Adapter item) || working)
			{
				return;
			}
			working = true;
			ComboBox comboBox = devices;
			Button button = scan;
			bool flag2 = (action.Enabled = false);
			bool enabled = (button.Enabled = flag2);
			comboBox.Enabled = enabled;
			try
			{
				await Ask(this, item, delegate(string text)
				{
					action.Text = text;
				});
			}
			finally
			{
				working = false;
				if (!base.IsDisposed && !base.Disposing)
				{
					scan.Enabled = true;
					RefreshList();
				}
			}
		};
		base.FormClosing += delegate(object s, FormClosingEventArgs e)
		{
			if (working && BlockDriverChangeClose(e.CloseReason))
			{
				e.Cancel = true;
			}
		};
		RefreshList();
	}

	private void RefreshList()
	{
		string last = (devices.SelectedItem as Adapter)?.Id;
		devices.Items.Clear();
		ComboBox comboBox = devices;
		bool enabled = (action.Enabled = false);
		comboBox.Enabled = enabled;
		try
		{
			Adapter[] array = Adapter.Scan();
			if (array.Length == 0)
			{
				devices.Items.Add("No supported USB adapters connected");
				devices.SelectedIndex = 0;
				details.Text = "Connect an Xbox One Guitar Hero Live dongle or a Mad Catz Wireless Legacy Game Controller Adapter and click Refresh.\r\n\r\nNo driver changes are needed for a RiffMaster.";
				return;
			}
			ComboBox.ObjectCollection items = devices.Items;
			object[] items2 = array;
			items.AddRange(items2);
			devices.Enabled = true;
			devices.SelectedIndex = Math.Max(0, Array.FindIndex(array, (Adapter d) => d.Id == last));
		}
		catch (Exception ex)
		{
			details.Text = ex.Message;
		}
	}

	private void Describe()
	{
		Adapter adapter = devices.SelectedItem as Adapter;
		action.Enabled = adapter != null && adapter.State != Binding.Other;
		action.Text = ((adapter != null && adapter.State == Binding.WinUSB) ? "REVERT TO XBOX DRIVER" : "SWITCH TO WINUSB");
		if (adapter != null)
		{
			details.Text = "Device   " + adapter.Id + "\r\nDriver   " + adapter.Inf + "\r\n\r\n" + ((adapter.State == Binding.WinUSB) ? "Ready for Rhythm Input. Reverting lets Windows select the native driver." : ((adapter.State == Binding.Xbox) ? "This adapter needs WinUSB for mapping. Other games may lose direct access until you revert." : "Unsupported or incomplete driver assignment. Check Device Manager."));
		}
	}

	internal static string DriverPrompt(string id = null)
	{
		string text = ((id == null) ? "" : ("\n\n" + id));
		return "The change requested is from XBOX to WinUSB." + text + "\n\nNOTICE!!! : The driver stays on WinUSB after you close Rhythm Input. To switch back to the XBOX driver:\n\n- Open Rhythm Input\n- Select the Instrument\n- Click \"REVERT TO XBOX DRIVER\"";
	}

	internal static string Question(Adapter a)
	{
		return DriverPrompt(a.Id);
	}

	internal static bool BlockDriverChangeClose(CloseReason reason)
	{
		if (reason != CloseReason.WindowsShutDown)
		{
			return reason != CloseReason.TaskManagerClosing;
		}
		return false;
	}

	internal static async Task Ask(Form owner, Adapter item, Action<string> showProgress)
	{
		if (item.State == Binding.Other)
		{
			return;
		}
		Binding desired = ((item.State == Binding.WinUSB) ? Binding.Xbox : Binding.WinUSB);
		if (!Adapter.CanChange(item, item.Id, desired))
		{
			return;
		}
		if (desired == Binding.WinUSB)
		{
			string question = Question(item);
			if (!((!(owner is Dashboard dashboard)) ? (DarkPrompt.Show(owner, question, "Switch to WinUSB?", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2, "DO NOT SHUTDOWN THIS PROGRAM WHILE DRIVER CHANGE IS ACTIVELY OCCURING!!!", "Do you approve?") == DialogResult.Yes) : (await dashboard.AskDriverPermission("Switch to WinUSB?", question))))
			{
				return;
			}
		}
		if (!owner.IsDisposed && !owner.Disposing)
		{
			showProgress((desired == Binding.WinUSB) ? "Switching to WinUSB..." : "Reverting to XBOX...");
			await ChangeConfirmed(owner, item, desired);
		}
	}

	private static async Task ChangeConfirmed(Form owner, Adapter item, Binding desired)
	{
		bool pause = false;
		DriverChangeRecord record = null;
		try
		{
			if (Adapter.Current(item.Id) != item.State)
			{
				throw new Exception("The device or driver has changed. Reconnect the adapter and refresh.");
			}
			if (WinUsbBackend.Initialized)
			{
				pause = true;
				Task release = WinUsbBackend.PauseAdapter(item.Id);
				if (await Task.WhenAny(release, Task.Delay(2500)) != release)
				{
					throw new Exception("Adapter is still stopping. Driver change cancelled.");
				}
				await release;
			}
			if (owner.IsDisposed || owner.Disposing)
			{
				return;
			}
			record = DriverChangeRecord.Start(item.Id);
			int num;
			if (desired == Binding.WinUSB && LegacySession.Matches(item.Id))
			{
				num = await LegacySession.Bind(item.Id);
			}
			else if (desired == Binding.Xbox && LegacySession.Owns(item.Id))
			{
				num = await LegacySession.Revert(item.Id);
			}
			else
			{
				ProcessStartInfo startInfo = new ProcessStartInfo(Application.ExecutablePath, ((desired == Binding.WinUSB) ? "--bind-winusb " : "--restore-xbox ") + Adapter.Encode(item.Id))
				{
					UseShellExecute = true,
					Verb = "runas"
				};
				Process process = Process.Start(startInfo);
				try
				{
					await Task.Run(delegate
					{
						process.WaitForExit();
					});
					num = process.ExitCode;
				}
				finally
				{
					if (process != null)
					{
						((IDisposable)process).Dispose();
					}
				}
			}
			if (num != 0 || Adapter.Current(item.Id) != desired)
			{
				switch (num)
				{
				case 10:
					throw new Exception("The device or its driver changed. Refresh the list and try again.");
				case 12:
					throw new Exception("Another driver change is in progress.");
				default:
					throw new Exception("Windows did not confirm the requested driver. Reconnect the adapter, restart Windows if requested, then refresh. If it still fails, use Device Manager to restore the Xbox driver.");
				}
			}
			record.Complete();
			record.Dispose();
			record = null;
			foreach (var item2 in DriverChangeRecord.Pending())
			{
				if (string.Equals(item2.Id, item.Id, StringComparison.OrdinalIgnoreCase))
				{
					DriverChangeRecord.Dismiss(item2.Path);
				}
			}
			if (desired == Binding.WinUSB)
			{
				DarkPrompt.Show(owner, item.Name + " is now using WinUSB.\n\nSelect REVERT TO XBOX DRIVER to switch back.", "Driver verified");
			}
		}
		catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
		{
			record?.Complete();
			record?.Dispose();
			record = null;
			DarkPrompt.Show(owner, "Windows approval was cancelled. The driver was left unchanged.");
		}
		catch (Exception ex2)
		{
			DarkPrompt.Show(owner, ex2.Message, "USB adapter", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
		}
		finally
		{
			record?.Dispose();
			if (pause)
			{
				try
				{
					WinUsbBackend.ResumeAdapter();
				}
				catch
				{
					DarkPrompt.Show(owner, "Restart Rhythm Input to refresh the adapter list.");
				}
			}
		}
	}
}
