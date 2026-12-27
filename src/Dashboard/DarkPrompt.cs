using System;
using System.Drawing;
using System.Windows.Forms;

internal static class DarkPrompt
{
	internal static DialogResult Show(string text, string caption = "Rhythm Input", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
	{
		return Show(null, text, caption, buttons, icon, defaultButton);
	}

	internal static DialogResult Show(IWin32Window owner, string text, string caption = "Rhythm Input", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1, string warning = null, string approval = null)
	{
		bool flag = buttons == MessageBoxButtons.YesNo;
		bool flag2 = buttons == MessageBoxButtons.RetryCancel;
		using Font font = new Font("Segoe UI", 10f);
		DarkWindow dialog = new DarkWindow
		{
			Text = caption,
			Font = font,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = ((owner == null) ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent),
			MaximizeBox = false,
			MinimizeBox = false,
			ShowInTaskbar = (owner == null),
			AutoScaleMode = AutoScaleMode.None
		};
		try
		{
			Rectangle workingArea = Screen.FromControl((owner as Control) ?? dialog).WorkingArea;
			int width = Math.Min(500, Math.Max(270, workingArea.Width - 64));
			int num = Math.Max(100, workingArea.Height - 165);
			Label label = new Label
			{
				Text = text,
				Font = font,
				AutoSize = true,
				UseMnemonic = false,
				AccessibleName = text,
				MaximumSize = new Size(width - 66, 0)
			};
			int height = label.GetPreferredSize(label.MaximumSize).Height;
			int num2 = height + 12;
			int height2;
			using (Label label2 = ((warning == null) ? null : new Label
			{
				Text = warning,
				AutoSize = true,
				UseMnemonic = false,
				Font = font,
				ForeColor = Color.FromArgb(255, 83, 92),
				Top = height + 8,
				MaximumSize = label.MaximumSize
			}))
			{
				if (label2 != null)
				{
					num2 += label2.GetPreferredSize(label.MaximumSize).Height + 8;
				}
				num2 = Math.Max(50, num2);
				height2 = Math.Min(num, num2);
				dialog.ClientSize = new Size(width, height2 + 95);
				DarkScrollPanel darkScrollPanel = new DarkScrollPanel
				{
					Left = 22,
					Top = 22,
					Width = width - 44,
					Height = height2,
					AutoScroll = (num2 > num)
				};
				darkScrollPanel.Controls.Add(label);
				dialog.Controls.Add(darkScrollPanel);
				if (label2 != null)
				{
					darkScrollPanel.Controls.Add(label2);
				}
				if (approval != null)
				{
					dialog.Controls.Add(new Label
					{
						Text = approval,
						Left = 22,
						Top = height2 + 40,
						Width = Math.Max(1, width - 245),
						Height = 34,
						TextAlign = ContentAlignment.MiddleLeft
					});
				}
				Color backColor = DarkWindow.AccentFor((owner as Control) ?? Form.ActiveForm);
				dialog.Controls.Add(new Panel
				{
					Height = 3,
					Dock = DockStyle.Top,
					BackColor = backColor
				});
				AppButton appButton = Add(flag ? "Yes" : (flag2 ? "Retry" : "OK"), flag ? DialogResult.Yes : ((!flag2) ? DialogResult.OK : DialogResult.Retry), (flag || flag2) ? 126 : 22);
				AppButton appButton2 = (flag ? Add("No", DialogResult.No, 22) : (flag2 ? Add("Cancel", DialogResult.Cancel, 22) : appButton));
				AppButton appButton3 = ((defaultButton == MessageBoxDefaultButton.Button2) ? appButton2 : appButton);
				appButton3.BackColor = backColor;
				dialog.AcceptButton = appButton3;
				dialog.CancelButton = appButton2;
				dialog.ActiveControl = appButton3;
				DialogResult dialogResult = ((owner == null) ? dialog.ShowDialog() : dialog.ShowDialog(owner));
				return (flag && dialogResult == DialogResult.Cancel) ? DialogResult.No : dialogResult;
			}
			AppButton Add(string text2, DialogResult result, int right)
			{
				AppButton appButton4 = new AppButton
				{
					Text = text2,
					DialogResult = result,
					Width = 96,
					Height = 34,
					Left = width - right - 96,
					Top = height2 + 40
				};
				dialog.Controls.Add(appButton4);
				return appButton4;
			}
		}
		finally
		{
			if (dialog != null)
			{
				((IDisposable)dialog).Dispose();
			}
		}
	}
}
