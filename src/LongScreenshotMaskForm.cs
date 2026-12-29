using System;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class LongScreenshotMaskForm : Form
	{
		private readonly Rectangle _captureLocal;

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
				createParams.ExStyle |= 128;
				createParams.ExStyle |= 32;
				createParams.ExStyle |= 134217728;
				return createParams;
			}
		}

		public LongScreenshotMaskForm(Rectangle captureRect)
		{
			float dpi = 1f;
			using (Graphics graphics = CreateGraphics())
			{
				dpi = Math.Max(1f, graphics.DpiX / 96f);
			}
			_dpi = dpi;
			Rectangle bounds = Screen.FromPoint(new Point(captureRect.Left + captureRect.Width / 2, captureRect.Top + captureRect.Height / 2)).Bounds;
			_captureLocal = new Rectangle(captureRect.X - bounds.X, captureRect.Y - bounds.Y, captureRect.Width, captureRect.Height);
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = bounds;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			BackColor = Color.FromArgb(18, 22, 30);
			base.Opacity = 0.5;
			Region region = new Region(new Rectangle(0, 0, base.Width, base.Height));
			region.Exclude(_captureLocal);
			base.Region = region;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			using (Pen pen = new Pen(Color.FromArgb(200, 226, 232, 240), 2f))
			{
				graphics.DrawRectangle(pen, _captureLocal.X - 1, _captureLocal.Y - 1, _captureLocal.Width + 1, _captureLocal.Height + 1);
			}
			float num = (float)_captureLocal.Top - 28f * _dpi;
			if (num < 6f)
			{
				num = (float)_captureLocal.Bottom + 8f * _dpi;
			}
			using (Font font = new Font("Microsoft YaHei UI", 14f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush = new SolidBrush(Color.White))
				{
					graphics.DrawString("滚动页面截取更多内容", font, brush, _captureLocal.Left, num);
				}
			}
		}
	}
}
