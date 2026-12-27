using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class DarkCheck : CheckBox
{
	public DarkCheck()
	{
		base.FlatStyle = FlatStyle.Flat;
		base.UseVisualStyleBackColor = false;
		DoubleBuffered = true;
		base.ResizeRedraw = true;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		if (SystemInformation.HighContrast)
		{
			base.OnPaint(e);
			return;
		}
		e.Graphics.Clear(BackColor);
		int num = Math.Min(base.Height - 2, Math.Max(12, Font.Height - 2));
		int num2 = (base.Height - num) / 2;
		Color color = (base.Checked ? DarkWindow.AccentFor(this) : DarkWindow.Field);
		using (SolidBrush brush = new SolidBrush(color))
		{
			e.Graphics.FillRectangle(brush, 0, num2, num, num);
		}
		using (Pen pen = new Pen(Color.SlateGray))
		{
			e.Graphics.DrawRectangle(pen, 0, num2, num - 1, num - 1);
		}
		if (base.Checked)
		{
			using Pen pen2 = new Pen(AppButton.ContrastInk(color), 2f);
			e.Graphics.DrawLines(pen2, new Point[3]
			{
				new Point(2, num2 + num / 2),
				new Point(num / 2 - 1, num2 + num - 4),
				new Point(num - 3, num2 + 3)
			});
		}
		Rectangle bounds = new Rectangle(num + 4, 0, base.Width - num - 4, base.Height);
		if (bounds.Width <= 0)
		{
			return;
		}
		TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
		for (float num3 = Font.Size; num3 >= 1f; num3 -= 0.5f)
		{
			using Font font = new Font(Font.FontFamily, num3, Font.Style, Font.Unit);
			if (TextRenderer.MeasureText(e.Graphics, Text, font, Size.Empty, flags).Width <= bounds.Width - 4)
			{
				TextRenderer.DrawText(e.Graphics, Text, font, bounds, base.Enabled ? ForeColor : Color.LightSlateGray, flags);
				break;
			}
		}
	}
}
