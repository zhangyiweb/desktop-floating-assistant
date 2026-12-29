using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class PixelRulerForm : Form
	{
		private bool _vertical;

		private bool _reverseScale;

		private readonly float _dpiScale;

		private int _rulerLength = 600;

		private readonly int _rulerThickness;

		private int _dragMode;

		private Point _dragCursorStart;

		private Rectangle _dragBoundsStart;

		private int _sliderDragTrackOriginScreen;

		private int _livePos = -1;

		private int _markerPos = -1;

		private double _opacityVal = 0.94;

		private int _theme;

		private Rectangle _btnClose;

		private Rectangle _btnFlip;

		private Rectangle _sliderHit;

		private Rectangle _sliderTrack;

		private int _hoverBtn;

		private Bitmap _staticCache;

		private readonly Font _numFont;

		private readonly Font _readoutFont;

		private readonly Font _btnFont;

		private readonly Timer _trackTimer;

		private readonly ContextMenuStrip _menu;

		public PixelRulerForm()
		{
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.ShowInTaskbar = false;
			base.TopMost = true;
			DoubleBuffered = true;
			base.KeyPreview = true;
			base.Opacity = _opacityVal;
			using (Graphics graphics = CreateGraphics())
			{
				_dpiScale = Math.Max(1f, graphics.DpiX / 96f);
			}
			_rulerThickness = Math.Max(94, (int)Math.Round(96f * _dpiScale));
			_rulerLength = Math.Max(600, (int)Math.Round(600f * _dpiScale));
			_numFont = new Font("Consolas", 11f * Math.Min(1.25f, _dpiScale), FontStyle.Bold, GraphicsUnit.Pixel);
			_readoutFont = new Font("Microsoft YaHei UI", 13.5f * _dpiScale, FontStyle.Bold, GraphicsUnit.Pixel);
			_btnFont = new Font("Microsoft YaHei UI", 11.5f * _dpiScale, FontStyle.Bold, GraphicsUnit.Pixel);
			Rectangle workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
			_rulerLength = Math.Min(_rulerLength, workingArea.Width - 40);
			base.Size = new Size(_rulerLength, _rulerThickness);
			base.Location = new Point(workingArea.Left + (workingArea.Width - _rulerLength) / 2, workingArea.Top + (workingArea.Height - _rulerThickness) / 2);
			_menu = BuildMenu();
			ContextMenuStrip = _menu;
			_trackTimer = new Timer();
			_trackTimer.Interval = 45;
			_trackTimer.Tick += delegate
			{
				Point position = Cursor.Position;
				int num = (_vertical ? (position.Y - base.Top) : (position.X - base.Left));
				int num2 = (_vertical ? base.Height : base.Width);
				int num3 = ((num >= 0 && num <= num2) ? num : (-1));
				if (num3 != _livePos)
				{
					_livePos = num3;
					Invalidate();
				}
			};
			_trackTimer.Start();
		}

		private int S(float v)
		{
			return (int)Math.Round(v * _dpiScale);
		}

		private int MinRulerLength()
		{
			if (!_vertical)
			{
				return S(280f);
			}
			return S(260f);
		}

		private int MaxRulerLength()
		{
			Rectangle workingArea = Screen.FromPoint(new Point(base.Left + base.Width / 2, base.Top + base.Height / 2)).WorkingArea;
			int val = (_vertical ? workingArea.Height : workingArea.Width);
			return Math.Max(MinRulerLength() + 100, val);
		}

		private void InvalidateStaticCache()
		{
			if (_staticCache != null)
			{
				_staticCache.Dispose();
				_staticCache = null;
			}
		}

		private ContextMenuStrip BuildMenu()
		{
			ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("切换横/竖方向 (F / 双击)");
			toolStripMenuItem.Click += delegate
			{
				ToggleOrientation();
			};
			ToolStripMenuItem miReverse = new ToolStripMenuItem("反向刻度");
			miReverse.Click += delegate
			{
				_reverseScale = !_reverseScale;
				miReverse.Checked = _reverseScale;
				InvalidateStaticCache();
				Invalidate();
			};
			ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem("清除测量基准线 (M)");
			toolStripMenuItem2.Click += delegate
			{
				_markerPos = -1;
				Invalidate();
			};
			ToolStripMenuItem toolStripMenuItem3 = new ToolStripMenuItem("重置默认长度");
			toolStripMenuItem3.Click += delegate
			{
				_rulerLength = Math.Max(MinRulerLength(), Math.Min(MaxRulerLength(), S(600f)));
				base.Size = (_vertical ? new Size(_rulerThickness, _rulerLength) : new Size(_rulerLength, _rulerThickness));
				InvalidateStaticCache();
				Invalidate();
			};
			ToolStripMenuItem miTheme = new ToolStripMenuItem("外观主题");
			string[] array = new string[3] { "暖黄经典", "深色极简", "纯净浅白" };
			for (int i = 0; i < array.Length; i++)
			{
				int idx = i;
				ToolStripMenuItem toolStripMenuItem4 = new ToolStripMenuItem(array[i]);
				toolStripMenuItem4.Checked = _theme == idx;
				toolStripMenuItem4.Click += delegate
				{
					_theme = idx;
					for (int k = 0; k < miTheme.DropDownItems.Count; k++)
					{
						((ToolStripMenuItem)miTheme.DropDownItems[k]).Checked = k == idx;
					}
					InvalidateStaticCache();
					Invalidate();
				};
				miTheme.DropDownItems.Add(toolStripMenuItem4);
			}
			ToolStripMenuItem toolStripMenuItem5 = new ToolStripMenuItem("透明度");
			int[] array2 = new int[5] { 100, 94, 85, 70, 50 };
			foreach (int val in array2)
			{
				ToolStripMenuItem toolStripMenuItem6 = new ToolStripMenuItem(val + "%");
				toolStripMenuItem6.Click += delegate
				{
					_opacityVal = (double)val / 100.0;
					base.Opacity = _opacityVal;
				};
				toolStripMenuItem5.DropDownItems.Add(toolStripMenuItem6);
			}
			ToolStripMenuItem miTop = new ToolStripMenuItem("置顶显示");
			miTop.Checked = true;
			miTop.Click += delegate
			{
				base.TopMost = !base.TopMost;
				miTop.Checked = base.TopMost;
			};
			ToolStripMenuItem toolStripMenuItem7 = new ToolStripMenuItem("关闭尺子 (Esc)");
			toolStripMenuItem7.Click += delegate
			{
				Close();
			};
			contextMenuStrip.Items.AddRange(new ToolStripItem[10]
			{
				toolStripMenuItem,
				miReverse,
				toolStripMenuItem2,
				toolStripMenuItem3,
				new ToolStripSeparator(),
				miTheme,
				toolStripMenuItem5,
				miTop,
				new ToolStripSeparator(),
				toolStripMenuItem7
			});
			return contextMenuStrip;
		}

		private void ToggleOrientation()
		{
			_vertical = !_vertical;
			_markerPos = -1;
			int val = MinRulerLength();
			int val2 = MaxRulerLength();
			_rulerLength = Math.Max(val, Math.Min(val2, _rulerLength));
			base.Size = (_vertical ? new Size(_rulerThickness, _rulerLength) : new Size(_rulerLength, _rulerThickness));
			Rectangle workingArea = Screen.FromPoint(new Point(base.Left + base.Width / 2, base.Top + base.Height / 2)).WorkingArea;
			int num = Math.Max(workingArea.Left, Math.Min(workingArea.Right - base.Width, base.Left));
			int num2 = Math.Max(workingArea.Top, Math.Min(workingArea.Bottom - base.Height, base.Top));
			base.Location = new Point(num, num2);
			InvalidateStaticCache();
			Invalidate();
		}

		private void LayoutControls()
		{
			int num = S(24f);
			int num2 = S(6f);
			int num3 = S(9f);
			int num4 = S(22f);
			if (!_vertical)
			{
				int num5 = num3 + S(2f);
				int num6 = base.Height - num4 - S(19f);
				int num7 = num5 + Math.Max(0, (num6 - num5 - num) / 2);
				int num8 = S(10f);
				_btnClose = new Rectangle(num8, num7, num, num);
				num8 += num + num2;
				_btnFlip = new Rectangle(num8, num7, num, num);
				num8 += num + S(12f);
				int num9 = S(104f);
				_sliderHit = new Rectangle(num8, num7, num9, num);
				_sliderTrack = new Rectangle(num8 + S(6f), num7 + num / 2 - S(2f), num9 - S(12f), S(4f));
			}
			else
			{
				int num10 = num3 + S(2f);
				int num11 = base.Width - num4 - S(2f);
				int num12 = num10 + Math.Max(0, (num11 - num10 - num) / 2);
				int num13 = S(12f);
				_btnClose = new Rectangle(num12, num13, num, num);
				num13 += num + num2;
				_btnFlip = new Rectangle(num12, num13, num, num);
				num13 += num + S(10f);
				int num14 = S(86f);
				_sliderHit = new Rectangle(num12, num13, num, num14);
				_sliderTrack = new Rectangle(num12 + num / 2 - S(2f), num13 + S(6f), S(4f), num14 - S(12f));
			}
		}

		private int HitTestControl(Point pt)
		{
			LayoutControls();
			if (_btnClose.Contains(pt))
			{
				return 1;
			}
			if (_btnFlip.Contains(pt))
			{
				return 2;
			}
			if (!_sliderHit.IsEmpty && _sliderHit.Contains(pt))
			{
				return 3;
			}
			return 0;
		}

		private int HitTestEdge(Point pt)
		{
			int num = S(8f);
			if (!_vertical)
			{
				if (pt.X <= num)
				{
					return 2;
				}
				if (pt.X >= base.Width - num)
				{
					return 3;
				}
			}
			else
			{
				if (pt.Y <= num)
				{
					return 2;
				}
				if (pt.Y >= base.Height - num)
				{
					return 3;
				}
			}
			return 0;
		}

		private void UpdateLengthFromSliderScreen(Point screenPt)
		{
			int num = (_vertical ? _sliderTrack.Height : _sliderTrack.Width);
			if (num <= 0)
			{
				return;
			}
			int num2 = (_vertical ? (screenPt.Y - _sliderDragTrackOriginScreen) : (screenPt.X - _sliderDragTrackOriginScreen));
			double num3 = Math.Max(0.0, Math.Min(1.0, (double)num2 / (double)num));
			int num4 = MinRulerLength();
			int num5 = MaxRulerLength();
			int num6 = num4 + (int)Math.Round(num3 * (double)(num5 - num4));
			if (num6 != _rulerLength)
			{
				_rulerLength = num6;
				if (!_vertical)
				{
					base.Width = _rulerLength;
				}
				else
				{
					base.Height = _rulerLength;
				}
				InvalidateStaticCache();
				Invalidate();
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			int num = ((!e.Shift) ? 1 : 10);
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
			else if (e.KeyCode == Keys.F || e.KeyCode == Keys.Space || e.KeyCode == Keys.R)
			{
				ToggleOrientation();
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.M)
			{
				if (_markerPos >= 0)
				{
					_markerPos = -1;
				}
				else if (_livePos >= 0)
				{
					_markerPos = _livePos;
				}
				Invalidate();
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Left)
			{
				base.Location = new Point(base.Left - num, base.Top);
			}
			else if (e.KeyCode == Keys.Right)
			{
				base.Location = new Point(base.Left + num, base.Top);
			}
			else if (e.KeyCode == Keys.Up)
			{
				base.Location = new Point(base.Left, base.Top - num);
			}
			else if (e.KeyCode == Keys.Down)
			{
				base.Location = new Point(base.Left, base.Top + num);
			}
		}

		protected override void OnMouseDoubleClick(MouseEventArgs e)
		{
			base.OnMouseDoubleClick(e);
			if (e.Button == MouseButtons.Left && HitTestControl(e.Location) == 0)
			{
				ToggleOrientation();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				switch (HitTestControl(e.Location))
				{
				case 1:
					Close();
					break;
				case 2:
					ToggleOrientation();
					break;
				case 3:
					_dragMode = 4;
					_sliderDragTrackOriginScreen = (_vertical ? (base.Top + _sliderTrack.Top) : (base.Left + _sliderTrack.Left));
					UpdateLengthFromSliderScreen(Cursor.Position);
					break;
				default:
				{
					int num = HitTestEdge(e.Location);
					_dragCursorStart = Cursor.Position;
					_dragBoundsStart = base.Bounds;
					_dragMode = ((num == 0) ? 1 : num);
					break;
				}
				}
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragMode == 4)
			{
				UpdateLengthFromSliderScreen(Cursor.Position);
			}
			else if (_dragMode == 1)
			{
				Point position = Cursor.Position;
				base.Location = new Point(_dragBoundsStart.X + (position.X - _dragCursorStart.X), _dragBoundsStart.Y + (position.Y - _dragCursorStart.Y));
			}
			else if (_dragMode == 2 || _dragMode == 3)
			{
				Point position2 = Cursor.Position;
				int val = MinRulerLength();
				int val2 = MaxRulerLength();
				if (!_vertical)
				{
					int num = position2.X - _dragCursorStart.X;
					if (_dragMode == 3)
					{
						base.Width = (_rulerLength = Math.Max(val, Math.Min(val2, _dragBoundsStart.Width + num)));
					}
					else
					{
						int num2 = (_rulerLength = Math.Max(val, Math.Min(val2, _dragBoundsStart.Width - num)));
						base.Bounds = new Rectangle(_dragBoundsStart.Right - num2, _dragBoundsStart.Y, num2, _dragBoundsStart.Height);
					}
				}
				else
				{
					int num3 = position2.Y - _dragCursorStart.Y;
					if (_dragMode == 3)
					{
						base.Height = (_rulerLength = Math.Max(val, Math.Min(val2, _dragBoundsStart.Height + num3)));
					}
					else
					{
						int num4 = (_rulerLength = Math.Max(val, Math.Min(val2, _dragBoundsStart.Height - num3)));
						base.Bounds = new Rectangle(_dragBoundsStart.X, _dragBoundsStart.Bottom - num4, _dragBoundsStart.Width, num4);
					}
				}
				InvalidateStaticCache();
				Invalidate();
			}
			else
			{
				int num5 = HitTestControl(e.Location);
				if (num5 != _hoverBtn)
				{
					_hoverBtn = num5;
					Invalidate();
				}
				if (num5 != 0)
				{
					Cursor = Cursors.Hand;
				}
				else if (HitTestEdge(e.Location) != 0)
				{
					Cursor = (_vertical ? Cursors.SizeNS : Cursors.SizeWE);
				}
				else
				{
					Cursor = Cursors.SizeAll;
				}
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (_dragMode == 4)
			{
				Rectangle workingArea = Screen.FromPoint(new Point(base.Left + base.Width / 2, base.Top + base.Height / 2)).WorkingArea;
				int num = Math.Max(workingArea.Left, Math.Min(workingArea.Right - base.Width, base.Left));
				int num2 = Math.Max(workingArea.Top, Math.Min(workingArea.Bottom - base.Height, base.Top));
				if (num != base.Left || num2 != base.Top)
				{
					base.Location = new Point(num, num2);
				}
			}
			else if (_dragMode == 1)
			{
				Point position = Cursor.Position;
				if (Math.Abs(position.X - _dragCursorStart.X) <= 2 && Math.Abs(position.Y - _dragCursorStart.Y) <= 2)
				{
					int num3 = (_vertical ? e.Y : e.X);
					if (_markerPos >= 0 && Math.Abs(_markerPos - num3) <= 4)
					{
						_markerPos = -1;
					}
					else
					{
						_markerPos = num3;
					}
					Invalidate();
				}
			}
			_dragMode = 0;
		}

		private void GetThemeColors(out Color bgTop, out Color bgBot, out Color borderCol, out Color majorCol, out Color fineCol, out Color numCol, out Color textCol, out Color accentCol)
		{
			if (_theme == 1)
			{
				bgTop = Color.FromArgb(32, 38, 52);
				bgBot = Color.FromArgb(22, 27, 38);
				borderCol = Color.FromArgb(71, 85, 105);
				majorCol = Color.FromArgb(203, 213, 225);
				fineCol = Color.FromArgb(100, 116, 139);
				numCol = Color.FromArgb(125, 211, 252);
				textCol = Color.FromArgb(241, 245, 249);
				accentCol = Color.FromArgb(56, 189, 248);
			}
			else if (_theme == 2)
			{
				bgTop = Color.FromArgb(252, 253, 255);
				bgBot = Color.FromArgb(241, 245, 249);
				borderCol = Color.FromArgb(148, 163, 184);
				majorCol = Color.FromArgb(51, 65, 85);
				fineCol = Color.FromArgb(148, 163, 184);
				numCol = Color.FromArgb(37, 99, 235);
				textCol = Color.FromArgb(15, 23, 42);
				accentCol = Color.FromArgb(37, 99, 235);
			}
			else
			{
				bgTop = Color.FromArgb(255, 252, 222);
				bgBot = Color.FromArgb(253, 242, 186);
				borderCol = Color.FromArgb(62, 138, 124);
				majorCol = Color.FromArgb(42, 128, 112);
				fineCol = Color.FromArgb(108, 174, 160);
				numCol = Color.FromArgb(30, 64, 175);
				textCol = Color.FromArgb(30, 41, 59);
				accentCol = Color.FromArgb(42, 128, 112);
			}
		}

		private void EnsureStaticCache()
		{
			if (_staticCache != null && _staticCache.Width == base.Width && _staticCache.Height == base.Height)
			{
				return;
			}
			InvalidateStaticCache();
			if (base.Width <= 0 || base.Height <= 0)
			{
				return;
			}
			_staticCache = new Bitmap(base.Width, base.Height, PixelFormat.Format32bppPArgb);
			using (Graphics graphics = Graphics.FromImage(_staticCache))
			{
				graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
				Color bgTop;
				Color bgBot;
				Color borderCol;
				Color majorCol;
				Color fineCol;
				Color numCol;
				Color textCol;
				Color accentCol;
				GetThemeColors(out bgTop, out bgBot, out borderCol, out majorCol, out fineCol, out numCol, out textCol, out accentCol);
				Rectangle rect = new Rectangle(0, 0, base.Width, base.Height);
				using (LinearGradientBrush brush = new LinearGradientBrush(rect, bgTop, bgBot, (!_vertical) ? LinearGradientMode.Vertical : LinearGradientMode.Horizontal))
				{
					graphics.FillRectangle(brush, rect);
				}
				int num = (_vertical ? base.Height : base.Width);
				int num2 = S(9f);
				int num3 = S(6f);
				int num4 = S(3.5f);
				int num5 = S(22f);
				int num6 = S(14f);
				int num7 = S(8f);
				int num8 = base.Height - num5 - S(10f);
				using (Pen pen = new Pen(majorCol, 1f))
				{
					using (Pen pen2 = new Pen(fineCol, 1f))
					{
						using (SolidBrush brush2 = new SolidBrush(numCol))
						{
							using (StringFormat stringFormat = new StringFormat())
							{
								stringFormat.Alignment = StringAlignment.Center;
								stringFormat.LineAlignment = StringAlignment.Center;
								for (int i = 0; i < num; i++)
								{
									int num9 = (_reverseScale ? (num - 1 - i) : i);
									if (!_vertical)
									{
										int num10 = ((num9 % 50 == 0) ? num2 : ((num9 % 10 == 0) ? num3 : ((num9 % 2 == 0) ? num4 : 0)));
										if (num10 > 0)
										{
											graphics.DrawLine((num9 % 10 == 0) ? pen : pen2, i, 0, i, num10);
										}
										int num11 = ((num9 % 50 == 0) ? num5 : ((num9 % 10 == 0) ? num6 : ((num9 % 2 == 0) ? num7 : 0)));
										if (num11 > 0)
										{
											graphics.DrawLine((num9 % 10 == 0) ? pen : pen2, i, base.Height - 1, i, base.Height - 1 - num11);
										}
										if (num9 % 50 == 0 && i >= 0 && i < num - 10)
										{
											string s = num9.ToString();
											if (i < 12)
											{
												graphics.DrawString(s, _numFont, brush2, i + 3, (float)num8 - (float)_numFont.Height * 0.5f);
											}
											else
											{
												graphics.DrawString(s, _numFont, brush2, new PointF(i, num8), stringFormat);
											}
										}
									}
									else
									{
										int num12 = ((num9 % 50 == 0) ? num2 : ((num9 % 10 == 0) ? num3 : ((num9 % 2 == 0) ? num4 : 0)));
										if (num12 > 0)
										{
											graphics.DrawLine((num9 % 10 == 0) ? pen : pen2, 0, i, num12, i);
										}
										int num13 = ((num9 % 50 == 0) ? num5 : ((num9 % 10 == 0) ? num6 : ((num9 % 2 == 0) ? num7 : 0)));
										if (num13 > 0)
										{
											graphics.DrawLine((num9 % 10 == 0) ? pen : pen2, base.Width - 1, i, base.Width - 1 - num13, i);
										}
										if (num9 % 50 == 0 && i >= S(198f) && i < num - 12)
										{
											graphics.DrawString(num9.ToString(), _numFont, brush2, new PointF(base.Width - num5 - S(16f), i), stringFormat);
										}
									}
								}
								using (Pen pen3 = new Pen(borderCol, 1f))
								{
									graphics.DrawRectangle(pen3, 0, 0, base.Width - 1, base.Height - 1);
								}
							}
						}
					}
				}
			}
		}

		private void DrawModernButton(Graphics g, Rectangle r, string glyph, Color glyphCol, bool hover, bool isClose)
		{
			Color color;
			Color color2;
			if (isClose && hover)
			{
				color = Color.FromArgb(225, 239, 68, 68);
				color2 = Color.FromArgb(220, 38, 38);
				glyphCol = Color.White;
			}
			else if (_theme == 1)
			{
				color = (hover ? Color.FromArgb(75, 255, 255, 255) : Color.FromArgb(30, 255, 255, 255));
				color2 = Color.FromArgb(95, 148, 163, 184);
			}
			else
			{
				color = (hover ? Color.FromArgb(245, 255, 255, 255) : Color.FromArgb(175, 255, 255, 255));
				color2 = Color.FromArgb(120, 100, 116, 139);
			}
			RectangleF rect = new RectangleF((float)r.X + 0.5f, (float)r.Y + 0.5f, (float)r.Width - 1f, (float)r.Height - 1f);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rect, S(5f)))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					using (Pen pen = new Pen(color2, 1f))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
			float num = (float)r.X + (float)r.Width * 0.5f;
			float num2 = (float)r.Y + (float)r.Height * 0.5f;
			if (isClose)
			{
				float num3 = (float)r.Width * 0.21f;
				using (Pen pen2 = new Pen(glyphCol, Math.Max(1.6f, 1.8f * _dpiScale)))
				{
					pen2.StartCap = LineCap.Round;
					pen2.EndCap = LineCap.Round;
					g.DrawLine(pen2, num - num3, num2 - num3, num + num3, num2 + num3);
					g.DrawLine(pen2, num + num3, num2 - num3, num - num3, num2 + num3);
					return;
				}
			}
			g.TextRenderingHint = TextRenderingHint.AntiAlias;
			using (StringFormat stringFormat = new StringFormat(StringFormat.GenericTypographic))
			{
				using (SolidBrush brush2 = new SolidBrush(glyphCol))
				{
					stringFormat.Alignment = StringAlignment.Center;
					stringFormat.LineAlignment = StringAlignment.Center;
					g.DrawString(glyph, _btnFont, brush2, new PointF(num, num2 + 0.5f), stringFormat);
				}
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			EnsureStaticCache();
			if (_staticCache != null)
			{
				graphics.DrawImageUnscaled(_staticCache, 0, 0);
			}
			LayoutControls();
			Color bgTop;
			Color bgBot;
			Color borderCol;
			Color majorCol;
			Color fineCol;
			Color numCol;
			Color textCol;
			Color accentCol;
			GetThemeColors(out bgTop, out bgBot, out borderCol, out majorCol, out fineCol, out numCol, out textCol, out accentCol);
			DrawModernButton(graphics, _btnClose, "×", Color.FromArgb(220, 38, 38), _hoverBtn == 1, true);
			DrawModernButton(graphics, _btnFlip, "F", textCol, _hoverBtn == 2, false);
			if (!_sliderHit.IsEmpty)
			{
				int num = MinRulerLength();
				int num2 = MaxRulerLength();
				double num3 = ((num2 > num) ? Math.Max(0.0, Math.Min(1.0, (double)(_rulerLength - num) / (double)(num2 - num))) : 0.0);
				int num4 = S(12f);
				using (GraphicsPath path = DesktopTools.CreateRoundedRect(_sliderTrack, S(2f)))
				{
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(65, borderCol)))
					{
						graphics.FillPath(brush, path);
					}
				}
				if (!_vertical)
				{
					int num5 = Math.Max(0, (int)Math.Round(num3 * (double)_sliderTrack.Width));
					int num6 = _sliderTrack.X + num5;
					int num7 = _sliderTrack.Y + _sliderTrack.Height / 2;
					if (num5 > 2)
					{
						Rectangle rectangle = new Rectangle(_sliderTrack.X, _sliderTrack.Y, num5, _sliderTrack.Height);
						using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(rectangle, S(2f)))
						{
							using (SolidBrush brush2 = new SolidBrush(accentCol))
							{
								graphics.FillPath(brush2, path2);
							}
						}
					}
					Rectangle rect = new Rectangle(num6 - num4 / 2, num7 - num4 / 2, num4, num4);
					using (SolidBrush brush3 = new SolidBrush(Color.White))
					{
						using (Pen pen = new Pen(accentCol, 1.8f))
						{
							graphics.FillEllipse(brush3, rect);
							graphics.DrawEllipse(pen, rect);
						}
					}
				}
				else
				{
					int num8 = Math.Max(0, (int)Math.Round(num3 * (double)_sliderTrack.Height));
					int num9 = _sliderTrack.Y + num8;
					int num10 = _sliderTrack.X + _sliderTrack.Width / 2;
					if (num8 > 2)
					{
						Rectangle rectangle2 = new Rectangle(_sliderTrack.X, _sliderTrack.Y, _sliderTrack.Width, num8);
						using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(rectangle2, S(2f)))
						{
							using (SolidBrush brush4 = new SolidBrush(accentCol))
							{
								graphics.FillPath(brush4, path3);
							}
						}
					}
					Rectangle rect2 = new Rectangle(num10 - num4 / 2, num9 - num4 / 2, num4, num4);
					using (SolidBrush brush5 = new SolidBrush(Color.White))
					{
						using (Pen pen2 = new Pen(accentCol, 1.8f))
						{
							graphics.FillEllipse(brush5, rect2);
							graphics.DrawEllipse(pen2, rect2);
						}
					}
				}
			}
			int num11 = (_vertical ? base.Height : base.Width);
			if (_markerPos >= 0 && _markerPos <= num11)
			{
				using (Pen pen3 = new Pen(Color.FromArgb(37, 99, 235), 1.4f))
				{
					pen3.DashStyle = DashStyle.Dash;
					if (!_vertical)
					{
						graphics.DrawLine(pen3, _markerPos, 0, _markerPos, base.Height);
					}
					else
					{
						graphics.DrawLine(pen3, 0, _markerPos, base.Width, _markerPos);
					}
				}
			}
			if (_livePos >= 0 && _livePos <= num11)
			{
				using (Pen pen4 = new Pen(Color.FromArgb(225, 29, 72), 1.2f))
				{
					if (!_vertical)
					{
						graphics.DrawLine(pen4, _livePos, 0, _livePos, base.Height);
					}
					else
					{
						graphics.DrawLine(pen4, 0, _livePos, base.Width, _livePos);
					}
				}
			}
			int num12 = ((_livePos < 0) ? (-1) : (_reverseScale ? (num11 - 1 - _livePos) : _livePos));
			int num13 = ((_markerPos < 0) ? (-1) : (_reverseScale ? (num11 - 1 - _markerPos) : _markerPos));
			string text = ((num12 >= 0 && num13 >= 0) ? string.Format("{0} 像素 (Δ{1})", num12, Math.Abs(num12 - num13)) : ((num12 < 0) ? string.Format("{0} 像素", num11) : string.Format("{0} 像素", num12)));
			if (!_vertical)
			{
				int num14 = _sliderHit.Right + S(12f);
				TextRenderer.DrawText(bounds: new Rectangle(num14, _btnClose.Y, Math.Max(S(80f), base.Width - num14 - S(10f)), _btnClose.Height), dc: graphics, text: text, font: _readoutFont, foreColor: textCol, flags: TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				return;
			}
			int num15 = S(9f);
			int num16 = base.Width - S(22f);
			string text2 = ((num12 >= 0) ? num12 : num11) + " 像素";
			TextRenderer.DrawText(bounds: new Rectangle(num15, _sliderHit.Bottom + S(8f), Math.Max(S(40f), num16 - num15), S(24f)), dc: graphics, text: text2, font: _readoutFont, foreColor: textCol, flags: TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				InvalidateStaticCache();
				if (_trackTimer != null)
				{
					_trackTimer.Dispose();
				}
				if (_menu != null)
				{
					_menu.Dispose();
				}
				if (_numFont != null)
				{
					_numFont.Dispose();
				}
				if (_readoutFont != null)
				{
					_readoutFont.Dispose();
				}
				if (_btnFont != null)
				{
					_btnFont.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}
