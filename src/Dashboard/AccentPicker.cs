using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

internal sealed class AccentPicker : DarkWindow
{
	private const int radius = 108;

	private readonly PictureBox wheel = new PictureBox
	{
		Left = 22,
		Top = 19,
		Width = 225,
		Height = 225,
		Cursor = Cursors.Cross,
		AccessibleName = "Hue and saturation"
	};

	private readonly TextBox hex = new TextBox
	{
		Left = 276,
		Top = 107,
		Width = 105,
		MaxLength = 7,
		BackColor = DarkWindow.Field,
		ForeColor = DarkWindow.Ink,
		BorderStyle = BorderStyle.FixedSingle,
		AccessibleName = "Hex color"
	};

	private readonly Panel sample = new Panel
	{
		Left = 276,
		Top = 25,
		Width = 105,
		Height = 53
	};

	private readonly TrackBar brightness = new TrackBar
	{
		Left = 18,
		Top = 248,
		Width = 231,
		Height = 30,
		Minimum = 0,
		Maximum = 255,
		TickStyle = TickStyle.None,
		AutoSize = false,
		AccessibleName = "Brightness"
	};

	private readonly Action<Color> preview;

	private readonly Button apply;

	private bool updating;

	private double hue;

	private double saturation;

	internal Color Chosen { get; private set; }

	internal static Color FromWheel(double h, double s, double v)
	{
		double num = v * s;
		double num2 = num * (1.0 - Math.Abs(h / 60.0 % 2.0 - 1.0));
		double m = v - num;
		double n = 0.0;
		double n2 = 0.0;
		double n3 = 0.0;
		switch ((int)(h / 60.0) % 6)
		{
		case 0:
			n = num;
			n2 = num2;
			break;
		case 1:
			n = num2;
			n2 = num;
			break;
		case 2:
			n2 = num;
			n3 = num2;
			break;
		case 3:
			n2 = num2;
			n3 = num;
			break;
		case 4:
			n = num2;
			n3 = num;
			break;
		default:
			n = num;
			n3 = num2;
			break;
		}
		return Color.FromArgb(Channel(n), Channel(n2), Channel(n3));
		int Channel(double num3)
		{
			return Math.Max(0, Math.Min(255, (int)Math.Round(255.0 * (num3 + m))));
		}
	}

	private static double Angle(int x, int y)
	{
		return (Math.Atan2(y, x) * 180.0 / Math.PI + 360.0) % 360.0;
	}

	internal AccentPicker(Color initial, string name, Action<Color> preview)
	{
		this.preview = preview;
		Text = "Accent color   /   " + name;
		Font = new Font("Segoe UI", 10f);
		base.FormBorderStyle = FormBorderStyle.FixedDialog;
		base.MaximizeBox = (base.MinimizeBox = false);
		base.StartPosition = FormStartPosition.CenterParent;
		base.ShowInTaskbar = false;
		base.AutoScaleMode = AutoScaleMode.None;
		base.ClientSize = new Size(405, 345);
		Bitmap bitmap = new Bitmap(225, 225);
		for (int i = -108; i <= 108; i++)
		{
			for (int j = -108; j <= 108; j++)
			{
				double num = Math.Sqrt(j * j + i * i) / 108.0;
				if (num <= 1.0)
				{
					bitmap.SetPixel(j + 112, i + 112, FromWheel(Angle(j, i), num, 1.0));
				}
			}
		}
		wheel.Image = bitmap;
		wheel.Paint += delegate(object sender, PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			float num2 = (float)(106.0 + 108.0 * saturation * Math.Cos(hue * Math.PI / 180.0));
			float num3 = (float)(106.0 + 108.0 * saturation * Math.Sin(hue * Math.PI / 180.0));
			using (Pen pen = new Pen(Color.Black, 3f))
			{
				graphics.DrawEllipse(pen, num2, num3, 12f, 12f);
			}
			graphics.DrawEllipse(Pens.White, num2, num3, 12f, 12f);
		};
		wheel.MouseDown += delegate(object s, MouseEventArgs e)
		{
			Pick(e);
		};
		wheel.MouseMove += delegate(object s, MouseEventArgs e)
		{
			Pick(e);
		};
		brightness.ValueChanged += delegate
		{
			if (!updating)
			{
				UpdateColor(FromWheel(hue, saturation, (double)brightness.Value / 255.0), sync: true);
			}
		};
		AppButton appButton = new AppButton
		{
			Text = "Default",
			Left = 276,
			Top = 150,
			Width = 105,
			Height = 32
		};
		appButton.Click += delegate
		{
			SelectColor(DarkWindow.DefaultAccent, sync: true);
		};
		apply = new AppButton
		{
			Text = "Apply",
			Left = 276,
			Top = 292,
			Width = 105,
			Height = 32,
			DialogResult = DialogResult.OK
		};
		AppButton appButton2 = new AppButton
		{
			Text = "Cancel",
			Left = 163,
			Top = 292,
			Width = 105,
			Height = 32,
			DialogResult = DialogResult.Cancel
		};
		base.Controls.AddRange(new Control[9]
		{
			wheel,
			sample,
			hex,
			brightness,
			appButton,
			apply,
			appButton2,
			new Label
			{
				Text = "HEX",
				Left = 276,
				Top = 84,
				Width = 105,
				Height = 20
			},
			new Label
			{
				Text = "Brightness",
				Left = 261,
				Top = 250,
				Width = 120,
				Height = 24
			}
		});
		base.AcceptButton = apply;
		base.CancelButton = appButton2;
		hex.TextChanged += delegate
		{
			if (!updating)
			{
				string text = hex.Text.TrimStart('#');
				if (text.Length == 6 && int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var result))
				{
					SelectColor(Color.FromArgb(255, Color.FromArgb(result)), sync: false);
				}
				else
				{
					apply.Enabled = false;
				}
			}
		};
		SelectColor(initial, sync: true);
		void Pick(MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left)
			{
				int num2 = e.X - 112;
				int num3 = e.Y - 112;
				hue = Angle(num2, num3);
				saturation = Math.Min(1.0, Math.Sqrt((double)num2 * (double)num2 + (double)num3 * (double)num3) / 108.0);
				UpdateColor(FromWheel(hue, saturation, (double)brightness.Value / 255.0), sync: true);
			}
		}
	}

	private void SelectColor(Color c, bool sync)
	{
		updating = true;
		hue = c.GetHue();
		int num = Math.Max(c.R, Math.Max(c.G, c.B));
		saturation = ((num == 0) ? 0.0 : (1.0 - (double)(int)Math.Min(c.R, Math.Min(c.G, c.B)) / (double)num));
		brightness.Value = num;
		updating = false;
		UpdateColor(c, sync);
	}

	private void UpdateColor(Color color, bool sync)
	{
		Color chosen = (sample.BackColor = color);
		Chosen = chosen;
		apply.BackColor = color;
		updating = true;
		if (sync)
		{
			hex.Text = "#" + (color.ToArgb() & 0xFFFFFF).ToString("X6");
		}
		updating = false;
		apply.Enabled = true;
		wheel.Invalidate();
		preview(color);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && wheel.Image != null)
		{
			Image image = wheel.Image;
			wheel.Image = null;
			image.Dispose();
		}
		base.Dispose(disposing);
	}
}
