using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal class DarkCombo : ComboBox
{
	private struct ComboBoxInfo
	{
		public int Size;

		public Rectangle ItemBounds;

		public Rectangle ButtonBounds;

		public int ButtonState;

		public IntPtr Combo;

		public IntPtr Edit;

		public IntPtr List;
	}

	internal bool FitSelection;

	protected virtual bool IsPopupOpen => base.DroppedDown;

	protected IntPtr EditWindowHandle
	{
		get
		{
			if (!base.IsHandleCreated)
			{
				return IntPtr.Zero;
			}
			return FindWindowEx(base.Handle, IntPtr.Zero, "Edit", null);
		}
	}

	[DllImport("user32.dll")]
	private static extern bool GetComboBoxInfo(IntPtr window, ref ComboBoxInfo info);

	[DllImport("user32.dll")]
	private static extern bool ScreenToClient(IntPtr window, ref Point point);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string windowName);

	public DarkCombo()
	{
		base.FlatStyle = FlatStyle.Flat;
		base.ResizeRedraw = true;
		BackColor = DarkWindow.Field;
		ForeColor = DarkWindow.Ink;
		base.DrawMode = DrawMode.OwnerDrawFixed;
		base.IntegralHeight = false;
		base.ItemHeight = Font.Height + 3;
	}

	protected override void OnDropDownStyleChanged(EventArgs e)
	{
		bool flag = base.DropDownStyle == ComboBoxStyle.DropDownList && !SystemInformation.HighContrast;
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, flag);
		base.FlatStyle = (flag ? FlatStyle.Standard : FlatStyle.Flat);
		base.OnDropDownStyleChanged(e);
	}

	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);
		base.ItemHeight = Font.Height + 3;
		Invalidate();
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ComboBoxInfo info = new ComboBoxInfo
		{
			Size = Marshal.SizeOf<ComboBoxInfo>()
		};
		if (GetComboBoxInfo(base.Handle, ref info))
		{
			DarkScrollbars.Apply(info.List);
		}
	}

	internal void SizePopup()
	{
		Rectangle workingArea = Screen.FromControl(this).WorkingArea;
		Rectangle rectangle = RectangleToScreen(base.ClientRectangle);
		int num = Math.Max(rectangle.Top - workingArea.Top, workingArea.Bottom - rectangle.Bottom);
		int num2 = Math.Max(1, Math.Min(Math.Min(base.Items.Count, base.MaxDropDownItems), (num - 2) / base.ItemHeight)) * base.ItemHeight + 2;
		if (base.DropDownHeight != num2)
		{
			base.DropDownHeight = num2;
		}
	}

	protected override void OnDropDown(EventArgs e)
	{
		SizePopup();
		base.OnDropDown(e);
		Invalidate();
	}

	protected override void OnDropDownClosed(EventArgs e)
	{
		base.OnDropDownClosed(e);
		Invalidate();
	}

	private bool PointerOverOption(Rectangle bounds)
	{
		ComboBoxInfo info = new ComboBoxInfo
		{
			Size = Marshal.SizeOf<ComboBoxInfo>()
		};
		Point point = Control.MousePosition;
		if (base.DroppedDown && GetComboBoxInfo(base.Handle, ref info) && info.List != IntPtr.Zero && ScreenToClient(info.List, ref point))
		{
			return bounds.Contains(point);
		}
		return false;
	}

	protected override void OnDrawItem(DrawItemEventArgs e)
	{
		bool flag = (e.State & DrawItemState.ComboBoxEdit) != 0;
		if (flag && GetStyle(ControlStyles.UserPaint))
		{
			Invalidate();
		}
		else
		{
			DrawComboItem(e, flag);
		}
	}

	private void DrawComboItem(DrawItemEventArgs e, bool field)
	{
		bool flag = !field && (e.State & DrawItemState.Selected) != DrawItemState.None && PointerOverOption(e.Bounds);
		using (SolidBrush brush = new SolidBrush(field ? BackColor : (flag ? DarkWindow.Hover : DarkWindow.Surface)))
		{
			e.Graphics.FillRectangle(brush, e.Bounds);
		}
		if (e.Index < 0 || e.Index >= base.Items.Count)
		{
			return;
		}
		Rectangle bounds = e.Bounds;
		bounds.Inflate(-3, 0);
		string itemText = GetItemText(base.Items[e.Index]);
		TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
		int num = ((FitSelection && (e.State & DrawItemState.ComboBoxEdit) != DrawItemState.None) ? TextRenderer.MeasureText(e.Graphics, itemText, Font, Size.Empty, flags).Width : 0);
		if (num > bounds.Width)
		{
			using (Font font = new Font(Font.FontFamily, Font.Size * Math.Max(0.75f, ((float)bounds.Width - 3f) / (float)num), Font.Style, Font.Unit))
			{
				TextRenderer.DrawText(e.Graphics, itemText, font, bounds, ForeColor, flags);
				return;
			}
		}
		TextRenderer.DrawText(e.Graphics, itemText, Font, bounds, ForeColor, flags);
	}

	protected override void OnTextChanged(EventArgs e)
	{
		base.OnTextChanged(e);
		Invalidate();
	}

	protected override void OnSelectedIndexChanged(EventArgs e)
	{
		base.OnSelectedIndexChanged(e);
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		int num = SystemInformation.VerticalScrollBarWidth + 1;
		bool isPopupOpen = IsPopupOpen;
		using (SolidBrush brush = new SolidBrush(BackColor))
		{
			graphics.FillRectangle(brush, base.ClientRectangle);
		}
		if (base.DropDownStyle == ComboBoxStyle.DropDownList)
		{
			DrawComboItem(new DrawItemEventArgs(graphics, Font, new Rectangle(0, 0, Math.Max(0, base.Width - num), base.Height), SelectedIndex, DrawItemState.ComboBoxEdit, ForeColor, BackColor), field: true);
		}
		AppButton.DrawDropdownArrow(graphics, new Rectangle(base.Width - num, 0, num, base.Height), base.Enabled ? ForeColor : Color.LightSlateGray, isPopupOpen);
	}

	protected override void WndProc(ref Message m)
	{
		base.WndProc(ref m);
		if (GetStyle(ControlStyles.UserPaint) || SystemInformation.HighContrast || m.Msg != 15 || !base.IsHandleCreated || base.IsDisposed)
		{
			return;
		}
		using Graphics graphics = CreateGraphics();
		int num = SystemInformation.VerticalScrollBarWidth + 1;
		using (SolidBrush brush = new SolidBrush(BackColor))
		{
			graphics.FillRectangle(brush, base.Width - num, 0, num, base.Height);
		}
		AppButton.DrawDropdownArrow(graphics, new Rectangle(base.Width - num, 0, num, base.Height), ForeColor, IsPopupOpen);
		using Pen pen = new Pen(BackColor);
		graphics.DrawRectangle(pen, 0, 0, base.Width - 1, base.Height - 1);
	}
}
