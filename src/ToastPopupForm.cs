using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class ToastPopupForm : Form
	{
		private readonly string _text;

		private readonly Color? _swatch;

		private readonly Font _font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);

		private readonly Timer _timer;

		private int _ticks;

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

		public ToastPopupForm(string text, Color? swatch)
		{
			_text = text ?? "";
			_swatch = swatch;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			BackColor = Color.FromArgb(24, 28, 38);
			base.Opacity = 0.94;
			Size size = TextRenderer.MeasureText(_text, _font);
			int num = size.Width + (swatch.HasValue ? 42 : 28);
			int num2 = Math.Max(34, size.Height + 14);
			base.Size = new Size(num, num2);
			Rectangle workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
			base.Location = new Point(workingArea.Left + (workingArea.Width - num) / 2, workingArea.Bottom - num2 - 42);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, num, num2), 10f))
			{
				base.Region = new Region(path);
			}
			_timer = new Timer();
			_timer.Interval = 40;
			_timer.Tick += delegate
			{
				_ticks++;
				if (_ticks > 32)
				{
					base.Opacity = Math.Max(0.0, base.Opacity - 0.12);
					if (base.Opacity <= 0.05)
					{
						_timer.Stop();
						Close();
					}
				}
			};
			_timer.Start();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			RectangleF rect = new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rect, 10f))
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(26, 31, 44)))
				{
					using (Pen pen = new Pen(Color.FromArgb(90, 148, 163, 184), 1f))
					{
						e.Graphics.FillPath(brush, path);
						e.Graphics.DrawPath(pen, path);
					}
				}
			}
			int num = 14;
			if (_swatch.HasValue)
			{
				Rectangle rect2 = new Rectangle(12, (base.Height - 14) / 2, 14, 14);
				using (SolidBrush brush2 = new SolidBrush(_swatch.Value))
				{
					using (Pen pen2 = new Pen(Color.FromArgb(180, 255, 255, 255), 1f))
					{
						e.Graphics.FillEllipse(brush2, rect2);
						e.Graphics.DrawEllipse(pen2, rect2);
					}
				}
				num = 32;
			}
			TextRenderer.DrawText(e.Graphics, _text, _font, new Rectangle(num, 0, base.Width - num - 8, base.Height), Color.FromArgb(241, 245, 249), TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (_timer != null)
				{
					_timer.Dispose();
				}
				if (_font != null)
				{
					_font.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}
