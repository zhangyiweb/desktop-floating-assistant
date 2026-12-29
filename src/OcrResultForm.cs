using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class OcrResultForm : Form
	{
		private readonly RichTextBox _box;

		private readonly float _dpi;

		private readonly bool _autoCopied;

		private readonly int _charCount;

		private readonly int _lineCount;

		private readonly string _statusText;

		private Rectangle _headerRect;

		private Rectangle _closeBtnRect;

		private Rectangle _cardRect;

		private Rectangle _btnSelectRect;

		private Rectangle _btnCopyRect;

		private Rectangle _btnCloseRect;

		private Rectangle _resizeGripRect;

		private int _hoverZone;

		private bool _dragging;

		private bool _resizing;

		private Point _dragStartScreen;

		private Point _dragStartLoc;

		private Size _resizeStartSize;

		public OcrResultForm(string text, string error)
		{
			float num = 1f;
			using (Graphics graphics = CreateGraphics())
			{
				num = Math.Max(1f, graphics.DpiX / 96f);
			}
			_dpi = num;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.CenterScreen;
			base.Size = new Size((int)(620f * num), (int)(440f * num));
			MinimumSize = new Size((int)(460f * num), (int)(300f * num));
			base.TopMost = true;
			base.ShowInTaskbar = true;
			Text = "提取文字 (OCR)";
			base.KeyPreview = true;
			DoubleBuffered = true;
			BackColor = Color.FromArgb(17, 24, 39);
			_box = new RichTextBox();
			_box.Multiline = true;
			_box.WordWrap = true;
			_box.ScrollBars = RichTextBoxScrollBars.Vertical;
			_box.BorderStyle = BorderStyle.None;
			_box.BackColor = Color.FromArgb(26, 35, 52);
			_box.ForeColor = Color.FromArgb(241, 245, 249);
			_box.Font = new Font("Microsoft YaHei UI", 15f * num, FontStyle.Regular, GraphicsUnit.Pixel);
			_box.DetectUrls = false;
			_box.HideSelection = false;
			if (!string.IsNullOrEmpty(error))
			{
				_box.Text = "识别失败：" + error;
				_statusText = "OCR 识别遇到错误";
			}
			else if (string.IsNullOrEmpty(text))
			{
				_box.Text = "未识别到文字，请尝试放大选区或选择更清晰的文字区域。";
				_statusText = "未检测到文字";
			}
			else
			{
				_box.Text = text;
				_charCount = text.Length;
				_lineCount = text.Split('\n').Length;
				try
				{
					Clipboard.SetText(text);
					_autoCopied = true;
				}
				catch
				{
				}
				_statusText = string.Format("共 {0} 字 · {1} 行 · 可直接编辑", _charCount, _lineCount);
			}
			base.Controls.Add(_box);
			UpdateLayout();
		}

		private void UpdateLayout()
		{
			int num = (int)(16f * _dpi);
			int num2 = (int)(50f * _dpi);
			int num3 = (int)(62f * _dpi);
			_headerRect = new Rectangle(0, 0, base.Width, num2);
			int num4 = (int)(28f * _dpi);
			_closeBtnRect = new Rectangle(base.Width - num - num4, (num2 - num4) / 2, num4, num4);
			_cardRect = new Rectangle(num, num2 + (int)(2f * _dpi), base.Width - num * 2, base.Height - num2 - num3 - (int)(4f * _dpi));
			int num5 = (int)(12f * _dpi);
			_box.Bounds = new Rectangle(_cardRect.X + num5, _cardRect.Y + num5, Math.Max(40, _cardRect.Width - num5 * 2), Math.Max(40, _cardRect.Height - num5 * 2));
			int num6 = (int)(36f * _dpi);
			int num7 = base.Height - num3 + (num3 - num6) / 2;
			int num8 = (int)(10f * _dpi);
			int num9 = (int)(78f * _dpi);
			int num10 = (int)(114f * _dpi);
			int num11 = (int)(74f * _dpi);
			_btnCloseRect = new Rectangle(base.Width - num - num9, num7, num9, num6);
			_btnCopyRect = new Rectangle(_btnCloseRect.Left - num8 - num10, num7, num10, num6);
			_btnSelectRect = new Rectangle(_btnCopyRect.Left - num8 - num11, num7, num11, num6);
			int num12 = (int)(16f * _dpi);
			_resizeGripRect = new Rectangle(base.Width - num12, base.Height - num12, num12, num12);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, base.Width, base.Height), 14f * _dpi))
			{
				base.Region = new Region(path);
			}
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			if (_box != null)
			{
				UpdateLayout();
				Invalidate();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(17, 24, 39)))
			{
				graphics.FillRectangle(brush, base.ClientRectangle);
			}
			using (LinearGradientBrush brush2 = new LinearGradientBrush(new Rectangle(0, 0, base.Width, _headerRect.Height), Color.FromArgb(24, 34, 54), Color.FromArgb(17, 24, 39), LinearGradientMode.Vertical))
			{
				graphics.FillRectangle(brush2, _headerRect);
			}
			int num = (int)(16f * _dpi);
			int num2 = (int)(26f * _dpi);
			Rectangle rectangle = new Rectangle(num, (_headerRect.Height - num2) / 2, num2, num2);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rectangle, 7f * _dpi))
			{
				using (LinearGradientBrush brush3 = new LinearGradientBrush(rectangle, Color.FromArgb(14, 165, 233), Color.FromArgb(59, 130, 246), 45f))
				{
					graphics.FillPath(brush3, path);
				}
			}
			using (Pen pen = new Pen(Color.White, 1.8f * _dpi))
			{
				float num3 = (float)rectangle.X + (float)rectangle.Width * 0.25f;
				float num4 = (float)rectangle.Y + (float)rectangle.Height * 0.3f;
				float num5 = (float)rectangle.Width * 0.5f;
				graphics.DrawLine(pen, num3, num4, num3 + num5, num4);
				graphics.DrawLine(pen, num3, num4 + (float)rectangle.Height * 0.2f, num3 + num5 * 0.85f, num4 + (float)rectangle.Height * 0.2f);
				graphics.DrawLine(pen, num3, num4 + (float)rectangle.Height * 0.4f, num3 + num5 * 0.65f, num4 + (float)rectangle.Height * 0.4f);
			}
			float num6 = (float)rectangle.Right + 10f * _dpi;
			using (Font font = new Font("Microsoft YaHei UI", 14.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush4 = new SolidBrush(Color.FromArgb(241, 245, 249)))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.LineAlignment = StringAlignment.Center;
						graphics.DrawString("提取文字", font, brush4, new RectangleF(num6, 0f, 120f * _dpi, _headerRect.Height), stringFormat);
					}
				}
			}
			if (_autoCopied)
			{
				RectangleF rectangleF = new RectangleF(num6 + 74f * _dpi, ((float)_headerRect.Height - 22f * _dpi) * 0.5f, 92f * _dpi, 22f * _dpi);
				using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(rectangleF, 11f * _dpi))
				{
					using (SolidBrush brush5 = new SolidBrush(Color.FromArgb(32, 34, 197, 94)))
					{
						using (Pen pen2 = new Pen(Color.FromArgb(90, 34, 197, 94), 1f))
						{
							graphics.FillPath(brush5, path2);
							graphics.DrawPath(pen2, path2);
						}
					}
				}
				using (Font font2 = new Font("Microsoft YaHei UI", 11f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush6 = new SolidBrush(Color.FromArgb(74, 222, 128)))
					{
						using (StringFormat stringFormat2 = new StringFormat())
						{
							stringFormat2.Alignment = StringAlignment.Center;
							stringFormat2.LineAlignment = StringAlignment.Center;
							graphics.DrawString("✓ 已自动复制", font2, brush6, rectangleF, stringFormat2);
						}
					}
				}
			}
			if (_hoverZone == 1)
			{
				using (SolidBrush brush7 = new SolidBrush(Color.FromArgb(220, 239, 68, 68)))
				{
					graphics.FillEllipse(brush7, _closeBtnRect);
				}
			}
			else
			{
				using (SolidBrush brush8 = new SolidBrush(Color.FromArgb(30, 41, 59)))
				{
					graphics.FillEllipse(brush8, _closeBtnRect);
				}
			}
			using (Pen pen3 = new Pen((_hoverZone == 1) ? Color.White : Color.FromArgb(148, 163, 184), 1.8f * _dpi))
			{
				pen3.StartCap = LineCap.Round;
				pen3.EndCap = LineCap.Round;
				float num7 = 8.5f * _dpi;
				graphics.DrawLine(pen3, (float)_closeBtnRect.Left + num7, (float)_closeBtnRect.Top + num7, (float)_closeBtnRect.Right - num7, (float)_closeBtnRect.Bottom - num7);
				graphics.DrawLine(pen3, (float)_closeBtnRect.Right - num7, (float)_closeBtnRect.Top + num7, (float)_closeBtnRect.Left + num7, (float)_closeBtnRect.Bottom - num7);
			}
			using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(_cardRect, 10f * _dpi))
			{
				using (SolidBrush brush9 = new SolidBrush(Color.FromArgb(26, 35, 52)))
				{
					using (Pen pen4 = new Pen(Color.FromArgb(44, 58, 84), 1f))
					{
						graphics.FillPath(brush9, path3);
						graphics.DrawPath(pen4, path3);
					}
				}
			}
			using (Font font3 = new Font("Microsoft YaHei UI", 12f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush10 = new SolidBrush(Color.FromArgb(148, 163, 184)))
				{
					using (StringFormat stringFormat3 = new StringFormat())
					{
						stringFormat3.LineAlignment = StringAlignment.Center;
						graphics.DrawString(layoutRectangle: new RectangleF((float)num + 2f * _dpi, _btnCopyRect.Top, Math.Max(40f, (float)(_btnSelectRect.Left - num) - 14f * _dpi), _btnCopyRect.Height), s: _statusText ?? "", font: font3, brush: brush10, format: stringFormat3);
					}
				}
			}
			DrawPillButton(graphics, _btnSelectRect, "全选", false, _hoverZone == 2, false);
			DrawPillButton(graphics, _btnCopyRect, "复制全部", true, _hoverZone == 3, true);
			DrawPillButton(graphics, _btnCloseRect, "关闭", false, _hoverZone == 4, false);
			using (SolidBrush brush11 = new SolidBrush(Color.FromArgb(71, 85, 105)))
			{
				float num8 = 2.2f * _dpi;
				graphics.FillEllipse(brush11, (float)base.Width - 8f * _dpi, (float)base.Height - 8f * _dpi, num8, num8);
				graphics.FillEllipse(brush11, (float)base.Width - 13f * _dpi, (float)base.Height - 8f * _dpi, num8, num8);
				graphics.FillEllipse(brush11, (float)base.Width - 8f * _dpi, (float)base.Height - 13f * _dpi, num8, num8);
			}
			using (GraphicsPath path4 = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f), 13.5f * _dpi))
			{
				using (Pen pen5 = new Pen(Color.FromArgb(51, 65, 92), 1f))
				{
					graphics.DrawPath(pen5, path4);
				}
			}
		}

		private void DrawPillButton(Graphics g, Rectangle rect, string label, bool primary, bool hovered, bool withCopyIcon)
		{
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rect, 9f * _dpi))
			{
				if (primary)
				{
					Color color = (hovered ? Color.FromArgb(59, 130, 246) : Color.FromArgb(37, 99, 235));
					Color color2 = (hovered ? Color.FromArgb(96, 165, 250) : Color.FromArgb(59, 130, 246));
					using (LinearGradientBrush brush = new LinearGradientBrush(rect, color, color2, LinearGradientMode.Horizontal))
					{
						g.FillPath(brush, path);
					}
				}
				else
				{
					Color color3 = (hovered ? Color.FromArgb(46, 61, 89) : Color.FromArgb(30, 41, 59));
					Color color4 = (hovered ? Color.FromArgb(94, 114, 150) : Color.FromArgb(54, 69, 97));
					using (SolidBrush brush2 = new SolidBrush(color3))
					{
						using (Pen pen = new Pen(color4, 1f))
						{
							g.FillPath(brush2, path);
							g.DrawPath(pen, path);
						}
					}
				}
			}
			using (Font font = new Font("Microsoft YaHei UI", 13f * _dpi, primary ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush3 = new SolidBrush(primary ? Color.White : Color.FromArgb(226, 232, 240)))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.Alignment = StringAlignment.Center;
						stringFormat.LineAlignment = StringAlignment.Center;
						if (withCopyIcon)
						{
							float num = (float)rect.Left + 15f * _dpi;
							float num2 = (float)rect.Top + ((float)rect.Height - 13f * _dpi) * 0.5f;
							using (Pen pen2 = new Pen(Color.White, 1.5f * _dpi))
							{
								g.DrawRectangle(pen2, num, num2 + 3f * _dpi, 8.5f * _dpi, 9.5f * _dpi);
								g.DrawLine(pen2, num + 3f * _dpi, num2 + 3f * _dpi, num + 3f * _dpi, num2);
								g.DrawLine(pen2, num + 3f * _dpi, num2, num + 11.5f * _dpi, num2);
								g.DrawLine(pen2, num + 11.5f * _dpi, num2, num + 11.5f * _dpi, num2 + 9.5f * _dpi);
								g.DrawLine(pen2, num + 11.5f * _dpi, num2 + 9.5f * _dpi, num + 8.5f * _dpi, num2 + 9.5f * _dpi);
							}
							RectangleF layoutRectangle = new RectangleF((float)rect.Left + 24f * _dpi, rect.Top, (float)rect.Width - 28f * _dpi, rect.Height);
							g.DrawString(label, font, brush3, layoutRectangle, stringFormat);
						}
						else
						{
							g.DrawString(label, font, brush3, rect, stringFormat);
						}
					}
				}
			}
		}

		private int HitZone(Point pt)
		{
			if (_closeBtnRect.Contains(pt))
			{
				return 1;
			}
			if (_btnSelectRect.Contains(pt))
			{
				return 2;
			}
			if (_btnCopyRect.Contains(pt))
			{
				return 3;
			}
			if (_btnCloseRect.Contains(pt))
			{
				return 4;
			}
			return 0;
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
			if (_resizing)
			{
				Point position2 = Cursor.Position;
				int num = Math.Max(MinimumSize.Width, _resizeStartSize.Width + (position2.X - _dragStartScreen.X));
				int num2 = Math.Max(MinimumSize.Height, _resizeStartSize.Height + (position2.Y - _dragStartScreen.Y));
				base.Size = new Size(num, num2);
				return;
			}
			int num3 = HitZone(e.Location);
			if (num3 != _hoverZone)
			{
				_hoverZone = num3;
				Invalidate();
			}
			if (_resizeGripRect.Contains(e.Location))
			{
				Cursor = Cursors.SizeNWSE;
			}
			else if (num3 > 0)
			{
				Cursor = Cursors.Hand;
			}
			else
			{
				Cursor = Cursors.Default;
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hoverZone != 0)
			{
				_hoverZone = 0;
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
			switch (HitZone(e.Location))
			{
			case 1:
			case 4:
				Close();
				return;
			case 2:
				_box.Focus();
				_box.SelectAll();
				return;
			case 3:
				try
				{
					if (!string.IsNullOrEmpty(_box.Text))
					{
						Clipboard.SetText(_box.Text);
						DesktopTools.ShowToast("已复制识别文字到剪贴板", Color.FromArgb(34, 197, 94));
					}
					return;
				}
				catch
				{
					return;
				}
			}
			if (_resizeGripRect.Contains(e.Location))
			{
				_resizing = true;
				_dragStartScreen = Cursor.Position;
				_resizeStartSize = base.Size;
				base.Capture = true;
			}
			else if (_headerRect.Contains(e.Location))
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
			_resizing = false;
			base.Capture = false;
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
		}
	}
}
