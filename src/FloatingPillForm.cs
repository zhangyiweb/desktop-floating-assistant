using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class FloatingPillForm : Form
	{
		private const int PadX = 8;

		private const int PadTop = 6;

		private const int PadBottom = 10;

		private const int SingleHeaderH = 40;

		private const int CompactHeaderH = 62;

		private const int CompactHeaderBreakpoint = 326;

		private const int WinPadX = 8;

		private const int WinPadY = 7;

		private const int WinBtnH = 27;

		private const int WinGapX = 6;

		private const int WinGapY = 5;

		private const int WeiboPanelH = 238;

		private const int WeiboHeaderH = 28;

		private const int WeiboRowH = 25;

		private const int ResizeGrabMargin = 6;

		private readonly int _wmShowExisting;

		private readonly AppSettings _settings;

		private readonly MihomoClient _client = new MihomoClient();

		private readonly TaskbarMonitor _taskbar = new TaskbarMonitor();

		private readonly HardwareMonitor _hwMon = new HardwareMonitor();

		private float _scale = 1f;

		private int _cardW;

		private bool _panelAboveHeader = true;

		private PanelMode _panelMode = PanelMode.Windows;

		private List<WeiboHotItem> _weiboItems = new List<WeiboHotItem>();

		private bool _weiboLoading;

		private string _weiboError;

		private string _weiboUpdatedText = "";

		private float _weiboScrollY;

		private float _weiboScrollTarget;

		private int _hoverWeiboIdx = -1;

		private bool _hoverWeiboRefresh;

		private RectangleF _weiboRefreshRect = RectangleF.Empty;

		private RectangleF _weiboListClipRect = RectangleF.Empty;

		private RectangleF _weiboScrollTrackRect = RectangleF.Empty;

		private RectangleF _weiboScrollThumbRect = RectangleF.Empty;

		private bool _draggingWeiboScroll;

		private float _weiboScrollGrabY;

		private float _weiboScrollStartY;

		private int _sdHour = 23;

		private int _sdMinute;

		private bool _sdActive;

		private bool _sdWarnedOneMin;

		private DateTime _sdTargetTime = DateTime.MinValue;

		private readonly Dictionary<ShutdownHitId, RectangleF> _sdRects = new Dictionary<ShutdownHitId, RectangleF>();

		private ShutdownHitId _hoverSdId;

		private ShutdownHitId _downSdId;

		private int _sdEditField;

		private string _sdEditBuf = "";

		private bool _sdCaretVisible = true;

		private readonly System.Windows.Forms.Timer _caretTimer;

		private bool _hasClash;

		private bool _connected;

		private bool _tunEnabled;

		private bool _isToggling;

		private bool _isConfiguringSync;

		private bool _declinedSyncPrompt;

		private string _proxyMode = "rule";

		private long _upBytes;

		private long _downBytes;

		private long _sysUpBytes;

		private long _sysDownBytes;

		private bool _hasTraffic;

		private readonly object _sessionLock = new object();

		private bool _hasTotalBase;

		private long _lastUpTotal;

		private long _lastDownTotal;

		private long _sessionUpBytes;

		private long _sessionDownBytes;

		private int _cpuPct;

		private int _gpuPct;

		private int _ramPct;

		private double _ramUsedGb;

		private double _ramTotalGb;

		private List<TaskbarWindowInfo> _windows = new List<TaskbarWindowInfo>();

		private string _lastWindowSignature = "";

		private int _hoverWinIndex = -1;

		private int _hoverWinCloseIndex = -1;

		private IntPtr _contextWinHwnd = IntPtr.Zero;

		private float _switchPos;

		private float _switchTarget;

		private bool _hoverSwitch;

		private bool _hoverMonitor;

		private bool _hoverWeiboBtn;

		private bool _hoverShutdownBtn;

		private bool _hoverToggleBarBtn;

		private bool _hoverCard;

		private ResizeEdge _hoverResizeEdge;

		private bool _mouseDown;

		private bool _dragging;

		private bool _resizing;

		private bool _reorderingWin;

		private int _reorderWinIndex = -1;

		private PointF _reorderGrabOffset;

		private Point _reorderMouseClient;

		private ResizeEdge _activeResizeEdge;

		private bool _downOnSwitch;

		private bool _downOnMonitor;

		private bool _downOnWeiboBtn;

		private bool _downOnShutdownBtn;

		private bool _downOnToggleBar;

		private bool _downOnWeiboRefresh;

		private int _downWeiboIdx = -1;

		private int _downWinIndex = -1;

		private bool _downOnWinClose;

		private Point _dragStartScreen;

		private Point _formStartLocation;

		private int _resizeStartCardW;

		private int _resizeStartRight;

		private int _resizeStartBottom;

		private readonly System.Windows.Forms.Timer _animTimer;

		private readonly System.Windows.Forms.Timer _pollTimer;

		private readonly System.Windows.Forms.Timer _winTimer;

		private readonly System.Windows.Forms.Timer _sdTimer;

		private Thread _trafficThread;

		private Thread _hwThread;

		private volatile bool _stopping;

		private volatile bool _pollBusy;

		private NotifyIcon _trayIcon;

		private ContextMenuStrip _menu;

		private ToolStripMenuItem _miTunToggle;

		private ToolStripMenuItem _miModeParent;

		private ToolStripMenuItem _miSyncSetup;

		private ToolStripMenuItem _miSessionStats;

		private ToolStripMenuItem _miOpenVerge;

		private ToolStripMenuItem _miMonitorMode;

		private ToolStripMenuItem _miToggleWinBar;

		private ToolStripMenuItem _miModeRule;

		private ToolStripMenuItem _miModeGlobal;

		private ToolStripMenuItem _miModeDirect;

		private ToolStripMenuItem _miTopMost;

		private ToolStripMenuItem _miLock;

		private readonly Dictionary<string, ToolStripMenuItem> _themeMenuItems = new Dictionary<string, ToolStripMenuItem>();

		private readonly Dictionary<int, ToolStripMenuItem> _opacityMenuItems = new Dictionary<int, ToolStripMenuItem>();

		private ToolStripMenuItem _miBtnTun;

		private ToolStripMenuItem _miBtnWin;

		private ToolStripMenuItem _miBtnWeibo;

		private ToolStripMenuItem _miBtnShutdown;

		private ToolStripMenuItem _miAutoStart;

		private ToolStripMenuItem _miRunAsAdmin;

		private ToolStripMenuItem _miShowHide;

		private ContextMenuStrip _winMenu;

		private ToolStripMenuItem _miWinTitle;

		private ToolStripMenuItem _miWinOpen;

		private ToolStripMenuItem _miWinMin;

		private ToolStripMenuItem _miWinClose;

		private Icon _lastTrayIcon;

		private int _lastTrayState = -999;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 134742144;
				if (_settings == null || _settings.AlwaysOnTop)
				{
					createParams.ExStyle |= 8;
				}
				return createParams;
			}
		}

		protected override bool ShowWithoutActivation
		{
			get
			{
				return true;
			}
		}

		private bool IsTunActiveMode
		{
			get
			{
				if (_hasClash && _connected)
				{
					return _tunEnabled;
				}
				return false;
			}
		}

		private bool VisibleTunSwitch
		{
			get
			{
				if (_hasClash)
				{
					return _settings.ShowTunSwitch;
				}
				return false;
			}
		}

		private bool VisibleWinBtn
		{
			get
			{
				return _settings.ShowWindowsBtn;
			}
		}

		private bool VisibleWeiboBtn
		{
			get
			{
				return _settings.ShowWeiboBtn;
			}
		}

		private bool VisibleShutdownBtn
		{
			get
			{
				return _settings.ShowShutdownBtn;
			}
		}

		private bool IsCompactHeader
		{
			get
			{
				return false;
			}
		}

		private int CurrentHeaderH
		{
			get
			{
				if (!IsCompactHeader)
				{
					return 40;
				}
				return 62;
			}
		}

		private ThemePalette CurrentTheme
		{
			get
			{
				return ThemePalette.Get(_settings.ThemeId);
			}
		}

		public FloatingPillForm(int wmShowExisting)
		{
			_wmShowExisting = wmShowExisting;
			_settings = AppSettings.Load();
			_hasClash = VergeSyncHelper.DetectClashEnvironment();
			_cardW = _settings.CardWidth;
			_panelMode = ((_settings.ShowWindowBar && _settings.ShowWindowsBtn) ? PanelMode.Windows : PanelMode.None);
			InitDefaultShutdownTime();
			base.FormBorderStyle = FormBorderStyle.None;
			base.ShowInTaskbar = false;
			base.StartPosition = FormStartPosition.Manual;
			base.TopMost = _settings.AlwaysOnTop;
			Text = "桌面悬浮助手";
			UpdateScaleAndGeometry(false);
			RestoreOrPlaceDefaultPosition();
			BuildMenusAndTray();
			_animTimer = new System.Windows.Forms.Timer
			{
				Interval = 16
			};
			_animTimer.Tick += OnAnimTick;
			_pollTimer = new System.Windows.Forms.Timer
			{
				Interval = 2500
			};
			_pollTimer.Tick += delegate
			{
				PollStatusAsync();
			};
			_pollTimer.Start();
			_winTimer = new System.Windows.Forms.Timer
			{
				Interval = 700
			};
			_winTimer.Tick += delegate
			{
				RefreshTaskbarWindows(false);
			};
			_winTimer.Start();
			_sdTimer = new System.Windows.Forms.Timer
			{
				Interval = 1000
			};
			_sdTimer.Tick += OnShutdownTimerTick;
			_sdTimer.Start();
			_caretTimer = new System.Windows.Forms.Timer
			{
				Interval = 520
			};
			_caretTimer.Tick += delegate
			{
				if (_sdEditField != 0)
				{
					_sdCaretVisible = !_sdCaretVisible;
					RenderLayered();
				}
			};
			PollStatusAsync();
			_trafficThread = new Thread(TrafficWorker)
			{
				IsBackground = true,
				Name = "MihomoTrafficStream"
			};
			_trafficThread.Start();
			_hwThread = new Thread(HardwareWorker)
			{
				IsBackground = true,
				Name = "HardwareMonitorThread"
			};
			_hwThread.Start();
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == 33)
			{
				Point pt = PointToClient(Cursor.Position);
				ShutdownHitId shutdownHitId = HitTestShutdownControl(pt);
				if (_panelMode == PanelMode.Shutdown && !_sdActive && (shutdownHitId == ShutdownHitId.HourBox || shutdownHitId == ShutdownHitId.MinBox))
				{
					m.Result = (IntPtr)1;
				}
				else
				{
					m.Result = (IntPtr)3;
				}
			}
			else if (_wmShowExisting != 0 && m.Msg == _wmShowExisting)
			{
				ShowAndBringToFront();
			}
			else
			{
				base.WndProc(ref m);
			}
		}

		protected override void OnDeactivate(EventArgs e)
		{
			base.OnDeactivate(e);
			if (_sdEditField != 0)
			{
				CommitShutdownEdit(true);
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (_panelMode != PanelMode.Shutdown || _sdActive || _sdEditField == 0)
			{
				return;
			}
			if (e.KeyCode == Keys.Escape)
			{
				_sdEditBuf = "";
				StopShutdownEdit();
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Return)
			{
				CommitShutdownEdit(true);
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Back)
			{
				if (_sdEditBuf.Length > 0)
				{
					_sdEditBuf = _sdEditBuf.Substring(0, _sdEditBuf.Length - 1);
				}
				_sdCaretVisible = true;
				RenderLayered();
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Right || e.KeyCode == Keys.Left)
			{
				int field = ((_sdEditField != 1) ? 1 : 2);
				CommitShutdownEdit(false);
				BeginShutdownEdit(field);
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
			{
				CommitShutdownEdit(false);
				int num = ((e.KeyCode == Keys.Up) ? 1 : (-1));
				if (_sdEditField == 1)
				{
					_sdHour = (_sdHour + num + 24) % 24;
				}
				else
				{
					_sdMinute = (_sdMinute + num + 60) % 60;
				}
				_sdCaretVisible = true;
				RenderLayered();
				e.Handled = true;
			}
		}

		protected override void OnKeyPress(KeyPressEventArgs e)
		{
			base.OnKeyPress(e);
			if (_panelMode != PanelMode.Shutdown || _sdActive || _sdEditField == 0)
			{
				return;
			}
			if (e.KeyChar == ':' || e.KeyChar == '：')
			{
				CommitShutdownEdit(false);
				BeginShutdownEdit(2);
				e.Handled = true;
			}
			else
			{
				if (e.KeyChar < '0' || e.KeyChar > '9')
				{
					return;
				}
				_sdEditBuf += e.KeyChar;
				_sdCaretVisible = true;
				int result;
				int.TryParse(_sdEditBuf, out result);
				if (_sdEditField == 1)
				{
					if (_sdEditBuf.Length == 1)
					{
						_sdHour = result;
						if (result >= 3)
						{
							_sdEditBuf = "";
							BeginShutdownEdit(2);
						}
					}
					else
					{
						_sdHour = Math.Max(0, Math.Min(23, result));
						_sdEditBuf = "";
						BeginShutdownEdit(2);
					}
				}
				else if (_sdEditBuf.Length == 1)
				{
					_sdMinute = result;
					if (result >= 6)
					{
						_sdEditBuf = "";
						StopShutdownEdit();
					}
				}
				else
				{
					_sdMinute = Math.Max(0, Math.Min(59, result));
					_sdEditBuf = "";
					StopShutdownEdit();
				}
				RenderLayered();
				e.Handled = true;
			}
		}

		private void BeginShutdownEdit(int field)
		{
			_sdEditField = field;
			_sdEditBuf = "";
			_sdCaretVisible = true;
			_caretTimer.Start();
			NativeMethods.SetForegroundWindow(base.Handle);
			RenderLayered();
		}

		private void CommitShutdownEdit(bool stopEdit)
		{
			if (_sdEditField != 0 && !string.IsNullOrEmpty(_sdEditBuf))
			{
				int result;
				if (int.TryParse(_sdEditBuf, out result))
				{
					if (_sdEditField == 1)
					{
						_sdHour = Math.Max(0, Math.Min(23, result));
					}
					else
					{
						_sdMinute = Math.Max(0, Math.Min(59, result));
					}
				}
				_sdEditBuf = "";
			}
			if (stopEdit)
			{
				StopShutdownEdit();
			}
		}

		private void StopShutdownEdit()
		{
			_sdEditField = 0;
			_sdEditBuf = "";
			_caretTimer.Stop();
			RenderLayered();
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			UpdateDpiScale();
			RefreshTaskbarWindows(true);
			ClampToScreen();
			RenderLayered();
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			_stopping = true;
			_animTimer.Stop();
			_pollTimer.Stop();
			_winTimer.Stop();
			_sdTimer.Stop();
			_caretTimer.Stop();
			_taskbar.Dispose();
			_hwMon.Dispose();
			if (_trayIcon != null)
			{
				_trayIcon.Visible = false;
				_trayIcon.Dispose();
				_trayIcon = null;
			}
			if (_lastTrayIcon != null)
			{
				_lastTrayIcon.Dispose();
				_lastTrayIcon = null;
			}
			DesktopTools.DisposeAll();
			base.OnFormClosing(e);
		}

		private void UpdateDpiScale()
		{
			try
			{
				uint num = 0u;
				if (base.IsHandleCreated)
				{
					num = NativeMethods.GetDpiForWindow(base.Handle);
				}
				if (num == 0)
				{
					using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
					{
						num = (uint)Math.Round(graphics.DpiX);
					}
				}
				if (num >= 96)
				{
					_scale = (float)num / 96f;
				}
			}
			catch
			{
				_scale = 1f;
			}
		}

		private int S(float v)
		{
			return (int)Math.Round(v * _scale);
		}

		private float Sf(float v)
		{
			return v * _scale;
		}

		private int ComputeWindowColumns()
		{
			if (_windows.Count <= 1)
			{
				return 1;
			}
			float num = _cardW - 16;
			int val = Math.Max(1, (int)((num + 6f) / 174f));
			return Math.Max(1, Math.Min(val, _windows.Count));
		}

		private int GetActivePanelLogicalHeight()
		{
			if (_panelMode == PanelMode.None)
			{
				return 0;
			}
			if (_panelMode >= (PanelMode)4)
			{
				return DesktopTools.GetCustomPanelLogicalHeight((int)_panelMode, _cardW);
			}
			if (_panelMode == PanelMode.Weibo)
			{
				return 238;
			}
			if (_panelMode == PanelMode.Shutdown)
			{
				if (_sdActive)
				{
					if (_cardW >= 300)
					{
						return 76;
					}
					return 94;
				}
				if (_cardW < 340)
				{
					return 142;
				}
				if (_cardW < 380)
				{
					return 118;
				}
				return 96;
			}
			if (_windows.Count == 0)
			{
				return 41;
			}
			int num = ComputeWindowColumns();
			int num2 = (_windows.Count + num - 1) / num;
			return 14 + num2 * 27 + Math.Max(0, num2 - 1) * 5;
		}

		private void UpdatePanelDirection()
		{
			Rectangle workingArea = Screen.FromControl(this).WorkingArea;
			int currentHeaderH = CurrentHeaderH;
			int num = base.Top + (_panelAboveHeader ? (base.Height - S(10f + (float)currentHeaderH / 2f)) : S(6f + (float)currentHeaderH / 2f));
			_panelAboveHeader = num >= workingArea.Top + workingArea.Height / 2;
		}

		private void UpdateScaleAndGeometry(bool anchorHeader)
		{
			UpdateDpiScale();
			DesktopTools.EnsureCardWidth(ref _cardW, VisibleTunSwitch, VisibleWinBtn, VisibleWeiboBtn, VisibleShutdownBtn);
			int num = base.Height;
			int activePanelLogicalHeight = GetActivePanelLogicalHeight();
			int num2 = CurrentHeaderH + ((activePanelLogicalHeight > 0) ? (1 + activePanelLogicalHeight) : 0);
			int num3 = S(_cardW + 16);
			int num4 = S(num2 + 6 + 10);
			if (anchorHeader && num > 0 && num != num4 && _panelAboveHeader)
			{
				int num5 = base.Top - (num4 - num);
				base.Size = new Size(num3, num4);
				base.Location = new Point(base.Left, num5);
				ClampToScreen();
			}
			else if (base.Width != num3 || base.Height != num4)
			{
				base.Size = new Size(num3, num4);
				if (base.IsHandleCreated)
				{
					ClampToScreen();
				}
			}
		}

		private RectangleF GetCardRect()
		{
			int activePanelLogicalHeight = GetActivePanelLogicalHeight();
			int num = CurrentHeaderH + ((activePanelLogicalHeight > 0) ? (1 + activePanelLogicalHeight) : 0);
			return new RectangleF(Sf(8f), Sf(6f), Sf(_cardW), Sf(num));
		}

		private RectangleF GetHeaderRect()
		{
			RectangleF cardRect = GetCardRect();
			int activePanelLogicalHeight = GetActivePanelLogicalHeight();
			int currentHeaderH = CurrentHeaderH;
			if (activePanelLogicalHeight > 0 && _panelAboveHeader)
			{
				return new RectangleF(cardRect.X, cardRect.Bottom - Sf(currentHeaderH), cardRect.Width, Sf(currentHeaderH));
			}
			return new RectangleF(cardRect.X, cardRect.Y, cardRect.Width, Sf(currentHeaderH));
		}

		private RectangleF GetActivePanelRect()
		{
			int activePanelLogicalHeight = GetActivePanelLogicalHeight();
			if (activePanelLogicalHeight <= 0)
			{
				return RectangleF.Empty;
			}
			RectangleF cardRect = GetCardRect();
			if (_panelAboveHeader)
			{
				return new RectangleF(cardRect.X, cardRect.Y, cardRect.Width, Sf(activePanelLogicalHeight));
			}
			return new RectangleF(cardRect.X, cardRect.Y + Sf(CurrentHeaderH + 1), cardRect.Width, Sf(activePanelLogicalHeight));
		}

		private RectangleF GetSwitchHitRect()
		{
			if (!VisibleTunSwitch)
			{
				return RectangleF.Empty;
			}
			RectangleF headerRect = GetHeaderRect();
			float num = (IsCompactHeader ? Sf(34f) : headerRect.Height);
			return new RectangleF(headerRect.X + Sf(54f), headerRect.Y + (num - Sf(30f)) / 2f, Sf(46f), Sf(30f));
		}

		private void ComputeHeaderRightLayout(RectangleF hdr, float topRowH, out RectangleF winRect, out RectangleF weiboRect, out RectangleF sdRect, out float div3X, out bool hasAnyRightBtn)
		{
			winRect = RectangleF.Empty;
			weiboRect = RectangleF.Empty;
			sdRect = RectangleF.Empty;
			float btnY = hdr.Y + (topRowH - Sf(24f)) / 2f;
			float btnH = Sf(24f);
			float cursorX = hdr.Right - Sf(8f);
			float leftmostX = cursorX;
			hasAnyRightBtn = false;
			DesktopTools.LayoutExtraRightButtons(ref cursorX, btnY, btnH, _scale, ref leftmostX, ref hasAnyRightBtn);
			if (VisibleShutdownBtn)
			{
				float num = Sf(26f);
				sdRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = sdRect.X;
				cursorX = sdRect.X - Sf(4f);
				hasAnyRightBtn = true;
			}
			if (VisibleWeiboBtn)
			{
				float num2 = Sf(26f);
				weiboRect = new RectangleF(cursorX - num2, btnY, num2, btnH);
				leftmostX = weiboRect.X;
				cursorX = weiboRect.X - Sf(4f);
				hasAnyRightBtn = true;
			}
			if (VisibleWinBtn)
			{
				float num3 = Sf(41f);
				winRect = new RectangleF(cursorX - num3, btnY, num3, btnH);
				leftmostX = winRect.X;
				hasAnyRightBtn = true;
			}
			div3X = (hasAnyRightBtn ? (leftmostX - Sf(7f)) : (hdr.Right - Sf(6f)));
			DesktopTools.RecordBuiltinButtonRects(winRect, weiboRect, sdRect);
		}

		private RectangleF GetShutdownBtnHitRect()
		{
			if (!VisibleShutdownBtn)
			{
				return RectangleF.Empty;
			}
			RectangleF headerRect = GetHeaderRect();
			float topRowH = (IsCompactHeader ? Sf(34f) : headerRect.Height);
			RectangleF winRect;
			RectangleF weiboRect;
			RectangleF sdRect;
			float div3X;
			bool hasAnyRightBtn;
			ComputeHeaderRightLayout(headerRect, topRowH, out winRect, out weiboRect, out sdRect, out div3X, out hasAnyRightBtn);
			return RectangleF.Inflate(sdRect, Sf(2f), Sf(2f));
		}

		private RectangleF GetWeiboBtnHitRect()
		{
			if (!VisibleWeiboBtn)
			{
				return RectangleF.Empty;
			}
			RectangleF headerRect = GetHeaderRect();
			float topRowH = (IsCompactHeader ? Sf(34f) : headerRect.Height);
			RectangleF winRect;
			RectangleF weiboRect;
			RectangleF sdRect;
			float div3X;
			bool hasAnyRightBtn;
			ComputeHeaderRightLayout(headerRect, topRowH, out winRect, out weiboRect, out sdRect, out div3X, out hasAnyRightBtn);
			return RectangleF.Inflate(weiboRect, Sf(2f), Sf(2f));
		}

		private RectangleF GetToggleBarHitRect()
		{
			if (!VisibleWinBtn)
			{
				return RectangleF.Empty;
			}
			RectangleF headerRect = GetHeaderRect();
			float topRowH = (IsCompactHeader ? Sf(34f) : headerRect.Height);
			RectangleF winRect;
			RectangleF weiboRect;
			RectangleF sdRect;
			float div3X;
			bool hasAnyRightBtn;
			ComputeHeaderRightLayout(headerRect, topRowH, out winRect, out weiboRect, out sdRect, out div3X, out hasAnyRightBtn);
			return RectangleF.Inflate(winRect, Sf(1.5f), Sf(2f));
		}

		private RectangleF GetMonitorHitRect()
		{
			RectangleF headerRect = GetHeaderRect();
			if (IsCompactHeader)
			{
				float num = Sf(34f);
				return new RectangleF(headerRect.X + Sf(6f), headerRect.Y + num, headerRect.Width - Sf(12f), headerRect.Height - num - Sf(3f));
			}
			RectangleF winRect;
			RectangleF weiboRect;
			RectangleF sdRect;
			float div3X;
			bool hasAnyRightBtn;
			ComputeHeaderRightLayout(headerRect, headerRect.Height, out winRect, out weiboRect, out sdRect, out div3X, out hasAnyRightBtn);
			float num2 = (VisibleTunSwitch ? (headerRect.X + Sf(106f)) : (headerRect.X + Sf(8f)));
			float num3 = div3X - Sf(2f);
			if (num3 <= num2 + Sf(10f))
			{
				return RectangleF.Empty;
			}
			return new RectangleF(num2, headerRect.Y + Sf(3f), num3 - num2, headerRect.Height - Sf(6f));
		}

		private ResizeEdge HitTestResizeEdge(Point pt)
		{
			if (_settings.Locked)
			{
				return ResizeEdge.None;
			}
			RectangleF cardRect = GetCardRect();
			float num = Sf(6f);
			float num2 = Sf(3.5f);
			if ((float)pt.X < cardRect.Left - num2 || (float)pt.X > cardRect.Right + num2 || (float)pt.Y < cardRect.Top - num2 || (float)pt.Y > cardRect.Bottom + num2)
			{
				return ResizeEdge.None;
			}
			if ((float)pt.X <= cardRect.Left + num)
			{
				return ResizeEdge.Left;
			}
			if ((float)pt.X >= cardRect.Right - num)
			{
				return ResizeEdge.Right;
			}
			return ResizeEdge.None;
		}

		private static Cursor CursorForResizeEdge(ResizeEdge edge)
		{
			bool flag = (edge & ResizeEdge.Left) != 0;
			bool flag2 = (edge & ResizeEdge.Right) != 0;
			bool flag3 = (edge & ResizeEdge.Top) != 0;
			bool flag4 = (edge & ResizeEdge.Bottom) != 0;
			if ((flag && flag3) || (flag2 && flag4))
			{
				return Cursors.SizeNWSE;
			}
			if ((flag2 && flag3) || (flag && flag4))
			{
				return Cursors.SizeNESW;
			}
			if (flag || flag2)
			{
				return Cursors.SizeWE;
			}
			if (flag3 || flag4)
			{
				return Cursors.SizeNS;
			}
			return Cursors.Default;
		}

		private void LayoutWindowButtonRects()
		{
			if (_panelMode == PanelMode.Shutdown)
			{
				LayoutShutdownPanelRects();
			}
			else if (_panelMode == PanelMode.Weibo)
			{
				LayoutWeiboPanelRects();
			}
			else
			{
				if (_panelMode != PanelMode.Windows)
				{
					return;
				}
				RectangleF activePanelRect = GetActivePanelRect();
				if (!activePanelRect.IsEmpty && _windows.Count != 0)
				{
					int num = ComputeWindowColumns();
					float num2 = activePanelRect.X + Sf(8f);
					float num3 = activePanelRect.Y + Sf(7f);
					float num4 = activePanelRect.Width - Sf(16f);
					float num5 = ((num == 1) ? num4 : ((num4 - (float)(num - 1) * Sf(6f)) / (float)num));
					float num6 = Sf(27f);
					for (int i = 0; i < _windows.Count; i++)
					{
						int num7 = i / num;
						int num8 = i % num;
						float num9 = num2 + (float)num8 * (num5 + Sf(6f));
						float num10 = num3 + (float)num7 * (num6 + Sf(5f));
						RectangleF hitRect = new RectangleF(num9, num10, num5, num6);
						_windows[i].HitRect = hitRect;
						float num11 = Sf(16f);
						_windows[i].CloseRect = new RectangleF(hitRect.Right - num11 - Sf(3.5f), hitRect.Y + (hitRect.Height - num11) / 2f, num11, num11);
					}
				}
			}
		}

		private float WeiboViewportLogicalH()
		{
			return Math.Max(20f, 201f);
		}

		private float WeiboMaxScrollY()
		{
			float num = (float)_weiboItems.Count * 25f;
			return Math.Max(0f, num - WeiboViewportLogicalH());
		}

		private void LayoutWeiboPanelRects()
		{
			RectangleF activePanelRect = GetActivePanelRect();
			if (activePanelRect.IsEmpty)
			{
				return;
			}
			float num = Sf(10f);
			_weiboRefreshRect = new RectangleF(activePanelRect.Right - num - Sf(44f), activePanelRect.Y + Sf(5f), Sf(44f), Sf(19f));
			float num2 = WeiboViewportLogicalH();
			float num3 = WeiboMaxScrollY();
			if (num3 <= 0f)
			{
				_weiboScrollY = 0f;
				_weiboScrollTarget = 0f;
			}
			else
			{
				if (_weiboScrollTarget < 0f)
				{
					_weiboScrollTarget = 0f;
				}
				if (_weiboScrollTarget > num3)
				{
					_weiboScrollTarget = num3;
				}
			}
			float num4 = activePanelRect.Y + Sf(31f);
			float num5 = Math.Max(Sf(20f), activePanelRect.Bottom - num4 - Sf(6f));
			bool flag = num3 > 0.5f;
			float num6 = (flag ? Sf(10f) : 0f);
			_weiboListClipRect = new RectangleF(activePanelRect.X + num, num4, Math.Max(Sf(20f), activePanelRect.Width - num * 2f - num6), num5);
			if (flag)
			{
				float val = (float)_weiboItems.Count * 25f;
				_weiboScrollTrackRect = new RectangleF(activePanelRect.Right - Sf(11f), num4 + Sf(2f), Sf(6f), Math.Max(Sf(20f), num5 - Sf(4f)));
				float num7 = Math.Max(Sf(22f), _weiboScrollTrackRect.Height * (num2 / Math.Max(1f, val)));
				float num8 = 0f;
				if (_weiboScrollY < 0f)
				{
					num8 = 0f - _weiboScrollY;
				}
				else if (_weiboScrollY > num3)
				{
					num8 = _weiboScrollY - num3;
				}
				float num9 = Math.Max(Sf(14f), num7 - Sf(num8 * 0.45f));
				float num10 = Math.Max(0f, Math.Min(num3, _weiboScrollY));
				float num11 = num10 / Math.Max(1f, num3);
				float num12 = _weiboScrollTrackRect.Y + (_weiboScrollTrackRect.Height - num9) * num11;
				_weiboScrollThumbRect = new RectangleF(_weiboScrollTrackRect.X + Sf(1f), num12, Sf(4f), num9);
			}
			else
			{
				_weiboScrollTrackRect = RectangleF.Empty;
				_weiboScrollThumbRect = RectangleF.Empty;
			}
			float num13 = activePanelRect.Width - num * 2f - num6;
			float num14 = Sf(25f);
			for (int i = 0; i < _weiboItems.Count; i++)
			{
				float num15 = num4 + Sf((float)(i * 25) - _weiboScrollY);
				if (num15 + num14 <= num4 || num15 >= num4 + num5)
				{
					_weiboItems[i].HitRect = RectangleF.Empty;
				}
				else
				{
					_weiboItems[i].HitRect = new RectangleF(activePanelRect.X + num, num15, num13, num14 - Sf(2f));
				}
			}
		}

		private int HitTestWeiboItem(Point pt)
		{
			if (_panelMode != PanelMode.Weibo)
			{
				return -1;
			}
			if (_weiboListClipRect.IsEmpty || !_weiboListClipRect.Contains(pt))
			{
				return -1;
			}
			for (int i = 0; i < _weiboItems.Count; i++)
			{
				if (!_weiboItems[i].HitRect.IsEmpty && _weiboItems[i].HitRect.Contains(pt))
				{
					return i;
				}
			}
			return -1;
		}

		private void ToggleWeiboPanel()
		{
			if (_sdEditField != 0)
			{
				CommitShutdownEdit(true);
			}
			if (_panelMode == PanelMode.Weibo)
			{
				_panelMode = PanelMode.None;
			}
			else
			{
				_panelMode = PanelMode.Weibo;
				_weiboScrollY = 0f;
				_weiboScrollTarget = 0f;
				FetchWeiboHotAsync();
			}
			_settings.ShowWindowBar = _panelMode == PanelMode.Windows;
			_miToggleWinBar.Checked = _panelMode == PanelMode.Windows;
			UpdatePanelDirection();
			UpdateScaleAndGeometry(true);
			LayoutWindowButtonRects();
			SaveLayoutSettings();
			RenderLayered();
		}

		private void FetchWeiboHotAsync()
		{
			if (_weiboLoading)
			{
				return;
			}
			_weiboLoading = true;
			_weiboError = null;
			RenderLayered();
			ThreadPool.QueueUserWorkItem(delegate
			{
				string err;
				List<WeiboHotItem> items = WeiboClient.FetchHotSearch(out err);
				if (!_stopping && !base.IsDisposed)
				{
					BeginInvoke((Action)delegate
					{
						if (!_stopping && !base.IsDisposed)
						{
							_weiboLoading = false;
							if (items.Count > 0)
							{
								_weiboItems = items;
								_weiboError = null;
								_weiboScrollY = 0f;
								_weiboScrollTarget = 0f;
								_weiboUpdatedText = DateTime.Now.ToString("HH:mm") + " 更新";
							}
							else
							{
								_weiboError = (string.IsNullOrEmpty(err) ? "暂无热搜数据" : err);
							}
							LayoutWindowButtonRects();
							RenderLayered();
						}
					});
				}
			});
		}

		private void LayoutShutdownPanelRects()
		{
			_sdRects.Clear();
			RectangleF activePanelRect = GetActivePanelRect();
			if (activePanelRect.IsEmpty)
			{
				return;
			}
			float num = Sf(10f);
			float num2 = Sf(8f);
			if (_sdActive)
			{
				if (_cardW < 300)
				{
					float num3 = Math.Min(activePanelRect.Width - num * 2f, Sf(110f));
					float num4 = Sf(24f);
					_sdRects[ShutdownHitId.Cancel] = new RectangleF(activePanelRect.X + (activePanelRect.Width - num3) / 2f, activePanelRect.Bottom - num2 - num4, num3, num4);
					return;
				}
				float num5 = Sf(146f);
				float num6 = Sf(16f);
				float num7 = Sf(80f);
				float num8 = Sf(26f);
				float num9 = num5 + num6 + num7;
				float num10 = activePanelRect.X + (activePanelRect.Width - num9) / 2f;
				_sdRects[ShutdownHitId.Cancel] = new RectangleF(num10 + num5 + num6, activePanelRect.Y + Sf(36f), num7, num8);
				return;
			}
			ShutdownHitId[] array = new ShutdownHitId[5]
			{
				ShutdownHitId.Preset30m,
				ShutdownHitId.Preset1h,
				ShutdownHitId.Preset2h,
				ShutdownHitId.Preset4h,
				ShutdownHitId.Preset6h
			};
			float num11 = Sf(19f);
			float num12 = Sf(4f);
			bool flag = _cardW >= 380;
			float num13 = (flag ? Sf(41f) : Math.Min(Sf(44f), (activePanelRect.Width - num * 2f - num12 * 4f) / 5f));
			float num14 = num13 * 5f + num12 * 4f;
			float num15 = (flag ? (activePanelRect.Y + Sf(8f)) : (activePanelRect.Y + Sf(31f)));
			float num16 = (flag ? (activePanelRect.Right - num - num14) : (activePanelRect.X + (activePanelRect.Width - num14) / 2f));
			for (int i = 0; i < array.Length; i++)
			{
				_sdRects[array[i]] = new RectangleF(num16 + (float)i * (num13 + num12), num15, num13, num11);
			}
			float num17 = Sf(28f);
			float num18 = Sf(22f);
			float num19 = Sf(34f);
			float num20 = Sf(14f);
			float num21 = (num18 + num19 + num18) * 2f + num20;
			float num22 = (flag ? (activePanelRect.Y + Sf(36f)) : (activePanelRect.Y + Sf(58f)));
			if (_cardW < 340)
			{
				float num23 = activePanelRect.X + (activePanelRect.Width - num21) / 2f;
				_sdRects[ShutdownHitId.HourMinus] = new RectangleF(num23, num22, num18, num17);
				_sdRects[ShutdownHitId.HourBox] = new RectangleF(num23 + num18, num22, num19, num17);
				_sdRects[ShutdownHitId.HourPlus] = new RectangleF(num23 + num18 + num19, num22, num18, num17);
				float num24 = num23 + num18 * 2f + num19 + num20;
				_sdRects[ShutdownHitId.MinMinus] = new RectangleF(num24, num22, num18, num17);
				_sdRects[ShutdownHitId.MinBox] = new RectangleF(num24 + num18, num22, num19, num17);
				_sdRects[ShutdownHitId.MinPlus] = new RectangleF(num24 + num18 + num19, num22, num18, num17);
				float num25 = Math.Min(activePanelRect.Width - num * 2f, Sf(120f));
				float num26 = Sf(25f);
				_sdRects[ShutdownHitId.Confirm] = new RectangleF(activePanelRect.X + (activePanelRect.Width - num25) / 2f, activePanelRect.Bottom - Sf(8f) - num26, num25, num26);
			}
			else
			{
				float num27 = Sf(82f);
				float num28 = Sf(14f);
				float num29 = num21 + num28 + num27;
				float num30 = activePanelRect.X + (activePanelRect.Width - num29) / 2f;
				_sdRects[ShutdownHitId.HourMinus] = new RectangleF(num30, num22, num18, num17);
				_sdRects[ShutdownHitId.HourBox] = new RectangleF(num30 + num18, num22, num19, num17);
				_sdRects[ShutdownHitId.HourPlus] = new RectangleF(num30 + num18 + num19, num22, num18, num17);
				float num31 = num30 + num18 * 2f + num19 + num20;
				_sdRects[ShutdownHitId.MinMinus] = new RectangleF(num31, num22, num18, num17);
				_sdRects[ShutdownHitId.MinBox] = new RectangleF(num31 + num18, num22, num19, num17);
				_sdRects[ShutdownHitId.MinPlus] = new RectangleF(num31 + num18 + num19, num22, num18, num17);
				_sdRects[ShutdownHitId.Confirm] = new RectangleF(num30 + num21 + num28, num22, num27, num17);
			}
		}

		private ShutdownHitId HitTestShutdownControl(Point pt)
		{
			if (_panelMode != PanelMode.Shutdown)
			{
				return ShutdownHitId.None;
			}
			foreach (KeyValuePair<ShutdownHitId, RectangleF> sdRect in _sdRects)
			{
				if (sdRect.Value.Contains(pt))
				{
					return sdRect.Key;
				}
			}
			return ShutdownHitId.None;
		}

		private int HitTestWindowButton(Point pt)
		{
			if (_panelMode != PanelMode.Windows)
			{
				return -1;
			}
			for (int i = 0; i < _windows.Count; i++)
			{
				if (!_windows[i].HitRect.IsEmpty && _windows[i].HitRect.Contains(pt))
				{
					return i;
				}
			}
			return -1;
		}

		private void InitDefaultShutdownTime()
		{
			DateTime dateTime = DateTime.Now.AddHours(1.0);
			_sdHour = dateTime.Hour;
			_sdMinute = dateTime.Minute;
		}

		private DateTime ComputePlannedShutdownTime()
		{
			DateTime now = DateTime.Now;
			DateTime dateTime = new DateTime(now.Year, now.Month, now.Day, _sdHour, _sdMinute, 0);
			if (dateTime <= now)
			{
				return dateTime.AddDays(1.0);
			}
			return dateTime;
		}

		private void SetShutdownPresetMinutes(int minutes)
		{
			DateTime dateTime = DateTime.Now.AddMinutes(minutes);
			_sdHour = dateTime.Hour;
			_sdMinute = dateTime.Minute;
			RenderLayered();
		}

		private void StartScheduledShutdown()
		{
			_sdTargetTime = ComputePlannedShutdownTime();
			_sdActive = true;
			_sdWarnedOneMin = false;
			UpdateScaleAndGeometry(true);
			LayoutWindowButtonRects();
			RenderLayered();
			string arg = ((_sdTargetTime.Date == DateTime.Today) ? "今天" : "明天");
			ShowBalloon("定时关机已启动", string.Format("电脑将在 {0} {1:00}:{2:00} 自动关机，随时可点 \u23fb 取消。", arg, _sdTargetTime.Hour, _sdTargetTime.Minute), ToolTipIcon.Info);
		}

		private void CancelScheduledShutdown()
		{
			_sdActive = false;
			_sdWarnedOneMin = false;
			try
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo("shutdown.exe", "/a");
				processStartInfo.CreateNoWindow = true;
				processStartInfo.UseShellExecute = false;
				Process.Start(processStartInfo);
			}
			catch
			{
			}
			UpdateScaleAndGeometry(true);
			LayoutWindowButtonRects();
			RenderLayered();
			ShowBalloon("已取消定时关机", "自动关机倒计时已停止。", ToolTipIcon.Info);
		}

		private void OnShutdownTimerTick(object sender, EventArgs e)
		{
			if (_stopping || base.IsDisposed)
			{
				return;
			}
			if (!_sdActive)
			{
				if (_panelMode == PanelMode.Shutdown)
				{
					RenderLayered();
				}
				return;
			}
			TimeSpan timeSpan = _sdTargetTime - DateTime.Now;
			if (timeSpan.TotalSeconds <= 0.0)
			{
				_sdActive = false;
				RenderLayered();
				try
				{
					ProcessStartInfo processStartInfo = new ProcessStartInfo("shutdown.exe", "/s /t 0");
					processStartInfo.CreateNoWindow = true;
					processStartInfo.UseShellExecute = false;
					Process.Start(processStartInfo);
					return;
				}
				catch (Exception ex)
				{
					ShowBalloon("执行关机失败", ex.Message, ToolTipIcon.Warning);
					return;
				}
			}
			if (!_sdWarnedOneMin && timeSpan.TotalSeconds <= 60.0)
			{
				_sdWarnedOneMin = true;
				ShowBalloon("即将自动关机", "电脑将在 1 分钟内自动关机，如需取消请点击悬浮助手的 \u23fb 按钮。", ToolTipIcon.Warning);
			}
			if (_panelMode == PanelMode.Shutdown)
			{
				RenderLayered();
			}
		}

		private void HandleShutdownControlClick(ShutdownHitId id)
		{
			switch (id)
			{
			case ShutdownHitId.HourBox:
				CommitShutdownEdit(false);
				BeginShutdownEdit(1);
				return;
			case ShutdownHitId.MinBox:
				CommitShutdownEdit(false);
				BeginShutdownEdit(2);
				return;
			}
			if (_sdEditField != 0)
			{
				CommitShutdownEdit(true);
			}
			switch (id)
			{
			case ShutdownHitId.Preset30m:
				SetShutdownPresetMinutes(30);
				break;
			case ShutdownHitId.Preset1h:
				SetShutdownPresetMinutes(60);
				break;
			case ShutdownHitId.Preset2h:
				SetShutdownPresetMinutes(120);
				break;
			case ShutdownHitId.Preset4h:
				SetShutdownPresetMinutes(240);
				break;
			case ShutdownHitId.Preset6h:
				SetShutdownPresetMinutes(360);
				break;
			case ShutdownHitId.HourMinus:
				_sdHour = (_sdHour + 23) % 24;
				RenderLayered();
				break;
			case ShutdownHitId.HourPlus:
				_sdHour = (_sdHour + 1) % 24;
				RenderLayered();
				break;
			case ShutdownHitId.MinMinus:
				_sdMinute = (_sdMinute + 59) % 60;
				RenderLayered();
				break;
			case ShutdownHitId.MinPlus:
				_sdMinute = (_sdMinute + 1) % 60;
				RenderLayered();
				break;
			case ShutdownHitId.Confirm:
				StartScheduledShutdown();
				break;
			case ShutdownHitId.Cancel:
				CancelScheduledShutdown();
				break;
			case ShutdownHitId.HourBox:
			case ShutdownHitId.MinBox:
				break;
			}
		}

		private void RestoreOrPlaceDefaultPosition()
		{
			if (_settings.Left.HasValue && _settings.Top.HasValue)
			{
				base.Location = new Point(_settings.Left.Value, _settings.Top.Value);
				UpdatePanelDirection();
				ClampToScreen();
			}
			else
			{
				ResetPositionAndSize(false);
			}
		}

		private void ResetPositionAndSize(bool resetSize)
		{
			if (resetSize)
			{
				_cardW = 380;
			}
			_panelAboveHeader = true;
			UpdateScaleAndGeometry(false);
			Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
			int num = S(16f) - S(8f);
			int num2 = S(14f) - S(10f);
			base.Location = new Point(workingArea.Right - base.Width - num, workingArea.Bottom - base.Height - num2);
			LayoutWindowButtonRects();
			SaveLayoutSettings();
		}

		private void SaveLayoutSettings()
		{
			_settings.Left = base.Location.X;
			_settings.Top = base.Location.Y;
			_settings.CardWidth = _cardW;
			_settings.Save();
		}

		private void ClampToScreen()
		{
			Rectangle workingArea = Screen.FromControl(this).WorkingArea;
			int val = workingArea.Left - S(8f);
			int val2 = workingArea.Right - base.Width + S(8f);
			int val3 = workingArea.Top - S(6f);
			int val4 = workingArea.Bottom - base.Height + S(10f);
			int num = Math.Max(val, Math.Min(val2, base.Location.X));
			int num2 = Math.Max(val3, Math.Min(val4, base.Location.Y));
			base.Location = new Point(num, num2);
		}

		private void SnapToEdges()
		{
			Rectangle workingArea = Screen.FromControl(this).WorkingArea;
			int num = S(10f);
			int num2 = base.Location.X;
			int num3 = base.Location.Y;
			int num4 = workingArea.Left - S(8f) + S(6f);
			int num5 = workingArea.Right - base.Width + S(8f) - S(6f);
			int num6 = workingArea.Top - S(6f) + S(6f);
			int num7 = workingArea.Bottom - base.Height + S(10f) - S(6f);
			if (Math.Abs(num2 - num4) <= num)
			{
				num2 = num4;
			}
			else if (Math.Abs(num2 - num5) <= num)
			{
				num2 = num5;
			}
			if (Math.Abs(num3 - num6) <= num)
			{
				num3 = num6;
			}
			else if (Math.Abs(num3 - num7) <= num)
			{
				num3 = num7;
			}
			base.Location = new Point(num2, num3);
			ClampToScreen();
		}

		private void BuildMenusAndTray()
		{
			_menu = new ContextMenuStrip();
			_menu.Font = new Font("Microsoft YaHei UI", 9f);
			_miTunToggle = new ToolStripMenuItem("开启 TUN 虚拟网卡模式");
			_miTunToggle.Font = new Font(_menu.Font, FontStyle.Bold);
			_miTunToggle.Click += delegate
			{
				TriggerTunToggle();
			};
			_miSyncSetup = new ToolStripMenuItem("一键配置 Clash Verge 界面同步");
			_miSyncSetup.Click += delegate
			{
				RunSyncSetupInteractive(false);
			};
			_miSessionStats = new ToolStripMenuItem("本次消耗：0 B（点击清零）");
			_miSessionStats.Click += delegate
			{
				lock (_sessionLock)
				{
					_sessionUpBytes = 0L;
					_sessionDownBytes = 0L;
					_hasTotalBase = false;
				}
				UpdateTrayIcon();
				RenderLayered();
			};
			_miToggleWinBar = new ToolStripMenuItem("显示任务栏窗口切换面板")
			{
				Checked = _settings.ShowWindowBar
			};
			_miToggleWinBar.Click += delegate
			{
				ToggleWindowBar();
			};
			_miMonitorMode = new ToolStripMenuItem("切换为 CPU / GPU 监控");
			_miMonitorMode.Click += delegate
			{
				ToggleMonitorMode();
			};
			_miModeParent = new ToolStripMenuItem("代理模式");
			_miModeRule = new ToolStripMenuItem("规则模式 (Rule)", null, delegate
			{
				SetModeAsync("rule");
			});
			_miModeGlobal = new ToolStripMenuItem("全局模式 (Global)", null, delegate
			{
				SetModeAsync("global");
			});
			_miModeDirect = new ToolStripMenuItem("直连模式 (Direct)", null, delegate
			{
				SetModeAsync("direct");
			});
			_miModeParent.DropDownItems.AddRange(new ToolStripItem[3] { _miModeRule, _miModeGlobal, _miModeDirect });
			_miTopMost = new ToolStripMenuItem("始终置顶")
			{
				Checked = _settings.AlwaysOnTop
			};
			_miTopMost.Click += delegate
			{
				_settings.AlwaysOnTop = !_settings.AlwaysOnTop;
				_miTopMost.Checked = _settings.AlwaysOnTop;
				base.TopMost = _settings.AlwaysOnTop;
				NativeMethods.SetWindowPos(base.Handle, _settings.AlwaysOnTop ? NativeMethods.HWND_TOPMOST : NativeMethods.HWND_NOTOPMOST, 0, 0, 0, 0, 19u);
				_settings.Save();
			};
			_miLock = new ToolStripMenuItem("锁定位置与尺寸")
			{
				Checked = _settings.Locked
			};
			_miLock.Click += delegate
			{
				_settings.Locked = !_settings.Locked;
				_miLock.Checked = _settings.Locked;
				_settings.Save();
			};
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("外观主题");
			ThemePalette[] all = ThemePalette.All;
			foreach (ThemePalette themePalette in all)
			{
				string pid = themePalette.Id;
				ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem(themePalette.DisplayName, null, delegate
				{
					SetTheme(pid);
				});
				toolStripMenuItem2.Checked = string.Equals(_settings.ThemeId, pid, StringComparison.OrdinalIgnoreCase);
				ToolStripMenuItem value = toolStripMenuItem2;
				_themeMenuItems[pid] = value;
				toolStripMenuItem.DropDownItems.Add(value);
			}
			ToolStripMenuItem toolStripMenuItem3 = new ToolStripMenuItem("透明度");
			int[] array = new int[6] { 100, 90, 80, 70, 60, 45 };
			int[] array2 = array;
			foreach (int num in array2)
			{
				int val = num;
				object obj;
				switch (num)
				{
				default:
					obj = num + "%";
					break;
				case 45:
					obj = "45%（高透明）";
					break;
				case 90:
					obj = "90%（默认）";
					break;
				case 100:
					obj = "100%（不透明）";
					break;
				}
				string text = (string)obj;
				ToolStripMenuItem toolStripMenuItem4 = new ToolStripMenuItem(text, null, delegate
				{
					SetOpacityPercent(val);
				});
				toolStripMenuItem4.Checked = _settings.OpacityPercent == val;
				ToolStripMenuItem value2 = toolStripMenuItem4;
				_opacityMenuItems[val] = value2;
				toolStripMenuItem3.DropDownItems.Add(value2);
			}
			ToolStripMenuItem toolStripMenuItem5 = new ToolStripMenuItem("功能按钮显示");
			_miBtnTun = new ToolStripMenuItem("TUN 开关")
			{
				Checked = _settings.ShowTunSwitch
			};
			_miBtnTun.Click += delegate
			{
				ToggleHeaderButtonVisibility("tun");
			};
			_miBtnWin = new ToolStripMenuItem("程序按钮")
			{
				Checked = _settings.ShowWindowsBtn
			};
			_miBtnWin.Click += delegate
			{
				ToggleHeaderButtonVisibility("win");
			};
			_miBtnWeibo = new ToolStripMenuItem("微博按钮")
			{
				Checked = _settings.ShowWeiboBtn
			};
			_miBtnWeibo.Click += delegate
			{
				ToggleHeaderButtonVisibility("weibo");
			};
			_miBtnShutdown = new ToolStripMenuItem("定时关机按钮")
			{
				Checked = _settings.ShowShutdownBtn
			};
			_miBtnShutdown.Click += delegate
			{
				ToggleHeaderButtonVisibility("shutdown");
			};
			toolStripMenuItem5.DropDownItems.AddRange(new ToolStripItem[4] { _miBtnTun, _miBtnWin, _miBtnWeibo, _miBtnShutdown });
			DesktopTools.AppendMenuItems(toolStripMenuItem5, this, ToggleHeaderButtonVisibility);
			_miAutoStart = new ToolStripMenuItem("开机自动启动")
			{
				Checked = AppSettings.IsAutoStartEnabled()
			};
			_miAutoStart.Click += delegate
			{
				bool autoStart = !_miAutoStart.Checked;
				AppSettings.SetAutoStart(autoStart);
				_miAutoStart.Checked = AppSettings.IsAutoStartEnabled();
			};
			bool flag = TaskbarMonitor.IsRunningAsAdmin();
			_miRunAsAdmin = new ToolStripMenuItem(flag ? "管理员权限：已启用" : "以管理员身份重启（可关闭任务管理器）")
			{
				Checked = flag,
				Enabled = !flag
			};
			_miRunAsAdmin.Click += delegate
			{
				RestartAsAdmin();
			};
			_miOpenVerge = new ToolStripMenuItem("打开 Clash Verge", null, delegate
			{
				OpenClashVerge();
			});
			ToolStripMenuItem toolStripMenuItem6 = new ToolStripMenuItem("重置默认尺寸与位置", null, delegate
			{
				ResetPositionAndSize(true);
				ShowAndBringToFront();
			});
			_miShowHide = new ToolStripMenuItem("隐藏悬浮标签", null, delegate
			{
				if (base.Visible)
				{
					Hide();
					_miShowHide.Text = "显示悬浮标签";
				}
				else
				{
					ShowAndBringToFront();
				}
			});
			ToolStripMenuItem toolStripMenuItem7 = new ToolStripMenuItem("退出", null, delegate
			{
				Close();
			});
			ToolStripMenuItem toolStripMenuItem8 = new ToolStripMenuItem("开发者：张怡");
			toolStripMenuItem8.Enabled = false;
			ToolStripMenuItem toolStripMenuItem9 = toolStripMenuItem8;
			_menu.Items.AddRange(new ToolStripItem[22]
			{
				toolStripMenuItem9,
				new ToolStripSeparator(),
				_miTunToggle,
				_miModeParent,
				_miSyncSetup,
				_miSessionStats,
				_miMonitorMode,
				new ToolStripSeparator(),
				_miToggleWinBar,
				_miTopMost,
				_miLock,
				toolStripMenuItem,
				toolStripMenuItem3,
				toolStripMenuItem5,
				_miAutoStart,
				_miRunAsAdmin,
				new ToolStripSeparator(),
				_miOpenVerge,
				toolStripMenuItem6,
				_miShowHide,
				new ToolStripSeparator(),
				toolStripMenuItem7
			});
			DesktopTools.OrganizeContextMenu(_menu, this);
			_menu.Opening += delegate
			{
				RefreshMenuState();
			};
			_winMenu = new ContextMenuStrip();
			_winMenu.Font = new Font("Microsoft YaHei UI", 9f);
			_miWinTitle = new ToolStripMenuItem("窗口")
			{
				Enabled = false
			};
			_miWinOpen = new ToolStripMenuItem("打开 / 恢复原大小", null, delegate
			{
				if (_contextWinHwnd != IntPtr.Zero)
				{
					TaskbarMonitor.RestoreAndActivateWindow(_contextWinHwnd);
					ScheduleWindowRefreshSoon();
				}
			});
			_miWinMin = new ToolStripMenuItem("最小化窗口", null, delegate
			{
				if (_contextWinHwnd != IntPtr.Zero)
				{
					TaskbarMonitor.MinimizeWindow(_contextWinHwnd);
					ScheduleWindowRefreshSoon();
				}
			});
			_miWinClose = new ToolStripMenuItem("关闭窗口", null, delegate
			{
				if (_contextWinHwnd != IntPtr.Zero)
				{
					TryCloseTargetWindow(_contextWinHwnd);
				}
			});
			_winMenu.Items.AddRange(new ToolStripItem[5]
			{
				_miWinTitle,
				new ToolStripSeparator(),
				_miWinOpen,
				_miWinMin,
				_miWinClose
			});
			_trayIcon = new NotifyIcon
			{
				Visible = true,
				ContextMenuStrip = _menu,
				Text = "桌面悬浮助手"
			};
			_trayIcon.MouseClick += delegate(object s, MouseEventArgs e)
			{
				if (e.Button == MouseButtons.Left)
				{
					ShowAndBringToFront();
				}
			};
			UpdateTrayIcon();
		}

		private void TryCloseTargetWindow(IntPtr hWnd)
		{
			bool accessDenied;
			if (!TaskbarMonitor.CloseWindow(hWnd, out accessDenied) && accessDenied)
			{
				ShowBalloon("需要管理员权限", "该程序以管理员身份运行（如任务管理器），右键菜单选择「以管理员身份重启」后即可关闭。", ToolTipIcon.Info);
			}
			ScheduleWindowRefreshSoon();
		}

		private void RestartAsAdmin()
		{
			try
			{
				string fileName = Process.GetCurrentProcess().MainModule.FileName;
				ProcessStartInfo processStartInfo = new ProcessStartInfo(fileName, "--restart");
				processStartInfo.UseShellExecute = true;
				processStartInfo.Verb = "runas";
				Process.Start(processStartInfo);
				Close();
			}
			catch
			{
			}
		}

		private void ToggleMonitorMode()
		{
			_settings.HardwareMode = !_settings.HardwareMode;
			_settings.Save();
			RenderLayered();
		}

		private void HardwareWorker()
		{
			_hwMon.Sample();
			int num = 0;
			while (!_stopping)
			{
				Thread.Sleep(250);
				num += 250;
				if (num < 1000)
				{
					continue;
				}
				num = 0;
				if (_stopping || base.IsDisposed)
				{
					break;
				}
				_hwMon.Sample();
				int c = _hwMon.CpuPercent;
				int g = _hwMon.GpuPercent;
				int r = _hwMon.RamPercent;
				double ru = _hwMon.RamUsedGb;
				double rt = _hwMon.RamTotalGb;
				long su = _hwMon.SysUpBytesPerSec;
				long sd = _hwMon.SysDownBytesPerSec;
				bool hwChanged = c != _cpuPct || g != _gpuPct || r != _ramPct;
				bool sysNetChanged = FormatSpeed(su) != FormatSpeed(_sysUpBytes) || FormatSpeed(sd) != FormatSpeed(_sysDownBytes);
				if (!base.IsHandleCreated || _stopping || base.IsDisposed)
				{
					continue;
				}
				try
				{
					BeginInvoke((Action)delegate
					{
						if (!_stopping && !base.IsDisposed)
						{
							_cpuPct = c;
							_gpuPct = g;
							_ramPct = r;
							_ramUsedGb = ru;
							_ramTotalGb = rt;
							_sysUpBytes = su;
							_sysDownBytes = sd;
							if ((_settings.HardwareMode && hwChanged) || (!_settings.HardwareMode && !IsTunActiveMode && sysNetChanged))
							{
								RenderLayered();
							}
						}
					});
				}
				catch
				{
				}
			}
		}

		private void ToggleWindowBar()
		{
			if (_sdEditField != 0)
			{
				CommitShutdownEdit(true);
			}
			_panelMode = ((_panelMode != PanelMode.Windows) ? PanelMode.Windows : PanelMode.None);
			_settings.ShowWindowBar = _panelMode == PanelMode.Windows;
			_miToggleWinBar.Checked = _panelMode == PanelMode.Windows;
			UpdatePanelDirection();
			UpdateScaleAndGeometry(true);
			LayoutWindowButtonRects();
			SaveLayoutSettings();
			RenderLayered();
		}

		private void ToggleShutdownPanel()
		{
			if (_sdEditField != 0)
			{
				CommitShutdownEdit(true);
			}
			if (_panelMode == PanelMode.Shutdown)
			{
				_panelMode = PanelMode.None;
			}
			else
			{
				if (!_sdActive)
				{
					InitDefaultShutdownTime();
				}
				_panelMode = PanelMode.Shutdown;
			}
			_settings.ShowWindowBar = _panelMode == PanelMode.Windows;
			_miToggleWinBar.Checked = _panelMode == PanelMode.Windows;
			UpdatePanelDirection();
			UpdateScaleAndGeometry(true);
			LayoutWindowButtonRects();
			SaveLayoutSettings();
			RenderLayered();
		}

		private int HitTestWindowSlotForReorder(Point pt)
		{
			if (_panelMode != PanelMode.Windows)
			{
				return -1;
			}
			RectangleF activePanelRect = GetActivePanelRect();
			if (activePanelRect.IsEmpty || _windows.Count == 0)
			{
				return -1;
			}
			int num = ComputeWindowColumns();
			int num2 = (_windows.Count + num - 1) / num;
			float num3 = activePanelRect.X + Sf(8f);
			float num4 = activePanelRect.Y + Sf(7f);
			float num5 = activePanelRect.Width - Sf(16f);
			float num6 = ((num == 1) ? num5 : ((num5 - (float)(num - 1) * Sf(6f)) / (float)num));
			float num7 = num6 + Sf(6f);
			float num8 = Sf(32f);
			int val = (int)Math.Floor(((float)pt.X - num3) / num7);
			int val2 = (int)Math.Floor(((float)pt.Y - num4) / num8);
			val = Math.Max(0, Math.Min(num - 1, val));
			val2 = Math.Max(0, Math.Min(num2 - 1, val2));
			int num9 = val2 * num + val;
			if (num9 >= _windows.Count)
			{
				num9 = _windows.Count - 1;
			}
			return num9;
		}

		private void RefreshTaskbarWindows(bool forceRedraw)
		{
			if (_stopping || base.IsDisposed || !base.IsHandleCreated || _dragging || _resizing || _reorderingWin)
			{
				return;
			}
			int iconPixelSize = Math.Max(16, S(16f));
			List<TaskbarWindowInfo> list = _taskbar.Snapshot(base.Handle, iconPixelSize);
			StringBuilder stringBuilder = new StringBuilder(256);
			foreach (TaskbarWindowInfo item in list)
			{
				stringBuilder.Append(item.Hwnd.ToInt64()).Append('|').Append(item.IsForeground ? 'F' : (item.IsMinimized ? 'M' : 'N'))
					.Append('|')
					.Append(item.Title)
					.Append(';');
			}
			string text = stringBuilder.ToString();
			if (forceRedraw || !(text == _lastWindowSignature))
			{
				bool flag = list.Count != _windows.Count;
				_windows = list;
				_lastWindowSignature = text;
				if (_hoverWinIndex >= _windows.Count)
				{
					_hoverWinIndex = -1;
				}
				if (_hoverWinCloseIndex >= _windows.Count)
				{
					_hoverWinCloseIndex = -1;
				}
				if ((flag || forceRedraw) && _panelMode == PanelMode.Windows)
				{
					UpdateScaleAndGeometry(true);
				}
				LayoutWindowButtonRects();
				RenderLayered();
			}
		}

		private void ScheduleWindowRefreshSoon()
		{
			ThreadPool.QueueUserWorkItem(delegate
			{
				Thread.Sleep(140);
				if (!_stopping && !base.IsDisposed && base.IsHandleCreated)
				{
					try
					{
						BeginInvoke((Action)delegate
						{
							RefreshTaskbarWindows(false);
						});
					}
					catch
					{
					}
				}
			});
		}

		private void HandleWindowButtonClick(int index)
		{
			if (index < 0 || index >= _windows.Count)
			{
				return;
			}
			TaskbarWindowInfo taskbarWindowInfo = _windows[index];
			if (!NativeMethods.IsWindow(taskbarWindowInfo.Hwnd))
			{
				RefreshTaskbarWindows(true);
				return;
			}
			if (taskbarWindowInfo.IsForeground && !taskbarWindowInfo.IsMinimized)
			{
				TaskbarMonitor.MinimizeWindow(taskbarWindowInfo.Hwnd);
			}
			else
			{
				TaskbarMonitor.RestoreAndActivateWindow(taskbarWindowInfo.Hwnd);
			}
			ScheduleWindowRefreshSoon();
		}

		private void SetTheme(string themeId)
		{
			_settings.ThemeId = themeId;
			foreach (KeyValuePair<string, ToolStripMenuItem> themeMenuItem in _themeMenuItems)
			{
				themeMenuItem.Value.Checked = string.Equals(themeMenuItem.Key, themeId, StringComparison.OrdinalIgnoreCase);
			}
			_settings.Save();
			RenderLayered();
		}

		private void SetOpacityPercent(int percent)
		{
			_settings.OpacityPercent = Math.Max(40, Math.Min(100, percent));
			foreach (KeyValuePair<int, ToolStripMenuItem> opacityMenuItem in _opacityMenuItems)
			{
				opacityMenuItem.Value.Checked = opacityMenuItem.Key == _settings.OpacityPercent;
			}
			_settings.Save();
			RenderLayered();
		}

		private void ToggleHeaderButtonVisibility(string which)
		{
			switch (which)
			{
			case "tun":
				_settings.ShowTunSwitch = !_settings.ShowTunSwitch;
				if (!_settings.ShowTunSwitch)
				{
					_hoverSwitch = false;
				}
				break;
			case "win":
				_settings.ShowWindowsBtn = !_settings.ShowWindowsBtn;
				if (!_settings.ShowWindowsBtn)
				{
					_hoverToggleBarBtn = false;
					if (_panelMode == PanelMode.Windows)
					{
						_panelMode = PanelMode.None;
						_settings.ShowWindowBar = false;
					}
				}
				break;
			case "weibo":
				_settings.ShowWeiboBtn = !_settings.ShowWeiboBtn;
				if (!_settings.ShowWeiboBtn)
				{
					_hoverWeiboBtn = false;
					if (_panelMode == PanelMode.Weibo)
					{
						_panelMode = PanelMode.None;
					}
				}
				break;
			case "shutdown":
				_settings.ShowShutdownBtn = !_settings.ShowShutdownBtn;
				if (_settings.ShowShutdownBtn)
				{
					break;
				}
				_hoverShutdownBtn = false;
				if (_panelMode == PanelMode.Shutdown)
				{
					if (_sdEditField != 0)
					{
						CommitShutdownEdit(true);
					}
					_panelMode = PanelMode.None;
				}
				break;
			}
			_settings.Save();
			UpdatePanelDirection();
			UpdateScaleAndGeometry(true);
			LayoutWindowButtonRects();
			RenderLayered();
		}

		private void ShowAndBringToFront()
		{
			if (!base.Visible)
			{
				Show();
			}
			ClampToScreen();
			NativeMethods.SetWindowPos(base.Handle, _settings.AlwaysOnTop ? NativeMethods.HWND_TOPMOST : NativeMethods.HWND_NOTOPMOST, 0, 0, 0, 0, 19u);
			_miShowHide.Text = "隐藏悬浮标签";
			RefreshTaskbarWindows(true);
		}

		private void RefreshMenuState()
		{
			bool hasClash = _hasClash;
			_miTunToggle.Visible = hasClash;
			_miModeParent.Visible = hasClash;
			_miSyncSetup.Visible = hasClash;
			_miOpenVerge.Visible = hasClash;
			_miSessionStats.Visible = IsTunActiveMode;
			if (hasClash)
			{
				if (_isConfiguringSync)
				{
					_miTunToggle.Text = "正在配置 Clash Verge 联动...";
				}
				else if (!_connected)
				{
					_miTunToggle.Text = "重新连接 Clash Verge";
				}
				else if (_isToggling)
				{
					_miTunToggle.Text = "正在切换 TUN 模式...";
				}
				else
				{
					_miTunToggle.Text = (_tunEnabled ? "关闭 TUN 虚拟网卡模式" : "开启 TUN 虚拟网卡模式");
				}
				string combo;
				if (VergeSyncHelper.TryGetFunctionHotkey("toggle_tun_mode", out combo))
				{
					_miSyncSetup.Text = "Clash Verge 界面同步：已配置 (" + combo + ")";
					_miSyncSetup.Checked = true;
				}
				else
				{
					_miSyncSetup.Text = "一键配置 Clash Verge 界面同步";
					_miSyncSetup.Checked = false;
				}
				long sessionUpBytes;
				long sessionDownBytes;
				lock (_sessionLock)
				{
					sessionUpBytes = _sessionUpBytes;
					sessionDownBytes = _sessionDownBytes;
				}
				_miSessionStats.Text = string.Format("本次节点消耗：{0} (↑{1} ↓{2}) - 清零", FormatBytes(sessionUpBytes + sessionDownBytes), FormatBytes(sessionUpBytes), FormatBytes(sessionDownBytes));
				_miModeRule.Checked = _connected && _proxyMode == "rule";
				_miModeGlobal.Checked = _connected && _proxyMode == "global";
				_miModeDirect.Checked = _connected && _proxyMode == "direct";
			}
			_miToggleWinBar.Checked = _panelMode == PanelMode.Windows;
			_miBtnTun.Text = (_hasClash ? "TUN 开关" : "TUN 开关（未检测到 Clash）");
			_miBtnTun.Enabled = _hasClash;
			_miBtnTun.Checked = _hasClash && _settings.ShowTunSwitch;
			_miBtnWin.Checked = _settings.ShowWindowsBtn;
			_miBtnWeibo.Checked = _settings.ShowWeiboBtn;
			_miBtnShutdown.Checked = _settings.ShowShutdownBtn;
			_miMonitorMode.Text = (_settings.HardwareMode ? "切换回 流量监控" : "切换为 CPU / GPU 监控");
			_miShowHide.Text = (base.Visible ? "隐藏悬浮标签" : "显示悬浮标签");
			_miAutoStart.Checked = AppSettings.IsAutoStartEnabled();
			foreach (KeyValuePair<string, ToolStripMenuItem> themeMenuItem in _themeMenuItems)
			{
				themeMenuItem.Value.Checked = string.Equals(themeMenuItem.Key, _settings.ThemeId, StringComparison.OrdinalIgnoreCase);
			}
			foreach (KeyValuePair<int, ToolStripMenuItem> opacityMenuItem in _opacityMenuItems)
			{
				opacityMenuItem.Value.Checked = opacityMenuItem.Key == _settings.OpacityPercent;
			}
			DesktopTools.SyncMenuChecks();
		}

		private void OpenClashVerge()
		{
			try
			{
				string text = VergeSyncHelper.FindClashVergeExe();
				if (!string.IsNullOrEmpty(text))
				{
					ProcessStartInfo processStartInfo = new ProcessStartInfo(text);
					processStartInfo.UseShellExecute = true;
					Process.Start(processStartInfo);
				}
				else
				{
					ShowBalloon("未找到 Clash Verge", "请手动启动 Clash Verge 主程序。", ToolTipIcon.Info);
				}
			}
			catch
			{
			}
		}

		private void ShowBalloon(string title, string text, ToolTipIcon icon)
		{
			if (_trayIcon == null)
			{
				return;
			}
			try
			{
				_trayIcon.ShowBalloonTip(3000, title, text, icon);
			}
			catch
			{
			}
		}

		private void RunSyncSetupInteractive(bool toggleAfter)
		{
			if (_isConfiguringSync)
			{
				return;
			}
			string combo;
			string text = (VergeSyncHelper.TryGetFunctionHotkey("toggle_tun_mode", out combo) ? string.Format("当前已配置 Clash Verge 同步快捷键 ({0})。\r\n\r\n如果刚才切换时 Clash Verge 界面未同步，点击【是】可重新写入配置并重启一次 Clash Verge 使其生效。", combo) : "为实现与 Clash Verge 主界面、托盘菜单完全同步，需要向 Clash Verge 写入不冲突的全局快捷键（CTRL+ALT+SHIFT+F8~F11）并重启一次 Clash Verge（约 2 秒）。\r\n\r\n是否立即一键配置？");
			DialogResult dialogResult = MessageBox.Show(text, "Clash Verge 界面联动同步", MessageBoxButtons.YesNo, MessageBoxIcon.Asterisk, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
			if (dialogResult != DialogResult.Yes)
			{
				if (toggleAfter)
				{
					_declinedSyncPrompt = true;
					ExecuteTunToggleWorker(!_tunEnabled, false);
				}
				return;
			}
			_isConfiguringSync = true;
			RenderLayered();
			ThreadPool.QueueUserWorkItem(delegate
			{
				string err;
				bool ok = VergeSyncHelper.ConfigureSyncHotkeysAndRestartVerge(out err);
				if (ok)
				{
					for (int i = 0; i < 40; i++)
					{
						if (_stopping)
						{
							break;
						}
						Thread.Sleep(250);
						MihomoStatus status = _client.GetStatus();
						if (status.Connected && VergeSyncHelper.IsClashVergeRunning())
						{
							Thread.Sleep(600);
							break;
						}
					}
				}
				if (!_stopping && !base.IsDisposed)
				{
					BeginInvoke((Action)delegate
					{
						if (!_stopping && !base.IsDisposed)
						{
							_isConfiguringSync = false;
							PollStatusAsync();
							RenderLayered();
							if (ok)
							{
								ShowBalloon("联动同步已启用", "Clash Verge 已重启完成，现在点击悬浮开关将与主界面实时同步。", ToolTipIcon.Info);
								if (toggleAfter)
								{
									TriggerTunToggle();
								}
							}
							else
							{
								ShowBalloon("配置失败", err ?? "无法修改 verge.yaml", ToolTipIcon.Warning);
							}
						}
					});
				}
			});
		}

		private void PollStatusAsync()
		{
			if (_stopping || _pollBusy)
			{
				return;
			}
			_pollBusy = true;
			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					MihomoStatus st = _client.GetStatus();
					if (!_stopping && !base.IsDisposed)
					{
						BeginInvoke((Action)delegate
						{
							if (!_stopping && !base.IsDisposed)
							{
								bool hasClash = _hasClash;
								if (st.Connected && !_hasClash)
								{
									_hasClash = true;
								}
								bool flag = hasClash != _hasClash || _connected != st.Connected || _proxyMode != st.ProxyMode;
								_connected = st.Connected;
								_proxyMode = st.ProxyMode ?? "rule";
								if (!_isToggling && _tunEnabled != st.TunEnabled)
								{
									_tunEnabled = st.TunEnabled;
									if (_tunEnabled)
									{
										lock (_sessionLock)
										{
											_hasTotalBase = false;
										}
									}
									StartSwitchAnimation(_tunEnabled ? 1f : 0f);
									flag = true;
								}
								if (!st.Connected && _hasTraffic)
								{
									_hasTraffic = false;
									_upBytes = 0L;
									_downBytes = 0L;
									flag = true;
								}
								if (hasClash != _hasClash)
								{
									UpdateScaleAndGeometry(true);
								}
								UpdateTrayIcon();
								if (flag)
								{
									RenderLayered();
								}
							}
						});
					}
				}
				catch
				{
				}
				finally
				{
					_pollBusy = false;
				}
			});
		}

		private void TrafficWorker()
		{
			string lastUpText = "";
			string lastDownText = "";
			string lastTotalText = "";
			_client.StreamTraffic(() => _stopping, delegate(long up, long down, long upTotal, long downTotal)
			{
				if (!_stopping && !base.IsDisposed)
				{
					bool tunEnabled = _tunEnabled;
					long bytes;
					lock (_sessionLock)
					{
						if (upTotal >= 0 && downTotal >= 0)
						{
							if (!_hasTotalBase)
							{
								_lastUpTotal = upTotal;
								_lastDownTotal = downTotal;
								_hasTotalBase = true;
							}
							else
							{
								long num = ((upTotal >= _lastUpTotal) ? (upTotal - _lastUpTotal) : upTotal);
								long num2 = ((downTotal >= _lastDownTotal) ? (downTotal - _lastDownTotal) : downTotal);
								if (tunEnabled)
								{
									_sessionUpBytes += num;
									_sessionDownBytes += num2;
								}
								_lastUpTotal = upTotal;
								_lastDownTotal = downTotal;
							}
						}
						else if (tunEnabled)
						{
							if (up > 0)
							{
								_sessionUpBytes += up;
							}
							if (down > 0)
							{
								_sessionDownBytes += down;
							}
						}
						bytes = _sessionUpBytes + _sessionDownBytes;
					}
					string text = FormatSpeed(up);
					string text2 = FormatSpeed(down);
					string text3 = FormatBytes(bytes);
					bool flag = !_hasTraffic || text != lastUpText || text2 != lastDownText || text3 != lastTotalText;
					lastUpText = text;
					lastDownText = text2;
					lastTotalText = text3;
					if (flag && base.IsHandleCreated)
					{
						try
						{
							BeginInvoke((Action)delegate
							{
								if (!_stopping && !base.IsDisposed)
								{
									_upBytes = up;
									_downBytes = down;
									_hasTraffic = true;
									if (!_connected)
									{
										_connected = true;
										PollStatusAsync();
									}
									if (!_settings.HardwareMode && IsTunActiveMode)
									{
										RenderLayered();
									}
								}
							});
						}
						catch
						{
						}
					}
				}
			}, delegate
			{
				lock (_sessionLock)
				{
					_hasTotalBase = false;
				}
				if (_stopping || base.IsDisposed || !base.IsHandleCreated)
				{
					return;
				}
				try
				{
					BeginInvoke((Action)delegate
					{
						if (!_stopping && !base.IsDisposed && _hasTraffic)
						{
							_hasTraffic = false;
							_upBytes = 0L;
							_downBytes = 0L;
							RenderLayered();
						}
					});
				}
				catch
				{
				}
			});
		}

		private void TriggerTunToggle()
		{
			if (_isToggling || _isConfiguringSync)
			{
				return;
			}
			if (!_connected)
			{
				PollStatusAsync();
				return;
			}
			string combo;
			bool flag = VergeSyncHelper.TryGetFunctionHotkey("toggle_tun_mode", out combo);
			if (!flag && !_declinedSyncPrompt && VergeSyncHelper.IsClashVergeRunning() && File.Exists(VergeSyncHelper.VergeYamlPath))
			{
				RunSyncSetupInteractive(true);
			}
			else
			{
				ExecuteTunToggleWorker(!_tunEnabled, flag);
			}
		}

		private void ExecuteTunToggleWorker(bool target, bool tryHotkey)
		{
			_isToggling = true;
			_tunEnabled = target;
			if (target)
			{
				lock (_sessionLock)
				{
					_hasTotalBase = false;
				}
			}
			StartSwitchAnimation(target ? 1f : 0f);
			UpdateTrayIcon();
			RenderLayered();
			ThreadPool.QueueUserWorkItem(delegate
			{
				bool syncedViaVerge = false;
				string err = null;
				bool ok = false;
				string combo;
				if (tryHotkey && VergeSyncHelper.IsClashVergeRunning() && VergeSyncHelper.TryGetFunctionHotkey("toggle_tun_mode", out combo))
				{
					Thread.Sleep(35);
					if (VergeSyncHelper.SendShortcutCombo(combo))
					{
						for (int i = 0; i < 18; i++)
						{
							if (_stopping)
							{
								break;
							}
							Thread.Sleep(120);
							MihomoStatus status = _client.GetStatus();
							if (status.Connected && status.TunEnabled == target)
							{
								syncedViaVerge = true;
								ok = true;
								break;
							}
						}
					}
				}
				if (!syncedViaVerge)
				{
					ok = _client.SetTunEnabledDirect(target, out err);
				}
				MihomoStatus verify = _client.GetStatus();
				if (!_stopping && !base.IsDisposed)
				{
					BeginInvoke((Action)delegate
					{
						if (!_stopping && !base.IsDisposed)
						{
							_isToggling = false;
							_connected = verify.Connected;
							if (verify.Connected)
							{
								_tunEnabled = verify.TunEnabled;
								_proxyMode = verify.ProxyMode ?? _proxyMode;
							}
							else if (!ok)
							{
								_tunEnabled = !target;
							}
							StartSwitchAnimation(_tunEnabled ? 1f : 0f);
							UpdateTrayIcon();
							RenderLayered();
							if (!ok && !string.IsNullOrEmpty(err))
							{
								ShowBalloon("TUN 模式切换失败", err, ToolTipIcon.Warning);
							}
							else if (tryHotkey && !syncedViaVerge && ok && VergeSyncHelper.IsClashVergeRunning())
							{
								ShowBalloon("已切换内核 TUN", "快捷键暂未响应，可在右键菜单重新配置联动或重启一次 Clash Verge。", ToolTipIcon.Info);
							}
						}
					});
				}
			});
		}

		private void SetModeAsync(string mode)
		{
			ThreadPool.QueueUserWorkItem(delegate
			{
				string funcName = ((mode == "rule") ? "clash_mode_rule" : ((mode == "global") ? "clash_mode_global" : "clash_mode_direct"));
				bool flag = false;
				string combo;
				if (VergeSyncHelper.IsClashVergeRunning() && VergeSyncHelper.TryGetFunctionHotkey(funcName, out combo))
				{
					Thread.Sleep(35);
					if (VergeSyncHelper.SendShortcutCombo(combo))
					{
						for (int i = 0; i < 12; i++)
						{
							if (_stopping)
							{
								break;
							}
							Thread.Sleep(100);
							MihomoStatus status = _client.GetStatus();
							if (status.Connected && string.Equals(status.ProxyMode, mode, StringComparison.OrdinalIgnoreCase))
							{
								flag = true;
								break;
							}
						}
					}
				}
				if (!flag)
				{
					string err;
					if (!_client.SetProxyModeDirect(mode, out err) && !_stopping && !base.IsDisposed)
					{
						BeginInvoke((Action)delegate
						{
							ShowBalloon("代理模式切换失败", err ?? "未知错误", ToolTipIcon.Warning);
						});
						return;
					}
				}
				PollStatusAsync();
			});
		}

		private void StartSwitchAnimation(float target)
		{
			_switchTarget = target;
			if (!_animTimer.Enabled)
			{
				_animTimer.Start();
			}
		}

		private void EnsureAnimTimer()
		{
			if (!_animTimer.Enabled)
			{
				_animTimer.Start();
			}
		}

		private void OnAnimTick(object sender, EventArgs e)
		{
			bool flag = false;
			bool flag2 = false;
			float num = _switchTarget - _switchPos;
			if (Math.Abs(num) < 0.015f)
			{
				if (_switchPos != _switchTarget)
				{
					_switchPos = _switchTarget;
					flag2 = true;
				}
			}
			else
			{
				_switchPos += num * 0.28f;
				flag = true;
				flag2 = true;
			}
			if (_panelMode == PanelMode.Weibo && _weiboItems.Count > 0)
			{
				float num2 = WeiboMaxScrollY();
				if (_weiboScrollTarget < 0f)
				{
					_weiboScrollTarget = 0f;
				}
				if (_weiboScrollTarget > num2)
				{
					_weiboScrollTarget = num2;
				}
				float num3 = _weiboScrollTarget - _weiboScrollY;
				if (Math.Abs(num3) < 0.25f)
				{
					if (_weiboScrollY != _weiboScrollTarget)
					{
						_weiboScrollY = _weiboScrollTarget;
						LayoutWeiboPanelRects();
						flag2 = true;
					}
				}
				else
				{
					float num4 = (_draggingWeiboScroll ? 0.4f : 0.18f);
					_weiboScrollY += num3 * num4;
					LayoutWeiboPanelRects();
					if (!_draggingWeiboScroll)
					{
						Point pt = PointToClient(Cursor.Position);
						_hoverWeiboIdx = HitTestWeiboItem(pt);
					}
					flag = true;
					flag2 = true;
				}
			}
			if (!flag)
			{
				_animTimer.Stop();
			}
			if (flag2)
			{
				RenderLayered();
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			if (_panelMode >= (PanelMode)4 && DesktopTools.HandleCustomPanelMouseWheel((int)_panelMode, e.Delta, this))
			{
				RenderLayered();
				return;
			}
			if (_panelMode == PanelMode.Weibo && _weiboItems.Count > 0)
			{
				float num = WeiboMaxScrollY();
				if (!(num <= 0.5f))
				{
					float num2 = 0f - (float)e.Delta / 120f;
					float num3 = num2 * 60.0000038f;
					float num4 = _weiboScrollTarget + num3;
					if (num4 < 0f)
					{
						_weiboScrollTarget = 0f;
						_weiboScrollY = Math.Max(-22f, _weiboScrollY + num3 * 0.16f);
					}
					else if (num4 > num)
					{
						_weiboScrollTarget = num;
						_weiboScrollY = Math.Min(num + 22f, _weiboScrollY + num3 * 0.16f);
					}
					else
					{
						_weiboScrollTarget = num4;
					}
					LayoutWeiboPanelRects();
					EnsureAnimTimer();
					RenderLayered();
				}
			}
			else if (_panelMode == PanelMode.Shutdown && !_sdActive)
			{
				ShutdownHitId shutdownHitId = HitTestShutdownControl(e.Location);
				int num5 = ((e.Delta > 0) ? 1 : (-1));
				switch (shutdownHitId)
				{
				case ShutdownHitId.HourMinus:
				case ShutdownHitId.HourBox:
				case ShutdownHitId.HourPlus:
					_sdHour = (_sdHour + num5 + 24) % 24;
					RenderLayered();
					break;
				case ShutdownHitId.MinMinus:
				case ShutdownHitId.MinBox:
				case ShutdownHitId.MinPlus:
					_sdMinute = (_sdMinute + num5 + 60) % 60;
					RenderLayered();
					break;
				}
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				_mouseDown = true;
				_dragging = false;
				_resizing = false;
				_dragStartScreen = Cursor.Position;
				_formStartLocation = base.Location;
				base.Capture = true;
				ResizeEdge resizeEdge = HitTestResizeEdge(e.Location);
				if (resizeEdge != 0)
				{
					_resizing = true;
					_activeResizeEdge = resizeEdge;
					_resizeStartCardW = _cardW;
					_resizeStartRight = base.Left + base.Width;
					_resizeStartBottom = base.Top + base.Height;
					return;
				}
				_downOnSwitch = GetSwitchHitRect().Contains(e.Location);
				_downOnToggleBar = !_downOnSwitch && GetToggleBarHitRect().Contains(e.Location);
				_downOnWeiboBtn = !_downOnSwitch && !_downOnToggleBar && GetWeiboBtnHitRect().Contains(e.Location);
				_downOnShutdownBtn = !_downOnSwitch && !_downOnToggleBar && !_downOnWeiboBtn && GetShutdownBtnHitRect().Contains(e.Location);
				DesktopTools.HandleMouseDown(e.Location, _downOnSwitch || _downOnToggleBar || _downOnWeiboBtn || _downOnShutdownBtn);
				_downOnMonitor = !_downOnSwitch && !DesktopTools.IsDownOnAnyExtra() && !_downOnToggleBar && !_downOnWeiboBtn && !_downOnShutdownBtn && GetMonitorHitRect().Contains(e.Location);
				if (_panelMode == PanelMode.Weibo && !_weiboScrollTrackRect.IsEmpty && RectangleF.Inflate(_weiboScrollTrackRect, Sf(4f), Sf(2f)).Contains(e.Location))
				{
					_draggingWeiboScroll = true;
					_weiboScrollGrabY = e.Location.Y;
					_weiboScrollStartY = _weiboScrollTarget;
					if (!_weiboScrollThumbRect.Contains(e.Location))
					{
						float num = WeiboMaxScrollY();
						float num2 = _weiboScrollThumbRect.Height;
						float num3 = Math.Max(1f, _weiboScrollTrackRect.Height - num2);
						float num4 = ((float)e.Location.Y - _weiboScrollTrackRect.Y - num2 / 2f) / num3;
						_weiboScrollTarget = Math.Max(0f, Math.Min(num, num4 * num));
						_weiboScrollStartY = _weiboScrollTarget;
						EnsureAnimTimer();
						RenderLayered();
					}
					return;
				}
				bool flag = _downOnSwitch || _downOnToggleBar || _downOnWeiboBtn || _downOnShutdownBtn || DesktopTools.IsDownOnAnyExtra() || _downOnMonitor;
				_downOnWeiboRefresh = !flag && _panelMode == PanelMode.Weibo && !_weiboRefreshRect.IsEmpty && _weiboRefreshRect.Contains(e.Location);
				_downWeiboIdx = ((!flag && !_downOnWeiboRefresh) ? HitTestWeiboItem(e.Location) : (-1));
				_downSdId = ((!flag && !_downOnWeiboRefresh && _downWeiboIdx < 0) ? HitTestShutdownControl(e.Location) : ShutdownHitId.None);
				if (_sdEditField != 0 && _downSdId != ShutdownHitId.HourBox && _downSdId != ShutdownHitId.MinBox)
				{
					CommitShutdownEdit(true);
				}
				_downWinIndex = ((!flag && !_downOnWeiboRefresh && _downWeiboIdx < 0 && _downSdId == ShutdownHitId.None) ? HitTestWindowButton(e.Location) : (-1));
				_downOnWinClose = _downWinIndex >= 0 && _downWinIndex < _windows.Count && _windows[_downWinIndex].CloseRect.Contains(e.Location);
				if (_downWinIndex >= 0 && !_downOnWinClose)
				{
					RectangleF hitRect = _windows[_downWinIndex].HitRect;
					_reorderGrabOffset = new PointF((float)e.Location.X - hitRect.X, (float)e.Location.Y - hitRect.Y);
					_reorderMouseClient = e.Location;
				}
			}
			else if (e.Button == MouseButtons.Middle)
			{
				int num5 = HitTestWindowButton(e.Location);
				if (num5 >= 0 && num5 < _windows.Count)
				{
					TryCloseTargetWindow(_windows[num5].Hwnd);
				}
			}
			else if (e.Button == MouseButtons.Right)
			{
				int num6 = HitTestWindowButton(e.Location);
				NativeMethods.SetForegroundWindow(base.Handle);
				if (num6 >= 0 && num6 < _windows.Count)
				{
					TaskbarWindowInfo taskbarWindowInfo = _windows[num6];
					_contextWinHwnd = taskbarWindowInfo.Hwnd;
					string text = ((taskbarWindowInfo.Title.Length > 28) ? (taskbarWindowInfo.Title.Substring(0, 28) + "…") : taskbarWindowInfo.Title);
					string text2 = (taskbarWindowInfo.IsForeground ? " [当前]" : (taskbarWindowInfo.IsMinimized ? " [已最小化]" : " [已打开]"));
					_miWinTitle.Text = text + text2;
					_miWinMin.Enabled = !taskbarWindowInfo.IsMinimized;
					_winMenu.Show(Cursor.Position);
				}
				else
				{
					_menu.Show(Cursor.Position);
				}
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (DesktopTools.HandleDragMove(e.Location))
			{
				return;
			}
			if (_resizing)
			{
				int num = Cursor.Position.X - _dragStartScreen.X;
				int num2 = (int)Math.Round((float)num / _scale);
				bool flag = false;
				if ((_activeResizeEdge & ResizeEdge.Right) != 0)
				{
					int num3 = Math.Max(DesktopTools.ComputeMinCardWidth(VisibleTunSwitch, VisibleWinBtn, VisibleWeiboBtn, VisibleShutdownBtn), Math.Min(1280, _resizeStartCardW + num2));
					if (num3 != _cardW)
					{
						_cardW = num3;
						flag = true;
					}
				}
				else if ((_activeResizeEdge & ResizeEdge.Left) != 0)
				{
					int num4 = Math.Max(DesktopTools.ComputeMinCardWidth(VisibleTunSwitch, VisibleWinBtn, VisibleWeiboBtn, VisibleShutdownBtn), Math.Min(1280, _resizeStartCardW - num2));
					if (num4 != _cardW)
					{
						_cardW = num4;
						flag = true;
					}
				}
				if (flag)
				{
					int activePanelLogicalHeight = GetActivePanelLogicalHeight();
					int num5 = CurrentHeaderH + ((activePanelLogicalHeight > 0) ? (1 + activePanelLogicalHeight) : 0);
					int num6 = S(_cardW + 16);
					int num7 = S(num5 + 6 + 10);
					int num8 = (((_activeResizeEdge & ResizeEdge.Left) != 0) ? (_resizeStartRight - num6) : base.Left);
					int num9 = (_panelAboveHeader ? (_resizeStartBottom - num7) : base.Top);
					base.Size = new Size(num6, num7);
					base.Location = new Point(num8, num9);
					ClampToScreen();
					LayoutWindowButtonRects();
					RenderLayered();
				}
				return;
			}
			if (_draggingWeiboScroll)
			{
				float num10 = WeiboMaxScrollY();
				if (num10 > 0.5f && !_weiboScrollTrackRect.IsEmpty)
				{
					float num11 = Math.Max(1f, _weiboScrollTrackRect.Height - _weiboScrollThumbRect.Height);
					float num12 = (float)e.Location.Y - _weiboScrollGrabY;
					float val = _weiboScrollStartY + num12 / num11 * num10;
					_weiboScrollTarget = Math.Max(0f, Math.Min(num10, val));
					EnsureAnimTimer();
				}
				return;
			}
			if (_mouseDown)
			{
				Point position = Cursor.Position;
				int num13 = position.X - _dragStartScreen.X;
				int num14 = position.Y - _dragStartScreen.Y;
				if (_downWinIndex >= 0 && !_downOnWinClose)
				{
					if (!_reorderingWin && (Math.Abs(num13) > 5 || Math.Abs(num14) > 5))
					{
						_reorderingWin = true;
						_reorderWinIndex = _downWinIndex;
						_hoverWinIndex = -1;
						_hoverWinCloseIndex = -1;
						Cursor = Cursors.SizeAll;
					}
					if (_reorderingWin && _reorderWinIndex >= 0 && _reorderWinIndex < _windows.Count)
					{
						_reorderMouseClient = e.Location;
						int num15 = HitTestWindowSlotForReorder(e.Location);
						if (num15 >= 0 && num15 != _reorderWinIndex)
						{
							TaskbarWindowInfo taskbarWindowInfo = _windows[_reorderWinIndex];
							_windows.RemoveAt(_reorderWinIndex);
							_windows.Insert(num15, taskbarWindowInfo);
							_taskbar.MoveWindowOrder(taskbarWindowInfo.Hwnd, num15);
							_reorderWinIndex = num15;
							_lastWindowSignature = "";
							LayoutWindowButtonRects();
						}
						RenderLayered();
					}
				}
				else
				{
					if (!_dragging && !_settings.Locked && _downSdId == ShutdownHitId.None && !_downOnWeiboRefresh && _downWeiboIdx < 0 && (Math.Abs(num13) > 5 || Math.Abs(num14) > 5))
					{
						_dragging = true;
					}
					if (_dragging && !_settings.Locked)
					{
						base.Location = new Point(_formStartLocation.X + num13, _formStartLocation.Y + num14);
					}
				}
				return;
			}
			ResizeEdge resizeEdge = HitTestResizeEdge(e.Location);
			bool flag2 = resizeEdge == ResizeEdge.None && GetSwitchHitRect().Contains(e.Location);
			bool flag3 = resizeEdge == ResizeEdge.None && !flag2 && GetToggleBarHitRect().Contains(e.Location);
			bool flag4 = resizeEdge == ResizeEdge.None && !flag2 && !flag3 && GetWeiboBtnHitRect().Contains(e.Location);
			bool flag5 = resizeEdge == ResizeEdge.None && !flag2 && !flag3 && !flag4 && GetShutdownBtnHitRect().Contains(e.Location);
			bool flag6 = DesktopTools.UpdateHover(e.Location, resizeEdge != 0 || flag2 || flag3 || flag4 || flag5);
			bool flag7 = resizeEdge == ResizeEdge.None && !DesktopTools.IsHoveringAnyExtra() && !flag2 && !flag3 && !flag4 && !flag5 && GetMonitorHitRect().Contains(e.Location);
			bool flag8 = flag2 || flag3 || flag4 || flag5 || DesktopTools.IsHoveringAnyExtra() || flag7;
			bool flag9 = resizeEdge == ResizeEdge.None && !flag8 && _panelMode == PanelMode.Weibo && !_weiboRefreshRect.IsEmpty && _weiboRefreshRect.Contains(e.Location);
			int num16 = ((resizeEdge == ResizeEdge.None && !flag8 && !flag9) ? HitTestWeiboItem(e.Location) : (-1));
			ShutdownHitId shutdownHitId = ((resizeEdge == ResizeEdge.None && !flag8 && !flag9 && num16 < 0) ? HitTestShutdownControl(e.Location) : ShutdownHitId.None);
			int num17 = ((resizeEdge == ResizeEdge.None && !flag8 && !flag9 && num16 < 0 && shutdownHitId == ShutdownHitId.None) ? HitTestWindowButton(e.Location) : (-1));
			int num18 = ((num17 >= 0 && num17 < _windows.Count && _windows[num17].CloseRect.Contains(e.Location)) ? num17 : (-1));
			bool flag10 = GetCardRect().Contains(e.Location);
			if (resizeEdge != _hoverResizeEdge || flag2 != _hoverSwitch || flag3 != _hoverToggleBarBtn || flag4 != _hoverWeiboBtn || flag5 != _hoverShutdownBtn || flag7 != _hoverMonitor || flag9 != _hoverWeiboRefresh || num16 != _hoverWeiboIdx || shutdownHitId != _hoverSdId || num17 != _hoverWinIndex || num18 != _hoverWinCloseIndex || flag10 != _hoverCard || flag6)
			{
				_hoverResizeEdge = resizeEdge;
				_hoverSwitch = flag2;
				_hoverToggleBarBtn = flag3;
				_hoverWeiboBtn = flag4;
				_hoverShutdownBtn = flag5;
				_hoverMonitor = flag7;
				_hoverWeiboRefresh = flag9;
				_hoverWeiboIdx = num16;
				_hoverSdId = shutdownHitId;
				_hoverWinIndex = num17;
				_hoverWinCloseIndex = num18;
				_hoverCard = flag10;
				bool flag11 = shutdownHitId != ShutdownHitId.None;
				if (resizeEdge != 0)
				{
					Cursor = CursorForResizeEdge(resizeEdge);
				}
				else if (shutdownHitId == ShutdownHitId.HourBox || shutdownHitId == ShutdownHitId.MinBox)
				{
					Cursor = Cursors.IBeam;
				}
				else if (flag2 || flag3 || flag4 || flag5 || DesktopTools.IsHoveringAnyExtra() || flag7 || flag9 || num16 >= 0 || flag11 || num17 >= 0)
				{
					Cursor = Cursors.Hand;
				}
				else
				{
					Cursor = Cursors.Default;
				}
				DesktopTools.UpdateHeaderTooltip(this, _hoverToggleBarBtn, _hoverWeiboBtn, _hoverShutdownBtn);
				RenderLayered();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (e.Button != MouseButtons.Left || !_mouseDown)
			{
				return;
			}
			bool resizing = _resizing;
			bool reorderingWin = _reorderingWin;
			bool dragging = _dragging;
			bool draggingWeiboScroll = _draggingWeiboScroll;
			bool flag = !resizing && !reorderingWin && !dragging && !draggingWeiboScroll;
			bool flag2 = flag && _downOnSwitch && GetSwitchHitRect().Contains(e.Location);
			bool flag3 = flag && _downOnToggleBar && GetToggleBarHitRect().Contains(e.Location);
			bool flag4 = flag && _downOnWeiboBtn && GetWeiboBtnHitRect().Contains(e.Location);
			bool flag5 = flag && _downOnShutdownBtn && GetShutdownBtnHitRect().Contains(e.Location);
			bool flag6 = flag && _downOnMonitor && GetMonitorHitRect().Contains(e.Location);
			bool flag7 = flag && _downOnWeiboRefresh && !_weiboRefreshRect.IsEmpty && _weiboRefreshRect.Contains(e.Location);
			int num = ((flag && _downWeiboIdx >= 0 && HitTestWeiboItem(e.Location) == _downWeiboIdx) ? _downWeiboIdx : (-1));
			ShutdownHitId shutdownHitId = ((flag && _downSdId != 0 && HitTestShutdownControl(e.Location) == _downSdId) ? _downSdId : ShutdownHitId.None);
			int num2 = ((flag && _downWinIndex >= 0 && HitTestWindowButton(e.Location) == _downWinIndex) ? _downWinIndex : (-1));
			bool flag8 = num2 >= 0 && _downOnWinClose && num2 < _windows.Count && _windows[num2].CloseRect.Contains(e.Location);
			int num3 = DesktopTools.FinishMouseUp(e.Location, flag);
			_mouseDown = false;
			_resizing = false;
			_reorderingWin = false;
			_draggingWeiboScroll = false;
			_reorderWinIndex = -1;
			_activeResizeEdge = ResizeEdge.None;
			_dragging = false;
			_downOnSwitch = false;
			_downOnMonitor = false;
			_downOnWeiboBtn = false;
			_downOnShutdownBtn = false;
			_downOnToggleBar = false;
			_downOnWeiboRefresh = false;
			_downWeiboIdx = -1;
			_downSdId = ShutdownHitId.None;
			_downWinIndex = -1;
			_downOnWinClose = false;
			base.Capture = false;
			Cursor = Cursors.Default;
			if (draggingWeiboScroll)
			{
				RenderLayered();
				return;
			}
			if (reorderingWin)
			{
				LayoutWindowButtonRects();
				RenderLayered();
				return;
			}
			if (resizing)
			{
				ClampToScreen();
				LayoutWindowButtonRects();
				SaveLayoutSettings();
				RenderLayered();
				return;
			}
			if (dragging)
			{
				bool panelAboveHeader = _panelAboveHeader;
				float scale = _scale;
				UpdatePanelDirection();
				UpdateScaleAndGeometry(false);
				SnapToEdges();
				LayoutWindowButtonRects();
				SaveLayoutSettings();
				if (panelAboveHeader != _panelAboveHeader || Math.Abs(scale - _scale) > 0.01f)
				{
					RenderLayered();
				}
				return;
			}
			if (flag2)
			{
				TriggerTunToggle();
				return;
			}
			if (flag3)
			{
				ToggleWindowBar();
				return;
			}
			if (flag4)
			{
				ToggleWeiboPanel();
				return;
			}
			if (flag5)
			{
				ToggleShutdownPanel();
				return;
			}
			if (num3 != 0)
			{
				DesktopTools.ExecuteExtraButton(num3, this);
				return;
			}
			if (flag6)
			{
				ToggleMonitorMode();
				return;
			}
			if (flag7)
			{
				FetchWeiboHotAsync();
				return;
			}
			if (num >= 0 && num < _weiboItems.Count)
			{
				try
				{
					ProcessStartInfo processStartInfo = new ProcessStartInfo(_weiboItems[num].Url);
					processStartInfo.UseShellExecute = true;
					Process.Start(processStartInfo);
					_hoverWeiboIdx = -1;
					if (_panelMode == PanelMode.Weibo)
					{
						ToggleWeiboPanel();
					}
					return;
				}
				catch
				{
					return;
				}
			}
			if (shutdownHitId != 0)
			{
				HandleShutdownControlClick(shutdownHitId);
			}
			else if (flag8)
			{
				TryCloseTargetWindow(_windows[num2].Hwnd);
			}
			else if (num2 >= 0)
			{
				HandleWindowButtonClick(num2);
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hoverResizeEdge != 0 || _hoverSwitch || _hoverMonitor || _hoverWeiboBtn || _hoverShutdownBtn || _hoverToggleBarBtn || _hoverWeiboRefresh || _hoverWeiboIdx >= 0 || _hoverSdId != 0 || _hoverWinIndex >= 0 || _hoverWinCloseIndex >= 0 || _hoverCard || DesktopTools.ClearHover())
			{
				DesktopTools.ClearHover();
				_hoverResizeEdge = ResizeEdge.None;
				_hoverSwitch = false;
				_hoverMonitor = false;
				_hoverWeiboBtn = false;
				_hoverShutdownBtn = false;
				_hoverToggleBarBtn = false;
				_hoverWeiboRefresh = false;
				_hoverWeiboIdx = -1;
				_hoverSdId = ShutdownHitId.None;
				_hoverWinIndex = -1;
				_hoverWinCloseIndex = -1;
				_hoverCard = false;
				Cursor = Cursors.Default;
				RenderLayered();
			}
		}

		private void UpdateTrayIcon()
		{
			if (_trayIcon == null)
			{
				return;
			}
			int num = ((!_hasClash) ? (-1) : (_connected ? ((!_tunEnabled) ? 1 : 2) : 0));
			string text = ((!_hasClash) ? "桌面悬浮助手" : ((!_connected) ? "桌面悬浮助手 - 未连接 Clash" : (_tunEnabled ? "桌面悬浮助手 - TUN 已开启" : "桌面悬浮助手 - TUN 已关闭")));
			if (_trayIcon.Text != text)
			{
				_trayIcon.Text = text;
			}
			if (num != _lastTrayState)
			{
				_lastTrayState = num;
				Icon lastTrayIcon = CreateDynamicTrayIcon(num);
				_trayIcon.Icon = lastTrayIcon;
				if (_lastTrayIcon != null)
				{
					_lastTrayIcon.Dispose();
				}
				_lastTrayIcon = lastTrayIcon;
			}
		}

		private static Icon CreateDynamicTrayIcon(int state)
		{
			using (Bitmap bitmap = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
			{
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.SmoothingMode = SmoothingMode.AntiAlias;
					graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
					graphics.Clear(Color.Transparent);
					bool flag = false;
					try
					{
						using (Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
						{
							if (icon != null)
							{
								using (Bitmap image = icon.ToBitmap())
								{
									graphics.DrawImage(image, 0, 0, 32, 32);
								}
								flag = true;
							}
						}
					}
					catch
					{
					}
					if (!flag)
					{
						using (SolidBrush brush = new SolidBrush(Color.FromArgb(99, 102, 241)))
						{
							graphics.FillEllipse(brush, 2, 2, 28, 28);
						}
					}
					if (state >= 0)
					{
						Color color;
						switch (state)
						{
						default:
							color = Color.FromArgb(245, 158, 11);
							break;
						case 1:
							color = Color.FromArgb(148, 163, 184);
							break;
						case 2:
							color = Color.FromArgb(34, 197, 94);
							break;
						}
						Color color2 = color;
						using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(230, 12, 18, 38)))
						{
							graphics.FillEllipse(brush2, 19.5f, 19.5f, 12f, 12f);
						}
						using (SolidBrush brush3 = new SolidBrush(color2))
						{
							graphics.FillEllipse(brush3, 21.5f, 21.5f, 8f, 8f);
						}
					}
					IntPtr hicon = bitmap.GetHicon();
					try
					{
						using (Icon icon2 = Icon.FromHandle(hicon))
						{
							return (Icon)icon2.Clone();
						}
					}
					finally
					{
						NativeMethods.DestroyIcon(hicon);
					}
				}
			}
		}

		private void RenderLayered()
		{
			if (!base.IsHandleCreated || !base.Visible || base.Width <= 0 || base.Height <= 0)
			{
				return;
			}
			using (Bitmap bitmap = new Bitmap(base.Width, base.Height, PixelFormat.Format32bppPArgb))
			{
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.SmoothingMode = SmoothingMode.AntiAlias;
					graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
					graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
					graphics.Clear(Color.Transparent);
					DrawWidget(graphics);
				}
				ApplyLayeredBitmap(bitmap);
			}
		}

		private int GlassAlpha(int baseOpaqueAlpha)
		{
			double val = ((double)_settings.OpacityPercent - 40.0) / 60.0;
			val = Math.Max(0.0, Math.Min(1.0, val));
			double num = 0.34 + 0.66 * val;
			return Math.Max(40, Math.Min(255, (int)Math.Round((double)baseOpaqueAlpha * num)));
		}

		private byte WindowConstantAlpha()
		{
			double val = ((double)_settings.OpacityPercent - 40.0) / 60.0;
			val = Math.Max(0.0, Math.Min(1.0, val));
			int val2 = (int)Math.Round(210.0 + 45.0 * val);
			return (byte)Math.Max(180, Math.Min(255, val2));
		}

		private void DrawWidget(Graphics g)
		{
			ThemePalette currentTheme = CurrentTheme;
			bool flag = !currentTheme.IsLight;
			RectangleF cardRect = GetCardRect();
			bool flag2 = _panelMode != PanelMode.None;
			float radius = ((flag2 || IsCompactHeader) ? Sf(14f) : (cardRect.Height / 2f));
			double num = 0.45 + 0.55 * ((double)_settings.OpacityPercent / 100.0);
			for (int num2 = 4; num2 >= 1; num2--)
			{
				float num3 = Sf((float)num2 * 1.15f);
				float num4 = Sf((float)num2 * 0.7f + 0.5f);
				RectangleF rect = new RectangleF(cardRect.X - num3 * 0.45f, cardRect.Y + num4 - num3 * 0.15f, cardRect.Width + num3 * 0.9f, cardRect.Height + num3 * 0.55f);
				int num5 = (flag ? (12 + (5 - num2) * 6) : (8 + (5 - num2) * 5));
				int alpha = Math.Max(3, (int)Math.Round((double)num5 * num));
				float radius2 = ((flag2 || IsCompactHeader) ? Math.Min(Sf(16f), rect.Height / 2f) : (rect.Height / 2f));
				using (GraphicsPath path = CreateRoundedRect(rect, radius2))
				{
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0)))
					{
						g.FillPath(brush, path);
					}
				}
			}
			using (GraphicsPath path2 = CreateRoundedRect(cardRect, radius))
			{
				int alpha2 = GlassAlpha(_hoverCard ? 250 : 244);
				int alpha3 = GlassAlpha(_hoverCard ? 252 : 246);
				Color color = Color.FromArgb(alpha2, currentTheme.CardTop);
				Color color2 = Color.FromArgb(alpha3, currentTheme.CardBottom);
				using (LinearGradientBrush brush2 = new LinearGradientBrush(cardRect, color, color2, LinearGradientMode.Vertical))
				{
					g.FillPath(brush2, path2);
				}
				bool flag3 = _resizing || _hoverResizeEdge != ResizeEdge.None;
				Color color3 = (flag3 ? Color.FromArgb(175, currentTheme.AccentBright) : (_hoverCard ? currentTheme.CardBorderHover : currentTheme.CardBorder));
				using (Pen pen = new Pen(color3, Math.Max(1f, Sf(flag3 ? 1.3f : 1f))))
				{
					g.DrawPath(pen, path2);
				}
			}
			if (flag2)
			{
				RectangleF activePanelRect = GetActivePanelRect();
				if (_panelMode == PanelMode.Windows)
				{
					DrawWindowPanel(g, activePanelRect, currentTheme);
				}
				else if (_panelMode == PanelMode.Weibo)
				{
					DrawWeiboPanel(g, activePanelRect, currentTheme);
				}
				else if (_panelMode == PanelMode.Shutdown)
				{
					DrawShutdownPanel(g, activePanelRect, currentTheme);
				}
				else if (_panelMode >= (PanelMode)4)
				{
					DesktopTools.DrawCustomPanel((int)_panelMode, g, activePanelRect, currentTheme.IsLight, currentTheme.Divider, currentTheme.TextPrimary, currentTheme.TextSecondary, currentTheme.Accent, currentTheme.AccentBright, _scale);
				}
				float num6 = (_panelAboveHeader ? activePanelRect.Bottom : (activePanelRect.Top - Sf(0.5f)));
				using (Pen pen2 = new Pen(currentTheme.Divider, Math.Max(1f, Sf(1f))))
				{
					g.DrawLine(pen2, cardRect.X + Sf(10f), num6, cardRect.Right - Sf(10f), num6);
				}
			}
			DrawHeaderBar(g, GetHeaderRect(), currentTheme);
		}

		private void DrawWindowPanel(Graphics g, RectangleF panel, ThemePalette th)
		{
			if (_windows.Count == 0)
			{
				using (Font font = new Font("Microsoft YaHei UI", Sf(10.5f), FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush = new SolidBrush(th.TextMuted))
					{
						StringFormat stringFormat = new StringFormat();
						stringFormat.Alignment = StringAlignment.Center;
						stringFormat.LineAlignment = StringAlignment.Center;
						using (StringFormat format = stringFormat)
						{
							g.DrawString("当前任务栏暂无打开的程序窗口", font, brush, panel, format);
							return;
						}
					}
				}
			}
			using (Font titleFont = new Font("Microsoft YaHei UI", Sf(10.8f), FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (Font activeTitleFont = new Font("Microsoft YaHei UI", Sf(10.8f), FontStyle.Bold, GraphicsUnit.Pixel))
				{
					StringFormat stringFormat2 = new StringFormat(StringFormat.GenericTypographic);
					stringFormat2.Alignment = StringAlignment.Near;
					stringFormat2.LineAlignment = StringAlignment.Center;
					stringFormat2.Trimming = StringTrimming.EllipsisCharacter;
					stringFormat2.FormatFlags = StringFormatFlags.NoWrap;
					using (StringFormat sf = stringFormat2)
					{
						for (int i = 0; i < _windows.Count; i++)
						{
							TaskbarWindowInfo taskbarWindowInfo = _windows[i];
							RectangleF hitRect = taskbarWindowInfo.HitRect;
							if (hitRect.IsEmpty)
							{
								continue;
							}
							if (_reorderingWin && i == _reorderWinIndex)
							{
								using (GraphicsPath path = CreateRoundedRect(hitRect, Sf(7f)))
								{
									using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(th.IsLight ? 24 : 30, th.AccentBright)))
									{
										using (Pen pen = new Pen(Color.FromArgb(150, th.AccentBright), Math.Max(1f, Sf(1.2f))))
										{
											pen.DashStyle = DashStyle.Dash;
											g.FillPath(brush2, path);
											g.DrawPath(pen, path);
										}
									}
								}
							}
							else
							{
								bool hovered = !_reorderingWin && i == _hoverWinIndex;
								DrawSingleWindowButton(g, taskbarWindowInfo, hitRect, th, hovered, i == _hoverWinCloseIndex, false, titleFont, activeTitleFont, sf);
							}
						}
						if (!_reorderingWin || _reorderWinIndex < 0 || _reorderWinIndex >= _windows.Count)
						{
							return;
						}
						TaskbarWindowInfo taskbarWindowInfo2 = _windows[_reorderWinIndex];
						RectangleF hitRect2 = taskbarWindowInfo2.HitRect;
						if (hitRect2.IsEmpty)
						{
							return;
						}
						float val = (float)_reorderMouseClient.X - _reorderGrabOffset.X;
						float val2 = (float)_reorderMouseClient.Y - _reorderGrabOffset.Y;
						val = Math.Max(panel.X + Sf(2f), Math.Min(panel.Right - hitRect2.Width - Sf(2f), val));
						val2 = Math.Max(panel.Y + Sf(2f), Math.Min(panel.Bottom - hitRect2.Height - Sf(2f), val2));
						RectangleF r = new RectangleF(val, val2, hitRect2.Width, hitRect2.Height);
						RectangleF rect = new RectangleF(r.X, r.Y + Sf(3f), r.Width, r.Height);
						using (GraphicsPath path2 = CreateRoundedRect(rect, Sf(7f)))
						{
							using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(95, 0, 0, 0)))
							{
								g.FillPath(brush3, path2);
							}
						}
						DrawSingleWindowButton(g, taskbarWindowInfo2, r, th, false, false, true, titleFont, activeTitleFont, sf);
					}
				}
			}
		}

		private void DrawSingleWindowButton(Graphics g, TaskbarWindowInfo w, RectangleF r, ThemePalette th, bool hovered, bool closeHover, bool isGhost, Font titleFont, Font activeTitleFont, StringFormat sf)
		{
			bool flag = !th.IsLight;
			bool flag2 = w.IsForeground && !w.IsMinimized;
			bool isMinimized = w.IsMinimized;
			Color color;
			Color color2;
			Color color3;
			if (isGhost)
			{
				color = Color.FromArgb(240, th.CardTop);
				color2 = Color.FromArgb(225, th.AccentBright);
				color3 = th.TextPrimary;
			}
			else if (flag2)
			{
				color = Color.FromArgb((!flag) ? (hovered ? 52 : 34) : (hovered ? 96 : 74), th.Accent);
				color2 = Color.FromArgb(hovered ? 215 : 165, th.AccentBright);
				color3 = (flag ? th.TextPrimary : th.AccentBright);
			}
			else if (isMinimized)
			{
				color = (flag ? Color.FromArgb(hovered ? 36 : 12, 255, 255, 255) : Color.FromArgb(hovered ? 24 : 9, 15, 23, 42));
				color2 = (flag ? Color.FromArgb(hovered ? 54 : 18, 255, 255, 255) : Color.FromArgb(hovered ? 38 : 14, 15, 23, 42));
				color3 = (hovered ? th.TextSecondary : th.TextMuted);
			}
			else
			{
				color = (flag ? Color.FromArgb(hovered ? 46 : 22, 255, 255, 255) : Color.FromArgb(hovered ? 30 : 15, 15, 23, 42));
				color2 = (flag ? Color.FromArgb(hovered ? 70 : 28, 255, 255, 255) : Color.FromArgb(hovered ? 48 : 22, 15, 23, 42));
				color3 = th.TextPrimary;
			}
			using (GraphicsPath path = CreateRoundedRect(r, Sf(7f)))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					using (Pen pen = new Pen(color2, Math.Max(1f, Sf(isGhost ? 1.4f : 1f))))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
			if (flag2 && !isGhost)
			{
				float num = Sf(2.6f);
				float num2 = Sf(13f);
				RectangleF rect = new RectangleF(r.X + Sf(2.5f), r.Y + (r.Height - num2) / 2f, num, num2);
				using (GraphicsPath path2 = CreateRoundedRect(rect, num / 2f))
				{
					using (SolidBrush brush2 = new SolidBrush(th.AccentBright))
					{
						g.FillPath(brush2, path2);
					}
				}
			}
			float num3 = Sf(14f);
			float num4 = r.X + Sf((flag2 && !isGhost) ? 7.5f : 6.5f);
			float num5 = r.Y + (r.Height - num3) / 2f;
			Bitmap iconBitmap = _taskbar.GetIconBitmap(w.Hwnd, w.Pid);
			if (iconBitmap != null)
			{
				if (isMinimized && !hovered && !isGhost)
				{
					using (ImageAttributes imageAttributes = new ImageAttributes())
					{
						imageAttributes.SetColorMatrix(new ColorMatrix
						{
							Matrix33 = 0.58f
						}, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
						g.DrawImage(iconBitmap, Rectangle.Round(new RectangleF(num4, num5, num3, num3)), 0, 0, iconBitmap.Width, iconBitmap.Height, GraphicsUnit.Pixel, imageAttributes);
					}
				}
				else
				{
					g.DrawImage(iconBitmap, num4, num5, num3, num3);
				}
			}
			else
			{
				using (SolidBrush brush3 = new SolidBrush(th.TextMuted))
				{
					g.FillEllipse(brush3, num4 + Sf(2f), num5 + Sf(2f), num3 - Sf(4f), num3 - Sf(4f));
				}
			}
			float num6 = r.Y + r.Height / 2f;
			float num7 = Sf(16f);
			RectangleF rect2 = new RectangleF(r.Right - num7 - Sf(3.5f), r.Y + (r.Height - num7) / 2f, num7, num7);
			if (hovered && !isGhost)
			{
				Color color4 = (closeHover ? Color.FromArgb(225, 239, 68, 68) : (flag ? Color.FromArgb(30, 255, 255, 255) : Color.FromArgb(22, 15, 23, 42)));
				Color color5 = (closeHover ? Color.White : th.TextSecondary);
				using (SolidBrush brush4 = new SolidBrush(color4))
				{
					g.FillEllipse(brush4, rect2);
				}
				float num8 = Sf(4.6f);
				using (Pen pen2 = new Pen(color5, Math.Max(1.3f, Sf(1.5f))))
				{
					pen2.StartCap = LineCap.Round;
					pen2.EndCap = LineCap.Round;
					g.DrawLine(pen2, rect2.Left + num8, rect2.Top + num8, rect2.Right - num8, rect2.Bottom - num8);
					g.DrawLine(pen2, rect2.Right - num8, rect2.Top + num8, rect2.Left + num8, rect2.Bottom - num8);
				}
			}
			else
			{
				float num9 = rect2.X + rect2.Width / 2f;
				if (flag2)
				{
					float num10 = Sf(5.5f);
					using (SolidBrush brush5 = new SolidBrush(Color.FromArgb(90, th.AccentBright)))
					{
						g.FillEllipse(brush5, num9 - num10 / 2f - Sf(2f), num6 - num10 / 2f - Sf(2f), num10 + Sf(4f), num10 + Sf(4f));
					}
					using (SolidBrush brush6 = new SolidBrush(th.AccentBright))
					{
						g.FillEllipse(brush6, num9 - num10 / 2f, num6 - num10 / 2f, num10, num10);
					}
				}
				else if (isMinimized)
				{
					using (Pen pen3 = new Pen(Color.FromArgb(150, th.TextMuted), Math.Max(1.3f, Sf(1.4f))))
					{
						pen3.StartCap = LineCap.Round;
						pen3.EndCap = LineCap.Round;
						g.DrawLine(pen3, num9 - Sf(3f), num6, num9 + Sf(3f), num6);
					}
				}
				else
				{
					float num11 = Sf(5f);
					using (SolidBrush brush7 = new SolidBrush(Color.FromArgb(34, 197, 94)))
					{
						g.FillEllipse(brush7, num9 - num11 / 2f, num6 - num11 / 2f, num11, num11);
					}
				}
			}
			float num12 = num4 + num3 + Sf(5f);
			float num13 = rect2.Left - Sf(2.5f) - num12;
			if (num13 > Sf(10f))
			{
				using (SolidBrush brush8 = new SolidBrush(color3))
				{
					g.DrawString(w.Title, (flag2 || isGhost) ? activeTitleFont : titleFont, brush8, new RectangleF(num12, r.Y, num13, r.Height), sf);
				}
			}
		}

		private void DrawWeiboPanel(Graphics g, RectangleF panel, ThemePalette th)
		{
			bool flag = !th.IsLight;
			float num = Sf(10f);
			Color baseColor = Color.FromArgb(249, 115, 22);
			Color color = Color.FromArgb(239, 68, 68);
			using (Font font = new Font("Microsoft YaHei UI", Sf(11f), FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (Font font2 = new Font("Microsoft YaHei UI", Sf(9.4f), FontStyle.Regular, GraphicsUnit.Pixel))
				{
					StringFormat stringFormat = new StringFormat();
					stringFormat.Alignment = StringAlignment.Near;
					stringFormat.LineAlignment = StringAlignment.Center;
					using (StringFormat format = stringFormat)
					{
						StringFormat stringFormat2 = new StringFormat();
						stringFormat2.Alignment = StringAlignment.Center;
						stringFormat2.LineAlignment = StringAlignment.Center;
						using (StringFormat format2 = stringFormat2)
						{
							using (SolidBrush brush = new SolidBrush(color))
							{
								g.FillEllipse(brush, panel.X + num, panel.Y + Sf(11f), Sf(6.5f), Sf(6.5f));
							}
							using (SolidBrush brush2 = new SolidBrush(th.TextPrimary))
							{
								g.DrawString("微博热搜", font, brush2, new RectangleF(panel.X + num + Sf(10f), panel.Y + Sf(4f), Sf(62f), Sf(21f)), format);
							}
							if (!string.IsNullOrEmpty(_weiboUpdatedText) && _cardW >= 260)
							{
								string s = (_weiboLoading ? "刷新中..." : _weiboUpdatedText);
								using (SolidBrush brush3 = new SolidBrush(th.TextMuted))
								{
									g.DrawString(s, font2, brush3, new RectangleF(panel.X + num + Sf(72f), panel.Y + Sf(4.5f), Sf(85f), Sf(20f)), format);
								}
							}
							if (!_weiboRefreshRect.IsEmpty)
							{
								Color color2 = (flag ? Color.FromArgb(_hoverWeiboRefresh ? 55 : 22, 255, 255, 255) : Color.FromArgb(_hoverWeiboRefresh ? 34 : 14, 15, 23, 42));
								Color color3 = (_hoverWeiboRefresh ? Color.FromArgb(180, baseColor) : th.Divider);
								using (GraphicsPath path = CreateRoundedRect(_weiboRefreshRect, Sf(6f)))
								{
									using (SolidBrush brush4 = new SolidBrush(color2))
									{
										using (Pen pen = new Pen(color3, Math.Max(1f, Sf(1f))))
										{
											using (SolidBrush brush5 = new SolidBrush(_hoverWeiboRefresh ? th.TextPrimary : th.TextSecondary))
											{
												g.FillPath(brush4, path);
												g.DrawPath(pen, path);
												g.DrawString(_weiboLoading ? "···" : "刷新", font2, brush5, _weiboRefreshRect, format2);
											}
										}
									}
								}
							}
							float num2 = panel.Y + Sf(28f);
							using (Pen pen2 = new Pen(Color.FromArgb(flag ? 22 : 18, th.TextMuted), Math.Max(1f, Sf(0.9f))))
							{
								g.DrawLine(pen2, panel.X + num, num2, panel.Right - num, num2);
							}
						}
					}
				}
			}
			RectangleF layoutRectangle = new RectangleF(panel.X + num, panel.Y + Sf(32f), panel.Width - num * 2f, panel.Height - Sf(38f));
			if (_weiboLoading && _weiboItems.Count == 0)
			{
				using (Font font3 = new Font("Microsoft YaHei UI", Sf(11f), FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush6 = new SolidBrush(th.TextMuted))
					{
						StringFormat stringFormat3 = new StringFormat();
						stringFormat3.Alignment = StringAlignment.Center;
						stringFormat3.LineAlignment = StringAlignment.Center;
						using (StringFormat format3 = stringFormat3)
						{
							g.DrawString("正在获取最新微博热搜...", font3, brush6, layoutRectangle, format3);
							return;
						}
					}
				}
			}
			if (_weiboItems.Count == 0)
			{
				string s2 = (string.IsNullOrEmpty(_weiboError) ? "暂无热搜数据，点击右上角刷新" : _weiboError);
				using (Font font4 = new Font("Microsoft YaHei UI", Sf(10.5f), FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush7 = new SolidBrush(Color.FromArgb(245, 158, 11)))
					{
						StringFormat stringFormat4 = new StringFormat();
						stringFormat4.Alignment = StringAlignment.Center;
						stringFormat4.LineAlignment = StringAlignment.Center;
						using (StringFormat format4 = stringFormat4)
						{
							g.DrawString(s2, font4, brush7, layoutRectangle, format4);
							return;
						}
					}
				}
			}
			GraphicsState gstate = g.Save();
			if (!_weiboListClipRect.IsEmpty)
			{
				g.SetClip(_weiboListClipRect);
			}
			using (Font font5 = new Font("Consolas", Sf(10.8f), FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (Font font8 = new Font("Microsoft YaHei UI", Sf(10.8f), FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (Font font7 = new Font("Microsoft YaHei UI", Sf(8.8f), FontStyle.Bold, GraphicsUnit.Pixel))
					{
						using (Font font6 = new Font("Consolas", Sf(9.5f), FontStyle.Regular, GraphicsUnit.Pixel))
						{
							StringFormat stringFormat5 = new StringFormat(StringFormat.GenericTypographic);
							stringFormat5.Alignment = StringAlignment.Near;
							stringFormat5.LineAlignment = StringAlignment.Center;
							stringFormat5.Trimming = StringTrimming.EllipsisCharacter;
							stringFormat5.FormatFlags = StringFormatFlags.NoWrap;
							using (StringFormat format7 = stringFormat5)
							{
								StringFormat stringFormat6 = new StringFormat(StringFormat.GenericTypographic);
								stringFormat6.Alignment = StringAlignment.Far;
								stringFormat6.LineAlignment = StringAlignment.Center;
								using (StringFormat format6 = stringFormat6)
								{
									StringFormat stringFormat7 = new StringFormat();
									stringFormat7.Alignment = StringAlignment.Center;
									stringFormat7.LineAlignment = StringAlignment.Center;
									using (StringFormat format5 = stringFormat7)
									{
										for (int i = 0; i < _weiboItems.Count; i++)
										{
											WeiboHotItem weiboHotItem = _weiboItems[i];
											RectangleF hitRect = weiboHotItem.HitRect;
											if (hitRect.IsEmpty)
											{
												continue;
											}
											bool flag2 = i == _hoverWeiboIdx;
											if (flag2)
											{
												Color color4 = (flag ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(24, 15, 23, 42));
												using (GraphicsPath path2 = CreateRoundedRect(hitRect, Sf(6f)))
												{
													using (SolidBrush brush8 = new SolidBrush(color4))
													{
														g.FillPath(brush8, path2);
													}
												}
											}
											Color color5 = ((weiboHotItem.Rank == 1) ? Color.FromArgb(239, 68, 68) : ((weiboHotItem.Rank == 2) ? Color.FromArgb(249, 115, 22) : ((weiboHotItem.Rank == 3) ? Color.FromArgb(245, 158, 11) : th.TextMuted)));
											float num3 = Sf(22f);
											using (SolidBrush brush9 = new SolidBrush(color5))
											{
												g.DrawString(weiboHotItem.Rank.ToString(), font5, brush9, new RectangleF(hitRect.X + Sf(2f), hitRect.Y, num3, hitRect.Height), format5);
											}
											float num4 = hitRect.Right - Sf(4f);
											if (_cardW >= 340 && weiboHotItem.HotNum > 0)
											{
												string s3 = FormatWeiboHot(weiboHotItem.HotNum);
												float num5 = Sf(42f);
												using (SolidBrush brush10 = new SolidBrush(th.TextMuted))
												{
													g.DrawString(s3, font6, brush10, new RectangleF(num4 - num5, hitRect.Y, num5, hitRect.Height), format6);
												}
												num4 -= num5 + Sf(4f);
											}
											if (!string.IsNullOrEmpty(weiboHotItem.Label))
											{
												string text = ((weiboHotItem.Label.Length > 2) ? weiboHotItem.Label.Substring(0, 1) : weiboHotItem.Label);
												Color color6 = Color.FromArgb(249, 115, 22);
												switch (text)
												{
												case "爆":
													color6 = Color.FromArgb(185, 28, 28);
													break;
												case "沸":
													color6 = Color.FromArgb(220, 38, 38);
													break;
												case "新":
													color6 = Color.FromArgb(14, 165, 233);
													break;
												case "暖":
													color6 = Color.FromArgb(236, 72, 153);
													break;
												case "热":
													color6 = Color.FromArgb(249, 115, 22);
													break;
												}
												float num6 = ((text.Length > 1) ? Sf(24f) : Sf(15f));
												float num7 = Sf(15f);
												RectangleF rectangleF = new RectangleF(num4 - num6, hitRect.Y + (hitRect.Height - num7) / 2f, num6, num7);
												using (GraphicsPath path3 = CreateRoundedRect(rectangleF, Sf(4f)))
												{
													using (SolidBrush brush11 = new SolidBrush(color6))
													{
														using (SolidBrush brush12 = new SolidBrush(Color.White))
														{
															g.FillPath(brush11, path3);
															g.DrawString(text, font7, brush12, rectangleF, format5);
														}
													}
												}
												num4 -= num6 + Sf(5f);
											}
											float num8 = hitRect.X + num3 + Sf(4f);
											float num9 = num4 - num8;
											if (num9 > Sf(20f))
											{
												using (SolidBrush brush13 = new SolidBrush((!flag2) ? th.TextPrimary : (flag ? Color.White : th.Accent)))
												{
													g.DrawString(weiboHotItem.Word, font8, brush13, new RectangleF(num8, hitRect.Y, num9, hitRect.Height), format7);
												}
											}
										}
									}
								}
							}
						}
					}
				}
			}
			g.Restore(gstate);
			if (_weiboScrollTrackRect.IsEmpty || _weiboScrollThumbRect.IsEmpty)
			{
				return;
			}
			using (GraphicsPath path4 = CreateRoundedRect(_weiboScrollTrackRect, Sf(3f)))
			{
				using (SolidBrush brush14 = new SolidBrush(flag ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(18, 15, 23, 42)))
				{
					g.FillPath(brush14, path4);
				}
			}
			Color color7 = (_draggingWeiboScroll ? Color.FromArgb(200, th.AccentBright) : (flag ? Color.FromArgb(105, 255, 255, 255) : Color.FromArgb(85, 15, 23, 42)));
			using (GraphicsPath path5 = CreateRoundedRect(_weiboScrollThumbRect, Sf(2f)))
			{
				using (SolidBrush brush15 = new SolidBrush(color7))
				{
					g.FillPath(brush15, path5);
				}
			}
		}

		private static string FormatWeiboHot(long num)
		{
			if (num >= 10000)
			{
				return ((double)num / 10000.0).ToString("0.0") + "万";
			}
			return num.ToString();
		}

		private void DrawShutdownPanel(Graphics g, RectangleF panel, ThemePalette th)
		{
			bool flag = !th.IsLight;
			float num = Sf(10f);
			Color color = Color.FromArgb(245, 158, 11);
			Color color2 = Color.FromArgb(239, 68, 68);
			using (Font font = new Font("Microsoft YaHei UI", Sf(11f), FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (Font font7 = new Font("Microsoft YaHei UI", Sf(9.8f), FontStyle.Regular, GraphicsUnit.Pixel))
				{
					StringFormat stringFormat = new StringFormat();
					stringFormat.Alignment = StringAlignment.Near;
					stringFormat.LineAlignment = StringAlignment.Center;
					using (StringFormat format2 = stringFormat)
					{
						StringFormat stringFormat2 = new StringFormat();
						stringFormat2.Alignment = StringAlignment.Center;
						stringFormat2.LineAlignment = StringAlignment.Center;
						using (StringFormat format = stringFormat2)
						{
							if (_sdActive)
							{
								TimeSpan timeSpan = _sdTargetTime - DateTime.Now;
								if (timeSpan.TotalSeconds < 0.0)
								{
									timeSpan = TimeSpan.Zero;
								}
								string arg = ((_sdTargetTime.Date == DateTime.Today) ? "今天" : "明天");
								string s = string.Format("定时关机中 · 预计 {0} {1:00}:{2:00} 关机", arg, _sdTargetTime.Hour, _sdTargetTime.Minute);
								using (SolidBrush brush = new SolidBrush(color))
								{
									g.DrawString(s, font, brush, new RectangleF(panel.X + num, panel.Y + Sf(8f), panel.Width - num * 2f, Sf(20f)), format);
								}
								string s2 = string.Format("{0:00} : {1:00} : {2:00}", (int)timeSpan.TotalHours, timeSpan.Minutes, timeSpan.Seconds);
								using (Font font2 = new Font("Consolas", Sf((_cardW < 300) ? 18f : 20f), FontStyle.Bold, GraphicsUnit.Pixel))
								{
									using (SolidBrush brush2 = new SolidBrush((timeSpan.TotalSeconds <= 60.0) ? color2 : th.TextPrimary))
									{
										if (_cardW < 300)
										{
											g.DrawString(s2, font2, brush2, new RectangleF(panel.X + num, panel.Y + Sf(32f), panel.Width - num * 2f, Sf(26f)), format);
										}
										else
										{
											RectangleF rectangleF = (_sdRects.ContainsKey(ShutdownHitId.Cancel) ? _sdRects[ShutdownHitId.Cancel] : RectangleF.Empty);
											float num2 = Sf(146f);
											float num3 = (rectangleF.IsEmpty ? (panel.X + (panel.Width - num2) / 2f) : (rectangleF.Left - Sf(16f) - num2));
											g.DrawString(s2, font2, brush2, new RectangleF(num3, panel.Y + Sf(35f), num2, Sf(28f)), format);
										}
									}
								}
								if (!_sdRects.ContainsKey(ShutdownHitId.Cancel))
								{
									return;
								}
								RectangleF rectangleF2 = _sdRects[ShutdownHitId.Cancel];
								bool flag2 = _hoverSdId == ShutdownHitId.Cancel;
								using (GraphicsPath path = CreateRoundedRect(rectangleF2, Sf(7f)))
								{
									using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(flag2 ? 235 : 200, color2)))
									{
										using (SolidBrush brush4 = new SolidBrush(Color.White))
										{
											using (Font font3 = new Font("Microsoft YaHei UI", Sf(10.5f), FontStyle.Bold, GraphicsUnit.Pixel))
											{
												g.FillPath(brush3, path);
												g.DrawString("取消关机", font3, brush4, rectangleF2, format);
												return;
											}
										}
									}
								}
							}
							using (SolidBrush brush5 = new SolidBrush(th.TextPrimary))
							{
								g.DrawString("定时关机", font, brush5, new RectangleF(panel.X + num, panel.Y + Sf(7f), Sf(80f), Sf(20f)), format2);
							}
							var array = new[]
							{
								new
								{
									Id = ShutdownHitId.Preset30m,
									Text = "30分"
								},
								new
								{
									Id = ShutdownHitId.Preset1h,
									Text = "1小时"
								},
								new
								{
									Id = ShutdownHitId.Preset2h,
									Text = "2小时"
								},
								new
								{
									Id = ShutdownHitId.Preset4h,
									Text = "4小时"
								},
								new
								{
									Id = ShutdownHitId.Preset6h,
									Text = "6小时"
								}
							};
							using (Font font4 = new Font("Microsoft YaHei UI", Sf(9.4f), FontStyle.Regular, GraphicsUnit.Pixel))
							{
								var array2 = array;
								foreach (var anon in array2)
								{
									if (!_sdRects.ContainsKey(anon.Id))
									{
										continue;
									}
									RectangleF rectangleF3 = _sdRects[anon.Id];
									bool flag3 = _hoverSdId == anon.Id;
									Color color3 = (flag ? Color.FromArgb(flag3 ? 60 : 22, 255, 255, 255) : Color.FromArgb(flag3 ? 34 : 14, 15, 23, 42));
									Color color4 = (flag3 ? Color.FromArgb(180, th.AccentBright) : th.Divider);
									using (GraphicsPath path2 = CreateRoundedRect(rectangleF3, Sf(5.5f)))
									{
										using (SolidBrush brush6 = new SolidBrush(color3))
										{
											using (Pen pen = new Pen(color4, Math.Max(1f, Sf(1f))))
											{
												using (SolidBrush brush7 = new SolidBrush(flag3 ? th.TextPrimary : th.TextSecondary))
												{
													g.FillPath(brush6, path2);
													g.DrawPath(pen, path2);
													g.DrawString(anon.Text, font4, brush7, rectangleF3, format);
												}
											}
										}
									}
								}
							}
							string valueText = ((_sdEditField == 1 && !string.IsNullOrEmpty(_sdEditBuf)) ? _sdEditBuf : _sdHour.ToString("00"));
							string valueText2 = ((_sdEditField == 2 && !string.IsNullOrEmpty(_sdEditBuf)) ? _sdEditBuf : _sdMinute.ToString("00"));
							DrawStepperTriplet(g, th, ShutdownHitId.HourMinus, ShutdownHitId.HourBox, ShutdownHitId.HourPlus, valueText, _sdEditField == 1);
							DrawStepperTriplet(g, th, ShutdownHitId.MinMinus, ShutdownHitId.MinBox, ShutdownHitId.MinPlus, valueText2, _sdEditField == 2);
							if (_sdRects.ContainsKey(ShutdownHitId.HourPlus) && _sdRects.ContainsKey(ShutdownHitId.MinMinus))
							{
								RectangleF rectangleF4 = _sdRects[ShutdownHitId.HourPlus];
								RectangleF rectangleF5 = _sdRects[ShutdownHitId.MinMinus];
								using (Font font5 = new Font("Consolas", Sf(14.5f), FontStyle.Bold, GraphicsUnit.Pixel))
								{
									using (SolidBrush brush8 = new SolidBrush(th.TextPrimary))
									{
										g.DrawString(":", font5, brush8, new RectangleF(rectangleF4.Right, rectangleF4.Y - Sf(1f), rectangleF5.Left - rectangleF4.Right, rectangleF4.Height), format);
									}
								}
							}
							if (_sdRects.ContainsKey(ShutdownHitId.Confirm))
							{
								RectangleF rectangleF6 = _sdRects[ShutdownHitId.Confirm];
								bool flag4 = _hoverSdId == ShutdownHitId.Confirm;
								Color color5 = (flag4 ? LerpColor(th.AccentBright, Color.White, 0.15f) : LerpColor(th.Accent, th.AccentBright, 0.35f));
								Color color6 = (flag4 ? LerpColor(th.Accent, Color.White, 0.08f) : th.Accent);
								using (GraphicsPath path3 = CreateRoundedRect(rectangleF6, Sf(7f)))
								{
									using (LinearGradientBrush brush9 = new LinearGradientBrush(rectangleF6, color5, color6, LinearGradientMode.Vertical))
									{
										using (Pen pen2 = new Pen(Color.FromArgb(flag4 ? 210 : 120, Color.White), Math.Max(1f, Sf(0.9f))))
										{
											using (SolidBrush brush10 = new SolidBrush(Color.White))
											{
												using (Font font6 = new Font("Microsoft YaHei UI", Sf(10.6f), FontStyle.Bold, GraphicsUnit.Pixel))
												{
													g.FillPath(brush9, path3);
													g.DrawPath(pen2, path3);
													g.DrawString("确定关机", font6, brush10, rectangleF6, format);
												}
											}
										}
									}
								}
							}
							DateTime dateTime = ComputePlannedShutdownTime();
							int num4 = Math.Max(1, (int)Math.Ceiling((dateTime - DateTime.Now).TotalMinutes));
							int num5 = num4 / 60;
							int num6 = num4 % 60;
							string text = ((dateTime.Date == DateTime.Today) ? "今天" : "明天");
							string text2 = ((num5 > 0) ? string.Format("{0} 小时 {1} 分钟后", num5, num6) : string.Format("{0} 分钟后", num6));
							string s3 = ((_sdEditField != 0) ? "请直接输入数字（回车确认 / Esc 取消）" : string.Format("将在 {0} {1:00}:{2:00} 自动关机（约 {3}）", text, _sdHour, _sdMinute, text2));
							float num7 = ((_cardW < 340) ? (panel.Y + Sf(90f)) : (panel.Bottom - Sf(22f)));
							using (SolidBrush brush11 = new SolidBrush((_sdEditField != 0) ? th.AccentBright : th.TextMuted))
							{
								g.DrawString(s3, font7, brush11, new RectangleF(panel.X + num, num7, panel.Width - num * 2f, Sf(16f)), format);
							}
						}
					}
				}
			}
		}

		private void DrawStepperTriplet(Graphics g, ThemePalette th, ShutdownHitId minusId, ShutdownHitId boxId, ShutdownHitId plusId, string valueText, bool isEditing)
		{
			if (!_sdRects.ContainsKey(minusId) || !_sdRects.ContainsKey(boxId) || !_sdRects.ContainsKey(plusId))
			{
				return;
			}
			bool flag = !th.IsLight;
			RectangleF rectangleF = _sdRects[minusId];
			RectangleF layoutRectangle = _sdRects[boxId];
			RectangleF rectangleF2 = _sdRects[plusId];
			RectangleF rect = new RectangleF(rectangleF.X, rectangleF.Y, rectangleF2.Right - rectangleF.X, rectangleF.Height);
			bool flag2 = _hoverSdId == boxId;
			Color color = (isEditing ? Color.FromArgb(flag ? 54 : 30, th.Accent) : (flag ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(14, 15, 23, 42)));
			Color color2 = (isEditing ? Color.FromArgb(225, th.AccentBright) : (flag2 ? Color.FromArgb(145, th.AccentBright) : th.Divider));
			using (GraphicsPath path = CreateRoundedRect(rect, Sf(7f)))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					using (Pen pen = new Pen(color2, Math.Max(1f, Sf(isEditing ? 1.3f : 1f))))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
			using (Pen pen2 = new Pen(Color.FromArgb(flag ? 22 : 18, th.TextMuted), Math.Max(1f, Sf(0.9f))))
			{
				g.DrawLine(pen2, layoutRectangle.Left, rect.Top + Sf(5f), layoutRectangle.Left, rect.Bottom - Sf(5f));
				g.DrawLine(pen2, layoutRectangle.Right, rect.Top + Sf(5f), layoutRectangle.Right, rect.Bottom - Sf(5f));
			}
			if (_hoverSdId == minusId)
			{
				using (GraphicsPath path2 = CreateRoundedRect(rectangleF, Sf(6f)))
				{
					using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(flag ? 52 : 30, th.AccentBright)))
					{
						g.FillPath(brush2, path2);
					}
				}
			}
			else if (_hoverSdId == plusId)
			{
				using (GraphicsPath path3 = CreateRoundedRect(rectangleF2, Sf(6f)))
				{
					using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(flag ? 52 : 30, th.AccentBright)))
					{
						g.FillPath(brush3, path3);
					}
				}
			}
			StringFormat stringFormat = new StringFormat();
			stringFormat.Alignment = StringAlignment.Center;
			stringFormat.LineAlignment = StringAlignment.Center;
			using (StringFormat format = stringFormat)
			{
				using (Font font = new Font("Segoe UI", Sf(12f), FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (Font font2 = new Font("Consolas", Sf(13.2f), FontStyle.Bold, GraphicsUnit.Pixel))
					{
						using (SolidBrush brush4 = new SolidBrush(th.TextSecondary))
						{
							using (SolidBrush brush5 = new SolidBrush((!isEditing) ? th.TextPrimary : (flag ? Color.White : th.AccentBright)))
							{
								g.DrawString("−", font, brush4, rectangleF, format);
								g.DrawString(valueText, font2, brush5, layoutRectangle, format);
								g.DrawString("+", font, brush4, rectangleF2, format);
								if (isEditing && _sdCaretVisible)
								{
									float num = g.MeasureString(valueText, font2).Width;
									float num2 = Math.Min(layoutRectangle.Right - Sf(4f), layoutRectangle.X + (layoutRectangle.Width + num) / 2f - Sf(1f));
									using (Pen pen3 = new Pen(th.AccentBright, Math.Max(1.3f, Sf(1.5f))))
									{
										g.DrawLine(pen3, num2, layoutRectangle.Y + Sf(6f), num2, layoutRectangle.Bottom - Sf(6f));
										return;
									}
								}
							}
						}
					}
				}
			}
		}

		private void DrawHeaderBar(Graphics g, RectangleF hdr, ThemePalette th)
		{
			//Discarded unreachable code: IL_0cbd, IL_0cec
			bool flag = !th.IsLight;
			bool isCompactHeader = IsCompactHeader;
			float num = (isCompactHeader ? Sf(34f) : hdr.Height);
			Color divider = th.Divider;
			if (VisibleTunSwitch)
			{
				float num2 = Sf(7.5f);
				float num3 = hdr.X + Sf(13f);
				float num4 = hdr.Y + (num - num2) / 2f;
				Color color = ((_isConfiguringSync || _isToggling) ? th.AccentBright : ((!_connected) ? Color.FromArgb(245, 158, 11) : ((!_tunEnabled) ? th.TextMuted : Color.FromArgb(34, 197, 94))));
				if ((_connected && _tunEnabled) || _isToggling || _isConfiguringSync)
				{
					float num5 = Sf(3.5f);
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(70, color.R, color.G, color.B)))
					{
						g.FillEllipse(brush, num3 - num5, num4 - num5, num2 + num5 * 2f, num2 + num5 * 2f);
					}
				}
				using (SolidBrush brush2 = new SolidBrush(color))
				{
					g.FillEllipse(brush2, num3, num4, num2, num2);
				}
				using (Font font = new Font("Segoe UI", Sf(12.2f), FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush3 = new SolidBrush(th.TextPrimary))
					{
						StringFormat stringFormat = new StringFormat();
						stringFormat.Alignment = StringAlignment.Near;
						stringFormat.LineAlignment = StringAlignment.Center;
						using (StringFormat format = stringFormat)
						{
							g.DrawString("TUN", font, brush3, new RectangleF(hdr.X + Sf(24f), hdr.Y, Sf(34f), num), format);
						}
					}
				}
				float num6 = Sf(36f);
				float num7 = Sf(19f);
				float num8 = hdr.X + Sf(59f);
				float num9 = hdr.Y + (num - num7) / 2f;
				RectangleF rect = new RectangleF(num8, num9, num6, num7);
				Color a = (_hoverSwitch ? th.TrackOffHover : th.TrackOff);
				Color b = (_hoverSwitch ? LerpColor(th.Accent, Color.White, 0.14f) : th.Accent);
				Color color2 = (_connected ? LerpColor(a, b, _switchPos) : th.TrackOff);
				using (GraphicsPath path = CreateRoundedRect(rect, num7 / 2f))
				{
					using (SolidBrush brush4 = new SolidBrush(color2))
					{
						g.FillPath(brush4, path);
					}
				}
				float num10 = Sf(2.5f);
				float num11 = num7 - num10 * 2f;
				float num12 = num6 - num10 * 2f - num11;
				float num13 = num8 + num10 + num12 * _switchPos;
				float num14 = num9 + num10;
				using (SolidBrush brush5 = new SolidBrush(Color.FromArgb(48, 0, 0, 0)))
				{
					g.FillEllipse(brush5, num13, num14 + Sf(1f), num11, num11);
				}
				using (SolidBrush brush6 = new SolidBrush(_connected ? Color.White : Color.FromArgb(215, 222, 232)))
				{
					g.FillEllipse(brush6, num13, num14, num11, num11);
				}
			}
			RectangleF winRect;
			RectangleF weiboRect;
			RectangleF sdRect;
			float div3X;
			bool hasAnyRightBtn;
			ComputeHeaderRightLayout(hdr, num, out winRect, out weiboRect, out sdRect, out div3X, out hasAnyRightBtn);
			if (VisibleWinBtn && !winRect.IsEmpty)
			{
				bool flag2 = _panelMode == PanelMode.Windows;
				Color color3 = (flag2 ? Color.FromArgb(_hoverToggleBarBtn ? 86 : 56, th.Accent) : (flag ? Color.FromArgb(_hoverToggleBarBtn ? 42 : 18, 255, 255, 255) : Color.FromArgb(_hoverToggleBarBtn ? 30 : 12, 15, 23, 42)));
				Color color4 = (flag2 ? Color.FromArgb(_hoverToggleBarBtn ? 195 : 135, th.AccentBright) : th.Divider);
				using (GraphicsPath path2 = CreateRoundedRect(winRect, Sf(12f)))
				{
					using (SolidBrush brush7 = new SolidBrush(color3))
					{
						using (Pen pen = new Pen(color4, Math.Max(1f, Sf(1f))))
						{
							g.FillPath(brush7, path2);
							g.DrawPath(pen, path2);
						}
					}
				}
				Color color5 = ((!flag2) ? th.TextSecondary : (flag ? LerpColor(th.AccentBright, Color.White, 0.35f) : th.Accent));
				float num15 = winRect.X + Sf(7.5f);
				float num16 = winRect.Y + Sf(7.5f);
				float num17 = Sf(3.6f);
				float num18 = Sf(1.6f);
				using (SolidBrush brush8 = new SolidBrush(color5))
				{
					g.FillRectangle(brush8, num15, num16, num17, num17);
					g.FillRectangle(brush8, num15 + num17 + num18, num16, num17, num17);
					g.FillRectangle(brush8, num15, num16 + num17 + num18, num17, num17);
					g.FillRectangle(brush8, num15 + num17 + num18, num16 + num17 + num18, num17, num17);
				}
				using (Font font2 = new Font("Segoe UI", Sf(10.8f), FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush9 = new SolidBrush(color5))
					{
						StringFormat stringFormat2 = new StringFormat();
						stringFormat2.Alignment = StringAlignment.Center;
						stringFormat2.LineAlignment = StringAlignment.Center;
						using (StringFormat format2 = stringFormat2)
						{
							g.DrawString(_windows.Count.ToString(), font2, brush9, new RectangleF(num15 + num17 * 2f + num18 + Sf(2f), winRect.Y, winRect.Right - (num15 + num17 * 2f + num18 + Sf(3.5f)), winRect.Height), format2);
						}
					}
				}
			}
			if (VisibleWeiboBtn && !weiboRect.IsEmpty)
			{
				bool flag3 = _panelMode == PanelMode.Weibo;
				Color baseColor = Color.FromArgb(239, 68, 68);
				Color baseColor2 = Color.FromArgb(251, 146, 60);
				Color color6 = (flag3 ? Color.FromArgb(_hoverWeiboBtn ? 96 : 64, baseColor) : (flag ? Color.FromArgb(_hoverWeiboBtn ? 42 : 18, 255, 255, 255) : Color.FromArgb(_hoverWeiboBtn ? 30 : 12, 15, 23, 42)));
				Color color7 = (flag3 ? Color.FromArgb(_hoverWeiboBtn ? 210 : 155, baseColor2) : th.Divider);
				using (GraphicsPath path3 = CreateRoundedRect(weiboRect, Sf(12f)))
				{
					using (SolidBrush brush10 = new SolidBrush(color6))
					{
						using (Pen pen2 = new Pen(color7, Math.Max(1f, Sf(1f))))
						{
							g.FillPath(brush10, path3);
							g.DrawPath(pen2, path3);
						}
					}
				}
				Color color8 = (flag3 ? Color.FromArgb(251, 146, 60) : (_hoverWeiboBtn ? Color.FromArgb(249, 115, 22) : th.TextSecondary));
				float num19 = weiboRect.X + weiboRect.Width / 2f - Sf(1f);
				float num20 = weiboRect.Y + weiboRect.Height / 2f + Sf(1.2f);
				using (Pen pen3 = new Pen(color8, Math.Max(1.2f, Sf(1.35f))))
				{
					using (SolidBrush brush11 = new SolidBrush(color8))
					{
						pen3.StartCap = LineCap.Round;
						pen3.EndCap = LineCap.Round;
						g.DrawEllipse(pen3, num19 - Sf(5.2f), num20 - Sf(3.4f), Sf(10.4f), Sf(6.8f));
						g.FillEllipse(brush11, num19 - Sf(1.6f), num20 - Sf(1.6f), Sf(3.2f), Sf(3.2f));
						g.DrawArc(pen3, num19 + Sf(0.5f), num20 - Sf(6.6f), Sf(6.5f), Sf(6.5f), -85f, 75f);
						g.DrawArc(pen3, num19 + Sf(2.2f), num20 - Sf(5.2f), Sf(3.6f), Sf(3.6f), -85f, 75f);
					}
				}
			}
			if (VisibleShutdownBtn && !sdRect.IsEmpty)
			{
				bool flag4 = _panelMode == PanelMode.Shutdown;
				Color baseColor3 = (_sdActive ? Color.FromArgb(245, 158, 11) : th.Accent);
				Color baseColor4 = (_sdActive ? Color.FromArgb(251, 191, 36) : th.AccentBright);
				Color color9 = ((_sdActive || flag4) ? Color.FromArgb(_hoverShutdownBtn ? 96 : 62, baseColor3) : (flag ? Color.FromArgb(_hoverShutdownBtn ? 42 : 18, 255, 255, 255) : Color.FromArgb(_hoverShutdownBtn ? 30 : 12, 15, 23, 42)));
				Color color10 = ((_sdActive || flag4) ? Color.FromArgb(_hoverShutdownBtn ? 210 : 155, baseColor4) : th.Divider);
				using (GraphicsPath path4 = CreateRoundedRect(sdRect, Sf(12f)))
				{
					using (SolidBrush brush12 = new SolidBrush(color9))
					{
						using (Pen pen4 = new Pen(color10, Math.Max(1f, Sf(1f))))
						{
							g.FillPath(brush12, path4);
							g.DrawPath(pen4, path4);
						}
					}
				}
				Color color11 = (_sdActive ? Color.FromArgb(251, 191, 36) : ((!flag4) ? th.TextSecondary : (flag ? LerpColor(th.AccentBright, Color.White, 0.35f) : th.Accent)));
				float num21 = sdRect.X + sdRect.Width / 2f;
				float num22 = sdRect.Y + sdRect.Height / 2f + Sf(0.5f);
				float num23 = Sf(4.8f);
				using (Pen pen5 = new Pen(color11, Math.Max(1.3f, Sf(1.5f))))
				{
					pen5.StartCap = LineCap.Round;
					pen5.EndCap = LineCap.Round;
					g.DrawArc(pen5, num21 - num23, num22 - num23, num23 * 2f, num23 * 2f, -52f, 284f);
					g.DrawLine(pen5, num21, num22 - num23 - Sf(1.2f), num21, num22 - Sf(0.4f));
				}
			}
			DesktopTools.DrawExtraHeaderButtons(g, flag, th.Divider, th.TextSecondary, th.Accent, th.AccentBright, _scale);
			RectangleF monitorHitRect = GetMonitorHitRect();
			Color uploadColor = th.UploadColor;
			Color downloadColor = th.DownloadColor;
			Color color12 = ((_cpuPct >= 90) ? Color.FromArgb(248, 113, 113) : ((_cpuPct >= 75) ? Color.FromArgb(251, 191, 36) : th.CpuColor));
			Color color13 = ((_gpuPct >= 90) ? Color.FromArgb(248, 113, 113) : ((_gpuPct >= 75) ? Color.FromArgb(251, 191, 36) : th.GpuColor));
			Color color14 = ((_ramPct >= 88) ? Color.FromArgb(251, 191, 36) : th.TextPrimary);
			Color textSecondary = th.TextSecondary;
			Color textMuted = th.TextMuted;
			Color textPrimary = th.TextPrimary;
			long bytes;
			lock (_sessionLock)
			{
				bytes = _sessionUpBytes + _sessionDownBytes;
			}
			bool isTunActiveMode = IsTunActiveMode;
			string text = FormatSpeed(isTunActiveMode ? _upBytes : _sysUpBytes);
			string text2 = FormatSpeed(isTunActiveMode ? _downBytes : _sysDownBytes);
			string text3 = FormatBytes(bytes);
			string text4 = _cpuPct + "%";
			string text5 = _gpuPct + "%";
			string text6 = _ramPct + "%";
			bool hardwareMode = _settings.HardwareMode;
			bool flag5 = hardwareMode || isTunActiveMode;
			if (isCompactHeader)
			{
				float num24 = hdr.Y + num + Sf(1f);
				float num25 = hdr.Height - num - Sf(5f);
				using (Pen pen6 = new Pen(th.Divider, Math.Max(1f, Sf(1f))))
				{
					g.DrawLine(pen6, hdr.X + Sf(10f), num24 - Sf(1f), hdr.Right - Sf(10f), num24 - Sf(1f));
				}
				if (!hardwareMode && _isConfiguringSync)
				{
					using (Font font3 = new Font("Microsoft YaHei UI", Sf(10.2f), FontStyle.Regular, GraphicsUnit.Pixel))
					{
						using (SolidBrush brush13 = new SolidBrush(th.AccentBright))
						{
							StringFormat stringFormat3 = new StringFormat();
							stringFormat3.Alignment = StringAlignment.Center;
							stringFormat3.LineAlignment = StringAlignment.Center;
							using (StringFormat format3 = stringFormat3)
							{
								g.DrawString("正在配置同步...", font3, brush13, new RectangleF(hdr.X + Sf(8f), num24, hdr.Width - Sf(16f), num25), format3);
								return;
							}
						}
					}
				}
				using (Font font5 = new Font("Consolas", Sf(10f), FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (Font font4 = new Font("Consolas", Sf(10f), FontStyle.Bold, GraphicsUnit.Pixel))
					{
						using (SolidBrush brush14 = new SolidBrush(hardwareMode ? color12 : uploadColor))
						{
							using (SolidBrush brush15 = new SolidBrush(hardwareMode ? color13 : downloadColor))
							{
								using (SolidBrush brush16 = new SolidBrush(hardwareMode ? color14 : textPrimary))
								{
									StringFormat stringFormat4 = new StringFormat();
									stringFormat4.Alignment = StringAlignment.Near;
									stringFormat4.LineAlignment = StringAlignment.Center;
									using (StringFormat format4 = stringFormat4)
									{
										StringFormat stringFormat5 = new StringFormat();
										stringFormat5.Alignment = StringAlignment.Center;
										stringFormat5.LineAlignment = StringAlignment.Center;
										using (StringFormat format5 = stringFormat5)
										{
											StringFormat stringFormat6 = new StringFormat();
											stringFormat6.Alignment = StringAlignment.Far;
											stringFormat6.LineAlignment = StringAlignment.Center;
											using (StringFormat format6 = stringFormat6)
											{
												float num26 = hdr.X + Sf(11f);
												float num27 = hdr.Width - Sf(22f);
												if (hardwareMode)
												{
													g.DrawString("CPU " + text4, font4, brush14, new RectangleF(num26, num24, num27 * 0.36f, num25), format4);
													g.DrawString("GPU " + text5, font4, brush15, new RectangleF(num26 + num27 * 0.32f, num24, num27 * 0.36f, num25), format5);
													g.DrawString("RAM " + text6, font4, brush16, new RectangleF(num26 + num27 * 0.64f, num24, num27 * 0.36f, num25), format6);
												}
												else if (isTunActiveMode)
												{
													g.DrawString("↑" + text, font5, brush14, new RectangleF(num26, num24, num27 * 0.36f, num25), format4);
													g.DrawString("↓" + text2, font5, brush15, new RectangleF(num26 + num27 * 0.32f, num24, num27 * 0.36f, num25), format5);
													g.DrawString(text3, font4, brush16, new RectangleF(num26 + num27 * 0.64f, num24, num27 * 0.36f, num25), format6);
												}
												else
												{
													g.DrawString("↑ " + text, font5, brush14, new RectangleF(num26, num24, num27 * 0.5f, num25), format5);
													g.DrawString("↓ " + text2, font5, brush15, new RectangleF(num26 + num27 * 0.5f, num24, num27 * 0.5f, num25), format5);
												}
												return;
											}
										}
									}
								}
							}
						}
					}
				}
			}
			float num28 = (VisibleTunSwitch ? (hdr.X + Sf(104.5f)) : (hdr.X + Sf(6f)));
			using (Pen pen7 = new Pen(divider, Math.Max(1f, Sf(1f))))
			{
				if (VisibleTunSwitch)
				{
					g.DrawLine(pen7, num28, hdr.Y + Sf(9f), num28, hdr.Bottom - Sf(9f));
				}
				if (hasAnyRightBtn)
				{
					g.DrawLine(pen7, div3X, hdr.Y + Sf(9f), div3X, hdr.Bottom - Sf(9f));
				}
			}
			float num29 = num28 + Sf(6f);
			float num30 = div3X - num28 - Sf(12f);
			if (!hardwareMode && _isConfiguringSync)
			{
				using (Font font6 = new Font("Microsoft YaHei UI", Sf(10.8f), FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush17 = new SolidBrush(th.AccentBright))
					{
						StringFormat stringFormat7 = new StringFormat();
						stringFormat7.Alignment = StringAlignment.Center;
						stringFormat7.LineAlignment = StringAlignment.Center;
						using (StringFormat format7 = stringFormat7)
						{
							g.DrawString("正在配置同步...", font6, brush17, new RectangleF(num29, hdr.Y, num30, hdr.Height), format7);
							return;
						}
					}
				}
			}
			if (!flag5)
			{
				if (num30 >= Sf(165f))
				{
					using (Font font7 = new Font("Consolas", Sf(11.4f), FontStyle.Regular, GraphicsUnit.Pixel))
					{
						using (SolidBrush brush18 = new SolidBrush(uploadColor))
						{
							using (SolidBrush brush19 = new SolidBrush(downloadColor))
							{
								StringFormat stringFormat8 = new StringFormat();
								stringFormat8.Alignment = StringAlignment.Center;
								stringFormat8.LineAlignment = StringAlignment.Center;
								using (StringFormat format8 = stringFormat8)
								{
									float num31 = num30 / 2f;
									g.DrawString("↑ " + text, font7, brush18, new RectangleF(num29, hdr.Y, num31, hdr.Height), format8);
									g.DrawString("↓ " + text2, font7, brush19, new RectangleF(num29 + num31, hdr.Y, num31, hdr.Height), format8);
									return;
								}
							}
						}
					}
				}
				float num32 = Math.Min(num30, Sf(76f));
				float num33 = num29 + (num30 - num32) / 2f;
				using (Font font8 = new Font("Segoe UI", Sf(10.2f), FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (Font font9 = new Font("Consolas", Sf(10.8f), FontStyle.Regular, GraphicsUnit.Pixel))
					{
						using (SolidBrush brush20 = new SolidBrush(uploadColor))
						{
							using (SolidBrush brush22 = new SolidBrush(downloadColor))
							{
								using (SolidBrush brush21 = new SolidBrush(textSecondary))
								{
									StringFormat stringFormat9 = new StringFormat(StringFormat.GenericTypographic);
									stringFormat9.Alignment = StringAlignment.Near;
									stringFormat9.LineAlignment = StringAlignment.Center;
									using (StringFormat format9 = stringFormat9)
									{
										StringFormat stringFormat10 = new StringFormat(StringFormat.GenericTypographic);
										stringFormat10.Alignment = StringAlignment.Far;
										stringFormat10.LineAlignment = StringAlignment.Center;
										using (StringFormat format10 = stringFormat10)
										{
											float num34 = Sf(15f);
											float num35 = hdr.Y + Sf(4.5f);
											float num36 = hdr.Y + Sf(20.5f);
											float num37 = Sf(11f);
											g.DrawString("↑", font8, brush20, new RectangleF(num33, num35, num37, num34), format9);
											g.DrawString(text, font9, brush21, new RectangleF(num33 + num37, num35, num32 - num37, num34), format10);
											g.DrawString("↓", font8, brush22, new RectangleF(num33, num36, num37, num34), format9);
											g.DrawString(text2, font9, brush21, new RectangleF(num33 + num37, num36, num32 - num37, num34), format10);
											return;
										}
									}
								}
							}
						}
					}
				}
			}
			if (num30 >= Sf(290f))
			{
				float num38 = num29 + num30 * 0.58f;
				using (Pen pen8 = new Pen(divider, Math.Max(1f, Sf(1f))))
				{
					g.DrawLine(pen8, num38, hdr.Y + Sf(10f), num38, hdr.Bottom - Sf(10f));
				}
				using (Font font11 = new Font("Consolas", Sf(11.4f), FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (Font font10 = new Font("Consolas", Sf(11.4f), FontStyle.Bold, GraphicsUnit.Pixel))
					{
						using (SolidBrush brush23 = new SolidBrush(hardwareMode ? color12 : uploadColor))
						{
							using (SolidBrush brush24 = new SolidBrush(hardwareMode ? color13 : downloadColor))
							{
								using (SolidBrush brush25 = new SolidBrush(hardwareMode ? color14 : textPrimary))
								{
									StringFormat stringFormat11 = new StringFormat();
									stringFormat11.Alignment = StringAlignment.Center;
									stringFormat11.LineAlignment = StringAlignment.Center;
									using (StringFormat format11 = stringFormat11)
									{
										float num39 = (num38 - num29 - Sf(8f)) / 2f;
										float num40 = num38 + Sf(8f);
										float num41 = div3X - Sf(6f) - num40;
										if (hardwareMode)
										{
											g.DrawString("CPU " + text4, font10, brush23, new RectangleF(num29, hdr.Y, num39, hdr.Height), format11);
											g.DrawString("GPU " + text5, font10, brush24, new RectangleF(num29 + num39 + Sf(4f), hdr.Y, num39, hdr.Height), format11);
											g.DrawString("内存 " + text6, font10, brush25, new RectangleF(num40, hdr.Y, num41, hdr.Height), format11);
										}
										else
										{
											g.DrawString("↑ " + text, font11, brush23, new RectangleF(num29, hdr.Y, num39, hdr.Height), format11);
											g.DrawString("↓ " + text2, font11, brush24, new RectangleF(num29 + num39 + Sf(4f), hdr.Y, num39, hdr.Height), format11);
											g.DrawString("本次总计  " + text3, font10, brush25, new RectangleF(num40, hdr.Y, num41, hdr.Height), format11);
										}
										return;
									}
								}
							}
						}
					}
				}
			}
			bool flag6 = num30 < Sf(138f);
			float num42 = num29 + num30 * (flag6 ? 0.54f : 0.52f);
			float num43 = num42 - num29 - Sf(4f);
			float num44 = Math.Min(num43, Sf(flag6 ? 68f : 74f));
			float num45 = num29 + (num43 - num44) / 2f;
			using (Font font12 = new Font("Segoe UI", Sf(flag6 ? 9.5f : 10.2f), FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (Font font13 = new Font("Consolas", Sf(flag6 ? 9.8f : 10.8f), hardwareMode ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (Font font14 = new Font("Microsoft YaHei UI", Sf(flag6 ? 8.8f : 9.2f), FontStyle.Regular, GraphicsUnit.Pixel))
					{
						using (Font font15 = new Font("Consolas", Sf(flag6 ? 9.8f : 10.8f), FontStyle.Bold, GraphicsUnit.Pixel))
						{
							using (SolidBrush brush26 = new SolidBrush(hardwareMode ? color12 : uploadColor))
							{
								using (SolidBrush brush28 = new SolidBrush(hardwareMode ? color13 : downloadColor))
								{
									using (SolidBrush brush27 = new SolidBrush(textSecondary))
									{
										using (SolidBrush brush29 = new SolidBrush(textMuted))
										{
											using (SolidBrush brush30 = new SolidBrush(hardwareMode ? color14 : textPrimary))
											{
												StringFormat stringFormat12 = new StringFormat(StringFormat.GenericTypographic);
												stringFormat12.Alignment = StringAlignment.Near;
												stringFormat12.LineAlignment = StringAlignment.Center;
												using (StringFormat format12 = stringFormat12)
												{
													StringFormat stringFormat13 = new StringFormat(StringFormat.GenericTypographic);
													stringFormat13.Alignment = StringAlignment.Far;
													stringFormat13.LineAlignment = StringAlignment.Center;
													using (StringFormat format13 = stringFormat13)
													{
														StringFormat stringFormat14 = new StringFormat();
														stringFormat14.Alignment = StringAlignment.Center;
														stringFormat14.LineAlignment = StringAlignment.Center;
														using (StringFormat format14 = stringFormat14)
														{
															float num46 = Sf(15f);
															float num47 = hdr.Y + Sf(4.5f);
															float num48 = hdr.Y + Sf(20.5f);
															if (hardwareMode)
															{
																float num49 = Sf(28f);
																g.DrawString("CPU", font12, brush26, new RectangleF(num45, num47, num49, num46), format12);
																g.DrawString(text4, font13, brush27, new RectangleF(num45 + num49, num47, num44 - num49, num46), format13);
																g.DrawString("GPU", font12, brush28, new RectangleF(num45, num48, num49, num46), format12);
																g.DrawString(text5, font13, brush27, new RectangleF(num45 + num49, num48, num44 - num49, num46), format13);
															}
															else
															{
																float num50 = Sf(11f);
																g.DrawString("↑", font12, brush26, new RectangleF(num45, num47, num50, num46), format12);
																g.DrawString(text, font13, brush27, new RectangleF(num45 + num50, num47, num44 - num50, num46), format13);
																g.DrawString("↓", font12, brush28, new RectangleF(num45, num48, num50, num46), format12);
																g.DrawString(text2, font13, brush27, new RectangleF(num45 + num50, num48, num44 - num50, num46), format13);
															}
															using (Pen pen9 = new Pen(divider, Math.Max(1f, Sf(1f))))
															{
																g.DrawLine(pen9, num42, hdr.Y + Sf(9f), num42, hdr.Bottom - Sf(9f));
															}
															float num51 = num42 + Sf(3f);
															float num52 = div3X - Sf(3f) - num51;
															g.DrawString(hardwareMode ? "内存" : (flag6 ? "总计" : "本次总计"), font14, brush29, new RectangleF(num51, num47, num52, num46), format14);
															g.DrawString(hardwareMode ? text6 : text3, font15, brush30, new RectangleF(num51, num48, num52, num46), format14);
														}
													}
												}
											}
										}
									}
								}
							}
						}
					}
				}
			}
		}

		private void ApplyLayeredBitmap(Bitmap bitmap)
		{
			IntPtr dC = NativeMethods.GetDC(IntPtr.Zero);
			IntPtr intPtr = NativeMethods.CreateCompatibleDC(dC);
			IntPtr intPtr2 = IntPtr.Zero;
			IntPtr hObject = IntPtr.Zero;
			try
			{
				intPtr2 = bitmap.GetHbitmap(Color.FromArgb(0));
				hObject = NativeMethods.SelectObject(intPtr, intPtr2);
				NativeMethods.SIZE psize = new NativeMethods.SIZE(bitmap.Width, bitmap.Height);
				NativeMethods.POINT pprSrc = new NativeMethods.POINT(0, 0);
				NativeMethods.POINT pptDst = new NativeMethods.POINT(base.Left, base.Top);
				NativeMethods.BLENDFUNCTION bLENDFUNCTION = default(NativeMethods.BLENDFUNCTION);
				bLENDFUNCTION.BlendOp = 0;
				bLENDFUNCTION.BlendFlags = 0;
				bLENDFUNCTION.SourceConstantAlpha = WindowConstantAlpha();
				bLENDFUNCTION.AlphaFormat = 1;
				NativeMethods.BLENDFUNCTION pblend = bLENDFUNCTION;
				NativeMethods.UpdateLayeredWindow(base.Handle, dC, ref pptDst, ref psize, intPtr, ref pprSrc, 0, ref pblend, 2);
			}
			finally
			{
				NativeMethods.ReleaseDC(IntPtr.Zero, dC);
				if (intPtr2 != IntPtr.Zero)
				{
					NativeMethods.SelectObject(intPtr, hObject);
					NativeMethods.DeleteObject(intPtr2);
				}
				NativeMethods.DeleteDC(intPtr);
			}
		}

		private static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
		{
			GraphicsPath graphicsPath = new GraphicsPath();
			float num = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
			if (num <= 0.1f)
			{
				graphicsPath.AddRectangle(rect);
				return graphicsPath;
			}
			graphicsPath.AddArc(rect.X, rect.Y, num, num, 180f, 90f);
			graphicsPath.AddArc(rect.Right - num, rect.Y, num, num, 270f, 90f);
			graphicsPath.AddArc(rect.Right - num, rect.Bottom - num, num, num, 0f, 90f);
			graphicsPath.AddArc(rect.X, rect.Bottom - num, num, num, 90f, 90f);
			graphicsPath.CloseFigure();
			return graphicsPath;
		}

		private static Color LerpColor(Color a, Color b, float t)
		{
			t = Math.Max(0f, Math.Min(1f, t));
			return Color.FromArgb((int)((float)(int)a.A + (float)(b.A - a.A) * t), (int)((float)(int)a.R + (float)(b.R - a.R) * t), (int)((float)(int)a.G + (float)(b.G - a.G) * t), (int)((float)(int)a.B + (float)(b.B - a.B) * t));
		}

		private static string FormatSpeed(long bytesPerSec)
		{
			if (bytesPerSec < 1024)
			{
				return bytesPerSec + " B/s";
			}
			double num = (double)bytesPerSec / 1024.0;
			if (num < 100.0)
			{
				return num.ToString("0.0") + " K/s";
			}
			if (num < 1024.0)
			{
				return num.ToString("0") + " K/s";
			}
			double num2 = num / 1024.0;
			if (num2 < 100.0)
			{
				return num2.ToString("0.0") + " M/s";
			}
			return num2.ToString("0") + " M/s";
		}

		private static string FormatBytes(long bytes)
		{
			if (bytes < 0)
			{
				bytes = 0L;
			}
			if (bytes < 1024)
			{
				return bytes + " B";
			}
			double num = (double)bytes / 1024.0;
			if (num < 100.0)
			{
				return num.ToString("0.0") + " KB";
			}
			if (num < 1024.0)
			{
				return num.ToString("0") + " KB";
			}
			double num2 = num / 1024.0;
			if (num2 < 100.0)
			{
				return num2.ToString("0.0") + " MB";
			}
			if (num2 < 1024.0)
			{
				return num2.ToString("0") + " MB";
			}
			double num3 = num2 / 1024.0;
			if (num3 < 100.0)
			{
				return num3.ToString("0.00") + " GB";
			}
			return num3.ToString("0.0") + " GB";
		}
	}
}
