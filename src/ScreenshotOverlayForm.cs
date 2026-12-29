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
	internal sealed class ScreenshotOverlayForm : Form
	{
		private sealed class ToolbarBtn
		{
			public string Id;

			public string Tip;

			public Rectangle Rect;

			public bool IsSep;

			public AnnotTool Tool;
		}

		private readonly Bitmap _screenBmp;

		private readonly Rectangle _virtualBounds;

		private readonly Action<Bitmap, Point> _onPinCallback;

		private int[] _cachedScreenPixels;

		private readonly Font _badgeFont = new Font("Consolas", 10f, FontStyle.Bold);

		private readonly Font _loupeFont = new Font("Consolas", 8.5f, FontStyle.Regular);

		private readonly Font _tipFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);

		private bool _hasSelection;

		private Rectangle _selRect;

		private Point _dragAnchor;

		private Rectangle _dragStartSel;

		private int _dragMode;

		private int _resizeHandle;

		private AnnotTool _activeTool;

		private Color _activeColor = Color.FromArgb(239, 68, 68);

		private float _activeWidth = 3f;

		private readonly List<ScreenshotAnnotation> _annotations = new List<ScreenshotAnnotation>();

		private readonly List<ScreenshotAnnotation> _redoStack = new List<ScreenshotAnnotation>();

		private ScreenshotAnnotation _currentAnnot;

		private TextBox _textInput;

		private Point _textLocation;

		private Point _mousePos;

		private int _hoverBtnIndex = -1;

		private readonly List<ToolbarBtn> _toolbarBtns = new List<ToolbarBtn>();

		private Rectangle _toolbarRect;

		private Rectangle _subBarRect;

		private readonly List<Rectangle> _widthRects = new List<Rectangle>();

		private readonly List<Rectangle> _colorRects = new List<Rectangle>();

		private static readonly float[] PresetWidths = new float[3] { 2f, 4f, 7f };

		private static readonly Color[] PresetColors = new Color[6]
		{
			Color.FromArgb(239, 68, 68),
			Color.FromArgb(249, 115, 22),
			Color.FromArgb(250, 204, 21),
			Color.FromArgb(34, 197, 94),
			Color.FromArgb(22, 119, 255),
			Color.FromArgb(30, 41, 59)
		};

		public ScreenshotOverlayForm(Bitmap screenBmp, Rectangle virtualBounds, Action<Bitmap, Point> onPinCallback)
		{
			_screenBmp = screenBmp;
			_virtualBounds = virtualBounds;
			_onPinCallback = onPinCallback;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = virtualBounds;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			base.KeyPreview = true;
			Cursor = Cursors.Cross;
			Point position = Cursor.Position;
			_mousePos = new Point(position.X - _virtualBounds.Left, position.Y - _virtualBounds.Top);
		}

		private Color FastGetScreenPixel(int x, int y)
		{
			if (x < 0 || y < 0 || x >= _screenBmp.Width || y >= _screenBmp.Height)
			{
				return Color.Black;
			}
			if (_cachedScreenPixels == null)
			{
				int num = _screenBmp.Width;
				int num2 = _screenBmp.Height;
				_cachedScreenPixels = new int[num * num2];
				BitmapData bitmapData = _screenBmp.LockBits(new Rectangle(0, 0, num, num2), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
				try
				{
					Marshal.Copy(bitmapData.Scan0, _cachedScreenPixels, 0, _cachedScreenPixels.Length);
				}
				finally
				{
					_screenBmp.UnlockBits(bitmapData);
				}
			}
			return Color.FromArgb(_cachedScreenPixels[y * _screenBmp.Width + x]);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (_textInput != null && _textInput.Visible)
			{
				if (e.KeyCode == Keys.Escape)
				{
					CancelTextInput();
					e.Handled = true;
				}
			}
			else if (e.KeyCode == Keys.Escape)
			{
				Close();
				e.Handled = true;
			}
			else if (e.Control && e.KeyCode == Keys.Z)
			{
				UndoAnnotation();
				e.Handled = true;
			}
			else if (e.Control && e.KeyCode == Keys.Y)
			{
				RedoAnnotation();
				e.Handled = true;
			}
			else if (_hasSelection && (e.KeyCode == Keys.Return || (e.Control && e.KeyCode == Keys.C)))
			{
				DoCopy();
				e.Handled = true;
			}
			else if (_hasSelection && e.Control && e.KeyCode == Keys.S)
			{
				DoSave();
				e.Handled = true;
			}
			else if (_hasSelection && e.Control && e.KeyCode == Keys.T)
			{
				DoPin();
				e.Handled = true;
			}
		}

		private void UndoAnnotation()
		{
			if (_annotations.Count > 0)
			{
				ScreenshotAnnotation item = _annotations[_annotations.Count - 1];
				_annotations.RemoveAt(_annotations.Count - 1);
				_redoStack.Add(item);
				Invalidate();
			}
		}

		private void RedoAnnotation()
		{
			if (_redoStack.Count > 0)
			{
				ScreenshotAnnotation item = _redoStack[_redoStack.Count - 1];
				_redoStack.RemoveAt(_redoStack.Count - 1);
				_annotations.Add(item);
				Invalidate();
			}
		}

		private void CommitTextInput()
		{
			if (_textInput != null)
			{
				string value = _textInput.Text;
				base.Controls.Remove(_textInput);
				_textInput.Dispose();
				_textInput = null;
				if (!string.IsNullOrEmpty(value))
				{
					ScreenshotAnnotation screenshotAnnotation = new ScreenshotAnnotation();
					screenshotAnnotation.Tool = AnnotTool.Text;
					screenshotAnnotation.Color = _activeColor;
					screenshotAnnotation.StrokeWidth = _activeWidth;
					screenshotAnnotation.Start = _textLocation;
					screenshotAnnotation.Text = value;
					_annotations.Add(screenshotAnnotation);
					_redoStack.Clear();
				}
				Focus();
				Invalidate();
			}
		}

		private void CancelTextInput()
		{
			if (_textInput != null)
			{
				base.Controls.Remove(_textInput);
				_textInput.Dispose();
				_textInput = null;
				Focus();
				Invalidate();
			}
		}

		private void BeginTextInput(Point loc)
		{
			CommitTextInput();
			_textLocation = loc;
			TextBox textBox = new TextBox();
			textBox.BorderStyle = BorderStyle.FixedSingle;
			textBox.BackColor = Color.White;
			textBox.ForeColor = _activeColor;
			float emSize = ((_activeWidth <= 2.5f) ? 12f : ((_activeWidth <= 5f) ? 16f : 22f));
			textBox.Font = new Font("Microsoft YaHei UI", emSize, FontStyle.Bold);
			textBox.Location = new Point(Math.Max(_selRect.Left, Math.Min(loc.X, _selRect.Right - 60)), Math.Max(_selRect.Top, Math.Min(loc.Y, _selRect.Bottom - 26)));
			textBox.Width = Math.Max(120, Math.Min(260, _selRect.Right - textBox.Left));
			textBox.KeyDown += delegate(object s, KeyEventArgs ke)
			{
				if (ke.KeyCode == Keys.Return)
				{
					ke.SuppressKeyPress = true;
					CommitTextInput();
				}
				else if (ke.KeyCode == Keys.Escape)
				{
					ke.SuppressKeyPress = true;
					CancelTextInput();
				}
			};
			textBox.LostFocus += delegate
			{
				CommitTextInput();
			};
			_textInput = textBox;
			base.Controls.Add(textBox);
			textBox.Focus();
		}

		private Bitmap RenderFinalSelection()
		{
			CommitTextInput();
			if (!_hasSelection || _selRect.Width <= 0 || _selRect.Height <= 0)
			{
				return null;
			}
			Rectangle srcRect = Rectangle.Intersect(_selRect, new Rectangle(0, 0, _screenBmp.Width, _screenBmp.Height));
			if (srcRect.Width <= 0 || srcRect.Height <= 0)
			{
				return null;
			}
			Bitmap bitmap = new Bitmap(srcRect.Width, srcRect.Height, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.DrawImage(_screenBmp, new Rectangle(0, 0, srcRect.Width, srcRect.Height), srcRect, GraphicsUnit.Pixel);
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
				graphics.TranslateTransform(-srcRect.X, -srcRect.Y);
				DrawAnnotations(graphics);
				return bitmap;
			}
		}

		private void DoCopy()
		{
			Bitmap bitmap = RenderFinalSelection();
			if (bitmap == null)
			{
				return;
			}
			try
			{
				Clipboard.SetImage(bitmap);
				Close();
				DesktopTools.ShowToast("截图已复制到剪贴板", Color.FromArgb(34, 197, 94));
			}
			catch
			{
				Close();
			}
			finally
			{
				bitmap.Dispose();
			}
		}

		private void DoSave()
		{
			Bitmap bitmap = RenderFinalSelection();
			if (bitmap == null)
			{
				return;
			}
			base.TopMost = false;
			try
			{
				using (SaveFileDialog saveFileDialog = new SaveFileDialog())
				{
					saveFileDialog.Title = "保存截图";
					saveFileDialog.Filter = "PNG 图片 (*.png)|*.png|JPEG 图片 (*.jpg)|*.jpg|BMP 位图 (*.bmp)|*.bmp";
					saveFileDialog.FileName = "截图_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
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
						bitmap.Save(saveFileDialog.FileName, format);
						Close();
						DesktopTools.ShowToast("已保存: " + Path.GetFileName(saveFileDialog.FileName), Color.FromArgb(22, 119, 255));
						return;
					}
				}
			}
			catch
			{
			}
			finally
			{
				bitmap.Dispose();
			}
			base.TopMost = true;
			Activate();
		}

		private void DoPin()
		{
			Bitmap bitmap = RenderFinalSelection();
			if (bitmap != null)
			{
				Point arg = new Point(_virtualBounds.Left + _selRect.X, _virtualBounds.Top + _selRect.Y);
				Close();
				if (_onPinCallback != null)
				{
					_onPinCallback(bitmap, arg);
				}
			}
		}

		private void DoOcr()
		{
			Bitmap bitmap = RenderFinalSelection();
			if (bitmap == null)
			{
				return;
			}
			Close();
			try
			{
				WindowsOcrHelper.RecognizeAndShow(bitmap);
			}
			finally
			{
				bitmap.Dispose();
			}
		}

		private void DoLongScreenshot()
		{
			Bitmap bitmap = RenderFinalSelection();
			if (bitmap != null)
			{
				Rectangle captureRect = new Rectangle(_virtualBounds.Left + _selRect.X, _virtualBounds.Top + _selRect.Y, _selRect.Width, _selRect.Height);
				Close();
				LongScreenshotBarForm longScreenshotBarForm = new LongScreenshotBarForm(captureRect, bitmap, _onPinCallback);
				bitmap.Dispose();
				longScreenshotBarForm.Show();
			}
		}

		private void LayoutToolbar()
		{
			_toolbarBtns.Clear();
			_widthRects.Clear();
			_colorRects.Clear();
			_toolbarRect = Rectangle.Empty;
			_subBarRect = Rectangle.Empty;
			if (!_hasSelection || _selRect.Width < 4 || _selRect.Height < 4 || _dragMode == 1)
			{
				return;
			}
			string[,] array = new string[18, 2]
			{
				{ "rect", "矩形" },
				{ "ellipse", "椭圆" },
				{ "arrow", "箭头" },
				{ "brush", "画笔" },
				{ "highlighter", "荧光笔" },
				{ "mosaic", "马赛克" },
				{ "text", "文字" },
				{ "sep", "" },
				{ "undo", "撤销 (Ctrl+Z)" },
				{ "redo", "重做 (Ctrl+Y)" },
				{ "sep", "" },
				{ "ocr", "提取文字 (OCR)" },
				{ "longshot", "长截图 (滚动拼接)" },
				{ "sep", "" },
				{ "cancel", "取消 (Esc)" },
				{ "pin", "贴图固定 (Ctrl+T)" },
				{ "save", "保存 (Ctrl+S)" },
				{ "copy", "复制 (Enter)" }
			};
			int num = 8;
			int num2 = 40;
			int num3 = 36;
			int num4 = 46;
			int num5 = num * 2;
			for (int i = 0; i < array.GetLength(0); i++)
			{
				num5 += ((array[i, 0] == "sep") ? 13 : num2);
			}
			int num6 = _selRect.Right - num5;
			if (num6 < 8)
			{
				num6 = 8;
			}
			if (num6 + num5 > base.Width - 8)
			{
				num6 = base.Width - num5 - 8;
			}
			int num7 = _selRect.Bottom + 10;
			bool flag = true;
			if (num7 + num4 + 46 > base.Height)
			{
				num7 = _selRect.Top - num4 - 10;
				flag = false;
				if (num7 < 54)
				{
					num7 = Math.Max(8, _selRect.Bottom - num4 - 10);
					flag = false;
				}
			}
			_toolbarRect = new Rectangle(num6, num7, num5, num4);
			int num8 = num6 + num;
			int num9 = num7 + (num4 - num3) / 2;
			for (int j = 0; j < array.GetLength(0); j++)
			{
				string text = array[j, 0];
				ToolbarBtn toolbarBtn = new ToolbarBtn();
				toolbarBtn.Id = text;
				toolbarBtn.Tip = array[j, 1];
				switch (text)
				{
				case "rect":
					toolbarBtn.Tool = AnnotTool.Rect;
					break;
				case "ellipse":
					toolbarBtn.Tool = AnnotTool.Ellipse;
					break;
				case "arrow":
					toolbarBtn.Tool = AnnotTool.Arrow;
					break;
				case "brush":
					toolbarBtn.Tool = AnnotTool.Brush;
					break;
				case "highlighter":
					toolbarBtn.Tool = AnnotTool.Highlighter;
					break;
				case "mosaic":
					toolbarBtn.Tool = AnnotTool.Mosaic;
					break;
				case "text":
					toolbarBtn.Tool = AnnotTool.Text;
					break;
				}
				if (text == "sep")
				{
					toolbarBtn.IsSep = true;
					toolbarBtn.Rect = new Rectangle(num8 + 6, num9 + 6, 1, num3 - 12);
					num8 += 13;
				}
				else
				{
					toolbarBtn.Rect = new Rectangle(num8, num9, num2, num3);
					num8 += num2;
				}
				_toolbarBtns.Add(toolbarBtn);
			}
			if (_activeTool != 0)
			{
				int num10 = 296;
				int num11 = 40;
				int num12 = _toolbarRect.Left;
				if (num12 + num10 > base.Width - 8)
				{
					num12 = base.Width - num10 - 8;
				}
				int num13 = (flag ? (_toolbarRect.Bottom + 6) : (_toolbarRect.Top - num11 - 6));
				if (num13 < 4)
				{
					num13 = _toolbarRect.Bottom + 6;
				}
				_subBarRect = new Rectangle(num12, num13, num10, num11);
				int num14 = num12 + 10;
				for (int k = 0; k < PresetWidths.Length; k++)
				{
					_widthRects.Add(new Rectangle(num14, num13 + 6, 28, 28));
					num14 += 30;
				}
				num14 += 10;
				for (int l = 0; l < PresetColors.Length; l++)
				{
					_colorRects.Add(new Rectangle(num14, num13 + 7, 26, 26));
					num14 += 30;
				}
			}
		}

		private Rectangle[] GetResizeHandles()
		{
			int num = 10;
			int num2 = num / 2;
			int left = _selRect.Left;
			int right = _selRect.Right;
			int top = _selRect.Top;
			int bottom = _selRect.Bottom;
			int num3 = (left + right) / 2;
			int num4 = (top + bottom) / 2;
			return new Rectangle[8]
			{
				new Rectangle(left - num2, top - num2, num, num),
				new Rectangle(num3 - num2, top - num2, num, num),
				new Rectangle(right - num2, top - num2, num, num),
				new Rectangle(right - num2, num4 - num2, num, num),
				new Rectangle(right - num2, bottom - num2, num, num),
				new Rectangle(num3 - num2, bottom - num2, num, num),
				new Rectangle(left - num2, bottom - num2, num, num),
				new Rectangle(left - num2, num4 - num2, num, num)
			};
		}

		private int HitTestHandle(Point pt)
		{
			if (!_hasSelection)
			{
				return -1;
			}
			Rectangle[] resizeHandles = GetResizeHandles();
			for (int i = 0; i < resizeHandles.Length; i++)
			{
				if (Rectangle.Inflate(resizeHandles[i], 4, 4).Contains(pt))
				{
					return i;
				}
			}
			return -1;
		}

		private Cursor CursorForHandle(int h)
		{
			switch (h)
			{
			case 0:
			case 4:
				return Cursors.SizeNWSE;
			case 2:
			case 6:
				return Cursors.SizeNESW;
			case 1:
			case 5:
				return Cursors.SizeNS;
			case 3:
			case 7:
				return Cursors.SizeWE;
			default:
				return Cursors.Default;
			}
		}

		protected override void OnMouseDoubleClick(MouseEventArgs e)
		{
			base.OnMouseDoubleClick(e);
			if (e.Button == MouseButtons.Left && _hasSelection && _activeTool == AnnotTool.None && _selRect.Contains(e.Location) && !_toolbarRect.Contains(e.Location))
			{
				DoCopy();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			_mousePos = e.Location;
			if (_textInput != null && _textInput.Visible)
			{
				CommitTextInput();
			}
			if (e.Button == MouseButtons.Right)
			{
				if (_hasSelection)
				{
					_hasSelection = false;
					_selRect = Rectangle.Empty;
					_annotations.Clear();
					_redoStack.Clear();
					_activeTool = AnnotTool.None;
					_dragMode = 0;
					Cursor = Cursors.Cross;
					Invalidate();
				}
				else
				{
					Close();
				}
			}
			else
			{
				if (e.Button != MouseButtons.Left)
				{
					return;
				}
				LayoutToolbar();
				if (!_toolbarRect.IsEmpty && _toolbarRect.Contains(e.Location))
				{
					for (int i = 0; i < _toolbarBtns.Count; i++)
					{
						ToolbarBtn toolbarBtn = _toolbarBtns[i];
						if (!toolbarBtn.IsSep && toolbarBtn.Rect.Contains(e.Location))
						{
							HandleToolbarAction(toolbarBtn);
							break;
						}
					}
				}
				else if (!_subBarRect.IsEmpty && _subBarRect.Contains(e.Location))
				{
					for (int j = 0; j < _widthRects.Count; j++)
					{
						if (_widthRects[j].Contains(e.Location))
						{
							_activeWidth = PresetWidths[j];
							Invalidate();
							return;
						}
					}
					for (int k = 0; k < _colorRects.Count; k++)
					{
						if (_colorRects[k].Contains(e.Location))
						{
							_activeColor = PresetColors[k];
							Invalidate();
							break;
						}
					}
				}
				else if (!_hasSelection)
				{
					_dragMode = 1;
					_dragAnchor = e.Location;
					_selRect = new Rectangle(e.X, e.Y, 0, 0);
					_hasSelection = true;
					Invalidate();
				}
				else if (_activeTool != 0)
				{
					if (!_selRect.Contains(e.Location))
					{
						return;
					}
					if (_activeTool == AnnotTool.Text)
					{
						BeginTextInput(e.Location);
						return;
					}
					_dragMode = 11;
					_currentAnnot = new ScreenshotAnnotation();
					_currentAnnot.Tool = _activeTool;
					_currentAnnot.Color = _activeColor;
					_currentAnnot.StrokeWidth = _activeWidth;
					_currentAnnot.Start = e.Location;
					_currentAnnot.End = e.Location;
					if (_activeTool == AnnotTool.Brush || _activeTool == AnnotTool.Highlighter || _activeTool == AnnotTool.Mosaic)
					{
						_currentAnnot.Points = new List<Point>();
						_currentAnnot.Points.Add(e.Location);
					}
					Invalidate();
				}
				else
				{
					int num = HitTestHandle(e.Location);
					if (num >= 0)
					{
						_dragMode = 3 + num;
						_resizeHandle = num;
						_dragAnchor = e.Location;
						_dragStartSel = _selRect;
					}
					else if (_selRect.Contains(e.Location))
					{
						_dragMode = 2;
						_dragAnchor = e.Location;
						_dragStartSel = _selRect;
					}
					else
					{
						_annotations.Clear();
						_redoStack.Clear();
						_dragMode = 1;
						_dragAnchor = e.Location;
						_selRect = new Rectangle(e.X, e.Y, 0, 0);
						Invalidate();
					}
				}
			}
		}

		private void HandleToolbarAction(ToolbarBtn b)
		{
			if (b.Tool != 0)
			{
				_activeTool = ((_activeTool != b.Tool) ? b.Tool : AnnotTool.None);
				Cursor = ((_activeTool == AnnotTool.None) ? Cursors.Default : Cursors.Cross);
				Invalidate();
			}
			else if (b.Id == "undo")
			{
				UndoAnnotation();
			}
			else if (b.Id == "redo")
			{
				RedoAnnotation();
			}
			else if (b.Id == "ocr")
			{
				DoOcr();
			}
			else if (b.Id == "longshot")
			{
				DoLongScreenshot();
			}
			else if (b.Id == "pin")
			{
				DoPin();
			}
			else if (b.Id == "save")
			{
				DoSave();
			}
			else if (b.Id == "copy")
			{
				DoCopy();
			}
			else if (b.Id == "cancel")
			{
				Close();
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			_mousePos = e.Location;
			if (_dragMode == 1)
			{
				int num = Math.Min(_dragAnchor.X, e.X);
				int num2 = Math.Min(_dragAnchor.Y, e.Y);
				int num3 = Math.Max(_dragAnchor.X, e.X);
				int num4 = Math.Max(_dragAnchor.Y, e.Y);
				_selRect = new Rectangle(num, num2, num3 - num, num4 - num2);
				Invalidate();
				return;
			}
			if (_dragMode == 2)
			{
				int num5 = e.X - _dragAnchor.X;
				int num6 = e.Y - _dragAnchor.Y;
				int num7 = Math.Max(0, Math.Min(base.Width - _dragStartSel.Width, _dragStartSel.X + num5));
				int num8 = Math.Max(0, Math.Min(base.Height - _dragStartSel.Height, _dragStartSel.Y + num6));
				_selRect = new Rectangle(num7, num8, _dragStartSel.Width, _dragStartSel.Height);
				Invalidate();
				return;
			}
			if (_dragMode >= 3 && _dragMode <= 10)
			{
				int left = _dragStartSel.Left;
				int top = _dragStartSel.Top;
				int right = _dragStartSel.Right;
				int bottom = _dragStartSel.Bottom;
				if (_resizeHandle == 0 || _resizeHandle == 6 || _resizeHandle == 7)
				{
					left = e.X;
				}
				if (_resizeHandle == 2 || _resizeHandle == 3 || _resizeHandle == 4)
				{
					right = e.X;
				}
				if (_resizeHandle == 0 || _resizeHandle == 1 || _resizeHandle == 2)
				{
					top = e.Y;
				}
				if (_resizeHandle == 4 || _resizeHandle == 5 || _resizeHandle == 6)
				{
					bottom = e.Y;
				}
				int num9 = Math.Max(0, Math.Min(left, right));
				int num10 = Math.Max(0, Math.Min(top, bottom));
				int num11 = Math.Min(base.Width, Math.Max(left, right));
				int num12 = Math.Min(base.Height, Math.Max(top, bottom));
				_selRect = new Rectangle(num9, num10, Math.Max(4, num11 - num9), Math.Max(4, num12 - num10));
				Invalidate();
				return;
			}
			if (_dragMode == 11 && _currentAnnot != null)
			{
				Point point = new Point(Math.Max(_selRect.Left, Math.Min(_selRect.Right, e.X)), Math.Max(_selRect.Top, Math.Min(_selRect.Bottom, e.Y)));
				_currentAnnot.End = point;
				if (_currentAnnot.Points != null)
				{
					_currentAnnot.Points.Add(point);
				}
				Invalidate();
				return;
			}
			LayoutToolbar();
			int hoverBtnIndex = _hoverBtnIndex;
			_hoverBtnIndex = -1;
			if (!_toolbarRect.IsEmpty && _toolbarRect.Contains(e.Location))
			{
				Cursor = Cursors.Hand;
				for (int i = 0; i < _toolbarBtns.Count; i++)
				{
					if (!_toolbarBtns[i].IsSep && _toolbarBtns[i].Rect.Contains(e.Location))
					{
						_hoverBtnIndex = i;
						break;
					}
				}
				if (_hoverBtnIndex != hoverBtnIndex)
				{
					Invalidate();
				}
				return;
			}
			if (!_subBarRect.IsEmpty && _subBarRect.Contains(e.Location))
			{
				Cursor = Cursors.Hand;
				if (hoverBtnIndex != -1)
				{
					Invalidate();
				}
				return;
			}
			if (!_hasSelection)
			{
				Cursor = Cursors.Cross;
				Invalidate();
				return;
			}
			if (_activeTool != 0)
			{
				Cursor = (_selRect.Contains(e.Location) ? Cursors.Cross : Cursors.Default);
			}
			else
			{
				int num13 = HitTestHandle(e.Location);
				if (num13 >= 0)
				{
					Cursor = CursorForHandle(num13);
				}
				else if (_selRect.Contains(e.Location))
				{
					Cursor = Cursors.SizeAll;
				}
				else
				{
					Cursor = Cursors.Cross;
				}
			}
			if (hoverBtnIndex != -1)
			{
				Invalidate();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			if (_dragMode == 1)
			{
				if (_selRect.Width < 5 || _selRect.Height < 5)
				{
					_hasSelection = false;
					_selRect = Rectangle.Empty;
				}
			}
			else if (_dragMode == 11 && _currentAnnot != null)
			{
				_annotations.Add(_currentAnnot);
				_redoStack.Clear();
				_currentAnnot = null;
			}
			_dragMode = 0;
			Invalidate();
		}

		private void DrawAnnotations(Graphics g)
		{
			List<ScreenshotAnnotation> list = new List<ScreenshotAnnotation>(_annotations);
			if (_currentAnnot != null)
			{
				list.Add(_currentAnnot);
			}
			for (int i = 0; i < list.Count; i++)
			{
				ScreenshotAnnotation screenshotAnnotation = list[i];
				if (screenshotAnnotation.Tool == AnnotTool.Rect)
				{
					using (Pen pen = new Pen(screenshotAnnotation.Color, screenshotAnnotation.StrokeWidth))
					{
						g.DrawRectangle(pen, MakeRect(screenshotAnnotation.Start, screenshotAnnotation.End));
					}
				}
				else if (screenshotAnnotation.Tool == AnnotTool.Ellipse)
				{
					using (Pen pen2 = new Pen(screenshotAnnotation.Color, screenshotAnnotation.StrokeWidth))
					{
						g.DrawEllipse(pen2, MakeRect(screenshotAnnotation.Start, screenshotAnnotation.End));
					}
				}
				else if (screenshotAnnotation.Tool == AnnotTool.Arrow)
				{
					DrawArrow(g, screenshotAnnotation.Start, screenshotAnnotation.End, screenshotAnnotation.Color, screenshotAnnotation.StrokeWidth);
				}
				else if (screenshotAnnotation.Tool == AnnotTool.Brush && screenshotAnnotation.Points != null && screenshotAnnotation.Points.Count > 1)
				{
					using (Pen pen3 = new Pen(screenshotAnnotation.Color, screenshotAnnotation.StrokeWidth))
					{
						pen3.StartCap = LineCap.Round;
						pen3.EndCap = LineCap.Round;
						pen3.LineJoin = LineJoin.Round;
						g.DrawLines(pen3, screenshotAnnotation.Points.ToArray());
					}
				}
				else if (screenshotAnnotation.Tool == AnnotTool.Highlighter && screenshotAnnotation.Points != null && screenshotAnnotation.Points.Count > 1)
				{
					using (Pen pen4 = new Pen(Color.FromArgb(105, screenshotAnnotation.Color), screenshotAnnotation.StrokeWidth * 3.8f + 6f))
					{
						pen4.StartCap = LineCap.Round;
						pen4.EndCap = LineCap.Round;
						pen4.LineJoin = LineJoin.Round;
						g.DrawLines(pen4, screenshotAnnotation.Points.ToArray());
					}
				}
				else if (screenshotAnnotation.Tool == AnnotTool.Mosaic && screenshotAnnotation.Points != null && screenshotAnnotation.Points.Count > 0)
				{
					int num = ((screenshotAnnotation.StrokeWidth <= 2.5f) ? 8 : ((screenshotAnnotation.StrokeWidth <= 5f) ? 12 : 18));
					int num2 = num;
					HashSet<long> hashSet = new HashSet<long>();
					using (SolidBrush solidBrush = new SolidBrush(Color.Black))
					{
						for (int j = 0; j < screenshotAnnotation.Points.Count; j++)
						{
							Point point = screenshotAnnotation.Points[j];
							int num3 = (point.X - num2) / num * num;
							int num4 = (point.Y - num2) / num * num;
							int num5 = (point.X + num2) / num * num;
							int num6 = (point.Y + num2) / num * num;
							for (int k = num3; k <= num5; k += num)
							{
								for (int l = num4; l <= num6; l += num)
								{
									long item = ((long)k << 32) ^ (uint)l;
									if (hashSet.Add(item))
									{
										int num7 = Math.Max(0, Math.Min(_screenBmp.Width - 1, k + num / 2));
										int num8 = Math.Max(0, Math.Min(_screenBmp.Height - 1, l + num / 2));
										solidBrush.Color = FastGetScreenPixel(num7, num8);
										g.FillRectangle(solidBrush, k, l, num, num);
									}
								}
							}
						}
					}
				}
				else
				{
					if (screenshotAnnotation.Tool != AnnotTool.Text || string.IsNullOrEmpty(screenshotAnnotation.Text))
					{
						continue;
					}
					float emSize = ((screenshotAnnotation.StrokeWidth <= 2.5f) ? 12f : ((screenshotAnnotation.StrokeWidth <= 5f) ? 16f : 22f));
					using (Font font = new Font("Microsoft YaHei UI", emSize, FontStyle.Bold))
					{
						using (SolidBrush brush = new SolidBrush(Color.FromArgb(140, 0, 0, 0)))
						{
							using (SolidBrush brush2 = new SolidBrush(screenshotAnnotation.Color))
							{
								g.DrawString(screenshotAnnotation.Text, font, brush, screenshotAnnotation.Start.X + 1, screenshotAnnotation.Start.Y + 1);
								g.DrawString(screenshotAnnotation.Text, font, brush2, screenshotAnnotation.Start.X, screenshotAnnotation.Start.Y);
							}
						}
					}
				}
			}
		}

		private static Rectangle MakeRect(Point a, Point b)
		{
			return new Rectangle(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
		}

		private static void DrawArrow(Graphics g, Point p1, Point p2, Color color, float width)
		{
			float num = p2.X - p1.X;
			float num2 = p2.Y - p1.Y;
			float num3 = (float)Math.Sqrt(num * num + num2 * num2);
			if (num3 < 3f)
			{
				return;
			}
			float num4 = num / num3;
			float num5 = num2 / num3;
			float num6 = Math.Min(num3 * 0.45f, 12f + width * 2.5f);
			float num7 = num6 * 0.58f;
			PointF pointF = new PointF((float)p2.X - num4 * num6 * 0.72f, (float)p2.Y - num5 * num6 * 0.72f);
			PointF pointF2 = new PointF((float)p2.X - num4 * num6 - num5 * num7 * 0.5f, (float)p2.Y - num5 * num6 + num4 * num7 * 0.5f);
			PointF pointF3 = new PointF((float)p2.X - num4 * num6 + num5 * num7 * 0.5f, (float)p2.Y - num5 * num6 - num4 * num7 * 0.5f);
			using (Pen pen = new Pen(color, width))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					pen.StartCap = LineCap.Round;
					g.DrawLine(pen, p1.X, p1.Y, pointF.X, pointF.Y);
					g.FillPolygon(brush, new PointF[4]
					{
						new PointF(p2.X, p2.Y),
						pointF2,
						pointF,
						pointF3
					});
				}
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.DrawImageUnscaled(_screenBmp, 0, 0);
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
			{
				if (!_hasSelection || _selRect.Width <= 0 || _selRect.Height <= 0)
				{
					graphics.FillRectangle(brush, 0, 0, base.Width, base.Height);
				}
				else
				{
					graphics.FillRectangle(brush, 0, 0, base.Width, _selRect.Top);
					graphics.FillRectangle(brush, 0, _selRect.Bottom, base.Width, base.Height - _selRect.Bottom);
					graphics.FillRectangle(brush, 0, _selRect.Top, _selRect.Left, _selRect.Height);
					graphics.FillRectangle(brush, _selRect.Right, _selRect.Top, base.Width - _selRect.Right, _selRect.Height);
				}
			}
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			if (_hasSelection && _selRect.Width > 0 && _selRect.Height > 0)
			{
				GraphicsState gstate = graphics.Save();
				graphics.SetClip(_selRect);
				DrawAnnotations(graphics);
				graphics.Restore(gstate);
				using (Pen pen = new Pen(Color.FromArgb(24, 144, 255), 1.8f))
				{
					graphics.DrawRectangle(pen, _selRect);
				}
				if (_activeTool == AnnotTool.None && _dragMode != 1)
				{
					Rectangle[] resizeHandles = GetResizeHandles();
					using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(24, 144, 255)))
					{
						using (Pen pen2 = new Pen(Color.White, 1.8f))
						{
							for (int i = 0; i < resizeHandles.Length; i++)
							{
								graphics.FillEllipse(brush2, resizeHandles[i]);
								graphics.DrawEllipse(pen2, resizeHandles[i]);
							}
						}
					}
				}
				string text = string.Format("{0} × {1}", _selRect.Width, _selRect.Height);
				int num = TextRenderer.MeasureText(text, _badgeFont).Width + 14;
				int num2 = 24;
				int num3 = _selRect.Left;
				int num4 = _selRect.Top - num2 - 6;
				if (num4 < 4)
				{
					num4 = _selRect.Top + 6;
				}
				if (num3 + num > base.Width - 4)
				{
					num3 = base.Width - num - 4;
				}
				Rectangle rectangle = new Rectangle(num3, num4, num, num2);
				using (GraphicsPath path = DesktopTools.CreateRoundedRect(rectangle, 4f))
				{
					using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(215, 24, 29, 40)))
					{
						graphics.FillPath(brush3, path);
					}
				}
				TextRenderer.DrawText(graphics, text, _badgeFont, rectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
			}
			if (!_hasSelection || _dragMode == 1)
			{
				DrawLoupeFast(graphics, _mousePos);
			}
			LayoutToolbar();
			if (!_toolbarRect.IsEmpty)
			{
				DrawToolbar(graphics);
			}
		}

		private void DrawLoupeFast(Graphics g, Point pt)
		{
			int num = 13;
			int num2 = 9;
			int num3 = num * num2;
			int num4 = num3 + 12;
			int num5 = num3 + 44;
			int num6 = pt.X + 20;
			int num7 = pt.Y + 20;
			if (num6 + num4 > base.Width - 8)
			{
				num6 = pt.X - num4 - 20;
			}
			if (num7 + num5 > base.Height - 8)
			{
				num7 = pt.Y - num5 - 20;
			}
			if (num6 < 4)
			{
				num6 = 4;
			}
			if (num7 < 4)
			{
				num7 = 4;
			}
			Rectangle rectangle = new Rectangle(num6, num7, num4, num5);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rectangle, 6f))
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(238, 20, 24, 34)))
				{
					using (Pen pen = new Pen(Color.FromArgb(140, 148, 163, 184), 1f))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
			int num8 = num6 + 6;
			int num9 = num7 + 6;
			int num10 = num / 2;
			GraphicsState gstate = g.Save();
			g.InterpolationMode = InterpolationMode.NearestNeighbor;
			g.PixelOffsetMode = PixelOffsetMode.Half;
			g.DrawImage(_screenBmp, new Rectangle(num8, num9, num3, num3), new Rectangle(pt.X - num10, pt.Y - num10, num, num), GraphicsUnit.Pixel);
			g.Restore(gstate);
			int num11 = num8 + num10 * num2;
			int num12 = num9 + num10 * num2;
			using (Pen pen2 = new Pen(Color.FromArgb(200, 24, 144, 255), 1f))
			{
				g.DrawLine(pen2, num8, num12 + num2 / 2, num8 + num3, num12 + num2 / 2);
				g.DrawLine(pen2, num11 + num2 / 2, num9, num11 + num2 / 2, num9 + num3);
				g.DrawRectangle(pen2, num11, num12, num2, num2);
			}
			Color color = FastGetScreenPixel(pt.X, pt.Y);
			string text = string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
			string text2 = string.Format("({0}, {1})", pt.X + _virtualBounds.Left, pt.Y + _virtualBounds.Top);
			TextRenderer.DrawText(g, text2, _loupeFont, new Rectangle(num6 + 6, num9 + num3 + 3, num4 - 12, 16), Color.FromArgb(203, 213, 225), TextFormatFlags.VerticalCenter);
			using (SolidBrush brush2 = new SolidBrush(color))
			{
				g.FillRectangle(brush2, num6 + 8, num9 + num3 + 21, 11, 11);
			}
			TextRenderer.DrawText(g, text, _loupeFont, new Rectangle(num6 + 23, num9 + num3 + 19, num4 - 28, 16), Color.FromArgb(248, 250, 252), TextFormatFlags.VerticalCenter);
		}

		private void DrawToolbar(Graphics g)
		{
			Rectangle rectangle = new Rectangle(_toolbarRect.X + 2, _toolbarRect.Y + 3, _toolbarRect.Width, _toolbarRect.Height);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(rectangle, 4f))
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(52, 0, 0, 0)))
				{
					g.FillPath(brush, path);
				}
			}
			using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(_toolbarRect, 4f))
			{
				using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(252, 252, 253)))
				{
					using (Pen pen = new Pen(Color.FromArgb(24, 144, 255), 1.2f))
					{
						g.FillPath(brush2, path2);
						g.DrawPath(pen, path2);
					}
				}
			}
			for (int i = 0; i < _toolbarBtns.Count; i++)
			{
				ToolbarBtn toolbarBtn = _toolbarBtns[i];
				if (toolbarBtn.IsSep)
				{
					using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(203, 213, 225)))
					{
						g.FillRectangle(brush3, toolbarBtn.Rect);
					}
					continue;
				}
				bool flag = toolbarBtn.Tool != 0 && toolbarBtn.Tool == _activeTool;
				bool flag2 = i == _hoverBtnIndex;
				bool flag3 = (toolbarBtn.Id == "undo" && _annotations.Count == 0) || (toolbarBtn.Id == "redo" && _redoStack.Count == 0);
				if (flag || (flag2 && !flag3))
				{
					Color color = (flag ? Color.FromArgb(224, 240, 255) : ((toolbarBtn.Id == "cancel") ? Color.FromArgb(254, 226, 226) : Color.FromArgb(234, 239, 246)));
					using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(toolbarBtn.Rect, 4f))
					{
						using (SolidBrush brush4 = new SolidBrush(color))
						{
							g.FillPath(brush4, path3);
						}
					}
				}
				DrawToolbarVectorIcon(col: flag3 ? Color.FromArgb(180, 188, 198) : (flag ? Color.FromArgb(22, 119, 255) : ((!(toolbarBtn.Id == "cancel") || !flag2) ? Color.FromArgb(46, 53, 64) : Color.FromArgb(220, 38, 38))), g: g, id: toolbarBtn.Id, r: toolbarBtn.Rect);
			}
			if (_hoverBtnIndex >= 0 && _hoverBtnIndex < _toolbarBtns.Count)
			{
				ToolbarBtn toolbarBtn2 = _toolbarBtns[_hoverBtnIndex];
				if (!string.IsNullOrEmpty(toolbarBtn2.Tip))
				{
					int num = TextRenderer.MeasureText(toolbarBtn2.Tip, _tipFont).Width + 16;
					int num2 = 26;
					int num3 = Math.Max(4, Math.Min(base.Width - num - 4, toolbarBtn2.Rect.Left + (toolbarBtn2.Rect.Width - num) / 2));
					int num4 = _toolbarRect.Top - num2 - 6;
					if (num4 < 4)
					{
						num4 = _toolbarRect.Bottom + 6;
					}
					Rectangle rectangle2 = new Rectangle(num3, num4, num, num2);
					using (GraphicsPath path4 = DesktopTools.CreateRoundedRect(rectangle2, 5f))
					{
						using (SolidBrush brush5 = new SolidBrush(Color.FromArgb(238, 28, 34, 46)))
						{
							g.FillPath(brush5, path4);
						}
					}
					TextRenderer.DrawText(g, toolbarBtn2.Tip, _tipFont, rectangle2, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
			}
			if (_subBarRect.IsEmpty)
			{
				return;
			}
			using (GraphicsPath path5 = DesktopTools.CreateRoundedRect(_subBarRect, 4f))
			{
				using (SolidBrush brush6 = new SolidBrush(Color.FromArgb(252, 252, 253)))
				{
					using (Pen pen2 = new Pen(Color.FromArgb(203, 213, 225), 1.1f))
					{
						g.FillPath(brush6, path5);
						g.DrawPath(pen2, path5);
					}
				}
			}
			for (int j = 0; j < _widthRects.Count; j++)
			{
				Rectangle rectangle3 = _widthRects[j];
				bool flag4 = Math.Abs(PresetWidths[j] - _activeWidth) < 0.2f;
				if (flag4)
				{
					using (GraphicsPath path6 = DesktopTools.CreateRoundedRect(rectangle3, 4f))
					{
						using (SolidBrush brush7 = new SolidBrush(Color.FromArgb(224, 240, 255)))
						{
							g.FillPath(brush7, path6);
						}
					}
				}
				float num5 = 5.5f + (float)j * 4.5f;
				using (SolidBrush brush8 = new SolidBrush(flag4 ? Color.FromArgb(22, 119, 255) : Color.FromArgb(71, 85, 105)))
				{
					g.FillEllipse(brush8, (float)rectangle3.X + ((float)rectangle3.Width - num5) * 0.5f, (float)rectangle3.Y + ((float)rectangle3.Height - num5) * 0.5f, num5, num5);
				}
			}
			for (int k = 0; k < _colorRects.Count; k++)
			{
				Rectangle rectangle4 = _colorRects[k];
				bool flag5 = PresetColors[k].ToArgb() == _activeColor.ToArgb();
				using (SolidBrush brush9 = new SolidBrush(PresetColors[k]))
				{
					g.FillEllipse(brush9, rectangle4.X + 3, rectangle4.Y + 3, rectangle4.Width - 6, rectangle4.Height - 6);
				}
				if (flag5)
				{
					using (Pen pen3 = new Pen(Color.FromArgb(22, 119, 255), 2f))
					{
						g.DrawEllipse(pen3, rectangle4.X + 1, rectangle4.Y + 1, rectangle4.Width - 2, rectangle4.Height - 2);
					}
				}
			}
		}

		private static void DrawToolbarVectorIcon(Graphics g, string id, Rectangle r, Color col)
		{
			float num = (float)r.X + (float)r.Width * 0.5f;
			float num2 = (float)r.Y + (float)r.Height * 0.5f;
			using (Pen pen = new Pen(col, 1.9f))
			{
				using (SolidBrush brush2 = new SolidBrush(col))
				{
					pen.StartCap = LineCap.Round;
					pen.EndCap = LineCap.Round;
					pen.LineJoin = LineJoin.Round;
					switch (id)
					{
					case "rect":
						g.DrawRectangle(pen, num - 8.775001f, num2 - 7.02f, 17.5500011f, 14.04f);
						break;
					case "ellipse":
						g.DrawEllipse(pen, num - 8.775001f, num2 - 7.02f, 17.5500011f, 14.04f);
						break;
					case "arrow":
						g.DrawLines(pen, new PointF[4]
						{
							new PointF(num - 8.775001f, num2 + 6.07500029f),
							new PointF(num - 2.43f, num2 - 0.675f),
							new PointF(num + 1.62000012f, num2 + 2.97f),
							new PointF(num + 8.1f, num2 - 5.67f)
						});
						g.FillPolygon(brush2, new PointF[3]
						{
							new PointF(num + 9.990001f, num2 - 8.1f),
							new PointF(num + 3.51f, num2 - 6.21f),
							new PointF(num + 8.64f, num2 - 1.62000012f)
						});
						break;
					case "brush":
					{
						PointF[] points2 = new PointF[5]
						{
							new PointF(num - 7.425f, num2 + 7.425f),
							new PointF(num - 5.4f, num2 + 1.35f),
							new PointF(num + 4.05f, num2 - 8.1f),
							new PointF(num + 8.1f, num2 - 4.05f),
							new PointF(num - 1.35f, num2 + 5.4f)
						};
						g.DrawPolygon(pen, points2);
						g.DrawLine(pen, num + 1.62000012f, num2 - 5.67f, num + 5.67f, num2 - 1.62000012f);
						break;
					}
					case "highlighter":
						g.DrawLines(pen, new PointF[4]
						{
							new PointF(num + 2.025f, num2 - 8.1f),
							new PointF(num - 4.32f, num2 - 0.675f),
							new PointF(num - 0.27f, num2 + 3.375f),
							new PointF(num + 7.425f, num2 - 2.7f)
						});
						g.DrawLine(pen, num + 0.675f, num2 - 6.07500029f, num + 5.67f, num2 - 1.08f);
						g.FillPolygon(brush2, new PointF[4]
						{
							new PointF(num - 4.32f, num2 - 0.675f),
							new PointF(num - 8.37f, num2 + 6.4800005f),
							new PointF(num - 2.97f, num2 + 7.56f),
							new PointF(num - 0.27f, num2 + 3.375f)
						});
						break;
					case "mosaic":
						g.DrawRectangle(pen, num - 7.8300004f, num2 - 7.8300004f, 15.6600008f, 15.6600008f);
						g.FillRectangle(brush2, num - 7.8300004f, num2 - 7.8300004f, 7.8300004f, 7.8300004f);
						g.FillRectangle(brush2, num, num2, 7.8300004f, 7.8300004f);
						break;
					case "text":
						g.DrawLine(pen, num - 7.56f, num2 - 7.56f, num + 7.56f, num2 - 7.56f);
						g.DrawLine(pen, num, num2 - 7.56f, num, num2 + 8.1f);
						break;
					case "undo":
					{
						using (Pen pen3 = new Pen(col, 2.2f))
						{
							pen3.StartCap = LineCap.Round;
							pen3.EndCap = LineCap.Round;
							g.DrawArc(pen3, num - 6.75f, num2 - 2.7f, 14.175f, 13.5f, -110f, 165f);
						}
						g.FillPolygon(brush2, new PointF[3]
						{
							new PointF(num - 8.91f, num2 - 2.025f),
							new PointF(num - 1.62000012f, num2 - 7.8300004f),
							new PointF(num - 1.62000012f, num2 + 3.375f)
						});
						break;
					}
					case "redo":
					{
						using (Pen pen2 = new Pen(col, 2.2f))
						{
							pen2.StartCap = LineCap.Round;
							pen2.EndCap = LineCap.Round;
							g.DrawArc(pen2, num - 7.425f, num2 - 2.7f, 14.175f, 13.5f, -255f, 165f);
						}
						g.FillPolygon(brush2, new PointF[3]
						{
							new PointF(num + 8.91f, num2 - 2.025f),
							new PointF(num + 1.62000012f, num2 - 7.8300004f),
							new PointF(num + 1.62000012f, num2 + 3.375f)
						});
						break;
					}
					case "ocr":
					{
						float num3 = 7.8300004f;
						float num4 = 3.51f;
						g.DrawLines(pen, new PointF[3]
						{
							new PointF(num - num3, num2 - num3 + num4),
							new PointF(num - num3, num2 - num3),
							new PointF(num - num3 + num4, num2 - num3)
						});
						g.DrawLines(pen, new PointF[3]
						{
							new PointF(num + num3 - num4, num2 - num3),
							new PointF(num + num3, num2 - num3),
							new PointF(num + num3, num2 - num3 + num4)
						});
						g.DrawLines(pen, new PointF[3]
						{
							new PointF(num - num3, num2 + num3 - num4),
							new PointF(num - num3, num2 + num3),
							new PointF(num - num3 + num4, num2 + num3)
						});
						g.DrawLines(pen, new PointF[3]
						{
							new PointF(num + num3 - num4, num2 + num3),
							new PointF(num + num3, num2 + num3),
							new PointF(num + num3, num2 + num3 - num4)
						});
						g.DrawLine(pen, num - 4.32f, num2 - 2.835f, num + 4.32f, num2 - 2.835f);
						g.DrawLine(pen, num - 4.32f, num2, num + 4.32f, num2);
						g.DrawLine(pen, num - 4.32f, num2 + 2.835f, num + 1.89f, num2 + 2.835f);
						break;
					}
					case "longshot":
						g.DrawRectangle(pen, num - 7.02f, num2 - 8.1f, 14.04f, 11.07f);
						g.DrawLines(pen, new PointF[3]
						{
							new PointF(num - 3.78f, num2 - 3.51f),
							new PointF(num, num2 + 0.27f),
							new PointF(num + 3.78f, num2 - 3.51f)
						});
						g.DrawLines(pen, new PointF[3]
						{
							new PointF(num - 3.78f, num2 + 4.59f),
							new PointF(num, num2 + 8.1f),
							new PointF(num + 3.78f, num2 + 4.59f)
						});
						break;
					case "cancel":
						g.DrawLine(pen, num - 6.75f, num2 - 6.75f, num + 6.75f, num2 + 6.75f);
						g.DrawLine(pen, num + 6.75f, num2 - 6.75f, num - 6.75f, num2 + 6.75f);
						break;
					case "pin":
					{
						PointF[] points = new PointF[12]
						{
							new PointF(num + 1.08f, num2 - 8.775001f),
							new PointF(num + 8.775001f, num2 - 1.08f),
							new PointF(num + 5.94f, num2 + 1.35f),
							new PointF(num + 3.24000025f, num2 - 0.405000031f),
							new PointF(num - 0.27f, num2 + 3.105f),
							new PointF(num + 1.35f, num2 + 5.67f),
							new PointF(num - 0.675f, num2 + 7.02f),
							new PointF(num - 7.02f, num2 + 0.675f),
							new PointF(num - 5.67f, num2 - 1.35f),
							new PointF(num - 3.105f, num2 + 0.27f),
							new PointF(num + 0.405000031f, num2 - 3.24000025f),
							new PointF(num - 1.35f, num2 - 5.94f)
						};
						g.FillPolygon(brush2, points);
						g.DrawLine(pen, num - 2.97f, num2 + 2.97f, num - 8.37f, num2 + 8.37f);
						break;
					}
					case "save":
						g.DrawRectangle(pen, num - 7.8300004f, num2 - 7.8300004f, 15.6600008f, 15.6600008f);
						g.DrawRectangle(pen, num - 4.59f, num2 - 7.8300004f, 9.18f, 5.67f);
						g.FillRectangle(brush2, num - 4.32f, num2 + 1.62000012f, 8.64f, 5.94f);
						break;
					case "copy":
					{
						g.DrawRectangle(pen, num - 3.375f, num2 - 7.8300004f, 11.07f, 12.69f);
						using (SolidBrush brush = new SolidBrush(Color.FromArgb(252, 252, 253)))
						{
							g.FillRectangle(brush, num - 7.56f, num2 - 3.78f, 11.07f, 12.69f);
						}
						g.DrawRectangle(pen, num - 7.56f, num2 - 3.78f, 11.07f, 12.69f);
						break;
					}
					}
				}
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (_screenBmp != null)
				{
					_screenBmp.Dispose();
				}
				if (_badgeFont != null)
				{
					_badgeFont.Dispose();
				}
				if (_loupeFont != null)
				{
					_loupeFont.Dispose();
				}
				if (_tipFont != null)
				{
					_tipFont.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}
