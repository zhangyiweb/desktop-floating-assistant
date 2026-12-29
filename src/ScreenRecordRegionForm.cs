using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class ScreenRecordRegionForm : Form
	{
		private readonly float _dpi;

		private readonly int _borderHit;

		private readonly int _tabH;

		private readonly int _tabW;

		private readonly Action<Rectangle> _onRectChanged;

		private Rectangle _captureRect;

		private int _state;

		private string _timerText = "00:00";

		private int _dragMode;

		private int _hoverMode;

		private Point _dragStartMouse;

		private Rectangle _dragStartRect;

		private static readonly int[] HandleModes = new int[8] { 6, 7, 8, 9, 2, 3, 4, 5 };

		public Rectangle CaptureRect
		{
			get
			{
				return _captureRect;
			}
		}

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

		public ScreenRecordRegionForm(Rectangle initialRect, Action<Rectangle> onRectChanged)
		{
			_onRectChanged = onRectChanged;
			float num = 1f;
			using (Graphics graphics = CreateGraphics())
			{
				num = Math.Max(1f, graphics.DpiX / 96f);
			}
			_dpi = num;
			_borderHit = (int)(11f * num);
			_tabH = (int)(28f * num);
			_tabW = (int)(278f * num);
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			BackColor = Color.FromArgb(14, 165, 233);
			SetCaptureRect(initialRect, false);
		}

		public void SetRecordingState(int state, string timerText)
		{
			_state = state;
			_timerText = timerText ?? "00:00";
			Invalidate();
		}

		private Point[] GetHandlePoints(Rectangle inner)
		{
			int num = inner.Left + inner.Width / 2;
			int num2 = inner.Top + inner.Height / 2;
			return new Point[8]
			{
				new Point(inner.Left - 2, inner.Top - 2),
				new Point(inner.Right + 1, inner.Top - 2),
				new Point(inner.Left - 2, inner.Bottom + 1),
				new Point(inner.Right + 1, inner.Bottom + 1),
				new Point(num, inner.Top - 2),
				new Point(num, inner.Bottom + 1),
				new Point(inner.Left - 2, num2),
				new Point(inner.Right + 1, num2)
			};
		}

		public void SetCaptureRect(Rectangle rect, bool notify)
		{
			Rectangle virtualScreen = SystemInformation.VirtualScreen;
			int num = Math.Max(200, Math.Min(virtualScreen.Width, rect.Width)) & -2;
			int num2 = Math.Max(140, Math.Min(virtualScreen.Height, rect.Height)) & -2;
			int num3 = Math.Max(virtualScreen.Left, Math.Min(virtualScreen.Right - num, rect.X));
			int num4 = Math.Max(virtualScreen.Top, Math.Min(virtualScreen.Bottom - num2, rect.Y));
			_captureRect = new Rectangle(num3, num4, num, num2);
			int borderHit = _borderHit;
			int borderHit2 = _borderHit;
			int borderHit3 = _borderHit;
			int num5 = _tabH + (int)(6f * _dpi);
			base.Bounds = new Rectangle(_captureRect.X - borderHit, _captureRect.Y - num5, _captureRect.Width + borderHit + borderHit2, _captureRect.Height + num5 + borderHit3);
			int num6 = Math.Max(5, (int)(6f * _dpi));
			Region region = new Region(new Rectangle(borderHit - num6, num5 - num6, _captureRect.Width + num6 * 2, _captureRect.Height + num6 * 2));
			region.Exclude(new Rectangle(borderHit, num5, _captureRect.Width, _captureRect.Height));
			Rectangle innerLocalRect = GetInnerLocalRect();
			Point[] handlePoints = GetHandlePoints(innerLocalRect);
			int num7 = (int)(16f * _dpi);
			for (int i = 0; i < handlePoints.Length; i++)
			{
				using (GraphicsPath graphicsPath = new GraphicsPath())
				{
					graphicsPath.AddEllipse(handlePoints[i].X - num7 / 2, handlePoints[i].Y - num7 / 2, num7, num7);
					region.Union(graphicsPath);
				}
			}
			int num8 = Math.Min(base.Width - borderHit, _tabW);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(borderHit, 0f, num8, _tabH), 8f * _dpi))
			{
				region.Union(path);
			}
			base.Region = region;
			Invalidate();
			if (notify && _onRectChanged != null)
			{
				_onRectChanged(_captureRect);
			}
		}

		private Rectangle GetInnerLocalRect()
		{
			int num = _tabH + (int)(6f * _dpi);
			return new Rectangle(_borderHit, num, _captureRect.Width, _captureRect.Height);
		}

		private int HitBorder(Point pt)
		{
			if (_state != 0)
			{
				return 0;
			}
			Rectangle innerLocalRect = GetInnerLocalRect();
			Point[] handlePoints = GetHandlePoints(innerLocalRect);
			float num = 10.5f * _dpi;
			float num2 = num * num;
			for (int i = 0; i < handlePoints.Length; i++)
			{
				float num3 = pt.X - handlePoints[i].X;
				float num4 = pt.Y - handlePoints[i].Y;
				if (num3 * num3 + num4 * num4 <= num2)
				{
					return HandleModes[i];
				}
			}
			int num5 = Math.Min(base.Width - _borderHit, _tabW);
			if (new Rectangle(_borderHit, 0, num5, _tabH + 4).Contains(pt))
			{
				return 1;
			}
			int num6 = Math.Max(6, (int)(8f * _dpi));
			if (new Rectangle(innerLocalRect.Left - num6, innerLocalRect.Top - num6, innerLocalRect.Width + num6 * 2, innerLocalRect.Height + num6 * 2).Contains(pt) && !innerLocalRect.Contains(pt))
			{
				return 1;
			}
			return 0;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left && _state == 0)
			{
				_dragMode = HitBorder(e.Location);
				if (_dragMode > 0)
				{
					_dragStartMouse = Cursor.Position;
					_dragStartRect = _captureRect;
					base.Capture = true;
				}
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragMode > 0)
			{
				Point position = Cursor.Position;
				int num = position.X - _dragStartMouse.X;
				int num2 = position.Y - _dragStartMouse.Y;
				Rectangle dragStartRect = _dragStartRect;
				if (_dragMode == 1)
				{
					dragStartRect.X += num;
					dragStartRect.Y += num2;
				}
				else
				{
					int num3 = 200;
					int num4 = 140;
					if (_dragMode == 4 || _dragMode == 6 || _dragMode == 8)
					{
						int num5 = Math.Min(dragStartRect.Right - num3, dragStartRect.Left + num);
						dragStartRect.Width = dragStartRect.Right - num5;
						dragStartRect.X = num5;
					}
					if (_dragMode == 5 || _dragMode == 7 || _dragMode == 9)
					{
						dragStartRect.Width = Math.Max(num3, dragStartRect.Width + num);
					}
					if (_dragMode == 2 || _dragMode == 6 || _dragMode == 7)
					{
						int num6 = Math.Min(dragStartRect.Bottom - num4, dragStartRect.Top + num2);
						dragStartRect.Height = dragStartRect.Bottom - num6;
						dragStartRect.Y = num6;
					}
					if (_dragMode == 3 || _dragMode == 8 || _dragMode == 9)
					{
						dragStartRect.Height = Math.Max(num4, dragStartRect.Height + num2);
					}
				}
				SetCaptureRect(dragStartRect, true);
			}
			else
			{
				int num7 = HitBorder(e.Location);
				if (num7 != _hoverMode)
				{
					_hoverMode = num7;
					Invalidate();
				}
				switch (num7)
				{
				case 1:
					Cursor = Cursors.SizeAll;
					break;
				case 2:
				case 3:
					Cursor = Cursors.SizeNS;
					break;
				case 4:
				case 5:
					Cursor = Cursors.SizeWE;
					break;
				case 6:
				case 9:
					Cursor = Cursors.SizeNWSE;
					break;
				case 7:
				case 8:
					Cursor = Cursors.SizeNESW;
					break;
				default:
					Cursor = Cursors.Default;
					break;
				}
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hoverMode != 0)
			{
				_hoverMode = 0;
				Invalidate();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			_dragMode = 0;
			base.Capture = false;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			Color color = ((_state == 1) ? Color.FromArgb(244, 63, 94) : ((_state == 2) ? Color.FromArgb(245, 158, 11) : Color.FromArgb(56, 189, 248)));
			Color color2 = ((_state == 1) ? Color.FromArgb(190, 18, 60) : ((_state == 2) ? Color.FromArgb(180, 83, 9) : Color.FromArgb(2, 132, 199)));
			graphics.Clear(Color.FromArgb(15, 23, 42));
			Rectangle innerLocalRect = GetInnerLocalRect();
			Rectangle rect = new Rectangle(innerLocalRect.Left - 2, innerLocalRect.Top - 2, innerLocalRect.Width + 3, innerLocalRect.Height + 3);
			using (Pen pen = new Pen(Color.FromArgb(220, 15, 23, 42), Math.Max(4f, 4.4f * _dpi)))
			{
				graphics.DrawRectangle(pen, rect);
			}
			using (Pen pen2 = new Pen((_hoverMode == 1) ? Color.FromArgb(125, 211, 252) : color, Math.Max(2.2f, 2.6f * _dpi)))
			{
				if (_state == 0)
				{
					pen2.DashStyle = DashStyle.Custom;
					pen2.DashPattern = new float[2] { 4.2f, 2.4f };
				}
				graphics.DrawRectangle(pen2, rect);
			}
			if (_state == 0)
			{
				Point[] handlePoints = GetHandlePoints(innerLocalRect);
				for (int i = 0; i < handlePoints.Length; i++)
				{
					bool flag = _hoverMode == HandleModes[i] || _dragMode == HandleModes[i];
					float num = (flag ? 13.5f : 11f) * _dpi;
					RectangleF rect2 = new RectangleF((float)handlePoints[i].X - num * 0.5f, (float)handlePoints[i].Y - num * 0.5f, num, num);
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(flag ? 130 : 70, color)))
					{
						graphics.FillEllipse(brush, rect2.X - 2f * _dpi, rect2.Y - 2f * _dpi, rect2.Width + 4f * _dpi, rect2.Height + 4f * _dpi);
					}
					using (SolidBrush brush2 = new SolidBrush(flag ? color : Color.White))
					{
						using (Pen pen3 = new Pen(flag ? Color.White : color2, Math.Max(1.8f, 2f * _dpi)))
						{
							graphics.FillEllipse(brush2, rect2);
							graphics.DrawEllipse(pen3, rect2);
						}
					}
				}
			}
			int num2 = Math.Min(base.Width - _borderHit, _tabW);
			RectangleF rect3 = new RectangleF(_borderHit, 0f, num2, _tabH);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rect3, 8f * _dpi))
			{
				using (LinearGradientBrush brush3 = new LinearGradientBrush(rect3, Color.FromArgb(245, 22, 30, 48), Color.FromArgb(245, 13, 19, 32), LinearGradientMode.Vertical))
				{
					using (Pen pen4 = new Pen(Color.FromArgb(210, color), 1.4f))
					{
						graphics.FillPath(brush3, path);
						graphics.DrawPath(pen4, path);
					}
				}
			}
			float num3 = 7.5f * _dpi;
			using (SolidBrush brush4 = new SolidBrush(Color.FromArgb(75, color)))
			{
				graphics.FillEllipse(brush4, rect3.X + 7f * _dpi, rect3.Y + (rect3.Height - num3 - 4f * _dpi) * 0.5f, num3 + 4f * _dpi, num3 + 4f * _dpi);
			}
			using (SolidBrush brush5 = new SolidBrush(color))
			{
				graphics.FillEllipse(brush5, rect3.X + 9f * _dpi, rect3.Y + (rect3.Height - num3) * 0.5f, num3, num3);
			}
			string s = ((_state == 1) ? string.Format("REC {0} · {1}×{2}", _timerText, _captureRect.Width, _captureRect.Height) : ((_state == 2) ? string.Format("已暂停 {0} · {1}×{2}", _timerText, _captureRect.Width, _captureRect.Height) : string.Format("{0}×{1} · 拖边框移动 · 拖圆点缩放", _captureRect.Width, _captureRect.Height)));
			using (Font font = new Font("Microsoft YaHei UI", 11.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush6 = new SolidBrush(Color.FromArgb(241, 245, 249)))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.LineAlignment = StringAlignment.Center;
						graphics.DrawString(s, font, brush6, new RectangleF(rect3.X + 22f * _dpi, rect3.Y, rect3.Width - 26f * _dpi, rect3.Height), stringFormat);
					}
				}
			}
		}
	}
}
