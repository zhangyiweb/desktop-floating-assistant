using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Net;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class LanProfileSettingsDialog : Form
	{
		private readonly float _dpi;

		private readonly bool _isLight;

		private readonly Color _accent;

		private readonly Color _accentBright;

		private readonly TextBox _tbNick;

		private readonly TextBox _tbDir;

		private Rectangle _closeRect;

		private Rectangle _nickBoxRect;

		private Rectangle _dirBoxRect;

		private Rectangle _btnBrowseRect;

		private Rectangle _btnOkRect;

		private Rectangle _btnCancelRect;

		private int _hoverId;

		private bool _dragging;

		private Point _dragStartScreen;

		private Point _dragStartLoc;

		public string ResultNickname
		{
			get
			{
				return (_tbNick.Text ?? "").Trim();
			}
		}

		public string ResultSaveDir
		{
			get
			{
				return (_tbDir.Text ?? "").Trim();
			}
		}

		public LanProfileSettingsDialog(string currentNick, string currentSaveDir, bool isLight, Color accent, Color accentBright)
		{
			_isLight = isLight;
			_accent = accent;
			_accentBright = accentBright;
			float dpi = 1f;
			try
			{
				using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
				{
					dpi = Math.Max(1f, g.DpiX / 96f);
				}
			}
			catch
			{
				dpi = 1f;
			}
			_dpi = dpi;

			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.CenterScreen;
			base.Size = new Size(S(360f), S(228f));
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			base.KeyPreview = true;
			BackColor = (_isLight ? Color.White : Color.FromArgb(17, 24, 41));

			_closeRect = new Rectangle(base.Width - S(34f), S(11f), S(24f), S(24f));
			_nickBoxRect = new Rectangle(S(20f), S(64f), base.Width - S(40f), S(34f));
			_btnBrowseRect = new Rectangle(base.Width - S(76f), S(128f), S(56f), S(34f));
			_dirBoxRect = new Rectangle(S(20f), S(128f), _btnBrowseRect.Left - S(28f), S(34f));
			_btnCancelRect = new Rectangle(base.Width - S(92f), base.Height - S(46f), S(72f), S(30f));
			_btnOkRect = new Rectangle(_btnCancelRect.Left - S(82f), base.Height - S(46f), S(74f), S(30f));

			Color tbBg = _isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(26, 36, 58);
			Color tbFg = _isLight ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249);

			_tbNick = new TextBox();
			_tbNick.BorderStyle = BorderStyle.None;
			_tbNick.BackColor = tbBg;
			_tbNick.ForeColor = tbFg;
			_tbNick.Font = new Font("Microsoft YaHei UI", 12.5f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel);
			_tbNick.MaxLength = 20;
			_tbNick.Text = currentNick ?? "";
			_tbNick.Location = new Point(_nickBoxRect.Left + S(10f), _nickBoxRect.Top + (_nickBoxRect.Height - _tbNick.PreferredHeight) / 2);
			_tbNick.Width = _nickBoxRect.Width - S(20f);
			_tbNick.KeyDown += delegate(object sender, KeyEventArgs e)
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
			base.Controls.Add(_tbNick);

			_tbDir = new TextBox();
			_tbDir.BorderStyle = BorderStyle.None;
			_tbDir.BackColor = tbBg;
			_tbDir.ForeColor = tbFg;
			_tbDir.Font = new Font("Microsoft YaHei UI", 11.2f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel);
			_tbDir.Text = currentSaveDir ?? "";
			_tbDir.Location = new Point(_dirBoxRect.Left + S(10f), _dirBoxRect.Top + (_dirBoxRect.Height - _tbDir.PreferredHeight) / 2);
			_tbDir.Width = _dirBoxRect.Width - S(20f);
			_tbDir.KeyDown += delegate(object sender, KeyEventArgs e)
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
			base.Controls.Add(_tbDir);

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
			string nick = LanFileTransferController.CleanNickname(_tbNick.Text);
			if (string.IsNullOrEmpty(nick))
			{
				DesktopTools.ShowToast("请输入有效的昵称", Color.FromArgb(245, 158, 11));
				_tbNick.Focus();
				return;
			}
			_tbNick.Text = nick;
			base.DialogResult = DialogResult.OK;
			Close();
		}

		private void BrowseFolder()
		{
			bool prevTop = base.TopMost;
			try
			{
				base.TopMost = false;
				using (FolderBrowserDialog fbd = new FolderBrowserDialog())
				{
					fbd.Description = "选择局域网接收文件的默认保存目录";
					if (!string.IsNullOrWhiteSpace(_tbDir.Text) && Directory.Exists(_tbDir.Text.Trim()))
					{
						fbd.SelectedPath = _tbDir.Text.Trim();
					}
					if (fbd.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(fbd.SelectedPath))
					{
						_tbDir.Text = fbd.SelectedPath;
					}
				}
			}
			catch
			{
			}
			finally
			{
				if (!base.IsDisposed)
				{
					base.TopMost = prevTop;
				}
			}
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			Activate();
			_tbNick.Focus();
			_tbNick.SelectAll();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

			Color bgTop = _isLight ? Color.White : Color.FromArgb(23, 32, 54);
			Color bgBot = _isLight ? Color.FromArgb(248, 250, 252) : Color.FromArgb(14, 20, 35);
			Color border = _isLight ? Color.FromArgb(203, 213, 225) : Color.FromArgb(56, 72, 106);
			Color textMain = _isLight ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249);
			Color textMuted = _isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184);
			Color boxBg = _isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(26, 36, 58);

			using (LinearGradientBrush bg = new LinearGradientBrush(base.ClientRectangle, bgTop, bgBot, LinearGradientMode.Vertical))
			{
				g.FillRectangle(bg, base.ClientRectangle);
			}

			using (SolidBrush dotB = new SolidBrush(Color.FromArgb(167, 139, 250)))
			{
				g.FillEllipse(dotB, S(20f), S(20f), S(8f), S(8f));
			}
			using (Font titleF = new Font("Microsoft YaHei UI", 13.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush titleB = new SolidBrush(textMain))
			{
				g.DrawString("局域网快传设置", titleF, titleB, S(34f), S(14f));
			}

			if (_hoverId == 1)
			{
				using (SolidBrush cb = new SolidBrush(Color.FromArgb(40, 239, 68, 68)))
				{
					g.FillEllipse(cb, _closeRect);
				}
			}
			using (Font xf = new Font("Microsoft YaHei UI", 13f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush xb = new SolidBrush(_hoverId == 1 ? Color.FromArgb(248, 113, 113) : textMuted))
			using (StringFormat xsf = new StringFormat())
			{
				xsf.Alignment = StringAlignment.Center;
				xsf.LineAlignment = StringAlignment.Center;
				g.DrawString("×", xf, xb, _closeRect, xsf);
			}

			using (Font lblF = new Font("Microsoft YaHei UI", 11f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush lblB = new SolidBrush(textMuted))
			{
				g.DrawString("我的局域网昵称（他人看到的名字）", lblF, lblB, S(20f), S(44f));
				g.DrawString("接收文件默认保存目录", lblF, lblB, S(20f), S(108f));
			}

			using (GraphicsPath p1 = DesktopTools.CreateRoundedRect(_nickBoxRect, S(7f)))
			using (SolidBrush b1 = new SolidBrush(boxBg))
			using (Pen pen1 = new Pen(_accentBright, 1.25f))
			{
				g.FillPath(b1, p1);
				g.DrawPath(pen1, p1);
			}

			using (GraphicsPath p2 = DesktopTools.CreateRoundedRect(_dirBoxRect, S(7f)))
			using (SolidBrush b2 = new SolidBrush(boxBg))
			using (Pen pen2 = new Pen(border, 1f))
			{
				g.FillPath(b2, p2);
				g.DrawPath(pen2, p2);
			}

			using (Font btnF = new Font("Microsoft YaHei UI", 11.2f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (StringFormat csf = new StringFormat())
			{
				csf.Alignment = StringAlignment.Center;
				csf.LineAlignment = StringAlignment.Center;

				using (GraphicsPath pb = DesktopTools.CreateRoundedRect(_btnBrowseRect, S(7f)))
				using (SolidBrush bb = new SolidBrush(_hoverId == 4 ? (_isLight ? Color.FromArgb(226, 232, 240) : Color.FromArgb(44, 56, 82)) : (_isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(30, 41, 62))))
				using (Pen penb = new Pen(_hoverId == 4 ? _accentBright : border, 1f))
				using (SolidBrush tb = new SolidBrush(textMain))
				{
					g.FillPath(bb, pb);
					g.DrawPath(penb, pb);
					g.DrawString("选择", btnF, tb, _btnBrowseRect, csf);
				}

				using (GraphicsPath po = DesktopTools.CreateRoundedRect(_btnOkRect, S(7f)))
				using (LinearGradientBrush bo = new LinearGradientBrush(_btnOkRect,
					_hoverId == 2 ? Color.FromArgb(167, 139, 250) : Color.FromArgb(139, 92, 246),
					_hoverId == 2 ? Color.FromArgb(56, 189, 248) : Color.FromArgb(14, 165, 233),
					LinearGradientMode.Horizontal))
				{
					g.FillPath(bo, po);
					g.DrawString("保存", btnF, Brushes.White, _btnOkRect, csf);
				}

				using (GraphicsPath pc = DesktopTools.CreateRoundedRect(_btnCancelRect, S(7f)))
				using (SolidBrush bc = new SolidBrush(_hoverId == 3 ? (_isLight ? Color.FromArgb(226, 232, 240) : Color.FromArgb(44, 56, 82)) : (_isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(30, 41, 62))))
				using (Pen penc = new Pen(border, 1f))
				using (SolidBrush tc = new SolidBrush(textMain))
				{
					g.FillPath(bc, pc);
					g.DrawPath(penc, pc);
					g.DrawString("取消", btnF, tc, _btnCancelRect, csf);
				}
			}

			using (GraphicsPath frame = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, base.Width - 1f, base.Height - 1f), S(11.5f)))
			using (Pen fpen = new Pen(border, 1f))
			{
				g.DrawPath(fpen, frame);
			}
		}

		private int HitTest(Point pt)
		{
			if (_closeRect.Contains(pt)) return 1;
			if (_btnOkRect.Contains(pt)) return 2;
			if (_btnCancelRect.Contains(pt)) return 3;
			if (_btnBrowseRect.Contains(pt)) return 4;
			return 0;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left) return;
			if (_nickBoxRect.Contains(e.Location)) { _tbNick.Focus(); return; }
			if (_dirBoxRect.Contains(e.Location)) { _tbDir.Focus(); return; }
			int hit = HitTest(e.Location);
			if (hit == 1 || hit == 3)
			{
				base.DialogResult = DialogResult.Cancel;
				Close();
				return;
			}
			if (hit == 2)
			{
				TryConfirm();
				return;
			}
			if (hit == 4)
			{
				BrowseFolder();
				return;
			}
			_dragging = true;
			_dragStartScreen = Control.MousePosition;
			_dragStartLoc = base.Location;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				Point cur = Control.MousePosition;
				base.Location = new Point(_dragStartLoc.X + (cur.X - _dragStartScreen.X), _dragStartLoc.Y + (cur.Y - _dragStartScreen.Y));
				return;
			}
			int hit = HitTest(e.Location);
			if (hit != _hoverId)
			{
				_hoverId = hit;
				Cursor = (hit != 0) ? Cursors.Hand : Cursors.Default;
				Invalidate();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			_dragging = false;
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hoverId != 0)
			{
				_hoverId = 0;
				Cursor = Cursors.Default;
				Invalidate();
			}
		}
	}

	internal sealed class LanDirectIpDialog : Form
	{
		private readonly float _dpi;

		private readonly bool _isLight;

		private readonly Color _accentBright;

		private readonly TextBox _tbIp;

		private Rectangle _closeRect;

		private Rectangle _inputBoxRect;

		private Rectangle _btnOkRect;

		private Rectangle _btnCancelRect;

		private int _hoverId;

		private bool _dragging;

		private Point _dragStartScreen;

		private Point _dragStartLoc;

		public string TargetHost { get; private set; }

		public int TargetPort { get; private set; }

		public LanDirectIpDialog(string lastIp, bool isLight, Color accentBright)
		{
			_isLight = isLight;
			_accentBright = accentBright;
			TargetPort = LanFileTransferController.DefaultTcpPort;
			float dpi = 1f;
			try
			{
				using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
				{
					dpi = Math.Max(1f, g.DpiX / 96f);
				}
			}
			catch
			{
				dpi = 1f;
			}
			_dpi = dpi;

			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.CenterScreen;
			base.Size = new Size(S(330f), S(168f));
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			base.KeyPreview = true;
			BackColor = (_isLight ? Color.White : Color.FromArgb(17, 24, 41));

			_closeRect = new Rectangle(base.Width - S(34f), S(11f), S(24f), S(24f));
			_inputBoxRect = new Rectangle(S(20f), S(64f), base.Width - S(40f), S(36f));
			_btnCancelRect = new Rectangle(base.Width - S(92f), base.Height - S(46f), S(72f), S(30f));
			_btnOkRect = new Rectangle(_btnCancelRect.Left - S(92f), base.Height - S(46f), S(84f), S(30f));

			_tbIp = new TextBox();
			_tbIp.BorderStyle = BorderStyle.None;
			_tbIp.BackColor = (_isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(26, 36, 58));
			_tbIp.ForeColor = (_isLight ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249));
			_tbIp.Font = new Font("Consolas", 12.5f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel);
			_tbIp.Text = lastIp ?? "";
			_tbIp.Location = new Point(_inputBoxRect.Left + S(10f), _inputBoxRect.Top + (_inputBoxRect.Height - _tbIp.PreferredHeight) / 2);
			_tbIp.Width = _inputBoxRect.Width - S(20f);
			_tbIp.KeyDown += delegate(object sender, KeyEventArgs e)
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
			base.Controls.Add(_tbIp);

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
			string raw = (_tbIp.Text ?? "").Trim();
			if (string.IsNullOrEmpty(raw))
			{
				DesktopTools.ShowToast("请输入对方的局域网 IP 地址", Color.FromArgb(245, 158, 11));
				_tbIp.Focus();
				return;
			}
			string host = raw;
			int port = LanFileTransferController.DefaultTcpPort;
			int colonIdx = raw.LastIndexOf(':');
			if (colonIdx > 0 && colonIdx < raw.Length - 1)
			{
				int parsedPort;
				if (int.TryParse(raw.Substring(colonIdx + 1), out parsedPort) && parsedPort > 0 && parsedPort <= 65535)
				{
					host = raw.Substring(0, colonIdx).Trim();
					port = parsedPort;
				}
			}
			IPAddress ip;
			if (!IPAddress.TryParse(host, out ip))
			{
				DesktopTools.ShowToast("IP 地址格式无效（例：192.168.1.23）", Color.FromArgb(245, 158, 11));
				_tbIp.Focus();
				return;
			}
			TargetHost = ip.ToString();
			TargetPort = port;
			base.DialogResult = DialogResult.OK;
			Close();
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			Activate();
			_tbIp.Focus();
			_tbIp.SelectAll();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

			Color bgTop = _isLight ? Color.White : Color.FromArgb(23, 32, 54);
			Color bgBot = _isLight ? Color.FromArgb(248, 250, 252) : Color.FromArgb(14, 20, 35);
			Color border = _isLight ? Color.FromArgb(203, 213, 225) : Color.FromArgb(56, 72, 106);
			Color textMain = _isLight ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249);
			Color textMuted = _isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184);

			using (LinearGradientBrush bg = new LinearGradientBrush(base.ClientRectangle, bgTop, bgBot, LinearGradientMode.Vertical))
			{
				g.FillRectangle(bg, base.ClientRectangle);
			}
			using (SolidBrush dotB = new SolidBrush(Color.FromArgb(167, 139, 250)))
			{
				g.FillEllipse(dotB, S(20f), S(20f), S(8f), S(8f));
			}
			using (Font tf = new Font("Microsoft YaHei UI", 13.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush tb = new SolidBrush(textMain))
			{
				g.DrawString("指定 IP 发送文件", tf, tb, S(34f), S(14f));
			}
			if (_hoverId == 1)
			{
				using (SolidBrush cb = new SolidBrush(Color.FromArgb(40, 239, 68, 68)))
				{
					g.FillEllipse(cb, _closeRect);
				}
			}
			using (Font xf = new Font("Microsoft YaHei UI", 13f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush xb = new SolidBrush(_hoverId == 1 ? Color.FromArgb(248, 113, 113) : textMuted))
			using (StringFormat xsf = new StringFormat())
			{
				xsf.Alignment = StringAlignment.Center;
				xsf.LineAlignment = StringAlignment.Center;
				g.DrawString("×", xf, xb, _closeRect, xsf);
			}
			using (Font lf = new Font("Microsoft YaHei UI", 10.8f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
			using (SolidBrush lb = new SolidBrush(textMuted))
			{
				g.DrawString("输入对方局域网 IP（如 192.168.1.23）", lf, lb, S(20f), S(43f));
			}
			using (GraphicsPath p1 = DesktopTools.CreateRoundedRect(_inputBoxRect, S(7f)))
			using (SolidBrush b1 = new SolidBrush(_isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(26, 36, 58)))
			using (Pen pen1 = new Pen(_accentBright, 1.25f))
			{
				g.FillPath(b1, p1);
				g.DrawPath(pen1, p1);
			}
			using (Font bf = new Font("Microsoft YaHei UI", 11.2f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (StringFormat csf = new StringFormat())
			{
				csf.Alignment = StringAlignment.Center;
				csf.LineAlignment = StringAlignment.Center;
				using (GraphicsPath po = DesktopTools.CreateRoundedRect(_btnOkRect, S(7f)))
				using (LinearGradientBrush bo = new LinearGradientBrush(_btnOkRect,
					_hoverId == 2 ? Color.FromArgb(167, 139, 250) : Color.FromArgb(139, 92, 246),
					_hoverId == 2 ? Color.FromArgb(56, 189, 248) : Color.FromArgb(14, 165, 233),
					LinearGradientMode.Horizontal))
				{
					g.FillPath(bo, po);
					g.DrawString("选文件发送", bf, Brushes.White, _btnOkRect, csf);
				}
				using (GraphicsPath pc = DesktopTools.CreateRoundedRect(_btnCancelRect, S(7f)))
				using (SolidBrush bc = new SolidBrush(_hoverId == 3 ? (_isLight ? Color.FromArgb(226, 232, 240) : Color.FromArgb(44, 56, 82)) : (_isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(30, 41, 62))))
				using (Pen penc = new Pen(border, 1f))
				using (SolidBrush tc = new SolidBrush(textMain))
				{
					g.FillPath(bc, pc);
					g.DrawPath(penc, pc);
					g.DrawString("取消", bf, tc, _btnCancelRect, csf);
				}
			}
			using (GraphicsPath frame = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, base.Width - 1f, base.Height - 1f), S(11.5f)))
			using (Pen fpen = new Pen(border, 1f))
			{
				g.DrawPath(fpen, frame);
			}
		}

		private int HitTest(Point pt)
		{
			if (_closeRect.Contains(pt)) return 1;
			if (_btnOkRect.Contains(pt)) return 2;
			if (_btnCancelRect.Contains(pt)) return 3;
			return 0;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left) return;
			if (_inputBoxRect.Contains(e.Location)) { _tbIp.Focus(); return; }
			int hit = HitTest(e.Location);
			if (hit == 1 || hit == 3) { base.DialogResult = DialogResult.Cancel; Close(); return; }
			if (hit == 2) { TryConfirm(); return; }
			_dragging = true;
			_dragStartScreen = Control.MousePosition;
			_dragStartLoc = base.Location;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				Point cur = Control.MousePosition;
				base.Location = new Point(_dragStartLoc.X + (cur.X - _dragStartScreen.X), _dragStartLoc.Y + (cur.Y - _dragStartScreen.Y));
				return;
			}
			int hit = HitTest(e.Location);
			if (hit != _hoverId)
			{
				_hoverId = hit;
				Cursor = (hit != 0) ? Cursors.Hand : Cursors.Default;
				Invalidate();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			_dragging = false;
		}
	}

	internal sealed class LanIncomingTransferDialog : Form
	{
		private readonly float _dpi;

		private readonly bool _isLight;

		private readonly string _senderNick;

		private readonly string _senderIp;

		private readonly string _filesSummary;

		private readonly string _sizeSummary;

		private readonly string _saveDir;

		private readonly Action<bool> _onDecision;

		private bool _decided;

		private Rectangle _closeRect;

		private Rectangle _btnAcceptRect;

		private Rectangle _btnRejectRect;

		private int _hoverId;

		private bool _dragging;

		private Point _dragStartScreen;

		private Point _dragStartLoc;

		public LanIncomingTransferDialog(string senderNick, string senderIp, string filesSummary, string sizeSummary, string saveDir, bool isLight, Action<bool> onDecision)
		{
			_senderNick = senderNick ?? "局域网用户";
			_senderIp = senderIp ?? "";
			_filesSummary = filesSummary ?? "";
			_sizeSummary = sizeSummary ?? "";
			_saveDir = saveDir ?? "";
			_isLight = isLight;
			_onDecision = onDecision;

			float dpi = 1f;
			try
			{
				using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
				{
					dpi = Math.Max(1f, g.DpiX / 96f);
				}
			}
			catch
			{
				dpi = 1f;
			}
			_dpi = dpi;

			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Size = new Size(S(348f), S(182f));
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			BackColor = (_isLight ? Color.White : Color.FromArgb(17, 24, 41));

			Rectangle wa = Screen.PrimaryScreen.WorkingArea;
			base.Location = new Point(wa.Right - base.Width - S(18f), wa.Bottom - base.Height - S(18f));

			_closeRect = new Rectangle(base.Width - S(32f), S(10f), S(22f), S(22f));
			_btnRejectRect = new Rectangle(base.Width - S(86f), base.Height - S(42f), S(68f), S(28f));
			_btnAcceptRect = new Rectangle(_btnRejectRect.Left - S(86f), base.Height - S(42f), S(78f), S(28f));

			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, base.Width, base.Height), S(12f)))
			{
				base.Region = new Region(path);
			}
		}

		private int S(float v)
		{
			return (int)Math.Round(v * _dpi);
		}

		private void Decide(bool accept)
		{
			if (_decided) return;
			_decided = true;
			try
			{
				if (_onDecision != null)
				{
					_onDecision(accept);
				}
			}
			catch
			{
			}
			try
			{
				Close();
			}
			catch
			{
			}
		}

		public void SafeCancelFromSender()
		{
			if (_decided) return;
			_decided = true;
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
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			base.OnFormClosed(e);
			if (!_decided)
			{
				_decided = true;
				try
				{
					if (_onDecision != null)
					{
						_onDecision(false);
					}
				}
				catch
				{
				}
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

			Color bgTop = _isLight ? Color.White : Color.FromArgb(24, 34, 58);
			Color bgBot = _isLight ? Color.FromArgb(244, 248, 253) : Color.FromArgb(14, 20, 36);
			Color border = _isLight ? Color.FromArgb(196, 210, 228) : Color.FromArgb(95, 139, 92, 246);
			Color textMain = _isLight ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249);
			Color textMuted = _isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184);

			using (LinearGradientBrush bg = new LinearGradientBrush(base.ClientRectangle, bgTop, bgBot, LinearGradientMode.Vertical))
			{
				g.FillRectangle(bg, base.ClientRectangle);
			}

			// Header badge
			using (SolidBrush dot = new SolidBrush(Color.FromArgb(52, 211, 153)))
			{
				g.FillEllipse(dot, S(18f), S(18f), S(8f), S(8f));
			}
			using (Font tf = new Font("Microsoft YaHei UI", 12.8f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush tb = new SolidBrush(textMain))
			{
				g.DrawString("收到局域网文件", tf, tb, S(31f), S(13f));
			}

			if (_hoverId == 1)
			{
				using (SolidBrush cb = new SolidBrush(Color.FromArgb(40, 239, 68, 68)))
				{
					g.FillEllipse(cb, _closeRect);
				}
			}
			using (Font xf = new Font("Microsoft YaHei UI", 12.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush xb = new SolidBrush(_hoverId == 1 ? Color.FromArgb(248, 113, 113) : textMuted))
			using (StringFormat xsf = new StringFormat())
			{
				xsf.Alignment = StringAlignment.Center;
				xsf.LineAlignment = StringAlignment.Center;
				g.DrawString("×", xf, xb, _closeRect, xsf);
			}

			// Sender & file info card
			RectangleF infoCard = new RectangleF(S(16f), S(42f), base.Width - S(32f), S(86f));
			using (GraphicsPath icp = DesktopTools.CreateRoundedRect(infoCard, S(8f)))
			using (SolidBrush icb = new SolidBrush(_isLight ? Color.FromArgb(14, 15, 23, 42) : Color.FromArgb(22, 255, 255, 255)))
			{
				g.FillPath(icb, icp);
			}

			using (StringFormat sfLeft = new StringFormat())
			{
				sfLeft.FormatFlags = StringFormatFlags.NoWrap;
				sfLeft.Trimming = StringTrimming.EllipsisCharacter;
				sfLeft.LineAlignment = StringAlignment.Center;

				using (Font sf1 = new Font("Microsoft YaHei UI", 11.8f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
				using (SolidBrush sb1 = new SolidBrush(textMain))
				{
					g.DrawString("来自：" + _senderNick + " (" + _senderIp + ")", sf1, sb1, new RectangleF(infoCard.X + S(10f), infoCard.Y + S(6f), infoCard.Width - S(20f), S(22f)), sfLeft);
				}
				using (Font sf2 = new Font("Microsoft YaHei UI", 11f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
				using (SolidBrush sb2 = new SolidBrush(_isLight ? Color.FromArgb(14, 116, 144) : Color.FromArgb(103, 232, 249)))
				{
					g.DrawString(_filesSummary + "  (" + _sizeSummary + ")", sf2, sb2, new RectangleF(infoCard.X + S(10f), infoCard.Y + S(31f), infoCard.Width - S(20f), S(22f)), sfLeft);
				}
				using (Font sf3 = new Font("Microsoft YaHei UI", 9.8f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
				using (SolidBrush sb3 = new SolidBrush(textMuted))
				{
					g.DrawString("保存到：" + _saveDir, sf3, sb3, new RectangleF(infoCard.X + S(10f), infoCard.Y + S(57f), infoCard.Width - S(20f), S(20f)), sfLeft);
				}
			}

			// Buttons
			using (Font bf = new Font("Microsoft YaHei UI", 11.2f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (StringFormat csf = new StringFormat())
			{
				csf.Alignment = StringAlignment.Center;
				csf.LineAlignment = StringAlignment.Center;

				using (GraphicsPath pa = DesktopTools.CreateRoundedRect(_btnAcceptRect, S(7f)))
				using (LinearGradientBrush ba = new LinearGradientBrush(_btnAcceptRect,
					_hoverId == 2 ? Color.FromArgb(52, 211, 153) : Color.FromArgb(16, 185, 129),
					_hoverId == 2 ? Color.FromArgb(56, 189, 248) : Color.FromArgb(14, 165, 233),
					LinearGradientMode.Horizontal))
				{
					g.FillPath(ba, pa);
					g.DrawString("接收文件", bf, Brushes.White, _btnAcceptRect, csf);
				}

				using (GraphicsPath pr = DesktopTools.CreateRoundedRect(_btnRejectRect, S(7f)))
				using (SolidBrush br = new SolidBrush(_hoverId == 3 ? Color.FromArgb(200, 239, 68, 68) : (_isLight ? Color.FromArgb(241, 245, 249) : Color.FromArgb(32, 42, 64))))
				using (Pen penr = new Pen(_hoverId == 3 ? Color.FromArgb(248, 113, 113) : border, 1f))
				using (SolidBrush tr = new SolidBrush(_hoverId == 3 ? Color.White : textMain))
				{
					g.FillPath(br, pr);
					g.DrawPath(penr, pr);
					g.DrawString("拒绝", bf, tr, _btnRejectRect, csf);
				}
			}

			using (GraphicsPath frame = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, base.Width - 1f, base.Height - 1f), S(11.5f)))
			using (Pen fpen = new Pen(border, 1.2f))
			{
				g.DrawPath(fpen, frame);
			}
		}

		private int HitTest(Point pt)
		{
			if (_closeRect.Contains(pt)) return 1;
			if (_btnAcceptRect.Contains(pt)) return 2;
			if (_btnRejectRect.Contains(pt)) return 3;
			return 0;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left) return;
			int hit = HitTest(e.Location);
			if (hit == 1 || hit == 3) { Decide(false); return; }
			if (hit == 2) { Decide(true); return; }
			_dragging = true;
			_dragStartScreen = Control.MousePosition;
			_dragStartLoc = base.Location;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				Point cur = Control.MousePosition;
				base.Location = new Point(_dragStartLoc.X + (cur.X - _dragStartScreen.X), _dragStartLoc.Y + (cur.Y - _dragStartScreen.Y));
				return;
			}
			int hit = HitTest(e.Location);
			if (hit != _hoverId)
			{
				_hoverId = hit;
				Cursor = (hit != 0) ? Cursors.Hand : Cursors.Default;
				Invalidate();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			_dragging = false;
		}
	}
}
