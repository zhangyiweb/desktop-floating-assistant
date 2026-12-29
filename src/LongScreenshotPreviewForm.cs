using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class LongScreenshotPreviewForm : Form
	{
		private readonly Rectangle _captureRect;

		private readonly Rectangle _screenWork;

		private readonly float _dpi;

		private readonly int _cardW;

		private readonly int _maxCardH;

		private Bitmap _previewBmp;

		private int _srcW;

		private int _srcH;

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
				createParams.ExStyle |= 134217728;
				return createParams;
			}
		}

		public LongScreenshotPreviewForm(Rectangle captureRect, Bitmap firstFrame)
		{
			_captureRect = captureRect;
			float num = 1f;
			using (Graphics graphics = CreateGraphics())
			{
				num = Math.Max(1f, graphics.DpiX / 96f);
			}
			_dpi = num;
			_screenWork = Screen.FromPoint(new Point(captureRect.Left + captureRect.Width / 2, captureRect.Top + captureRect.Height / 2)).WorkingArea;
			int num2 = (int)(14f * num);
			int num3 = _screenWork.Right - captureRect.Right - num2 - (int)(12f * num);
			int num4 = captureRect.Left - _screenWork.Left - num2 - (int)(12f * num);
			int val = (int)(310f * num);
			if (num3 >= (int)(160f * num))
			{
				_cardW = Math.Min(val, num3);
			}
			else if (num4 >= (int)(160f * num))
			{
				_cardW = Math.Min(val, num4);
			}
			else
			{
				_cardW = (int)(220f * num);
			}
			_maxCardH = Math.Max((int)(220f * num), Math.Min((int)((float)_screenWork.Height * 0.68f), captureRect.Height));
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			BackColor = Color.White;
			UpdatePreview(firstFrame);
		}

		public void UpdatePreview(Bitmap fullStitched)
		{
			if (fullStitched == null || base.IsDisposed)
			{
				return;
			}
			_srcW = fullStitched.Width;
			_srcH = fullStitched.Height;
			int num = (int)(4f * _dpi);
			int num2 = Math.Max(60, _cardW - num * 2);
			double num3 = (double)_srcH / (double)Math.Max(1, _srcW);
			int val = (int)Math.Round((double)num2 * num3) + num * 2;
			int num4 = Math.Max((int)(140f * _dpi), Math.Min(_maxCardH, val));
			int num5 = (int)(14f * _dpi);
			int num6 = _captureRect.Right + num5;
			if (num6 + _cardW > _screenWork.Right - 6)
			{
				num6 = _captureRect.Left - num5 - _cardW;
				if (num6 < _screenWork.Left + 6)
				{
					num6 = _screenWork.Right - _cardW - 8;
				}
			}
			int num7 = _captureRect.Bottom - num4;
			if (num7 < _screenWork.Top + 8)
			{
				num7 = _screenWork.Top + 8;
			}
			if (num7 + num4 > _screenWork.Bottom - 8)
			{
				num7 = _screenWork.Bottom - num4 - 8;
			}
			base.Bounds = new Rectangle(num6, num7, _cardW, num4);
			int num8 = Math.Max(40, _cardW - num * 2);
			int num9 = Math.Max(40, num4 - num * 2);
			Bitmap bitmap = new Bitmap(num8, num9, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.Clear(Color.White);
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.SmoothingMode = SmoothingMode.HighQuality;
				graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
				double val2 = (double)num8 / (double)Math.Max(1, _srcW);
				double val3 = (double)num9 / (double)Math.Max(1, _srcH);
				double num10 = Math.Min(val2, val3);
				int num11 = Math.Max(1, (int)Math.Round((double)_srcW * num10));
				int num12 = Math.Max(1, (int)Math.Round((double)_srcH * num10));
				int num13 = (num8 - num11) / 2;
				int num14 = (num9 - num12) / 2;
				graphics.DrawImage(fullStitched, new Rectangle(num13, num14, num11, num12), new Rectangle(0, 0, _srcW, _srcH), GraphicsUnit.Pixel);
			}
			if (_previewBmp != null)
			{
				_previewBmp.Dispose();
			}
			_previewBmp = bitmap;
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			graphics.Clear(Color.White);
			int num = (int)(4f * _dpi);
			if (_previewBmp != null)
			{
				graphics.DrawImageUnscaled(_previewBmp, num, num);
			}
			string s = string.Format("{0} × {1}", _srcW, _srcH);
			using (Font font = new Font("Consolas", 11f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				float num2 = graphics.MeasureString(s, font).Width + 12f * _dpi;
				float num3 = 20f * _dpi;
				RectangleF rectangleF = new RectangleF((float)base.Width - num2 - 8f * _dpi, (float)base.Height - num3 - 8f * _dpi, num2, num3);
				using (GraphicsPath path = DesktopTools.CreateRoundedRect(rectangleF, 10f * _dpi))
				{
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(165, 15, 23, 42)))
					{
						using (SolidBrush brush2 = new SolidBrush(Color.White))
						{
							using (StringFormat stringFormat = new StringFormat())
							{
								stringFormat.Alignment = StringAlignment.Center;
								stringFormat.LineAlignment = StringAlignment.Center;
								graphics.FillPath(brush, path);
								graphics.DrawString(s, font, brush2, rectangleF, stringFormat);
							}
						}
					}
				}
			}
			using (Pen pen = new Pen(Color.FromArgb(203, 213, 225), 1f))
			{
				graphics.DrawRectangle(pen, 0, 0, base.Width - 1, base.Height - 1);
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing && _previewBmp != null)
			{
				_previewBmp.Dispose();
				_previewBmp = null;
			}
			base.Dispose(disposing);
		}
	}
}
