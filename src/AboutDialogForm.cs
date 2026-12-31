using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class AboutDialogForm : Form
	{
		public const string AppName = "桌面悬浮助手";

		public const string AppSubName = "Desktop Floating Assistant";

		public const string AppVersion = "v1.2.5";

		public const string ReleaseDate = "2026-12-31";

		public const string DeveloperName = "张怡";

		public const string ContactQQ = "402601741";

		public const string ContactEmail = "402601741@qq.com";

		public const string ContactWeChat = "zhangyidudandan";

		private readonly float _dpi;

		private readonly ThemePalette _theme;

		private readonly Icon _appIcon;

		private readonly Bitmap _wechatQrBmp;

		private readonly string _buildDateText;

		private readonly string _runtimeText;

		private Rectangle _closeRect;

		private Rectangle _btnOkRect;

		private Rectangle _btnCheckUpdateRect;

		private readonly Rectangle[] _contactRowRects = new Rectangle[3];

		private readonly Rectangle[] _copyBtnRects = new Rectangle[3];

		private readonly string[] _contactLabels = new string[3] { "QQ", "邮箱", "微信" };

		private readonly string[] _contactValues = new string[3] { ContactQQ, ContactEmail, ContactWeChat };

		private int _hoverId;

		private int _copiedIdx = -1;

		private System.Windows.Forms.Timer _copiedTimer;

		private bool _dragging;

		private Point _dragStartScreen;

		private Point _dragStartLoc;

		public AboutDialogForm(ThemePalette theme)
		{
			_theme = theme ?? ThemePalette.All[0];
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

			try
			{
				System.Reflection.Assembly asm = System.Reflection.Assembly.GetExecutingAssembly();
				string exePath = asm.Location;
				if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
				{
					_appIcon = Icon.ExtractAssociatedIcon(exePath);
				}
				using (Stream qrStream = asm.GetManifestResourceStream("ClashTunWidget.wechat_pay_qr.png"))
				{
					if (qrStream != null)
					{
						using (Image tmpImg = Image.FromStream(qrStream))
						{
							_wechatQrBmp = new Bitmap(tmpImg);
						}
					}
				}
			}
			catch
			{
			}
			_buildDateText = ReleaseDate;
			_runtimeText = (Environment.Is64BitProcess ? "64位" : "32位") + " · .NET " + Environment.Version.Major + "." + Environment.Version.Minor;

			FormBorderStyle = FormBorderStyle.None;
			StartPosition = FormStartPosition.CenterScreen;
			Size = new Size(S(396f), S(484f));
			TopMost = true;
			ShowInTaskbar = false;
			DoubleBuffered = true;
			KeyPreview = true;
			BackColor = _theme.CardBottom;

			_closeRect = new Rectangle(Width - S(36f), S(12f), S(24f), S(24f));
			_btnOkRect = new Rectangle(Width - S(94f), Height - S(42f), S(76f), S(28f));
			_btnCheckUpdateRect = new Rectangle(_btnOkRect.Left - S(86f), Height - S(42f), S(78f), S(28f));

			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, Width, Height), S(14f)))
			{
				Region = new Region(path);
			}
		}

		private int S(float v)
		{
			return (int)Math.Round(v * _dpi);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Return)
			{
				Close();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			int hit = HitTest(e.Location);
			if (hit != 0)
			{
				return;
			}
			_dragging = true;
			_dragStartScreen = Cursor.Position;
			_dragStartLoc = Location;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				Point cur = Cursor.Position;
				Location = new Point(_dragStartLoc.X + (cur.X - _dragStartScreen.X), _dragStartLoc.Y + (cur.Y - _dragStartScreen.Y));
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
			if (_dragging)
			{
				_dragging = false;
				return;
			}
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			int hit = HitTest(e.Location);
			if (hit == 1 || hit == 2)
			{
				Close();
			}
			else if (hit == 3)
			{
				Close();
				AutoUpdateController.CheckForUpdatesAsync(null, true);
			}
			else if (hit >= 10 && hit < 13)
			{
				CopyContact(hit - 10);
			}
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
			if (_btnCheckUpdateRect.Contains(pt))
			{
				return 3;
			}
			for (int i = 0; i < 3; i++)
			{
				if (_copyBtnRects[i].Contains(pt) || _contactRowRects[i].Contains(pt))
				{
					return 10 + i;
				}
			}
			return 0;
		}

		private void CopyContact(int idx)
		{
			if (idx < 0 || idx >= _contactValues.Length)
			{
				return;
			}
			string label = _contactLabels[idx];
			string value = _contactValues[idx];
			bool ok = false;
			for (int i = 0; i < 3; i++)
			{
				try
				{
					Clipboard.SetText(value);
					ok = true;
					break;
				}
				catch
				{
					System.Threading.Thread.Sleep(20);
				}
			}
			if (ok)
			{
				_copiedIdx = idx;
				Invalidate();
				DesktopTools.ShowToast("已复制 " + label + "：" + value, Color.FromArgb(34, 197, 94));
				if (_copiedTimer == null)
				{
					_copiedTimer = new System.Windows.Forms.Timer();
					_copiedTimer.Interval = 1400;
					_copiedTimer.Tick += delegate
					{
						_copiedTimer.Stop();
						_copiedIdx = -1;
						if (!IsDisposed)
						{
							Invalidate();
						}
					};
				}
				_copiedTimer.Stop();
				_copiedTimer.Start();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

			bool isLight = _theme.IsLight;
			Color bgTop = _theme.CardTop;
			Color bgBottom = _theme.CardBottom;
			Color textPrimary = _theme.TextPrimary;
			Color textSecondary = _theme.TextSecondary;
			Color textMuted = _theme.TextMuted;
			Color accent = _theme.Accent;
			Color accentBright = _theme.AccentBright;
			Color divider = _theme.Divider;

			using (LinearGradientBrush bgBrush = new LinearGradientBrush(ClientRectangle, bgTop, bgBottom, LinearGradientMode.Vertical))
			{
				g.FillRectangle(bgBrush, ClientRectangle);
			}

			// Subtle top accent glow bar
			RectangleF topGlowRect = new RectangleF(0f, 0f, Width, S(3f));
			using (LinearGradientBrush glowBrush = new LinearGradientBrush(topGlowRect, accent, accentBright, LinearGradientMode.Horizontal))
			{
				g.FillRectangle(glowBrush, topGlowRect);
			}

			// Outer border
			using (GraphicsPath borderPath = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), S(14f)))
			using (Pen borderPen = new Pen(_theme.CardBorder, Math.Max(1f, 1.1f * _dpi)))
			{
				g.DrawPath(borderPen, borderPath);
			}

			// Close button
			if (_hoverId == 1)
			{
				using (SolidBrush cb = new SolidBrush(Color.FromArgb(42, 239, 68, 68)))
				{
					g.FillEllipse(cb, _closeRect);
				}
			}
			using (Font closeFont = new Font("Microsoft YaHei UI", 14f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush closeBrush = new SolidBrush((_hoverId == 1) ? Color.FromArgb(248, 113, 113) : textMuted))
			{
				g.DrawString("×", closeFont, closeBrush, _closeRect, GdiCache.SfCenter);
			}

			// Hero section: App Icon + Title + Version pill + Subtitle
			int padX = S(18f);
			int heroY = S(20f);
			int iconBox = S(48f);
			RectangleF iconBgRect = new RectangleF(padX, heroY, iconBox, iconBox);
			using (GraphicsPath ip = DesktopTools.CreateRoundedRect(iconBgRect, S(12f)))
			using (LinearGradientBrush ib = new LinearGradientBrush(iconBgRect,
				Color.FromArgb(isLight ? 32 : 52, accent),
				Color.FromArgb(isLight ? 24 : 42, accentBright),
				LinearGradientMode.ForwardDiagonal))
			using (Pen ipen = new Pen(Color.FromArgb(90, accentBright), 1f))
			{
				g.FillPath(ib, ip);
				g.DrawPath(ipen, ip);
			}
			if (_appIcon != null)
			{
				int padIc = S(7f);
				g.DrawIcon(_appIcon, new Rectangle(padX + padIc, heroY + padIc, iconBox - padIc * 2, iconBox - padIc * 2));
			}

			int infoLeft = padX + iconBox + S(13f);
			using (Font titleFont = new Font("Microsoft YaHei UI", 16f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush titleBrush = new SolidBrush(textPrimary))
			{
				g.DrawString(AppName, titleFont, titleBrush, infoLeft, heroY + S(2f));
				float tw = g.MeasureString(AppName, titleFont).Width;

				// Version badge
				using (Font verFont = new Font("Consolas", 10.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					float vw = g.MeasureString(AppVersion, verFont).Width + S(10f);
					RectangleF verRect = new RectangleF(infoLeft + tw + S(5f), heroY + S(5f), vw, S(18f));
					using (GraphicsPath vp = DesktopTools.CreateRoundedRect(verRect, S(9f)))
					using (LinearGradientBrush vb = new LinearGradientBrush(verRect, accent, accentBright, LinearGradientMode.Horizontal))
					{
						g.FillPath(vb, vp);
						g.DrawString(AppVersion, verFont, Brushes.White, verRect, GdiCache.SfCenter);
					}
				}
			}

			using (Font subFont = new Font("Microsoft YaHei UI", 10.5f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
			using (SolidBrush subBrush = new SolidBrush(textMuted))
			{
				g.DrawString(AppSubName, subFont, subBrush, infoLeft, heroY + S(27f));
			}

			// Section 1: Meta Info Card (Developer / Version / Date / Runtime)
			int cardW = Width - padX * 2;
			int metaY = heroY + iconBox + S(16f);
			int metaH = S(68f);
			RectangleF metaRect = new RectangleF(padX, metaY, cardW, metaH);
			Color cardBg = isLight ? Color.FromArgb(14, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255);
			using (GraphicsPath mp = DesktopTools.CreateRoundedRect(metaRect, S(10f)))
			using (SolidBrush mb = new SolidBrush(cardBg))
			using (Pen mpen = new Pen(divider, 1f))
			{
				g.FillPath(mb, mp);
				g.DrawPath(mpen, mp);
			}

			// Subtle center dividers inside 2x2 meta grid
			float midX = metaRect.X + metaRect.Width * 0.5f;
			float midY = metaRect.Y + metaRect.Height * 0.5f;
			using (Pen gridPen = new Pen(divider, 1f))
			{
				g.DrawLine(gridPen, metaRect.X + S(10f), midY, metaRect.Right - S(10f), midY);
				g.DrawLine(gridPen, midX, metaRect.Y + S(8f), midX, metaRect.Bottom - S(8f));
			}

			DrawMetaCell(g, new RectangleF(metaRect.X, metaRect.Y, metaRect.Width * 0.5f, metaRect.Height * 0.5f), "开发者", DeveloperName, textMuted, textPrimary);
			DrawMetaCell(g, new RectangleF(midX, metaRect.Y, metaRect.Width * 0.5f, metaRect.Height * 0.5f), "版本号", AppVersion, textMuted, accentBright);
			DrawMetaCell(g, new RectangleF(metaRect.X, midY, metaRect.Width * 0.5f, metaRect.Height * 0.5f), "更新日期", _buildDateText, textMuted, textSecondary);
			DrawMetaCell(g, new RectangleF(midX, midY, metaRect.Width * 0.5f, metaRect.Height * 0.5f), "运行环境", _runtimeText, textMuted, textSecondary);

			// Section 2: Contact Info Header + 3 Copyable Rows (QQ / Email / WeChat)
			int sec2Y = metaY + metaH + S(14f);
			using (Font secFont = new Font("Microsoft YaHei UI", 10.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush secBrush = new SolidBrush(textMuted))
			{
				g.DrawString("联系方式（点击即可复制）", secFont, secBrush, padX + S(2f), sec2Y);
			}

			int rowY = sec2Y + S(21f);
			int rowH = S(34f);
			int rowGap = S(7f);
			Color[] badgeColors = new Color[3]
			{
				Color.FromArgb(14, 165, 233), // QQ - Sky Blue
				Color.FromArgb(245, 158, 11), // Email - Amber
				Color.FromArgb(34, 197, 94)   // WeChat - Emerald
			};

			for (int i = 0; i < 3; i++)
			{
				Rectangle rr = new Rectangle(padX, rowY + i * (rowH + rowGap), cardW, rowH);
				_contactRowRects[i] = rr;
				bool isHover = _hoverId == (10 + i);
				bool isCopied = _copiedIdx == i;
				Color bc = badgeColors[i];

				Color rBg = isCopied
					? Color.FromArgb(isLight ? 28 : 42, 34, 197, 94)
					: (isHover
						? (isLight ? Color.FromArgb(22, 15, 23, 42) : Color.FromArgb(32, 255, 255, 255))
						: cardBg);
				Color rBorder = isCopied
					? Color.FromArgb(170, 34, 197, 94)
					: (isHover ? Color.FromArgb(150, bc) : divider);

				using (GraphicsPath rp = DesktopTools.CreateRoundedRect(rr, S(8f)))
				using (SolidBrush rb = new SolidBrush(rBg))
				using (Pen rpen = new Pen(rBorder, 1f))
				{
					g.FillPath(rb, rp);
					g.DrawPath(rpen, rp);
				}

				// Colored mini tag on left
				int tagW = S(42f);
				int tagH = S(20f);
				RectangleF tagRect = new RectangleF(rr.X + S(8f), rr.Y + (rr.Height - tagH) * 0.5f, tagW, tagH);
				using (GraphicsPath tp = DesktopTools.CreateRoundedRect(tagRect, S(5f)))
				using (SolidBrush tb = new SolidBrush(Color.FromArgb(isLight ? 28 : 46, bc)))
				using (Font tf = new Font("Microsoft YaHei UI", 10f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
				using (SolidBrush tfg = new SolidBrush(isLight ? DarkenColor(bc) : bc))
				{
					g.FillPath(tb, tp);
					g.DrawString(_contactLabels[i], tf, tfg, tagRect, GdiCache.SfCenter);
				}

				// Copy button on right
				int copyW = S(46f);
				int copyH = S(22f);
				Rectangle copyRect = new Rectangle(rr.Right - S(8f) - copyW, rr.Y + (rr.Height - copyH) / 2, copyW, copyH);
				_copyBtnRects[i] = copyRect;
				Color copyBg = isCopied
					? Color.FromArgb(200, 34, 197, 94)
					: (isHover
						? Color.FromArgb(isLight ? 200 : 210, bc)
						: (isLight ? Color.FromArgb(18, 15, 23, 42) : Color.FromArgb(26, 255, 255, 255)));
				Color copyFg = (isCopied || isHover) ? Color.White : textSecondary;
				using (GraphicsPath cp = DesktopTools.CreateRoundedRect(copyRect, S(5.5f)))
				using (SolidBrush cb = new SolidBrush(copyBg))
				using (Font cf = new Font("Microsoft YaHei UI", 9.8f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
				using (SolidBrush cfg = new SolidBrush(copyFg))
				{
					g.FillPath(cb, cp);
					g.DrawString(isCopied ? "已复制" : "复制", cf, cfg, copyRect, GdiCache.SfCenter);
				}

				// Contact value
				float valX = tagRect.Right + S(10f);
				float valW = Math.Max(S(40f), copyRect.Left - valX - S(8f));
				using (Font valFont = new Font("Consolas", 11.8f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
				using (SolidBrush valBrush = new SolidBrush(textPrimary))
				{
					g.DrawString(_contactValues[i], valFont, valBrush, new RectangleF(valX, rr.Y, valW, rr.Height), GdiCache.SfLeftEllipsis);
				}
			}

			// Section 3: WeChat Donation Card
			int donateY = rowY + 3 * rowH + 2 * rowGap + S(12f);
			int donateH = S(114f);
			RectangleF donateRect = new RectangleF(padX, donateY, cardW, donateH);
			Color donateStart = isLight ? Color.FromArgb(20, 16, 185, 129) : Color.FromArgb(30, 16, 185, 129);
			Color donateEnd = isLight ? Color.FromArgb(16, 245, 158, 11) : Color.FromArgb(24, 245, 158, 11);
			Color donateBorder = isLight ? Color.FromArgb(95, 16, 185, 129) : Color.FromArgb(105, 52, 211, 153);
			using (GraphicsPath dp = DesktopTools.CreateRoundedRect(donateRect, S(10f)))
			using (LinearGradientBrush db = new LinearGradientBrush(donateRect, donateStart, donateEnd, LinearGradientMode.Horizontal))
			using (Pen dpen = new Pen(donateBorder, 1f))
			{
				g.FillPath(db, dp);
				g.DrawPath(dpen, dp);
			}

			// White rounded QR frame on left (ensures instant scan on dark themes)
			int qrFrameSz = S(96f);
			RectangleF qrFrameRect = new RectangleF(donateRect.X + S(10f), donateRect.Y + (donateRect.Height - qrFrameSz) * 0.5f, qrFrameSz, qrFrameSz);
			using (GraphicsPath qp = DesktopTools.CreateRoundedRect(qrFrameRect, S(8f)))
			using (SolidBrush qb = new SolidBrush(Color.White))
			using (Pen qpen = new Pen(Color.FromArgb(isLight ? 40 : 60, 15, 23, 42), 1f))
			{
				g.FillPath(qb, qp);
				g.DrawPath(qpen, qp);
			}
			if (_wechatQrBmp != null)
			{
				int qrPad = S(4f);
				RectangleF qrDrawRect = new RectangleF(qrFrameRect.X + qrPad, qrFrameRect.Y + qrPad, qrFrameRect.Width - qrPad * 2, qrFrameRect.Height - qrPad * 2);
				InterpolationMode oldMode = g.InterpolationMode;
				g.InterpolationMode = InterpolationMode.HighQualityBicubic;
				g.DrawImage(_wechatQrBmp, qrDrawRect);
				g.InterpolationMode = oldMode;
			}

			// Right side donation message
			float dTextX = qrFrameRect.Right + S(12f);
			float dTextW = Math.Max(S(60f), donateRect.Right - dTextX - S(10f));
			float dTopY = donateRect.Y + S(12f);

			// Small WeChat green badge + Title
			float wBadgeW = S(48f);
			float wBadgeH = S(17f);
			RectangleF wBadgeRect = new RectangleF(dTextX, dTopY + S(1f), wBadgeW, wBadgeH);
			using (GraphicsPath wbp = DesktopTools.CreateRoundedRect(wBadgeRect, S(4.5f)))
			using (SolidBrush wbb = new SolidBrush(Color.FromArgb(210, 7, 193, 96)))
			using (Font wbf = new Font("Microsoft YaHei UI", 9.2f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				g.FillPath(wbb, wbp);
				g.DrawString("微信赞赏", wbf, Brushes.White, wBadgeRect, GdiCache.SfCenter);
			}

			using (Font dTitleFont = new Font("Microsoft YaHei UI", 12.2f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush dTitleBrush = new SolidBrush(textPrimary))
			{
				g.DrawString("请作者喝杯咖啡", dTitleFont, dTitleBrush,
					new RectangleF(wBadgeRect.Right + S(6f), dTopY, Math.Max(S(40f), dTextW - wBadgeW - S(6f)), S(20f)), GdiCache.SfLeftEllipsis);
			}

			using (Font dBodyFont = new Font("Microsoft YaHei UI", 10.2f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
			using (SolidBrush dBodyBrush = new SolidBrush(textSecondary))
			{
				string donateMsg = "个人业余独立开发维护不易，如果这款小工具帮到了你，欢迎微信扫码打赏支持，感谢鼓励！";
				g.DrawString(donateMsg, dBodyFont, dBodyBrush,
					new RectangleF(dTextX, dTopY + S(24f), dTextW, S(48f)));
			}

			using (Font dSubFont = new Font("Microsoft YaHei UI", 9.3f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush dSubBrush = new SolidBrush(isLight ? Color.FromArgb(5, 150, 105) : Color.FromArgb(52, 211, 153)))
			{
				g.DrawString("微信扫一扫 · 金额随意 · 永不强制", dSubFont, dSubBrush,
					new RectangleF(dTextX, donateRect.Bottom - S(22f), dTextW, S(16f)), GdiCache.SfLeftEllipsis);
			}

			// Footer line + Check Update + Close button
			using (Font footFont = new Font("Microsoft YaHei UI", 10f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
			using (SolidBrush footBrush = new SolidBrush(textMuted))
			{
				g.DrawString("© 2026 " + DeveloperName, footFont, footBrush,
					new RectangleF(padX + S(2f), _btnOkRect.Y, _btnCheckUpdateRect.Left - padX - S(8f), _btnOkRect.Height), GdiCache.SfLeftEllipsis);
			}

			using (GraphicsPath cup = DesktopTools.CreateRoundedRect(_btnCheckUpdateRect, S(7f)))
			using (SolidBrush cub = new SolidBrush((_hoverId == 3) ? (isLight ? Color.FromArgb(24, 15, 23, 42) : Color.FromArgb(38, 255, 255, 255)) : cardBg))
			using (Pen cupen = new Pen((_hoverId == 3) ? accentBright : divider, 1f))
			using (Font cuFont = new Font("Microsoft YaHei UI", 10.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush cuFg = new SolidBrush((_hoverId == 3) ? textPrimary : textSecondary))
			{
				g.FillPath(cub, cup);
				g.DrawPath(cupen, cup);
				g.DrawString("检查更新", cuFont, cuFg, _btnCheckUpdateRect, GdiCache.SfCenter);
			}

			using (GraphicsPath okp = DesktopTools.CreateRoundedRect(_btnOkRect, S(7f)))
			using (LinearGradientBrush okb = new LinearGradientBrush(_btnOkRect,
				(_hoverId == 2) ? accentBright : accent,
				(_hoverId == 2) ? accent : accentBright,
				LinearGradientMode.Horizontal))
			using (Font okFont = new Font("Microsoft YaHei UI", 11f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				g.FillPath(okb, okp);
				g.DrawString("确定", okFont, Brushes.White, _btnOkRect, GdiCache.SfCenter);
			}
		}

		private void DrawMetaCell(Graphics g, RectangleF cell, string label, string value, Color labelCol, Color valCol)
		{
			int padL = S(10f);
			int padR = S(10f);
			using (Font lf = new Font("Microsoft YaHei UI", 10.2f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
			using (Font vf = new Font("Microsoft YaHei UI", 10.8f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush lb = new SolidBrush(labelCol))
			using (SolidBrush vb = new SolidBrush(valCol))
			{
				float lw = g.MeasureString(label, lf).Width + S(4f);
				g.DrawString(label, lf, lb, new RectangleF(cell.X + padL, cell.Y, lw, cell.Height), GdiCache.SfLeftCenter);
				g.DrawString(value, vf, vb, new RectangleF(cell.X + padL + lw, cell.Y, Math.Max(S(20f), cell.Width - padL - padR - lw), cell.Height), GdiCache.SfRightCenter);
			}
		}

		private static Color DarkenColor(Color c)
		{
			return Color.FromArgb(c.A, Math.Max(0, (int)(c.R * 0.72)), Math.Max(0, (int)(c.G * 0.72)), Math.Max(0, (int)(c.B * 0.72)));
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (_copiedTimer != null)
				{
					try
					{
						_copiedTimer.Stop();
						_copiedTimer.Dispose();
					}
					catch
					{
					}
					_copiedTimer = null;
				}
				if (_appIcon != null)
				{
					try
					{
						_appIcon.Dispose();
					}
					catch
					{
					}
				}
				if (_wechatQrBmp != null)
				{
					try
					{
						_wechatQrBmp.Dispose();
					}
					catch
					{
					}
				}
			}
			base.Dispose(disposing);
		}
	}
}
