using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class ScreenColorPickerForm : Form
	{
		private readonly Bitmap _screenBmp;

		private readonly Rectangle _virtualBounds;

		private readonly Action<Color> _onPicked;

		private readonly float _dpiScale;

		private Point _mousePos;

		private int _formatMode;

		private readonly Font _fPrimary;

		private readonly Font _fSecondary;

		private readonly Font _fBadge;

		private readonly Font _fCoord;

		private readonly Font _fFooter;

		public ScreenColorPickerForm(Bitmap screenBmp, Rectangle virtualBounds)
			: this(screenBmp, virtualBounds, null)
		{
		}

		public ScreenColorPickerForm(Bitmap screenBmp, Rectangle virtualBounds, Action<Color> onPicked)
		{
			_screenBmp = screenBmp;
			_virtualBounds = virtualBounds;
			_onPicked = onPicked;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = virtualBounds;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			base.KeyPreview = true;
			Cursor = Cursors.Cross;
			using (Graphics graphics = CreateGraphics())
			{
				_dpiScale = Math.Max(1f, graphics.DpiX / 96f);
			}
			_fPrimary = new Font("Consolas", 16f * _dpiScale, FontStyle.Bold, GraphicsUnit.Pixel);
			_fSecondary = new Font("Consolas", 12f * _dpiScale, FontStyle.Regular, GraphicsUnit.Pixel);
			_fBadge = new Font("Consolas", 10.5f * _dpiScale, FontStyle.Bold, GraphicsUnit.Pixel);
			_fCoord = new Font("Consolas", 10.5f * _dpiScale, FontStyle.Regular, GraphicsUnit.Pixel);
			_fFooter = new Font("Microsoft YaHei UI", 11f * _dpiScale, FontStyle.Regular, GraphicsUnit.Pixel);
			Point position = Cursor.Position;
			_mousePos = new Point(position.X - _virtualBounds.Left, position.Y - _virtualBounds.Top);
		}

		private Color CurrentColor()
		{
			if (_mousePos.X >= 0 && _mousePos.Y >= 0 && _mousePos.X < _screenBmp.Width && _mousePos.Y < _screenBmp.Height)
			{
				return _screenBmp.GetPixel(_mousePos.X, _mousePos.Y);
			}
			return Color.Black;
		}

		private string FormatColor(Color c, int mode)
		{
			switch (mode)
			{
			case 1:
				return string.Format("rgb({0}, {1}, {2})", c.R, c.G, c.B);
			case 2:
			{
				float h;
				float s;
				float l;
				RgbToHsl(c, out h, out s, out l);
				return string.Format("hsl({0}°, {1}%, {2}%)", (int)Math.Round(h), (int)Math.Round(s * 100f), (int)Math.Round(l * 100f));
			}
			default:
				return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
			}
		}

		private static void RgbToHsl(Color c, out float h, out float s, out float l)
		{
			float num = (float)(int)c.R / 255f;
			float num2 = (float)(int)c.G / 255f;
			float num3 = (float)(int)c.B / 255f;
			float num4 = Math.Max(num, Math.Max(num2, num3));
			float num5 = Math.Min(num, Math.Min(num2, num3));
			l = (num4 + num5) * 0.5f;
			if (Math.Abs(num4 - num5) < 0.0001f)
			{
				h = 0f;
				s = 0f;
				return;
			}
			float num6 = num4 - num5;
			s = ((l > 0.5f) ? (num6 / (2f - num4 - num5)) : (num6 / (num4 + num5)));
			if (num4 == num)
			{
				h = (num2 - num3) / num6 + ((num2 < num3) ? 6f : 0f);
			}
			else if (num4 == num2)
			{
				h = (num3 - num) / num6 + 2f;
			}
			else
			{
				h = (num - num2) / num6 + 4f;
			}
			h *= 60f;
		}

		private void PickAndClose()
		{
			Color color = CurrentColor();
			string text = FormatColor(color, _formatMode);
			try
			{
				Clipboard.SetText(text);
				Close();
				if (_onPicked != null)
				{
					_onPicked(color);
				}
				DesktopTools.ShowToast("已取色并复制 " + text, color);
			}
			catch
			{
				Close();
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			_mousePos = e.Location;
			Invalidate();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			_mousePos = e.Location;
			if (e.Button == MouseButtons.Left)
			{
				PickAndClose();
			}
			else if (e.Button == MouseButtons.Right)
			{
				Close();
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
			else if (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Space)
			{
				_formatMode = (_formatMode + 1) % 3;
				Invalidate();
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Return || e.KeyCode == Keys.C)
			{
				PickAndClose();
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
			{
				int num = ((e.KeyCode == Keys.Left) ? (-1) : ((e.KeyCode == Keys.Right) ? 1 : 0));
				int num2 = ((e.KeyCode == Keys.Up) ? (-1) : ((e.KeyCode == Keys.Down) ? 1 : 0));
				Point position = Cursor.Position;
				Cursor.Position = new Point(position.X + num, position.Y + num2);
				_mousePos = new Point(Cursor.Position.X - _virtualBounds.Left, Cursor.Position.Y - _virtualBounds.Top);
				Invalidate();
				e.Handled = true;
			}
		}

		private int S(float v)
		{
			return (int)Math.Round(v * _dpiScale);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.DrawImageUnscaled(_screenBmp, 0, 0);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			int num = S(13f);
			int num2 = S(12f);
			int num3 = 19;
			int num4 = 11;
			int num5 = num3 * num;
			int num6 = num4 * num;
			int num7 = num5 + num2 * 2;
			int num8 = S(98f);
			int num9 = S(28f);
			int num10 = num2 + num6 + S(12f) + num8 + num9 + S(6f);
			int num11 = S(24f);
			int num12 = _mousePos.X + num11;
			int num13 = _mousePos.Y + num11;
			if (num12 + num7 > base.Width - 10)
			{
				num12 = _mousePos.X - num7 - num11;
			}
			if (num13 + num10 > base.Height - 10)
			{
				num13 = _mousePos.Y - num10 - num11;
			}
			if (num12 < 8)
			{
				num12 = 8;
			}
			if (num13 < 8)
			{
				num13 = 8;
			}
			Rectangle rectangle = new Rectangle(num12 + S(2f), num13 + S(5f), num7, num10);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rectangle, S(14f)))
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(95, 0, 0, 0)))
				{
					graphics.FillPath(brush, path);
				}
			}
			Rectangle rectangle2 = new Rectangle(num12, num13, num7, num10);
			using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(rectangle2, S(13f)))
			{
				using (LinearGradientBrush brush2 = new LinearGradientBrush(rectangle2, Color.FromArgb(248, 22, 27, 38), Color.FromArgb(248, 15, 19, 28), LinearGradientMode.Vertical))
				{
					using (Pen pen = new Pen(Color.FromArgb(140, 100, 116, 139), 1.2f))
					{
						graphics.FillPath(brush2, path2);
						graphics.DrawPath(pen, path2);
					}
				}
			}
			Rectangle rectangle3 = new Rectangle(num12 + num2, num13 + num2, num5, num6);
			int num14 = num3 / 2;
			int num15 = num4 / 2;
			int num16 = num5;
			int num17 = num6;
			int num18 = rectangle3.X;
			int num19 = rectangle3.Y;
			GraphicsState gstate = graphics.Save();
			using (GraphicsPath clip = DesktopTools.CreateRoundedRect(rectangle3, S(9f)))
			{
				graphics.SetClip(clip);
				graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
				graphics.PixelOffsetMode = PixelOffsetMode.Half;
				graphics.DrawImage(_screenBmp, new Rectangle(num18, num19, num16, num17), new Rectangle(_mousePos.X - num14, _mousePos.Y - num15, num3, num4), GraphicsUnit.Pixel);
				graphics.InterpolationMode = InterpolationMode.Default;
				graphics.PixelOffsetMode = PixelOffsetMode.Default;
				using (Pen pen2 = new Pen(Color.FromArgb(30, 255, 255, 255), 1f))
				{
					for (int i = 0; i <= num3; i++)
					{
						graphics.DrawLine(pen2, num18 + i * num, num19, num18 + i * num, num19 + num17);
					}
					for (int j = 0; j <= num4; j++)
					{
						graphics.DrawLine(pen2, num18, num19 + j * num, num18 + num16, num19 + j * num);
					}
				}
				int num20 = num18 + num14 * num;
				int num21 = num19 + num15 * num;
				using (Pen pen3 = new Pen(Color.FromArgb(95, 56, 189, 248), 1f))
				{
					graphics.DrawLine(pen3, rectangle3.Left, num21 + num / 2, num20 - 1, num21 + num / 2);
					graphics.DrawLine(pen3, num20 + num + 1, num21 + num / 2, rectangle3.Right, num21 + num / 2);
					graphics.DrawLine(pen3, num20 + num / 2, rectangle3.Top, num20 + num / 2, num21 - 1);
					graphics.DrawLine(pen3, num20 + num / 2, num21 + num + 1, num20 + num / 2, rectangle3.Bottom);
				}
				using (Pen pen4 = new Pen(Color.FromArgb(220, 0, 0, 0), 2.5f))
				{
					using (Pen pen5 = new Pen(Color.White, 1.5f))
					{
						graphics.DrawRectangle(pen4, num20, num21, num, num);
						graphics.DrawRectangle(pen5, num20, num21, num, num);
					}
				}
				string text = string.Format("{0}, {1}", _mousePos.X + _virtualBounds.Left, _mousePos.Y + _virtualBounds.Top);
				Size size = TextRenderer.MeasureText(text, _fCoord);
				Rectangle rectangle4 = new Rectangle(rectangle3.Right - size.Width - S(8f), rectangle3.Bottom - S(22f), size.Width + S(4f), S(18f));
				using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(rectangle4, S(4f)))
				{
					using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(185, 15, 23, 42)))
					{
						graphics.FillPath(brush3, path3);
					}
				}
				TextRenderer.DrawText(graphics, text, _fCoord, rectangle4, Color.FromArgb(226, 232, 240), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			}
			graphics.Restore(gstate);
			using (GraphicsPath path4 = DesktopTools.CreateRoundedRect(rectangle3, S(9f)))
			{
				using (Pen pen6 = new Pen(Color.FromArgb(110, 148, 163, 184), 1f))
				{
					graphics.DrawPath(pen6, path4);
				}
			}
			Color color = CurrentColor();
			int num22 = rectangle3.Bottom + S(12f);
			int num23 = S(48f);
			Rectangle rectangle5 = new Rectangle(num12 + num2, num22 + S(2f), num23, num23);
			using (GraphicsPath path5 = DesktopTools.CreateRoundedRect(rectangle5, S(10f)))
			{
				using (SolidBrush brush4 = new SolidBrush(color))
				{
					using (Pen pen7 = new Pen(Color.FromArgb(215, 255, 255, 255), 1.6f))
					{
						graphics.FillPath(brush4, path5);
						graphics.DrawPath(pen7, path5);
					}
				}
			}
			string text2 = FormatColor(color, _formatMode);
			string text3 = ((_formatMode == 0) ? "HEX" : ((_formatMode == 1) ? "RGB" : "HSL"));
			string text4 = FormatColor(color, (_formatMode + 1) % 3);
			string text5 = FormatColor(color, (_formatMode + 2) % 3);
			int num24 = rectangle5.Right + S(12f);
			int num25 = rectangle2.Right - num2 - num24;
			int num26 = S(36f);
			int num27 = S(18f);
			Rectangle rectangle6 = new Rectangle(rectangle2.Right - num2 - num26, num22 + S(3f), num26, num27);
			using (GraphicsPath path6 = DesktopTools.CreateRoundedRect(rectangle6, S(5f)))
			{
				using (SolidBrush brush5 = new SolidBrush(Color.FromArgb(56, 56, 189, 248)))
				{
					using (Pen pen8 = new Pen(Color.FromArgb(140, 56, 189, 248), 1f))
					{
						graphics.FillPath(brush5, path6);
						graphics.DrawPath(pen8, path6);
					}
				}
			}
			TextRenderer.DrawText(graphics, text3, _fBadge, rectangle6, Color.FromArgb(125, 211, 252), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			Rectangle bounds = new Rectangle(num24, num22, num25 - num26 - S(4f), S(24f));
			Font font = ((text2.Length > 10) ? _fSecondary : _fPrimary);
			TextRenderer.DrawText(graphics, text2, font, bounds, Color.White, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			TextRenderer.DrawText(bounds: new Rectangle(num24, num22 + S(27f), num25, S(20f)), dc: graphics, text: text4, font: _fSecondary, foreColor: Color.FromArgb(203, 213, 225), flags: TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			TextRenderer.DrawText(bounds: new Rectangle(num12 + num2, rectangle5.Bottom + S(10f), num7 - num2 * 2, S(20f)), dc: graphics, text: text5, font: _fSecondary, foreColor: Color.FromArgb(148, 163, 184), flags: TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			int num28 = rectangle2.Bottom - num9 - S(4f);
			using (Pen pen9 = new Pen(Color.FromArgb(50, 148, 163, 184), 1f))
			{
				graphics.DrawLine(pen9, num12 + num2, num28, rectangle2.Right - num2, num28);
			}
			TextRenderer.DrawText(bounds: new Rectangle(num12 + num2, num28 + S(3f), num7 - num2 * 2, num9), dc: graphics, text: "左键复制  ·  Tab 切换格式  ·  Esc 取消", font: _fFooter, foreColor: Color.FromArgb(148, 163, 184), flags: TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (_screenBmp != null)
				{
					_screenBmp.Dispose();
				}
				if (_fPrimary != null)
				{
					_fPrimary.Dispose();
				}
				if (_fSecondary != null)
				{
					_fSecondary.Dispose();
				}
				if (_fBadge != null)
				{
					_fBadge.Dispose();
				}
				if (_fCoord != null)
				{
					_fCoord.Dispose();
				}
				if (_fFooter != null)
				{
					_fFooter.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}
