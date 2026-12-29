using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class TimerCustomDialog : Form
	{
		private readonly float _dpi;

		private int _hours;

		private int _minutes;

		private int _seconds;

		private int _activeCol = 1;

		private string _typeBuf = "";

		private readonly Rectangle[] _cardRects = new Rectangle[3];

		private readonly Rectangle[] _upRects = new Rectangle[3];

		private readonly Rectangle[] _dnRects = new Rectangle[3];

		private readonly Rectangle[] _quickRects = new Rectangle[6];

		private static readonly string[] QuickLabels = new string[6] { "30秒", "2分", "5分", "15分", "25分", "1时" };

		private static readonly int[] QuickValues = new int[6] { 30, 120, 300, 900, 1500, 3600 };

		private Rectangle _closeRect;

		private Rectangle _btnOkRect;

		private Rectangle _btnCancelRect;

		private int _hoverId;

		private bool _dragging;

		private Point _dragStartScreen;

		private Point _dragStartLoc;

		public int TotalSeconds
		{
			get
			{
				return Math.Max(5, _hours * 3600 + _minutes * 60 + _seconds);
			}
		}

		public TimerCustomDialog(int currentSeconds)
		{
			float num = 1f;
			using (Graphics graphics = CreateGraphics())
			{
				num = Math.Max(1f, graphics.DpiX / 96f);
			}
			_dpi = num;
			int num2 = Math.Max(5, Math.Min(86399, currentSeconds));
			_hours = num2 / 3600;
			_minutes = num2 % 3600 / 60;
			_seconds = num2 % 60;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.CenterScreen;
			base.Size = new Size((int)(376f * num), (int)(296f * num));
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			base.KeyPreview = true;
			BackColor = Color.FromArgb(15, 22, 38);
			int num3 = (int)(20f * num);
			int num4 = (int)(28f * num);
			_closeRect = new Rectangle(base.Width - num3 - num4, (int)(14f * num), num4, num4);
			int num5 = (int)(92f * num);
			int num6 = (int)(112f * num);
			int num7 = (int)(26f * num);
			int num8 = num5 * 3 + num7 * 2;
			int num9 = (base.Width - num8) / 2;
			int num10 = (int)(62f * num);
			int num11 = (int)(26f * num);
			for (int i = 0; i < 3; i++)
			{
				int num12 = num9 + i * (num5 + num7);
				_cardRects[i] = new Rectangle(num12, num10, num5, num6);
				_upRects[i] = new Rectangle(num12, num10, num5, num11);
				_dnRects[i] = new Rectangle(num12, num10 + num6 - num11, num5, num11);
			}
			int num13 = (int)(198f * num);
			int num14 = (int)(26f * num);
			int num15 = (int)(6f * num);
			int num16 = (base.Width - num3 * 2 - num15 * 5) / 6;
			for (int j = 0; j < 6; j++)
			{
				_quickRects[j] = new Rectangle(num3 + j * (num16 + num15), num13, num16, num14);
			}
			int num17 = (int)(36f * num);
			int num18 = base.Height - num3 - num17;
			int num19 = (int)(10f * num);
			int num20 = (int)((float)(base.Width - num3 * 2 - num19) * 0.62f);
			int num21 = base.Width - num3 * 2 - num19 - num20;
			_btnOkRect = new Rectangle(num3, num18, num20, num17);
			_btnCancelRect = new Rectangle(_btnOkRect.Right + num19, num18, num21, num17);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, base.Width, base.Height), 16f * num))
			{
				base.Region = new Region(path);
			}
		}

		private void StepField(int col, int delta)
		{
			_activeCol = col;
			_typeBuf = "";
			switch (col)
			{
			case 0:
				_hours = (_hours + delta + 24) % 24;
				break;
			case 1:
				_minutes = (_minutes + delta + 60) % 60;
				break;
			default:
				_seconds = (_seconds + delta + 60) % 60;
				break;
			}
			Invalidate();
		}

		private int HitTest(Point pt)
		{
			if (_closeRect.Contains(pt))
			{
				return 1;
			}
			if (_btnOkRect.Contains(pt))
			{
				return 2;
			}
			if (_btnCancelRect.Contains(pt))
			{
				return 3;
			}
			for (int i = 0; i < 3; i++)
			{
				if (_upRects[i].Contains(pt))
				{
					return 10 + i;
				}
				if (_dnRects[i].Contains(pt))
				{
					return 20 + i;
				}
				if (_cardRects[i].Contains(pt))
				{
					return 30 + i;
				}
			}
			for (int j = 0; j < 6; j++)
			{
				if (_quickRects[j].Contains(pt))
				{
					return 40 + j;
				}
			}
			return 0;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			graphics.Clear(Color.FromArgb(15, 22, 38));
			using (LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(0, 0, base.Width, (int)(72f * _dpi)), Color.FromArgb(45, 99, 102, 241), Color.FromArgb(0, 15, 22, 38), LinearGradientMode.Vertical))
			{
				graphics.FillRectangle(brush, 0, 0, base.Width, (int)(72f * _dpi));
			}
			int num = (int)(20f * _dpi);
			int num2 = (int)(24f * _dpi);
			Rectangle rectangle = new Rectangle(num, (int)(16f * _dpi), num2, num2);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rectangle, 7f * _dpi))
			{
				using (LinearGradientBrush brush2 = new LinearGradientBrush(rectangle, Color.FromArgb(99, 102, 241), Color.FromArgb(56, 189, 248), 45f))
				{
					graphics.FillPath(brush2, path);
				}
			}
			using (Pen pen = new Pen(Color.White, 1.5f * _dpi))
			{
				float num3 = (float)rectangle.X + (float)rectangle.Width * 0.5f;
				float num4 = (float)rectangle.Y + (float)rectangle.Height * 0.5f + 0.8f * _dpi;
				float num5 = 5.2f * _dpi;
				graphics.DrawEllipse(pen, num3 - num5, num4 - num5, num5 * 2f, num5 * 2f);
				graphics.DrawLine(pen, num3, num4, num3, num4 - num5 * 0.55f);
				graphics.DrawLine(pen, num3, num4, num3 + num5 * 0.45f, num4 + num5 * 0.15f);
			}
			using (Font font = new Font("Microsoft YaHei UI", 14.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(241, 245, 249)))
				{
					graphics.DrawString("自定义倒计时", font, brush3, rectangle.Right + (int)(10f * _dpi), (int)(18f * _dpi));
				}
			}
			using (SolidBrush brush4 = new SolidBrush((_hoverId == 1) ? Color.FromArgb(225, 239, 68, 68) : Color.FromArgb(30, 41, 62)))
			{
				graphics.FillEllipse(brush4, _closeRect);
			}
			using (Pen pen2 = new Pen((_hoverId == 1) ? Color.White : Color.FromArgb(148, 163, 184), 1.7f * _dpi))
			{
				pen2.StartCap = LineCap.Round;
				pen2.EndCap = LineCap.Round;
				float num6 = 8.5f * _dpi;
				graphics.DrawLine(pen2, (float)_closeRect.Left + num6, (float)_closeRect.Top + num6, (float)_closeRect.Right - num6, (float)_closeRect.Bottom - num6);
				graphics.DrawLine(pen2, (float)_closeRect.Right - num6, (float)_closeRect.Top + num6, (float)_closeRect.Left + num6, (float)_closeRect.Bottom - num6);
			}
			int[] array = new int[3] { _hours, _minutes, _seconds };
			string[] array2 = new string[3] { "小时", "分钟", "秒" };
			for (int i = 0; i < 3; i++)
			{
				Rectangle rectangle2 = _cardRects[i];
				bool flag = _activeCol == i;
				bool flag2 = _hoverId == 10 + i || _hoverId == 20 + i || _hoverId == 30 + i;
				using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(rectangle2, 12f * _dpi))
				{
					using (LinearGradientBrush brush5 = new LinearGradientBrush(rectangle2, Color.FromArgb(30, 41, 64), Color.FromArgb(22, 30, 49), LinearGradientMode.Vertical))
					{
						using (Pen pen3 = new Pen(flag ? Color.FromArgb(180, 99, 102, 241) : (flag2 ? Color.FromArgb(120, 56, 189, 248) : Color.FromArgb(50, 66, 98)), flag ? 1.5f : 1f))
						{
							graphics.FillPath(brush5, path2);
							graphics.DrawPath(pen3, path2);
						}
					}
				}
				using (Pen pen4 = new Pen(Color.FromArgb(28, 255, 255, 255), 1f))
				{
					graphics.DrawLine(pen4, (float)rectangle2.Left + 10f * _dpi, (float)rectangle2.Top + (float)rectangle2.Height * 0.5f, (float)rectangle2.Right - 10f * _dpi, (float)rectangle2.Top + (float)rectangle2.Height * 0.5f);
				}
				bool flag3 = _hoverId == 10 + i;
				if (flag3)
				{
					using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(Rectangle.Inflate(_upRects[i], -(int)(6f * _dpi), -(int)(3f * _dpi)), 6f * _dpi))
					{
						using (SolidBrush brush6 = new SolidBrush(Color.FromArgb(48, 99, 102, 241)))
						{
							graphics.FillPath(brush6, path3);
						}
					}
				}
				DrawChevron(graphics, _upRects[i], true, flag3 ? Color.FromArgb(125, 211, 252) : Color.FromArgb(130, 148, 180));
				bool flag4 = _hoverId == 20 + i;
				if (flag4)
				{
					using (GraphicsPath path4 = DesktopTools.CreateRoundedRect(Rectangle.Inflate(_dnRects[i], -(int)(6f * _dpi), -(int)(3f * _dpi)), 6f * _dpi))
					{
						using (SolidBrush brush7 = new SolidBrush(Color.FromArgb(48, 99, 102, 241)))
						{
							graphics.FillPath(brush7, path4);
						}
					}
				}
				DrawChevron(graphics, _dnRects[i], false, flag4 ? Color.FromArgb(125, 211, 252) : Color.FromArgb(130, 148, 180));
				using (Font font2 = new Font("Consolas", 34f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush8 = new SolidBrush(flag ? Color.White : Color.FromArgb(226, 232, 240)))
					{
						using (StringFormat stringFormat = new StringFormat())
						{
							stringFormat.Alignment = StringAlignment.Center;
							stringFormat.LineAlignment = StringAlignment.Center;
							graphics.DrawString(array[i].ToString("D2"), font2, brush8, rectangle2, stringFormat);
						}
					}
				}
				using (Font font3 = new Font("Microsoft YaHei UI", 11f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush9 = new SolidBrush(flag ? Color.FromArgb(129, 140, 248) : Color.FromArgb(120, 138, 168)))
					{
						using (StringFormat stringFormat2 = new StringFormat())
						{
							stringFormat2.Alignment = StringAlignment.Center;
							graphics.DrawString(array2[i], font3, brush9, new RectangleF(rectangle2.Left, (float)rectangle2.Bottom + 4f * _dpi, rectangle2.Width, 18f * _dpi), stringFormat2);
						}
					}
				}
				if (i < 2)
				{
					float num7 = (float)rectangle2.Right + (float)(_cardRects[i + 1].Left - rectangle2.Right) * 0.5f;
					float num8 = (float)rectangle2.Top + (float)rectangle2.Height * 0.5f;
					float num9 = 2.8f * _dpi;
					using (SolidBrush brush10 = new SolidBrush(Color.FromArgb(150, 129, 140, 248)))
					{
						graphics.FillEllipse(brush10, num7 - num9, num8 - 10f * _dpi - num9, num9 * 2f, num9 * 2f);
						graphics.FillEllipse(brush10, num7 - num9, num8 + 10f * _dpi - num9, num9 * 2f, num9 * 2f);
					}
				}
			}
			int totalSeconds = TotalSeconds;
			for (int j = 0; j < 6; j++)
			{
				Rectangle rectangle3 = _quickRects[j];
				bool flag5 = QuickValues[j] == totalSeconds;
				bool flag6 = _hoverId == 40 + j;
				Color color = (flag5 ? Color.FromArgb(55, 99, 102, 241) : (flag6 ? Color.FromArgb(40, 56, 189, 248) : Color.FromArgb(24, 33, 52)));
				Color color2 = (flag5 ? Color.FromArgb(180, 129, 140, 248) : (flag6 ? Color.FromArgb(140, 56, 189, 248) : Color.FromArgb(44, 58, 86)));
				using (GraphicsPath path5 = DesktopTools.CreateRoundedRect(rectangle3, 7f * _dpi))
				{
					using (SolidBrush brush11 = new SolidBrush(color))
					{
						using (Pen pen5 = new Pen(color2, 1f))
						{
							graphics.FillPath(brush11, path5);
							graphics.DrawPath(pen5, path5);
						}
					}
				}
				using (Font font4 = new Font("Microsoft YaHei UI", 10.5f * _dpi, flag5 ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush12 = new SolidBrush(flag5 ? Color.FromArgb(165, 180, 252) : Color.FromArgb(203, 213, 225)))
					{
						using (StringFormat stringFormat3 = new StringFormat())
						{
							stringFormat3.Alignment = StringAlignment.Center;
							stringFormat3.LineAlignment = StringAlignment.Center;
							graphics.DrawString(QuickLabels[j], font4, brush12, rectangle3, stringFormat3);
						}
					}
				}
			}
			using (GraphicsPath path6 = DesktopTools.CreateRoundedRect(_btnOkRect, 10f * _dpi))
			{
				using (LinearGradientBrush brush13 = new LinearGradientBrush(_btnOkRect, (_hoverId == 2) ? Color.FromArgb(118, 122, 248) : Color.FromArgb(99, 102, 241), (_hoverId == 2) ? Color.FromArgb(80, 205, 252) : Color.FromArgb(56, 189, 248), LinearGradientMode.Horizontal))
				{
					using (Pen pen6 = new Pen(Color.FromArgb(75, 255, 255, 255), 1f))
					{
						graphics.FillPath(brush13, path6);
						graphics.DrawPath(pen6, path6);
					}
				}
			}
			using (GraphicsPath path7 = DesktopTools.CreateRoundedRect(_btnCancelRect, 10f * _dpi))
			{
				using (SolidBrush brush14 = new SolidBrush((_hoverId == 3) ? Color.FromArgb(46, 61, 89) : Color.FromArgb(28, 38, 58)))
				{
					using (Pen pen7 = new Pen(Color.FromArgb(58, 74, 106), 1f))
					{
						graphics.FillPath(brush14, path7);
						graphics.DrawPath(pen7, path7);
					}
				}
			}
			using (Font font5 = new Font("Microsoft YaHei UI", 13f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (StringFormat stringFormat4 = new StringFormat())
				{
					stringFormat4.Alignment = StringAlignment.Center;
					stringFormat4.LineAlignment = StringAlignment.Center;
					graphics.DrawString("确定保存", font5, Brushes.White, _btnOkRect, stringFormat4);
					using (SolidBrush brush15 = new SolidBrush(Color.FromArgb(203, 213, 225)))
					{
						graphics.DrawString("取消", font5, brush15, _btnCancelRect, stringFormat4);
					}
				}
			}
			using (GraphicsPath path8 = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f), 15.5f * _dpi))
			{
				using (Pen pen8 = new Pen(Color.FromArgb(58, 74, 108), 1f))
				{
					graphics.DrawPath(pen8, path8);
				}
			}
		}

		private void DrawChevron(Graphics g, Rectangle r, bool up, Color col)
		{
			float num = (float)r.Left + (float)r.Width * 0.5f;
			float num2 = (float)r.Top + (float)r.Height * 0.5f;
			float num3 = 5.5f * _dpi;
			float num4 = 3f * _dpi;
			using (Pen pen = new Pen(col, Math.Max(1.6f, 1.8f * _dpi)))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				pen.LineJoin = LineJoin.Round;
				if (up)
				{
					g.DrawLines(pen, new PointF[3]
					{
						new PointF(num - num3, num2 + num4),
						new PointF(num, num2 - num4),
						new PointF(num + num3, num2 + num4)
					});
				}
				else
				{
					g.DrawLines(pen, new PointF[3]
					{
						new PointF(num - num3, num2 - num4),
						new PointF(num, num2 + num4),
						new PointF(num + num3, num2 - num4)
					});
				}
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			int delta = ((e.Delta > 0) ? 1 : (-1));
			for (int i = 0; i < 3; i++)
			{
				if (_cardRects[i].Contains(e.Location))
				{
					StepField(i, delta);
					return;
				}
			}
			StepField(_activeCol, delta);
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				Point position = Cursor.Position;
				base.Location = new Point(_dragStartLoc.X + (position.X - _dragStartScreen.X), _dragStartLoc.Y + (position.Y - _dragStartScreen.Y));
				return;
			}
			int num = HitTest(e.Location);
			if (num != _hoverId)
			{
				_hoverId = num;
				Cursor = ((num > 0) ? Cursors.Hand : Cursors.Default);
				Invalidate();
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hoverId != 0)
			{
				_hoverId = 0;
				Invalidate();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			int num = HitTest(e.Location);
			switch (num)
			{
			case 1:
			case 3:
				base.DialogResult = DialogResult.Cancel;
				Close();
				return;
			case 2:
				base.DialogResult = DialogResult.OK;
				Close();
				return;
			case 10:
			case 11:
			case 12:
				StepField(num - 10, 1);
				return;
			}
			if (num >= 20 && num <= 22)
			{
				StepField(num - 20, -1);
			}
			else if (num >= 30 && num <= 32)
			{
				_activeCol = num - 30;
				_typeBuf = "";
				Invalidate();
			}
			else if (num >= 40 && num <= 45)
			{
				int num2 = QuickValues[num - 40];
				_hours = num2 / 3600;
				_minutes = num2 % 3600 / 60;
				_seconds = num2 % 60;
				_typeBuf = "";
				Invalidate();
			}
			else if (e.Y < (int)(54f * _dpi))
			{
				_dragging = true;
				_dragStartScreen = Cursor.Position;
				_dragStartLoc = base.Location;
				base.Capture = true;
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			_dragging = false;
			base.Capture = false;
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				base.DialogResult = DialogResult.Cancel;
				Close();
				return;
			}
			if (e.KeyCode == Keys.Return)
			{
				base.DialogResult = DialogResult.OK;
				Close();
				return;
			}
			if (e.KeyCode == Keys.Left)
			{
				_activeCol = (_activeCol + 2) % 3;
				_typeBuf = "";
				Invalidate();
				return;
			}
			if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Tab)
			{
				_activeCol = (_activeCol + 1) % 3;
				_typeBuf = "";
				Invalidate();
				return;
			}
			if (e.KeyCode == Keys.Up)
			{
				StepField(_activeCol, 1);
				return;
			}
			if (e.KeyCode == Keys.Down)
			{
				StepField(_activeCol, -1);
				return;
			}
			int num = -1;
			if (e.KeyCode >= Keys.D0 && e.KeyCode <= Keys.D9)
			{
				num = (int)(e.KeyCode - 48);
			}
			else if (e.KeyCode >= Keys.NumPad0 && e.KeyCode <= Keys.NumPad9)
			{
				num = (int)(e.KeyCode - 96);
			}
			if (num >= 0)
			{
				_typeBuf = ((_typeBuf.Length >= 2) ? num.ToString() : (_typeBuf + num));
				int num2 = int.Parse(_typeBuf);
				int num3 = ((_activeCol == 0) ? 23 : 59);
				if (num2 > num3)
				{
					num2 = num;
					_typeBuf = num.ToString();
				}
				if (_activeCol == 0)
				{
					_hours = num2;
				}
				else if (_activeCol == 1)
				{
					_minutes = num2;
				}
				else
				{
					_seconds = num2;
				}
				Invalidate();
			}
		}
	}
}
