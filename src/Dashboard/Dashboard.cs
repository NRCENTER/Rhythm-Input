using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using RB4InstrumentMapper.Core;
using RB4InstrumentMapper.Core.Mapping;
using RB4InstrumentMapper.Core.Parsing;

internal class Dashboard : DarkWindow
{
	internal sealed class DropMeter
	{
		private int? selected;

		private long baseline;

		private long previous;

		private bool measured;

		public string Text { get; private set; } = "";

		public void Update(int? id, long missed, bool available)
		{
			if (!id.HasValue || selected != id || missed < previous)
			{
				selected = id;
				baseline = missed;
				measured = false;
			}
			previous = missed;
			if (!id.HasValue)
			{
				Text = "";
				return;
			}
			measured |= available || missed > baseline;
			Text = "   /   " + (measured ? (missed - baseline).ToString() : "0") + " Drop(s)";
		}
	}

	internal sealed class RateField : TextBox
	{
		private readonly Dashboard owner;

		private readonly int index;

		private bool editing;

		internal int ModelIndex => index;

		internal RateField(Dashboard owner, int index)
		{
			this.owner = owner;
			this.index = index;
			base.AccessibleName = "App timing in Hz";
			base.BorderStyle = BorderStyle.None;
			base.TextAlign = HorizontalAlignment.Center;
			BackColor = DarkWindow.Field;
			ForeColor = DarkWindow.Ink;
			base.ReadOnly = true;
			ShortcutsEnabled = true;
			Restore();
		}

		private void Restore()
		{
			editing = false;
			base.ReadOnly = true;
			BackColor = DarkWindow.Field;
			ForeColor = DarkWindow.Ink;
			Text = owner.ReadRate(index) + " Hz";
			Select(0, 0);
		}

		internal void Choose(uint rate)
		{
			try
			{
				owner.WriteRate(index, rate);
			}
			catch (Exception ex)
			{
				Restore();
				DarkPrompt.Show(FindForm(), "Could not save the rate. " + ex.Message, "Rhythm Input", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
				return;
			}
			Restore();
		}

		internal void EditRate()
		{
			if (!editing)
			{
				editing = true;
				base.ReadOnly = false;
				BackColor = DarkWindow.Hover;
				Text = owner.ReadRate(index).ToString();
				Select(Text.Length, 0);
				Focus();
			}
		}

		protected override void OnDoubleClick(EventArgs e)
		{
			base.OnDoubleClick(e);
			EditRate();
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys key)
		{
			if (!editing && (key == Keys.F2 || key == Keys.Return))
			{
				EditRate();
				return true;
			}
			if (editing && key == Keys.Escape)
			{
				Restore();
				return true;
			}
			if (editing && key == Keys.Return)
			{
				if (ValidateRate())
				{
					Commit();
				}
				return true;
			}
			return base.ProcessCmdKey(ref msg, key);
		}

		private bool ValidateRate()
		{
			if (InstrumentTiming.Parse(Text, out var _))
			{
				return true;
			}
			DarkPrompt.Show(FindForm(), "Enter a whole number from 1 to 9,999 Hz.", "App timing", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			Select(Text.Length, 0);
			return false;
		}

		private void Commit()
		{
			if (editing && InstrumentTiming.Parse(Text, out var rate))
			{
				Choose(rate);
			}
		}

		protected override void OnValidating(CancelEventArgs e)
		{
			base.OnValidating(e);
			if (editing && !ValidateRate())
			{
				e.Cancel = true;
			}
		}

		protected override void OnValidated(EventArgs e)
		{
			base.OnValidated(e);
			Commit();
		}
	}

	private sealed class LayoutItem
	{
		public Rectangle Original;

		public Font BaseFont;

		public Font Scaled;

		public int ListWidth;

		public float Scale = 1f;
	}

	private enum Access
	{
		Off,
		Exclusive,
		Shared,
		Unavailable
	}

	private Color userAccent = DarkWindow.DefaultAccent;

	private readonly Timer watch = new Timer
	{
		Interval = 450
	};

	private readonly Timer periodic = new Timer
	{
		Interval = 2500
	};

	private bool scanHealthy;

	private long lastScan;

	private bool listening;

	private bool? lastReceiver;

	private bool? lastInterface;

	private readonly MenuCombo driverList = new MenuCombo
	{
		FitSelection = true,
		Visible = false,
		DropDownStyle = ComboBoxStyle.DropDownList,
		Left = 30,
		Top = 597,
		Width = 505
	};

	private Button driverAction;

	private readonly Button compatibleInstrumentsButton;

	private readonly int instrumentsButtonWidth;

	private const int RescanLeft = 306;

	private const int RescanWidth = 70;

	private const int InstrumentToolbarGap = 8;

	private const int InstrumentsLeft = 384;

	private const int HandButtonWidth = 31;

	private bool changingDriver;

	private bool busy;

	private bool wiredGuitar;

	private bool psService;

	private int? lastUsbSelection;

	private int scanFailures;

	private readonly Timer timer = new Timer
	{
		Interval = 40
	};

	private readonly MenuCombo list = new MenuCombo
	{
		FitSelection = true,
		DropDownStyle = ComboBoxStyle.DropDownList,
		Left = 30,
		Top = 90,
		Width = 269
	};

	private readonly Label noInstrumentField = new Label
	{
		Text = "No Instruments Connected!",
		Visible = false,
		AutoEllipsis = true,
		BorderStyle = BorderStyle.None,
		TextAlign = ContentAlignment.MiddleLeft,
		Padding = new Padding(3, 0, 0, 0)
	};

	private const int InstrumentSectionTop = 63;

	private const int InstrumentRowTop = 87;

	private const int DrumOptionsTop = 82;

	private readonly CheckBox drums = new DarkCheck
	{
		AutoSize = false,
		Left = 630,
		Top = 82,
		Width = 154,
		Height = 20,
		Text = "Hardware Accurate Mode",
		Font = new Font("Segoe UI", 11f, GraphicsUnit.Pixel)
	};

	private readonly CheckBox rpcDrums = new DarkCheck
	{
		AutoSize = false,
		Left = 630,
		Top = 103,
		Width = 154,
		Height = 20,
		Text = "RPCS3 Compatibility Mode",
		Font = new Font("Segoe UI", 11f, GraphicsUnit.Pixel)
	};

	private static Color ice = C(15660540);

	private static Color grey = C(10926285);

	private static Color mappingGreen = C(6088897);

	private static Color edge = C(3161939);

	private static readonly Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;

	private Instrument current;

	private string signature = "-";

	private const string NoInstrumentsLabel = "No Instruments Connected!";

	private readonly bool debugMode;

	private readonly ComboBox simAccess = new DarkCombo
	{
		Left = 380,
		Top = 90,
		Width = 146,
		DropDownWidth = 246,
		DropDownStyle = ComboBoxStyle.DropDownList,
		Visible = false
	};

	private int lastChoice = -1;

	private int heldKey = -1;

	private readonly Stopwatch clock = new Stopwatch();

	private string previewUsbName;

	private bool previewWinUsb;

	private Button previewUsbButton;

	private const string DoubleKickNotice = "NOTICE!!! : DOUBLE KICK IS UNSUPPORTED ON THIS ADAPTER.";

	private Panel compatibleInstrumentsCover;

	private Panel driverQuestion;

	private Action dismissDriverQuestion;

	private Panel driverRecovery;

	private string recoveryPath;

	private string recoveryId;

	private Binding recoveryState;

	private readonly DropMeter drops = new DropMeter();

	private int learning = -1;

	private int learnId;

	private int[] draft;

	private byte[] baseline;

	private bool learnReady;

	private bool singleRemap;

	private long nextInput;

	private readonly Panel profileRow = new Panel
	{
		Left = 30,
		Top = 121,
		Width = 503,
		Height = 50,
		Visible = false
	};

	private readonly MenuCombo profileNames = new MenuCombo
	{
		SuppressAutoSelect = true,
		Left = 0,
		Top = 21,
		Width = 165,
		DropDownStyle = ComboBoxStyle.DropDown,
		FlatStyle = FlatStyle.Standard,
		MaxLength = 16,
		BackColor = edge,
		ForeColor = ice,
		AccessibleName = "Profile"
	};

	private readonly Panel profileDisplay = new Panel
	{
		BackColor = edge
	};

	private readonly TextBox profileEditor = new TextBox
	{
		BackColor = edge,
		ForeColor = ice,
		BorderStyle = BorderStyle.None,
		MaxLength = 16,
		AccessibleName = "Profile name"
	};

	private readonly AppButton profileArrow = new AppButton
	{
		Text = "▼",
		HasDropdownArrow = true,
		TabStop = false,
		AccessibleName = "Show saved profiles"
	};

	private readonly Dictionary<string, ProfileStore> stores = new Dictionary<string, ProfileStore>();

	private ProfileStore store;

	private Bindings displayed;

	private Button deleteProfile;

	private const string builtInLabel = "USER";

	private string customUserLabel;

	internal static readonly uint[] Presets = new uint[22]
	{
		55u, 60u, 95u, 100u, 120u, 125u, 245u, 250u, 495u, 500u,
		595u, 600u, 695u, 700u, 745u, 750u, 795u, 800u, 995u, 1000u,
		7995u, 8000u
	};

	private readonly uint[] previewRates = new uint[7];

	private Bindings profile;

	private int[] targets;

	private readonly List<Button> actions = new List<Button>();

	private Button resetLayoutButton;

	private const int TileHeight = 42;

	private const int RemapHeight = 24;

	private const int RowPitch = 69;

	private const int ColumnGap = 2;

	private const int RowGap = 2;

	private const int RemapGap = 1;

	private float viewScale = 1f;

	private int viewX;

	private int viewY;

	private const int CanvasHeight = 584;

	private const int AdapterDivider = 528;

	private const int MappingBottomPadding = 14;

	private const int UsbFooterHeight = 54;

	private const int PsFooterHeight = 68;

	private int fittedHeight;

	private bool resizeReady;

	private bool fitting;

	private readonly Dictionary<Control, LayoutItem> layoutItems = new Dictionary<Control, LayoutItem>();

	private static readonly string[] models = new string[10] { "PDP RiffMaster (Xbox One / Series X|S)", "PDP RiffMaster (PS4 Mode)", "PDP RiffMaster (PS5 Mode)", "Mad Catz RB4 Stratocaster (Xbox One)", "PDP RB4 Jaguar (Xbox One)", "Mad Catz RB4 Drums (Xbox One)", "PDP RB4 Drums (Xbox One)", "Guitar Hero Live Guitar (Xbox One)", "Legacy Wireless Guitar (Xbox 360)", "Legacy Wireless Drums (Xbox 360)" };

	private static readonly string[] kinds = new string[10] { "RiffMaster", "PS RiffMaster", "PS RiffMaster", "Guitar", "Guitar", "Drums", "Drums", "Six fret", "Guitar", "Drums" };

	private readonly Dictionary<int, Bindings> working = new Dictionary<int, Bindings>();

	private const int InstrumentSlotLimit = 2560;

	private string activeSetup = "Default";

	private int[] defaultSetup;

	private ProfileStore setups;

	private const string fileHeader = "Rhythm Input Profile v1";

	private readonly Dictionary<int, int[]> customOrders = new Dictionary<int, int[]>();

	private readonly HashSet<int> leftySlots = new HashSet<int>();

	private AppButton righty;

	private AppButton lefty;

	private readonly CheckBox rpcGuitar = new DarkCheck
	{
		AutoSize = false,
		Left = 630,
		Top = 87,
		Width = 154,
		Height = 31,
		Text = "RPCS3 Compatibility Mode",
		Font = new Font("Segoe UI", 11f, GraphicsUnit.Pixel),
		Visible = false
	};

	private int[] tileOrder = Array.Empty<int>();

	private int orderSlot = -1;

	private int dragKey = -1;

	private int dropKey = -1;

	private int pressedTile = -1;

	private Rectangle tileThreshold;

	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private Button debugButton;

	private Button settingsButton;

	private bool waitingLayout;

	private bool showDebug = true;

	private bool toTray;

	private bool autoStart;

	private bool opening;

	private bool closing;

	private int startMode;

	private NotifyIcon tray;

	private ContextMenuStrip settingsMenu;

	private ContextMenuStrip trayMenu;

	private ToolStripMenuItem[] choices;

	private FormWindowState lastVisibleState = FormWindowState.Maximized;

	private readonly Dictionary<string, PsWireless> sessions = new Dictionary<string, PsWireless>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, Bindings> psProfiles = new Dictionary<string, Bindings>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, int> slots = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, string> errors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	private readonly HashSet<string> blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly HashSet<string> pages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private int nextSlot;

	private string selectedPs;

	private string[] receivers = Array.Empty<string>();

	private string psError;

	private Button psToggle;

	private Button psBack;

	private Button psOn;

	private Button psOff;

	private bool psPage;

	private Access access;

	private bool choosing;

	private readonly Dictionary<string, uint> psHz = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, string> psChecks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, long> retries = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private readonly Stopwatch retryClock = Stopwatch.StartNew();

	private long nextSimulation;

	private string AccentPath => Path.Combine(Path.GetDirectoryName(Preferences), "user-accent.txt");

	private int AfterInstruments => 384 + instrumentsButtonWidth + 8;

	private bool UsbAdapterPending
	{
		get
		{
			if (!debugMode)
			{
				if (current == null && !InPsIntro && !wiredGuitar && !psService && driverList.SelectedItem is Adapter adapter)
				{
					return adapter.State == Binding.Xbox;
				}
				return false;
			}
			if (previewUsbName != null)
			{
				return !previewWinUsb;
			}
			return false;
		}
	}

	internal string InputLabel
	{
		get
		{
			if (UsbAdapterPending)
			{
				return "XBOX";
			}
			if (InPsMapping || InPsIntro)
			{
				return "PlayStation Wireless HID";
			}
			if (debugMode && previewUsbName != null)
			{
				return "WinUSB";
			}
			if (current != null)
			{
				if (!debugMode)
				{
					return current.InputSource;
				}
				return "Windows GameInput";
			}
			if (driverList.SelectedItem is Adapter { State: Binding.WinUSB })
			{
				return "WinUSB";
			}
			if (psService || wiredGuitar)
			{
				return "USB Service Mode";
			}
			if (!debugMode && (!listening || !periodic.Enabled || !scanHealthy || (uint)(Environment.TickCount - (int)lastScan) >= 7500u))
			{
				return "PRESS SCAN";
			}
			return "SCANNING FOR INSTRUMENT";
		}
	}

	internal string IntervalLabel
	{
		get
		{
			if (current == null && !InPsIntro)
			{
				return null;
			}
			int num = Array.IndexOf(models, current?.Name);
			Instrument instrument = current;
			uint num2 = ((instrument != null) ? instrument.UsbHz : 0u);
			if (selectedPs != null && psHz.TryGetValue(selectedPs, out var value) && (InPsIntro || InPsMapping))
			{
				num2 = value;
			}
			if (num2 == 0)
			{
				num2 = InstrumentTiming.Default((num >= 0) ? num : 0);
			}
			return UsbInterval(num2);
		}
	}

	internal string OutputLabel
	{
		get
		{
			if (UsbAdapterPending)
			{
				return "DISABLED";
			}
			if (InPsMapping || InPsIntro)
			{
				if (access == Access.Unavailable)
				{
					return "Unavailable";
				}
				if (!mappingRequested)
				{
					return "DISABLED";
				}
				if (!debugMode && !sessions.ContainsKey(selectedPs))
				{
					return "DISABLED";
				}
				if (!debugMode && sessions[selectedPs].InstrumentId == 0)
				{
					return "Waiting for input";
				}
			}
			else if (current == null)
			{
				if (!psService && !wiredGuitar && previewUsbName == null)
				{
					return "N/A";
				}
				return "DISABLED";
			}
			return "Xbox 360 via ViGEmBus";
		}
	}

	private Rectangle CompatibilityBody
	{
		get
		{
			int top = Math.Max(0, Math.Min(base.ClientSize.Height - 1, ViewPoint(0, 118).Y));
			return Rectangle.FromLTRB(0, top, base.ClientSize.Width, base.ClientSize.Height);
		}
	}

	private int ColorCount
	{
		get
		{
			if (!(current.Kind == "Drums"))
			{
				if (!(current.Kind == "Six fret"))
				{
					return 10;
				}
				return 6;
			}
			return 7;
		}
	}

	private bool ShowLegacyDrumNotice
	{
		get
		{
			if (profile != null)
			{
				return current?.Name == "Legacy Wireless Drums (Xbox 360)";
			}
			return false;
		}
	}

	private Rectangle LastRemapBounds => RemapBounds(SlotRect(profile.Keys.Length - 1));

	private Rectangle LegacyDrumNoticeBounds
	{
		get
		{
			Rectangle lastRemapBounds = LastRemapBounds;
			return Rectangle.FromLTRB(lastRemapBounds.Right + 8, lastRemapBounds.Top, 784, lastRemapBounds.Bottom);
		}
	}

	private int MappingBottom
	{
		get
		{
			if (profile != null && current != null)
			{
				return LastRemapBounds.Bottom + 4;
			}
			return 528;
		}
	}

	private int LayoutHeight
	{
		get
		{
			if (current != null && profile != null)
			{
				return MappingBottom + (InPsMapping ? 68 : (driverList.Visible ? 54 : 14));
			}
			return 584;
		}
	}

	private bool FiveFretPage
	{
		get
		{
			if (profile != null && current != null)
			{
				return ColorCount == 10;
			}
			return false;
		}
	}

	private static string Preferences => Path.Combine(CaptureLifetime.Folder, "window.txt");

	private string SizeFile => Path.Combine(Path.GetDirectoryName(Preferences), debugMode ? "debug-size.txt" : "window-size.txt");

	private bool mappingRequested => access != Access.Off;

	private bool InPsMapping => current?.Kind == "PS RiffMaster";

	private bool InPsIntro
	{
		get
		{
			if (current == null)
			{
				return receivers.Length != 0;
			}
			return false;
		}
	}

	private static Color SetupColor(int[] data)
	{
		if (data[0] != 2)
		{
			return DarkWindow.DefaultAccent;
		}
		return C(data[13]);
	}

	internal static int[] WithAccent(int[] data, Color color)
	{
		DecodeSetup(data);
		int[] obj = ((data[0] == 1) ? data.Take(13).Concat(new int[1]).Concat(data.Skip(13))
			.ToArray() : ((int[])data.Clone()));
		obj[0] = 2;
		obj[13] = color.ToArgb() & 0xFFFFFF;
		return obj;
	}

	private Color UserColor()
	{
		try
		{
			if (setups.Exists("Default"))
			{
				int[] data = setups.Load("Default");
				DecodeSetup(data);
				return SetupColor(data);
			}
			if (!debugMode && File.Exists(AccentPath) && int.TryParse(File.ReadAllText(AccentPath), out var result) && (uint)result <= 16777215u)
			{
				return C(result);
			}
		}
		catch (Exception)
		{
		}
		return userAccent;
	}

	private void InitAccent()
	{
		SetAccent(userAccent = UserColor());
		WheelButton wheel = new WheelButton
		{
			Left = 218,
			Top = 20,
			Width = 30,
			Height = 30,
			AccessibleName = "Change profile accent color"
		};
		string seenPath = Path.Combine(Path.GetDirectoryName(AccentPath), "gem-clicked.txt");
		bool previewFirstUse = Environment.GetEnvironmentVariable("RHYTHM_INPUT_PREVIEW_GEM_HINT") == "1";
		Label hint = new Label
		{
			Text = "(Click The Gem!!!)",
			Left = wheel.Right + 5,
			Top = 19,
			Width = 130,
			Height = 30,
			TextAlign = ContentAlignment.MiddleLeft,
			ForeColor = ice,
			Visible = (previewFirstUse || !HasUsedGem())
		};
		wheel.Click += delegate
		{
			MarkGemClicked();
			ChooseAccent();
		};
		hint.Click += delegate
		{
			wheel.PerformClick();
		};
		wheel.AccessibleDescription = "Right-click to restore the default accent color for this profile.";
		wheel.MouseUp += delegate(object s, MouseEventArgs e)
		{
			if (e.Button != MouseButtons.Right || !wheel.ClientRectangle.Contains(e.Location))
			{
				return;
			}
			MarkGemClicked();
			try
			{
				SaveAccent(DarkWindow.DefaultAccent);
			}
			catch (Exception ex)
			{
				DarkPrompt.Show(this, ex.Message, "Cannot reset accent color");
			}
		};
		base.Controls.Add(wheel);
		base.Controls.Add(hint);
		bool HasUsedGem()
		{
			if (!File.Exists(seenPath))
			{
				return File.Exists(AccentPath);
			}
			return true;
		}
		void MarkGemClicked()
		{
			if (hint.Visible)
			{
				hint.Hide();
				if (!previewFirstUse)
				{
					try
					{
						Directory.CreateDirectory(Path.GetDirectoryName(seenPath));
						File.WriteAllText(seenPath, "clicked");
					}
					catch (Exception)
					{
					}
				}
			}
		}
	}

	private void SetAccent(Color color)
	{
		base.AccentColor = color;
		foreach (AppButton item in base.Controls.OfType<AppButton>().Concat(profileRow.Controls.OfType<AppButton>()))
		{
			if (item.UsesAccent)
			{
				item.BackColor = color;
			}
		}
		Invalidate(invalidateChildren: true);
	}

	internal void SaveAccent(Color color)
	{
		if (setups.Exists(activeSetup))
		{
			int[] values = WithAccent(setups.Load(activeSetup), color);
			setups.Save(activeSetup, values);
		}
		else if (activeSetup == "Default" && !debugMode)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(AccentPath));
			File.WriteAllText(AccentPath, (color.ToArgb() & 0xFFFFFF).ToString(CultureInfo.InvariantCulture));
		}
		if (activeSetup == "Default")
		{
			userAccent = color;
			if (defaultSetup != null)
			{
				defaultSetup = WithAccent(defaultSetup, color);
			}
		}
		SetAccent(color);
	}

	private void ChooseAccent()
	{
		Color accentColor = base.AccentColor;
		using AccentPicker accentPicker = new AccentPicker(accentColor, ProfileLabel(activeSetup), SetAccent);
		try
		{
			if (accentPicker.ShowDialog(this) == DialogResult.OK)
			{
				SaveAccent(accentPicker.Chosen);
			}
			else
			{
				SetAccent(accentColor);
			}
		}
		catch (Exception ex)
		{
			SetAccent(accentColor);
			DarkPrompt.Show(this, ex.Message, "Cannot save accent color");
		}
	}

	private void LogPresence(string[] ids)
	{
		if (Stability.Xbox)
		{
			bool flag = ids.Any((string id) => id.StartsWith("USB\\VID_0E6F&PID_0248\\", StringComparison.OrdinalIgnoreCase));
			bool flag2 = ids.Any((string id) => id.StartsWith("USB\\VID_0E6F&PID_0248&IG_00\\", StringComparison.OrdinalIgnoreCase));
			if (flag != lastReceiver || flag2 != lastInterface)
			{
				CaptureLifetime.Log($"Xbox RiffMaster USB snapshot receiver={flag} inputInterface={flag2}");
			}
			lastReceiver = flag;
			lastInterface = flag2;
		}
	}

	private void QueueScan()
	{
		if (listening && !base.IsDisposed && !base.Disposing)
		{
			watch.Stop();
			watch.Start();
		}
	}

	protected override void WndProc(ref Message m)
	{
		base.WndProc(ref m);
		if ((m.Msg == 537 && (m.WParam.ToInt64() == 7 || m.WParam.ToInt64() == 32768 || m.WParam.ToInt64() == 32772)) || (m.Msg == 536 && m.WParam.ToInt64() == 18))
		{
			QueueScan();
		}
	}

	private void DisplayAdapters(Adapter[] items)
	{
		if (debugMode || driverList.PopupOpen)
		{
			return;
		}
		Adapter[] array = items.Where((Adapter a) => a.State == Binding.Xbox || a.State == Binding.WinUSB).ToArray();
		if (!(from Adapter a in driverList.Items
			select a.Id + a.State).SequenceEqual(array.Select((Adapter a) => a.Id + a.State)))
		{
			string id = (driverList.SelectedItem as Adapter)?.Id;
			lastUsbSelection = null;
			driverList.Items.Clear();
			ComboBox.ObjectCollection items2 = driverList.Items;
			object[] items3 = array;
			items2.AddRange(items3);
			if (array.Length != 0)
			{
				driverList.SelectedIndex = Math.Max(0, Array.FindIndex(array, (Adapter a) => a.Id == id));
			}
			lastUsbSelection = null;
		}
		LayoutDriverAction();
	}

	private void LayoutDriverAction()
	{
		if (debugMode || changingDriver)
		{
			return;
		}
		if (current?.InputSource != "WinUSB")
		{
			lastUsbSelection = null;
		}
		else if (lastUsbSelection != current.Id && !driverList.PopupOpen)
		{
			string connection = ((current.Name == "Guitar Hero Live Guitar (Xbox One)") ? "Official Xbox One USB dongle" : "Mad Catz Wireless Legacy Game Controller Adapter");
			Adapter adapter = driverList.Items.Cast<Adapter>().FirstOrDefault((Adapter item) => item.ConnectionName == connection && item.State == Binding.WinUSB);
			if (adapter != null)
			{
				lastUsbSelection = current.Id;
				driverList.SelectedItem = adapter;
			}
		}
		Adapter adapter2 = driverList.SelectedItem as Adapter;
		bool flag = adapter2 != null && !InPsMapping && !InPsIntro && (current == null || current.InputSource == "WinUSB");
		MenuCombo menuCombo = driverList;
		bool visible = (driverAction.Visible = flag);
		menuCombo.Visible = visible;
		if (flag)
		{
			driverAction.Text = ((adapter2.State == Binding.WinUSB) ? "REVERT TO XBOX DRIVER" : "SWITCH TO WINUSB");
		}
	}

	private async Task ConfirmAdapter(Adapter item)
	{
		CloseDriverRecovery();
		FocusInstrumentToolbar();
		list.ClosePopup();
		changingDriver = true;
		Button button = driverAction;
		MenuCombo menuCombo = driverList;
		bool flag = (list.Enabled = false);
		bool enabled = (menuCombo.Enabled = flag);
		button.Enabled = enabled;
		try
		{
			await UsbManager.Ask(this, item, delegate(string text)
			{
				driverAction.Text = text;
			});
		}
		finally
		{
			changingDriver = false;
			if (!base.IsDisposed && !base.Disposing)
			{
				Button button2 = driverAction;
				enabled = (driverList.Enabled = true);
				button2.Enabled = enabled;
				list.Enabled = list.Items.Count > 0;
				LayoutDriverAction();
				FocusInstrumentToolbar();
			}
		}
	}

	private async Task RunDriverAction(Adapter item)
	{
		if (!busy && !changingDriver)
		{
			busy = true;
			try
			{
				await ConfirmAdapter(item);
			}
			finally
			{
				busy = false;
			}
			Detect();
		}
	}

	private void FocusInstrumentToolbar()
	{
		if (!base.IsDisposed && !base.Disposing && compatibleInstrumentsButton.CanSelect)
		{
			base.ActiveControl = compatibleInstrumentsButton;
		}
	}

	private async void Detect()
	{
		if (base.IsDisposed || base.Disposing || debugMode)
		{
			return;
		}
		if (!base.Enabled || choosing || busy)
		{
			QueueScan();
			return;
		}
		busy = true;
		try
		{
			string[] found = receivers;
			Adapter[] items;
			try
			{
				var scan = await Task.Run(delegate
				{
					string[] array = Adapter.Present();
					return new
					{
						Ids = array,
						Items = (Stability.Usb ? Adapter.Scan(array).ToArray() : Array.Empty<Adapter>()),
						Wired = (Stability.Xbox && array.Any(Adapter.IsWiredGuitar)),
						Services = (Stability.PS ? array.Where(Adapter.IsPlayStationService).ToArray() : Array.Empty<string>())
					};
				});
				LogPresence(scan.Ids);
				string[] active = sessions.Keys.Concat(blocked).ToArray();
				if (Stability.PS)
				{
					found = await Task.Run(() => PsWireless.Find(active));
				}
				items = scan.Items;
				wiredGuitar = scan.Wired;
				psService = scan.Services.Length != 0;
				if (psService)
				{
					found = found.Where((string path) => !scan.Services.Any((string id) => id.StartsWith("USB\\VID_0E6F&PID_" + PsWireless.Model(path).ToString("X4") + "\\", StringComparison.OrdinalIgnoreCase))).ToArray();
				}
			}
			catch (Exception ex)
			{
				CaptureLifetime.Log("Device scan " + ex.GetType().Name);
				scanHealthy = false;
				if (++scanFailures <= 2)
				{
					QueueScan();
				}
				return;
			}
			scanFailures = 0;
			scanHealthy = true;
			lastScan = Environment.TickCount;
			if (!base.IsDisposed && !base.Disposing)
			{
				UpdatePs(found);
				DisplayAdapters(items);
				DisplayDriverRecovery(items);
			}
		}
		finally
		{
			busy = false;
		}
	}

	private void DrumModeChanged(object sender, EventArgs e)
	{
		if (sender == drums && drums.Checked)
		{
			rpcDrums.Checked = false;
		}
		if (sender == rpcDrums && rpcDrums.Checked)
		{
			drums.Checked = false;
		}
		if (!debugMode)
		{
			BackendSettings.DrumMode = (rpcDrums.Checked ? DrumMapping.RPCS3 : (drums.Checked ? DrumMapping.Hardware : DrumMapping.Standard));
		}
	}

	private static Color C(int hex)
	{
		return Color.FromArgb(255, Color.FromArgb(hex));
	}

	public Dashboard(bool minimized, bool preview = false)
	{
		debugMode = preview;
		Text = "Rhythm Input V1.0";
		base.Icon = appIcon;
		BackColor = C(1120034);
		ForeColor = ice;
		Font = new Font("Segoe UI", 10f);
		base.AutoScaleMode = AutoScaleMode.None;
		base.FormBorderStyle = FormBorderStyle.Sizable;
		base.MaximizeBox = true;
		DoubleBuffered = true;
		base.ClientSize = new Size(814, 584);
		base.StartPosition = FormStartPosition.CenterScreen;
		list.BackColor = edge;
		list.ForeColor = ice;
		list.FlatStyle = FlatStyle.Flat;
		noInstrumentField.Bounds = list.Bounds;
		noInstrumentField.BackColor = edge;
		noInstrumentField.ForeColor = ice;
		psToggle = ActionButton(this, "Continue", 30, 434, 181, delegate
		{
			ShowPsPage(show: true);
		}, primary: true);
		psBack = ActionButton(this, "Back", 684, 587, 100, delegate
		{
			ShowPsPage(show: false);
		});
		psOn = ActionButton(this, "ON", 128, 587, 74, delegate
		{
			SetMapping(enabled: true);
		});
		psOff = ActionButton(this, "OFF", 205, 587, 74, delegate
		{
			SetMapping(enabled: false);
		});
		if (!debugMode)
		{
			driverList.DisplayMember = "ConnectionName";
		}
		base.Controls.Add(driverList);
		instrumentsButtonWidth = 65 + TextRenderer.MeasureText("Instruments", Font).Width - TextRenderer.MeasureText("Import", Font).Width;
		compatibleInstrumentsButton = ActionButton(this, "Instruments", 384, 87, instrumentsButtonWidth, ShowDevices);
		InitHandButtons();
		InitSettings(minimized);
		if (debugMode)
		{
			SetupPreview();
		}
		else
		{
			debugButton = ActionButton(this, "Debug Mode", 637, 139, 104, delegate
			{
				using Dashboard dashboard = new Dashboard(minimized: false, preview: true);
				dashboard.ShowDialog(this);
			});
			debugButton.Visible = showDebug;
			ActionButton(this, "Rescan", 306, 87, 70, delegate
			{
				if (!changingDriver)
				{
					if (Stability.Xbox)
					{
						GameInputBackend.Refresh();
					}
					Detect();
				}
			}, primary: true);
			driverAction = ActionButton(this, "SWITCH TO WINUSB", 552, 593, 232, async delegate
			{
				if (driverList.SelectedItem is Adapter item)
				{
					await RunDriverAction(item);
				}
			});
			driverAction.Visible = false;
			driverList.SelectedIndexChanged += delegate
			{
				LayoutDriverAction();
			};
			base.Shown += delegate
			{
				listening = true;
				periodic.Tick += delegate
				{
					if (!busy && base.Enabled && !choosing)
					{
						Detect();
					}
				};
				periodic.Start();
				watch.Tick += delegate
				{
					watch.Stop();
					Detect();
				};
				Detect();
			};
			base.FormClosed += delegate
			{
				listening = false;
				periodic.Stop();
				watch.Stop();
				StopPs();
			};
			base.FormClosing += delegate(object s, FormClosingEventArgs e)
			{
				if (changingDriver && driverQuestion == null && UsbManager.BlockDriverChangeClose(e.CloseReason))
				{
					e.Cancel = true;
				}
			};
		}
		drums.CheckedChanged += DrumModeChanged;
		rpcDrums.CheckedChanged += DrumModeChanged;
		base.Controls.Add(list);
		base.Controls.Add(noInstrumentField);
		InitProfiles();
		InitAccent();
		if (!debugMode)
		{
			base.ActiveControl = compatibleInstrumentsButton;
			base.Shown += delegate
			{
				FocusInstrumentToolbar();
			};
		}
		timer.Tick += delegate
		{
			RetryDue();
			RefreshInputs();
			LearnStep();
		};
		timer.Start();
		RefreshInputs();
		InitResize();
		InitWindowSize(minimized);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			listening = false;
			DisposeResize();
			DisposeSettings();
			periodic.Dispose();
			StopPs();
			watch.Dispose();
			timer.Dispose();
		}
		base.Dispose(disposing);
	}

	private void RefreshInputs()
	{
		if (debugMode)
		{
			PreviewInputs();
			UpdateDrops();
			InvalidateLiveDisplay();
			return;
		}
		Instrument[] array = WithReceivers(Instruments.Snapshot());
		string text = string.Join(",", array.Select((Instrument i) => i.Id + i.Name));
		if (signature != text)
		{
			list.ClosePopup();
			driverList.ClosePopup();
			NumberDuplicates(array);
			TrackMappings(array);
			Instrument instrument = list.SelectedItem as Instrument;
			int id = instrument?.Id ?? 0;
			if (instrument?.Kind == "PS RiffMaster" && !array.Any((Instrument i) => i.Id == id))
			{
				id = array.FirstOrDefault((Instrument i) => i.Kind == "PS RiffMaster")?.Id ?? 0;
			}
			bool flag = array.Length != 0;
			list.Items.Clear();
			ComboBox.ObjectCollection items = list.Items;
			object[] items2 = array;
			items.AddRange(items2);
			list.Visible = flag;
			list.Enabled = flag && !changingDriver;
			noInstrumentField.Visible = !flag;
			if (flag)
			{
				list.SelectedIndex = Math.Max(0, Array.FindIndex(array, (Instrument i) => i.Id == id));
			}
			signature = text;
		}
		current = array.FirstOrDefault((Instrument i) => i.Id == (list.SelectedItem as Instrument)?.Id);
		UpdateDrops();
		SelectPs();
		SetProfile(current?.Kind);
		LayoutPs();
		InvalidateLiveDisplay();
	}

	private void InvalidateLiveDisplay()
	{
		if (base.WindowState != FormWindowState.Minimized)
		{
			Invalidate(ViewRect(299, 5, 485, 82));
			int num = (profileRow.Visible ? 175 : 121);
			Invalidate(ViewRect(0, num, 814, LayoutHeight - num));
		}
	}

	internal static string UsbInterval(uint hz)
	{
		if (hz != 0)
		{
			return $"{1000.0 / (double)hz:0.###} ms";
		}
		return "Unavailable";
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = e.Graphics;
		box(30, 0, 754, 4, base.AccentColor);
		TextFormatFlags headerFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
		using (Font font = new Font("Segoe UI", 27f * viewScale, FontStyle.Bold, GraphicsUnit.Pixel))
		{
			TextRenderer.DrawText(g, "Rhythm Input", font, ViewRect(30, 15, 450, 36), ice, headerFlags);
		}
		int statusOffset = ((waitingLayout && debugButton.Visible) ? 120 : 0);
		string outputLabel = OutputLabel;
		statusRow((outputLabel == "N/A") ? 33 : 15, "INPUT", InputLabel);
		if (outputLabel != "N/A")
		{
			statusRow(33, "OUTPUT", outputLabel);
		}
		string intervalLabel = IntervalLabel;
		if (intervalLabel != null)
		{
			statusRow(51, "INTERVAL", intervalLabel);
		}
		box(30, 63, 754, 1, C(6714764));
		if (InPsMapping)
		{
			label(299, 65, (current.Name == "PDP RiffMaster (PS5 Mode)") ? "PS5 Wireless Mode" : "PS4 Wireless Mode", 14, base.AccentColor, bold: true);
			label(440, 65, "EXPERIMENTAL", 13, C(16733020), bold: true);
		}
		label(30, 66, "INSTRUMENT", 12, grey, bold: true);
		if (current == null && !InPsIntro && psService)
		{
			label(30, 166, wiredGuitar ? "Xbox and PlayStation RiffMasters in USB service mode" : "PlayStation RiffMaster detected in USB service mode", 23, ice, bold: true);
			label(30, 215, "This interface does not provide playable guitar input.", 16, C(16733020));
			label(30, 263, "Return to wireless play", 17, base.AccentColor, bold: true);
			label(30, 299, "1.  Disconnect the USB-C cable and plug in the original PlayStation RiffMaster receiver.", 16, ice);
			label(30, 330, "2.  Turn the guitar on normally without holding any frets.", 16, ice);
			if (wiredGuitar)
			{
				label(30, 361, "For Xbox, connect its own receiver, turn on normally and select Rescan.", 16, ice);
			}
		}
		else if (current == null && !InPsIntro && wiredGuitar)
		{
			label(30, 166, "Xbox RiffMaster detected in USB service mode", 23, ice, bold: true);
			label(30, 215, "This interface does not provide playable guitar input.", 16, C(16733020));
			label(30, 263, "Return to wireless play", 17, base.AccentColor, bold: true);
			label(30, 299, "1.  Disconnect the USB-C cable and plug in the original Xbox RiffMaster receiver.", 16, ice);
			label(30, 330, "2.  Turn the guitar on normally without holding any frets.", 16, ice);
		}
		else if (InPsIntro)
		{
			label(30, 166, "PlayStation RiffMaster", 23, ice, bold: true);
			bool flag = (debugMode ? (receivers[0] == "PS5") : (PsWireless.Model(selectedPs) == 585));
			label(30, 212, flag ? "PS5 Wireless Mode" : "PS4 Wireless Mode", 16, base.AccentColor, bold: true);
			label(193, 212, "EXPERIMENTAL", 16, C(16733020), bold: true);
			if (!debugMode && selectedPs != null && psChecks.TryGetValue(selectedPs, out var value))
			{
				label(340, 212, value, 15, grey);
			}
			label(30, 260, "NOTICE:", 17, ice, bold: true);
			if (mappingRequested)
			{
				label(233, 440, "Mapping remains ON. Select Continue to manage it.", 15, base.AccentColor, bold: true);
			}
			label(30, 294, "All basic functions of this guitar are designed to be plug-and-play with Windows.", 16, grey);
			label(30, 354, "OPTIONAL:", 17, ice, bold: true);
			label(30, 388, "You can use features such as emulating an Xbox 360 Controller and Remapping", 15, grey);
			if (psService || wiredGuitar)
			{
				label(30, 528, "USB service mode is also present. Only wireless receivers can be mapped.", 15, grey);
			}
		}
		else if (UsbAdapterPending)
		{
			string text = (debugMode ? previewUsbName : ((Adapter)driverList.SelectedItem).Name);
			label(30, 174, text.Replace("Xbox", "XBOX"), 24, ice, bold: true);
			label(30, 215, "XBOX DRIVER DETECTED!", 16, base.AccentColor, bold: true);
			label(30, 242, "Press \"SWITCH TO WINUSB\" button to enable the use of your instrument!", 16, grey);
		}
		else if (current == null)
		{
			using (Font font2 = new Font("Segoe UI", 43f * viewScale, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				TextRenderer.DrawText(g, "CONNECT INSTRUMENT", font2, ViewRect(28, 256, 758, 78), base.AccentColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
			}
			using Font font3 = new Font("Segoe UI", 24f * viewScale, FontStyle.Regular, GraphicsUnit.Pixel);
			TextRenderer.DrawText(g, "See \"Instruments\" for more information!", font3, ViewRect(20, 342, 774, 65), ice, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
		}
		else
		{
			box(30, 175, 754, 1, C(6714764));
			string text2 = ((learning >= 0) ? LearnLabel() : (profile.Error ?? (current.RateText + drops.Text)));
			TextFormatFlags textFormatFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
			Rectangle bounds = ViewRect(30, 186, 362, 26);
			for (int num = 15; num >= 10; num--)
			{
				using Font font4 = new Font("Segoe UI", (float)num * viewScale, FontStyle.Bold, GraphicsUnit.Pixel);
				if (num <= 10 || TextRenderer.MeasureText(g, text2, font4, Size.Empty, textFormatFlags).Width <= bounds.Width)
				{
					TextRenderer.DrawText(g, text2, font4, bounds, base.AccentColor, textFormatFlags | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
					break;
				}
			}
			box(30, SlotRect(ColorCount).Top - 7, 754, 1, C(6714764));
			for (int i = 0; i < profile.Keys.Length; i++)
			{
				Bindings.Key key = profile.Keys[i];
				Rectangle rectangle = Tile(i);
				int left = rectangle.Left;
				int top = rectangle.Top;
				int num2 = ((current.Count != 0) ? key.Read(current.Data) : 0);
				if (key.Name == "Stick Click" && current.Data[6] != 0)
				{
					num2 = 0;
				}
				int[] array = new int[5] { 5165968, 16736621, 16765516, 5547263, 16748350 };
				bool flag2 = (current.Kind == "RiffMaster" || current.Kind == "PS RiffMaster" || current.Kind == "Guitar") && i < 10;
				bool flag3 = current.Kind == "Six fret" && i < 6;
				Color color = (flag2 ? C(array[i % 5]) : (flag3 ? mappingGreen : C(12423679)));
				if (current.Kind == "Drums")
				{
					Color color2;
					switch (key.Name)
					{
					case "Red Pad":
						color2 = C(array[1]);
						break;
					case "Yellow Pad":
					case "Yellow Cymbol":
						color2 = C(array[2]);
						break;
					case "Blue Pad":
					case "Blue Cymbol":
						color2 = C(array[3]);
						break;
					case "Green Pad":
					case "Green Cymbol":
						color2 = C(array[0]);
						break;
					default:
						color2 = color;
						break;
					}
					color = color2;
				}
				bool flag4 = key.Group == 0 && num2 != 0;
				box(left, top, rectangle.Width, rectangle.Height, flag4 ? color : edge);
				box(left, top, rectangle.Width, 3, color);
				if (i == dropKey && dragKey != i)
				{
					using Pen pen = new Pen(base.AccentColor, Math.Max(1f, viewScale));
					g.DrawRectangle(pen, ViewRect(left - 1, top - 1, rectangle.Width + 1, 68));
				}
				if (key.Group != 0)
				{
					bool flag5 = key.Group == 2;
					string text3 = ((targets[i] == i) ? key.Name : (key.Name + " → " + profile.Keys[targets[i]].Name));
					using (Font font5 = new Font("Segoe UI", 13f * viewScale, FontStyle.Bold, GraphicsUnit.Pixel))
					{
						TextRenderer.DrawText(g, text3, font5, ViewRect(left + 4, top + 4, rectangle.Width - 8, 18), ice, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
					}
					int num3 = left + 4;
					int num4 = rectangle.Width - (flag5 ? 61 : 43);
					int num5 = (flag5 ? (num4 / 2) : 0);
					int num6 = (flag5 ? (num5 + (int)Math.Round((double)num2 * ((num2 < 0) ? ((double)num5 / 32768.0) : ((double)(num4 - num5) / 32767.0)))) : ((int)Math.Round((double)(num4 * num2) / 255.0)));
					box(num3, top + 25, num4, 12, C(1577764));
					if (num6 != num5)
					{
						box(num3 + Math.Min(num5, num6), top + 25, Math.Abs(num6 - num5), 12, C(7353770));
					}
					if (flag5)
					{
						box(num3 + num5, top + 23, 1, 16, C(13149943));
					}
					using Font font6 = new Font("Segoe UI", 13f * viewScale, FontStyle.Bold, GraphicsUnit.Pixel);
					TextRenderer.DrawText(g, num2.ToString(), font6, ViewRect(num3 + num4 + 3, top + 21, rectangle.Width - num4 - 10, 20), ice, TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
				}
				else
				{
					label(left + 4, top + 3, key.Name, 14, flag4 ? BackColor : ice, bold: true);
					label(left + 4, top + 22, (targets[i] != i) ? ("→ " + profile.Keys[targets[i]].Name) : (flag4 ? "Pressed" : "Default"), 13, flag4 ? BackColor : ((targets[i] == i) ? grey : ((flag2 || flag3) ? base.AccentColor : color)));
				}
			}
		}
		if (ShowLegacyDrumNotice)
		{
			Rectangle legacyDrumNoticeBounds = LegacyDrumNoticeBounds;
			using Font font7 = new Font("Segoe UI", 13f * viewScale, FontStyle.Bold, GraphicsUnit.Pixel);
			TextRenderer.DrawText(g, "NOTICE!!! : DOUBLE KICK IS UNSUPPORTED ON THIS ADAPTER.", font7, ViewRect(legacyDrumNoticeBounds.X, legacyDrumNoticeBounds.Y, legacyDrumNoticeBounds.Width, legacyDrumNoticeBounds.Height), C(16733020), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
		}
		if (current != null && profile != null)
		{
			box(30, MappingBottom, 754, 1, C(6714764));
		}
		else if (driverList.Visible || previewUsbName != null)
		{
			box(30, 528, 754, 1, edge);
		}
		if (!InPsMapping)
		{
			return;
		}
		int mappingBottom = MappingBottom;
		label(30, mappingBottom + 12, "Mappings", 17, ice, bold: true);
		if (access == Access.Unavailable)
		{
			label(297, mappingBottom + 14, "Retrying every 3 seconds", 14, grey);
		}
		if (access == Access.Off)
		{
			label(30, mappingBottom + 43, psError ?? "Select ON to request exclusive access and start mapping. Select OFF to release the guitar.", 14, grey);
			return;
		}
		bool flag6 = access == Access.Exclusive;
		bool flag7 = access == Access.Shared;
		Color color3 = (flag6 ? C(5301395) : (flag7 ? C(16766282) : C(16733020)));
		using (SolidBrush brush = new SolidBrush(color3))
		{
			g.FillEllipse(brush, ViewRect(31, mappingBottom + 50, 12, 12));
		}
		label(51, mappingBottom + 45, flag6 ? "Exclusive" : (flag7 ? "Shared" : "Unavailable"), 15, color3, bold: true);
		label(145, mappingBottom + 45, flag6 ? "Exclusive access acquired! Closing the app automatically returns normal access" : (flag7 ? "Double inputs possible. Another application is likely blocking access partially" : "Another application is likely blocking access completely"), 15, ice);
		void box(int x, int y, int w, int h, Color c)
		{
			using SolidBrush brush2 = new SolidBrush(c);
			g.FillRectangle(brush2, ViewRect(x, y, w, h));
		}
		void label(int x, int y, string t, int px, Color c, bool bold = false)
		{
			using Font font8 = new Font("Segoe UI", (float)px * viewScale, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
			TextRenderer.DrawText(g, t, font8, ViewPoint(x, y), c, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
		}
		void statusRow(int y, string caption, string text4)
		{
			using (Font font8 = new Font("Segoe UI", 13f * viewScale, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				TextRenderer.DrawText(g, caption, font8, ViewRect(520 - statusOffset, y - 10, 72, 20), base.AccentColor, headerFlags);
			}
			Rectangle bounds2 = ViewRect(592 - statusOffset, y - 10, 192, 20);
			TextFormatFlags flags = headerFlags | TextFormatFlags.Right;
			for (int num7 = 14; num7 >= 11; num7--)
			{
				using Font font9 = new Font("Segoe UI", (float)num7 * viewScale, FontStyle.Bold, GraphicsUnit.Pixel);
				if (num7 <= 11 || TextRenderer.MeasureText(g, text4, font9, Size.Empty, flags).Width <= bounds2.Width)
				{
					TextRenderer.DrawText(g, text4, font9, bounds2, ice, flags);
					break;
				}
			}
		}
	}

	private Bindings PreviewProfile(string type)
	{
		return SetupMapping(current.Name, type);
	}

	private async void AskPreviewUsb()
	{
		if (!debugMode || previewUsbName == null || driverQuestion != null)
		{
			return;
		}
		FocusInstrumentToolbar();
		if (previewWinUsb)
		{
			previewWinUsb = false;
			RefreshInputs();
			return;
		}
		string question = UsbManager.DriverPrompt();
		bool flag = await AskDriverPermission("Switch to WinUSB?", question);
		if (!base.IsDisposed && !base.Disposing)
		{
			if (flag)
			{
				previewWinUsb = true;
			}
			RefreshInputs();
			FocusInstrumentToolbar();
		}
	}

	private void SetupPreview()
	{
		ActionButton(this, "Rescan", 306, 87, 70, RefreshInputs, primary: true);
		previewUsbButton = ActionButton(this, "SWITCH TO WINUSB", 552, 593, 232, AskPreviewUsb, primary: true);
		previewUsbButton.Visible = false;
		debugButton = ActionButton(this, "Exit Debug", 637, 139, 104, base.Close);
		Add("PDP RiffMaster (Xbox One / Series X|S)", "RiffMaster");
		Add("PDP RiffMaster (PS4 Mode)", "PS RiffMaster");
		Add("PDP RiffMaster (PS5 Mode)", "PS RiffMaster");
		Add("Mad Catz RB4 Stratocaster (Xbox One)", "Guitar");
		Add("PDP RB4 Jaguar (Xbox One)", "Guitar");
		Add("Mad Catz RB4 Drums (Xbox One)", "Drums");
		Add("PDP RB4 Drums (Xbox One)", "Drums");
		Add("Guitar Hero Live Guitar (Xbox One)", "Six fret");
		Add("Legacy Wireless Guitar (Xbox 360)", "Guitar");
		Add("Legacy Wireless Drums (Xbox 360)", "Drums");
		Add("Xbox RiffMaster / USB service", "Xbox service");
		Add("PS RiffMaster / USB service", "PS service");
		Add("No Instruments Connected!", "Disconnected");
		list.MaxDropDownItems = 13;
		list.SelectedIndex = 0;
		simAccess.Items.AddRange(new object[4] { "Off", "Exclusive", "Shared", "Unavailable" });
		simAccess.SelectedIndex = 0;
		simAccess.SelectedIndexChanged += delegate
		{
			access = (Access)simAccess.SelectedIndex;
			nextSimulation = retryClock.ElapsedMilliseconds + 3000;
			psError = ((access == Access.Unavailable) ? "Unavailable" : null);
			LayoutPs();
			InvalidateLiveDisplay();
		};
		base.Controls.Add(simAccess);
		base.Shown += delegate
		{
			FocusPreviewInstrument();
		};
		list.SelectedIndexChanged += delegate
		{
			RefreshInputs();
			FocusPreviewInstrument();
			if (profileNames.IsHandleCreated)
			{
				profileNames.Select(profileNames.Text.Length, 0);
			}
		};
		void Add(string name, string kind)
		{
			list.Items.Add(new Instrument
			{
				Id = list.Items.Count + 1,
				Name = name,
				Kind = kind
			});
		}
	}

	private void FocusPreviewInstrument()
	{
		if (list.CanSelect)
		{
			base.ActiveControl = list;
		}
		if (profileNames.IsHandleCreated)
		{
			profileNames.Select(profileNames.Text.Length, 0);
		}
	}

	private void PreviewInputs()
	{
		Instrument instrument = (Instrument)list.SelectedItem;
		if (lastChoice != list.SelectedIndex)
		{
			previewUsbName = ((instrument.Kind == "Six fret") ? "Guitar Hero Live (Xbox One)" : ((instrument.Name == "Legacy Wireless Guitar (Xbox 360)" || instrument.Name == "Legacy Wireless Drums (Xbox 360)") ? "Mad Catz Wireless Legacy Game Controller Adapter" : null));
			previewWinUsb = false;
			lastChoice = list.SelectedIndex;
			psPage = false;
			simAccess.SelectedIndex = 0;
			psError = null;
			access = Access.Off;
			heldKey = -1;
			clock.Restart();
			wiredGuitar = instrument.Kind == "Xbox service";
			psService = instrument.Kind == "PS service";
			receivers = ((!(instrument.Kind == "PS RiffMaster")) ? Array.Empty<string>() : new string[1] { (instrument.Name == "PDP RiffMaster (PS5 Mode)") ? "PS5" : "PS4" });
		}
		previewUsbButton.Visible = previewUsbName != null;
		driverList.Visible = previewUsbName != null;
		string text = ((instrument.Kind == "Six fret") ? "Official Xbox One USB dongle" : "Mad Catz Wireless Legacy Game Controller Adapter");
		if (driverList.Visible && driverList.Text != text)
		{
			driverList.Items.Clear();
			driverList.Items.Add(text);
			driverList.SelectedIndex = 0;
		}
		previewUsbButton.Text = (previewWinUsb ? "REVERT TO XBOX DRIVER" : "SWITCH TO WINUSB");
		current = ((instrument.Kind == "Disconnected" || (previewUsbName != null && !previewWinUsb) || psService || wiredGuitar || (!psPage && receivers.Length != 0)) ? null : instrument);
		SetProfile(current?.Kind);
		LayoutPs();
		if (profile != null)
		{
			byte[] data = current.Data;
			Array.Clear(data, 0, data.Length);
			if (current.Kind == "Six fret")
			{
				data[4] = 128;
			}
			current.Count = 1;
			int num = Array.IndexOf(models, current.Name);
			current.RateText = ((num >= 7) ? "WinUSB   /   0 Report(s)" : (((num == 1 || num == 2) ? "HID " : "Timing ") + ReadRate(num) + " Hz   /   0 Read(s)   /   0 Input(s)"));
			long elapsedMilliseconds = clock.ElapsedMilliseconds;
			int num2 = heldKey;
			if (num2 >= 0)
			{
				int value = profile.Keys[num2].Group switch
				{
					1 => (int)(127.5 + 127.5 * Math.Sin((double)elapsedMilliseconds / 120.0)), 
					2 => (int)(32767.0 * Math.Sin((double)elapsedMilliseconds / 120.0)), 
					_ => 15, 
				};
				profile.PreviewKey(data, num2, value);
				current.RateText = profile.Keys[num2].Name + " → " + profile.Keys[targets[num2]].Name;
			}
		}
	}

	private void ShowLegacy(Form owner)
	{
		DarkWindow f = new DarkWindow
		{
			Text = "Instruments   /   XBOX 360",
			BackColor = BackColor,
			ForeColor = ice,
			Font = Font,
			StartPosition = FormStartPosition.CenterParent,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			AutoScaleMode = AutoScaleMode.None
		};
		try
		{
			string name = "XBOX 360 / Mad Catz Wireless Legacy Game Controller Adapter";
			using (Font font = new Font(Font.FontFamily, Font.Size, FontStyle.Bold))
			{
				int num = TextRenderer.MeasureText(name, font).Width;
				int num2 = 22 + num;
				TextAt(name, 22, 17, num, base.AccentColor, FontStyle.Bold);
				TextAt("(This is not an exhaustive list...)", num2, 17, 834 - num2, ice, FontStyle.Italic, null, ContentAlignment.TopRight);
			}
			f.Controls.Add(new Panel
			{
				Left = 22,
				Top = 46,
				Width = 812,
				Height = 1,
				BackColor = C(6714764),
				TabStop = false
			});
			TextAt("GUITARS / BASSES", 22, 55, 400, base.AccentColor, FontStyle.Bold);
			TextAt("DRUM KITS", 461, 55, 368, base.AccentColor, FontStyle.Bold);
			string[] array = new string[14]
			{
				"Rock Band • Fender Stratocaster", "Rock Band 2 • Fender Stratocaster", "Rock Band 3 • Fender Stratocaster", "The Beatles: Rock Band • Höfner Bass", "The Beatles: Rock Band • Rickenbacker 325", "The Beatles: Rock Band • Gretsch Duo Jet", "Guitar Hero III • Les Paul", "Guitar Hero: Aerosmith • Guitar", "Guitar Hero World Tour • Guitar", "Guitar Hero 5 • Guitar",
				"Guitar Hero: Warriors of Rock • Guitar", "Mad Catz • Fender Precision Bass", "Mad Catz • Fender Telecaster", "Logitech • Wireless Guitar"
			};
			string[] array2 = new string[6] { "Rock Band 2 • Drums", "Rock Band 3 • Drums", "The Beatles: Rock Band • Ludwig Drums", "Band Hero • Drums", "Guitar Hero World Tour • Drums", "Logitech • Wireless Drums" };
			Array.Sort(array, StringComparer.OrdinalIgnoreCase);
			Array.Sort(array2, StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < array.Length; i++)
			{
				TextAt(array[i], 22, 80 + i * 24, 433, ice);
			}
			for (int j = 0; j < array2.Length; j++)
			{
				TextAt(array2[j], 461, 80 + j * 24, 391, ice);
			}
			TextAt("NOTICE!!! : DOUBLE KICK IS UNSUPPORTED ON THIS ADAPTER.", 461, 80 + array2.Length * 24 + 8, 394, C(16733020), FontStyle.Regular, 9f);
			int num3 = 80 + (Math.Max(array.Length, array2.Length) - 1) * 24;
			Button button = ActionButton(f, "Close", 719, num3 - 3, 115, f.Close, primary: true);
			f.CancelButton = button;
			f.ClientSize = new Size(864, button.Bottom + 12);
			FitCompatibilityDialog(f, owner.Bounds);
			double opacity = owner.Opacity;
			try
			{
				owner.Opacity = 0.0;
				f.ShowDialog(owner);
			}
			finally
			{
				if (!owner.IsDisposed)
				{
					owner.Opacity = opacity;
				}
			}
		}
		finally
		{
			if (f != null)
			{
				((IDisposable)f).Dispose();
			}
		}
		void TextAt(string text, int x, int y, int width, Color color, FontStyle style = FontStyle.Regular, float? fontSize = null, ContentAlignment alignment = ContentAlignment.TopLeft)
		{
			f.Controls.Add(new Label
			{
				Text = text,
				Left = x,
				Top = y,
				Width = width,
				Height = 24,
				ForeColor = color,
				TextAlign = alignment,
				Font = new Font(Font.FontFamily, fontSize ?? Font.Size, style)
			});
		}
	}

	private void LayoutCompatibleInstrumentsCover()
	{
		if (compatibleInstrumentsCover != null)
		{
			compatibleInstrumentsCover.Bounds = CompatibilityBody;
			compatibleInstrumentsCover.BringToFront();
		}
	}

	private void FitCompatibilityDialog(Form dialog, Rectangle? previousBounds = null)
	{
		Rectangle rectangle = RectangleToScreen(CompatibilityBody);
		Rectangle rectangle2 = Rectangle.Intersect(rectangle, Screen.FromControl(this).WorkingArea);
		if (rectangle2.Width <= 0 || rectangle2.Height <= 0)
		{
			rectangle2 = rectangle;
		}
		Size size = dialog.Size;
		if (size.Width > rectangle2.Width || size.Height > rectangle2.Height)
		{
			dialog.AutoScrollMinSize = dialog.ClientSize;
			dialog.AutoScroll = true;
			dialog.Size = new Size(Math.Min(size.Width, rectangle2.Width), Math.Min(size.Height, rectangle2.Height));
		}
		Point point = PointToScreen(ViewPoint(407, 331));
		Point point2;
		if (previousBounds.HasValue)
		{
			Rectangle valueOrDefault = previousBounds.GetValueOrDefault();
			point2 = new Point(valueOrDefault.Left + (valueOrDefault.Width - dialog.Width) / 2, valueOrDefault.Top);
		}
		else
		{
			point2 = new Point(point.X - dialog.Width / 2, point.Y - dialog.Height / 2);
		}
		Point point3 = point2;
		dialog.StartPosition = FormStartPosition.Manual;
		dialog.Location = new Point(Math.Max(rectangle2.Left, Math.Min(point3.X, rectangle2.Right - dialog.Width)), Math.Max(rectangle2.Top, Math.Min(point3.Y, rectangle2.Bottom - dialog.Height)));
	}

	private void ShowDevices()
	{
		using Form form = DeviceList();
		FitCompatibilityDialog(form);
		Panel panel = (compatibleInstrumentsCover = new Panel
		{
			BackColor = BackColor,
			TabStop = false
		});
		try
		{
			base.Controls.Add(panel);
			LayoutCompatibleInstrumentsCover();
			panel.Refresh();
			form.ShowDialog(this);
		}
		finally
		{
			Rectangle bounds = panel.Bounds;
			compatibleInstrumentsCover = null;
			panel.Dispose();
			Invalidate(bounds, invalidateChildren: true);
		}
	}

	private Form DeviceList()
	{
		DarkWindow dialog = new DarkWindow
		{
			Text = "Rhythm Input   /   Instruments",
			ClientSize = new Size(989, 383),
			BackColor = BackColor,
			ForeColor = ice,
			Font = Font,
			AutoScaleMode = AutoScaleMode.None,
			MinimizeBox = false,
			MaximizeBox = false,
			FormBorderStyle = FormBorderStyle.FixedDialog
		};
		Color headerColor = C(2437959);
		Band(24, 15, 941, 29, headerColor);
		Heading("NAME", 32, 300);
		Heading("CONNECTION", 365, 270);
		Heading("USB INTERVAL", 675, 164);
		Heading("APP TIMING", 846, 119);
		Label[] cells = new Label[10];
		string[] defaultIntervals = new string[cells.Length];
		int row = 0;
		int nextY = 45;
		List<(string name, string connection, bool experimental)> devices = new List<(string, string, bool)>();
		Device("PDP RiffMaster (Xbox One / Series X|S)", "Xbox RiffMaster Receiver");
		Device("PDP RiffMaster (PS4 / PS5)", "PlayStation RiffMaster Receiver", experimental: true);
		Device("Mad Catz RB4 Stratocaster (Xbox One)", "Xbox Wireless Adapter");
		Device("PDP RB4 Jaguar (Xbox One)", "Xbox Wireless Adapter");
		Device("Mad Catz RB4 Drums (Xbox One)", "Xbox Wireless Adapter");
		Device("PDP RB4 Drums (Xbox One)", "Xbox Wireless Adapter");
		Device("Guitar Hero Live Guitar (Xbox One)", "Official Xbox One USB Dongle");
		Device("Legacy Guitars & Drums (Xbox 360)", "Mad Catz Wireless Legacy Game Controller Adapter");
		foreach (var item in devices.OrderBy(((string name, string connection, bool experimental) x) => x.name, StringComparer.OrdinalIgnoreCase))
		{
			DrawDevice(item.name, item.connection, item.experimental);
		}
		Band(24, 302, 941, 1, C(6714764));
		Label warning = Line("", 24, 310, 941, 15, Color.White, bold: true);
		warning.BackColor = Color.Black;
		warning.AccessibleName = "App Timing should always be set to DEFAULT!!! Only increase beyond DEFAULT if your custom hardware or firmware supports it!!!";
		warning.Paint += delegate(object sender, PaintEventArgs e)
		{
			using StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone();
			using SolidBrush brush = new SolidBrush(warning.ForeColor);
			Graphics graphics = e.Graphics;
			GraphicsState gstate = graphics.Save();
			SizeF sizeF = graphics.MeasureString(warning.AccessibleName, warning.Font, 10000, format);
			float num = Math.Min(1f, (float)(warning.ClientSize.Width - 12) / sizeF.Width);
			float dx = ((float)warning.ClientSize.Width - sizeF.Width * num) / 2f;
			float dy = ((float)warning.ClientSize.Height - sizeF.Height) / 2f;
			graphics.TranslateTransform(dx, dy);
			graphics.ScaleTransform(num, 1f);
			graphics.DrawString(warning.AccessibleName, warning.Font, brush, 0f, 0f, format);
			graphics.Restore(gstate);
		};
		Color receiverGreen = C(5301395);
		Label legend = Line("", 35, 342, 799, 14, grey);
		legend.AccessibleName = "Gray USB Intervals are instrument defaults... Green Intervals are receiver readings...";
		legend.Paint += delegate(object sender, PaintEventArgs e)
		{
			using StringFormat stringFormat = (StringFormat)StringFormat.GenericTypographic.Clone();
			using SolidBrush brush = new SolidBrush(legend.ForeColor);
			using SolidBrush brush2 = new SolidBrush(receiverGreen);
			stringFormat.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
			Graphics graphics = e.Graphics;
			graphics.DrawString("Gray USB Intervals are instrument defaults... ", legend.Font, brush, 0f, 0f, stringFormat);
			float num = graphics.MeasureString("Gray USB Intervals are instrument defaults... ", legend.Font, 10000, stringFormat).Width;
			graphics.DrawString("Green Intervals", legend.Font, brush2, num, 0f, stringFormat);
			num += graphics.MeasureString("Green Intervals", legend.Font, 10000, stringFormat).Width;
			graphics.DrawString(" are receiver readings...", legend.Font, brush, num, 0f, stringFormat);
		};
		Timer intervalTimer = new Timer
		{
			Interval = 2000
		};
		intervalTimer.Tick += async delegate
		{
			await RefreshReceiverIntervals();
		};
		dialog.Shown += async delegate
		{
			await RefreshReceiverIntervals();
		};
		dialog.Disposed += delegate
		{
			intervalTimer.Dispose();
		};
		dialog.FormClosing += delegate(object s, FormClosingEventArgs e)
		{
			if (!dialog.ValidateChildren())
			{
				e.Cancel = true;
			}
		};
		Button button = ActionButton(dialog, "Close", 846, warning.Bottom, 119, dialog.Close, primary: true);
		button.Top = warning.Bottom + (dialog.ClientSize.Height - warning.Bottom - button.Height) / 2;
		dialog.CancelButton = button;
		return dialog;
		void Band(int x, int y, int width, int height, Color color)
		{
			dialog.Paint += delegate(object sender, PaintEventArgs e)
			{
				Point autoScrollPosition = dialog.AutoScrollPosition;
				using SolidBrush brush = new SolidBrush(color);
				e.Graphics.FillRectangle(brush, x + autoScrollPosition.X, y + autoScrollPosition.Y, width, height);
			};
		}
		void Device(string name, string connection, bool experimental = false)
		{
			devices.Add((name, connection, experimental));
		}
		void DrawDevice(string name, string connection, bool experimental)
		{
			bool flag = name == "Legacy Guitars & Drums (Xbox 360)";
			int num = (experimental ? 1 : Array.IndexOf(models, flag ? "Legacy Wireless Guitar (Xbox 360)" : name));
			uint num2 = InstrumentTiming.Default(num);
			int y = nextY;
			nextY += 32;
			row++;
			Color rowColor = ((row % 2 == 1) ? C(1911097) : C(1581617));
			Band(24, y, 941, 30, rowColor);
			Cell(name, 32, flag ? 256 : (experimental ? 213 : 320), ice);
			if (experimental)
			{
				Cell("EXPERIMENTAL", 245, 117, C(16733020));
			}
			if (flag)
			{
				Button button2 = ActionButton(dialog, "List", 292, y, 60, delegate
				{
					ShowLegacy(dialog);
				}, primary: true);
				button2.Height = 28;
				button2.AccessibleName = "List Xbox 360 instruments";
			}
			if (flag)
			{
				Label adapterLabel = Line("", 365, y, 308, 13, grey);
				adapterLabel.Height = 28;
				adapterLabel.TextAlign = ContentAlignment.MiddleLeft;
				adapterLabel.BackColor = rowColor;
				adapterLabel.AccessibleName = connection;
				adapterLabel.Paint += delegate(object sender, PaintEventArgs e)
				{
					using StringFormat format = new StringFormat(StringFormat.GenericTypographic)
					{
						LineAlignment = StringAlignment.Center,
						FormatFlags = StringFormatFlags.NoWrap
					};
					using SolidBrush brush = new SolidBrush(adapterLabel.ForeColor);
					Graphics graphics = e.Graphics;
					float num3 = graphics.MeasureString(connection, adapterLabel.Font, 10000, format).Width;
					float num4 = adapterLabel.ClientSize.Width - 8;
					GraphicsState gstate = graphics.Save();
					graphics.IntersectClip(new Rectangle(3, 0, (int)num4, adapterLabel.ClientSize.Height));
					graphics.TranslateTransform(3f, 0f);
					graphics.ScaleTransform(Math.Min(1f, num4 / num3), 1f);
					graphics.DrawString(connection, adapterLabel.Font, brush, new RectangleF(0f, 0f, num3 + 2f, adapterLabel.ClientSize.Height), format);
					graphics.Restore(gstate);
				};
			}
			else
			{
				Cell(connection, 365, 298, grey);
			}
			cells[num] = Cell($"{UsbInterval(num2)} / {num2} Hz", 675, 162, grey);
			defaultIntervals[num] = cells[num].Text;
			if (num < 7)
			{
				AddRate(dialog, num, y, name);
			}
			else
			{
				Cell("On arrival", 846, 86, base.AccentColor).TextAlign = ContentAlignment.MiddleCenter;
			}
			Label Cell(string content, int x, int width, Color color)
			{
				Label label = Line(content, x, y, width, 15, color, bold: false, centerVertically: true);
				label.BackColor = rowColor;
				return label;
			}
		}
		void Heading(string title, int x, int width)
		{
			Line(title, x, 17, width, 13, base.AccentColor, bold: true, centerVertically: true).BackColor = headerColor;
		}
		Label Line(string text, int x, int y, int width, int px, Color color, bool bold = false, bool centerVertically = false)
		{
			Label label = new Label
			{
				UseMnemonic = false,
				Left = x,
				Top = y,
				Width = width,
				Height = px + 13,
				Text = text,
				ForeColor = color,
				TextAlign = ((!centerVertically) ? ContentAlignment.TopLeft : ContentAlignment.MiddleLeft),
				Font = new Font("Segoe UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel)
			};
			dialog.Controls.Add(label);
			return label;
		}
		async Task RefreshReceiverIntervals()
		{
			intervalTimer.Stop();
			uint[] array = await Task.Run(() => new uint[10]
			{
				UsbTiming.Read(3695, 584),
				UsbTiming.Read(3695, 586),
				UsbTiming.Read(3695, 585),
				0u,
				0u,
				0u,
				0u,
				UsbTiming.Read(5168, 1947),
				UsbTiming.Read(1848, 16740),
				0u
			});
			if (!dialog.IsDisposed && !dialog.Disposing)
			{
				if (array[1] == 0 || (current?.Name == "PDP RiffMaster (PS5 Mode)" && array[2] != 0))
				{
					array[1] = array[2];
				}
				for (int num = 0; num < array.Length; num++)
				{
					if (cells[num] != null)
					{
						uint num2 = array[num];
						cells[num].Text = ((num2 != 0) ? $"{1000.0 / (double)num2:0.###} ms / {num2} Hz" : defaultIntervals[num]);
						cells[num].ForeColor = ((num2 != 0) ? receiverGreen : grey);
					}
				}
				intervalTimer.Start();
			}
		}
	}

	internal async Task<bool> AskDriverPermission(string caption, string question)
	{
		if (driverQuestion != null || base.IsDisposed || base.Disposing)
		{
			return false;
		}
		TaskCompletionSource<bool> answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		using Font titleFont = new Font(Font.FontFamily, 16f, FontStyle.Bold);
		using Font messageFont = new Font(Font.FontFamily, 12f);
		using Font emphasisFont = new Font(messageFont, FontStyle.Bold);
		using Panel panel = new Panel
		{
			BackColor = BackColor,
			ForeColor = ice
		};
		bool flag = question.StartsWith("The change requested is from XBOX to WinUSB.", StringComparison.Ordinal);
		Panel panel2 = new Panel
		{
			Dock = DockStyle.Top,
			Height = 1,
			BackColor = base.AccentColor
		};
		Label label = new Label
		{
			Text = caption,
			Dock = DockStyle.Top,
			Height = 36,
			Font = titleFont,
			ForeColor = base.AccentColor,
			TextAlign = ContentAlignment.MiddleLeft
		};
		Label message = new Label
		{
			Text = (flag ? question.Substring("The change requested is from XBOX to WinUSB.".Length).TrimStart('\n') : question),
			AutoSize = true,
			UseMnemonic = false,
			ForeColor = ice,
			Font = messageFont
		};
		DarkScrollPanel body = new DarkScrollPanel
		{
			Dock = DockStyle.Fill,
			AutoScroll = true,
			Margin = new Padding(0)
		};
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			Height = 37,
			FlowDirection = FlowDirection.RightToLeft
		};
		AppButton appButton = new AppButton
		{
			Text = "No",
			Width = 85,
			Height = 30,
			BackColor = base.AccentColor
		};
		AppButton appButton2 = new AppButton
		{
			Text = "Yes",
			Width = 85,
			Height = 30
		};
		appButton.Click += delegate
		{
			answer.TrySetResult(result: false);
		};
		appButton2.Click += delegate
		{
			answer.TrySetResult(result: true);
		};
		panel.Disposed += delegate
		{
			answer.TrySetResult(result: false);
		};
		flowLayoutPanel.Controls.AddRange(new Control[2] { appButton, appButton2 });
		body.Controls.Add(message);
		Label warning = new Label
		{
			Text = "DO NOT SHUTDOWN THIS PROGRAM WHILE DRIVER CHANGE IS ACTIVELY OCCURING!!!",
			Visible = flag,
			AutoSize = true,
			UseMnemonic = false,
			ForeColor = Color.FromArgb(255, 83, 92),
			Font = emphasisFont
		};
		body.Controls.Add(warning);
		message.SizeChanged += delegate
		{
			warning.Top = message.Bottom + 8;
		};
		body.ClientSizeChanged += delegate
		{
			Size size = new Size(Math.Max(1, body.ClientSize.Width - SystemInformation.VerticalScrollBarWidth), 0);
			Label label4 = message;
			Size maximumSize = (warning.MaximumSize = size);
			label4.MaximumSize = maximumSize;
		};
		warning.Top = message.Bottom + 8;
		if (flag)
		{
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = 3,
				RowCount = 2,
				Padding = new Padding(0, 10, 0, 4)
			};
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1f));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 37f));
			Panel panel3 = new Panel
			{
				Dock = DockStyle.Fill,
				Margin = new Padding(0, 0, 12, 0)
			};
			Label label2 = new Label
			{
				Text = "The change requested is from XBOX to WinUSB.",
				Font = emphasisFont,
				Dock = DockStyle.Fill,
				ForeColor = ice,
				UseMnemonic = false
			};
			panel3.Controls.AddRange(new Control[2] { label2, label });
			tableLayoutPanel.Controls.Add(panel3, 0, 0);
			tableLayoutPanel.Controls.Add(new Panel
			{
				Dock = DockStyle.Fill,
				Margin = new Padding(0),
				BackColor = edge
			}, 1, 0);
			body.Margin = new Padding(16, 0, 0, 0);
			tableLayoutPanel.Controls.Add(body, 2, 0);
			Panel panel4 = new Panel
			{
				Dock = DockStyle.Fill,
				Margin = new Padding(16, 0, 0, 0)
			};
			Label label3 = new Label
			{
				Text = "Do you approve?",
				Dock = DockStyle.Fill,
				Font = emphasisFont,
				ForeColor = ice,
				TextAlign = ContentAlignment.MiddleLeft
			};
			flowLayoutPanel.Dock = DockStyle.Right;
			flowLayoutPanel.Width = appButton.Width + appButton2.Width + appButton.Margin.Horizontal + appButton2.Margin.Horizontal;
			panel4.Controls.AddRange(new Control[2] { label3, flowLayoutPanel });
			tableLayoutPanel.Controls.Add(panel4, 2, 1);
			panel.Controls.AddRange(new Control[2] { tableLayoutPanel, panel2 });
		}
		else
		{
			panel.Controls.AddRange(new Control[4] { body, flowLayoutPanel, label, panel2 });
		}
		IButtonControl previousAccept = base.AcceptButton;
		bool listEnabled = list.Enabled;
		driverQuestion = panel;
		dismissDriverQuestion = delegate
		{
			answer.TrySetResult(result: false);
		};
		try
		{
			list.Enabled = false;
			base.Controls.Add(panel);
			LayoutDriverQuestion();
			panel.BringToFront();
			base.AcceptButton = appButton;
			appButton.Focus();
			return await answer.Task;
		}
		finally
		{
			driverQuestion = null;
			dismissDriverQuestion = null;
			if (!base.IsDisposed && !base.Disposing)
			{
				base.AcceptButton = previousAccept;
				list.Enabled = listEnabled;
				FocusInstrumentToolbar();
			}
		}
	}

	private void LayoutDriverQuestion()
	{
		if (driverQuestion != null)
		{
			int num = (UsbAdapterPending ? 293 : 175);
			int num2 = (UsbAdapterPending ? 522 : (LayoutHeight - 14));
			driverQuestion.Bounds = ViewRect(30, num, 754, num2 - num);
		}
	}

	private void DisplayDriverRecovery(Adapter[] adapters)
	{
		if (driverQuestion != null || changingDriver)
		{
			return;
		}
		(string Path, string Id) entry = DriverChangeRecord.Pending().FirstOrDefault();
		if (entry.Path == null)
		{
			CloseDriverRecovery();
			return;
		}
		Adapter adapter = adapters.FirstOrDefault((Adapter a) => string.Equals(a.Id, entry.Id, StringComparison.OrdinalIgnoreCase));
		Binding binding = adapter?.State ?? Binding.Other;
		if (!(recoveryPath == entry.Path) || recoveryState != binding || !(recoveryId == entry.Id))
		{
			ShowDriverRecovery(entry.Path, entry.Id, adapter, binding);
		}
	}

	private void PreviewDriverRecovery(Binding state)
	{
		if (debugMode && driverQuestion == null)
		{
			Adapter adapter = new Adapter
			{
				Id = "USB\\VID_0738&PID_4164\\DEMO",
				Name = "Mad Catz Wireless Legacy Game Controller Adapter",
				State = state
			};
			ShowDriverRecovery(null, adapter.Id, adapter, adapter.State);
		}
	}

	private void ShowDriverRecovery(string path, string id, Adapter adapter, Binding state)
	{
		CloseDriverRecovery();
		recoveryPath = path;
		recoveryId = id;
		recoveryState = state;
		Panel panel = (driverRecovery = new Panel
		{
			BackColor = BackColor,
			ForeColor = ice,
			Padding = new Padding(16, 12, 16, 10)
		});
		Panel panel2 = new Panel
		{
			Dock = DockStyle.Top,
			Height = 1,
			BackColor = base.AccentColor
		};
		Label label = new Label
		{
			Text = "Driver change interrupted",
			Dock = DockStyle.Top,
			Height = 38,
			ForeColor = base.AccentColor,
			TextAlign = ContentAlignment.MiddleLeft
		};
		Font headingFont = new Font(Font.FontFamily, 16f, FontStyle.Bold);
		label.Font = headingFont;
		label.Disposed += delegate
		{
			headingFont.Dispose();
		};
		Label label2 = new Label
		{
			Text = Adapter.Model(id),
			Dock = DockStyle.Top,
			Height = 30,
			ForeColor = grey
		};
		string text = ((state == Binding.WinUSB) ? "WinUSB" : ((state == Binding.Xbox) ? "XBOX" : "Unverified"));
		Label label3 = new Label
		{
			Text = "Current driver   " + text,
			Dock = DockStyle.Top,
			Height = 30,
			ForeColor = ice
		};
		string text2 = ((state == Binding.WinUSB) ? "Windows reports that this adapter is using WinUSB. Keep it for Rhythm Input or switch back to the XBOX driver." : ((state == Binding.Xbox) ? "Windows reports that this adapter is using the XBOX driver. You can close this notice." : "Reconnect the same adapter and select Rescan so Rhythm Input can verify its driver."));
		Label label4 = new Label
		{
			Text = text2,
			Dock = DockStyle.Fill,
			UseMnemonic = false,
			ForeColor = grey
		};
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			Height = 38,
			FlowDirection = FlowDirection.RightToLeft,
			WrapContents = false
		};
		AppButton appButton = new AppButton
		{
			Text = ((state == Binding.WinUSB) ? "Keep WinUSB" : "Dismiss"),
			Width = 115,
			Height = 30,
			BackColor = base.AccentColor
		};
		appButton.Click += delegate
		{
			if (path != null && !DriverChangeRecord.Dismiss(path))
			{
				DarkPrompt.Show(this, "Could not dismiss the recovery notice. Try again after the driver operation finishes.");
			}
			else
			{
				CloseDriverRecovery();
				if (!debugMode)
				{
					Detect();
				}
			}
		};
		flowLayoutPanel.Controls.Add(appButton);
		if (state != Binding.Xbox)
		{
			AppButton appButton2 = new AppButton
			{
				Text = ((state == Binding.WinUSB) ? "REVERT TO XBOX DRIVER" : "Rescan"),
				Width = 180,
				Height = 30
			};
			appButton2.Click += async delegate
			{
				if (debugMode)
				{
					CloseDriverRecovery();
				}
				else if (state == Binding.Other)
				{
					Detect();
				}
				else if (!busy && !changingDriver && adapter != null)
				{
					CloseDriverRecovery();
					await RunDriverAction(adapter);
				}
			};
			flowLayoutPanel.Controls.Add(appButton2);
		}
		panel.Controls.AddRange(new Control[6] { label4, flowLayoutPanel, label3, label2, label, panel2 });
		base.Controls.Add(panel);
		LayoutDriverRecovery();
		panel.BringToFront();
	}

	private void CloseDriverRecovery()
	{
		Panel panel = driverRecovery;
		driverRecovery = null;
		recoveryPath = null;
		recoveryId = null;
		panel?.Dispose();
	}

	private void LayoutDriverRecovery()
	{
		if (driverRecovery != null)
		{
			int h = Math.Min(300, LayoutHeight - 175 - 18);
			driverRecovery.Bounds = ViewRect(30, 175, 754, h);
		}
	}

	private void UpdateDrops()
	{
		DropMeter dropMeter = drops;
		int? id = current?.Id;
		long missed = current?.Missed ?? 0;
		Instrument instrument = current;
		dropMeter.Update(id, missed, (instrument != null && instrument.HistoryAvailable) || debugMode);
	}

	private string LearnLabel()
	{
		string text = profile.Keys[learning].Name + " → Waiting";
		if (!singleRemap)
		{
			return $"{Array.IndexOf(tileOrder, learning) + 1}/{draft.Length}  {text}";
		}
		return text;
	}

	private void BeginLearn(int? key = null)
	{
		if (current == null || profile == null)
		{
			return;
		}
		if (InPsMapping && (!mappingRequested || (!debugMode && (!sessions.TryGetValue(selectedPs, out var value) || value.InstrumentId == 0))))
		{
			DarkPrompt.Show(this, "Turn Mappings ON and wait for the first input.");
			return;
		}
		StopReordering();
		singleRemap = key.HasValue;
		learnId = current.Id;
		draft = profile.Copy();
		if (debugMode)
		{
			heldKey = -1;
			PreviewInputs();
		}
		else
		{
			Instruments.Listen((InPsMapping && selectedPs != null && sessions.TryGetValue(selectedPs, out var value2)) ? value2.InstrumentId : learnId);
		}
		actions[0].Text = "Cancel Remap";
		Button button = actions[1];
		bool enabled = (resetLayoutButton.Enabled = false);
		button.Enabled = enabled;
		CheckBox checkBox = rpcGuitar;
		AppButton appButton = righty;
		bool flag2 = (lefty.Enabled = false);
		enabled = (appButton.Enabled = flag2);
		checkBox.Enabled = enabled;
		learning = key ?? tileOrder[0];
		CheckBox checkBox2 = rpcDrums;
		CheckBox checkBox3 = drums;
		flag2 = (profileRow.Enabled = false);
		enabled = (checkBox3.Enabled = flag2);
		checkBox2.Enabled = enabled;
		ArmStep();
	}

	private void ArmStep()
	{
		baseline = (byte[])current.Data.Clone();
		learnReady = current.Count > 0;
		nextInput = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 8;
		for (int i = 2; i < actions.Count; i++)
		{
			Button button = actions[i];
			bool flag = (button.Enabled = i == learning + 2);
			button.Text = (flag ? (singleRemap ? "Cancel" : "Skip") : "Remap");
			button.BackColor = (flag ? AppButton.Green : edge);
		}
	}

	private void StopLearn()
	{
		if (learning < 0)
		{
			return;
		}
		learning = -1;
		singleRemap = false;
		CheckBox checkBox = rpcDrums;
		CheckBox checkBox2 = drums;
		bool flag = (profileRow.Enabled = true);
		bool enabled = (checkBox2.Enabled = flag);
		checkBox.Enabled = enabled;
		if (!debugMode)
		{
			Instruments.Listen(0);
		}
		if (actions.Count >= 2)
		{
			actions[0].Text = "Remap Instrument";
			Button button = actions[1];
			enabled = (resetLayoutButton.Enabled = true);
			button.Enabled = enabled;
			CheckBox checkBox3 = rpcGuitar;
			AppButton appButton = righty;
			flag = (lefty.Enabled = true);
			enabled = (appButton.Enabled = flag);
			checkBox3.Enabled = enabled;
			for (int i = 2; i < actions.Count; i++)
			{
				actions[i].Enabled = true;
				actions[i].Text = "Remap";
				actions[i].BackColor = edge;
			}
		}
	}

	private void Advance(int output)
	{
		if (learning < 0)
		{
			return;
		}
		draft[learning] = output;
		int num = Array.IndexOf(tileOrder, learning) + 1;
		if (!singleRemap && num < tileOrder.Length)
		{
			learning = tileOrder[num];
			ArmStep();
			return;
		}
		Bindings bindings = profile;
		int[] array = draft;
		StopLearn();
		string[] array2 = bindings.Conflicts(array);
		if (array2.Length == 0 || DarkPrompt.Show(this, "Keep duplicate assignments?\n\n" + string.Join("\n", array2), "Duplicate mapping", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
		{
			SaveProfile(bindings, array);
		}
	}

	private void SaveProfile(Bindings p, int[] values)
	{
		try
		{
			p.Save(values);
			if (p == profile)
			{
				targets = p.Copy();
			}
		}
		catch (Exception ex)
		{
			DarkPrompt.Show(this, ex.Message, "Cannot save mappings");
		}
	}

	private void ResetProfile()
	{
		Bindings bindings = profile;
		if (bindings != null && DarkPrompt.Show(this, "Reset all mappings for this instrument profile?", "Reset Mappings", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
		{
			SaveProfile(bindings, Enumerable.Range(0, bindings.Keys.Length).ToArray());
		}
	}

	private void LearnStep()
	{
		if (learning < 0)
		{
			return;
		}
		if (current == null || current.Id != learnId || (InPsMapping && !mappingRequested))
		{
			StopLearn();
		}
		else
		{
			if (current.Count == 0)
			{
				return;
			}
			if (!learnReady)
			{
				ArmStep();
				return;
			}
			if (!debugMode)
			{
				byte[][] array = Instruments.Pending();
				foreach (byte[] frame in array)
				{
					if (DetectGesture(frame))
					{
						return;
					}
				}
			}
			DetectGesture(current.Data);
		}
	}

	private bool DetectGesture(byte[] frame)
	{
		bool flag = Stopwatch.GetTimestamp() >= nextInput;
		for (int i = 0; i < profile.Keys.Length; i++)
		{
			Bindings.Key key = profile.Keys[i];
			if (key.Group == profile.Keys[learning].Group && (!(key.Name == "Stick Click") || frame[6] == 0))
			{
				int num = key.Read(baseline);
				int num2 = key.Read(frame);
				if (((key.Group != 0) ? (Math.Abs(num2 - num) >= ((key.Group == 1) ? 40 : 9000)) : (num == 0 && num2 != 0)) && flag)
				{
					Advance(i);
					return true;
				}
			}
		}
		if (profile.Keys[learning].Group == 0 || !flag)
		{
			baseline = (byte[])frame.Clone();
		}
		return false;
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys key)
	{
		if (key == Keys.Escape && dismissDriverQuestion != null)
		{
			dismissDriverQuestion();
			return true;
		}
		if (key == Keys.Escape && dragKey >= 0)
		{
			StopReordering();
			return true;
		}
		if (key == Keys.Escape && learning >= 0)
		{
			StopLearn();
			return true;
		}
		return base.ProcessCmdKey(ref msg, key);
	}

	internal static void NumberDuplicates(Instrument[] all)
	{
		foreach (IGrouping<string, Instrument> item in from i in all
			group i by i.Name)
		{
			int num = 0;
			foreach (Instrument item2 in item.OrderBy((Instrument i) => Math.Abs(i.Id)))
			{
				item2.Number = ((item.Count() != 1) ? (++num) : 0);
			}
		}
	}

	private void InitProfiles()
	{
		setups = new ProfileStore("All Instruments v1", debugMode);
		base.Controls.Add(profileRow);
		base.Controls.Add(drums);
		base.Controls.Add(rpcDrums);
		profileRow.Controls.Add(new Label
		{
			Text = "PROFILE",
			Left = 0,
			Top = 0,
			Width = 130,
			Height = 19,
			ForeColor = grey,
			Font = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel)
		});
		profileRow.Controls.Add(profileNames);
		profileNames.TabStop = false;
		profileRow.Controls.Add(profileDisplay);
		profileDisplay.BringToFront();
		profileDisplay.Controls.AddRange(new Control[2] { profileEditor, profileArrow });
		FlatButtonAppearance flatAppearance = profileArrow.FlatAppearance;
		Color mouseDownBackColor = (profileArrow.FlatAppearance.MouseOverBackColor = edge);
		flatAppearance.MouseDownBackColor = mouseDownBackColor;
		profileArrow.MouseDown += delegate(object s, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left)
			{
				profileNames.ToggleFromPointer();
			}
		};
		profileNames.PopupVisibilityChanged += delegate
		{
			profileArrow.Text = (profileNames.PopupOpen ? "▲" : "▼");
		};
		profileDisplay.Click += delegate
		{
			profileEditor.Focus();
		};
		profileEditor.KeyDown += delegate(object s, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.F4 || (e.Alt && e.KeyCode == Keys.Down))
			{
				profileNames.TogglePopup();
				e.SuppressKeyPress = true;
			}
		};
		profileEditor.TextChanged += delegate
		{
			if (profileNames.Text != profileEditor.Text)
			{
				profileNames.Text = profileEditor.Text;
			}
		};
		profileNames.TextChanged += delegate
		{
			if (profileEditor.Text != profileNames.Text)
			{
				profileEditor.Text = profileNames.Text;
				profileEditor.Select(profileEditor.TextLength, 0);
			}
		};
		ActionButton(profileRow, "Load", 173, 18, 54, delegate
		{
			ProfileAction("Load");
		});
		ActionButton(profileRow, "Save", 235, 18, 54, delegate
		{
			ProfileAction("Save");
		}, primary: true);
		deleteProfile = ActionButton(profileRow, "Delete", 297, 18, 60, delegate
		{
			ProfileAction("Delete");
		});
		ActionButton(profileRow, "Export", 365, 18, 65, delegate
		{
			ProfileAction("Export");
		});
		ActionButton(profileRow, "Import", 438, 18, 65, delegate
		{
			ProfileAction("Import");
		});
		profileNames.TextChanged += delegate
		{
			deleteProfile.Enabled = !IsUser(profileNames.Text.Trim()) && !ProfileStore.IsDefault(profileNames.Text.Trim()) && profileNames.Text.Trim().Length > 0;
		};
	}

	private void DisplayProfiles(Bindings next)
	{
		if (displayed == next)
		{
			return;
		}
		profileNames.ClosePopup();
		displayed = next;
		profileRow.Visible = next != null;
		if (next != null)
		{
			string name = current.Name;
			if (!stores.TryGetValue(name, out store))
			{
				stores[name] = (store = new ProfileStore(name, debugMode));
			}
			RefreshNames(activeSetup);
			if (profileNames.ContainsFocus || profileDisplay.ContainsFocus)
			{
				FocusInstrumentToolbar();
			}
		}
	}

	protected override void OnActivated(EventArgs e)
	{
		base.OnActivated(e);
		profileNames.ClearAutomaticSelection();
	}

	protected override void OnDeactivate(EventArgs e)
	{
		base.OnDeactivate(e);
		if (profileNames.IsHandleCreated && profileNames.SelectionLength > 0)
		{
			profileNames.SelectionLength = 0;
		}
		if (profileEditor.IsHandleCreated && profileEditor.SelectionLength > 0)
		{
			profileEditor.SelectionLength = 0;
		}
	}

	private static bool IsUser(string name)
	{
		return string.Equals(name, "USER", StringComparison.OrdinalIgnoreCase);
	}

	private string ProfileLabel(string key)
	{
		object obj;
		if (!ProfileStore.IsDefault(key))
		{
			if (!IsUser(key))
			{
				return key;
			}
			obj = customUserLabel;
			if (obj == null)
			{
				return key;
			}
		}
		else
		{
			obj = "USER";
		}
		return (string)obj;
	}

	private void RefreshNames(string name)
	{
		try
		{
			string[] source = (from n in (from n in setups.Names().Concat(store.Names())
					where !ProfileStore.IsDefault(n)
					select n).Distinct(StringComparer.OrdinalIgnoreCase)
				orderby n
				select n).ToArray();
			customUserLabel = null;
			if (source.Any(IsUser))
			{
				int num = 2;
				do
				{
					customUserLabel = "User " + num++;
				}
				while (source.Contains(customUserLabel, StringComparer.OrdinalIgnoreCase));
			}
			profileNames.ClosePopup();
			profileNames.BeginUpdate();
			try
			{
				profileNames.Items.Clear();
				profileNames.Items.Add("USER");
				ComboBox.ObjectCollection items = profileNames.Items;
				object[] items2 = source.Select(ProfileLabel).ToArray();
				items.AddRange(items2);
				profileNames.Text = ProfileLabel(name);
			}
			finally
			{
				profileNames.EndUpdate();
			}
			profileNames.Select(profileNames.Text.Length, 0);
			deleteProfile.Enabled = !ProfileStore.IsDefault(name) && name.Length > 0;
		}
		catch (Exception ex)
		{
			DarkPrompt.Show(this, ex.Message, "Cannot list profiles");
		}
	}

	private bool ConfirmProfile(string message)
	{
		return DarkPrompt.Show(this, message, "Rhythm Input", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
	}

	private void ProfileAction(string action)
	{
		if (profile == null || store == null || learning >= 0)
		{
			return;
		}
		Bindings bindings = profile;
		ProfileStore profileStore = store;
		string name = profileNames.Text.Trim();
		try
		{
			if (action == "Import")
			{
				using (OpenFileDialog openFileDialog = new OpenFileDialog
				{
					Filter = "Rhythm Input profiles (*.riprofile)|*.riprofile",
					Title = "Import profile"
				})
				{
					if (openFileDialog.ShowDialog(this) == DialogResult.OK)
					{
						int[] values = ReadSetup(openFileDialog.FileName, out name);
						if (ProfileStore.IsDefault(name) || IsUser(name))
						{
							name = "Imported User";
						}
						if ((!setups.Exists(name) && !profileStore.Exists(name)) || ConfirmProfile("Replace the saved profile “" + name + "”?"))
						{
							setups.Save(name, values);
							RefreshNames(name);
						}
					}
					return;
				}
			}
			ProfileStore.Validate(name);
			string text = (ProfileStore.IsDefault(name) ? "USER" : name);
			if (IsUser(name))
			{
				name = "Default";
			}
			else if (string.Equals(name, customUserLabel, StringComparison.OrdinalIgnoreCase))
			{
				name = "USER";
			}
			bool flag = ProfileStore.IsDefault(name);
			if (flag)
			{
				name = "Default";
			}
			bool flag2 = setups.Exists(name);
			bool flag3 = !flag && !flag2 && profileStore.Exists(name);
			if (action == "Save")
			{
				if (((flag2 || flag3 || flag) && !ConfirmProfile("Replace “" + text + "” with all instrument mappings, rates and app settings?")) || bindings != profile)
				{
					return;
				}
				int[] values2 = CaptureSetup();
				setups.Save(name, values2);
				if (activeSetup == "Default")
				{
					defaultSetup = values2;
				}
				activeSetup = name;
				foreach (Bindings value in working.Values)
				{
					value.LoadProfile(name, value.Copy());
				}
			}
			else if (action == "Delete")
			{
				if (flag || (!flag2 && !flag3))
				{
					throw new InvalidOperationException("Select a saved custom profile to delete.");
				}
				if (!ConfirmProfile("Delete the saved profile “" + text + "”?") || bindings != profile)
				{
					return;
				}
				if (flag3)
				{
					profileStore.Delete(name);
				}
				else
				{
					setups.Delete(name);
				}
				if (string.Equals(name, activeSetup, StringComparison.OrdinalIgnoreCase))
				{
					activeSetup = "Default";
					SetAccent(UserColor());
					foreach (Bindings value2 in working.Values)
					{
						value2.LoadProfile("Default", value2.Copy());
					}
				}
			}
			else
			{
				if (!flag2 && !flag3 && !flag)
				{
					throw new InvalidOperationException("Save this profile first.");
				}
				if (flag3)
				{
					if (action == "Export")
					{
						throw new InvalidOperationException("Load this older mapping and save it as a full profile before exporting.");
					}
					bindings.LoadProfile(name, profileStore.Load(name));
					targets = bindings.Copy();
					RefreshNames(name);
					InvalidateMappingTiles();
					return;
				}
				int[] array = (flag2 ? setups.Load(name) : (defaultSetup ?? CaptureSetup()));
				if (action == "Export")
				{
					using SaveFileDialog saveFileDialog = new SaveFileDialog
					{
						Filter = "Rhythm Input profiles (*.riprofile)|*.riprofile",
						DefaultExt = "riprofile",
						AddExtension = true,
						FileName = string.Concat(string.Concat(text.Select((char c) => (!Path.GetInvalidFileNameChars().Contains(c)) ? c : '_')), ".riprofile")
					};
					if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
					{
						ExportSetup(saveFileDialog.FileName, text, array);
					}
					return;
				}
				DecodeSetup(array);
				if ((array[1] != 0 && OtherStartupTarget() && !ConfirmProfile("Windows currently starts another copy of Rhythm Input. Switch startup to this copy?")) || (array[1] != 0 != autoStart && !debugMode && !CaptureLifetime.UsesIsolatedData && !ConfirmProfile("Loading this setup will turn Windows auto-start " + ((array[1] != 0) ? "ON" : "OFF") + " for Rhythm Input. Continue?")) || bindings != profile)
				{
					return;
				}
				if (activeSetup == "Default")
				{
					defaultSetup = CaptureSetup();
				}
				RestoreSetup(name, array);
			}
			targets = bindings.Copy();
			RefreshNames(activeSetup);
			InvalidateMappingTiles();
		}
		catch (Exception ex)
		{
			DarkPrompt.Show(this, ex.Message, action + " profile", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
		}
	}

	private uint ReadRate(int index)
	{
		if (index != 2)
		{
			if (!debugMode || previewRates[index] == 0)
			{
				return InstrumentTiming.Get(index);
			}
			return previewRates[index];
		}
		return ReadRate(1);
	}

	private void WriteRate(int index, uint rate)
	{
		if (index == 2)
		{
			index = 1;
		}
		if (debugMode)
		{
			previewRates[index] = rate;
		}
		else
		{
			InstrumentTiming.Set(index, rate);
		}
	}

	internal static string RateOption(int index, uint rate)
	{
		return rate + " Hz" + ((rate == InstrumentTiming.Default(index)) ? " (DEFAULT)" : "");
	}

	private void AddRate(Form dialog, int index, int y, string name)
	{
		RateField field = new RateField(this, index)
		{
			Left = 846,
			Width = 86,
			Font = Font,
			AccessibleName = name + " rate in Hz"
		};
		DarkMenu menu = new DarkMenu(this)
		{
			ShowImageMargin = false,
			Font = Font
		};
		uint[] presets = Presets;
		foreach (uint rate in presets)
		{
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(RateOption(index, rate));
			toolStripMenuItem.Click += delegate
			{
				field.Choose(rate);
			};
			menu.Items.Add(toolStripMenuItem);
		}
		bool dismissClick = false;
		Button button = ActionButton(dialog, "▼", 933, y, 32, delegate
		{
			if (dismissClick)
			{
				dismissClick = false;
			}
			else if (menu.Visible)
			{
				menu.Close();
			}
			else
			{
				menu.Show(dialog, new Point(846, y + 28));
			}
		});
		menu.Closing += delegate(object s, ToolStripDropDownClosingEventArgs e)
		{
			dismissClick = e.CloseReason == ToolStripDropDownCloseReason.AppClicked && Control.MouseButtons == MouseButtons.Left && button.ClientRectangle.Contains(button.PointToClient(Control.MousePosition));
		};
		menu.Opened += delegate
		{
			button.Text = "▲";
		};
		menu.Closed += delegate
		{
			button.Text = "▼";
		};
		((AppButton)button).HasDropdownArrow = true;
		FlatButtonAppearance flatAppearance = button.FlatAppearance;
		Color mouseOverBackColor = (button.FlatAppearance.MouseDownBackColor = button.BackColor);
		flatAppearance.MouseOverBackColor = mouseOverBackColor;
		button.MouseUp += delegate
		{
			dismissClick = false;
		};
		button.MouseLeave += delegate
		{
			dismissClick = false;
		};
		button.KeyDown += delegate
		{
			dismissClick = false;
		};
		button.Height = 28;
		button.ForeColor = DarkWindow.Ink;
		button.AccessibleName = name + " presets";
		dialog.Controls.Add(field);
		field.Top = y + (button.Height - field.Height) / 2;
		dialog.Disposed += delegate
		{
			menu.Dispose();
		};
	}

	private Button ActionButton(Control host, string name, int x, int y, int width, Action click, bool primary = false, bool mapping = false)
	{
		AppButton appButton = new AppButton
		{
			Text = name,
			Left = x,
			Top = y,
			Width = width,
			Height = 31,
			FlatStyle = FlatStyle.Flat,
			UsesAccent = (primary && !mapping),
			BackColor = ((!primary) ? edge : (mapping ? AppButton.Green : base.AccentColor)),
			UseVisualStyleBackColor = false
		};
		appButton.FlatAppearance.BorderSize = 0;
		appButton.Click += delegate
		{
			click();
		};
		host.Controls.Add(appButton);
		return appButton;
	}

	private Rectangle RemapBounds(Rectangle tile)
	{
		return new Rectangle(tile.Left, tile.Bottom + 1, tile.Width, 69 - tile.Height - 2 - 1);
	}

	private Rectangle SlotRect(int i)
	{
		int colorCount = ColorCount;
		int num2;
		int num3;
		int num4;
		if (i < colorCount)
		{
			int num = colorCount switch
			{
				6 => 6, 
				7 => 3, 
				_ => 5, 
			};
			num2 = ((i >= num) ? 1 : 0);
			num3 = ((num2 == 0) ? i : (i - num));
			num4 = ((num2 == 0) ? num : (colorCount - num));
		}
		else
		{
			int num5 = i - colorCount;
			num4 = 6;
			num3 = num5 % 6;
			num2 = ((colorCount == 6) ? 1 : 2) + num5 / 6;
		}
		int num6 = num3 * 756 / num4;
		int num7 = (num3 + 1) * 756 / num4;
		return new Rectangle(30 + num6, 222 + num2 * 69 + ((i >= colorCount) ? 12 : 0), num7 - num6 - 2, 42);
	}

	private void SetProfile(string type)
	{
		Bindings bindings = ((type == null) ? null : (debugMode ? PreviewProfile(type) : (current.Mapping ?? Bindings.For(type))));
		DisplayProfiles(bindings);
		if (bindings == profile)
		{
			return;
		}
		StopReordering();
		StopLearn();
		resetLayoutButton?.Dispose();
		resetLayoutButton = null;
		foreach (Button action in actions)
		{
			action.Dispose();
		}
		actions.Clear();
		profile = bindings;
		if (profile == null)
		{
			UpdateHandButtons();
			return;
		}
		SelectOrder();
		targets = profile.Copy();
		resetLayoutButton = ActionButton(this, "Reset Layout", 400, 183, 108, ResetLayout);
		actions.Add(ActionButton(this, "Remap Instrument", 516, 183, 130, delegate
		{
			if (learning < 0)
			{
				BeginLearn();
			}
			else
			{
				StopLearn();
			}
		}, primary: true));
		actions.Add(ActionButton(this, "Reset Mappings", 654, 183, 130, ResetProfile));
		for (int num = 0; num < targets.Length; num++)
		{
			int index = num;
			Rectangle rectangle = RemapBounds(Tile(num));
			Button button = ActionButton(this, "Remap", rectangle.Left, rectangle.Top, rectangle.Width, delegate
			{
				if (learning < 0)
				{
					BeginLearn(index);
				}
				else if (learning == index)
				{
					if (singleRemap)
					{
						StopLearn();
					}
					else
					{
						Advance(draft[index]);
					}
				}
			});
			button.Height = rectangle.Height;
			EnableReordering(button, index);
			button.TabIndex = actions[1].TabIndex + 1 + Array.IndexOf(tileOrder, index);
			button.AccessibleName = "Remap " + profile.Keys[num].Name;
			actions.Add(button);
		}
		FitControls();
	}

	private int Pixels(int n)
	{
		return (int)Math.Round((float)n * viewScale);
	}

	private Point ViewPoint(int x, int y)
	{
		return new Point(viewX + Pixels(x), viewY + Pixels(y));
	}

	private Point LogicalPoint(Point p)
	{
		return new Point((int)Math.Floor((float)(p.X - viewX) / viewScale), (int)Math.Floor((float)(p.Y - viewY) / viewScale));
	}

	private Rectangle ViewRect(int x, int y, int w, int h)
	{
		return new Rectangle(viewX + Pixels(x), viewY + Pixels(y), Math.Max(1, Pixels(x + w) - Pixels(x)), Math.Max(1, Pixels(y + h) - Pixels(y)));
	}

	private void InitResize()
	{
		MinimumSize = SizeFromClientSize(new Size(733, 476));
		base.ResizeRedraw = true;
		resizeReady = true;
		base.ClientSizeChanged += delegate
		{
			list.ClosePopup();
			driverList.ClosePopup();
			profileNames.ClosePopup();
			ContextMenuStrip contextMenuStrip = settingsMenu;
			if (contextMenuStrip != null && contextMenuStrip.Visible)
			{
				settingsMenu.Close();
			}
			foreach (Control key in layoutItems.Keys)
			{
				if (key is DarkCombo { IsHandleCreated: not false, DroppedDown: not false } darkCombo)
				{
					darkCombo.DroppedDown = false;
				}
			}
			FitControls();
		};
		FitControls();
	}

	private void DisposeResize()
	{
		resizeReady = false;
		foreach (LayoutItem value in layoutItems.Values)
		{
			value.Scaled?.Dispose();
		}
		layoutItems.Clear();
	}

	private void FitControls()
	{
		if (!resizeReady || fitting || base.IsDisposed || base.Disposing || base.WindowState == FormWindowState.Minimized)
		{
			return;
		}
		fitting = true;
		SuspendLayout();
		profileRow.SuspendLayout();
		try
		{
			int num = (fittedHeight = LayoutHeight);
			viewScale = Math.Max(0.7f, Math.Min((float)base.ClientSize.Width / 814f, (float)base.ClientSize.Height / (float)num));
			viewX = (base.ClientSize.Width - Pixels(814)) / 2;
			viewY = (base.ClientSize.Height - Pixels(num)) / 2;
			foreach (Control control in base.Controls)
			{
				if (control != compatibleInstrumentsCover && control != driverQuestion && control != driverRecovery)
				{
					FitControl(control, top: true);
				}
			}
			LayoutCompatibleInstrumentsCover();
			LayoutDriverQuestion();
			LayoutDriverRecovery();
			foreach (Control control2 in profileRow.Controls)
			{
				FitControl(control2, top: false);
			}
			profileDisplay.Bounds = profileNames.Bounds;
			profileEditor.Font = profileNames.Font;
			int menuArrowWidth = profileNames.MenuArrowWidth;
			profileEditor.SetBounds(3, (profileDisplay.Height - profileEditor.PreferredHeight) / 2, Math.Max(1, profileDisplay.Width - menuArrowWidth - 6), profileEditor.PreferredHeight);
			profileArrow.Bounds = new Rectangle(profileDisplay.Width - menuArrowWidth, 0, menuArrowWidth, profileDisplay.Height);
			noInstrumentField.Bounds = list.Bounds;
		}
		finally
		{
			profileRow.ResumeLayout(performLayout: false);
			ResumeLayout(performLayout: false);
			fitting = false;
		}
		Invalidate();
	}

	private void FitControl(Control c, bool top)
	{
		if (c.IsDisposed)
		{
			return;
		}
		if (!layoutItems.TryGetValue(c, out var item))
		{
			item = new LayoutItem
			{
				Original = c.Bounds,
				BaseFont = c.Font,
				ListWidth = ((c as ComboBox)?.DropDownWidth ?? 0)
			};
			layoutItems.Add(c, item);
			c.Disposed += delegate
			{
				if (layoutItems.Remove(c))
				{
					item.Scaled?.Dispose();
				}
			};
		}
		if (c != profileRow && item.Scale != viewScale)
		{
			Font scaled = item.Scaled;
			Font baseFont = item.BaseFont;
			item.Scaled = ((viewScale == 1f) ? null : new Font(baseFont.FontFamily, baseFont.Size * viewScale, baseFont.Style, baseFont.Unit));
			c.Font = item.Scaled ?? baseFont;
			item.Scale = viewScale;
			scaled?.Dispose();
		}
		Rectangle original = item.Original;
		if (c == driverList || c == driverAction || c == previewUsbButton || c == psBack || c == psOn || c == psOff)
		{
			original.Y += MappingBottom - 580;
		}
		if (c == lefty || c == drums || c == rpcDrums)
		{
			original.X = AfterInstruments;
		}
		if (c == righty)
		{
			original.X = AfterInstruments + 31 + 8;
		}
		if (c == rpcGuitar)
		{
			original.X = AfterInstruments + 78;
		}
		if (waitingLayout)
		{
			if (c == settingsButton)
			{
				original.Location = new Point(AfterInstruments, 87);
			}
			if (c == debugButton)
			{
				original.Location = new Point(784 - original.Width, 18);
			}
		}
		Rectangle bounds = ViewRect(original.X, original.Y, original.Width, original.Height);
		if (!top)
		{
			bounds.Offset(-viewX, -viewY);
		}
		if (c is DarkCombo darkCombo)
		{
			darkCombo.SetBounds(bounds.X, bounds.Y, bounds.Width, darkCombo.Height, BoundsSpecified.Location | BoundsSpecified.Width);
			int num = ((darkCombo is MenuCombo) ? darkCombo.Width : Math.Max(darkCombo.Width, Pixels(item.ListWidth)));
			if (darkCombo.DropDownWidth != num)
			{
				darkCombo.DropDownWidth = num;
			}
			if (darkCombo.IsHandleCreated && !darkCombo.DroppedDown)
			{
				darkCombo.SizePopup();
			}
		}
		else
		{
			c.Bounds = bounds;
		}
	}

	private Bindings SetupMapping(string model, string kind)
	{
		int num = Array.IndexOf(models, model);
		if (num < 0)
		{
			throw new InvalidDataException("Unknown instrument model.");
		}
		if (!working.TryGetValue(num, out var value))
		{
			value = (debugMode ? Bindings.Preview(kind) : Bindings.ForDevice(kind));
			working[num] = value;
		}
		return value;
	}

	private void TrackMappings(Instrument[] all)
	{
		foreach (Instrument instrument in all)
		{
			int num = Array.IndexOf(models, instrument.Name);
			if (num < 0 || instrument.Mapping == null || working.ContainsValue(instrument.Mapping))
			{
				continue;
			}
			while (true)
			{
				if (!working.TryGetValue(num, out var live) || !all.Any((Instrument x) => x.Mapping == live))
				{
					break;
				}
				num += 10;
			}
			if (working.TryGetValue(num, out var value))
			{
				instrument.Mapping.LoadProfile(activeSetup, value.Copy());
			}
			else if (activeSetup != "Default")
			{
				instrument.Mapping.LoadProfile(activeSetup, working[num % 10].Copy());
			}
			working[num] = instrument.Mapping;
		}
	}

	private int[] CaptureSetup()
	{
		for (int i = 0; i < models.Length; i++)
		{
			SetupMapping(models[i], kinds[i]);
		}
		int item = (rpcDrums.Checked ? 2 : (drums.Checked ? 1 : 0)) | (rpcGuitar.Checked ? 4 : 0);
		List<int> list = new List<int>
		{
			2,
			autoStart ? 1 : 0,
			startMode,
			toTray ? 1 : 0,
			showDebug ? 1 : 0,
			item
		};
		for (int j = 0; j < 7; j++)
		{
			list.Add((int)ReadRate(j));
		}
		list.Add(base.AccentColor.ToArgb() & 0xFFFFFF);
		foreach (KeyValuePair<int, Bindings> item2 in working.OrderBy((KeyValuePair<int, Bindings> x) => x.Key))
		{
			int[] value;
			bool flag = customOrders.TryGetValue(item2.Key, out value);
			int num = item2.Key;
			if (flag && leftySlots.Contains(num) != HasLeftHandOrder(value))
			{
				num += 2560;
			}
			list.Add(flag ? (~num) : num);
			list.AddRange(item2.Value.Copy());
			if (flag)
			{
				list.AddRange(value);
			}
		}
		return list.ToArray();
	}

	private static Dictionary<int, int[]> DecodeSetup(int[] data, Dictionary<int, int[]> orders = null, HashSet<int> leftHands = null)
	{
		if (data.Length < 13 || (data[0] != 1 && (data[0] != 2 || data.Length < 14 || (uint)data[13] > 16777215u)) || data[2] < 0 || data[2] > 2 || (uint)data[5] > 6u || (data[5] & 3) == 3 || new int[3] { 1, 3, 4 }.Any((int i) => data[i] < 0 || data[i] > 1) || data.Skip(6).Take(7).Any((int x) => x < 1 || x > 9999))
		{
			throw new InvalidDataException("Invalid profile settings.");
		}
		Dictionary<int, int[]> dictionary = new Dictionary<int, int[]>();
		int num = ((data[0] == 2) ? 14 : 13);
		while (num < data.Length)
		{
			int num2 = data[num++];
			bool num3 = num2 < 0;
			if (num3)
			{
				num2 = ~num2;
			}
			bool flag = num3 && num2 >= 2560;
			if (flag)
			{
				num2 -= 2560;
			}
			if (num2 < 0 || num2 >= 2560 || dictionary.ContainsKey(num2))
			{
				throw new InvalidDataException("Invalid instrument slot.");
			}
			Bindings bindings = Bindings.Preview(kinds[num2 % 10]);
			int[] array = data.Skip(num).Take(bindings.Keys.Length).ToArray();
			bindings.LoadProfile("Check", array);
			dictionary.Add(num2, array);
			num += array.Length;
			if (num3)
			{
				int[] array2 = data.Skip(num).Take(array.Length).ToArray();
				if (!array2.OrderBy((int x) => x).SequenceEqual(Enumerable.Range(0, array.Length)))
				{
					throw new InvalidDataException("Invalid mapping layout.");
				}
				orders?.Add(num2, array2);
				if (HasLeftHandOrder(array2) != flag)
				{
					leftHands?.Add(num2);
				}
				num += array.Length;
			}
		}
		for (int num4 = 0; num4 < 10; num4++)
		{
			if (!dictionary.ContainsKey(num4))
			{
				throw new InvalidDataException("Missing instrument.");
			}
		}
		return dictionary;
	}

	private void ApplySetup(string name, int[] data)
	{
		Dictionary<int, int[]> dictionary = new Dictionary<int, int[]>();
		HashSet<int> hashSet = new HashSet<int>();
		Dictionary<int, int[]> dictionary2 = DecodeSetup(data, dictionary, hashSet);
		for (int i = 0; i < 7; i++)
		{
			if (i != 2 && ReadRate(i) != data[i + 6])
			{
				WriteRate(i, (uint)data[i + 6]);
			}
		}
		ApplyPreferences(data[1] != 0, data[2], data[3] != 0, data[4] != 0, fromProfile: true);
		drums.Checked = (data[5] & 3) == 1;
		rpcDrums.Checked = (data[5] & 3) == 2;
		rpcGuitar.Checked = (data[5] & 4) != 0;
		foreach (int key in dictionary2.Keys)
		{
			if (!working.ContainsKey(key))
			{
				working[key] = Bindings.Preview(kinds[key % 10]);
			}
		}
		foreach (KeyValuePair<int, Bindings> item in working)
		{
			item.Value.LoadProfile(name, dictionary2.TryGetValue(item.Key, out var value) ? value : dictionary2[item.Key % 10]);
		}
		customOrders.Clear();
		leftySlots.Clear();
		foreach (KeyValuePair<int, int[]> item2 in dictionary)
		{
			customOrders.Add(item2.Key, item2.Value);
		}
		leftySlots.UnionWith(hashSet);
		RefreshOrder();
		activeSetup = name;
		SetAccent(SetupColor(data));
	}

	private void RestoreSetup(string name, int[] data)
	{
		DecodeSetup(data);
		int[] data2 = CaptureSetup();
		string name2 = activeSetup;
		try
		{
			ApplySetup(name, data);
		}
		catch
		{
			ApplySetup(name2, data2);
			throw;
		}
	}

	internal static void ExportSetup(string path, string name, int[] values)
	{
		ProfileStore.Validate(name);
		DecodeSetup(values);
		File.WriteAllLines(path, new string[2] { "Rhythm Input Profile v1", name }.Concat(values.Select((int v) => v.ToString(CultureInfo.InvariantCulture))));
	}

	internal static int[] ReadSetup(string path, out string name)
	{
		if (new FileInfo(path).Length > 1048576)
		{
			throw new InvalidDataException("Profile is too large.");
		}
		string[] array = File.ReadAllLines(path);
		if (array.Length < 3 || array[0] != "Rhythm Input Profile v1")
		{
			throw new InvalidDataException("Select a Rhythm Input profile file.");
		}
		name = array[1].Trim();
		ProfileStore.Validate(name);
		int[] array2 = (from v in array.Skip(2)
			select int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
		DecodeSetup(array2);
		return array2;
	}

	private void InitHandButtons()
	{
		base.Controls.Add(rpcGuitar);
		if (!debugMode)
		{
			rpcGuitar.CheckedChanged += delegate
			{
				BackendSettings.GuitarRpcS3 = rpcGuitar.Checked;
			};
		}
		lefty = (AppButton)ActionButton(this, "L", AfterInstruments, 87, 31, delegate
		{
			SetHand(left: true);
		});
		righty = (AppButton)ActionButton(this, "R", AfterInstruments + 31 + 8, 87, 31, delegate
		{
			SetHand(left: false);
		});
		righty.AccessibleName = "Righty";
		lefty.AccessibleName = "Lefty";
		AppButton appButton = righty;
		bool visible = (lefty.Visible = false);
		appButton.Visible = visible;
	}

	private void UpdateHandButtons()
	{
		bool fiveFretPage = FiveFretPage;
		CheckBox checkBox = rpcGuitar;
		AppButton appButton = righty;
		bool flag = (lefty.Visible = fiveFretPage);
		bool visible = (appButton.Visible = flag);
		checkBox.Visible = visible;
	}

	private void SetHand(bool left)
	{
		if (learning < 0 && profile != null && current != null && ColorCount == 10 && orderSlot >= 0)
		{
			StopReordering();
			if (left)
			{
				leftySlots.Add(orderSlot);
			}
			else
			{
				leftySlots.Remove(orderSlot);
			}
			ApplyHandOrder(left);
			StoreOrder();
		}
	}

	private void ApplyHandOrder(bool left)
	{
		for (int i = 0; i < 10; i += 5)
		{
			for (int j = 0; j < 5; j++)
			{
				tileOrder[i + j] = i + (left ? (4 - j) : j);
			}
		}
	}

	private static bool HasLeftHandOrder(int[] order)
	{
		return order.Take(10).SequenceEqual(new int[10] { 4, 3, 2, 1, 0, 9, 8, 7, 6, 5 });
	}

	internal static int[] DefaultOrder(string kind, int length)
	{
		IEnumerable<int> source = Enumerable.Range(0, length);
		if (!(kind == "Drums"))
		{
			return source.ToArray();
		}
		return source.Skip(4).Take(3).Concat(source.Take(4))
			.Concat(source.Skip(7))
			.ToArray();
	}

	private void SelectOrder()
	{
		orderSlot = (from pair in working
			where pair.Value == profile
			select pair.Key).DefaultIfEmpty(Array.IndexOf(models, current.Name)).First();
		if (customOrders.TryGetValue(orderSlot, out var value))
		{
			tileOrder = value.Where((int k) => k < ColorCount).Concat(value.Where((int k) => k >= ColorCount)).ToArray();
			customOrders[orderSlot] = tileOrder;
		}
		else
		{
			tileOrder = DefaultOrder(current.Kind, profile.Keys.Length);
		}
		UpdateHandButtons();
	}

	private Rectangle Tile(int key)
	{
		return SlotRect(Array.IndexOf(tileOrder, key));
	}

	private void ResetLayout()
	{
		if (learning < 0 && profile != null && current != null && orderSlot >= 0)
		{
			Bindings bindings = profile;
			int num = orderSlot;
			if (DarkPrompt.Show(this, "Reset the layout for this instrument profile? Your L or R choice will be kept.", "Reset Layout", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes && profile == bindings && current != null && orderSlot == num && learning < 0)
			{
				RestoreTileLayout();
			}
		}
	}

	private void RestoreTileLayout()
	{
		StopReordering();
		tileOrder = DefaultOrder(current.Kind, profile.Keys.Length);
		if (FiveFretPage)
		{
			ApplyHandOrder(leftySlots.Contains(orderSlot));
		}
		StoreOrder();
	}

	private void RefreshOrder()
	{
		if (profile == null || current == null || actions.Count != profile.Keys.Length + 2)
		{
			return;
		}
		SelectOrder();
		for (int i = 0; i < tileOrder.Length; i++)
		{
			Rectangle tile = Tile(i);
			Rectangle rectangle = RemapBounds(tile);
			Button button = actions[i + 2];
			if (layoutItems.TryGetValue(button, out var value))
			{
				value.Original = rectangle;
			}
			else
			{
				button.Bounds = rectangle;
			}
			FitControl(button, top: true);
			button.TabIndex = actions[1].TabIndex + 1 + Array.IndexOf(tileOrder, i);
		}
		InvalidateMappingTiles();
	}

	private void InvalidateMappingTiles()
	{
		if (profile != null && current != null)
		{
			int num = SlotRect(0).Top - 2;
			Invalidate(ViewRect(28, num, 758, MappingBottom - num));
		}
	}

	private bool SameSection(int a, int b)
	{
		if (a >= 0 && b >= 0)
		{
			return a < ColorCount == b < ColorCount;
		}
		return false;
	}

	private void SwapTiles(int a, int b)
	{
		if (a != b && learning < 0 && orderSlot >= 0 && SameSection(a, b))
		{
			int num = Array.IndexOf(tileOrder, a);
			int num2 = Array.IndexOf(tileOrder, b);
			if (num >= 0 && num2 >= 0)
			{
				tileOrder[num] = b;
				tileOrder[num2] = a;
				StoreOrder();
			}
		}
	}

	private void StoreOrder()
	{
		if (!leftySlots.Contains(orderSlot) && tileOrder.SequenceEqual(DefaultOrder(current.Kind, tileOrder.Length)))
		{
			customOrders.Remove(orderSlot);
		}
		else
		{
			customOrders[orderSlot] = tileOrder;
		}
		RefreshOrder();
	}

	private void EnableReordering(Button button, int key)
	{
		Rectangle threshold = Rectangle.Empty;
		button.MouseDown += delegate(object s, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left && learning < 0)
			{
				Size dragSize = SystemInformation.DragSize;
				threshold = new Rectangle(e.X - dragSize.Width / 2, e.Y - dragSize.Height / 2, dragSize.Width, dragSize.Height);
			}
		};
		button.MouseMove += delegate(object s, MouseEventArgs e)
		{
			if (button.Capture && e.Button == MouseButtons.Left && !threshold.IsEmpty && !threshold.Contains(e.Location) && learning < 0)
			{
				threshold = Rectangle.Empty;
				Point point = PointToClient(button.PointToScreen(e.Location));
				base.Capture = true;
				if (base.Capture)
				{
					dragKey = key;
					Cursor = Cursors.SizeAll;
					MarkDrop(point);
				}
			}
		};
	}

	private int HitMapping(Point point)
	{
		Point pt = LogicalPoint(point);
		for (int i = 0; i < tileOrder.Length; i++)
		{
			if (SameSection(dragKey, i))
			{
				Rectangle rectangle = Tile(i);
				rectangle.Height = 67;
				if (rectangle.Contains(pt))
				{
					return i;
				}
			}
		}
		return -1;
	}

	private void MarkDrop(Point point)
	{
		int num = HitMapping(point);
		if (dropKey != num)
		{
			dropKey = num;
			InvalidateMappingTiles();
		}
	}

	private void StopReordering()
	{
		if (dragKey >= 0 || pressedTile >= 0 || heldKey >= 0)
		{
			pressedTile = (heldKey = (dragKey = (dropKey = -1)));
			Cursor = Cursors.Default;
			base.Capture = false;
			InvalidateMappingTiles();
		}
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if (e.Button != MouseButtons.Left || profile == null || current == null || (!debugMode && learning >= 0))
		{
			return;
		}
		Point pt = LogicalPoint(e.Location);
		for (int i = 0; i < tileOrder.Length; i++)
		{
			if (!Tile(i).Contains(pt))
			{
				continue;
			}
			base.Capture = true;
			if (base.Capture)
			{
				if (learning < 0)
				{
					pressedTile = i;
					Size dragSize = SystemInformation.DragSize;
					tileThreshold = new Rectangle(e.X - dragSize.Width / 2, e.Y - dragSize.Height / 2, dragSize.Width, dragSize.Height);
				}
				if (debugMode)
				{
					heldKey = i;
					RefreshInputs();
				}
			}
			break;
		}
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		if (pressedTile >= 0 && base.Capture && e.Button == MouseButtons.Left && learning < 0 && !tileThreshold.Contains(e.Location))
		{
			dragKey = pressedTile;
			pressedTile = (heldKey = -1);
			Cursor = Cursors.SizeAll;
			if (debugMode)
			{
				RefreshInputs();
			}
		}
		if (dragKey >= 0)
		{
			MarkDrop(e.Location);
		}
		base.OnMouseMove(e);
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		if (dragKey >= 0 && e.Button == MouseButtons.Left)
		{
			int a = dragKey;
			int b = HitMapping(e.Location);
			StopReordering();
			SwapTiles(a, b);
		}
		else if (e.Button == MouseButtons.Left)
		{
			StopReordering();
		}
		base.OnMouseUp(e);
	}

	protected override void OnMouseCaptureChanged(EventArgs e)
	{
		if (!base.Capture)
		{
			StopReordering();
		}
		base.OnMouseCaptureChanged(e);
	}

	private void InitSettings(bool minimized)
	{
		try
		{
			if (!CaptureLifetime.UsesIsolatedData)
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
				autoStart = registryKey?.GetValue("Rhythm Input") != null;
			}
			if (File.Exists(Preferences))
			{
				string[] array = File.ReadAllLines(Preferences);
				if (array.Length == 3)
				{
					if (int.TryParse(array[0], out var result) && result >= 0 && result <= 2)
					{
						startMode = result;
					}
					toTray = array[1] == "True";
					showDebug = array[2] == "True";
				}
			}
		}
		catch (Exception ex)
		{
			CaptureLifetime.Log("Window settings " + ex.GetType().Name);
		}
		settingsMenu = new DarkMenu(this)
		{
			ShowCheckMargin = true,
			ShowImageMargin = false,
			Font = Font
		};
		string[] array2 = new string[6] { "Auto-Start Upon OS Boot", "Always Start Minimized (Tray)", "Always Start Minimized (Taskbar)", "Minimize To Tray", "Minimize to Taskbar", "Show Debug Mode" };
		choices = new ToolStripMenuItem[array2.Length];
		for (int i = 0; i < array2.Length; i++)
		{
			int index = i;
			if (i == 1 || i == 3 || i == 5)
			{
				settingsMenu.Items.Add(new ToolStripSeparator());
			}
			choices[i] = new ToolStripMenuItem(array2[i]);
			choices[i].Click += delegate
			{
				ChangeSetting(index);
			};
			settingsMenu.Items.Add(choices[i]);
		}
		choices[0].Visible = false;
        choices[5].Checked = showDebug;
		ToolStripMenuItem accessMenu = null;
		if (debugMode)
		{
			choices[5].Visible = false;
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("Preview failed driver change");
			toolStripMenuItem.DropDownItems.Add("WinUSB detected", null, delegate
			{
				PreviewDriverRecovery(Binding.WinUSB);
			});
			toolStripMenuItem.DropDownItems.Add("Driver unverified", null, delegate
			{
				PreviewDriverRecovery(Binding.Other);
			});
			settingsMenu.Items.Add(toolStripMenuItem);
			accessMenu = new ToolStripMenuItem("PlayStation access");
			settingsMenu.Items.Add(accessMenu);
			for (int num = 0; num < 4; num++)
			{
				int index2 = num;
				ToolStripItemCollection dropDownItems = accessMenu.DropDownItems;
				Access access = (Access)num;
				dropDownItems.Add(access.ToString(), null, delegate
				{
					simAccess.SelectedIndex = index2;
				});
			}
		}
		bool dismissClick = false;
		settingsButton = ActionButton(this, "Settings  ▼", 541, 139, 88, delegate
		{
			if (dismissClick)
			{
				dismissClick = false;
			}
			else if (settingsMenu.Visible)
			{
				settingsMenu.Close();
			}
			else
			{
				bool[] array3 = new bool[6]
				{
					autoStart,
					startMode == 1,
					startMode == 2,
					toTray,
					!toTray,
					showDebug
				};
				for (int j = 0; j < array3.Length; j++)
				{
					choices[j].Checked = array3[j];
				}
				if (debugMode)
				{
					accessMenu.Visible = InPsMapping;
					for (int k = 0; k < 4; k++)
					{
						((ToolStripMenuItem)accessMenu.DropDownItems[k]).Checked = k == simAccess.SelectedIndex;
					}
				}
				settingsMenu.Show(this, new Point(settingsButton.Left, settingsButton.Bottom + Pixels(2)));
			}
		});
		settingsMenu.Closing += delegate(object s, ToolStripDropDownClosingEventArgs e)
		{
			dismissClick = e.CloseReason == ToolStripDropDownCloseReason.AppClicked && Control.MouseButtons == MouseButtons.Left && settingsButton.ClientRectangle.Contains(settingsButton.PointToClient(Control.MousePosition));
		};
		settingsMenu.Opened += delegate
		{
			settingsButton.Text = "Settings  ▲";
		};
		settingsMenu.Closed += delegate
		{
			settingsButton.Text = "Settings  ▼";
		};
		((AppButton)settingsButton).HasDropdownArrow = true;
		FlatButtonAppearance flatAppearance = settingsButton.FlatAppearance;
		Color mouseOverBackColor = (settingsButton.FlatAppearance.MouseDownBackColor = settingsButton.BackColor);
		flatAppearance.MouseOverBackColor = mouseOverBackColor;
		settingsButton.MouseUp += delegate
		{
			dismissClick = false;
		};
		settingsButton.MouseLeave += delegate
		{
			dismissClick = false;
		};
		settingsButton.KeyDown += delegate
		{
			dismissClick = false;
		};
		if (debugMode)
		{
			return;
		}
		trayMenu = new DarkMenu(this);
		trayMenu.Items.Add("Open Rhythm Input", null, delegate
		{
			RestoreWindow();
		});
		trayMenu.Items.Add("Exit", null, delegate
		{
			Close();
		});
		tray = new NotifyIcon
		{
			Text = "Rhythm Input",
			Icon = appIcon,
			ContextMenuStrip = trayMenu
		};
		tray.DoubleClick += delegate
		{
			RestoreWindow();
		};
		opening = true;
		base.Shown += delegate
		{
			opening = false;
			if (startMode == 1 || (minimized && startMode == 0 && toTray))
			{
				BeginInvoke((Action)delegate
				{
					if (!closing && !changingDriver && base.WindowState == FormWindowState.Minimized)
					{
						HideToTray();
					}
				});
			}
		};
		base.Resize += delegate
		{
			if (!opening && !closing && base.WindowState == FormWindowState.Minimized && toTray)
			{
				HideToTray();
			}
		};
		base.FormClosed += delegate
		{
			closing = true;
		};
	}

	private bool OtherStartupTarget()
	{
		if (debugMode || !autoStart || CaptureLifetime.UsesIsolatedData)
		{
			return false;
		}
		using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
		return !string.Equals((registryKey?.GetValue("Rhythm Input") as string)?.Trim('"'), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
	}

	private void ApplyPreferences(bool startup, int mode, bool hide, bool debug, bool fromProfile = false)
	{
		if (!debugMode)
		{
			if (mode != startMode || hide != toTray || debug != showDebug)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(Preferences));
				File.WriteAllLines(Preferences, new string[3]
				{
					mode.ToString(),
					hide.ToString(),
					debug.ToString()
				});
				debugButton.Visible = debug;
				choices[5].Checked = debug;
				startMode = mode;
				toTray = hide;
				showDebug = debug;
			}
			if (!CaptureLifetime.UsesIsolatedData && (startup != autoStart || (fromProfile && startup && OtherStartupTarget())))
			{
				using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
				if (startup)
				{
					registryKey.SetValue("Rhythm Input", "\"" + Application.ExecutablePath + "\"");
				}
				else
				{
					registryKey.DeleteValue("Rhythm Input", throwOnMissingValue: false);
				}
			}
		}
		autoStart = startup && !CaptureLifetime.UsesIsolatedData;
		startMode = mode;
		toTray = hide;
		showDebug = debug;
	}

	private void ChangeSetting(int i)
	{
		try
		{
			ApplyPreferences((i == 0) ? (!autoStart) : autoStart, (i != 1 && i != 2) ? startMode : ((startMode != i) ? i : 0), i switch
			{
				4 => false, 
				3 => true, 
				_ => toTray, 
			}, (i == 5) ? (!showDebug) : showDebug);
		}
		catch (Exception ex)
		{
			DarkPrompt.Show(this, ex.Message, "Could not save setting");
		}
	}

	private void HideToTray()
	{
		tray.Visible = true;
		Hide();
	}

	private void RestoreWindow()
	{
		FormWindowState windowState = lastVisibleState;
		Show();
		base.WindowState = windowState;
		Activate();
		tray.Visible = false;
	}

	private void DisposeSettings()
	{
		tray?.Dispose();
		trayMenu?.Dispose();
		settingsMenu?.Dispose();
	}

	private void InitWindowSize(bool minimized)
	{
		string path = SizeFile;
		Size normalWindowSize = base.Size;
		try
		{
			if (File.Exists(path))
			{
				string[] array = File.ReadAllLines(path);
				if (array.Length == 3 && bool.TryParse(array[0], out var result) && int.TryParse(array[1], out var result2) && int.TryParse(array[2], out var result3) && result2 > 0 && result3 > 0)
				{
					Rectangle workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
					normalWindowSize = new Size(Math.Max(MinimumSize.Width, Math.Min(result2, workingArea.Width)), Math.Max(MinimumSize.Height, Math.Min(result3, workingArea.Height)));
					base.Size = normalWindowSize;
					lastVisibleState = (result ? FormWindowState.Maximized : FormWindowState.Normal);
				}
			}
		}
		catch (Exception ex)
		{
			CaptureLifetime.Log("Reading window size " + ex.GetType().Name);
		}
		bool flag = !debugMode && (minimized || startMode != 0);
		bool maximizeOnFirstRestore = flag && lastVisibleState == FormWindowState.Maximized;
		base.WindowState = (flag ? FormWindowState.Minimized : lastVisibleState);
		bool ready = false;
		base.Shown += delegate
		{
			ready = true;
			Remember();
			FitControls();
		};
		base.Resize += delegate
		{
			Remember();
		};
		base.FormClosed += delegate
		{
			if (!ready)
			{
				return;
			}
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllLines(path, new string[3]
				{
					(lastVisibleState == FormWindowState.Maximized).ToString(),
					normalWindowSize.Width.ToString(),
					normalWindowSize.Height.ToString()
				});
			}
			catch (Exception ex2)
			{
				CaptureLifetime.Log("Saving window size " + ex2.GetType().Name);
			}
		};
		void Remember()
		{
			if (ready && base.WindowState != FormWindowState.Minimized && base.Visible)
			{
				if (maximizeOnFirstRestore)
				{
					maximizeOnFirstRestore = false;
					if (base.WindowState == FormWindowState.Normal)
					{
						BeginInvoke((Action)delegate
						{
							if (!base.IsDisposed && !closing && base.WindowState == FormWindowState.Normal)
							{
								base.WindowState = FormWindowState.Maximized;
							}
						});
						return;
					}
				}
				lastVisibleState = base.WindowState;
				if (base.WindowState == FormWindowState.Normal)
				{
					normalWindowSize = base.Size;
				}
			}
		}
	}

	private static bool Conflict(Win32Exception e)
	{
		if (e.NativeErrorCode != 32)
		{
			return e.NativeErrorCode == 5;
		}
		return true;
	}

	private void LayoutPs()
	{
		bool inPsMapping = InPsMapping;
		psToggle.Visible = InPsIntro;
		Button button = psOn;
		bool visible = (psOff.Visible = inPsMapping);
		button.Visible = visible;
		psOn.BackColor = (mappingRequested ? AppButton.Green : edge);
		psOff.BackColor = (mappingRequested ? edge : C(5794183));
		psBack.Visible = inPsMapping;
		LayoutDriverAction();
		CheckBox checkBox = drums;
		visible = (rpcDrums.Visible = current?.Kind == "Drums");
		checkBox.Visible = visible;
		bool flag3 = actions.Count == 0;
		bool num = waitingLayout != flag3 || fittedHeight != LayoutHeight;
		waitingLayout = flag3;
		if (num)
		{
			FitControls();
		}
	}

	private void StopPs()
	{
		foreach (PsWireless value in sessions.Values)
		{
			value.Dispose();
		}
		retries.Clear();
		sessions.Clear();
		blocked.Clear();
		errors.Clear();
		psError = null;
		access = Access.Off;
	}

	private void ReleasePs(string path)
	{
		if (sessions.TryGetValue(path, out var value))
		{
			sessions.Remove(path);
			value.Dispose();
		}
		retries.Remove(path);
		errors.Remove(path);
		blocked.Remove(path);
	}

	private async void CheckReceiver(string path, int slot)
	{
		ushort pid = PsWireless.Model(path);
		if (pid != 0 && !debugMode)
		{
			psChecks[path] = "Checking USB…";
			uint num = await Task.Run(() => UsbTiming.Read(3695, pid));
			if (!base.IsDisposed && !base.Disposing && slots.TryGetValue(path, out var value) && value == slot)
			{
				psHz[path] = num;
				psChecks[path] = ((num == 0) ? "USB interval unavailable" : ("USB " + num + " Hz"));
				CaptureLifetime.Log("PlayStation receiver " + psChecks[path]);
			}
		}
	}

	private void UpdatePs(string[] found)
	{
		receivers = found;
		string[] array = slots.Keys.Where((string k) => !found.Contains(k, StringComparer.OrdinalIgnoreCase)).ToArray();
		foreach (string text in array)
		{
			ReleasePs(text);
			slots.Remove(text);
			psProfiles.Remove(text);
			psChecks.Remove(text);
			psHz.Remove(text);
			pages.Remove(text);
		}
		array = found;
		foreach (string text2 in array)
		{
			if (!slots.ContainsKey(text2))
			{
				slots[text2] = --nextSlot;
				psProfiles[text2] = Bindings.ForDevice("PS RiffMaster");
				CheckReceiver(text2, slots[text2]);
			}
		}
		RefreshInputs();
	}

	private Instrument[] WithReceivers(Instrument[] live)
	{
		List<Instrument> list = live.Where((Instrument x) => x.Kind != "PS RiffMaster").ToList();
		string[] array = receivers;
		foreach (string text in array)
		{
			sessions.TryGetValue(text, out var s);
			PsWireless psWireless = s;
			if (((psWireless != null) ? psWireless.Error : null) != null)
			{
				string error = s.Error;
				ReleasePs(text);
				errors[text] = error;
				s = null;
			}
			Instrument instrument = ((s == null) ? null : live.FirstOrDefault((Instrument x) => x.Id == s.InstrumentId));
			if (instrument == null)
			{
				instrument = new Instrument
				{
					Kind = "PS RiffMaster",
					CheckText = ((s == null) ? "Turn mapping on to measure input" : "Waiting for reports"),
					UsbText = (psChecks.TryGetValue(text, out var value) ? value : ""),
					RateText = ((s == null) ? "Ready to remap" : "Waiting for input")
				};
			}
			if (psHz.TryGetValue(text, out var value2))
			{
				instrument.UsbHz = value2;
			}
			instrument.Id = slots[text];
			instrument.Mapping = psProfiles[text];
			instrument.Name = ((PsWireless.Model(text) == 585) ? "PDP RiffMaster (PS5 Mode)" : "PDP RiffMaster (PS4 Mode)");
			list.Add(instrument);
		}
		return list.ToArray();
	}

	private void SelectPs()
	{
		selectedPs = ((current?.Kind == "PS RiffMaster") ? receivers.FirstOrDefault((string p) => slots[p] == current.Id) : null);
		psError = null;
		access = Access.Off;
		if (selectedPs != null)
		{
			errors.TryGetValue(selectedPs, out psError);
			if (sessions.TryGetValue(selectedPs, out var value))
			{
				access = (value.Exclusive ? Access.Exclusive : Access.Shared);
			}
			else if (blocked.Contains(selectedPs))
			{
				access = Access.Unavailable;
			}
			if (!pages.Contains(selectedPs))
			{
				current = null;
			}
		}
	}

	private void ShowPsPage(bool show)
	{
		if (debugMode)
		{
			psPage = show;
		}
		else if (selectedPs != null)
		{
			if (show)
			{
				pages.Add(selectedPs);
			}
			else
			{
				pages.Remove(selectedPs);
			}
		}
		RefreshInputs();
	}

	private void RetryDue()
	{
		if (debugMode)
		{
			if (access == Access.Unavailable && retryClock.ElapsedMilliseconds >= nextSimulation)
			{
				nextSimulation = retryClock.ElapsedMilliseconds + 3000;
				simAccess.SelectedIndex = 1;
			}
		}
		else
		{
			if (choosing || retries.Count == 0 || base.IsDisposed || base.Disposing)
			{
				return;
			}
			long elapsedMilliseconds = retryClock.ElapsedMilliseconds;
			string[] array = retries.Keys.ToArray();
			foreach (string text in array)
			{
				if (elapsedMilliseconds >= retries[text])
				{
					if (!slots.ContainsKey(text) || !blocked.Contains(text))
					{
						retries.Remove(text);
					}
					else
					{
						Attempt(text, first: false);
					}
				}
			}
		}
	}

	private void Attempt(string path, bool first)
	{
		try
		{
			try
			{
				sessions[path] = new PsWireless(path, exclusive: true, psProfiles[path]);
			}
			catch (Win32Exception e) when (Conflict(e))
			{
				if (!first || DarkPrompt.Show(this, "Exclusive access failed. Try shared mode? Double inputs are possible.\n\nChoose No to keep retrying exclusive access every 3 seconds. OFF stops retries.", "PlayStation wireless guitar", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
				{
					throw;
				}
				if (!slots.ContainsKey(path))
				{
					return;
				}
				sessions[path] = new PsWireless(path, exclusive: false, psProfiles[path]);
			}
			retries.Remove(path);
			blocked.Remove(path);
			errors.Remove(path);
		}
		catch (Exception ex)
		{
			errors[path] = ex.Message;
			if (ex is Win32Exception e2 && Conflict(e2))
			{
				blocked.Add(path);
				retries[path] = retryClock.ElapsedMilliseconds + 3000;
			}
			else
			{
				blocked.Remove(path);
				retries.Remove(path);
			}
		}
	}

	private void SetMapping(bool enabled)
	{
		if (choosing || !InPsMapping)
		{
			return;
		}
		if (debugMode)
		{
			simAccess.SelectedIndex = (enabled ? 1 : 0);
			return;
		}
		string text = selectedPs;
		if (text == null || (enabled && mappingRequested))
		{
			return;
		}
		choosing = true;
		try
		{
			ReleasePs(text);
			if (enabled)
			{
				Attempt(text, first: true);
			}
		}
		finally
		{
			choosing = false;
			RefreshInputs();
		}
	}
}
