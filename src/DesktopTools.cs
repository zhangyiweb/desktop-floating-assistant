using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal static class DesktopTools
	{
		public static bool ShowScreenshotBtn;

		public static bool ShowColorPickerBtn;

		public static bool ShowRulerBtn;

		private static RectangleF _screenshotRect = RectangleF.Empty;

		private static RectangleF _colorPickerRect = RectangleF.Empty;

		private static RectangleF _rulerRect = RectangleF.Empty;

		private static RectangleF _recorderRect = RectangleF.Empty;

		private static RectangleF _timerRect = RectangleF.Empty;

		private static RectangleF _speedTestRect = RectangleF.Empty;

		private static RectangleF _quickSitesRect = RectangleF.Empty;

		private static RectangleF _wifiRect = RectangleF.Empty;

		private static RectangleF _lanTransferRect = RectangleF.Empty;

		private static RectangleF _displayRect = RectangleF.Empty;

		private static RectangleF _updateRect = RectangleF.Empty;

		private static RectangleF _winRect = RectangleF.Empty;

		private static RectangleF _weiboRect = RectangleF.Empty;

		private static RectangleF _sdRect = RectangleF.Empty;

		private static int _hoverId;

		private static int _downId;

		private static float _lastScale = 1f;

		private static ToolStripMenuItem _miScreenshot;

		private static ToolStripMenuItem _miColorPicker;

		private static ToolStripMenuItem _miRuler;

		private static ToolStripMenuItem _miRecorder;

		private static ToolStripMenuItem _miTimer;

		private static ToolStripMenuItem _miSpeedTest;

		private static ToolStripMenuItem _miQuickSites;

		private static ToolStripMenuItem _miWifi;

		private static ToolStripMenuItem _miLanTransfer;

		private static ToolStripMenuItem _miDisplay;

		private static ToolStripMenuItem _miStartupQuote;

		private static ToolStripMenuItem _miAutoUpdate;

		private static ToolStripMenuItem _miProxyGroup;

		private static ToolStripMenuItem _miTunToggleRef;

		private static ToolStripMenuItem _miModeParentRef;

		private static ToolStripMenuItem _miSyncSetupRef;

		private static ToolStripMenuItem _miSessionStatsRef;

		private static ToolStripMenuItem _miOpenVergeRef;

		private static ToolStripMenuItem _miMonitorModeRef;

		private static ToolStripMenuItem _miToggleWinBarRef;

		private static ToolStripMenuItem _miShowHideRef;

		private static ToolStripMenuItem _miRunAsAdminRef;

		private static ToolStripMenuItem _miBtnTunRef;

		private static ToolStripMenuItem _miBtnWinRef;

		private static ToolStripMenuItem _miBtnWeiboRef;

		private static ToolStripMenuItem _miBtnShutdownRef;

		private static Form _ownerForm;

		private static Action<string> _toggleVisibilityCallback;

		private static PixelRulerForm _activeRuler;

		private static AboutDialogForm _activeAboutForm;

		private static readonly List<PinnedImageForm> _pinnedForms = new List<PinnedImageForm>();

		private static HeaderTooltipForm _headerTooltip;

		private static System.Windows.Forms.Timer _tipDelayTimer;

		private static string _pendingTipKey = "";

		private static string _pendingTipText = "";

		private static Point _pendingTipTop;

		private static Point _pendingTipBot;

		private static bool _captureBusy;

		private static bool _specialDateHooked;

		private static readonly List<int> _effectBag = new List<int>();

		private static readonly Random _effectRng = new Random();

		private static int _lastEffectMode = -1;

		public static void LoadExtraSettings(RegistryKey key)
		{
			if (key == null)
			{
				ShowScreenshotBtn = false;
				ShowColorPickerBtn = false;
				ShowRulerBtn = false;
				return;
			}
			try
			{
				ShowScreenshotBtn = Convert.ToInt32(key.GetValue("ShowScreenshotBtn", 0)) != 0;
				ShowColorPickerBtn = Convert.ToInt32(key.GetValue("ShowColorPickerBtn", 0)) != 0;
				ShowRulerBtn = Convert.ToInt32(key.GetValue("ShowRulerBtn", 0)) != 0;
				ScreenRecorderController.LoadSettings(key);
				CountdownTimerController.LoadSettings(key);
				DailyQuoteController.LoadSettings(key);
				SpeedTestController.LoadSettings(key);
				QuickSitesController.LoadSettings(key);
				WifiPasswordController.LoadSettings(key);
				LanFileTransferController.LoadSettings(key);
				DisplayControlController.LoadSettings(key);
				AutoUpdateController.LoadSettings(key);
			}
			catch
			{
				ShowScreenshotBtn = false;
				ShowColorPickerBtn = false;
				ShowRulerBtn = false;
			}
		}

		public static void SaveExtraSettings(RegistryKey key)
		{
			if (key == null)
			{
				return;
			}
			try
			{
				key.SetValue("ShowScreenshotBtn", ShowScreenshotBtn ? 1 : 0, RegistryValueKind.DWord);
				key.SetValue("ShowColorPickerBtn", ShowColorPickerBtn ? 1 : 0, RegistryValueKind.DWord);
				key.SetValue("ShowRulerBtn", ShowRulerBtn ? 1 : 0, RegistryValueKind.DWord);
				ScreenRecorderController.SaveSettings(key);
				CountdownTimerController.SaveSettings(key);
				DailyQuoteController.SaveSettings(key);
				SpeedTestController.SaveSettings(key);
				QuickSitesController.SaveSettings(key);
				WifiPasswordController.SaveSettings(key);
				LanFileTransferController.SaveSettings(key);
				DisplayControlController.SaveSettings(key);
				AutoUpdateController.SaveSettings(key);
			}
			catch
			{
			}
		}

		public static int GetExtraButtonsLogicalWidth()
		{
			int num = 0;
			if (ShowScreenshotBtn)
			{
				num += 30;
			}
			if (ShowColorPickerBtn)
			{
				num += 30;
			}
			if (ShowRulerBtn)
			{
				num += 30;
			}
			if (ScreenRecorderController.ShowRecorderBtn)
			{
				num += 30;
			}
			if (CountdownTimerController.ShowTimerBtn)
			{
				num += 30;
			}
			if (SpeedTestController.ShowSpeedTestBtn)
			{
				num += 30;
			}
			if (QuickSitesController.ShowQuickSitesBtn)
			{
				num += 30;
			}
			if (WifiPasswordController.ShowWifiBtn)
			{
				num += 30;
			}
			if (LanFileTransferController.ShowLanTransferBtn)
			{
				num += 30;
			}
			if (DisplayControlController.ShowDisplayBtn)
			{
				num += 30;
			}
			if (AutoUpdateController.HasUpdate)
			{
				num += 30;
			}
			return num;
		}

		public static int ComputeMinCardWidth(bool hasTun, bool hasWin, bool hasWeibo, bool hasSd)
		{
			int num = (hasSd ? 30 : 0) + (hasWeibo ? 30 : 0) + (hasWin ? 45 : 0) + GetExtraButtonsLogicalWidth();
			int num2 = (hasTun ? 105 : 6);
			int num3 = ((num > 0) ? (num + 12) : 6);
			int num4 = num2 + num3 + 106;
			if (num4 < 204)
			{
				num4 = 204;
			}
			if (num4 > 1280)
			{
				num4 = 1280;
			}
			return num4;
		}

		public static void EnsureCardWidth(ref int cardW, bool hasTun, bool hasWin, bool hasWeibo, bool hasSd)
		{
			int num = ComputeMinCardWidth(hasTun, hasWin, hasWeibo, hasSd);
			if (cardW < num)
			{
				cardW = num;
			}
		}

		public static void LayoutExtraRightButtons(ref float cursorX, float btnY, float btnH, float scale, ref float leftmostX, ref bool hasAnyRightBtn)
		{
			_lastScale = ((scale > 0.1f) ? scale : 1f);
			_screenshotRect = RectangleF.Empty;
			_colorPickerRect = RectangleF.Empty;
			_rulerRect = RectangleF.Empty;
			_recorderRect = RectangleF.Empty;
			_timerRect = RectangleF.Empty;
			_speedTestRect = RectangleF.Empty;
			_quickSitesRect = RectangleF.Empty;
			_wifiRect = RectangleF.Empty;
			_lanTransferRect = RectangleF.Empty;
			_displayRect = RectangleF.Empty;
			_updateRect = RectangleF.Empty;
			float num = 26f * _lastScale;
			float num2 = 4f * _lastScale;
			if (AutoUpdateController.HasUpdate)
			{
				_updateRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _updateRect.X;
				cursorX = _updateRect.X - num2;
				hasAnyRightBtn = true;
			}
			if (DisplayControlController.ShowDisplayBtn)
			{
				_displayRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _displayRect.X;
				cursorX = _displayRect.X - num2;
				hasAnyRightBtn = true;
			}
			if (LanFileTransferController.ShowLanTransferBtn)
			{
				_lanTransferRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _lanTransferRect.X;
				cursorX = _lanTransferRect.X - num2;
				hasAnyRightBtn = true;
			}
			if (WifiPasswordController.ShowWifiBtn)
			{
				_wifiRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _wifiRect.X;
				cursorX = _wifiRect.X - num2;
				hasAnyRightBtn = true;
			}
			if (QuickSitesController.ShowQuickSitesBtn)
			{
				_quickSitesRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _quickSitesRect.X;
				cursorX = _quickSitesRect.X - num2;
				hasAnyRightBtn = true;
			}
			if (SpeedTestController.ShowSpeedTestBtn)
			{
				_speedTestRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _speedTestRect.X;
				cursorX = _speedTestRect.X - num2;
				hasAnyRightBtn = true;
			}
			if (CountdownTimerController.ShowTimerBtn)
			{
				_timerRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _timerRect.X;
				cursorX = _timerRect.X - num2;
				hasAnyRightBtn = true;
			}
			if (ScreenRecorderController.ShowRecorderBtn)
			{
				_recorderRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _recorderRect.X;
				cursorX = _recorderRect.X - num2;
				hasAnyRightBtn = true;
			}
			if (ShowRulerBtn)
			{
				_rulerRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _rulerRect.X;
				cursorX = _rulerRect.X - num2;
				hasAnyRightBtn = true;
			}
			if (ShowColorPickerBtn)
			{
				_colorPickerRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _colorPickerRect.X;
				cursorX = _colorPickerRect.X - num2;
				hasAnyRightBtn = true;
			}
			if (ShowScreenshotBtn)
			{
				_screenshotRect = new RectangleF(cursorX - num, btnY, num, btnH);
				leftmostX = _screenshotRect.X;
				cursorX = _screenshotRect.X - num2;
				hasAnyRightBtn = true;
			}
		}

		public static void RecordBuiltinButtonRects(RectangleF winRect, RectangleF weiboRect, RectangleF sdRect)
		{
			_winRect = winRect;
			_weiboRect = weiboRect;
			_sdRect = sdRect;
		}

		public static void AppendMenuItems(ToolStripMenuItem parentMenu, Form owner, Action<string> toggleCallback)
		{
			_ownerForm = owner;
			_toggleVisibilityCallback = toggleCallback;
			AutoUpdateController.BindOwner(owner, toggleCallback);
			if (parentMenu == null)
			{
				return;
			}
			_miScreenshot = new ToolStripMenuItem("截图");
			_miScreenshot.Checked = ShowScreenshotBtn;
			_miScreenshot.Click += delegate
			{
				ShowScreenshotBtn = !ShowScreenshotBtn;
				if (!ShowScreenshotBtn && _hoverId == 1)
				{
					_hoverId = 0;
				}
				SyncMenuChecks();
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("extra");
				}
			};
			_miColorPicker = new ToolStripMenuItem("调色板");
			_miColorPicker.Checked = ShowColorPickerBtn;
			_miColorPicker.Click += delegate
			{
				ShowColorPickerBtn = !ShowColorPickerBtn;
				if (!ShowColorPickerBtn && _hoverId == 2)
				{
					_hoverId = 0;
				}
				SyncMenuChecks();
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("extra");
				}
			};
			_miRuler = new ToolStripMenuItem("像素尺子");
			_miRuler.Checked = ShowRulerBtn;
			_miRuler.Click += delegate
			{
				ShowRulerBtn = !ShowRulerBtn;
				if (!ShowRulerBtn && _hoverId == 3)
				{
					_hoverId = 0;
				}
				SyncMenuChecks();
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("extra");
				}
			};
			_miRecorder = new ToolStripMenuItem("录屏");
			_miRecorder.Checked = ScreenRecorderController.ShowRecorderBtn;
			_miRecorder.Click += delegate
			{
				ScreenRecorderController.ShowRecorderBtn = !ScreenRecorderController.ShowRecorderBtn;
				if (!ScreenRecorderController.ShowRecorderBtn && _hoverId == 4)
				{
					_hoverId = 0;
				}
				SyncMenuChecks();
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("extra");
				}
			};
			_miTimer = new ToolStripMenuItem("定时器");
			_miTimer.Checked = CountdownTimerController.ShowTimerBtn;
			_miTimer.Click += delegate
			{
				CountdownTimerController.ShowTimerBtn = !CountdownTimerController.ShowTimerBtn;
				if (!CountdownTimerController.ShowTimerBtn && _hoverId == 5)
				{
					_hoverId = 0;
				}
				SyncMenuChecks();
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("extra");
				}
			};
			_miSpeedTest = new ToolStripMenuItem("测网速");
			_miSpeedTest.Checked = SpeedTestController.ShowSpeedTestBtn;
			_miSpeedTest.Click += delegate
			{
				SpeedTestController.ShowSpeedTestBtn = !SpeedTestController.ShowSpeedTestBtn;
				if (!SpeedTestController.ShowSpeedTestBtn && _hoverId == 6)
				{
					_hoverId = 0;
				}
				SyncMenuChecks();
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("extra");
				}
			};
			_miQuickSites = new ToolStripMenuItem("常用页面");
			_miQuickSites.Checked = QuickSitesController.ShowQuickSitesBtn;
			_miQuickSites.Click += delegate
			{
				QuickSitesController.ShowQuickSitesBtn = !QuickSitesController.ShowQuickSitesBtn;
				if (!QuickSitesController.ShowQuickSitesBtn && _hoverId == 7)
				{
					_hoverId = 0;
				}
				SyncMenuChecks();
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("extra");
				}
			};
			_miWifi = new ToolStripMenuItem("Wi-Fi 密码");
			_miWifi.Checked = WifiPasswordController.ShowWifiBtn;
			_miWifi.Click += delegate
			{
				WifiPasswordController.ShowWifiBtn = !WifiPasswordController.ShowWifiBtn;
				if (!WifiPasswordController.ShowWifiBtn)
				{
					if (_hoverId == 8)
					{
						_hoverId = 0;
					}
					WifiPasswordController.ClosePanel(_ownerForm, null);
				}
				SyncMenuChecks();
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("extra");
				}
			};
			_miLanTransfer = new ToolStripMenuItem("局域网快传");
			_miLanTransfer.Checked = LanFileTransferController.ShowLanTransferBtn;
			_miLanTransfer.Click += delegate
			{
				LanFileTransferController.ShowLanTransferBtn = !LanFileTransferController.ShowLanTransferBtn;
				if (!LanFileTransferController.ShowLanTransferBtn)
				{
					if (_hoverId == 9)
					{
						_hoverId = 0;
					}
					LanFileTransferController.ClosePanel(_ownerForm, null);
					LanFileTransferController.StopNetworkService();
				}
				else
				{
					LanFileTransferController.StartNetworkService();
					LanFileTransferController.BroadcastHelloAsync();
				}
				SyncMenuChecks();
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("extra");
				}
			};
			_miDisplay = new ToolStripMenuItem("屏幕亮度");
			_miDisplay.Checked = DisplayControlController.ShowDisplayBtn;
			_miDisplay.Click += delegate
			{
				DisplayControlController.ShowDisplayBtn = !DisplayControlController.ShowDisplayBtn;
				if (!DisplayControlController.ShowDisplayBtn)
				{
					if (_hoverId == 10)
					{
						_hoverId = 0;
					}
					DisplayControlController.ClosePanel(_ownerForm, null);
				}
				SyncMenuChecks();
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("extra");
				}
			};
			parentMenu.DropDownItems.Add(new ToolStripSeparator());
			parentMenu.DropDownItems.Add(_miScreenshot);
			parentMenu.DropDownItems.Add(_miColorPicker);
			parentMenu.DropDownItems.Add(_miRuler);
			parentMenu.DropDownItems.Add(_miRecorder);
			parentMenu.DropDownItems.Add(_miTimer);
			parentMenu.DropDownItems.Add(_miSpeedTest);
			parentMenu.DropDownItems.Add(_miQuickSites);
			parentMenu.DropDownItems.Add(_miWifi);
			parentMenu.DropDownItems.Add(_miLanTransfer);
			parentMenu.DropDownItems.Add(_miDisplay);
		}

		public static void OrganizeContextMenu(ContextMenuStrip menu, Form owner)
		{
			_ownerForm = owner;
			if (!_specialDateHooked && owner != null)
			{
				_specialDateHooked = true;
				owner.Shown += delegate
				{
					ScheduleSpecialDateGreeting();
				};
			}
			if (menu == null || menu.Items.Count < 22)
			{
				return;
			}
			ToolStripMenuItem toolStripMenuItem = menu.Items[0] as ToolStripMenuItem;
			_miTunToggleRef = menu.Items[2] as ToolStripMenuItem;
			_miModeParentRef = menu.Items[3] as ToolStripMenuItem;
			_miSyncSetupRef = menu.Items[4] as ToolStripMenuItem;
			_miSessionStatsRef = menu.Items[5] as ToolStripMenuItem;
			_miMonitorModeRef = menu.Items[6] as ToolStripMenuItem;
			_miToggleWinBarRef = menu.Items[8] as ToolStripMenuItem;
			ToolStripMenuItem toolStripMenuItem2 = menu.Items[9] as ToolStripMenuItem;
			ToolStripMenuItem toolStripMenuItem3 = menu.Items[10] as ToolStripMenuItem;
			ToolStripMenuItem toolStripMenuItem4 = menu.Items[11] as ToolStripMenuItem;
			ToolStripMenuItem toolStripMenuItem5 = menu.Items[12] as ToolStripMenuItem;
			ToolStripMenuItem toolStripMenuItem6 = menu.Items[13] as ToolStripMenuItem;
			ToolStripMenuItem toolStripMenuItem7 = menu.Items[14] as ToolStripMenuItem;
			_miRunAsAdminRef = menu.Items[15] as ToolStripMenuItem;
			_miOpenVergeRef = menu.Items[17] as ToolStripMenuItem;
			ToolStripMenuItem toolStripMenuItem8 = menu.Items[18] as ToolStripMenuItem;
			_miShowHideRef = menu.Items[19] as ToolStripMenuItem;
			ToolStripMenuItem toolStripMenuItem9 = menu.Items[21] as ToolStripMenuItem;
			menu.Items.Clear();
			if (toolStripMenuItem != null)
			{
				toolStripMenuItem.Text = "开发者：张怡";
				toolStripMenuItem.Enabled = true;
				toolStripMenuItem.Click += delegate
				{
					try
					{
						menu.Close();
					}
					catch
					{
					}
					LaunchDeveloperFirework();
				};
			}
			if (_miToggleWinBarRef != null)
			{
				_miToggleWinBarRef.Text = "窗口面板";
			}
			if (toolStripMenuItem2 != null)
			{
				toolStripMenuItem2.Text = "始终置顶";
			}
			if (toolStripMenuItem3 != null)
			{
				toolStripMenuItem3.Text = "锁定位置";
			}
			if (toolStripMenuItem4 != null)
			{
				toolStripMenuItem4.Text = "主题配色";
			}
			if (toolStripMenuItem5 != null)
			{
				toolStripMenuItem5.Text = "透明度";
			}
			if (toolStripMenuItem7 != null)
			{
				toolStripMenuItem7.Text = "开机自启";
			}
			if (toolStripMenuItem8 != null)
			{
				toolStripMenuItem8.Text = "重置位置与大小";
			}
			if (_miOpenVergeRef != null)
			{
				_miOpenVergeRef.Text = "打开 Clash Verge";
			}
			if (toolStripMenuItem9 != null)
			{
				toolStripMenuItem9.Text = "退出";
			}
			if (toolStripMenuItem6 != null)
			{
				toolStripMenuItem6.Text = "功能按钮";
				if (toolStripMenuItem6.DropDownItems.Count >= 4)
				{
					_miBtnTunRef = toolStripMenuItem6.DropDownItems[0] as ToolStripMenuItem;
					_miBtnWinRef = toolStripMenuItem6.DropDownItems[1] as ToolStripMenuItem;
					_miBtnWeiboRef = toolStripMenuItem6.DropDownItems[2] as ToolStripMenuItem;
					_miBtnShutdownRef = toolStripMenuItem6.DropDownItems[3] as ToolStripMenuItem;
					if (_miBtnWinRef != null)
					{
						_miBtnWinRef.Text = "窗口列表";
					}
					if (_miBtnWeiboRef != null)
					{
						_miBtnWeiboRef.Text = "微博热搜";
					}
					if (_miBtnShutdownRef != null)
					{
						_miBtnShutdownRef.Text = "定时关机";
					}
				}
			}
			_miProxyGroup = new ToolStripMenuItem("代理控制");
			if (_miTunToggleRef != null)
			{
				_miProxyGroup.DropDownItems.Add(_miTunToggleRef);
			}
			if (_miModeParentRef != null)
			{
				_miProxyGroup.DropDownItems.Add(_miModeParentRef);
			}
			if (_miSyncSetupRef != null)
			{
				_miProxyGroup.DropDownItems.Add(_miSyncSetupRef);
			}
			if (_miSessionStatsRef != null)
			{
				_miProxyGroup.DropDownItems.Add(_miSessionStatsRef);
			}
			if (_miOpenVergeRef != null)
			{
				_miProxyGroup.DropDownItems.Add(new ToolStripSeparator());
				_miProxyGroup.DropDownItems.Add(_miOpenVergeRef);
			}
			ToolStripMenuItem toolStripMenuItem10 = new ToolStripMenuItem("外观与窗口");
			if (toolStripMenuItem4 != null)
			{
				toolStripMenuItem10.DropDownItems.Add(toolStripMenuItem4);
			}
			if (toolStripMenuItem5 != null)
			{
				toolStripMenuItem10.DropDownItems.Add(toolStripMenuItem5);
			}
			toolStripMenuItem10.DropDownItems.Add(new ToolStripSeparator());
			if (toolStripMenuItem2 != null)
			{
				toolStripMenuItem10.DropDownItems.Add(toolStripMenuItem2);
			}
			if (toolStripMenuItem3 != null)
			{
				toolStripMenuItem10.DropDownItems.Add(toolStripMenuItem3);
			}
			if (toolStripMenuItem8 != null)
			{
				toolStripMenuItem10.DropDownItems.Add(toolStripMenuItem8);
			}
			ToolStripMenuItem toolStripMenuItem11 = new ToolStripMenuItem("系统设置");
			if (toolStripMenuItem7 != null)
			{
				toolStripMenuItem11.DropDownItems.Add(toolStripMenuItem7);
			}
			if (_miRunAsAdminRef != null)
			{
				toolStripMenuItem11.DropDownItems.Add(_miRunAsAdminRef);
			}
			toolStripMenuItem11.DropDownItems.Add(new ToolStripSeparator());
			_miStartupQuote = new ToolStripMenuItem("启动语录特效（联网）");
			_miStartupQuote.Checked = DailyQuoteController.Enabled;
			_miStartupQuote.Click += delegate
			{
				DailyQuoteController.Enabled = !DailyQuoteController.Enabled;
				_miStartupQuote.Checked = DailyQuoteController.Enabled;
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("redraw");
				}
			};
			toolStripMenuItem11.DropDownItems.Add(_miStartupQuote);
			ToolStripMenuItem toolStripMenuItem12 = new ToolStripMenuItem("预览下一句语录");
			toolStripMenuItem12.Click += delegate
			{
				try
				{
					menu.Close();
				}
				catch
				{
				}
				DailyQuoteController.PreviewNextQuote(_ownerForm);
			};
			toolStripMenuItem11.DropDownItems.Add(toolStripMenuItem12);
			ToolStripMenuItem toolStripMenuItem13 = new ToolStripMenuItem("预览上一句语录");
			toolStripMenuItem13.Click += delegate
			{
				try
				{
					menu.Close();
				}
				catch
				{
				}
				DailyQuoteController.PreviewPreviousQuote(_ownerForm);
			};
			toolStripMenuItem11.DropDownItems.Add(toolStripMenuItem13);
			toolStripMenuItem11.DropDownItems.Add(new ToolStripSeparator());
			_miAutoUpdate = new ToolStripMenuItem("自动检查更新（GitHub）");
			_miAutoUpdate.Checked = AutoUpdateController.AutoCheckEnabled;
			_miAutoUpdate.Click += delegate
			{
				AutoUpdateController.AutoCheckEnabled = !AutoUpdateController.AutoCheckEnabled;
				_miAutoUpdate.Checked = AutoUpdateController.AutoCheckEnabled;
				if (_toggleVisibilityCallback != null)
				{
					_toggleVisibilityCallback("redraw");
				}
			};
			toolStripMenuItem11.DropDownItems.Add(_miAutoUpdate);
			ToolStripMenuItem miCheckUpdateNow = new ToolStripMenuItem("立即检查更新");
			miCheckUpdateNow.Click += delegate
			{
				try
				{
					menu.Close();
				}
				catch
				{
				}
				AutoUpdateController.CheckForUpdatesAsync(_ownerForm, true);
			};
			toolStripMenuItem11.DropDownItems.Add(miCheckUpdateNow);
			if (_miShowHideRef != null)
			{
				toolStripMenuItem11.DropDownItems.Add(new ToolStripSeparator());
				toolStripMenuItem11.DropDownItems.Add(_miShowHideRef);
			}
			if (toolStripMenuItem != null)
			{
				menu.Items.Add(toolStripMenuItem);
			}
			menu.Items.Add(new ToolStripSeparator());
			menu.Items.Add(_miProxyGroup);
			if (_miMonitorModeRef != null)
			{
				menu.Items.Add(_miMonitorModeRef);
			}
			if (_miToggleWinBarRef != null)
			{
				menu.Items.Add(_miToggleWinBarRef);
			}
			menu.Items.Add(new ToolStripSeparator());
			if (toolStripMenuItem6 != null)
			{
				menu.Items.Add(toolStripMenuItem6);
			}
			menu.Items.Add(toolStripMenuItem10);
			menu.Items.Add(toolStripMenuItem11);
			ToolStripMenuItem miAbout = new ToolStripMenuItem("关于");
			miAbout.Click += delegate
			{
				try
				{
					menu.Close();
				}
				catch
				{
				}
				ShowAboutDialog(_ownerForm);
			};
			menu.Items.Add(miAbout);
			menu.Items.Add(new ToolStripSeparator());
			if (toolStripMenuItem9 != null)
			{
				menu.Items.Add(toolStripMenuItem9);
			}
			SyncMenuChecks();
		}

		public static void ShowAboutDialog(Form owner)
		{
			try
			{
				if (_activeAboutForm != null && !_activeAboutForm.IsDisposed)
				{
					_activeAboutForm.BringToFront();
					_activeAboutForm.Activate();
					return;
				}
				string themeId = null;
				if (owner != null)
				{
					try
					{
						System.Reflection.FieldInfo sf = owner.GetType().GetField("_settings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
						if (sf != null)
						{
							AppSettings st = sf.GetValue(owner) as AppSettings;
							if (st != null)
							{
								themeId = st.ThemeId;
							}
						}
					}
					catch
					{
					}
				}
				if (string.IsNullOrEmpty(themeId))
				{
					themeId = AppSettings.Load().ThemeId;
				}
				ThemePalette palette = ThemePalette.Get(themeId);
				_activeAboutForm = new AboutDialogForm(palette);
				_activeAboutForm.FormClosed += delegate
				{
					_activeAboutForm = null;
				};
				_activeAboutForm.Show();
				_activeAboutForm.Activate();
			}
			catch
			{
			}
		}

		public static void SyncMenuChecks()
		{
			if (_miScreenshot != null)
			{
				_miScreenshot.Checked = ShowScreenshotBtn;
			}
			if (_miColorPicker != null)
			{
				_miColorPicker.Checked = ShowColorPickerBtn;
			}
			if (_miRuler != null)
			{
				_miRuler.Checked = ShowRulerBtn;
			}
			if (_miRecorder != null)
			{
				_miRecorder.Checked = ScreenRecorderController.ShowRecorderBtn;
			}
			if (_miTimer != null)
			{
				_miTimer.Checked = CountdownTimerController.ShowTimerBtn;
			}
			if (_miSpeedTest != null)
			{
				_miSpeedTest.Checked = SpeedTestController.ShowSpeedTestBtn;
			}
			if (_miQuickSites != null)
			{
				_miQuickSites.Checked = QuickSitesController.ShowQuickSitesBtn;
			}
			if (_miWifi != null)
			{
				_miWifi.Checked = WifiPasswordController.ShowWifiBtn;
			}
			if (_miLanTransfer != null)
			{
				_miLanTransfer.Checked = LanFileTransferController.ShowLanTransferBtn;
			}
			if (_miDisplay != null)
			{
				_miDisplay.Checked = DisplayControlController.ShowDisplayBtn;
			}
			if (_miStartupQuote != null)
			{
				_miStartupQuote.Checked = DailyQuoteController.Enabled;
			}
			if (_miAutoUpdate != null)
			{
				_miAutoUpdate.Checked = AutoUpdateController.AutoCheckEnabled;
			}
			if (_miMonitorModeRef != null)
			{
				string text = _miMonitorModeRef.Text ?? "";
				if (text.IndexOf("CPU", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					_miMonitorModeRef.Text = "切换 CPU / GPU";
				}
				else if (text.IndexOf("流量", StringComparison.Ordinal) >= 0 || text.IndexOf("网速", StringComparison.Ordinal) >= 0)
				{
					_miMonitorModeRef.Text = "切换网速监控";
				}
			}
			if (_miShowHideRef != null)
			{
				string text2 = _miShowHideRef.Text ?? "";
				if (text2.IndexOf("显示", StringComparison.Ordinal) >= 0)
				{
					_miShowHideRef.Text = "显示悬浮窗";
				}
				else if (text2.IndexOf("隐藏", StringComparison.Ordinal) >= 0)
				{
					_miShowHideRef.Text = "隐藏悬浮窗";
				}
			}
			if (_miRunAsAdminRef != null)
			{
				_miRunAsAdminRef.Text = (_miRunAsAdminRef.Checked ? "管理员权限（已启用）" : "管理员身份重启");
			}
			if (_miBtnTunRef != null)
			{
				_miBtnTunRef.Text = (_miBtnTunRef.Enabled ? "TUN 开关" : "TUN 开关（未检测 Clash）");
			}
			if (_miTunToggleRef != null)
			{
				string text3 = _miTunToggleRef.Text ?? "";
				if (text3.IndexOf("开启", StringComparison.Ordinal) >= 0)
				{
					_miTunToggleRef.Text = "开启 TUN 模式";
				}
				else if (text3.IndexOf("关闭", StringComparison.Ordinal) >= 0)
				{
					_miTunToggleRef.Text = "关闭 TUN 模式";
				}
				else if (text3.IndexOf("重新连接", StringComparison.Ordinal) >= 0)
				{
					_miTunToggleRef.Text = "连接 Clash Verge";
				}
				else if (text3.IndexOf("切换", StringComparison.Ordinal) >= 0)
				{
					_miTunToggleRef.Text = "正在切换 TUN...";
				}
				else if (text3.IndexOf("配置", StringComparison.Ordinal) >= 0)
				{
					_miTunToggleRef.Text = "正在配置同步...";
				}
			}
			if (_miSyncSetupRef != null)
			{
				_miSyncSetupRef.Text = (_miSyncSetupRef.Checked ? "热键同步（已启用）" : "配置 Clash 热键同步");
			}
			if (_miSessionStatsRef != null)
			{
				string text4 = _miSessionStatsRef.Text ?? "";
				if (text4.StartsWith("本次已消耗：", StringComparison.Ordinal))
				{
					text4 = "流量：" + text4.Substring("本次已消耗：".Length);
					text4 = text4.Replace(" - 清零", "（点击清零）");
					_miSessionStatsRef.Text = text4;
				}
			}
			if (_miProxyGroup != null)
			{
				bool visible = false;
				if (_miTunToggleRef != null && _miTunToggleRef.Available)
				{
					visible = true;
				}
				if (_miModeParentRef != null && _miModeParentRef.Available)
				{
					visible = true;
				}
				if (_miOpenVergeRef != null && _miOpenVergeRef.Available)
				{
					visible = true;
				}
				_miProxyGroup.Visible = visible;
			}
		}

		public static string GetSpecialDateGreeting(DateTime dt)
		{
			if (dt.Month == 8 && dt.Day == 23)
			{
				return "张怡生日快乐！";
			}
			if (dt.Month == 10 && dt.Day == 9)
			{
				return "杜丹丹生日快乐！";
			}
			if (dt.Month == 2 && dt.Day == 21)
			{
				return "张博文生日快乐！";
			}
			if (dt.Month == 10 && dt.Day == 28)
			{
				int num = dt.Year - 2020;
				if (num <= 0)
				{
					return "结婚纪念日快乐！";
				}
				return string.Format("结婚{0}周年快乐！", num);
			}
			return null;
		}

		private static void ScheduleSpecialDateGreeting()
		{
			string greeting = GetSpecialDateGreeting(DateTime.Now);
			if (!string.IsNullOrEmpty(greeting))
			{
				System.Windows.Forms.Timer delay = new System.Windows.Forms.Timer();
				delay.Interval = 600;
				delay.Tick += delegate
				{
					delay.Stop();
					delay.Dispose();
					LaunchRomanticEffect(greeting);
				};
				delay.Start();
			}
			else if (DailyQuoteController.Enabled)
			{
				System.Windows.Forms.Timer qDelay = new System.Windows.Forms.Timer();
				qDelay.Interval = 650;
				qDelay.Tick += delegate
				{
					qDelay.Stop();
					qDelay.Dispose();
					DailyQuoteController.FetchAndLaunchAsync(_ownerForm, false);
				};
				qDelay.Start();
			}
		}

		public static void LaunchDeveloperFirework()
		{
			LaunchRomanticEffect("杜丹丹");
		}

		public static void LaunchRomanticEffect(string displayText)
		{
			try
			{
				if (string.IsNullOrEmpty(displayText))
				{
					displayText = "杜丹丹";
				}
				if (_effectBag.Count == 0)
				{
					_effectBag.Add(0);
					_effectBag.Add(1);
					_effectBag.Add(2);
					_effectBag.Add(3);
				}
				int num = _effectRng.Next(_effectBag.Count);
				if (_effectBag.Count > 1 && _effectBag[num] == _lastEffectMode)
				{
					num = (num + 1) % _effectBag.Count;
				}
				int num2 = _effectBag[num];
				_effectBag.RemoveAt(num);
				_lastEffectMode = num2;
				if (num2 == 0)
				{
					FireworkLoveForm fireworkLoveForm = new FireworkLoveForm(displayText);
					fireworkLoveForm.Show();
				}
				else
				{
					RomanticEffectForm romanticEffectForm = new RomanticEffectForm(num2, displayText);
					romanticEffectForm.Show();
				}
			}
			catch
			{
			}
		}

		private static int HitTestExtra(Point pt)
		{
			PointF pt2 = new PointF(pt.X, pt.Y);
			float num = 2f * _lastScale;
			if (ShowScreenshotBtn && !_screenshotRect.IsEmpty && RectangleF.Inflate(_screenshotRect, num, num).Contains(pt2))
			{
				return 1;
			}
			if (ShowColorPickerBtn && !_colorPickerRect.IsEmpty && RectangleF.Inflate(_colorPickerRect, num, num).Contains(pt2))
			{
				return 2;
			}
			if (ShowRulerBtn && !_rulerRect.IsEmpty && RectangleF.Inflate(_rulerRect, num, num).Contains(pt2))
			{
				return 3;
			}
			if (ScreenRecorderController.ShowRecorderBtn && !_recorderRect.IsEmpty && RectangleF.Inflate(_recorderRect, num, num).Contains(pt2))
			{
				return 4;
			}
			if (CountdownTimerController.ShowTimerBtn && !_timerRect.IsEmpty && RectangleF.Inflate(_timerRect, num, num).Contains(pt2))
			{
				return 5;
			}
			if (SpeedTestController.ShowSpeedTestBtn && !_speedTestRect.IsEmpty && RectangleF.Inflate(_speedTestRect, num, num).Contains(pt2))
			{
				return 6;
			}
			if (QuickSitesController.ShowQuickSitesBtn && !_quickSitesRect.IsEmpty && RectangleF.Inflate(_quickSitesRect, num, num).Contains(pt2))
			{
				return 7;
			}
			if (WifiPasswordController.ShowWifiBtn && !_wifiRect.IsEmpty && RectangleF.Inflate(_wifiRect, num, num).Contains(pt2))
			{
				return 8;
			}
			if (LanFileTransferController.ShowLanTransferBtn && !_lanTransferRect.IsEmpty && RectangleF.Inflate(_lanTransferRect, num, num).Contains(pt2))
			{
				return 9;
			}
			if (DisplayControlController.ShowDisplayBtn && !_displayRect.IsEmpty && RectangleF.Inflate(_displayRect, num, num).Contains(pt2))
			{
				return 10;
			}
			if (AutoUpdateController.HasUpdate && !_updateRect.IsEmpty && RectangleF.Inflate(_updateRect, num, num).Contains(pt2))
			{
				return AutoUpdateController.HitHeaderBtn;
			}
			int num2 = ScreenRecorderController.HitTestPanel(_ownerForm, pt);
			if (num2 != 0)
			{
				return num2;
			}
			int num3 = CountdownTimerController.HitTestPanel(_ownerForm, pt);
			if (num3 != 0)
			{
				return num3;
			}
			int num4 = ColorStudioController.HitTestPanel(_ownerForm, pt);
			if (num4 != 0)
			{
				return num4;
			}
			int num5 = SpeedTestController.HitTestPanel(_ownerForm, pt);
			if (num5 != 0)
			{
				return num5;
			}
			int num6 = QuickSitesController.HitTestPanel(_ownerForm, pt);
			if (num6 != 0)
			{
				return num6;
			}
			int num7 = WifiPasswordController.HitTestPanel(_ownerForm, pt);
			if (num7 != 0)
			{
				return num7;
			}
			int num8 = LanFileTransferController.HitTestPanel(_ownerForm, pt);
			if (num8 != 0)
			{
				return num8;
			}
			int num9 = DisplayControlController.HitTestPanel(_ownerForm, pt);
			if (num9 != 0)
			{
				return num9;
			}
			int num10 = AutoUpdateController.HitTestPanel(_ownerForm, pt);
			if (num10 != 0)
			{
				return num10;
			}
			return 0;
		}

		public static bool HandleMouseDown(Point pt, bool alreadyHit)
		{
			HideHeaderTooltip(true);
			if (alreadyHit)
			{
				_downId = 0;
				return false;
			}
			_downId = HitTestExtra(pt);
			if (_downId == 30 || _downId == 31)
			{
				ColorStudioController.TryBeginDrag(_ownerForm, _downId, pt);
			}
			else if (_downId >= DisplayControlController.HitSliderBrightness && _downId <= DisplayControlController.HitSliderGamma)
			{
				DisplayControlController.TryBeginDrag(_ownerForm, _downId, pt);
			}
			return _downId != 0;
		}

		public static bool HandleDragMove(Point pt)
		{
			if (ColorStudioController.HandleDragMove(pt))
			{
				return true;
			}
			return DisplayControlController.HandleDragMove(pt);
		}

		public static bool IsDownOnAnyExtra()
		{
			return _downId != 0;
		}

		public static bool UpdateHover(Point pt, bool blocked)
		{
			int num = ((!blocked) ? HitTestExtra(pt) : 0);
			bool result = num != _hoverId;
			_hoverId = num;
			return result;
		}

		public static bool IsHoveringAnyExtra()
		{
			return _hoverId != 0;
		}

		public static bool ClearHover()
		{
			HideHeaderTooltip(false);
			if (_hoverId == 0)
			{
				return false;
			}
			_hoverId = 0;
			return true;
		}

		public static void UpdateHeaderTooltip(Form owner, bool hoverWin, bool hoverWeibo, bool hoverShutdown)
		{
			string text = null;
			RectangleF rectangleF = RectangleF.Empty;
			if (hoverWin && !_winRect.IsEmpty)
			{
				text = "窗口列表";
				rectangleF = _winRect;
			}
			else if (hoverWeibo && !_weiboRect.IsEmpty)
			{
				text = "微博热搜";
				rectangleF = _weiboRect;
			}
			else if (hoverShutdown && !_sdRect.IsEmpty)
			{
				text = "定时关机";
				rectangleF = _sdRect;
			}
			else if (_hoverId == 1 && !_screenshotRect.IsEmpty)
			{
				text = "截图";
				rectangleF = _screenshotRect;
			}
			else if (_hoverId == 2 && !_colorPickerRect.IsEmpty)
			{
				text = "调色板";
				rectangleF = _colorPickerRect;
			}
			else if (_hoverId == 3 && !_rulerRect.IsEmpty)
			{
				text = "像素尺子";
				rectangleF = _rulerRect;
			}
			else if (_hoverId == 4 && !_recorderRect.IsEmpty)
			{
				text = "录屏";
				rectangleF = _recorderRect;
			}
			else if (_hoverId == 5 && !_timerRect.IsEmpty)
			{
				text = "定时器";
				rectangleF = _timerRect;
			}
			else if (_hoverId == 6 && !_speedTestRect.IsEmpty)
			{
				text = "测网速";
				rectangleF = _speedTestRect;
			}
			else if (_hoverId == 7 && !_quickSitesRect.IsEmpty)
			{
				text = "常用页面";
				rectangleF = _quickSitesRect;
			}
			else if (_hoverId == 8 && !_wifiRect.IsEmpty)
			{
				text = "Wi-Fi 密码";
				rectangleF = _wifiRect;
			}
			else if (_hoverId == 9 && !_lanTransferRect.IsEmpty)
			{
				text = "局域网快传";
				rectangleF = _lanTransferRect;
			}
			else if (_hoverId == 10 && !_displayRect.IsEmpty)
			{
				text = "屏幕亮度";
				rectangleF = _displayRect;
			}
			else if (_hoverId == AutoUpdateController.HitHeaderBtn && !_updateRect.IsEmpty)
			{
				text = AutoUpdateController.HeaderTooltipText;
				rectangleF = _updateRect;
			}
			if (string.IsNullOrEmpty(text) || owner == null || owner.IsDisposed || !owner.Visible)
			{
				HideHeaderTooltip(false);
				return;
			}
			string text2 = text + "|" + owner.Left + "," + owner.Top + "|" + (int)rectangleF.X + "," + (int)rectangleF.Y;
			if (text2 == _pendingTipKey)
			{
				return;
			}
			if (_headerTooltip != null && !_headerTooltip.IsDisposed && _headerTooltip.Visible)
			{
				_headerTooltip.FadeOut();
			}
			_pendingTipKey = text2;
			_pendingTipText = text;
			_pendingTipTop = owner.PointToScreen(new Point((int)Math.Round(rectangleF.X + rectangleF.Width * 0.5f), (int)Math.Round(rectangleF.Y)));
			_pendingTipBot = owner.PointToScreen(new Point((int)Math.Round(rectangleF.X + rectangleF.Width * 0.5f), (int)Math.Round(rectangleF.Bottom)));
			if (_tipDelayTimer == null)
			{
				_tipDelayTimer = new System.Windows.Forms.Timer();
				_tipDelayTimer.Interval = 1000;
				_tipDelayTimer.Tick += delegate
				{
					_tipDelayTimer.Stop();
					if (!string.IsNullOrEmpty(_pendingTipText))
					{
						if (_headerTooltip == null || _headerTooltip.IsDisposed)
						{
							_headerTooltip = new HeaderTooltipForm();
						}
						_headerTooltip.ShowTipAnimated(_pendingTipText, _pendingTipTop, _pendingTipBot);
					}
				};
			}
			_tipDelayTimer.Stop();
			_tipDelayTimer.Start();
		}

		public static void HideHeaderTooltip(bool immediate)
		{
			_pendingTipKey = "";
			_pendingTipText = "";
			if (_tipDelayTimer != null)
			{
				_tipDelayTimer.Stop();
			}
			if (_headerTooltip != null && !_headerTooltip.IsDisposed && _headerTooltip.Visible)
			{
				if (immediate)
				{
					_headerTooltip.HideImmediate();
				}
				else
				{
					_headerTooltip.FadeOut();
				}
			}
		}

		public static int FinishMouseUp(Point pt, bool isClick)
		{
			if (ColorStudioController.IsDragging)
			{
				ColorStudioController.EndDrag();
				_downId = 0;
				return 0;
			}
			if (DisplayControlController.IsDragging)
			{
				DisplayControlController.EndDrag();
				_downId = 0;
				return 0;
			}
			int result = 0;
			if (isClick && _downId != 0 && HitTestExtra(pt) == _downId)
			{
				result = _downId;
			}
			_downId = 0;
			return result;
		}

		public static void ExecuteExtraButton(int id, Form owner)
		{
			_ownerForm = owner;
			HideHeaderTooltip(true);
			switch (id)
			{
			case 1:
				ScreenRecorderController.OnOtherToolActivated(owner, _toggleVisibilityCallback);
				OpenScreenshot(owner);
				return;
			case 2:
				ScreenRecorderController.OnOtherToolActivated(owner, _toggleVisibilityCallback);
				OpenColorPicker(owner);
				return;
			case 3:
				ScreenRecorderController.OnOtherToolActivated(owner, _toggleVisibilityCallback);
				ToggleRuler(owner);
				return;
			case 4:
				ScreenRecorderController.ToggleFromHeaderButton(owner, _toggleVisibilityCallback);
				return;
			case 5:
				ScreenRecorderController.OnOtherToolActivated(owner, _toggleVisibilityCallback);
				CountdownTimerController.ToggleFromHeaderButton(owner, _toggleVisibilityCallback);
				return;
			case 6:
				ScreenRecorderController.OnOtherToolActivated(owner, _toggleVisibilityCallback);
				SpeedTestController.ToggleFromHeaderButton(owner, _toggleVisibilityCallback);
				return;
			case 7:
				ScreenRecorderController.OnOtherToolActivated(owner, _toggleVisibilityCallback);
				QuickSitesController.ToggleFromHeaderButton(owner, _toggleVisibilityCallback);
				return;
			case 8:
				ScreenRecorderController.OnOtherToolActivated(owner, _toggleVisibilityCallback);
				WifiPasswordController.ToggleFromHeaderButton(owner, _toggleVisibilityCallback);
				return;
			case 9:
				ScreenRecorderController.OnOtherToolActivated(owner, _toggleVisibilityCallback);
				LanFileTransferController.ToggleFromHeaderButton(owner, _toggleVisibilityCallback);
				return;
			case 10:
				ScreenRecorderController.OnOtherToolActivated(owner, _toggleVisibilityCallback);
				DisplayControlController.ToggleFromHeaderButton(owner, _toggleVisibilityCallback);
				return;
			case 11:
			case 12:
			case 13:
			case 14:
			case 15:
			case 16:
			case 17:
			case 18:
			case 19:
				ScreenRecorderController.ExecutePanelButton(id, owner, _toggleVisibilityCallback);
				return;
			}
			if (id >= 21 && id <= 27)
			{
				CountdownTimerController.ExecutePanelButton(id, owner, _toggleVisibilityCallback);
			}
			else if (id >= 30 && id <= 50)
			{
				ColorStudioController.ExecutePanelButton(id, owner, _toggleVisibilityCallback);
			}
			else if (id == 51 || id == 52)
			{
				SpeedTestController.ExecutePanelButton(id, owner, _toggleVisibilityCallback);
			}
			else if (id >= 61 && id < 500)
			{
				QuickSitesController.ExecutePanelButton(id, owner, _toggleVisibilityCallback);
			}
			else if (id >= 600 && id < 1000)
			{
				WifiPasswordController.ExecutePanelButton(id, owner, _toggleVisibilityCallback);
			}
			else if (id >= 1000 && id < 1500)
			{
				LanFileTransferController.ExecutePanelButton(id, owner, _toggleVisibilityCallback);
			}
			else if (id >= 1500 && id < 1600)
			{
				DisplayControlController.ExecutePanelButton(id, owner, _toggleVisibilityCallback);
			}
			else if (id == AutoUpdateController.HitHeaderBtn)
			{
				ScreenRecorderController.OnOtherToolActivated(owner, _toggleVisibilityCallback);
				AutoUpdateController.ToggleFromHeaderButton(owner, _toggleVisibilityCallback);
			}
			else if (id > AutoUpdateController.HitHeaderBtn && id < 1650)
			{
				AutoUpdateController.ExecutePanelButton(id, owner, _toggleVisibilityCallback);
			}
		}

		public static int GetCustomPanelLogicalHeight(int panelMode, int cardW)
		{
			switch (panelMode)
			{
			case 4:
				return ScreenRecorderController.GetLogicalPanelHeight(cardW);
			case 5:
				return CountdownTimerController.GetLogicalPanelHeight(cardW);
			case 6:
				return ColorStudioController.GetLogicalPanelHeight(cardW);
			case 7:
				return SpeedTestController.GetLogicalPanelHeight(cardW);
			case 8:
				return QuickSitesController.GetLogicalPanelHeight(cardW);
			case 9:
				return WifiPasswordController.GetLogicalPanelHeight(cardW);
			case 10:
				return LanFileTransferController.GetLogicalPanelHeight(cardW);
			case 11:
				return DisplayControlController.GetLogicalPanelHeight(cardW);
			case 12:
				return AutoUpdateController.GetLogicalPanelHeight(cardW);
			default:
				return 0;
			}
		}

		public static bool HandleCustomPanelMouseWheel(int panelMode, int delta, Form owner)
		{
			if (panelMode == 9)
			{
				return WifiPasswordController.HandleMouseWheel(delta, owner);
			}
			if (panelMode == 10)
			{
				return LanFileTransferController.HandleMouseWheel(delta, owner);
			}
			if (panelMode == 11)
			{
				return DisplayControlController.HandleMouseWheel(delta, _hoverId, owner);
			}
			return false;
		}

		public static void DrawCustomPanel(int panelMode, Graphics g, RectangleF panelRect, bool isLight, Color divider, Color textPrimary, Color textSecondary, Color accent, Color accentBright, float scale)
		{
			switch (panelMode)
			{
			case 4:
				ScreenRecorderController.DrawPanel(g, panelRect, isLight, divider, textPrimary, textSecondary, accent, accentBright, scale, _hoverId);
				break;
			case 5:
				CountdownTimerController.DrawPanel(g, panelRect, isLight, divider, textPrimary, textSecondary, accent, accentBright, scale, _hoverId);
				break;
			case 6:
				ColorStudioController.DrawPanel(g, panelRect, isLight, divider, textPrimary, textSecondary, accent, accentBright, scale, _hoverId);
				break;
			case 7:
				SpeedTestController.DrawPanel(g, panelRect, isLight, divider, textPrimary, textSecondary, accent, accentBright, scale, _hoverId);
				break;
			case 8:
				QuickSitesController.DrawPanel(g, panelRect, isLight, divider, textPrimary, textSecondary, accent, accentBright, scale, _hoverId);
				break;
			case 9:
				WifiPasswordController.DrawPanel(g, panelRect, isLight, divider, textPrimary, textSecondary, accent, accentBright, scale, _hoverId);
				break;
			case 10:
				LanFileTransferController.DrawPanel(g, panelRect, isLight, divider, textPrimary, textSecondary, accent, accentBright, scale, _hoverId);
				break;
			case 11:
				DisplayControlController.DrawPanel(g, panelRect, isLight, divider, textPrimary, textSecondary, accent, accentBright, scale, _hoverId);
				break;
			case 12:
				AutoUpdateController.DrawPanel(g, panelRect, isLight, divider, textPrimary, textSecondary, accent, accentBright, scale, _hoverId);
				break;
			}
		}

		public static void DrawExtraHeaderButtons(Graphics g, bool isDark, Color divider, Color textSecondary, Color accent, Color accentBright, float scale)
		{
			ScreenRecorderController.SyncRegionWithPanelState(_ownerForm);
			CountdownTimerController.SyncDropdownWithPanelState(_ownerForm);
			ColorStudioController.SyncWithPanelState(_ownerForm);
			SpeedTestController.SyncWithPanelState(_ownerForm);
			QuickSitesController.SyncWithPanelState(_ownerForm);
			WifiPasswordController.SyncWithPanelState(_ownerForm);
			LanFileTransferController.SyncWithPanelState(_ownerForm);
			DisplayControlController.SyncWithPanelState(_ownerForm);
			AutoUpdateController.SyncWithPanelState(_ownerForm);
			float s = ((scale > 0.1f) ? scale : 1f);
			if (ShowScreenshotBtn && !_screenshotRect.IsEmpty)
			{
				bool flag = _hoverId == 1;
				DrawPillButtonBg(g, _screenshotRect, isDark, false, flag, divider, Color.FromArgb(14, 165, 233), Color.FromArgb(56, 189, 248), s);
				Color color = (flag ? Color.FromArgb(56, 189, 248) : textSecondary);
				DrawScreenshotIcon(g, _screenshotRect, color, s);
			}
			if (ShowColorPickerBtn && !_colorPickerRect.IsEmpty)
			{
				bool flag2 = ColorStudioController.IsPanelOpen(_ownerForm);
				bool flag3 = _hoverId == 2;
				DrawPillButtonBg(g, _colorPickerRect, isDark, flag2, flag3, divider, Color.FromArgb(168, 85, 247), Color.FromArgb(192, 132, 252), s);
				Color color2 = ((flag2 || flag3) ? Color.FromArgb(192, 132, 252) : textSecondary);
				DrawColorPickerIcon(g, _colorPickerRect, color2, s);
			}
			if (ShowRulerBtn && !_rulerRect.IsEmpty)
			{
				bool flag4 = _activeRuler != null && !_activeRuler.IsDisposed && _activeRuler.Visible;
				bool flag5 = _hoverId == 3;
				Color activeColor = Color.FromArgb(245, 158, 11);
				Color color3 = Color.FromArgb(251, 191, 36);
				DrawPillButtonBg(g, _rulerRect, isDark, flag4, flag5, divider, activeColor, color3, s);
				Color color4 = (flag4 ? color3 : (flag5 ? color3 : textSecondary));
				DrawRulerIcon(g, _rulerRect, color4, s);
			}
			if (ScreenRecorderController.ShowRecorderBtn && !_recorderRect.IsEmpty)
			{
				int state = ScreenRecorderController.State;
				bool flag6 = ScreenRecorderController.IsPanelOpen(_ownerForm) || state != 0;
				bool flag7 = _hoverId == 4;
				Color color5;
				switch (state)
				{
				default:
					color5 = Color.FromArgb(239, 68, 68);
					break;
				case 2:
					color5 = Color.FromArgb(245, 158, 11);
					break;
				case 1:
					color5 = Color.FromArgb(239, 68, 68);
					break;
				}
				Color activeColor2 = color5;
				Color color6;
				switch (state)
				{
				default:
					color6 = Color.FromArgb(248, 113, 113);
					break;
				case 2:
					color6 = Color.FromArgb(251, 191, 36);
					break;
				case 1:
					color6 = Color.FromArgb(248, 113, 113);
					break;
				}
				Color color7 = color6;
				DrawPillButtonBg(g, _recorderRect, isDark, flag6, flag7, divider, activeColor2, color7, s);
				Color color8 = (flag6 ? color7 : (flag7 ? color7 : textSecondary));
				DrawRecorderIcon(g, _recorderRect, color8, state, s);
			}
			if (CountdownTimerController.ShowTimerBtn && !_timerRect.IsEmpty)
			{
				int state2 = CountdownTimerController.State;
				bool flag8 = CountdownTimerController.IsPanelOpen(_ownerForm) || state2 != 0;
				bool flag9 = _hoverId == 5;
				Color activeColor3 = ((state2 == 2) ? Color.FromArgb(245, 158, 11) : Color.FromArgb(99, 102, 241));
				Color color9 = ((state2 == 2) ? Color.FromArgb(251, 191, 36) : Color.FromArgb(129, 140, 248));
				DrawPillButtonBg(g, _timerRect, isDark, flag8, flag9, divider, activeColor3, color9, s);
				Color color10 = (flag8 ? color9 : (flag9 ? color9 : textSecondary));
				DrawTimerIcon(g, _timerRect, color10, state2, s);
			}
			if (SpeedTestController.ShowSpeedTestBtn && !_speedTestRect.IsEmpty)
			{
				bool flag10 = SpeedTestController.IsPanelOpen(_ownerForm);
				bool isTesting = SpeedTestController.IsTesting;
				bool flag11 = flag10 || isTesting;
				bool flag12 = _hoverId == 6;
				Color activeColor4 = Color.FromArgb(14, 165, 233);
				Color color11 = Color.FromArgb(56, 189, 248);
				DrawPillButtonBg(g, _speedTestRect, isDark, flag11, flag12, divider, activeColor4, color11, s);
				Color color12 = ((flag11 || flag12) ? color11 : textSecondary);
				DrawSpeedTestIcon(g, _speedTestRect, color12, isTesting, s);
			}
			if (QuickSitesController.ShowQuickSitesBtn && !_quickSitesRect.IsEmpty)
			{
				bool flag13 = QuickSitesController.IsPanelOpen(_ownerForm);
				bool flag14 = _hoverId == 7;
				Color activeColor5 = Color.FromArgb(16, 185, 129);
				Color color13 = Color.FromArgb(52, 211, 153);
				DrawPillButtonBg(g, _quickSitesRect, isDark, flag13, flag14, divider, activeColor5, color13, s);
				Color color14 = ((flag13 || flag14) ? color13 : textSecondary);
				DrawQuickSitesIcon(g, _quickSitesRect, color14, s);
			}
			if (WifiPasswordController.ShowWifiBtn && !_wifiRect.IsEmpty)
			{
				bool flag15 = WifiPasswordController.IsPanelOpen(_ownerForm);
				bool flag16 = _hoverId == 8;
				Color activeColor6 = Color.FromArgb(6, 182, 212);
				Color color15 = Color.FromArgb(34, 211, 238);
				DrawPillButtonBg(g, _wifiRect, isDark, flag15, flag16, divider, activeColor6, color15, s);
				Color color16 = ((flag15 || flag16) ? color15 : textSecondary);
				WifiPasswordController.DrawHeaderWifiIcon(g, _wifiRect, color16, s);
			}
			if (LanFileTransferController.ShowLanTransferBtn && !_lanTransferRect.IsEmpty)
			{
				bool flag17 = LanFileTransferController.IsPanelOpen(_ownerForm);
				bool isBusy = LanFileTransferController.IsTransferActive;
				bool flag18 = flag17 || isBusy;
				bool flag19 = _hoverId == 9;
				Color activeColor7 = Color.FromArgb(139, 92, 246);
				Color color17 = Color.FromArgb(167, 139, 250);
				DrawPillButtonBg(g, _lanTransferRect, isDark, flag18, flag19, divider, activeColor7, color17, s);
				Color color18 = ((flag18 || flag19) ? color17 : textSecondary);
				LanFileTransferController.DrawHeaderLanIcon(g, _lanTransferRect, color18, isBusy, s);
			}
			if (DisplayControlController.ShowDisplayBtn && !_displayRect.IsEmpty)
			{
				bool dispOpen = DisplayControlController.IsPanelOpen(_ownerForm);
				bool dispActive = DisplayControlController.HasActiveAdjustment;
				bool dispHighlight = dispOpen || dispActive;
				bool dispHover = _hoverId == 10;
				Color dispActColor = Color.FromArgb(245, 158, 11);
				Color dispBrightColor = Color.FromArgb(251, 191, 36);
				DrawPillButtonBg(g, _displayRect, isDark, dispHighlight, dispHover, divider, dispActColor, dispBrightColor, s);
				Color dispIconColor = ((dispHighlight || dispHover) ? dispBrightColor : textSecondary);
				DisplayControlController.DrawHeaderDisplayIcon(g, _displayRect, dispIconColor, dispActive, s);
			}
			if (AutoUpdateController.HasUpdate && !_updateRect.IsEmpty)
			{
				bool updOpen = AutoUpdateController.IsPanelOpen(_ownerForm);
				bool updDl = AutoUpdateController.IsDownloading;
				bool updHover = _hoverId == AutoUpdateController.HitHeaderBtn;
				Color updActColor = updDl ? Color.FromArgb(14, 165, 233) : Color.FromArgb(16, 185, 129);
				Color updBrightColor = updDl ? Color.FromArgb(56, 189, 248) : Color.FromArgb(52, 211, 153);
				DrawPillButtonBg(g, _updateRect, isDark, true, updHover || updOpen, divider, updActColor, updBrightColor, s);
				AutoUpdateController.DrawHeaderUpdateIcon(g, _updateRect, updBrightColor, updDl, s);
			}
		}

		private static void DrawQuickSitesIcon(Graphics g, RectangleF r, Color color, float s)
		{
			float num = r.X + r.Width * 0.5f;
			float num2 = r.Y + r.Height * 0.5f;
			float num3 = 5.1f * s;
			using (Pen pen = new Pen(color, Math.Max(1.15f, 1.25f * s)))
			{
				g.DrawEllipse(pen, num - num3, num2 - num3, num3 * 2f, num3 * 2f);
				g.DrawEllipse(pen, num - num3 * 0.48f, num2 - num3, num3 * 0.96f, num3 * 2f);
				g.DrawLine(pen, num - num3, num2, num + num3, num2);
			}
		}

		private static void DrawSpeedTestIcon(Graphics g, RectangleF r, Color color, bool testing, float s)
		{
			float num = r.X + r.Width * 0.5f;
			float num2 = r.Y + r.Height * 0.5f + 1.2f * s;
			float num3 = 5.2f * s;
			using (Pen pen = new Pen(color, Math.Max(1.25f, 1.35f * s)))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					pen.StartCap = LineCap.Round;
					pen.EndCap = LineCap.Round;
					g.DrawArc(pen, num - num3, num2 - num3, num3 * 2f, num3 * 2f, 155f, 230f);
					g.DrawLine(pen, num, num2, num + num3 * 0.62f, num2 - num3 * 0.52f);
					float num4 = 1.25f * s;
					g.FillEllipse(brush, num - num4, num2 - num4, num4 * 2f, num4 * 2f);
				}
			}
			if (testing)
			{
				float num5 = 3.2f * s;
				using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(34, 197, 94)))
				{
					g.FillEllipse(brush2, r.Right - num5 - 3.2f * s, r.Top + 3.2f * s, num5, num5);
				}
			}
		}

		private static void DrawTimerIcon(Graphics g, RectangleF r, Color color, int tState, float s)
		{
			float num = r.X + r.Width * 0.5f;
			float num2 = r.Y + r.Height * 0.5f + 0.8f * s;
			float num3 = 4.9f * s;
			using (Pen pen = new Pen(color, Math.Max(1.25f, 1.35f * s)))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				g.DrawLine(pen, num - 1.6f * s, num2 - num3 - 1.7f * s, num + 1.6f * s, num2 - num3 - 1.7f * s);
				g.DrawLine(pen, num, num2 - num3 - 1.6f * s, num, num2 - num3);
				g.DrawLine(pen, num + num3 * 0.72f, num2 - num3 * 0.72f, num + num3 * 0.96f, num2 - num3 * 0.96f);
				g.DrawEllipse(pen, num - num3, num2 - num3, num3 * 2f, num3 * 2f);
				g.DrawLine(pen, num, num2, num, num2 - num3 * 0.54f);
				g.DrawLine(pen, num, num2, num + num3 * 0.44f, num2 + num3 * 0.16f);
			}
			if (tState == 1 || tState == 2)
			{
				Color color2 = ((tState == 1) ? Color.FromArgb(56, 189, 248) : Color.FromArgb(245, 158, 11));
				float num4 = 3.2f * s;
				using (SolidBrush brush = new SolidBrush(color2))
				{
					g.FillEllipse(brush, r.Right - num4 - 3.2f * s, r.Top + 3.2f * s, num4, num4);
				}
			}
		}

		private static void DrawRecorderIcon(Graphics g, RectangleF r, Color color, int recState, float s)
		{
			float num = r.X + r.Width * 0.5f;
			float num2 = r.Y + r.Height * 0.5f;
			RectangleF rect = new RectangleF(num - 5.4f * s, num2 - 3.6f * s, 7.6f * s, 7.2f * s);
			using (Pen pen = new Pen(color, Math.Max(1.2f, 1.35f * s)))
			{
				pen.LineJoin = LineJoin.Round;
				using (GraphicsPath path = CreateRoundedRect(rect, 1.8f * s))
				{
					g.DrawPath(pen, path);
				}
				PointF[] points = new PointF[4]
				{
					new PointF(rect.Right + 0.4f * s, num2 - 1.2f * s),
					new PointF(num + 5.5f * s, num2 - 3f * s),
					new PointF(num + 5.5f * s, num2 + 3f * s),
					new PointF(rect.Right + 0.4f * s, num2 + 1.2f * s)
				};
				g.DrawLines(pen, points);
			}
			if (recState == 1 || recState == 2)
			{
				Color color2 = ((recState == 1) ? Color.FromArgb(239, 68, 68) : Color.FromArgb(245, 158, 11));
				float num3 = 3.2f * s;
				using (SolidBrush brush = new SolidBrush(color2))
				{
					g.FillEllipse(brush, rect.X + (rect.Width - num3) * 0.5f, rect.Y + (rect.Height - num3) * 0.5f, num3, num3);
				}
			}
		}

		private static void DrawPillButtonBg(Graphics g, RectangleF rect, bool isDark, bool active, bool hover, Color divider, Color activeColor, Color activeBorderColor, float s)
		{
			Color color = (active ? Color.FromArgb(hover ? 96 : 64, activeColor) : ((!isDark) ? Color.FromArgb(hover ? 30 : 12, 15, 23, 42) : Color.FromArgb(hover ? 42 : 18, 255, 255, 255)));
			Color color2 = (active ? Color.FromArgb(hover ? 210 : 155, activeBorderColor) : divider);
			using (GraphicsPath path = CreateRoundedRect(rect, 12f * s))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					using (Pen pen = new Pen(color2, Math.Max(1f, 1f * s)))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
		}

		private static void DrawScreenshotIcon(Graphics g, RectangleF r, Color color, float s)
		{
			float num = r.X + r.Width * 0.5f;
			float num2 = r.Y + r.Height * 0.5f;
			float num3 = 5f * s;
			float num4 = 3f * s;
			using (Pen pen = new Pen(color, Math.Max(1.25f, 1.4f * s)))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					pen.StartCap = LineCap.Round;
					pen.EndCap = LineCap.Round;
					pen.LineJoin = LineJoin.Round;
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
					float num5 = 2.6f * s;
					g.FillEllipse(brush, num - num5 * 0.5f, num2 - num5 * 0.5f, num5, num5);
				}
			}
		}

		private static void DrawColorPickerIcon(Graphics g, RectangleF r, Color color, float s)
		{
			float num = r.X + r.Width * 0.5f;
			float num2 = r.Y + r.Height * 0.5f;
			float num3 = 5.4f * s;
			using (Pen pen = new Pen(color, Math.Max(1.2f, 1.3f * s)))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					pen.StartCap = LineCap.Round;
					pen.EndCap = LineCap.Round;
					pen.LineJoin = LineJoin.Round;
					RectangleF rect = new RectangleF(num - num3, num2 - num3, num3 * 2f, num3 * 2f);
					g.DrawArc(pen, rect, 70f, 305f);
					g.DrawArc(pen, num + 0.5f * s, num2 + 0.8f * s, 4.4f * s, 3.8f * s, 145f, 165f);
					float num4 = 1.05f * s;
					g.FillEllipse(brush, num - 2.6f * s - num4, num2 - 0.8f * s - num4, num4 * 2f, num4 * 2f);
					g.FillEllipse(brush, num - 0.4f * s - num4, num2 - 2.7f * s - num4, num4 * 2f, num4 * 2f);
					g.FillEllipse(brush, num + 2.4f * s - num4, num2 - 1.5f * s - num4, num4 * 2f, num4 * 2f);
				}
			}
		}

		private static void DrawRulerIcon(Graphics g, RectangleF r, Color color, float s)
		{
			float num = r.X + r.Width * 0.5f;
			float num2 = r.Y + r.Height * 0.5f;
			float num3 = 11.4f * s;
			float num4 = 5.4f * s;
			RectangleF rectangleF = new RectangleF(num - num3 * 0.5f, num2 - num4 * 0.5f, num3, num4);
			using (Pen pen = new Pen(color, Math.Max(1.1f, 1.25f * s)))
			{
				using (Pen pen2 = new Pen(color, Math.Max(1f, 1.05f * s)))
				{
					pen.LineJoin = LineJoin.Round;
					g.DrawRectangle(pen, rectangleF.X, rectangleF.Y, rectangleF.Width, rectangleF.Height);
					float num5 = rectangleF.X + num3 * 0.25f;
					float num6 = rectangleF.X + num3 * 0.5f;
					float num7 = rectangleF.X + num3 * 0.75f;
					g.DrawLine(pen2, num5, rectangleF.Y, num5, rectangleF.Y + num4 * 0.45f);
					g.DrawLine(pen2, num6, rectangleF.Y, num6, rectangleF.Y + num4 * 0.68f);
					g.DrawLine(pen2, num7, rectangleF.Y, num7, rectangleF.Y + num4 * 0.45f);
				}
			}
		}

		public static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
		{
			GraphicsPath graphicsPath = new GraphicsPath();
			float num = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
			if (num <= 0.5f)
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

		public static Bitmap CaptureVirtualScreen(out Rectangle bounds)
		{
			bounds = SystemInformation.VirtualScreen;
			if (bounds.Width <= 0 || bounds.Height <= 0)
			{
				bounds = Screen.PrimaryScreen.Bounds;
			}
			Bitmap bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
				return bitmap;
			}
		}

		public static void OpenScreenshot(Form owner)
		{
			if (_captureBusy)
			{
				return;
			}
			_captureBusy = true;
			HideHeaderTooltip(true);
			bool wasVisible = false;
			try
			{
				if (owner != null && !owner.IsDisposed && owner.Visible)
				{
					wasVisible = true;
					owner.Visible = false;
					Application.DoEvents();
					Thread.Sleep(50);
				}
				Rectangle bounds;
				Bitmap screenBmp = CaptureVirtualScreen(out bounds);
				ScreenshotOverlayForm screenshotOverlayForm = new ScreenshotOverlayForm(screenBmp, bounds, delegate(Bitmap pinnedBmp, Point screenLoc)
				{
					CreatePinnedWindow(pinnedBmp, screenLoc);
				});
				screenshotOverlayForm.FormClosed += delegate
				{
					_captureBusy = false;
					RestoreOwner(owner, wasVisible);
				};
				screenshotOverlayForm.Show();
				screenshotOverlayForm.Activate();
			}
			catch
			{
				_captureBusy = false;
				RestoreOwner(owner, wasVisible);
			}
		}

		public static void OpenColorPicker(Form owner)
		{
			HideHeaderTooltip(true);
			ColorStudioController.ToggleFromHeaderButton(owner, _toggleVisibilityCallback);
		}

		public static void StartScreenEyedropper(Form owner, Form studioForm, Action<Color> onPicked)
		{
			if (_captureBusy)
			{
				return;
			}
			_captureBusy = true;
			HideHeaderTooltip(true);
			bool ownerWasVisible = false;
			bool studioWasVisible = false;
			try
			{
				if (studioForm != null && !studioForm.IsDisposed && studioForm.Visible)
				{
					studioWasVisible = true;
					studioForm.Visible = false;
				}
				if (owner != null && !owner.IsDisposed && owner.Visible)
				{
					ownerWasVisible = true;
					owner.Visible = false;
				}
				if (studioWasVisible || ownerWasVisible)
				{
					Application.DoEvents();
					Thread.Sleep(60);
				}
				Rectangle bounds;
				Bitmap screenBmp = CaptureVirtualScreen(out bounds);
				ScreenColorPickerForm screenColorPickerForm = new ScreenColorPickerForm(screenBmp, bounds, onPicked);
				screenColorPickerForm.FormClosed += delegate
				{
					_captureBusy = false;
					RestoreOwner(owner, ownerWasVisible);
					try
					{
						if (studioWasVisible && studioForm != null && !studioForm.IsDisposed)
						{
							studioForm.Visible = true;
							studioForm.Activate();
						}
					}
					catch
					{
					}
				};
				screenColorPickerForm.Show();
				screenColorPickerForm.Activate();
			}
			catch
			{
				_captureBusy = false;
				RestoreOwner(owner, ownerWasVisible);
				try
				{
					if (studioWasVisible && studioForm != null && !studioForm.IsDisposed)
					{
						studioForm.Visible = true;
						studioForm.Activate();
					}
				}
				catch
				{
				}
			}
		}

		public static void ToggleRuler(Form owner)
		{
			if (_activeRuler != null && !_activeRuler.IsDisposed)
			{
				_activeRuler.Close();
				_activeRuler = null;
				RequestOwnerRedraw();
				return;
			}
			_activeRuler = new PixelRulerForm();
			_activeRuler.FormClosed += delegate
			{
				_activeRuler = null;
				RequestOwnerRedraw();
			};
			_activeRuler.Show();
			_activeRuler.Activate();
			RequestOwnerRedraw();
		}

		private static void RestoreOwner(Form owner, bool wasVisible)
		{
			try
			{
				if (wasVisible && owner != null && !owner.IsDisposed)
				{
					owner.Visible = true;
					RequestOwnerRedraw();
				}
			}
			catch
			{
			}
		}

		private static void RequestOwnerRedraw()
		{
			try
			{
				if (_toggleVisibilityCallback != null && _ownerForm != null && !_ownerForm.IsDisposed)
				{
					_toggleVisibilityCallback("redraw");
				}
			}
			catch
			{
			}
		}

		public static void CreatePinnedWindow(Bitmap bmp, Point screenLoc)
		{
			if (bmp != null)
			{
				PinnedImageForm pin = new PinnedImageForm(bmp, screenLoc);
				_pinnedForms.Add(pin);
				pin.FormClosed += delegate
				{
					_pinnedForms.Remove(pin);
				};
				pin.Show();
			}
		}

		public static void CloseAllPinnedWindows()
		{
			List<PinnedImageForm> list = new List<PinnedImageForm>(_pinnedForms);
			for (int i = 0; i < list.Count; i++)
			{
				try
				{
					if (!list[i].IsDisposed)
					{
						list[i].Close();
					}
				}
				catch
				{
				}
			}
			_pinnedForms.Clear();
		}

		public static void DisposeAll()
		{
			try
			{
				if (_tipDelayTimer != null)
				{
					_tipDelayTimer.Stop();
					_tipDelayTimer.Dispose();
				}
			}
			catch
			{
			}
			_tipDelayTimer = null;
			try
			{
				if (_headerTooltip != null && !_headerTooltip.IsDisposed)
				{
					_headerTooltip.Close();
					_headerTooltip.Dispose();
				}
			}
			catch
			{
			}
			_headerTooltip = null;
			try
			{
				if (_activeRuler != null && !_activeRuler.IsDisposed)
				{
					_activeRuler.Close();
				}
			}
			catch
			{
			}
			_activeRuler = null;
			try
			{
				if (_activeAboutForm != null && !_activeAboutForm.IsDisposed)
				{
					_activeAboutForm.Close();
				}
			}
			catch
			{
			}
			_activeAboutForm = null;
			ScreenRecorderController.DisposeAll();
			CountdownTimerController.DisposeAll();
			ColorStudioController.DisposeAll();
			SpeedTestController.DisposeAll();
			QuickSitesController.DisposeAll();
			WifiPasswordController.DisposeAll();
			LanFileTransferController.DisposeAll();
			DisplayControlController.DisposeAll();
			AutoUpdateController.DisposeAll();
			CloseAllPinnedWindows();
		}

		public static void ShowToast(string text, Color? swatch)
		{
			try
			{
				ToastPopupForm toastPopupForm = new ToastPopupForm(text, swatch);
				toastPopupForm.Show();
			}
			catch
			{
			}
		}
	}
}
