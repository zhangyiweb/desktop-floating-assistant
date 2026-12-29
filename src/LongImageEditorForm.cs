using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class LongImageEditorForm : Form
	{
		private sealed class EditItem
		{
			public int Tool;

			public Color Color;

			public float Width;

			public PointF Start;

			public PointF End;

			public List<PointF> Points;
		}

		private readonly Bitmap _sourceBmp;

		private readonly Point _pinOrigin;

		private readonly Action<Bitmap, Point> _onPin;

		private readonly float _dpi;

		private readonly List<EditItem> _items = new List<EditItem>();

		private EditItem _drawing;

		private int _activeTool = 3;

		private readonly Color _activeColor = Color.FromArgb(239, 68, 68);

		private float _scrollY;

		private float _scale;

		private Rectangle _canvasRect;

		private Rectangle _barRect;

		private readonly Rectangle[] _toolRects = new Rectangle[10];

		private static readonly string[] ToolTips = new string[10] { "矩形", "椭圆", "箭头", "画笔", "马赛克", "撤销", "贴图", "保存", "取消", "复制" };

		private int _hoverIdx = -1;

		private int[] _cachedPixels;

		private readonly LongBarTooltipForm _tipPopup;

		public LongImageEditorForm(Bitmap sourceBmp, Point pinOrigin, Action<Bitmap, Point> onPin)
		{
			_sourceBmp = sourceBmp;
			_pinOrigin = pinOrigin;
			_onPin = onPin;
			float num = 1f;
			using (Graphics graphics = CreateGraphics())
			{
				num = Math.Max(1f, graphics.DpiX / 96f);
			}
			_dpi = num;
			Rectangle workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
			int num2 = (int)((float)workingArea.Width * 0.8f);
			int val = (int)((float)workingArea.Height * 0.86f);
			int num3 = (int)(54f * num);
			int num4 = (int)(16f * num);
			_scale = Math.Min(1f, (float)(num2 - num4 * 2) / (float)Math.Max(1, _sourceBmp.Width));
			int num5 = Math.Max((int)(480f * num), (int)Math.Ceiling((float)_sourceBmp.Width * _scale) + num4 * 2);
			int num6 = Math.Min(val, (int)Math.Ceiling((float)_sourceBmp.Height * _scale) + num4 * 2 + num3);
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.CenterScreen;
			base.Size = new Size(num5, num6);
			base.TopMost = true;
			base.ShowInTaskbar = true;
			Text = "编辑长截图";
			DoubleBuffered = true;
			base.KeyPreview = true;
			BackColor = Color.FromArgb(20, 26, 38);
			_canvasRect = new Rectangle(num4, num4, base.Width - num4 * 2, base.Height - num4 * 2 - num3);
			_barRect = new Rectangle((base.Width - (int)(444f * num)) / 2, base.Height - num3 + (int)(4f * num), (int)(444f * num), (int)(42f * num));
			int num7 = _barRect.Left + (int)(8f * num);
			int num8 = (int)(40f * num);
			int num9 = (int)(34f * num);
			int num10 = _barRect.Top + (_barRect.Height - num9) / 2;
			for (int i = 0; i < 10; i++)
			{
				if (i == 6)
				{
					num7 += (int)(12f * num);
				}
				_toolRects[i] = new Rectangle(num7, num10, num8, num9);
				num7 += num8 + (int)(2f * num);
			}
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, base.Width, base.Height), 12f * num))
			{
				base.Region = new Region(path);
			}
			_tipPopup = new LongBarTooltipForm(num);
		}

		private float MaxScrollY()
		{
			return Math.Max(0f, (float)_sourceBmp.Height * _scale - (float)_canvasRect.Height);
		}

		private PointF ClientToImage(Point pt)
		{
			float num = (float)_sourceBmp.Width * _scale;
			float num2 = (float)_canvasRect.Left + ((float)_canvasRect.Width - num) * 0.5f;
			float val = ((float)pt.X - num2) / _scale;
			float val2 = ((float)(pt.Y - _canvasRect.Top) + _scrollY) / _scale;
			return new PointF(Math.Max(0f, Math.Min(_sourceBmp.Width, val)), Math.Max(0f, Math.Min(_sourceBmp.Height, val2)));
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			_scrollY = Math.Max(0f, Math.Min(MaxScrollY(), _scrollY - (float)e.Delta * 0.65f));
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			graphics.Clear(Color.FromArgb(20, 26, 38));
			GraphicsState gstate = graphics.Save();
			graphics.SetClip(_canvasRect);
			float num = (float)_sourceBmp.Width * _scale;
			float num2 = (float)_sourceBmp.Height * _scale;
			float dx = (float)_canvasRect.Left + ((float)_canvasRect.Width - num) * 0.5f;
			float dy = (float)_canvasRect.Top - _scrollY;
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics.DrawImage(_sourceBmp, dx, dy, num, num2);
			graphics.TranslateTransform(dx, dy);
			graphics.ScaleTransform(_scale, _scale);
			for (int i = 0; i < _items.Count; i++)
			{
				DrawEditItem(graphics, _items[i]);
			}
			if (_drawing != null)
			{
				DrawEditItem(graphics, _drawing);
			}
			graphics.Restore(gstate);
			float num3 = MaxScrollY();
			if (num3 > 1f)
			{
				float num4 = (float)_canvasRect.Height / ((float)_sourceBmp.Height * _scale);
				float num5 = Math.Max(28f * _dpi, (float)_canvasRect.Height * num4);
				float num6 = (float)_canvasRect.Top + _scrollY / num3 * ((float)_canvasRect.Height - num5);
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(140, 148, 163, 184)))
				{
					graphics.FillRectangle(brush, (float)_canvasRect.Right - 5f * _dpi, num6, 4f * _dpi, num5);
				}
			}
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(_barRect, 8f * _dpi))
			{
				using (SolidBrush brush2 = new SolidBrush(Color.White))
				{
					using (Pen pen = new Pen(Color.FromArgb(203, 213, 225), 1f))
					{
						graphics.FillPath(brush2, path);
						graphics.DrawPath(pen, path);
					}
				}
			}
			float num7 = (float)_toolRects[5].Right + 6f * _dpi;
			using (Pen pen2 = new Pen(Color.FromArgb(226, 232, 240), 1f))
			{
				graphics.DrawLine(pen2, num7, (float)_barRect.Top + 9f * _dpi, num7, (float)_barRect.Bottom - 9f * _dpi);
			}
			for (int j = 0; j < 10; j++)
			{
				Rectangle rectangle = _toolRects[j];
				bool flag = j < 5 && _activeTool == j + 1;
				if (flag || j == _hoverIdx)
				{
					using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(rectangle, 6f * _dpi))
					{
						using (SolidBrush brush3 = new SolidBrush(flag ? Color.FromArgb(219, 234, 254) : Color.FromArgb(238, 242, 246)))
						{
							graphics.FillPath(brush3, path2);
						}
					}
				}
				DrawEditorIcon(graphics, j, rectangle, flag);
			}
			using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f), 11.5f * _dpi))
			{
				using (Pen pen3 = new Pen(Color.FromArgb(51, 65, 92), 1f))
				{
					graphics.DrawPath(pen3, path3);
				}
			}
		}

		private void DrawEditorIcon(Graphics g, int idx, Rectangle r, bool active)
		{
			float num = (float)r.Left + (float)r.Width * 0.5f;
			float num2 = (float)r.Top + (float)r.Height * 0.5f;
			float dpi = _dpi;
			Color color = (active ? Color.FromArgb(37, 99, 235) : Color.FromArgb(51, 65, 85));
			using (Pen pen = new Pen(color, 1.8f * dpi))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				pen.LineJoin = LineJoin.Round;
				switch (idx)
				{
				case 0:
					g.DrawRectangle(pen, num - 7f * dpi, num2 - 5.5f * dpi, 14f * dpi, 11f * dpi);
					break;
				case 1:
					g.DrawEllipse(pen, num - 7f * dpi, num2 - 5.5f * dpi, 14f * dpi, 11f * dpi);
					break;
				case 2:
					g.DrawLine(pen, num - 6f * dpi, num2 + 6f * dpi, num + 6f * dpi, num2 - 6f * dpi);
					g.DrawLine(pen, num + 6f * dpi, num2 - 6f * dpi, num + 0.5f * dpi, num2 - 6f * dpi);
					g.DrawLine(pen, num + 6f * dpi, num2 - 6f * dpi, num + 6f * dpi, num2 - 0.5f * dpi);
					break;
				case 3:
					g.DrawBezier(pen, num - 6.5f * dpi, num2 + 4f * dpi, num - 2f * dpi, num2 - 6f * dpi, num + 2f * dpi, num2 + 6f * dpi, num + 6.5f * dpi, num2 - 4f * dpi);
					break;
				case 4:
				{
					using (SolidBrush brush = new SolidBrush(color))
					{
						g.FillRectangle(brush, num - 6f * dpi, num2 - 6f * dpi, 6f * dpi, 6f * dpi);
						g.FillRectangle(brush, num, num2, 6f * dpi, 6f * dpi);
					}
					g.DrawRectangle(pen, num - 6f * dpi, num2 - 6f * dpi, 12f * dpi, 12f * dpi);
					break;
				}
				case 5:
					g.DrawArc(pen, num - 6f * dpi, num2 - 4f * dpi, 12f * dpi, 10f * dpi, 180f, 180f);
					g.DrawLine(pen, num - 6f * dpi, num2 + 1f * dpi, num - 9f * dpi, num2 - 2f * dpi);
					g.DrawLine(pen, num - 6f * dpi, num2 + 1f * dpi, num - 3f * dpi, num2 - 2f * dpi);
					break;
				case 6:
					g.DrawLine(pen, num - 5f * dpi, num2 - 5f * dpi, num + 5f * dpi, num2 + 5f * dpi);
					g.DrawLine(pen, num - 1f * dpi, num2 - 7f * dpi, num + 7f * dpi, num2 + 1f * dpi);
					g.DrawLine(pen, num - 7f * dpi, num2 + 7f * dpi, num - 1f * dpi, num2 + 1f * dpi);
					break;
				case 7:
					g.DrawLine(pen, num, num2 - 7f * dpi, num, num2 + 2.5f * dpi);
					g.DrawLine(pen, num - 3.5f * dpi, num2 - 1f * dpi, num, num2 + 2.8f * dpi);
					g.DrawLine(pen, num + 3.5f * dpi, num2 - 1f * dpi, num, num2 + 2.8f * dpi);
					g.DrawLine(pen, num - 7f * dpi, num2 + 2f * dpi, num - 7f * dpi, num2 + 7f * dpi);
					g.DrawLine(pen, num - 7f * dpi, num2 + 7f * dpi, num + 7f * dpi, num2 + 7f * dpi);
					g.DrawLine(pen, num + 7f * dpi, num2 + 7f * dpi, num + 7f * dpi, num2 + 2f * dpi);
					break;
				case 8:
				{
					using (Pen pen3 = new Pen(Color.FromArgb(239, 83, 80), 2.1f * dpi))
					{
						pen3.StartCap = LineCap.Round;
						pen3.EndCap = LineCap.Round;
						g.DrawLine(pen3, num - 5.5f * dpi, num2 - 5.5f * dpi, num + 5.5f * dpi, num2 + 5.5f * dpi);
						g.DrawLine(pen3, num + 5.5f * dpi, num2 - 5.5f * dpi, num - 5.5f * dpi, num2 + 5.5f * dpi);
						break;
					}
				}
				case 9:
				{
					using (Pen pen2 = new Pen(Color.FromArgb(7, 193, 96), 2.3f * dpi))
					{
						pen2.StartCap = LineCap.Round;
						pen2.EndCap = LineCap.Round;
						pen2.LineJoin = LineJoin.Round;
						g.DrawLine(pen2, num - 7f * dpi, num2 + 0.5f * dpi, num - 1.5f * dpi, num2 + 5.5f * dpi);
						g.DrawLine(pen2, num - 1.5f * dpi, num2 + 5.5f * dpi, num + 7.5f * dpi, num2 - 5f * dpi);
						break;
					}
				}
				}
			}
		}

		private void DrawEditItem(Graphics g, EditItem it)
		{
			if (it.Tool == 1 || it.Tool == 2)
			{
				RectangleF rect = new RectangleF(Math.Min(it.Start.X, it.End.X), Math.Min(it.Start.Y, it.End.Y), Math.Abs(it.End.X - it.Start.X), Math.Abs(it.End.Y - it.Start.Y));
				using (Pen pen = new Pen(it.Color, it.Width))
				{
					if (it.Tool == 1)
					{
						g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
					}
					else
					{
						g.DrawEllipse(pen, rect);
					}
					return;
				}
			}
			if (it.Tool == 3)
			{
				using (Pen pen2 = new Pen(it.Color, it.Width))
				{
					pen2.StartCap = LineCap.Round;
					pen2.CustomEndCap = new AdjustableArrowCap(4.5f, 5.5f, true);
					g.DrawLine(pen2, it.Start, it.End);
					return;
				}
			}
			if (it.Tool == 4 && it.Points != null && it.Points.Count > 1)
			{
				using (Pen pen3 = new Pen(it.Color, it.Width))
				{
					pen3.StartCap = LineCap.Round;
					pen3.EndCap = LineCap.Round;
					pen3.LineJoin = LineJoin.Round;
					g.DrawLines(pen3, it.Points.ToArray());
					return;
				}
			}
			if (it.Tool != 5 || it.Points == null)
			{
				return;
			}
			if (_cachedPixels == null)
			{
				_cachedPixels = new int[_sourceBmp.Width * _sourceBmp.Height];
				BitmapData bitmapData = _sourceBmp.LockBits(new Rectangle(0, 0, _sourceBmp.Width, _sourceBmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
				try
				{
					Marshal.Copy(bitmapData.Scan0, _cachedPixels, 0, _cachedPixels.Length);
				}
				finally
				{
					_sourceBmp.UnlockBits(bitmapData);
				}
			}
			int num = 12;
			for (int i = 0; i < it.Points.Count; i++)
			{
				int num2 = (int)it.Points[i].X / num * num;
				int num3 = (int)it.Points[i].Y / num * num;
				int num4 = Math.Max(0, Math.Min(_sourceBmp.Width - 1, num2 + num / 2));
				int num5 = Math.Max(0, Math.Min(_sourceBmp.Height - 1, num3 + num / 2));
				Color color = Color.FromArgb(_cachedPixels[num5 * _sourceBmp.Width + num4]);
				using (SolidBrush brush = new SolidBrush(color))
				{
					g.FillRectangle(brush, num2, num3, num, num);
				}
			}
		}

		private Bitmap RenderFinal()
		{
			Bitmap bitmap = (Bitmap)_sourceBmp.Clone();
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				for (int i = 0; i < _items.Count; i++)
				{
					DrawEditItem(graphics, _items[i]);
				}
				return bitmap;
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			for (int i = 0; i < 10; i++)
			{
				if (!_toolRects[i].Contains(e.Location))
				{
					continue;
				}
				if (i < 5)
				{
					_activeTool = i + 1;
					Invalidate();
					return;
				}
				switch (i)
				{
				case 5:
					if (_items.Count > 0)
					{
						_items.RemoveAt(_items.Count - 1);
						Invalidate();
					}
					break;
				case 6:
				{
					Bitmap arg = RenderFinal();
					Close();
					if (_onPin != null)
					{
						_onPin(arg, _pinOrigin);
					}
					break;
				}
				case 7:
					SaveEdited();
					break;
				case 8:
					Close();
					break;
				case 9:
				{
					using (Bitmap image = RenderFinal())
					{
						try
						{
							Clipboard.SetImage(image);
							DesktopTools.ShowToast("长截图已复制", Color.FromArgb(7, 193, 96));
						}
						catch
						{
						}
					}
					Close();
					break;
				}
				}
				return;
			}
			if (_canvasRect.Contains(e.Location))
			{
				PointF pointF = ClientToImage(e.Location);
				_drawing = new EditItem();
				_drawing.Tool = _activeTool;
				_drawing.Color = _activeColor;
				_drawing.Width = 4f;
				_drawing.Start = pointF;
				_drawing.End = pointF;
				if (_activeTool == 4 || _activeTool == 5)
				{
					_drawing.Points = new List<PointF>();
					_drawing.Points.Add(pointF);
				}
				base.Capture = true;
				Invalidate();
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_drawing != null)
			{
				PointF pointF = ClientToImage(e.Location);
				_drawing.End = pointF;
				if (_drawing.Points != null)
				{
					_drawing.Points.Add(pointF);
				}
				Invalidate();
				return;
			}
			int num = -1;
			for (int i = 0; i < 10; i++)
			{
				if (_toolRects[i].Contains(e.Location))
				{
					num = i;
					break;
				}
			}
			if (num != _hoverIdx)
			{
				_hoverIdx = num;
				Cursor = ((num >= 0) ? Cursors.Hand : (_canvasRect.Contains(e.Location) ? Cursors.Cross : Cursors.Default));
				Invalidate();
				if (num >= 0)
				{
					Point centerBelow = PointToScreen(new Point(_toolRects[num].Left + _toolRects[num].Width / 2, _barRect.Top - (int)(32f * _dpi)));
					_tipPopup.ShowTip(ToolTips[num], centerBelow);
				}
				else
				{
					_tipPopup.Hide();
				}
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hoverIdx != -1)
			{
				_hoverIdx = -1;
				Invalidate();
			}
			if (_tipPopup != null)
			{
				_tipPopup.Hide();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (_drawing != null)
			{
				_items.Add(_drawing);
				_drawing = null;
				base.Capture = false;
				Invalidate();
			}
		}

		private void SaveEdited()
		{
			base.TopMost = false;
			try
			{
				using (SaveFileDialog saveFileDialog = new SaveFileDialog())
				{
					saveFileDialog.Title = "保存长截图";
					saveFileDialog.Filter = "PNG 图片 (*.png)|*.png|JPEG 图片 (*.jpg)|*.jpg";
					saveFileDialog.FileName = "长截图_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
					if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
					{
						using (Bitmap bitmap = RenderFinal())
						{
							ImageFormat format = ((Path.GetExtension(saveFileDialog.FileName).ToLowerInvariant() == ".png") ? ImageFormat.Png : ImageFormat.Jpeg);
							bitmap.Save(saveFileDialog.FileName, format);
						}
						Close();
						DesktopTools.ShowToast("长截图已保存: " + Path.GetFileName(saveFileDialog.FileName), Color.FromArgb(22, 119, 255));
						return;
					}
				}
			}
			catch
			{
			}
			base.TopMost = true;
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
			else if (e.Control && e.KeyCode == Keys.Z && _items.Count > 0)
			{
				_items.RemoveAt(_items.Count - 1);
				Invalidate();
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (_tipPopup != null && !_tipPopup.IsDisposed)
				{
					_tipPopup.Close();
					_tipPopup.Dispose();
				}
				if (_sourceBmp != null)
				{
					_sourceBmp.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}
