using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class LongBarTooltipForm : Form
	{
		private string _text = "";

		private readonly float _dpi;

		protected override bool ShowWithoutActivation
		{
			get
			{
				return true;
			}
		}

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 134217888;
				return createParams;
			}
		}

		public LongBarTooltipForm(float dpi)
		{
			_dpi = dpi;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			BackColor = Color.FromArgb(30, 41, 59);
		}

		public void ShowTip(string text, Point centerBelow)
		{
			_text = text ?? "";
			using (Font font = new Font("Microsoft YaHei UI", 12f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (Graphics graphics = CreateGraphics())
				{
					int num = (int)Math.Ceiling(graphics.MeasureString(_text, font).Width + 16f * _dpi);
					int num2 = (int)Math.Ceiling(26f * _dpi);
					base.Bounds = new Rectangle(centerBelow.X - num / 2, centerBelow.Y, num, num2);
					using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, num, num2), 6f * _dpi))
					{
						base.Region = new Region(path);
					}
				}
			}
			if (!base.Visible)
			{
				Show();
			}
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			graphics.Clear(Color.FromArgb(30, 41, 59));
			using (Font font = new Font("Microsoft YaHei UI", 12f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush = new SolidBrush(Color.White))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.Alignment = StringAlignment.Center;
						stringFormat.LineAlignment = StringAlignment.Center;
						graphics.DrawString(_text, font, brush, base.ClientRectangle, stringFormat);
					}
				}
			}
		}
	}
}
