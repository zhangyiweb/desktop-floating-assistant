using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal static class ScreenRecorderController
	{
		public static bool ShowRecorderBtn = true;

		public static string DefaultSaveDir = GetFallbackSaveDir();

		public static int TargetFps = 24;

		public static int AudioMode = 1;

		public static int QualityMode = 0;

		private static int _state;

		private static bool _fullScreenMode;

		private static Rectangle _lastRegionRect = Rectangle.Empty;

		private static string _lastSavedFile;

		private static ScreenRecordRegionForm _regionForm;

		private static Mp4ScreenRecorder _recorder;

		private static Timer _uiTimer;

		private static RecorderDropdownForm _activeDropdown;

		private static int _openDropdownId;

		private static bool _lastIsLight;

		private static Color _lastAccent = Color.FromArgb(56, 189, 248);

		private static float _lastPanelScale = 1f;

		private static FieldInfo _panelModeField;

		private static Type _panelModeType;

		private static MethodInfo _renderLayeredMethod;

		private static RectangleF _btnPrimary;

		private static RectangleF _btnSecondary;

		private static RectangleF _btnTertiary;

		private static RectangleF _btnMode;

		private static RectangleF _btnFps;

		private static RectangleF _btnPickDir;

		private static RectangleF _btnOpenDir;

		private static RectangleF _btnAudio;

		private static RectangleF _btnQuality;

		public static int State
		{
			get
			{
				return _state;
			}
		}

		private static string GetFallbackSaveDir()
		{
			try
			{
				string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
				if (!string.IsNullOrEmpty(folderPath))
				{
					return Path.Combine(folderPath, "桌面悬浮助手录屏");
				}
			}
			catch
			{
			}
			return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
		}

		public static void LoadSettings(RegistryKey key)
		{
			try
			{
				if (key != null)
				{
					object value = key.GetValue("ShowRecorderBtn", 1);
					ShowRecorderBtn = Convert.ToInt32(value) != 0;
					object value2 = key.GetValue("RecordSaveDir", null);
					if (value2 is string && !string.IsNullOrEmpty((string)value2))
					{
						DefaultSaveDir = (string)value2;
					}
					object value3 = key.GetValue("RecordFps", 24);
					int num = Convert.ToInt32(value3);
					if (num == 15 || num == 24 || num == 30)
					{
						TargetFps = num;
					}
					object value4 = key.GetValue("RecordAudioMode", 1);
					int num2 = Convert.ToInt32(value4);
					if (num2 >= 0 && num2 <= 3)
					{
						AudioMode = num2;
					}
					object value5 = key.GetValue("RecordQuality", 0);
					int num3 = Convert.ToInt32(value5);
					if (num3 >= 0 && num3 <= 3)
					{
						QualityMode = num3;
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
					key.SetValue("ShowRecorderBtn", ShowRecorderBtn ? 1 : 0, RegistryValueKind.DWord);
					key.SetValue("RecordSaveDir", DefaultSaveDir ?? GetFallbackSaveDir(), RegistryValueKind.String);
					key.SetValue("RecordFps", TargetFps, RegistryValueKind.DWord);
					key.SetValue("RecordAudioMode", AudioMode, RegistryValueKind.DWord);
					key.SetValue("RecordQuality", QualityMode, RegistryValueKind.DWord);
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
				return Convert.ToInt32(_panelModeField.GetValue(owner)) == 4;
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

		public static void SyncRegionWithPanelState(Form owner)
		{
			if (!IsPanelOpen(owner))
			{
				CloseDropdown();
			}
			if (_state == 0 && _regionForm != null && !_regionForm.IsDisposed && !IsPanelOpen(owner))
			{
				HideRegionForm();
			}
		}

		public static void OnOtherToolActivated(Form owner, Action<string> redrawCallback)
		{
			CloseDropdown();
			if (_state == 0)
			{
				HideRegionForm();
				if (IsPanelOpen(owner))
				{
					SetPanelMode(owner, 0, redrawCallback);
				}
			}
		}

		public static void ToggleFromHeaderButton(Form owner, Action<string> redrawCallback)
		{
			if (IsPanelOpen(owner))
			{
				SetPanelMode(owner, 0, redrawCallback);
				if (_state == 0)
				{
					HideRegionForm();
				}
			}
			else
			{
				SetPanelMode(owner, 4, redrawCallback);
				if (!_fullScreenMode)
				{
					EnsureRegionFormVisible(owner);
				}
			}
		}

		private static Rectangle ComputeDefaultRegion()
		{
			Rectangle bounds = Screen.FromPoint(Cursor.Position).Bounds;
			if (!_lastRegionRect.IsEmpty && _lastRegionRect.Width >= 200 && _lastRegionRect.Height >= 140)
			{
				return _lastRegionRect;
			}
			int num = Math.Min(1280, (int)((float)bounds.Width * 0.56f)) & -2;
			int num2 = Math.Min(720, (int)((float)bounds.Height * 0.56f)) & -2;
			return new Rectangle(bounds.Left + (bounds.Width - num) / 2, bounds.Top + (bounds.Height - num2) / 2, num, num2);
		}

		private static void EnsureRegionFormVisible(Form owner)
		{
			if (_regionForm == null || _regionForm.IsDisposed)
			{
				_regionForm = new ScreenRecordRegionForm(ComputeDefaultRegion(), delegate(Rectangle r)
				{
					_lastRegionRect = r;
					TriggerRepaint(owner);
				});
				_regionForm.Show();
				if (owner != null && !owner.IsDisposed)
				{
					owner.BringToFront();
				}
			}
			else if (!_regionForm.Visible)
			{
				_regionForm.Show();
				if (owner != null && !owner.IsDisposed)
				{
					owner.BringToFront();
				}
			}
		}

		private static void HideRegionForm()
		{
			if (_regionForm != null && !_regionForm.IsDisposed)
			{
				_lastRegionRect = _regionForm.CaptureRect;
				_regionForm.Close();
				_regionForm.Dispose();
			}
			_regionForm = null;
		}

		private static Rectangle GetEffectiveCaptureRect()
		{
			if (_fullScreenMode)
			{
				Rectangle bounds = Screen.FromPoint(Cursor.Position).Bounds;
				return new Rectangle(bounds.X, bounds.Y, bounds.Width & -2, bounds.Height & -2);
			}
			if (_regionForm != null && !_regionForm.IsDisposed)
			{
				return _regionForm.CaptureRect;
			}
			return ComputeDefaultRegion();
		}

		public static int GetLogicalPanelHeight(int cardW)
		{
			if (cardW >= 365)
			{
				return 140;
			}
			return 168;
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
				return 11;
			}
			if (!_btnSecondary.IsEmpty && _btnSecondary.Contains(pt2))
			{
				return 12;
			}
			if (!_btnTertiary.IsEmpty && _btnTertiary.Contains(pt2))
			{
				return 13;
			}
			if (!_btnMode.IsEmpty && _btnMode.Contains(pt2))
			{
				return 14;
			}
			if (!_btnFps.IsEmpty && _btnFps.Contains(pt2))
			{
				return 15;
			}
			if (!_btnPickDir.IsEmpty && _btnPickDir.Contains(pt2))
			{
				return 16;
			}
			if (!_btnOpenDir.IsEmpty && _btnOpenDir.Contains(pt2))
			{
				return 17;
			}
			if (!_btnAudio.IsEmpty && _btnAudio.Contains(pt2))
			{
				return 18;
			}
			if (!_btnQuality.IsEmpty && _btnQuality.Contains(pt2))
			{
				return 19;
			}
			return 0;
		}

		private static string AudioModeLabel()
		{
			if (AudioMode == 1)
			{
				return "系统声";
			}
			if (AudioMode == 2)
			{
				return "系统+麦";
			}
			if (AudioMode == 3)
			{
				return "仅麦";
			}
			return "静音";
		}

		private static string QualityModeLabel()
		{
			if (QualityMode == 1)
			{
				return "1080P";
			}
			if (QualityMode == 2)
			{
				return "720P";
			}
			if (QualityMode == 3)
			{
				return "480P";
			}
			return "原画";
		}

		private static int QualityMaxHeight()
		{
			if (QualityMode == 1)
			{
				return 1080;
			}
			if (QualityMode == 2)
			{
				return 720;
			}
			if (QualityMode == 3)
			{
				return 480;
			}
			return 0;
		}

		private static void CloseDropdown()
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
		}

		private static void ShowOptionDropdown(int btnId, RectangleF anchorClient, Form owner, string[] labels, int selectedIdx, Action<int> onPick)
		{
			if (_openDropdownId == btnId && _activeDropdown != null && !_activeDropdown.IsDisposed && _activeDropdown.Visible)
			{
				CloseDropdown();
				TriggerRepaint(owner);
				return;
			}
			CloseDropdown();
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
				CloseDropdown();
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

		public static void ExecutePanelButton(int btnId, Form owner, Action<string> redrawCallback)
		{
			switch (btnId)
			{
			case 11:
				CloseDropdown();
				if (_state == 0)
				{
					StartRecording(owner);
				}
				else if (_state == 1)
				{
					TogglePause(owner, true);
				}
				else if (_state == 2)
				{
					TogglePause(owner, false);
				}
				break;
			case 12:
				CloseDropdown();
				if (_state != 0)
				{
					StopRecording(owner, false, redrawCallback);
				}
				break;
			case 13:
				CloseDropdown();
				if (_state == 0)
				{
					HideRegionForm();
					SetPanelMode(owner, 0, redrawCallback);
				}
				else
				{
					StopRecording(owner, true, redrawCallback);
				}
				break;
			case 14:
				if (_state != 0)
				{
					DesktopTools.ShowToast("录制中无法切换录制范围", Color.FromArgb(245, 158, 11));
					break;
				}
				ShowOptionDropdown(14, _btnMode, owner, new string[2] { "自选区域", "全屏录制" }, _fullScreenMode ? 1 : 0, delegate(int idx)
				{
					_fullScreenMode = idx == 1;
					if (_fullScreenMode)
					{
						HideRegionForm();
					}
					else
					{
						EnsureRegionFormVisible(owner);
					}
					TriggerRepaint(owner);
				});
				break;
			case 15:
			{
				if (_state != 0)
				{
					DesktopTools.ShowToast("录制中无法修改帧率", Color.FromArgb(245, 158, 11));
					break;
				}
				int selectedIdx = ((TargetFps != 15) ? ((TargetFps == 24) ? 1 : 2) : 0);
				ShowOptionDropdown(15, _btnFps, owner, new string[3] { "15 fps · 省体积", "24 fps · 流畅", "30 fps · 高帧率" }, selectedIdx, delegate(int idx)
				{
					int targetFps;
					switch (idx)
					{
					default:
						targetFps = 30;
						break;
					case 1:
						targetFps = 24;
						break;
					case 0:
						targetFps = 15;
						break;
					}
					TargetFps = targetFps;
					if (redrawCallback != null)
					{
						redrawCallback("redraw");
					}
				});
				break;
			}
			case 16:
				CloseDropdown();
				PickDefaultSaveFolder(owner, redrawCallback);
				break;
			case 17:
				CloseDropdown();
				OpenSaveFolder();
				break;
			case 18:
			{
				if (_state != 0)
				{
					DesktopTools.ShowToast("录制中无法切换声音源", Color.FromArgb(245, 158, 11));
					break;
				}
				int selectedIdx2 = ((AudioMode != 1) ? ((AudioMode == 2) ? 1 : ((AudioMode == 3) ? 2 : 3)) : 0);
				ShowOptionDropdown(18, _btnAudio, owner, new string[4] { "系统声音", "系统 + 麦克风", "仅麦克风", "静音无声" }, selectedIdx2, delegate(int idx)
				{
					int audioMode;
					switch (idx)
					{
					default:
						audioMode = 0;
						break;
					case 2:
						audioMode = 3;
						break;
					case 1:
						audioMode = 2;
						break;
					case 0:
						audioMode = 1;
						break;
					}
					AudioMode = audioMode;
					if (redrawCallback != null)
					{
						redrawCallback("redraw");
					}
				});
				break;
			}
			case 19:
				if (_state != 0)
				{
					DesktopTools.ShowToast("录制中无法修改分辨率", Color.FromArgb(245, 158, 11));
					break;
				}
				ShowOptionDropdown(19, _btnQuality, owner, new string[4] { "原画（默认清晰度）", "1080P 高清", "720P 标清", "480P 轻量" }, QualityMode, delegate(int idx)
				{
					QualityMode = idx;
					if (redrawCallback != null)
					{
						redrawCallback("redraw");
					}
				});
				break;
			}
		}

		private static void StartRecording(Form owner)
		{
			try
			{
				Rectangle effectiveCaptureRect = GetEffectiveCaptureRect();
				string text = (string.IsNullOrEmpty(DefaultSaveDir) ? GetFallbackSaveDir() : DefaultSaveDir);
				if (!Directory.Exists(text))
				{
					Directory.CreateDirectory(text);
				}
				string outputPath = Path.Combine(text, "录屏_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".mp4");
				_recorder = new Mp4ScreenRecorder(effectiveCaptureRect, TargetFps, outputPath, true, AudioMode, QualityMaxHeight());
				_recorder.Start();
				_state = 1;
				if (!_fullScreenMode)
				{
					EnsureRegionFormVisible(owner);
					if (_regionForm != null)
					{
						_regionForm.SetRecordingState(1, "00:00");
					}
				}
				if (_uiTimer == null)
				{
					_uiTimer = new Timer();
					_uiTimer.Interval = 500;
					_uiTimer.Tick += delegate
					{
						if (_state != 0)
						{
							string timerText = FormatDuration((_recorder != null) ? _recorder.RecordedMs : 0);
							if (_regionForm != null && !_regionForm.IsDisposed)
							{
								_regionForm.SetRecordingState(_state, timerText);
							}
							TriggerRepaint(owner);
						}
					};
				}
				_uiTimer.Start();
				TriggerRepaint(owner);
				DesktopTools.ShowToast(string.Format("开始录屏 ({0}×{1} · {2} · {3}fps · {4})", _recorder.OutputWidth, _recorder.OutputHeight, QualityModeLabel(), TargetFps, AudioModeLabel()), Color.FromArgb(244, 63, 94));
			}
			catch (Exception ex)
			{
				_state = 0;
				DesktopTools.ShowToast("启动录屏失败: " + ex.Message, Color.FromArgb(239, 68, 68));
			}
		}

		private static void TogglePause(Form owner, bool pause)
		{
			if (_recorder != null)
			{
				_recorder.SetPaused(pause);
				_state = ((!pause) ? 1 : 2);
				string timerText = FormatDuration(_recorder.RecordedMs);
				if (_regionForm != null && !_regionForm.IsDisposed)
				{
					_regionForm.SetRecordingState(_state, timerText);
				}
				TriggerRepaint(owner);
				DesktopTools.ShowToast(pause ? "录屏已暂停" : "录屏已继续", pause ? Color.FromArgb(245, 158, 11) : Color.FromArgb(14, 165, 233));
			}
		}

		private static void StopRecording(Form owner, bool discard, Action<string> redrawCallback)
		{
			if (_uiTimer != null)
			{
				_uiTimer.Stop();
			}
			Mp4ScreenRecorder recorder = _recorder;
			_recorder = null;
			_state = 0;
			if (_regionForm != null && !_regionForm.IsDisposed)
			{
				_regionForm.SetRecordingState(0, "00:00");
			}
			TriggerRepaint(owner);
			if (recorder != null)
			{
				string err;
				bool flag = recorder.Stop(discard, out err);
				if (discard)
				{
					DesktopTools.ShowToast("已放弃本次录屏", Color.FromArgb(100, 116, 139));
				}
				else if (flag)
				{
					_lastSavedFile = recorder.OutputPath;
					DesktopTools.ShowToast("录屏已保存: " + Path.GetFileName(recorder.OutputPath), Color.FromArgb(34, 197, 94));
				}
				else
				{
					DesktopTools.ShowToast("保存录屏失败: " + (err ?? "未知错误"), Color.FromArgb(239, 68, 68));
				}
				TriggerRepaint(owner);
			}
		}

		private static void PickDefaultSaveFolder(Form owner, Action<string> redrawCallback)
		{
			bool topMost = owner != null && owner.TopMost;
			try
			{
				if (owner != null)
				{
					owner.TopMost = false;
				}
				using (FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog())
				{
					folderBrowserDialog.Description = "选择录屏默认保存位置";
					folderBrowserDialog.SelectedPath = (Directory.Exists(DefaultSaveDir) ? DefaultSaveDir : GetFallbackSaveDir());
					folderBrowserDialog.ShowNewFolderButton = true;
					if (folderBrowserDialog.ShowDialog(owner) == DialogResult.OK && !string.IsNullOrEmpty(folderBrowserDialog.SelectedPath))
					{
						DefaultSaveDir = folderBrowserDialog.SelectedPath;
						if (redrawCallback != null)
						{
							redrawCallback("redraw");
						}
						DesktopTools.ShowToast("默认保存目录已更新", Color.FromArgb(34, 197, 94));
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

		private static void OpenSaveFolder()
		{
			try
			{
				string text = (string.IsNullOrEmpty(DefaultSaveDir) ? GetFallbackSaveDir() : DefaultSaveDir);
				if (!Directory.Exists(text))
				{
					Directory.CreateDirectory(text);
				}
				if (!string.IsNullOrEmpty(_lastSavedFile) && File.Exists(_lastSavedFile))
				{
					Process.Start("explorer.exe", "/select,\"" + _lastSavedFile + "\"");
				}
				else
				{
					Process.Start("explorer.exe", "\"" + text + "\"");
				}
			}
			catch
			{
			}
		}

		private static string FormatDuration(long ms)
		{
			if (ms < 0)
			{
				ms = 0L;
			}
			int num = (int)(ms / 1000);
			int num2 = num / 60;
			int num3 = num % 60;
			return string.Format("{0:D2}:{1:D2}", num2, num3);
		}

		private static string CompactPath(string path, int maxChars)
		{
			if (string.IsNullOrEmpty(path))
			{
				return "";
			}
			if (path.Length <= maxChars)
			{
				return path;
			}
			string fileName = Path.GetFileName(path);
			if (string.IsNullOrEmpty(fileName))
			{
				return "..." + path.Substring(path.Length - maxChars + 3);
			}
			if (fileName.Length + 6 >= maxChars)
			{
				return "..." + fileName.Substring(Math.Max(0, fileName.Length - maxChars + 3));
			}
			string text = path.Substring(0, Math.Min(path.Length, maxChars - fileName.Length - 4));
			return text + "...\\" + fileName;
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
			_btnSecondary = RectangleF.Empty;
			_btnTertiary = RectangleF.Empty;
			_btnMode = RectangleF.Empty;
			_btnFps = RectangleF.Empty;
			_btnPickDir = RectangleF.Empty;
			_btnOpenDir = RectangleF.Empty;
			_btnAudio = RectangleF.Empty;
			_btnQuality = RectangleF.Empty;
			float num7 = 26f * num;
			float num8 = 4.5f * num;
			float num9 = panelRect.Width / num;
			bool flag = num9 < 365f;
			Color color = ((_state == 1) ? Color.FromArgb(244, 63, 94) : ((_state == 2) ? Color.FromArgb(245, 158, 11) : accent));
			float num10 = 7.5f * num;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(65, color)))
			{
				g.FillEllipse(brush, num5 - 1.5f * num, num6 + (num7 - num10 - 3f * num) * 0.5f, num10 + 3f * num, num10 + 3f * num);
			}
			using (SolidBrush brush2 = new SolidBrush(color))
			{
				g.FillEllipse(brush2, num5, num6 + (num7 - num10) * 0.5f, num10, num10);
			}
			Rectangle effectiveCaptureRect = GetEffectiveCaptureRect();
			string s = ((_state == 1) ? string.Format("录制中 {0}", FormatDuration((_recorder != null) ? _recorder.RecordedMs : 0)) : ((_state != 2) ? string.Format("{0}×{1}", effectiveCaptureRect.Width, effectiveCaptureRect.Height) : string.Format("已暂停 {0}", FormatDuration((_recorder != null) ? _recorder.RecordedMs : 0))));
			float num11 = 54f * num;
			float num12 = 48f * num;
			float num13 = 54f * num;
			float num14 = 62f * num;
			if (!flag)
			{
				_btnFps = new RectangleF(num5 + num4 - num11, num6 + 1f * num, num11, num7 - 2f * num);
				_btnMode = new RectangleF(_btnFps.Left - num8 - num12, num6 + 1f * num, num12, num7 - 2f * num);
				_btnQuality = new RectangleF(_btnMode.Left - num8 - num13, num6 + 1f * num, num13, num7 - 2f * num);
				_btnAudio = new RectangleF(_btnQuality.Left - num8 - num14, num6 + 1f * num, num14, num7 - 2f * num);
				using (Font font = new Font("Microsoft YaHei UI", 11.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush3 = new SolidBrush(textPrimary))
					{
						using (StringFormat stringFormat = new StringFormat())
						{
							stringFormat.LineAlignment = StringAlignment.Center;
							stringFormat.Trimming = StringTrimming.EllipsisCharacter;
							stringFormat.FormatFlags = StringFormatFlags.NoWrap;
							g.DrawString(s, font, brush3, new RectangleF(num5 + 12f * num, num6, Math.Max(40f, _btnAudio.Left - num5 - 15f * num), num7), stringFormat);
						}
					}
				}
			}
			else
			{
				using (Font font2 = new Font("Microsoft YaHei UI", 11.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush4 = new SolidBrush(textPrimary))
					{
						using (StringFormat stringFormat2 = new StringFormat())
						{
							stringFormat2.LineAlignment = StringAlignment.Center;
							g.DrawString(s, font2, brush4, new RectangleF(num5 + 12f * num, num6, num4 - 14f * num, num7), stringFormat2);
						}
					}
				}
				num6 += num7 + 5f * num;
				float width = (num4 - num8 * 3f) / 4f;
				float num15 = 24f * num;
				_btnAudio = new RectangleF(num5, num6, width, num15);
				_btnQuality = new RectangleF(_btnAudio.Right + num8, num6, width, num15);
				_btnMode = new RectangleF(_btnQuality.Right + num8, num6, width, num15);
				_btnFps = new RectangleF(_btnMode.Right + num8, num6, width, num15);
				num7 = num15;
			}
			DrawDropdownChip(g, _btnAudio, AudioModeLabel(), isLight, textPrimary, accent, hoverId == 18, AudioMode != 0, _openDropdownId == 18, num);
			DrawDropdownChip(g, _btnQuality, QualityModeLabel(), isLight, textPrimary, accent, hoverId == 19, QualityMode == 0, _openDropdownId == 19, num);
			DrawDropdownChip(g, _btnMode, _fullScreenMode ? "全屏" : "区域", isLight, textPrimary, accent, hoverId == 14, _fullScreenMode, _openDropdownId == 14, num);
			DrawDropdownChip(g, _btnFps, TargetFps + "fps", isLight, textSecondary, accent, hoverId == 15, false, _openDropdownId == 15, num);
			num6 += num7 + 10f * num;
			float num16 = 36f * num;
			float num17 = 8f * num;
			if (_state == 0)
			{
				float num18 = (num4 - num17) * 0.68f;
				float width2 = num4 - num17 - num18;
				_btnPrimary = new RectangleF(num5, num6, num18, num16);
				_btnSecondary = RectangleF.Empty;
				_btnTertiary = new RectangleF(_btnPrimary.Right + num17, num6, width2, num16);
				DrawGradientBtn(g, _btnPrimary, "●  开始录制", Color.FromArgb(244, 63, 94), Color.FromArgb(239, 68, 68), Color.White, hoverId == 11, num);
				DrawGhostBtn(g, _btnTertiary, "收起", isLight, textSecondary, accent, hoverId == 13, num);
			}
			else if (_state == 1)
			{
				float num19 = (num4 - num17 * 2f) * 0.36f;
				float num20 = (num4 - num17 * 2f) * 0.42f;
				float width3 = num4 - num17 * 2f - num19 - num20;
				_btnPrimary = new RectangleF(num5, num6, num19, num16);
				_btnSecondary = new RectangleF(_btnPrimary.Right + num17, num6, num20, num16);
				_btnTertiary = new RectangleF(_btnSecondary.Right + num17, num6, width3, num16);
				DrawGradientBtn(g, _btnPrimary, "⏸ 暂停", Color.FromArgb(245, 158, 11), Color.FromArgb(251, 146, 60), Color.White, hoverId == 11, num);
				DrawGradientBtn(g, _btnSecondary, "■ 结束保存", Color.FromArgb(16, 185, 129), Color.FromArgb(5, 150, 105), Color.White, hoverId == 12, num);
				DrawGhostBtn(g, _btnTertiary, "放弃", isLight, textSecondary, accent, hoverId == 13, num);
			}
			else
			{
				float num21 = (num4 - num17 * 2f) * 0.38f;
				float num22 = (num4 - num17 * 2f) * 0.4f;
				float width4 = num4 - num17 * 2f - num21 - num22;
				_btnPrimary = new RectangleF(num5, num6, num21, num16);
				_btnSecondary = new RectangleF(_btnPrimary.Right + num17, num6, num22, num16);
				_btnTertiary = new RectangleF(_btnSecondary.Right + num17, num6, width4, num16);
				DrawGradientBtn(g, _btnPrimary, "▶ 继续", Color.FromArgb(14, 165, 233), Color.FromArgb(56, 189, 248), Color.White, hoverId == 11, num);
				DrawGradientBtn(g, _btnSecondary, "■ 结束保存", Color.FromArgb(16, 185, 129), Color.FromArgb(5, 150, 105), Color.White, hoverId == 12, num);
				DrawGhostBtn(g, _btnTertiary, "放弃", isLight, textSecondary, accent, hoverId == 13, num);
			}
			num6 += num16 + 11f * num;
			using (Pen pen = new Pen(Color.FromArgb(isLight ? 45 : 32, divider), 1f))
			{
				g.DrawLine(pen, num5, num6 - 5f * num, num5 + num4, num6 - 5f * num);
			}
			float num23 = 26f * num;
			float num24 = 44f * num;
			float num25 = 62f * num;
			_btnOpenDir = new RectangleF(num5 + num4 - num24, num6 + 1f * num, num24, num23 - 2f * num);
			_btnPickDir = new RectangleF(_btnOpenDir.Left - num8 - num25, num6 + 1f * num, num25, num23 - 2f * num);
			string s2 = "保存: " + CompactPath(DefaultSaveDir ?? "", (num4 < 260f) ? 16 : 26);
			using (Font font3 = new Font("Microsoft YaHei UI", 10.8f * num, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush5 = new SolidBrush(textSecondary))
				{
					using (StringFormat stringFormat3 = new StringFormat())
					{
						stringFormat3.LineAlignment = StringAlignment.Center;
						stringFormat3.Trimming = StringTrimming.EllipsisPath;
						stringFormat3.FormatFlags = StringFormatFlags.NoWrap;
						g.DrawString(s2, font3, brush5, new RectangleF(num5, num6, Math.Max(40f, _btnPickDir.Left - num5 - 6f * num), num23), stringFormat3);
					}
				}
			}
			DrawChip(g, _btnPickDir, "更改目录", isLight, textPrimary, accent, hoverId == 16, false, num);
			DrawChip(g, _btnOpenDir, "打开", isLight, textPrimary, accent, hoverId == 17, false, num);
		}

		private static void DrawDropdownChip(Graphics g, RectangleF r, string text, bool isLight, Color fg, Color accent, bool hovered, bool active, bool isOpen, float s)
		{
			bool flag = active || isOpen;
			Color color = (isOpen ? Color.FromArgb(isLight ? 52 : 68, accent) : (active ? Color.FromArgb(isLight ? 38 : 48, accent) : (hovered ? Color.FromArgb(isLight ? 28 : 44, accent) : Color.FromArgb(isLight ? 14 : 22, isLight ? 15 : 255, isLight ? 23 : 255, isLight ? 42 : 255))));
			Color color2 = ((flag || hovered) ? Color.FromArgb(isOpen ? 220 : 155, accent) : Color.FromArgb(isLight ? 35 : 32, isLight ? 100 : 226, isLight ? 116 : 232, isLight ? 139 : 240));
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

		private static void DrawChip(Graphics g, RectangleF r, string text, bool isLight, Color fg, Color accent, bool hovered, bool active, float s)
		{
			Color color = (active ? Color.FromArgb(isLight ? 38 : 48, accent) : (hovered ? Color.FromArgb(isLight ? 28 : 44, accent) : Color.FromArgb(isLight ? 14 : 22, isLight ? 15 : 255, isLight ? 23 : 255, isLight ? 42 : 255)));
			Color color2 = ((active || hovered) ? Color.FromArgb(155, accent) : Color.FromArgb(isLight ? 35 : 32, isLight ? 100 : 226, isLight ? 116 : 232, isLight ? 139 : 240));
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
			using (Font font = new Font("Microsoft YaHei UI", 10.2f * s, active ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush2 = new SolidBrush(active ? accent : fg))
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

		private static void DrawGhostBtn(Graphics g, RectangleF r, string text, bool isLight, Color fg, Color accent, bool hovered, float s)
		{
			Color color = ((!hovered) ? (isLight ? Color.FromArgb(232, 238, 246) : Color.FromArgb(34, 43, 62)) : (isLight ? Color.FromArgb(215, 224, 236) : Color.FromArgb(52, 64, 88)));
			Color color2 = (hovered ? Color.FromArgb(130, accent) : (isLight ? Color.FromArgb(203, 213, 225) : Color.FromArgb(58, 72, 100)));
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(r, 9f * s))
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
			using (Font font = new Font("Microsoft YaHei UI", 11.5f * s, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush2 = new SolidBrush((!hovered) ? fg : (isLight ? Color.FromArgb(15, 23, 42) : Color.White)))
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
				CloseDropdown();
				if (_uiTimer != null)
				{
					_uiTimer.Stop();
					_uiTimer.Dispose();
					_uiTimer = null;
				}
				if (_recorder != null)
				{
					string err;
					_recorder.Stop(false, out err);
					_recorder = null;
				}
				_state = 0;
				HideRegionForm();
			}
			catch
			{
			}
		}
	}
}
