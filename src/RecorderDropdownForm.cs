using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class RecorderDropdownForm : Form
	{
		private readonly string[] _items;

		private readonly int _selectedIdx;

		private readonly bool _isLight;

		private readonly Color _accent;

		private readonly float _s;

		private readonly Action<int> _onSelect;

		private readonly Action _onDismiss;

		private readonly int _rowH;

		private readonly int _pad;

		private int _hoverIdx = -1;

		private bool _closed;

		private int _shownTick;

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

		public RecorderDropdownForm(string[] items, int selectedIdx, bool isLight, Color accent, float scale, Point anchorTopLeft, Point anchorBotLeft, int anchorW, Action<int> onSelect, Action onDismiss)
		{
			_items = items ?? new string[0];
			_selectedIdx = selectedIdx;
			_isLight = isLight;
			_accent = accent;
			_s = ((scale > 0.1f) ? scale : 1f);
			_onSelect = onSelect;
			_onDismiss = onDismiss;
			_rowH = (int)Math.Round(30f * _s);
			_pad = (int)Math.Round(5f * _s);
			int num = 0;
			using (Bitmap image = new Bitmap(1, 1))
			{
				using (Graphics graphics = Graphics.FromImage(image))
				{
					using (Font font = new Font("Microsoft YaHei UI", 11.5f * _s, FontStyle.Bold, GraphicsUnit.Pixel))
					{
						graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
						for (int i = 0; i < _items.Length; i++)
						{
							int num2 = (int)Math.Ceiling(graphics.MeasureString(_items[i], font, 1000, StringFormat.GenericDefault).Width);
							if (num2 > num)
							{
								num = num2;
							}
						}
					}
				}
			}
			int num3 = Math.Max(anchorW, Math.Max((int)Math.Round(108f * _s), num + (int)Math.Round(54f * _s)));
			int num4 = _pad * 2 + _items.Length * _rowH;
			Rectangle workingArea = Screen.FromPoint(anchorBotLeft).WorkingArea;
			int num5 = Math.Max(workingArea.Left + 6, Math.Min(workingArea.Right - num3 - 6, anchorBotLeft.X));
			int num6 = anchorBotLeft.Y + (int)Math.Round(4f * _s);
			if (num6 + num4 > workingArea.Bottom - 6)
			{
				num6 = Math.Max(workingArea.Top + 6, anchorTopLeft.Y - num4 - (int)Math.Round(4f * _s));
			}
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = new Rectangle(num5, num6, num3, num4);
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			base.KeyPreview = true;
			BackColor = (_isLight ? Color.White : Color.FromArgb(20, 27, 45));
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, num3, num4), 9f * _s))
			{
				base.Region = new Region(path);
			}
		}

		private Rectangle GetRowRect(int idx)
		{
			return new Rectangle(_pad, _pad + idx * _rowH, base.Width - _pad * 2, _rowH);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			Color color = (_isLight ? Color.FromArgb(255, 255, 255) : Color.FromArgb(20, 27, 45));
			Color color2 = (_isLight ? Color.FromArgb(203, 213, 225) : Color.FromArgb(54, 68, 98));
			Color color3 = (_isLight ? Color.FromArgb(30, 41, 59) : Color.FromArgb(232, 238, 248));
			graphics.Clear(color);
			for (int i = 0; i < _items.Length; i++)
			{
				Rectangle rowRect = GetRowRect(i);
				bool flag = i == _selectedIdx;
				bool flag2 = i == _hoverIdx;
				if (flag2 || flag)
				{
					Color color4 = (flag2 ? Color.FromArgb(_isLight ? 28 : 52, _accent) : Color.FromArgb(_isLight ? 16 : 28, _accent));
					using (GraphicsPath path = DesktopTools.CreateRoundedRect(rowRect, 6f * _s))
					{
						using (SolidBrush brush = new SolidBrush(color4))
						{
							graphics.FillPath(brush, path);
						}
					}
				}
				if (flag)
				{
					float num = (float)rowRect.Left + 10f * _s;
					float num2 = (float)rowRect.Top + (float)rowRect.Height * 0.5f;
					using (Pen pen = new Pen(_accent, Math.Max(1.6f, 1.8f * _s)))
					{
						pen.StartCap = LineCap.Round;
						pen.EndCap = LineCap.Round;
						pen.LineJoin = LineJoin.Round;
						graphics.DrawLines(pen, new PointF[3]
						{
							new PointF(num - 3.5f * _s, num2),
							new PointF(num - 0.8f * _s, num2 + 2.8f * _s),
							new PointF(num + 4.2f * _s, num2 - 3f * _s)
						});
					}
				}
				using (Font font = new Font("Microsoft YaHei UI", 11.5f * _s, flag ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush2 = new SolidBrush(flag ? _accent : color3))
					{
						using (StringFormat stringFormat = new StringFormat())
						{
							stringFormat.LineAlignment = StringAlignment.Center;
							stringFormat.FormatFlags = StringFormatFlags.NoWrap;
							graphics.DrawString(layoutRectangle: new RectangleF((float)rowRect.Left + 22f * _s, rowRect.Top, (float)rowRect.Width - 28f * _s, rowRect.Height), s: _items[i], font: font, brush: brush2, format: stringFormat);
						}
					}
				}
			}
			using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f), 8.5f * _s))
			{
				using (Pen pen2 = new Pen(color2, 1f))
				{
					graphics.DrawPath(pen2, path2);
				}
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			int num = -1;
			for (int i = 0; i < _items.Length; i++)
			{
				if (GetRowRect(i).Contains(e.Location))
				{
					num = i;
					break;
				}
			}
			if (num != _hoverIdx)
			{
				_hoverIdx = num;
				Cursor = ((num >= 0) ? Cursors.Hand : Cursors.Default);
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
			for (int i = 0; i < _items.Length; i++)
			{
				if (!GetRowRect(i).Contains(e.Location))
				{
					continue;
				}
				int picked = i;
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
							_onSelect(picked);
						}
					}
					catch
					{
					}
				});
				break;
			}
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
