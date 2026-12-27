using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class AppButton : Button
{
	internal bool UsesAccent;

	internal bool HasDropdownArrow;

	internal static readonly Color Green = Color.FromArgb(0, 119, 93);

	protected override bool ShowFocusCues => false;

	internal static void DrawDropdownArrow(Graphics graphics, Rectangle bounds, Color color, bool open)
	{
		using Font font = new Font("Segoe UI", 10f);
		TextRenderer.DrawText(graphics, open ? "▲" : "▼", font, bounds, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
	}

	internal static Color ContrastInk(Color color)
	{
		if (!(0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B) > 0.179))
		{
			return Color.White;
		}
		return Color.Black;
		static double Linear(byte channel)
		{
			double num = (double)(int)channel / 255.0;
			if (!(num <= 0.04045))
			{
				return Math.Pow((num + 0.055) / 1.055, 2.4);
			}
			return num / 12.92;
		}
	}

	protected override void OnBackColorChanged(EventArgs e)
	{
		base.OnBackColorChanged(e);
		ForeColor = ContrastInk(BackColor);
	}

	public AppButton()
	{
		base.FlatStyle = FlatStyle.Flat;
		base.FlatAppearance.BorderSize = 0;
		base.UseVisualStyleBackColor = false;
		ForeColor = Color.White;
		BackColor = Color.FromArgb(48, 63, 83);
	}

	public override void NotifyDefault(bool value)
	{
		base.NotifyDefault(value: false);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		if (HasDropdownArrow)
		{
			e.Graphics.Clear(base.Enabled ? BackColor : Color.FromArgb(32, 42, 57));
			Rectangle bounds = base.ClientRectangle;
			string value = Text.TrimEnd('▲', '▼');
			if (!string.IsNullOrWhiteSpace(value))
			{
				int num = TextRenderer.MeasureText(e.Graphics, value, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding).Width;
				int num2 = TextRenderer.MeasureText(e.Graphics, "▼", Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding).Width;
				int num3 = (base.Width - num - num2) / 2;
				TextRenderer.DrawText(e.Graphics, value, Font, new Rectangle(num3, 0, num, base.Height), ForeColor, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
				bounds = new Rectangle(num3 + num, 0, num2, base.Height);
			}
			DrawDropdownArrow(e.Graphics, bounds, ForeColor, Text.EndsWith("▲"));
		}
		else if (base.Enabled)
		{
			base.OnPaint(e);
		}
		else
		{
			e.Graphics.Clear(Color.FromArgb(32, 42, 57));
			TextRenderer.DrawText(e.Graphics, Text, Font, base.ClientRectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
		}
	}
}
