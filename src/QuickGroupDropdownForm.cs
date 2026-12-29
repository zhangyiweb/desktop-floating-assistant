using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class QuickGroupDropdownForm : Form
	{
		private readonly string[] _items;

		private readonly int[] _counts;

		private readonly int _selectedIdx;

		private readonly bool _isLight;

		private readonly Color _accent;

		private readonly Color _accentBright;

		private readonly float _s;

		private readonly Action<int> _onSelect;

		private readonly Action _onDismiss;

		private readonly int _pad;

		private readonly int _rowH;

		private readonly int _sepH;

		private readonly int _groupCount;

		private readonly int _visibleGroupRows;

		private int _scrollOffset;

		private int _hoverAction = -99;

		private bool _closed;

		private int _shownTick;

		private Rectangle _allRect;

		private Rectangle _groupsClipRect;

		private Rectangle _addRect;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 128;
				return createParams;
			}
		}

		[DllImport("user32.dll")]
		private static extern bool SetForegroundWindow(IntPtr hWnd);

		public QuickGroupDropdownForm(string[] items, int[] counts, int selectedIdx, bool isLight, Color accent, Color accentBright, float scale, Point anchorTopLeft, Point anchorBotLeft, int anchorW, Action<int> onSelect, Action onDismiss)
		{
			_items = ((items != null && items.Length > 0) ? items : new string[1] { "全部" });
			_counts = ((counts != null && counts.Length == _items.Length) ? counts : new int[_items.Length]);
			_selectedIdx = selectedIdx;
			_isLight = isLight;
			_accent = accent;
			_accentBright = accentBright;
			_s = ((scale > 0.1f) ? scale : 1f);
			_onSelect = onSelect;
			_onDismiss = onDismiss;
			_pad = (int)Math.Round(6f * _s);
			_rowH = (int)Math.Round(32f * _s);
			_sepH = (int)Math.Round(9f * _s);
			_groupCount = Math.Max(0, _items.Length - 1);
			_visibleGroupRows = Math.Min(7, _groupCount);
			if (_selectedIdx >= 1 && _groupCount > _visibleGroupRows)
			{
				int num = _selectedIdx - 1;
				if (num >= _visibleGroupRows)
				{
					_scrollOffset = Math.Min(_groupCount - _visibleGroupRows, num - _visibleGroupRows + 1);
				}
			}
			int num2 = 0;
			using (Bitmap image = new Bitmap(1, 1))
			{
				using (Graphics graphics = Graphics.FromImage(image))
				{
					using (Font font = new Font("Microsoft YaHei UI", 12f * _s, FontStyle.Bold, GraphicsUnit.Pixel))
					{
						graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
						for (int i = 0; i < _items.Length; i++)
						{
							int num3 = (int)Math.Ceiling(graphics.MeasureString(_items[i], font, 1000, StringFormat.GenericDefault).Width);
							if (num3 > num2)
							{
								num2 = num3;
							}
						}
						int num4 = (int)Math.Ceiling(graphics.MeasureString("新建分组", font, 1000, StringFormat.GenericDefault).Width);
						if (num4 > num2)
						{
							num2 = num4;
						}
					}
				}
			}
			int val = num2 + (int)Math.Round(108f * _s);
			int val2 = (int)Math.Round(158f * _s);
			int val3 = (int)Math.Round(236f * _s);
			int num5 = Math.Max(anchorW, Math.Max(val2, Math.Min(val3, val)));
			int num6 = _pad * 2 + _rowH;
			if (_groupCount > 0)
			{
				num6 += _sepH + _visibleGroupRows * _rowH;
			}
			num6 += _sepH + _rowH;
			Rectangle workingArea = Screen.FromPoint(anchorBotLeft).WorkingArea;
			int num7 = Math.Max(workingArea.Left + 6, Math.Min(workingArea.Right - num5 - 6, anchorBotLeft.X));
			int num8 = anchorBotLeft.Y + (int)Math.Round(5f * _s);
			if (num8 + num6 > workingArea.Bottom - 6)
			{
				num8 = Math.Max(workingArea.Top + 6, anchorTopLeft.Y - num6 - (int)Math.Round(5f * _s));
			}
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = new Rectangle(num7, num8, num5, num6);
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			base.KeyPreview = true;
			BackColor = (_isLight ? Color.White : Color.FromArgb(18, 25, 42));
			ComputeLayout();
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, num5, num6), 10f * _s))
			{
				base.Region = new Region(path);
			}
		}

		private void ComputeLayout()
		{
			int num = base.Width - _pad * 2;
			int pad = _pad;
			_allRect = new Rectangle(_pad, pad, num, _rowH);
			pad += _rowH;
			if (_groupCount > 0)
			{
				pad += _sepH;
				_groupsClipRect = new Rectangle(_pad, pad, num, _visibleGroupRows * _rowH);
				pad += _visibleGroupRows * _rowH;
			}
			else
			{
				_groupsClipRect = Rectangle.Empty;
			}
			pad += _sepH;
			_addRect = new Rectangle(_pad, pad, num, _rowH);
		}

		private int HitTest(Point pt)
		{
			if (_allRect.Contains(pt))
			{
				return 0;
			}
			if (_addRect.Contains(pt))
			{
				return -1;
			}
			if (_groupCount > 0 && _groupsClipRect.Contains(pt))
			{
				int num = (pt.Y - _groupsClipRect.Top) / _rowH;
				int num2 = _scrollOffset + num;
				if (num2 >= 0 && num2 < _groupCount)
				{
					return num2 + 1;
				}
			}
			return -99;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			Color color = (_isLight ? Color.FromArgb(255, 255, 255) : Color.FromArgb(25, 34, 56));
			Color color2 = (_isLight ? Color.FromArgb(248, 250, 252) : Color.FromArgb(16, 22, 38));
			Color color3 = (_isLight ? Color.FromArgb(203, 213, 225) : Color.FromArgb(58, 74, 106));
			Color color4 = (_isLight ? Color.FromArgb(226, 232, 240) : Color.FromArgb(36, 255, 255, 255));
			Color fg = (_isLight ? Color.FromArgb(30, 41, 59) : Color.FromArgb(234, 240, 250));
			Color fgMuted = (_isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184));
			using (LinearGradientBrush brush = new LinearGradientBrush(base.ClientRectangle, color, color2, LinearGradientMode.Vertical))
			{
				graphics.FillRectangle(brush, base.ClientRectangle);
			}
			DrawMenuRow(graphics, _allRect, _items[0], _counts[0], true, _selectedIdx == 0, _hoverAction == 0, fg, fgMuted);
			if (_groupCount > 0)
			{
				int num = _allRect.Bottom + _sepH / 2;
				using (Pen pen = new Pen(color4, 1f))
				{
					graphics.DrawLine(pen, (float)_pad + 8f * _s, num, (float)(base.Width - _pad) - 8f * _s, num);
				}
				bool flag = _groupCount > _visibleGroupRows;
				int num2 = (flag ? (_groupsClipRect.Width - (int)Math.Round(6f * _s)) : _groupsClipRect.Width);
				for (int i = 0; i < _visibleGroupRows; i++)
				{
					int num3 = _scrollOffset + i;
					if (num3 >= _groupCount)
					{
						break;
					}
					int num4 = num3 + 1;
					Rectangle rr = new Rectangle(_groupsClipRect.Left, _groupsClipRect.Top + i * _rowH, num2, _rowH);
					DrawMenuRow(graphics, rr, _items[num4], _counts[num4], false, _selectedIdx == num4, _hoverAction == num4, fg, fgMuted);
				}
				if (flag)
				{
					float num5 = (float)(base.Width - _pad) - 3f * _s;
					float num6 = (float)_groupsClipRect.Height - 4f * _s;
					float num7 = Math.Max(18f * _s, num6 * (float)_visibleGroupRows / (float)_groupCount);
					float num8 = (float)_scrollOffset / (float)Math.Max(1, _groupCount - _visibleGroupRows);
					float num9 = (float)_groupsClipRect.Top + 2f * _s + num8 * (num6 - num7);
					using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(num5, num9, 3f * _s, num7), 1.5f * _s))
					{
						using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(110, _accentBright)))
						{
							graphics.FillPath(brush2, path);
						}
					}
				}
			}
			int num10 = _addRect.Top - _sepH / 2;
			using (Pen pen2 = new Pen(color4, 1f))
			{
				graphics.DrawLine(pen2, (float)_pad + 8f * _s, num10, (float)(base.Width - _pad) - 8f * _s, num10);
			}
			DrawAddGroupRow(graphics, _addRect, _hoverAction == -1);
			if (!_isLight)
			{
				using (Pen pen3 = new Pen(Color.FromArgb(24, 255, 255, 255), 1f))
				{
					graphics.DrawLine(pen3, 10f * _s, 1.5f, (float)base.Width - 10f * _s, 1.5f);
				}
			}
			using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f), 9.5f * _s))
			{
				using (Pen pen4 = new Pen(color3, 1f))
				{
					graphics.DrawPath(pen4, path2);
				}
			}
		}

		private void DrawMenuRow(Graphics g, Rectangle rr, string label, int count, bool isAll, bool sel, bool hov, Color fg, Color fgMuted)
		{
			RectangleF rect = new RectangleF(rr.X, (float)rr.Y + 1f * _s, rr.Width, (float)rr.Height - 2f * _s);
			if (sel || hov)
			{
				Color color = (sel ? Color.FromArgb(_isLight ? 24 : 42, _accent) : (_isLight ? Color.FromArgb(14, 15, 23, 42) : Color.FromArgb(22, 255, 255, 255)));
				using (GraphicsPath path = DesktopTools.CreateRoundedRect(rect, 7f * _s))
				{
					using (SolidBrush brush = new SolidBrush(color))
					{
						g.FillPath(brush, path);
						if (sel)
						{
							using (Pen pen = new Pen(Color.FromArgb(_isLight ? 70 : 88, _accentBright), 1f))
							{
								g.DrawPath(pen, path);
							}
						}
					}
				}
			}
			if (sel)
			{
				float num = 14f * _s;
				RectangleF rect2 = new RectangleF(rect.Left + 3f * _s, rect.Top + (rect.Height - num) * 0.5f, 3f * _s, num);
				using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(rect2, 1.5f * _s))
				{
					using (SolidBrush brush2 = new SolidBrush(_isLight ? _accent : _accentBright))
					{
						g.FillPath(brush2, path2);
					}
				}
			}
			float num2 = rect.Left + 12f * _s;
			if (isAll)
			{
				float num3 = 10.5f * _s;
				QuickSitesController.DrawMiniGridIcon(g, num2, rect.Top + (rect.Height - num3) * 0.5f, num3, (!sel) ? (hov ? fg : fgMuted) : (_isLight ? _accent : _accentBright));
			}
			else
			{
				float w = 12f * _s;
				float num4 = 9.8f * _s;
				QuickSitesController.DrawMiniFolderIcon(g, num2, rect.Top + (rect.Height - num4) * 0.5f, w, num4, sel ? Color.FromArgb(251, 191, 36) : Color.FromArgb(234, 179, 8));
			}
			float num5 = rect.Right - 8f * _s;
			if (sel)
			{
				float num6 = num5 - 5f * _s;
				float num7 = rect.Top + rect.Height * 0.5f;
				using (Pen pen2 = new Pen(_isLight ? _accent : _accentBright, Math.Max(1.6f, 1.8f * _s)))
				{
					pen2.StartCap = LineCap.Round;
					pen2.EndCap = LineCap.Round;
					pen2.LineJoin = LineJoin.Round;
					g.DrawLines(pen2, new PointF[3]
					{
						new PointF(num6 - 3.2f * _s, num7),
						new PointF(num6 - 0.6f * _s, num7 + 2.6f * _s),
						new PointF(num6 + 3.8f * _s, num7 - 2.8f * _s)
					});
				}
				num5 -= 16f * _s;
			}
			string s = count.ToString();
			using (Font font = new Font("Segoe UI", 9.8f * _s, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				float num8 = Math.Max(19f * _s, g.MeasureString(s, font).Width + 9f * _s);
				float num9 = 16f * _s;
				RectangleF rectangleF = new RectangleF(num5 - num8, rect.Top + (rect.Height - num9) * 0.5f, num8, num9);
				Color color2 = (sel ? Color.FromArgb(_isLight ? 32 : 52, _accent) : (_isLight ? Color.FromArgb(14, 15, 23, 42) : Color.FromArgb(22, 255, 255, 255)));
				Color color3 = ((!sel) ? fgMuted : (_isLight ? _accent : _accentBright));
				using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(rectangleF, num9 * 0.5f))
				{
					using (SolidBrush brush3 = new SolidBrush(color2))
					{
						using (SolidBrush brush4 = new SolidBrush(color3))
						{
							using (StringFormat stringFormat = new StringFormat())
							{
								stringFormat.Alignment = StringAlignment.Center;
								stringFormat.LineAlignment = StringAlignment.Center;
								g.FillPath(brush3, path3);
								g.DrawString(s, font, brush4, rectangleF, stringFormat);
							}
						}
					}
				}
				num5 = rectangleF.Left - 6f * _s;
			}
			float num10 = rect.Left + 29f * _s;
			float num11 = Math.Max(20f * _s, num5 - num10);
			using (Font font2 = new Font("Microsoft YaHei UI", 12f * _s, sel ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush5 = new SolidBrush((!sel) ? fg : (_isLight ? _accent : Color.White)))
				{
					using (StringFormat stringFormat2 = new StringFormat())
					{
						stringFormat2.LineAlignment = StringAlignment.Center;
						stringFormat2.FormatFlags = StringFormatFlags.NoWrap;
						stringFormat2.Trimming = StringTrimming.EllipsisCharacter;
						g.DrawString(label, font2, brush5, new RectangleF(num10, rect.Top, num11, rect.Height), stringFormat2);
					}
				}
			}
		}

		private void DrawAddGroupRow(Graphics g, Rectangle rr, bool hov)
		{
			RectangleF rect = new RectangleF(rr.X, (float)rr.Y + 1f * _s, rr.Width, (float)rr.Height - 2f * _s);
			if (hov)
			{
				using (GraphicsPath path = DesktopTools.CreateRoundedRect(rect, 7f * _s))
				{
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(_isLight ? 24 : 38, _accent)))
					{
						g.FillPath(brush, path);
					}
				}
			}
			Color color = ((!hov) ? (_isLight ? Color.FromArgb(51, 65, 85) : Color.FromArgb(148, 197, 255)) : (_isLight ? _accent : _accentBright));
			float num = 14f * _s;
			RectangleF rect2 = new RectangleF(rect.Left + 10.5f * _s, rect.Top + (rect.Height - num) * 0.5f, num, num);
			using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(hov ? 55 : 32, _accent)))
			{
				g.FillEllipse(brush2, rect2);
			}
			float num2 = rect2.Left + rect2.Width * 0.5f;
			float num3 = rect2.Top + rect2.Height * 0.5f;
			using (Pen pen = new Pen(color, Math.Max(1.4f, 1.5f * _s)))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				g.DrawLine(pen, num2 - 3.2f * _s, num3, num2 + 3.2f * _s, num3);
				g.DrawLine(pen, num2, num3 - 3.2f * _s, num2, num3 + 3.2f * _s);
			}
			using (Font font = new Font("Microsoft YaHei UI", 11.5f * _s, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush3 = new SolidBrush(color))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.LineAlignment = StringAlignment.Center;
						stringFormat.FormatFlags = StringFormatFlags.NoWrap;
						g.DrawString("新建分组", font, brush3, new RectangleF(rect.Left + 29f * _s, rect.Top, rect.Width - 36f * _s, rect.Height), stringFormat);
					}
				}
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			if (_groupCount > _visibleGroupRows)
			{
				int num = ((e.Delta <= 0) ? 1 : (-1));
				int num2 = Math.Max(0, Math.Min(_groupCount - _visibleGroupRows, _scrollOffset + num));
				if (num2 != _scrollOffset)
				{
					_scrollOffset = num2;
					_hoverAction = HitTest(PointToClient(Cursor.Position));
					Invalidate();
				}
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			int num = HitTest(e.Location);
			if (num != _hoverAction)
			{
				_hoverAction = num;
				Cursor = ((num != -99) ? Cursors.Hand : Cursors.Default);
				Invalidate();
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hoverAction != -99)
			{
				_hoverAction = -99;
				Invalidate();
			}
		}

		public void SafeDismiss()
		{
			if (_closed)
			{
				return;
			}
			_closed = true;
			try
			{
				Hide();
			}
			catch
			{
			}
			if (base.IsHandleCreated && !base.IsDisposed)
			{
				try
				{
					BeginInvoke((MethodInvoker)delegate
					{
						try
						{
							if (!base.IsDisposed)
							{
								Close();
							}
						}
						catch
						{
						}
					});
					return;
				}
				catch
				{
					return;
				}
			}
			if (base.IsDisposed)
			{
				return;
			}
			try
			{
				Close();
			}
			catch
			{
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left || _closed)
			{
				return;
			}
			int hit = HitTest(e.Location);
			if (hit == -99)
			{
				return;
			}
			_closed = true;
			try
			{
				Hide();
			}
			catch
			{
			}
			BeginInvoke((MethodInvoker)delegate
			{
				try
				{
					if (!base.IsDisposed)
					{
						Close();
					}
				}
				catch
				{
				}
				try
				{
					if (_onSelect != null)
					{
						_onSelect(hit);
					}
				}
				catch
				{
				}
			});
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode != Keys.Escape || _closed)
			{
				return;
			}
			_closed = true;
			try
			{
				Hide();
			}
			catch
			{
			}
			BeginInvoke((MethodInvoker)delegate
			{
				try
				{
					if (!base.IsDisposed)
					{
						Close();
					}
				}
				catch
				{
				}
				try
				{
					if (_onDismiss != null)
					{
						_onDismiss();
					}
				}
				catch
				{
				}
			});
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			_shownTick = Environment.TickCount;
			try
			{
				if (base.IsHandleCreated && !base.IsDisposed)
				{
					SetForegroundWindow(base.Handle);
				}
				Activate();
			}
			catch
			{
			}
		}

		protected override void OnDeactivate(EventArgs e)
		{
			base.OnDeactivate(e);
			if (_closed || _shownTick == 0 || Environment.TickCount - _shownTick < 120)
			{
				return;
			}
			_closed = true;
			try
			{
				Hide();
			}
			catch
			{
			}
			if (!base.IsHandleCreated || base.IsDisposed)
			{
				return;
			}
			try
			{
				BeginInvoke((MethodInvoker)delegate
				{
					try
					{
						if (!base.IsDisposed)
						{
							Close();
						}
					}
					catch
					{
					}
					try
					{
						if (_onDismiss != null)
						{
							_onDismiss();
						}
					}
					catch
					{
					}
				});
			}
			catch
			{
			}
		}
	}
}
