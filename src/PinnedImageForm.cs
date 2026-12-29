using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class PinnedImageForm : Form
	{
		private Bitmap _bmp;

		private double _zoom = 1.0;

		private bool _dragging;

		private Point _dragCursorStart;

		private Point _dragFormStart;

		private string _hudText;

		private readonly Font _hudFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);

		private readonly Timer _hudTimer;

		private readonly ContextMenuStrip _menu;

		public PinnedImageForm(Bitmap bmp, Point screenLocation)
		{
			_bmp = bmp;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.ShowInTaskbar = false;
			base.TopMost = true;
			DoubleBuffered = true;
			base.KeyPreview = true;
			BackColor = Color.FromArgb(30, 34, 46);
			base.Padding = new Padding(2);
			base.Size = new Size(_bmp.Width + 4, _bmp.Height + 4);
			base.Location = new Point(screenLocation.X - 2, screenLocation.Y - 2);
			_hudTimer = new Timer();
			_hudTimer.Interval = 900;
			Timer hudTimer = _hudTimer;
			EventHandler value = delegate
			{
				_hudTimer.Stop();
				_hudText = null;
				Invalidate();
			};
			hudTimer.Tick += value;
			_menu = BuildMenu();
			ContextMenuStrip = _menu;
		}

		private ContextMenuStrip BuildMenu()
		{
			ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("复制图像 (Ctrl+C)");
			toolStripMenuItem.Click += delegate
			{
				CopyImage();
			};
			ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem("另存为... (Ctrl+S)");
			toolStripMenuItem2.Click += delegate
			{
				SaveImage();
			};
			ToolStripMenuItem toolStripMenuItem3 = new ToolStripMenuItem("恢复 100% 大小");
			toolStripMenuItem3.Click += delegate
			{
				_zoom = 1.0;
				ApplyZoom(new Point(base.Left + base.Width / 2, base.Top + base.Height / 2));
				ShowHud("100%");
			};
			ToolStripMenuItem toolStripMenuItem4 = new ToolStripMenuItem("顺时针旋转 90°");
			toolStripMenuItem4.Click += delegate
			{
				_bmp.RotateFlip(RotateFlipType.Rotate90FlipNone);
				ApplyZoom(new Point(base.Left + base.Width / 2, base.Top + base.Height / 2));
			};
			ToolStripMenuItem toolStripMenuItem5 = new ToolStripMenuItem("水平翻转");
			toolStripMenuItem5.Click += delegate
			{
				_bmp.RotateFlip(RotateFlipType.RotateNoneFlipX);
				Invalidate();
			};
			ToolStripMenuItem toolStripMenuItem6 = new ToolStripMenuItem("透明度");
			int[] array = new int[5] { 100, 85, 70, 50, 30 };
			foreach (int val in array)
			{
				ToolStripMenuItem toolStripMenuItem7 = new ToolStripMenuItem(val + "%");
				toolStripMenuItem7.Click += delegate
				{
					base.Opacity = (double)val / 100.0;
					ShowHud("透明度 " + val + "%");
				};
				toolStripMenuItem6.DropDownItems.Add(toolStripMenuItem7);
			}
			ToolStripMenuItem miTop = new ToolStripMenuItem("置顶显示");
			miTop.Checked = true;
			miTop.Click += delegate
			{
				base.TopMost = !base.TopMost;
				miTop.Checked = base.TopMost;
			};
			ToolStripMenuItem toolStripMenuItem8 = new ToolStripMenuItem("关闭贴图 (Esc / 双击)");
			toolStripMenuItem8.Click += delegate
			{
				Close();
			};
			ToolStripMenuItem toolStripMenuItem9 = new ToolStripMenuItem("关闭所有贴图");
			toolStripMenuItem9.Click += delegate
			{
				DesktopTools.CloseAllPinnedWindows();
			};
			contextMenuStrip.Items.AddRange(new ToolStripItem[11]
			{
				toolStripMenuItem,
				toolStripMenuItem2,
				new ToolStripSeparator(),
				toolStripMenuItem3,
				toolStripMenuItem4,
				toolStripMenuItem5,
				toolStripMenuItem6,
				miTop,
				new ToolStripSeparator(),
				toolStripMenuItem8,
				toolStripMenuItem9
			});
			return contextMenuStrip;
		}

		private void ShowHud(string text)
		{
			_hudText = text;
			_hudTimer.Stop();
			_hudTimer.Start();
			Invalidate();
		}

		private void CopyImage()
		{
			try
			{
				Clipboard.SetImage(_bmp);
				DesktopTools.ShowToast("贴图已复制到剪贴板", Color.FromArgb(34, 197, 94));
			}
			catch
			{
			}
		}

		private void SaveImage()
		{
			try
			{
				using (SaveFileDialog saveFileDialog = new SaveFileDialog())
				{
					saveFileDialog.Title = "保存贴图";
					saveFileDialog.Filter = "PNG 图片 (*.png)|*.png|JPEG 图片 (*.jpg)|*.jpg|BMP 位图 (*.bmp)|*.bmp";
					saveFileDialog.FileName = "贴图_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
					if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
					{
						ImageFormat format = ImageFormat.Png;
						switch (Path.GetExtension(saveFileDialog.FileName).ToLowerInvariant())
						{
						case ".jpg":
						case ".jpeg":
							format = ImageFormat.Jpeg;
							break;
						case ".bmp":
							format = ImageFormat.Bmp;
							break;
						}
						_bmp.Save(saveFileDialog.FileName, format);
						DesktopTools.ShowToast("已保存: " + Path.GetFileName(saveFileDialog.FileName), Color.FromArgb(22, 119, 255));
					}
				}
			}
			catch
			{
			}
		}

		private void ApplyZoom(Point anchorScreen)
		{
			int num = Math.Max(1, base.Width);
			int num2 = Math.Max(1, base.Height);
			double num3 = (double)(anchorScreen.X - base.Left) / (double)num;
			double num4 = (double)(anchorScreen.Y - base.Top) / (double)num2;
			int num5 = Math.Max(32, (int)Math.Round((double)_bmp.Width * _zoom) + 4);
			int num6 = Math.Max(32, (int)Math.Round((double)_bmp.Height * _zoom) + 4);
			int num7 = (int)Math.Round((double)anchorScreen.X - num3 * (double)num5);
			int num8 = (int)Math.Round((double)anchorScreen.Y - num4 * (double)num6);
			base.Bounds = new Rectangle(num7, num8, num5, num6);
			Invalidate();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				_dragging = true;
				_dragCursorStart = Cursor.Position;
				_dragFormStart = base.Location;
				Cursor = Cursors.SizeAll;
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				Point position = Cursor.Position;
				base.Location = new Point(_dragFormStart.X + (position.X - _dragCursorStart.X), _dragFormStart.Y + (position.Y - _dragCursorStart.Y));
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (_dragging)
			{
				_dragging = false;
				Cursor = Cursors.Default;
			}
		}

		protected override void OnMouseDoubleClick(MouseEventArgs e)
		{
			base.OnMouseDoubleClick(e);
			if (e.Button == MouseButtons.Left)
			{
				Close();
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			if ((Control.ModifierKeys & Keys.Control) == Keys.Control)
			{
				double num = ((e.Delta > 0) ? 0.1 : (-0.1));
				base.Opacity = Math.Max(0.2, Math.Min(1.0, base.Opacity + num));
				ShowHud("透明度 " + (int)Math.Round(base.Opacity * 100.0) + "%");
			}
			else
			{
				double num2 = ((e.Delta > 0) ? 1.1 : 0.90909090909090906);
				_zoom = Math.Max(0.2, Math.Min(5.0, _zoom * num2));
				ApplyZoom(Cursor.Position);
				ShowHud((int)Math.Round(_zoom * 100.0) + "%");
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
			else if (e.Control && e.KeyCode == Keys.C)
			{
				CopyImage();
			}
			else if (e.Control && e.KeyCode == Keys.S)
			{
				SaveImage();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.InterpolationMode = ((_zoom > 1.0) ? InterpolationMode.HighQualityBicubic : InterpolationMode.HighQualityBilinear);
			graphics.DrawImage(_bmp, new Rectangle(2, 2, base.Width - 4, base.Height - 4));
			using (Pen pen = new Pen(Color.FromArgb(200, 24, 144, 255), 2f))
			{
				graphics.DrawRectangle(pen, 1, 1, base.Width - 2, base.Height - 2);
			}
			if (string.IsNullOrEmpty(_hudText))
			{
				return;
			}
			Size size = TextRenderer.MeasureText(_hudText, _hudFont);
			Rectangle rectangle = new Rectangle((base.Width - size.Width - 16) / 2, (base.Height - 28) / 2, size.Width + 16, 28);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rectangle, 6f))
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(205, 15, 23, 42)))
				{
					graphics.FillPath(brush, path);
				}
			}
			TextRenderer.DrawText(graphics, _hudText, _hudFont, rectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (_hudTimer != null)
				{
					_hudTimer.Dispose();
				}
				if (_hudFont != null)
				{
					_hudFont.Dispose();
				}
				if (_menu != null)
				{
					_menu.Dispose();
				}
				if (_bmp != null)
				{
					_bmp.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}
