using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class DarkMenu : ContextMenuStrip
{
	private sealed class MenuRenderer : ToolStripProfessionalRenderer
	{
		private readonly Dashboard dashboard;

		public MenuRenderer(Dashboard owner)
			: base(new Palette())
		{
			dashboard = owner;
			base.RoundedEdges = false;
		}

		protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
		{
			e.TextColor = (e.Item.Enabled ? DarkWindow.Ink : Color.LightSlateGray);
			if (e.ToolStrip is ContextMenuStrip contextMenuStrip && contextMenuStrip.SourceControl is MenuCombo)
			{
				Rectangle textRectangle = e.TextRectangle;
				textRectangle.Width = Math.Max(1, Math.Min(textRectangle.Width, contextMenuStrip.Width - e.Item.Bounds.Left - textRectangle.Left - 5));
				TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
				int width = TextRenderer.MeasureText(e.Graphics, e.Text, e.TextFont, Size.Empty, flags).Width;
				using Font font = new Font(e.TextFont.FontFamily, e.TextFont.Size * Math.Max(0.75f, Math.Min(1f, ((float)textRectangle.Width - 2f) / (float)Math.Max(1, width))), e.TextFont.Style, e.TextFont.Unit);
				TextRenderer.DrawText(e.Graphics, e.Text, font, textRectangle, e.TextColor, flags);
				return;
			}
			base.OnRenderItemText(e);
		}

		protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
		{
			e.ArrowColor = DarkWindow.Ink;
			base.OnRenderArrow(e);
		}

		protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
		{
			Rectangle imageRectangle = e.ImageRectangle;
			using Pen pen = new Pen(dashboard.AccentColor, 2f);
			e.Graphics.DrawLines(pen, new Point[3]
			{
				new Point(imageRectangle.Left + 2, imageRectangle.Top + imageRectangle.Height / 2),
				new Point(imageRectangle.Left + imageRectangle.Width / 2, imageRectangle.Bottom - 3),
				new Point(imageRectangle.Right - 1, imageRectangle.Top + 2)
			});
		}
	}

	private sealed class Palette : ProfessionalColorTable
	{
		public override Color ToolStripDropDownBackground => DarkWindow.Surface;

		public override Color MenuBorder => DarkWindow.Hover;

		public override Color MenuItemSelected => DarkWindow.Field;

		public override Color MenuItemBorder => DarkWindow.Hover;

		public override Color ImageMarginGradientBegin => DarkWindow.Surface;

		public override Color ImageMarginGradientMiddle => DarkWindow.Surface;

		public override Color ImageMarginGradientEnd => DarkWindow.Surface;

		public override Color SeparatorDark => DarkWindow.Field;

		public override Color SeparatorLight => DarkWindow.Field;

		public override Color CheckBackground => DarkWindow.Surface;

		public override Color CheckSelectedBackground => DarkWindow.Field;

		public override Color CheckPressedBackground => DarkWindow.Hover;
	}

	public DarkMenu(Dashboard owner)
	{
		base.ForeColor = DarkWindow.Ink;
		base.BackColor = DarkWindow.Surface;
		base.Renderer = new MenuRenderer(owner);
	}
}
