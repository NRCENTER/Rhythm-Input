using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class MenuCombo : DarkCombo
{
	private sealed class ProfileEditWindow : NativeWindow
	{
		private const int EditStyle = -16;

		private const int NoHideSelection = 256;

		private readonly MenuCombo owner;

		private IntPtr editFont;

		private bool gainingFocus;

		[DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
		private static extern int GetWindowStyle(IntPtr window, int index);

		[DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
		private static extern int SetWindowStyle(IntPtr window, int index, int style);

		[DllImport("user32.dll")]
		private static extern IntPtr GetFocus();

		[DllImport("user32.dll")]
		private static extern IntPtr SendMessageW(IntPtr window, int message, IntPtr start, IntPtr end);

		internal ProfileEditWindow(MenuCombo owner, IntPtr edit)
		{
			this.owner = owner;
			int windowStyle = GetWindowStyle(edit, -16);
			if ((windowStyle & 0x100) != 0)
			{
				SetWindowStyle(edit, -16, windowStyle & -257);
			}
			AssignHandle(edit);
			if (owner.PaintProfile)
			{
				ApplyFont();
			}
		}

		internal void ApplyFont()
		{
			if (!(base.Handle == IntPtr.Zero))
			{
				IntPtr intPtr = editFont;
				editFont = owner.Font.ToHfont();
				SendMessageW(base.Handle, 48, editFont, new IntPtr(1));
				if (intPtr != IntPtr.Zero)
				{
					DeleteObject(intPtr);
				}
			}
		}

		internal void Detach()
		{
			if (base.Handle != IntPtr.Zero)
			{
				if (editFont != IntPtr.Zero)
				{
					SendMessageW(base.Handle, 48, IntPtr.Zero, IntPtr.Zero);
				}
				ReleaseHandle();
			}
			if (editFont != IntPtr.Zero)
			{
				DeleteObject(editFont);
			}
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == 177 && (gainingFocus || GetFocus() != base.Handle))
			{
				IntPtr wParam = (m.LParam = new IntPtr(owner.Text.Length));
				m.WParam = wParam;
			}
			if (m.Msg == 15 && GetFocus() != base.Handle)
			{
				ClearSelection();
			}
			if (m.Msg == 7)
			{
				gainingFocus = true;
				try
				{
					base.WndProc(ref m);
				}
				finally
				{
					gainingFocus = false;
				}
			}
			else
			{
				base.WndProc(ref m);
			}
			if (m.Msg == 8)
			{
				ClearSelection();
			}
			else if (m.Msg == 7 && !owner.IsDisposed && owner.IsHandleCreated)
			{
				owner.ClearAutomaticSelection();
				owner.BeginInvoke(new Action(owner.ClearAutomaticSelection));
			}
		}

		private void ClearSelection()
		{
			if (!(base.Handle == IntPtr.Zero) && !owner.IsDisposed && owner.IsHandleCreated)
			{
				long num = SendMessageW(base.Handle, 176, IntPtr.Zero, IntPtr.Zero).ToInt64();
				if ((num & 0xFFFF) != ((num >> 16) & 0xFFFF))
				{
					IntPtr intPtr = new IntPtr(owner.Text.Length);
					SendMessageW(base.Handle, 177, intPtr, intPtr);
				}
			}
		}
	}

	private DarkMenu popup;

	private ProfileEditWindow editWindow;

	private IntPtr profileBackground;

	private bool dismissClick;

	internal bool SuppressAutoSelect;

	private bool Editable => base.DropDownStyle == ComboBoxStyle.DropDown;

	private bool PaintProfile
	{
		get
		{
			if (SuppressAutoSelect && Editable)
			{
				return !SystemInformation.HighContrast;
			}
			return false;
		}
	}

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			if (PaintProfile)
			{
				createParams.Style |= 33554432;
			}
			return createParams;
		}
	}

	internal int MenuArrowWidth => SystemInformation.VerticalScrollBarWidth + 1 + (SuppressAutoSelect ? 6 : 0);

	internal bool PopupOpen => popup?.Visible ?? false;

	protected override bool IsPopupOpen => PopupOpen;

	internal event Action PopupVisibilityChanged;

	[DllImport("gdi32.dll")]
	private static extern int SetTextColor(IntPtr dc, int color);

	[DllImport("gdi32.dll")]
	private static extern int SetBkColor(IntPtr dc, int color);

	[DllImport("gdi32.dll")]
	private static extern IntPtr CreateSolidBrush(int color);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(IntPtr handle);

	private bool OpensMenu(int x)
	{
		if (Editable)
		{
			return x >= base.ClientSize.Width - MenuArrowWidth;
		}
		return true;
	}

	internal void ClosePopup()
	{
		if (PopupOpen)
		{
			popup.Close();
		}
	}

	internal void ToggleFromPointer()
	{
		if (dismissClick)
		{
			dismissClick = false;
		}
		else
		{
			TogglePopup();
		}
	}

	internal void TogglePopup()
	{
		DarkMenu darkMenu = popup;
		if (darkMenu != null && darkMenu.Visible)
		{
			ClosePopup();
		}
		else
		{
			if (!base.Enabled || base.Items.Count == 0 || !(FindForm() is Dashboard owner))
			{
				return;
			}
			if (!SuppressAutoSelect)
			{
				Focus();
			}
			if (SuppressAutoSelect && Editable)
			{
				Select(Text.Length, 0);
			}
			DarkMenu menu = new DarkMenu(owner)
			{
				ShowImageMargin = false,
				ShowCheckMargin = true,
				Font = Font,
				MinimumSize = new Size(base.Width, 0),
				MaximumSize = new Size(base.Width, 0)
			};
			popup = menu;
			object chosen = null;
			for (int i = 0; i < base.Items.Count; i++)
			{
				object value = base.Items[i];
				ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(GetItemText(value).Replace("&", "&&"))
				{
					Checked = (Editable ? string.Equals(Text, GetItemText(value), StringComparison.OrdinalIgnoreCase) : (i == SelectedIndex)),
					AutoSize = false,
					Width = base.Width - 2,
					Height = base.ItemHeight + 3,
					TextAlign = ContentAlignment.MiddleLeft
				};
				toolStripMenuItem.ToolTipText = GetItemText(value);
				toolStripMenuItem.Click += delegate
				{
					chosen = value;
				};
				menu.Items.Add(toolStripMenuItem);
			}
			menu.Closing += delegate(object s, ToolStripDropDownClosingEventArgs e)
			{
				Point pt = PointToClient(Control.MousePosition);
				dismissClick = e.CloseReason == ToolStripDropDownCloseReason.AppClicked && Control.MouseButtons == MouseButtons.Left && base.ClientRectangle.Contains(pt) && OpensMenu(pt.X);
				if (dismissClick && base.IsHandleCreated)
				{
					BeginInvoke((Action)delegate
					{
						dismissClick = false;
					});
				}
			};
			menu.Closed += delegate
			{
				popup = null;
				if (!base.IsHandleCreated || base.IsDisposed || base.Disposing)
				{
					menu.Dispose();
				}
				else
				{
					this.PopupVisibilityChanged?.Invoke();
					Invalidate();
					BeginInvoke((Action)delegate
					{
						menu.Dispose();
						if (!base.IsDisposed && !base.Disposing && chosen != null && base.Items.Contains(chosen))
						{
							base.SelectedItem = chosen;
							if (Editable)
							{
								Text = GetItemText(chosen);
								Select(Text.Length, 0);
							}
						}
					});
				}
			};
			menu.Show(this, new Point(0, base.Height));
			this.PopupVisibilityChanged?.Invoke();
			Invalidate();
		}
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys key)
	{
		if (key == Keys.F4 || key == (Keys.Down | Keys.Alt) || (!Editable && key == Keys.Space))
		{
			TogglePopup();
			return true;
		}
		return base.ProcessCmdKey(ref msg, key);
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		if (PaintProfile)
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
			profileBackground = CreateSolidBrush(ColorTranslator.ToWin32(BackColor));
		}
		base.OnHandleCreated(e);
		if (SuppressAutoSelect && Editable)
		{
			AttachProfileEditWindow();
			BeginInvoke(new Action(AttachProfileEditWindow));
		}
	}

	protected override void OnEnter(EventArgs e)
	{
		base.OnEnter(e);
		if (SuppressAutoSelect && Editable)
		{
			AttachProfileEditWindow();
		}
	}

	private void AttachProfileEditWindow()
	{
		if (!base.IsDisposed && editWindow == null)
		{
			IntPtr editWindowHandle = base.EditWindowHandle;
			if (editWindowHandle != IntPtr.Zero)
			{
				editWindow = new ProfileEditWindow(this, editWindowHandle);
			}
		}
	}

	protected override void OnHandleDestroyed(EventArgs e)
	{
		editWindow?.Detach();
		editWindow = null;
		if (profileBackground != IntPtr.Zero)
		{
			DeleteObject(profileBackground);
			profileBackground = IntPtr.Zero;
		}
		base.OnHandleDestroyed(e);
	}

	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);
		if (PaintProfile)
		{
			editWindow?.ApplyFont();
		}
	}

	internal void ClearAutomaticSelection()
	{
		if (SuppressAutoSelect && base.IsHandleCreated && base.ContainsFocus && Text.Length > 0 && base.SelectionLength == Text.Length)
		{
			Select(Text.Length, 0);
		}
	}

	protected override void WndProc(ref Message m)
	{
		if (profileBackground != IntPtr.Zero && (m.Msg == 307 || m.Msg == 312) && m.LParam == base.EditWindowHandle)
		{
			SetTextColor(m.WParam, ColorTranslator.ToWin32(ForeColor));
			SetBkColor(m.WParam, ColorTranslator.ToWin32(BackColor));
			m.Result = profileBackground;
		}
		else if ((m.Msg == 513 || m.Msg == 515) && OpensMenu((short)m.LParam.ToInt64()))
		{
			if (dismissClick)
			{
				dismissClick = false;
			}
			else
			{
				TogglePopup();
			}
		}
		else
		{
			base.WndProc(ref m);
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			popup?.Dispose();
		}
		base.Dispose(disposing);
	}
}
