using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class QuickGroupCreateDialog : Form
	{
		private readonly float _dpi;

		private readonly bool _isLight;

		private readonly Color _accent;

		private readonly Color _accentBright;

		private readonly TextBox _tbName;

		private Rectangle _closeRect;

		private Rectangle _inputBoxRect;

		private Rectangle _btnOkRect;

		private Rectangle _btnCancelRect;

		private int _hoverId;

		private bool _dragging;

		private Point _dragStartScreen;

		private Point _dragStartLoc;

		public string GroupName
		{
			get
			{
				return (_tbName.Text ?? "").Trim();
			}
		}

		public QuickGroupCreateDialog(bool isLight, Color accent, Color accentBright)
		{
			_isLight = isLight;
			_accent = accent;
			_accentBright = accentBright;
			float dpi = 1f;
			try
			{
				using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
				{
					dpi = Math.Max(1f, graphics.DpiX / 96f);
				}
			}
			catch
			{
				dpi = 1f;
			}
			_dpi = dpi;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.CenterScreen;
			base.Size = new Size(S(310f), S(156f));
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			base.KeyPreview = true;
			BackColor = (_isLight ? Color.White : Color.FromArgb(17, 24, 41));
			_closeRect = new Rectangle(base.Width - S(34f), S(11f), S(24f), S(24f));
			_inputBoxRect = new Rectangle(S(20f), S(54f), base.Width - S(40f), S(36f));
			_btnCancelRect = new Rectangle(base.Width - S(92f), base.Height - S(46f), S(72f), S(30f));
			_btnOkRect = new Rectangle(_btnCancelRect.Left - S(82f), base.Height - S(46f), S(74f), S(30f));
			_tbName = new TextBox();
			_tbName.BorderStyle = BorderStyle.None;
			_tbName.BackColor = (_isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(26, 36, 58));
			_tbName.ForeColor = (_isLight ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249));
			_tbName.Font = new Font("Microsoft YaHei UI", 12.5f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel);
			_tbName.MaxLength = 12;
			_tbName.Location = new Point(_inputBoxRect.Left + S(10f), _inputBoxRect.Top + (_inputBoxRect.Height - _tbName.PreferredHeight) / 2);
			_tbName.Width = _inputBoxRect.Width - S(20f);
			_tbName.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Return)
				{
					e.SuppressKeyPress = true;
					TryConfirm();
				}
				else if (e.KeyCode == Keys.Escape)
				{
					e.SuppressKeyPress = true;
					base.DialogResult = DialogResult.Cancel;
					Close();
				}
			};
			base.Controls.Add(_tbName);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, base.Width, base.Height), S(12f)))
			{
				base.Region = new Region(path);
			}
		}

		private int S(float v)
		{
			return (int)Math.Round(v * _dpi);
		}

		private void TryConfirm()
		{
			string value = QuickSitesController.CleanGroupName(_tbName.Text);
			if (string.IsNullOrEmpty(value))
			{
				DesktopTools.ShowToast("请输入有效的分组名称（不能为“全部”）", Color.FromArgb(245, 158, 11));
				_tbName.Focus();
			}
			else
			{
				base.DialogResult = DialogResult.OK;
				Close();
			}
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			Activate();
			_tbName.Focus();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			Color color = (_isLight ? Color.White : Color.FromArgb(23, 32, 54));
			Color color2 = (_isLight ? Color.FromArgb(248, 250, 252) : Color.FromArgb(14, 20, 35));
			Color color3 = (_isLight ? Color.FromArgb(203, 213, 225) : Color.FromArgb(56, 72, 106));
			Color color4 = (_isLight ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249));
			Color color5 = (_isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184));
			using (LinearGradientBrush brush = new LinearGradientBrush(base.ClientRectangle, color, color2, LinearGradientMode.Vertical))
			{
				graphics.FillRectangle(brush, base.ClientRectangle);
			}
			QuickSitesController.DrawMiniFolderIcon(graphics, S(20f), S(19f), S(13f), S(10.5f), Color.FromArgb(245, 180, 62));
			using (Font font = new Font("Microsoft YaHei UI", 13.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush2 = new SolidBrush(color4))
				{
					graphics.DrawString("新建分组", font, brush2, S(38f), S(14f));
				}
			}
			if (_hoverId == 1)
			{
				using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(40, 239, 68, 68)))
				{
					graphics.FillEllipse(brush3, _closeRect);
				}
			}
			using (Font font2 = new Font("Microsoft YaHei UI", 13f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush4 = new SolidBrush((_hoverId == 1) ? Color.FromArgb(248, 113, 113) : color5))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.Alignment = StringAlignment.Center;
						stringFormat.LineAlignment = StringAlignment.Center;
						graphics.DrawString("×", font2, brush4, _closeRect, stringFormat);
					}
				}
			}
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(_inputBoxRect, S(8f)))
			{
				using (SolidBrush brush5 = new SolidBrush(_isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(26, 36, 58)))
				{
					using (Pen pen = new Pen(_accentBright, 1.3f))
					{
						graphics.FillPath(brush5, path);
						graphics.DrawPath(pen, path);
					}
				}
			}
			using (Font font3 = new Font("Microsoft YaHei UI", 11.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (StringFormat stringFormat2 = new StringFormat())
				{
					stringFormat2.Alignment = StringAlignment.Center;
					stringFormat2.LineAlignment = StringAlignment.Center;
					using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(_btnOkRect, S(7f)))
					{
						using (LinearGradientBrush brush6 = new LinearGradientBrush(_btnOkRect, (_hoverId == 2) ? Color.FromArgb(56, 189, 248) : Color.FromArgb(14, 165, 233), (_hoverId == 2) ? Color.FromArgb(129, 140, 248) : Color.FromArgb(99, 102, 241), LinearGradientMode.Horizontal))
						{
							graphics.FillPath(brush6, path2);
							graphics.DrawString("创建", font3, Brushes.White, _btnOkRect, stringFormat2);
						}
					}
					using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(_btnCancelRect, S(7f)))
					{
						using (SolidBrush brush7 = new SolidBrush((_hoverId != 3) ? (_isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(30, 41, 62)) : (_isLight ? Color.FromArgb(226, 232, 240) : Color.FromArgb(44, 56, 82))))
						{
							using (Pen pen2 = new Pen(color3, 1f))
							{
								using (SolidBrush brush8 = new SolidBrush(color4))
								{
									graphics.FillPath(brush7, path3);
									graphics.DrawPath(pen2, path3);
									graphics.DrawString("取消", font3, brush8, _btnCancelRect, stringFormat2);
								}
							}
						}
					}
				}
			}
			using (GraphicsPath path4 = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f), S(11.5f)))
			{
				using (Pen pen3 = new Pen(color3, 1f))
				{
					graphics.DrawPath(pen3, path4);
				}
			}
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
			return 0;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			if (_inputBoxRect.Contains(e.Location))
			{
				_tbName.Focus();
				return;
			}
			switch (HitTest(e.Location))
			{
			case 1:
			case 3:
				base.DialogResult = DialogResult.Cancel;
				Close();
				return;
			case 2:
				TryConfirm();
				return;
			}
			if (e.Y < S(44f))
			{
				_dragging = true;
				_dragStartScreen = Cursor.Position;
				_dragStartLoc = base.Location;
				base.Capture = true;
			}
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

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			_dragging = false;
			base.Capture = false;
		}
	}
}
