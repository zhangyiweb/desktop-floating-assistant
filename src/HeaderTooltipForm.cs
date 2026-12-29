using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class HeaderTooltipForm : Form
	{
		private string _text = "";

		private readonly Font _font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);

		private readonly Timer _animTimer;

		private double _progress;

		private bool _fadingIn;

		private int _targetX;

		private int _targetY;

		private int _slideDir = 1;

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
				createParams.ExStyle |= 32;
				return createParams;
			}
		}

		public HeaderTooltipForm()
		{
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			BackColor = Color.FromArgb(24, 28, 40);
			base.Opacity = 0.0;
			_animTimer = new Timer();
			_animTimer.Interval = 16;
			_animTimer.Tick += OnAnimTick;
		}

		public void ShowTipAnimated(string text, Point btnTopCenter, Point btnBotCenter)
		{
			_text = text ?? "";
			Size size = TextRenderer.MeasureText(_text, _font);
			int num = size.Width + 16;
			int num2 = Math.Max(26, size.Height + 10);
			base.Size = new Size(num, num2);
			Rectangle workingArea = Screen.FromPoint(btnTopCenter).WorkingArea;
			int num3 = btnTopCenter.X - num / 2;
			if (num3 < workingArea.Left + 4)
			{
				num3 = workingArea.Left + 4;
			}
			if (num3 + num > workingArea.Right - 4)
			{
				num3 = workingArea.Right - num - 4;
			}
			int num4 = btnTopCenter.Y - num2 - 7;
			_slideDir = 1;
			if (num4 < workingArea.Top + 4)
			{
				num4 = btnBotCenter.Y + 7;
				_slideDir = -1;
			}
			_targetX = num3;
			_targetY = num4;
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, num, num2), 6f))
			{
				base.Region = new Region(path);
			}
			_progress = 0.0;
			_fadingIn = true;
			base.Opacity = 0.0;
			base.Location = new Point(_targetX, _targetY + _slideDir * 6);
			if (!base.Visible)
			{
				Show();
			}
			Invalidate();
			_animTimer.Start();
		}

		public void FadeOut()
		{
			if (base.Visible)
			{
				_fadingIn = false;
				_animTimer.Start();
			}
		}

		public void HideImmediate()
		{
			_animTimer.Stop();
			_progress = 0.0;
			base.Opacity = 0.0;
			if (base.Visible)
			{
				Hide();
			}
		}

		private void OnAnimTick(object sender, EventArgs e)
		{
			if (_fadingIn)
			{
				_progress = Math.Min(1.0, _progress + 0.09);
				double num = 1.0 - Math.Pow(1.0 - _progress, 3.0);
				base.Opacity = num * 0.94;
				int num2 = (int)Math.Round((1.0 - num) * 6.0) * _slideDir;
				base.Location = new Point(_targetX, _targetY + num2);
				if (_progress >= 1.0)
				{
					_animTimer.Stop();
				}
			}
			else
			{
				_progress = Math.Max(0.0, _progress - 0.14);
				base.Opacity = _progress * 0.94;
				if (_progress <= 0.0)
				{
					_animTimer.Stop();
					Hide();
				}
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			RectangleF rect = new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rect, 6f))
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(24, 29, 42)))
				{
					using (Pen pen = new Pen(Color.FromArgb(115, 148, 163, 184), 1f))
					{
						e.Graphics.FillPath(brush, path);
						e.Graphics.DrawPath(pen, path);
					}
				}
			}
			TextRenderer.DrawText(e.Graphics, _text, _font, new Rectangle(0, 0, base.Width, base.Height), Color.FromArgb(241, 245, 249), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (_animTimer != null)
				{
					_animTimer.Dispose();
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
