using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

internal sealed class WheelButton : Button
{
	private readonly Bitmap originalGem;

	private Bitmap accentGem;

	private Color renderedAccent;

	public WheelButton()
	{
		using (Stream stream = typeof(WheelButton).Assembly.GetManifestResourceStream("AccentGem.png"))
		{
			using Bitmap original = new Bitmap(stream);
			originalGem = new Bitmap(original);
		}
		base.FlatStyle = FlatStyle.Flat;
		base.FlatAppearance.BorderSize = 0;
		Cursor = Cursors.Hand;
		DoubleBuffered = true;
		base.ResizeRedraw = true;
	}

	private void UpdateGem(Color accent)
	{
		if (accentGem != null && renderedAccent == accent)
		{
			return;
		}
		Bitmap bitmap = new Bitmap(originalGem.Width, originalGem.Height, PixelFormat.Format32bppArgb);
		try
		{
			for (int i = 0; i < originalGem.Height; i++)
			{
				for (int j = 0; j < originalGem.Width; j++)
				{
					Color color = originalGem.GetPixel(j, i);
					if (color.A != 0 && color.R - color.G >= 12 && color.G - color.B >= 12)
					{
						color = Color.FromArgb(color.A, accent.R, accent.G, accent.B);
					}
					else if (color.A != 0 && color.R > color.G && color.B > color.G)
					{
						int num = (int)Math.Round(0.2126 * (double)(int)color.R + 0.7152 * (double)(int)color.G + 0.0722 * (double)(int)color.B);
						color = Color.FromArgb(color.A, num, num, num);
					}
					bitmap.SetPixel(j, i, color);
				}
			}
		}
		catch
		{
			bitmap.Dispose();
			throw;
		}
		accentGem?.Dispose();
		accentGem = bitmap;
		renderedAccent = accent;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(DarkWindow.Surface);
		UpdateGem(DarkWindow.AccentFor(this));
		int num = Math.Max(1, Math.Min(base.Width, base.Height) - 2);
		int num2 = Math.Max(1, (int)Math.Round((double)(num * accentGem.Height) / (double)accentGem.Width));
		graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
		graphics.DrawImage(accentGem, new Rectangle((base.Width - num) / 2, (base.Height - num2) / 2, num, num2));
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			accentGem?.Dispose();
			originalGem.Dispose();
		}
		base.Dispose(disposing);
	}
}
