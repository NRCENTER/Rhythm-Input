using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal class DarkWindow : Form
{
	internal static readonly Color DefaultAccent = Color.FromArgb(160, 161, 166);

	internal static readonly Color Surface = Color.FromArgb(17, 23, 34);

	internal static readonly Color Field = Color.FromArgb(48, 63, 83);

	internal static readonly Color Hover = Color.FromArgb(69, 86, 111);

	internal static readonly Color Ink = Color.FromArgb(238, 245, 252);

	internal Color AccentColor { get; set; } = DefaultAccent;

	internal static Color AccentFor(Control control)
	{
		for (Form form = control?.FindForm(); form != null; form = form.Owner)
		{
			if (form is Dashboard dashboard)
			{
				return dashboard.AccentColor;
			}
		}
		return DefaultAccent;
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

	public DarkWindow()
	{
		BackColor = Surface;
		ForeColor = Ink;
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		if (!SystemInformation.HighContrast)
		{
			int value = 1;
			int value2 = ColorTranslator.ToWin32(Surface);
			int value3 = ColorTranslator.ToWin32(Ink);
			int value4 = ColorTranslator.ToWin32(Field);
			DwmSetWindowAttribute(base.Handle, 20, ref value, 4);
			DwmSetWindowAttribute(base.Handle, 34, ref value4, 4);
			DwmSetWindowAttribute(base.Handle, 35, ref value2, 4);
			DwmSetWindowAttribute(base.Handle, 36, ref value3, 4);
			if (AutoScroll)
			{
				DarkScrollbars.Apply(base.Handle);
			}
		}
	}
}
