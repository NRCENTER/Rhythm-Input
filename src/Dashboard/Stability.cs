using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using RB4InstrumentMapper.Core.Parsing;

internal static class Stability
{
	internal static readonly string[] Modes = new string[4] { "All inputs", "Xbox GameInput only", "PlayStation HID only", "WinUSB only" };

	internal static int Mode;

	internal static bool Xbox
	{
		get
		{
			if (Mode != 0)
			{
				return Mode == 1;
			}
			return true;
		}
	}

	internal static bool PS
	{
		get
		{
			if (Mode != 0)
			{
				return Mode == 2;
			}
			return true;
		}
	}

	internal static bool Usb
	{
		get
		{
			if (Mode != 0)
			{
				return Mode == 3;
			}
			return true;
		}
	}

	internal static bool Configure()
	{
		DarkWindow f = new DarkWindow
		{
			Text = "Rhythm Input   /   Diagnostics",
			ClientSize = new Size(468, 221),
			StartPosition = FormStartPosition.CenterScreen,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			BackColor = Color.FromArgb(17, 23, 34),
			ForeColor = Color.White,
			Font = new Font("Segoe UI", 10f),
			AutoScaleMode = AutoScaleMode.None
		};
		try
		{
			Note("Input source for this session", 17, 23);
			ComboBox comboBox = Box(45);
			ComboBox.ObjectCollection items = comboBox.Items;
			object[] modes = Modes;
			items.AddRange(modes);
			comboBox.SelectedIndex = Mode;
			Note("Select a single input source to isolate it. Normal launches use all three. Set timing in Supported Devices.", 86, 60);
			AppButton appButton = new AppButton
			{
				Text = "Open logs",
				Left = 22,
				Top = 162,
				Width = 110,
				Height = 34,
				FlatStyle = FlatStyle.Flat
			};
			appButton.Click += delegate
			{
				try
				{
					Directory.CreateDirectory(CaptureLifetime.Folder);
					Process.Start("explorer.exe", "\"" + CaptureLifetime.Folder + "\"");
				}
				catch (Exception ex)
				{
					DarkPrompt.Show(ex.Message);
				}
			};
			AppButton appButton2 = new AppButton
			{
				Text = "Start",
				DialogResult = DialogResult.OK,
				Left = 336,
				Top = 162,
				Width = 110,
				Height = 34,
				BackColor = DarkWindow.DefaultAccent,
				FlatStyle = FlatStyle.Flat
			};
			f.Controls.AddRange(new Control[2] { appButton, appButton2 });
			f.AcceptButton = appButton2;
			if (f.ShowDialog() != DialogResult.OK)
			{
				return false;
			}
			Mode = comboBox.SelectedIndex;
			return true;
		}
		finally
		{
			if (f != null)
			{
				((IDisposable)f).Dispose();
			}
		}
		ComboBox Box(int top)
		{
			DarkCombo darkCombo = new DarkCombo
			{
				Left = 22,
				Top = top,
				Width = 424,
				DropDownStyle = ComboBoxStyle.DropDownList
			};
			f.Controls.Add(darkCombo);
			return darkCombo;
		}
		Label Note(string text, int top, int height)
		{
			Label label = new Label
			{
				Text = text,
				Left = 22,
				Top = top,
				Width = 428,
				Height = height
			};
			f.Controls.Add(label);
			return label;
		}
	}
}
