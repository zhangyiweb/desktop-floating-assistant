using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class LongScreenshotBarForm : Form
	{
		private readonly Rectangle _captureRect;

		private readonly LongScreenshotStitcher _stitcher;

		private readonly LongScreenshotMaskForm _maskOverlay;

		private readonly LongScreenshotPreviewForm _previewOverlay;

		private readonly LongBarTooltipForm _tipPopup;

		private readonly Action<Bitmap, Point> _onPin;

		private readonly float _dpi;

		private readonly Timer _pollTimer;

		private readonly Rectangle[] _btnRects = new Rectangle[4];

		private static readonly string[] BtnTips = new string[4] { "编辑", "保存", "取消", "复制" };

		private int _hoverIdx = -1;

		public LongScreenshotBarForm(Rectangle captureRect, Bitmap firstFrame, Action<Bitmap, Point> onPin)
		{
			_captureRect = captureRect;
			_onPin = onPin;
			_stitcher = new LongScreenshotStitcher(firstFrame);
			_maskOverlay = new LongScreenshotMaskForm(captureRect);
			_previewOverlay = new LongScreenshotPreviewForm(captureRect, firstFrame);
			float num = 1f;
			using (Graphics graphics = CreateGraphics())
			{
				num = Math.Max(1f, graphics.DpiX / 96f);
			}
			_dpi = num;
			_tipPopup = new LongBarTooltipForm(num);
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			base.KeyPreview = true;
			BackColor = Color.White;
			int num2 = (int)(8f * num);
			int num3 = (int)(5f * num);
			int num4 = (int)(46f * num);
			int num5 = (int)(36f * num);
			int num6 = (int)(4f * num);
			int num7 = num2 * 2 + num4 * 4 + num6 * 3;
			int num8 = num3 * 2 + num5;
			base.Size = new Size(num7, num8);
			for (int i = 0; i < 4; i++)
			{
				_btnRects[i] = new Rectangle(num2 + i * (num4 + num6), num3, num4, num5);
			}
			Rectangle workingArea = Screen.FromPoint(new Point(captureRect.Left + captureRect.Width / 2, captureRect.Top + captureRect.Height / 2)).WorkingArea;
			int num9 = Math.Max(workingArea.Left + 8, Math.Min(workingArea.Right - base.Width - 8, captureRect.Right - base.Width));
			int num10 = captureRect.Bottom + (int)(10f * num);
			if (num10 + base.Height > workingArea.Bottom - 6)
			{
				num10 = Math.Max(workingArea.Top + 6, captureRect.Top - base.Height - (int)(10f * num));
			}
			base.Location = new Point(num9, num10);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, base.Width, base.Height), 8f * num))
			{
				base.Region = new Region(path);
			}
			_pollTimer = new Timer();
			_pollTimer.Interval = 115;
			_pollTimer.Tick += delegate
			{
				CaptureAndStitchOnce();
			};
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			_maskOverlay.Show();
			_previewOverlay.Show();
			BringToFront();
			_pollTimer.Start();
		}

		private bool CaptureAndStitchOnce()
		{
			try
			{
				using (Bitmap bitmap = new Bitmap(_captureRect.Width, _captureRect.Height, PixelFormat.Format32bppArgb))
				{
					using (Graphics graphics = Graphics.FromImage(bitmap))
					{
						graphics.CopyFromScreen(_captureRect.Left, _captureRect.Top, 0, 0, _captureRect.Size, CopyPixelOperation.SourceCopy);
					}
					if (_stitcher.TryAppend(bitmap))
					{
						_previewOverlay.UpdatePreview(_stitcher.CurrentImage);
						return true;
					}
				}
			}
			catch
			{
			}
			return false;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.Clear(Color.White);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f), 7.5f * _dpi))
			{
				using (Pen pen = new Pen(Color.FromArgb(212, 220, 230), 1f))
				{
					graphics.DrawPath(pen, path);
				}
			}
			for (int i = 0; i < 4; i++)
			{
				Rectangle rectangle = _btnRects[i];
				if (i == _hoverIdx)
				{
					using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(rectangle, 6f * _dpi))
					{
						using (SolidBrush brush = new SolidBrush(Color.FromArgb(238, 242, 246)))
						{
							graphics.FillPath(brush, path2);
						}
					}
				}
				DrawWeChatIcon(graphics, i, rectangle);
			}
		}

		private void DrawWeChatIcon(Graphics g, int idx, Rectangle r)
		{
			float num = (float)r.Left + (float)r.Width * 0.5f;
			float num2 = (float)r.Top + (float)r.Height * 0.5f;
			float num3 = 1f * _dpi;
			switch (idx)
			{
			case 0:
			{
				using (Pen pen4 = new Pen(Color.FromArgb(51, 65, 85), 1.8f * num3))
				{
					pen4.StartCap = LineCap.Round;
					pen4.EndCap = LineCap.Round;
					pen4.LineJoin = LineJoin.Round;
					g.DrawLine(pen4, num + 1f * num3, num2 - 7.5f * num3, num - 7.5f * num3, num2 - 7.5f * num3);
					g.DrawLine(pen4, num - 7.5f * num3, num2 - 7.5f * num3, num - 7.5f * num3, num2 + 7.5f * num3);
					g.DrawLine(pen4, num - 7.5f * num3, num2 + 7.5f * num3, num + 7.5f * num3, num2 + 7.5f * num3);
					g.DrawLine(pen4, num + 7.5f * num3, num2 + 7.5f * num3, num + 7.5f * num3, num2 - 1f * num3);
					g.DrawLine(pen4, num - 1.5f * num3, num2 + 1.5f * num3, num + 8f * num3, num2 - 8f * num3);
					break;
				}
			}
			case 1:
			{
				using (Pen pen3 = new Pen(Color.FromArgb(51, 65, 85), 1.8f * num3))
				{
					pen3.StartCap = LineCap.Round;
					pen3.EndCap = LineCap.Round;
					pen3.LineJoin = LineJoin.Round;
					g.DrawLine(pen3, num, num2 - 8f * num3, num, num2 + 3f * num3);
					g.DrawLine(pen3, num - 4f * num3, num2 - 1f * num3, num, num2 + 3.2f * num3);
					g.DrawLine(pen3, num + 4f * num3, num2 - 1f * num3, num, num2 + 3.2f * num3);
					g.DrawLine(pen3, num - 7.5f * num3, num2 + 1.5f * num3, num - 7.5f * num3, num2 + 7.5f * num3);
					g.DrawLine(pen3, num - 7.5f * num3, num2 + 7.5f * num3, num + 7.5f * num3, num2 + 7.5f * num3);
					g.DrawLine(pen3, num + 7.5f * num3, num2 + 7.5f * num3, num + 7.5f * num3, num2 + 1.5f * num3);
					break;
				}
			}
			case 2:
			{
				using (Pen pen2 = new Pen(Color.FromArgb(239, 83, 80), 2.1f * num3))
				{
					pen2.StartCap = LineCap.Round;
					pen2.EndCap = LineCap.Round;
					g.DrawLine(pen2, num - 6.2f * num3, num2 - 6.2f * num3, num + 6.2f * num3, num2 + 6.2f * num3);
					g.DrawLine(pen2, num + 6.2f * num3, num2 - 6.2f * num3, num - 6.2f * num3, num2 + 6.2f * num3);
					break;
				}
			}
			case 3:
			{
				using (Pen pen = new Pen(Color.FromArgb(7, 193, 96), 2.3f * num3))
				{
					pen.StartCap = LineCap.Round;
					pen.EndCap = LineCap.Round;
					pen.LineJoin = LineJoin.Round;
					g.DrawLine(pen, num - 7.5f * num3, num2 + 0.5f * num3, num - 2f * num3, num2 + 6f * num3);
					g.DrawLine(pen, num - 2f * num3, num2 + 6f * num3, num + 8f * num3, num2 - 5.5f * num3);
					break;
				}
			}
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			int num = -1;
			for (int i = 0; i < 4; i++)
			{
				if (_btnRects[i].Contains(e.Location))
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
				if (num >= 0)
				{
					Point centerBelow = PointToScreen(new Point(_btnRects[num].Left + _btnRects[num].Width / 2, base.Height + (int)(6f * _dpi)));
					_tipPopup.ShowTip(BtnTips[num], centerBelow);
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
			_tipPopup.Hide();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			for (int i = 0; i < 4; i++)
			{
				if (_btnRects[i].Contains(e.Location))
				{
					switch (i)
					{
					case 0:
						FinishEdit();
						break;
					case 1:
						FinishSave();
						break;
					case 2:
						Close();
						break;
					case 3:
						FinishCopy();
						break;
					}
					break;
				}
			}
		}

		private void FinishEdit()
		{
			_pollTimer.Stop();
			Bitmap currentImage = _stitcher.CurrentImage;
			Bitmap bitmap = ((currentImage != null) ? ((Bitmap)currentImage.Clone()) : null);
			Point pinOrigin = new Point(_captureRect.Left, _captureRect.Top);
			Close();
			if (bitmap != null)
			{
				LongImageEditorForm longImageEditorForm = new LongImageEditorForm(bitmap, pinOrigin, _onPin);
				longImageEditorForm.Show();
			}
		}

		private void FinishCopy()
		{
			_pollTimer.Stop();
			Bitmap currentImage = _stitcher.CurrentImage;
			if (currentImage != null)
			{
				try
				{
					Clipboard.SetImage(currentImage);
					DesktopTools.ShowToast(string.Format("长截图已复制 ({0}×{1})", currentImage.Width, currentImage.Height), Color.FromArgb(7, 193, 96));
				}
				catch
				{
				}
			}
			Close();
		}

		private void FinishSave()
		{
			_pollTimer.Stop();
			Bitmap currentImage = _stitcher.CurrentImage;
			if (currentImage == null)
			{
				Close();
				return;
			}
			base.TopMost = false;
			_maskOverlay.Hide();
			_previewOverlay.Hide();
			_tipPopup.Hide();
			try
			{
				using (SaveFileDialog saveFileDialog = new SaveFileDialog())
				{
					saveFileDialog.Title = "保存长截图";
					saveFileDialog.Filter = "PNG 图片 (*.png)|*.png|JPEG 图片 (*.jpg)|*.jpg";
					saveFileDialog.FileName = "长截图_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
					if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
					{
						ImageFormat format = ((Path.GetExtension(saveFileDialog.FileName).ToLowerInvariant() == ".png") ? ImageFormat.Png : ImageFormat.Jpeg);
						currentImage.Save(saveFileDialog.FileName, format);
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
			_maskOverlay.Show();
			_previewOverlay.Show();
			BringToFront();
			_pollTimer.Start();
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
			else if (e.KeyCode == Keys.Return)
			{
				FinishCopy();
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (_pollTimer != null)
				{
					_pollTimer.Stop();
					_pollTimer.Dispose();
				}
				if (_tipPopup != null && !_tipPopup.IsDisposed)
				{
					_tipPopup.Close();
					_tipPopup.Dispose();
				}
				if (_previewOverlay != null && !_previewOverlay.IsDisposed)
				{
					_previewOverlay.Close();
					_previewOverlay.Dispose();
				}
				if (_maskOverlay != null && !_maskOverlay.IsDisposed)
				{
					_maskOverlay.Close();
					_maskOverlay.Dispose();
				}
				if (_stitcher != null)
				{
					_stitcher.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}
