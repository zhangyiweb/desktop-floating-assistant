using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Media;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal static class CountdownTimerController
	{
		public static bool ShowTimerBtn = true;

		public static int ConfiguredSeconds = 300;

		public static string ReminderMessage = "时间到啦！";

		public static int EffectStyle = 0;

		private static int _state;

		private static int _remainingMs;

		private static DateTime _endUtc;

		private static readonly List<int> _timerFxBag = new List<int>();

		private static readonly Random _timerFxRng = new Random();

		private static int _lastTimerFxMode = -1;

		private static Timer _tickTimer;

		private static RecorderDropdownForm _activeDropdown;

		private static InlineMessagePopup _activeMsgEdit;

		private static int _openDropdownId;

		private static bool _lastIsLight;

		private static Color _lastAccent = Color.FromArgb(99, 102, 241);

		private static float _lastPanelScale = 1f;

		private static FieldInfo _panelModeField;

		private static Type _panelModeType;

		private static MethodInfo _renderLayeredMethod;

		private static RectangleF _btnPrimary;

		private static RectangleF _btnStop;

		private static RectangleF _btnMsgBox;

		private static RectangleF _btnEffect;

		private static RectangleF _btnEdit;

		private static RectangleF _btnPreview;

		public static int State
		{
			get
			{
				return _state;
			}
		}

		public static void LoadSettings(RegistryKey key)
		{
			try
			{
				if (key != null)
				{
					object value = key.GetValue("ShowTimerBtn", 1);
					ShowTimerBtn = Convert.ToInt32(value) != 0;
					object value2 = key.GetValue("TimerSeconds", 300);
					int num = Convert.ToInt32(value2);
					if (num >= 5 && num <= 86399)
					{
						ConfiguredSeconds = num;
					}
					object value3 = key.GetValue("TimerMessage", null);
					if (value3 is string && !string.IsNullOrEmpty((string)value3))
					{
						ReminderMessage = (string)value3;
					}
					object value4 = key.GetValue("TimerEffectStyle", 0);
					int num2 = Convert.ToInt32(value4);
					if (num2 >= 0 && num2 <= 4)
					{
						EffectStyle = num2;
					}
				}
			}
			catch
			{
			}
		}

		public static void SaveSettings(RegistryKey key)
		{
			try
			{
				if (key != null)
				{
					key.SetValue("ShowTimerBtn", ShowTimerBtn ? 1 : 0, RegistryValueKind.DWord);
					key.SetValue("TimerSeconds", ConfiguredSeconds, RegistryValueKind.DWord);
					key.SetValue("TimerMessage", ReminderMessage ?? "时间到啦！", RegistryValueKind.String);
					key.SetValue("TimerEffectStyle", EffectStyle, RegistryValueKind.DWord);
				}
			}
			catch
			{
			}
		}

		private static void EnsureReflection(Form owner)
		{
			if (owner != null && !(_panelModeField != null))
			{
				Type type = owner.GetType();
				_panelModeField = type.GetField("_panelMode", BindingFlags.Instance | BindingFlags.NonPublic);
				if (_panelModeField != null)
				{
					_panelModeType = _panelModeField.FieldType;
				}
				_renderLayeredMethod = type.GetMethod("RenderLayered", BindingFlags.Instance | BindingFlags.NonPublic);
			}
		}

		public static bool IsPanelOpen(Form owner)
		{
			EnsureReflection(owner);
			if (owner == null || _panelModeField == null)
			{
				return false;
			}
			try
			{
				return Convert.ToInt32(_panelModeField.GetValue(owner)) == 5;
			}
			catch
			{
				return false;
			}
		}

		private static void SetPanelMode(Form owner, int mode, Action<string> redrawCallback)
		{
			EnsureReflection(owner);
			if (owner == null || _panelModeField == null || _panelModeType == null)
			{
				return;
			}
			try
			{
				_panelModeField.SetValue(owner, Enum.ToObject(_panelModeType, mode));
				if (redrawCallback != null)
				{
					redrawCallback("redraw");
				}
			}
			catch
			{
			}
		}

		private static void TriggerRepaint(Form owner)
		{
			EnsureReflection(owner);
			if (owner == null || owner.IsDisposed || _renderLayeredMethod == null)
			{
				return;
			}
			try
			{
				_renderLayeredMethod.Invoke(owner, null);
			}
			catch
			{
			}
		}

		public static void SyncDropdownWithPanelState(Form owner)
		{
			if (!IsPanelOpen(owner))
			{
				ClosePopups();
			}
		}

		public static void ClosePopups()
		{
			_openDropdownId = 0;
			RecorderDropdownForm activeDropdown = _activeDropdown;
			_activeDropdown = null;
			if (activeDropdown != null && !activeDropdown.IsDisposed)
			{
				try
				{
					activeDropdown.SafeDismiss();
				}
				catch
				{
				}
			}
			InlineMessagePopup activeMsgEdit = _activeMsgEdit;
			_activeMsgEdit = null;
			if (activeMsgEdit != null && !activeMsgEdit.IsDisposed)
			{
				try
				{
					activeMsgEdit.SafeDismiss();
				}
				catch
				{
				}
			}
		}

		public static void ToggleFromHeaderButton(Form owner, Action<string> redrawCallback)
		{
			ClosePopups();
			if (IsPanelOpen(owner))
			{
				SetPanelMode(owner, 0, redrawCallback);
			}
			else
			{
				SetPanelMode(owner, 5, redrawCallback);
			}
		}

		public static int GetLogicalPanelHeight(int cardW)
		{
			return 140;
		}

		public static int HitTestPanel(Form owner, Point pt)
		{
			if (!IsPanelOpen(owner))
			{
				return 0;
			}
			PointF pt2 = new PointF(pt.X, pt.Y);
			if (!_btnPrimary.IsEmpty && _btnPrimary.Contains(pt2))
			{
				return 21;
			}
			if (!_btnStop.IsEmpty && _btnStop.Contains(pt2))
			{
				return 22;
			}
			if (!_btnMsgBox.IsEmpty && _btnMsgBox.Contains(pt2))
			{
				return 23;
			}
			if (!_btnEffect.IsEmpty && _btnEffect.Contains(pt2))
			{
				return 25;
			}
			if (!_btnEdit.IsEmpty && _btnEdit.Contains(pt2))
			{
				return 26;
			}
			if (!_btnPreview.IsEmpty && _btnPreview.Contains(pt2))
			{
				return 27;
			}
			return 0;
		}

		private static string EffectStyleLabel()
		{
			if (EffectStyle == 1)
			{
				return "雪花飘落";
			}
			if (EffectStyle == 2)
			{
				return "樱花飘落";
			}
			if (EffectStyle == 3)
			{
				return "流星雨";
			}
			if (EffectStyle == 4)
			{
				return "缤纷彩屑";
			}
			return "随机特效";
		}

		private static int GetDisplayRemainingMs()
		{
			if (_state == 1)
			{
				int val = (int)Math.Ceiling((_endUtc - DateTime.UtcNow).TotalMilliseconds);
				return Math.Max(0, val);
			}
			if (_state == 2)
			{
				return Math.Max(0, _remainingMs);
			}
			return ConfiguredSeconds * 1000;
		}

		public static string FormatClock(int ms)
		{
			if (ms < 0)
			{
				ms = 0;
			}
			int num = (ms + 999) / 1000;
			int num2 = num / 3600;
			int num3 = num % 3600 / 60;
			int num4 = num % 60;
			if (num2 > 0)
			{
				return string.Format("{0:D2}:{1:D2}:{2:D2}", num2, num3, num4);
			}
			return string.Format("{0:D2}:{1:D2}", num3, num4);
		}

		private static void ShowOptionDropdown(int btnId, RectangleF anchorClient, Form owner, string[] labels, int selectedIdx, Action<int> onPick)
		{
			if (_openDropdownId == btnId && _activeDropdown != null && !_activeDropdown.IsDisposed && _activeDropdown.Visible)
			{
				ClosePopups();
				TriggerRepaint(owner);
				return;
			}
			ClosePopups();
			if (owner == null || owner.IsDisposed)
			{
				return;
			}
			_openDropdownId = btnId;
			Point anchorTopLeft = owner.PointToScreen(new Point((int)Math.Round(anchorClient.Left), (int)Math.Round(anchorClient.Top)));
			Point anchorBotLeft = owner.PointToScreen(new Point((int)Math.Round(anchorClient.Left), (int)Math.Round(anchorClient.Bottom)));
			int anchorW = (int)Math.Round(anchorClient.Width);
			_activeDropdown = new RecorderDropdownForm(labels, selectedIdx, _lastIsLight, _lastAccent, _lastPanelScale, anchorTopLeft, anchorBotLeft, anchorW, delegate(int pickedIdx)
			{
				ClosePopups();
				if (onPick != null)
				{
					onPick(pickedIdx);
				}
				TriggerRepaint(owner);
			}, delegate
			{
				_openDropdownId = 0;
				_activeDropdown = null;
				TriggerRepaint(owner);
			});
			_activeDropdown.Show(owner);
			TriggerRepaint(owner);
		}

		private static void OpenInlineMessageEditor(Form owner, Action<string> redrawCallback)
		{
			ClosePopups();
			if (owner == null || owner.IsDisposed || _btnMsgBox.IsEmpty)
			{
				return;
			}
			Point point = owner.PointToScreen(new Point((int)Math.Round(_btnMsgBox.Left), (int)Math.Round(_btnMsgBox.Top)));
			Rectangle screenRect = new Rectangle(point.X, point.Y, (int)Math.Round(_btnMsgBox.Width), (int)Math.Round(_btnMsgBox.Height));
			_activeMsgEdit = new InlineMessagePopup(screenRect, ReminderMessage, _lastIsLight, _lastAccent, _lastPanelScale, delegate(string newText)
			{
				_activeMsgEdit = null;
				string text = (newText ?? "").Trim();
				ReminderMessage = (string.IsNullOrEmpty(text) ? "时间到啦！" : text);
				if (redrawCallback != null)
				{
					redrawCallback("redraw");
				}
			});
			_activeMsgEdit.Show(owner);
		}

		public static void ExecutePanelButton(int btnId, Form owner, Action<string> redrawCallback)
		{
			switch (btnId)
			{
			case 21:
				ClosePopups();
				if (_state == 0)
				{
					StartCountdown(owner);
				}
				else if (_state == 1)
				{
					PauseCountdown(owner);
				}
				else if (_state == 2)
				{
					ResumeCountdown(owner);
				}
				break;
			case 22:
				ClosePopups();
				StopCountdown(owner);
				break;
			case 23:
				OpenInlineMessageEditor(owner, redrawCallback);
				break;
			case 25:
			{
				string[] labels = new string[5] { "随机特效（雪/樱/流星/彩屑）", "雪花飘落", "樱花飘落", "金色流星雨", "缤纷彩屑" };
				ShowOptionDropdown(25, _btnEffect, owner, labels, EffectStyle, delegate(int idx)
				{
					EffectStyle = idx;
					if (redrawCallback != null)
					{
						redrawCallback("redraw");
					}
				});
				break;
			}
			case 26:
				ClosePopups();
				OpenCustomDialog(owner, redrawCallback);
				break;
			case 27:
				ClosePopups();
				TriggerEffectNow();
				break;
			}
		}

		private static void StartCountdown(Form owner)
		{
			if (ConfiguredSeconds < 1)
			{
				ConfiguredSeconds = 10;
			}
			_remainingMs = ConfiguredSeconds * 1000;
			_endUtc = DateTime.UtcNow.AddMilliseconds(_remainingMs);
			_state = 1;
			EnsureTickTimer(owner);
			_tickTimer.Start();
			TriggerRepaint(owner);
			DesktopTools.ShowToast("定时器已启动: " + FormatClock(_remainingMs), Color.FromArgb(99, 102, 241));
		}

		private static void PauseCountdown(Form owner)
		{
			_remainingMs = GetDisplayRemainingMs();
			_state = 2;
			if (_tickTimer != null)
			{
				_tickTimer.Stop();
			}
			TriggerRepaint(owner);
			DesktopTools.ShowToast("定时器已暂停", Color.FromArgb(245, 158, 11));
		}

		private static void ResumeCountdown(Form owner)
		{
			if (_remainingMs <= 0)
			{
				StopCountdown(owner);
				return;
			}
			_endUtc = DateTime.UtcNow.AddMilliseconds(_remainingMs);
			_state = 1;
			EnsureTickTimer(owner);
			_tickTimer.Start();
			TriggerRepaint(owner);
			DesktopTools.ShowToast("定时器已继续", Color.FromArgb(14, 165, 233));
		}

		private static void StopCountdown(Form owner)
		{
			if (_tickTimer != null)
			{
				_tickTimer.Stop();
			}
			_state = 0;
			_remainingMs = ConfiguredSeconds * 1000;
			TriggerRepaint(owner);
			DesktopTools.ShowToast("定时器已停止重置", Color.FromArgb(100, 116, 139));
		}

		private static void EnsureTickTimer(Form owner)
		{
			if (_tickTimer != null)
			{
				return;
			}
			_tickTimer = new Timer();
			_tickTimer.Interval = 250;
			_tickTimer.Tick += delegate
			{
				if (_state == 1)
				{
					int displayRemainingMs = GetDisplayRemainingMs();
					if (displayRemainingMs <= 0)
					{
						_tickTimer.Stop();
						_state = 0;
						_remainingMs = ConfiguredSeconds * 1000;
						TriggerRepaint(owner);
						OnTimerCompleted();
					}
					else
					{
						TriggerRepaint(owner);
					}
				}
			};
		}

		public static void OnTimerCompleted()
		{
			try
			{
				SystemSounds.Asterisk.Play();
			}
			catch
			{
			}
			string text = (string.IsNullOrEmpty(ReminderMessage) ? "时间到啦！" : ReminderMessage);
			DesktopTools.ShowToast("定时器提醒: " + text, Color.FromArgb(99, 102, 241));
			TriggerEffectNow();
		}

		private static int PickNextTimerEffectMode()
		{
			if (EffectStyle == 1)
			{
				return 1;
			}
			if (EffectStyle == 2)
			{
				return 2;
			}
			if (EffectStyle == 3)
			{
				return 4;
			}
			if (EffectStyle == 4)
			{
				return 5;
			}
			if (_timerFxBag.Count == 0)
			{
				_timerFxBag.Add(1);
				_timerFxBag.Add(2);
				_timerFxBag.Add(4);
				_timerFxBag.Add(5);
			}
			int num = _timerFxRng.Next(_timerFxBag.Count);
			if (_timerFxBag.Count > 1 && _timerFxBag[num] == _lastTimerFxMode)
			{
				num = (num + 1) % _timerFxBag.Count;
			}
			int num2 = _timerFxBag[num];
			_timerFxBag.RemoveAt(num);
			_lastTimerFxMode = num2;
			return num2;
		}

		public static void TriggerEffectNow()
		{
			string displayText = (string.IsNullOrEmpty(ReminderMessage) ? "时间到啦！" : ReminderMessage);
			try
			{
				int mode = PickNextTimerEffectMode();
				RomanticEffectForm romanticEffectForm = new RomanticEffectForm(mode, displayText);
				romanticEffectForm.Show();
			}
			catch
			{
			}
		}

		private static void OpenCustomDialog(Form owner, Action<string> redrawCallback)
		{
			if (_state != 0)
			{
				DesktopTools.ShowToast("计时进行中，请先停止再修改时长", Color.FromArgb(245, 158, 11));
				return;
			}
			bool topMost = owner != null && owner.TopMost;
			try
			{
				if (owner != null)
				{
					owner.TopMost = false;
				}
				using (TimerCustomDialog timerCustomDialog = new TimerCustomDialog(ConfiguredSeconds))
				{
					if (timerCustomDialog.ShowDialog(owner) == DialogResult.OK)
					{
						ConfiguredSeconds = timerCustomDialog.TotalSeconds;
						_remainingMs = ConfiguredSeconds * 1000;
						if (redrawCallback != null)
						{
							redrawCallback("redraw");
						}
						DesktopTools.ShowToast("定时时长已设为 " + FormatClock(_remainingMs), Color.FromArgb(34, 197, 94));
					}
				}
			}
			catch
			{
			}
			finally
			{
				if (owner != null && !owner.IsDisposed)
				{
					owner.TopMost = topMost;
				}
			}
		}

		public static void DrawPanel(Graphics g, RectangleF panelRect, bool isLight, Color divider, Color textPrimary, Color textSecondary, Color accent, Color accentBright, float scale, int hoverId)
		{
			if (g == null || panelRect.IsEmpty)
			{
				return;
			}
			float num = ((scale > 0.1f) ? scale : 1f);
			_lastIsLight = isLight;
			_lastAccent = accent;
			_lastPanelScale = num;
			float num2 = 10f * num;
			float num3 = 8f * num;
			float num4 = panelRect.Width - num2 * 2f;
			float num5 = panelRect.X + num2;
			float num6 = panelRect.Y + num3;
			_btnPrimary = RectangleF.Empty;
			_btnStop = RectangleF.Empty;
			_btnMsgBox = RectangleF.Empty;
			_btnEffect = RectangleF.Empty;
			_btnEdit = RectangleF.Empty;
			_btnPreview = RectangleF.Empty;
			float num7 = 26f * num;
			float num8 = 5f * num;
			Color color = ((_state == 1) ? Color.FromArgb(99, 102, 241) : ((_state == 2) ? Color.FromArgb(245, 158, 11) : accent));
			float num9 = 7.5f * num;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(70, color)))
			{
				g.FillEllipse(brush, num5 - 1.5f * num, num6 + (num7 - num9 - 3f * num) * 0.5f, num9 + 3f * num, num9 + 3f * num);
			}
			using (SolidBrush brush2 = new SolidBrush(color))
			{
				g.FillEllipse(brush2, num5, num6 + (num7 - num9) * 0.5f, num9, num9);
			}
			string text = FormatClock(GetDisplayRemainingMs());
			string s = ((_state == 1) ? ("倒计时 " + text) : ((_state == 2) ? ("已暂停 " + text) : ("定时 " + text)));
			float num10 = 78f * num;
			_btnEffect = new RectangleF(num5 + num4 - num10, num6 + 1f * num, num10, num7 - 2f * num);
			using (Font font = new Font("Microsoft YaHei UI", 12.2f * num, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush3 = new SolidBrush((_state == 1) ? accentBright : textPrimary))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.LineAlignment = StringAlignment.Center;
						stringFormat.FormatFlags = StringFormatFlags.NoWrap;
						g.DrawString(s, font, brush3, new RectangleF(num5 + 12f * num, num6, Math.Max(40f, _btnEffect.Left - num5 - 14f * num), num7), stringFormat);
					}
				}
			}
			DrawDropdownChip(g, _btnEffect, EffectStyleLabel(), isLight, textPrimary, accent, hoverId == 25, true, _openDropdownId == 25, num);
			num6 += num7 + 10f * num;
			float num11 = 36f * num;
			float num12 = 8f * num;
			if (_state == 0)
			{
				_btnPrimary = new RectangleF(num5, num6, num4, num11);
				_btnStop = RectangleF.Empty;
				DrawGradientBtn(g, _btnPrimary, "▶  开始计时", Color.FromArgb(99, 102, 241), Color.FromArgb(56, 189, 248), Color.White, hoverId == 21, num);
			}
			else if (_state == 1)
			{
				float num13 = (num4 - num12) * 0.5f;
				_btnPrimary = new RectangleF(num5, num6, num13, num11);
				_btnStop = new RectangleF(_btnPrimary.Right + num12, num6, num4 - num12 - num13, num11);
				DrawGradientBtn(g, _btnPrimary, "⏸  暂停", Color.FromArgb(245, 158, 11), Color.FromArgb(251, 146, 60), Color.White, hoverId == 21, num);
				DrawGradientBtn(g, _btnStop, "■  停止重置", Color.FromArgb(244, 63, 94), Color.FromArgb(239, 68, 68), Color.White, hoverId == 22, num);
			}
			else
			{
				float num14 = (num4 - num12) * 0.5f;
				_btnPrimary = new RectangleF(num5, num6, num14, num11);
				_btnStop = new RectangleF(_btnPrimary.Right + num12, num6, num4 - num12 - num14, num11);
				DrawGradientBtn(g, _btnPrimary, "▶  继续计时", Color.FromArgb(14, 165, 233), Color.FromArgb(56, 189, 248), Color.White, hoverId == 21, num);
				DrawGradientBtn(g, _btnStop, "■  停止重置", Color.FromArgb(244, 63, 94), Color.FromArgb(239, 68, 68), Color.White, hoverId == 22, num);
			}
			num6 += num11 + 11f * num;
			using (Pen pen = new Pen(Color.FromArgb(isLight ? 45 : 32, divider), 1f))
			{
				g.DrawLine(pen, num5, num6 - 5f * num, num5 + num4, num6 - 5f * num);
			}
			float num15 = 26f * num;
			float num16 = 58f * num;
			float num17 = 52f * num;
			_btnPreview = new RectangleF(num5 + num4 - num16, num6 + 1f * num, num16, num15 - 2f * num);
			_btnEdit = new RectangleF(_btnPreview.Left - num8 - num17, num6 + 1f * num, num17, num15 - 2f * num);
			_btnMsgBox = new RectangleF(num5, num6 + 1f * num, Math.Max(60f, _btnEdit.Left - num5 - 6f * num), num15 - 2f * num);
			bool flag = hoverId == 23;
			Color color2 = ((!isLight) ? (flag ? Color.FromArgb(38, 49, 72) : Color.FromArgb(28, 36, 54)) : (flag ? Color.FromArgb(235, 242, 252) : Color.FromArgb(241, 245, 249)));
			Color color3 = (flag ? Color.FromArgb(180, accent) : Color.FromArgb(isLight ? 45 : 42, isLight ? 100 : 226, isLight ? 116 : 232, isLight ? 139 : 240));
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(_btnMsgBox, 6.5f * num))
			{
				using (SolidBrush brush4 = new SolidBrush(color2))
				{
					using (Pen pen2 = new Pen(color3, 1f))
					{
						g.FillPath(brush4, path);
						g.DrawPath(pen2, path);
					}
				}
			}
			string s2 = "✎ " + (string.IsNullOrEmpty(ReminderMessage) ? "时间到啦！" : ReminderMessage);
			using (Font font2 = new Font("Microsoft YaHei UI", 10.5f * num, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush5 = new SolidBrush(flag ? textPrimary : textSecondary))
				{
					using (StringFormat stringFormat2 = new StringFormat())
					{
						stringFormat2.LineAlignment = StringAlignment.Center;
						stringFormat2.Trimming = StringTrimming.EllipsisCharacter;
						stringFormat2.FormatFlags = StringFormatFlags.NoWrap;
						RectangleF layoutRectangle = new RectangleF(_btnMsgBox.X + 7f * num, _btnMsgBox.Y, Math.Max(20f, _btnMsgBox.Width - 12f * num), _btnMsgBox.Height);
						g.DrawString(s2, font2, brush5, layoutRectangle, stringFormat2);
					}
				}
			}
			DrawSmallChip(g, _btnEdit, "改时间", isLight, textPrimary, accent, hoverId == 26, num);
			DrawSmallChip(g, _btnPreview, "预览特效", isLight, textPrimary, accent, hoverId == 27, num);
		}

		private static void DrawDropdownChip(Graphics g, RectangleF r, string text, bool isLight, Color fg, Color accent, bool hovered, bool active, bool isOpen, float s)
		{
			bool flag = active || isOpen;
			Color color = (isOpen ? Color.FromArgb(isLight ? 52 : 68, accent) : (active ? Color.FromArgb(isLight ? 36 : 46, accent) : (hovered ? Color.FromArgb(isLight ? 28 : 44, accent) : Color.FromArgb(isLight ? 14 : 22, isLight ? 15 : 255, isLight ? 23 : 255, isLight ? 42 : 255))));
			Color color2 = ((flag || hovered) ? Color.FromArgb(isOpen ? 220 : 150, accent) : Color.FromArgb(isLight ? 35 : 32, isLight ? 100 : 226, isLight ? 116 : 232, isLight ? 139 : 240));
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(r, 7f * s))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					using (Pen pen = new Pen(color2, 1f))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
			Color color3 = (flag ? accent : fg);
			float num = 11f * s;
			RectangleF layoutRectangle = new RectangleF(r.X + 3f * s, r.Y, Math.Max(10f, r.Width - num - 3f * s), r.Height);
			using (Font font = new Font("Microsoft YaHei UI", 10f * s, flag ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush2 = new SolidBrush(color3))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.Alignment = StringAlignment.Center;
						stringFormat.LineAlignment = StringAlignment.Center;
						stringFormat.FormatFlags = StringFormatFlags.NoWrap;
						g.DrawString(text, font, brush2, layoutRectangle, stringFormat);
					}
				}
			}
			float num2 = r.Right - 7.5f * s;
			float num3 = r.Y + r.Height * 0.5f;
			float num4 = 2.6f * s;
			float num5 = 1.6f * s;
			using (Pen pen2 = new Pen(Color.FromArgb(200, color3), Math.Max(1.1f, 1.25f * s)))
			{
				pen2.StartCap = LineCap.Round;
				pen2.EndCap = LineCap.Round;
				pen2.LineJoin = LineJoin.Round;
				if (isOpen)
				{
					g.DrawLines(pen2, new PointF[3]
					{
						new PointF(num2 - num4, num3 + num5),
						new PointF(num2, num3 - num5),
						new PointF(num2 + num4, num3 + num5)
					});
				}
				else
				{
					g.DrawLines(pen2, new PointF[3]
					{
						new PointF(num2 - num4, num3 - num5),
						new PointF(num2, num3 + num5),
						new PointF(num2 + num4, num3 - num5)
					});
				}
			}
		}

		private static void DrawSmallChip(Graphics g, RectangleF r, string text, bool isLight, Color fg, Color accent, bool hovered, float s)
		{
			Color color = (hovered ? Color.FromArgb(isLight ? 28 : 44, accent) : Color.FromArgb(isLight ? 14 : 22, isLight ? 15 : 255, isLight ? 23 : 255, isLight ? 42 : 255));
			Color color2 = (hovered ? Color.FromArgb(155, accent) : Color.FromArgb(isLight ? 35 : 32, isLight ? 100 : 226, isLight ? 116 : 232, isLight ? 139 : 240));
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(r, 7f * s))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					using (Pen pen = new Pen(color2, 1f))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
			using (Font font = new Font("Microsoft YaHei UI", 10.2f * s, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush2 = new SolidBrush(fg))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.Alignment = StringAlignment.Center;
						stringFormat.LineAlignment = StringAlignment.Center;
						g.DrawString(text, font, brush2, r, stringFormat);
					}
				}
			}
		}

		private static void DrawGradientBtn(Graphics g, RectangleF r, string text, Color c1, Color c2, Color fg, bool hovered, float s)
		{
			Color color = (hovered ? Color.FromArgb(255, Math.Min(255, c1.R + 18), Math.Min(255, c1.G + 18), Math.Min(255, c1.B + 18)) : c1);
			Color color2 = (hovered ? Color.FromArgb(255, Math.Min(255, c2.R + 18), Math.Min(255, c2.G + 18), Math.Min(255, c2.B + 18)) : c2);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(r, 9f * s))
			{
				using (LinearGradientBrush brush = new LinearGradientBrush(r, color, color2, LinearGradientMode.Horizontal))
				{
					using (Pen pen = new Pen(Color.FromArgb(hovered ? 95 : 55, 255, 255, 255), 1f))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
			using (Font font = new Font("Microsoft YaHei UI", 12f * s, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush2 = new SolidBrush(fg))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.Alignment = StringAlignment.Center;
						stringFormat.LineAlignment = StringAlignment.Center;
						g.DrawString(text, font, brush2, r, stringFormat);
					}
				}
			}
		}

		public static void DisposeAll()
		{
			try
			{
				ClosePopups();
				if (_tickTimer != null)
				{
					_tickTimer.Stop();
					_tickTimer.Dispose();
					_tickTimer = null;
				}
				_state = 0;
			}
			catch
			{
			}
		}
	}
}
