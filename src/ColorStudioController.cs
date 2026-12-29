using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal static class ColorStudioController
	{
		private static readonly List<Color> _recentColors;

		private static readonly Color[] PresetColors;

		private static readonly Color[] _displaySwatches;

		private static readonly Random _rng;

		private static float _hue;

		private static float _sat;

		private static float _val;

		private static Color _color;

		private static Bitmap _svBmp;

		private static float _svBmpHue;

		private static int _svBmpW;

		private static int _svBmpH;

		private static Bitmap _hueBmp;

		private static int _hueBmpW;

		private static int _hueBmpH;

		private static RectangleF _svRect;

		private static RectangleF _hueRect;

		private static RectangleF _previewRect;

		private static RectangleF _btnEyedropRect;

		private static RectangleF _hexEditRect;

		private static RectangleF _rgbEditRect;

		private static RectangleF _hslEditRect;

		private static readonly RectangleF[] _copyRects;

		private static RectangleF _btnRandomRect;

		private static readonly RectangleF[] _swatchRects;

		private static int _dragMode;

		private static Form _dragOwner;

		private static ColorValueEditPopup _activeEditor;

		private static int _copiedFlashIdx;

		private static Timer _copiedTimer;

		private static bool _lastIsLight;

		private static Color _lastAccent;

		private static float _lastScale;

		private static FieldInfo _panelModeField;

		private static Type _panelModeType;

		private static MethodInfo _renderLayeredMethod;

		public static bool IsDragging
		{
			get
			{
				return _dragMode != 0;
			}
		}

		static ColorStudioController()
		{
			_recentColors = new List<Color>();
			PresetColors = new Color[10]
			{
				Color.FromArgb(239, 68, 68),
				Color.FromArgb(249, 115, 22),
				Color.FromArgb(245, 158, 11),
				Color.FromArgb(34, 197, 94),
				Color.FromArgb(20, 184, 166),
				Color.FromArgb(56, 189, 248),
				Color.FromArgb(99, 102, 241),
				Color.FromArgb(168, 85, 247),
				Color.FromArgb(236, 72, 153),
				Color.FromArgb(248, 250, 252)
			};
			_displaySwatches = new Color[10];
			_rng = new Random();
			_hue = 239f;
			_sat = 0.59f;
			_val = 0.945f;
			_color = Color.FromArgb(99, 102, 241);
			_svBmpHue = -999f;
			_copyRects = new RectangleF[3];
			_swatchRects = new RectangleF[10];
			_copiedFlashIdx = -1;
			_lastAccent = Color.FromArgb(99, 102, 241);
			_lastScale = 1f;
			RebuildDisplaySwatches();
			float h = _hue;
			float s;
			float v;
			RgbToHsv(_color, ref h, out s, out v);
			_hue = h;
			_sat = s;
			_val = v;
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
				return Convert.ToInt32(_panelModeField.GetValue(owner)) == 6;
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

		public static void SyncWithPanelState(Form owner)
		{
			if (!IsPanelOpen(owner))
			{
				_dragMode = 0;
				_dragOwner = null;
				CloseEditor();
			}
		}

		public static void CloseEditor()
		{
			ColorValueEditPopup activeEditor = _activeEditor;
			_activeEditor = null;
			if (activeEditor != null && !activeEditor.IsDisposed)
			{
				try
				{
					activeEditor.SafeDismiss();
				}
				catch
				{
				}
			}
		}

		public static void ToggleFromHeaderButton(Form owner, Action<string> redrawCallback)
		{
			CloseEditor();
			_dragMode = 0;
			if (IsPanelOpen(owner))
			{
				SetPanelMode(owner, 0, redrawCallback);
			}
			else
			{
				SetPanelMode(owner, 6, redrawCallback);
			}
		}

		public static int GetLogicalPanelHeight(int cardW)
		{
			return 338;
		}

		public static int HitTestPanel(Form owner, Point pt)
		{
			if (!IsPanelOpen(owner))
			{
				return 0;
			}
			PointF pt2 = new PointF(pt.X, pt.Y);
			if (!_svRect.IsEmpty && _svRect.Contains(pt2))
			{
				return 30;
			}
			if (!_hueRect.IsEmpty && RectangleF.Inflate(_hueRect, 3f * _lastScale, 3f * _lastScale).Contains(pt2))
			{
				return 31;
			}
			if (!_previewRect.IsEmpty && _previewRect.Contains(pt2))
			{
				return 32;
			}
			if (!_btnEyedropRect.IsEmpty && _btnEyedropRect.Contains(pt2))
			{
				return 33;
			}
			if (!_hexEditRect.IsEmpty && _hexEditRect.Contains(pt2))
			{
				return 34;
			}
			if (!_rgbEditRect.IsEmpty && _rgbEditRect.Contains(pt2))
			{
				return 35;
			}
			if (!_hslEditRect.IsEmpty && _hslEditRect.Contains(pt2))
			{
				return 36;
			}
			for (int i = 0; i < 3; i++)
			{
				if (!_copyRects[i].IsEmpty && _copyRects[i].Contains(pt2))
				{
					return 37 + i;
				}
			}
			if (!_btnRandomRect.IsEmpty && _btnRandomRect.Contains(pt2))
			{
				return 40;
			}
			for (int j = 0; j < 10; j++)
			{
				if (!_swatchRects[j].IsEmpty && _swatchRects[j].Contains(pt2))
				{
					return 41 + j;
				}
			}
			return 0;
		}

		public static bool TryBeginDrag(Form owner, int hitId, Point pt)
		{
			switch (hitId)
			{
			case 30:
				CloseEditor();
				_dragMode = 1;
				_dragOwner = owner;
				UpdateSvFromPoint(pt);
				TriggerRepaint(owner);
				return true;
			case 31:
				CloseEditor();
				_dragMode = 2;
				_dragOwner = owner;
				UpdateHueFromPoint(pt);
				TriggerRepaint(owner);
				return true;
			default:
				return false;
			}
		}

		public static bool HandleDragMove(Point pt)
		{
			if (_dragMode == 0)
			{
				return false;
			}
			if ((Control.MouseButtons & MouseButtons.Left) == 0)
			{
				_dragMode = 0;
				_dragOwner = null;
				return false;
			}
			if (_dragMode == 1)
			{
				UpdateSvFromPoint(pt);
			}
			else if (_dragMode == 2)
			{
				UpdateHueFromPoint(pt);
			}
			TriggerRepaint(_dragOwner);
			return true;
		}

		public static void EndDrag()
		{
			_dragMode = 0;
			_dragOwner = null;
		}

		public static void ExecutePanelButton(int id, Form owner, Action<string> redrawCallback)
		{
			switch (id)
			{
			case 30:
			case 31:
				return;
			case 32:
				CopyFormat(0, owner);
				return;
			case 33:
				CloseEditor();
				DesktopTools.StartScreenEyedropper(owner, null, delegate(Color picked)
				{
					PushRecentColor(picked);
					RebuildDisplaySwatches();
					SetColorFromRgb(picked, true);
					TriggerRepaint(owner);
				});
				return;
			case 34:
				OpenInlineEditor(0, _hexEditRect, owner);
				return;
			case 35:
				OpenInlineEditor(1, _rgbEditRect, owner);
				return;
			case 36:
				OpenInlineEditor(2, _hslEditRect, owner);
				return;
			case 37:
			case 38:
			case 39:
				CopyFormat(id - 37, owner);
				return;
			}
			switch (id)
			{
			case 40:
			{
				CloseEditor();
				float h = (float)(_rng.NextDouble() * 360.0);
				float s = 0.52f + (float)(_rng.NextDouble() * 0.42);
				float v = 0.65f + (float)(_rng.NextDouble() * 0.35);
				SetColorFromHsv(h, s, v);
				TriggerRepaint(owner);
				break;
			}
			case 41:
			case 42:
			case 43:
			case 44:
			case 45:
			case 46:
			case 47:
			case 48:
			case 49:
			case 50:
				CloseEditor();
				SetColorFromRgb(_displaySwatches[id - 41], true);
				TriggerRepaint(owner);
				break;
			}
		}

		private static void OpenInlineEditor(int mode, RectangleF boxClient, Form owner)
		{
			CloseEditor();
			if (owner == null || owner.IsDisposed || boxClient.IsEmpty)
			{
				return;
			}
			Color savedBefore = _color;
			string initial;
			if (mode == 0)
			{
				initial = FormatHex(_color);
			}
			else if (mode == 1)
			{
				initial = string.Format("{0}, {1}, {2}", _color.R, _color.G, _color.B);
			}
			else
			{
				int hOut;
				int sOut;
				int lOut;
				RgbToHsl(_color, out hOut, out sOut, out lOut);
				initial = string.Format("{0}, {1}, {2}", hOut, sOut, lOut);
			}
			Point point = owner.PointToScreen(new Point((int)Math.Round(boxClient.Left), (int)Math.Round(boxClient.Top)));
			Rectangle screenRect = new Rectangle(point.X, point.Y, (int)Math.Round(boxClient.Width), (int)Math.Round(boxClient.Height));
			_activeEditor = new ColorValueEditPopup(screenRect, initial, _lastIsLight, _lastAccent, _lastScale, delegate(string liveText)
			{
				Color color2;
				if (TryParseColorInput(liveText, mode, out color2))
				{
					SetColorFromRgb(color2, true);
					TriggerRepaint(owner);
				}
			}, delegate(bool committed, string finalText)
			{
				_activeEditor = null;
				if (committed)
				{
					Color color;
					if (TryParseColorInput(finalText, mode, out color))
					{
						SetColorFromRgb(color, true);
					}
				}
				else
				{
					SetColorFromRgb(savedBefore, true);
				}
				TriggerRepaint(owner);
			});
			_activeEditor.Show(owner);
		}

		private static void CopyFormat(int fmtIdx, Form owner)
		{
			string text;
			switch (fmtIdx)
			{
			case 0:
				text = FormatHex(_color);
				break;
			case 1:
				text = string.Format("rgb({0}, {1}, {2})", _color.R, _color.G, _color.B);
				break;
			default:
			{
				int hOut;
				int sOut;
				int lOut;
				RgbToHsl(_color, out hOut, out sOut, out lOut);
				text = string.Format("hsl({0}, {1}%, {2}%)", hOut, sOut, lOut);
				break;
			}
			}
			try
			{
				Clipboard.SetText(text);
			}
			catch
			{
			}
			_copiedFlashIdx = fmtIdx;
			if (_copiedTimer == null)
			{
				_copiedTimer = new Timer();
				_copiedTimer.Interval = 1100;
				_copiedTimer.Tick += delegate
				{
					_copiedTimer.Stop();
					_copiedFlashIdx = -1;
					TriggerRepaint(owner);
				};
			}
			_copiedTimer.Stop();
			_copiedTimer.Start();
			TriggerRepaint(owner);
			DesktopTools.ShowToast("已复制 " + text, _color);
		}

		public static string FormatHex(Color c)
		{
			return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
		}

		public static bool TryParseColorInput(string raw, int preferredMode, out Color color)
		{
			color = Color.Empty;
			if (string.IsNullOrWhiteSpace(raw))
			{
				return false;
			}
			string text = raw.Trim();
			if (text.StartsWith("hsl", StringComparison.OrdinalIgnoreCase))
			{
				return TryParseHslString(text, out color);
			}
			if (text.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
			{
				return TryParseRgbString(text, out color);
			}
			if (text.StartsWith("#") || text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
			{
				return TryParseHexString(text, out color);
			}
			if (text.IndexOf(',') >= 0 || text.IndexOf(' ') >= 0 || text.IndexOf('%') >= 0)
			{
				if (preferredMode == 2)
				{
					return TryParseHslString(text, out color);
				}
				return TryParseRgbString(text, out color);
			}
			return TryParseHexString(text, out color);
		}

		private static bool TryParseHexString(string raw, out Color color)
		{
			color = Color.Empty;
			string text = raw.Trim();
			if (text.StartsWith("#"))
			{
				text = text.Substring(1);
			}
			if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
			{
				text = text.Substring(2);
			}
			if (text.Length == 3)
			{
				int result;
				int result2;
				int result3;
				if (int.TryParse(text.Substring(0, 1) + text.Substring(0, 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result) && int.TryParse(text.Substring(1, 1) + text.Substring(1, 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result2) && int.TryParse(text.Substring(2, 1) + text.Substring(2, 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result3))
				{
					color = Color.FromArgb(result, result2, result3);
					return true;
				}
			}
			else if (text.Length == 6 || text.Length == 8)
			{
				string s = ((text.Length == 8) ? text.Substring(2, 6) : text);
				int result4;
				if (int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result4))
				{
					color = Color.FromArgb((result4 >> 16) & 0xFF, (result4 >> 8) & 0xFF, result4 & 0xFF);
					return true;
				}
			}
			return false;
		}

		private static bool TryParseRgbString(string raw, out Color color)
		{
			color = Color.Empty;
			MatchCollection matchCollection = Regex.Matches(raw, "\\d+");
			int result;
			int result2;
			int result3;
			if (matchCollection.Count >= 3 && int.TryParse(matchCollection[0].Value, out result) && int.TryParse(matchCollection[1].Value, out result2) && int.TryParse(matchCollection[2].Value, out result3))
			{
				color = Color.FromArgb(ClampByte(result), ClampByte(result2), ClampByte(result3));
				return true;
			}
			return false;
		}

		private static bool TryParseHslString(string raw, out Color color)
		{
			color = Color.Empty;
			MatchCollection matchCollection = Regex.Matches(raw, "\\d+");
			int result;
			int result2;
			int result3;
			if (matchCollection.Count >= 3 && int.TryParse(matchCollection[0].Value, out result) && int.TryParse(matchCollection[1].Value, out result2) && int.TryParse(matchCollection[2].Value, out result3))
			{
				color = HslToRgb(ClampInt(result, 0, 360), ClampInt(result2, 0, 100), ClampInt(result3, 0, 100));
				return true;
			}
			return false;
		}

		private static int ClampByte(int v)
		{
			if (v >= 0)
			{
				if (v <= 255)
				{
					return v;
				}
				return 255;
			}
			return 0;
		}

		private static int ClampInt(int v, int lo, int hi)
		{
			if (v >= lo)
			{
				if (v <= hi)
				{
					return v;
				}
				return hi;
			}
			return lo;
		}

		private static Color HsvToRgb(float h, float s, float v)
		{
			h = (h % 360f + 360f) % 360f;
			if (s < 0f)
			{
				s = 0f;
			}
			else if (s > 1f)
			{
				s = 1f;
			}
			if (v < 0f)
			{
				v = 0f;
			}
			else if (v > 1f)
			{
				v = 1f;
			}
			float num = v * s;
			float num2 = num * (1f - Math.Abs(h / 60f % 2f - 1f));
			float num3 = v - num;
			float num4 = 0f;
			float num5 = 0f;
			float num6 = 0f;
			if (h < 60f)
			{
				num4 = num;
				num5 = num2;
			}
			else if (h < 120f)
			{
				num4 = num2;
				num5 = num;
			}
			else if (h < 180f)
			{
				num5 = num;
				num6 = num2;
			}
			else if (h < 240f)
			{
				num5 = num2;
				num6 = num;
			}
			else if (h < 300f)
			{
				num4 = num2;
				num6 = num;
			}
			else
			{
				num4 = num;
				num6 = num2;
			}
			return Color.FromArgb(ClampByte((int)Math.Round((num4 + num3) * 255f)), ClampByte((int)Math.Round((num5 + num3) * 255f)), ClampByte((int)Math.Round((num6 + num3) * 255f)));
		}

		private static void RgbToHsv(Color c, ref float h, out float s, out float v)
		{
			float num = (float)(int)c.R / 255f;
			float num2 = (float)(int)c.G / 255f;
			float num3 = (float)(int)c.B / 255f;
			float num4 = Math.Max(num, Math.Max(num2, num3));
			float num5 = Math.Min(num, Math.Min(num2, num3));
			float num6 = num4 - num5;
			v = num4;
			s = ((num4 <= 0.0001f) ? 0f : (num6 / num4));
			if (num6 > 0.0001f)
			{
				float num7 = ((num4 == num) ? ((num2 - num3) / num6 + ((num2 < num3) ? 6f : 0f)) : ((num4 != num2) ? ((num - num2) / num6 + 4f) : ((num3 - num) / num6 + 2f)));
				h = num7 * 60f % 360f;
				if (h < 0f)
				{
					h += 360f;
				}
			}
		}

		private static void RgbToHsl(Color c, out int hOut, out int sOut, out int lOut)
		{
			float num = (float)(int)c.R / 255f;
			float num2 = (float)(int)c.G / 255f;
			float num3 = (float)(int)c.B / 255f;
			float num4 = Math.Max(num, Math.Max(num2, num3));
			float num5 = Math.Min(num, Math.Min(num2, num3));
			float num6 = (num4 + num5) * 0.5f;
			float num7 = 0f;
			float num8 = 0f;
			float num9 = num4 - num5;
			if (num9 > 0.0001f)
			{
				num8 = ((num6 > 0.5f) ? (num9 / (2f - num4 - num5)) : (num9 / (num4 + num5)));
				num7 = ((num4 == num) ? ((num2 - num3) / num9 + ((num2 < num3) ? 6f : 0f)) : ((num4 != num2) ? ((num - num2) / num9 + 4f) : ((num3 - num) / num9 + 2f)));
				num7 *= 60f;
			}
			hOut = ((int)Math.Round(num7) % 360 + 360) % 360;
			sOut = ClampInt((int)Math.Round(num8 * 100f), 0, 100);
			lOut = ClampInt((int)Math.Round(num6 * 100f), 0, 100);
		}

		private static Color HslToRgb(float h, float sPct, float lPct)
		{
			h = (h % 360f + 360f) % 360f;
			float num = Math.Max(0f, Math.Min(100f, sPct)) / 100f;
			float num2 = Math.Max(0f, Math.Min(100f, lPct)) / 100f;
			float num3 = (1f - Math.Abs(2f * num2 - 1f)) * num;
			float num4 = num3 * (1f - Math.Abs(h / 60f % 2f - 1f));
			float num5 = num2 - num3 * 0.5f;
			float num6 = 0f;
			float num7 = 0f;
			float num8 = 0f;
			if (h < 60f)
			{
				num6 = num3;
				num7 = num4;
			}
			else if (h < 120f)
			{
				num6 = num4;
				num7 = num3;
			}
			else if (h < 180f)
			{
				num7 = num3;
				num8 = num4;
			}
			else if (h < 240f)
			{
				num7 = num4;
				num8 = num3;
			}
			else if (h < 300f)
			{
				num6 = num4;
				num8 = num3;
			}
			else
			{
				num6 = num3;
				num8 = num4;
			}
			return Color.FromArgb(ClampByte((int)Math.Round((num6 + num5) * 255f)), ClampByte((int)Math.Round((num7 + num5) * 255f)), ClampByte((int)Math.Round((num8 + num5) * 255f)));
		}

		private static void SetColorFromHsv(float h, float s, float v)
		{
			_hue = (h % 360f + 360f) % 360f;
			_sat = Math.Max(0f, Math.Min(1f, s));
			_val = Math.Max(0f, Math.Min(1f, v));
			_color = HsvToRgb(_hue, _sat, _val);
		}

		public static void SetColorFromRgb(Color c, bool updateHsv)
		{
			_color = Color.FromArgb(255, c.R, c.G, c.B);
			if (updateHsv)
			{
				float h = _hue;
				float s;
				float v;
				RgbToHsv(_color, ref h, out s, out v);
				_hue = h;
				_sat = s;
				_val = v;
			}
		}

		private static void UpdateSvFromPoint(Point pt)
		{
			if (!(_svRect.Width < 2f) && !(_svRect.Height < 2f))
			{
				float s = ((float)pt.X - _svRect.Left) / _svRect.Width;
				float v = 1f - ((float)pt.Y - _svRect.Top) / _svRect.Height;
				SetColorFromHsv(_hue, s, v);
			}
		}

		private static void UpdateHueFromPoint(Point pt)
		{
			if (!(_hueRect.Height < 2f))
			{
				float num = ((float)pt.Y - _hueRect.Top) / _hueRect.Height;
				if (num < 0f)
				{
					num = 0f;
				}
				else if (num > 1f)
				{
					num = 1f;
				}
				SetColorFromHsv(num * 359.5f, _sat, _val);
			}
		}

		private static void PushRecentColor(Color c)
		{
			Color item = Color.FromArgb(255, c.R, c.G, c.B);
			for (int num = _recentColors.Count - 1; num >= 0; num--)
			{
				if (_recentColors[num].ToArgb() == item.ToArgb())
				{
					_recentColors.RemoveAt(num);
				}
			}
			_recentColors.Insert(0, item);
			if (_recentColors.Count > 6)
			{
				_recentColors.RemoveAt(_recentColors.Count - 1);
			}
		}

		private static void RebuildDisplaySwatches()
		{
			int num = 0;
			for (int i = 0; i < _recentColors.Count; i++)
			{
				if (num >= 5)
				{
					break;
				}
				_displaySwatches[num++] = _recentColors[i];
			}
			for (int j = 0; j < PresetColors.Length; j++)
			{
				if (num >= 10)
				{
					break;
				}
				Color color = PresetColors[j];
				bool flag = false;
				for (int k = 0; k < num; k++)
				{
					if (_displaySwatches[k].ToArgb() == color.ToArgb())
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					_displaySwatches[num++] = color;
				}
			}
			while (num < 10)
			{
				_displaySwatches[num++] = PresetColors[num % PresetColors.Length];
			}
		}

		private static void EnsureHueBitmap(int w, int h)
		{
			w = Math.Max(4, w);
			h = Math.Max(8, h);
			if (_hueBmp != null && _hueBmpW == w && _hueBmpH == h)
			{
				return;
			}
			if (_hueBmp != null)
			{
				_hueBmp.Dispose();
				_hueBmp = null;
			}
			_hueBmpW = w;
			_hueBmpH = h;
			_hueBmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
			BitmapData bitmapData = _hueBmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
			try
			{
				int stride = bitmapData.Stride;
				byte[] array = new byte[stride * h];
				for (int i = 0; i < h; i++)
				{
					float h2 = (float)i * 360f / (float)Math.Max(1, h - 1);
					Color color = HsvToRgb(h2, 1f, 1f);
					int num = i * stride;
					for (int j = 0; j < w; j++)
					{
						int num2 = num + j * 4;
						array[num2] = color.B;
						array[num2 + 1] = color.G;
						array[num2 + 2] = color.R;
						array[num2 + 3] = byte.MaxValue;
					}
				}
				Marshal.Copy(array, 0, bitmapData.Scan0, array.Length);
			}
			finally
			{
				_hueBmp.UnlockBits(bitmapData);
			}
		}

		private static void EnsureSvBitmap(int w, int h)
		{
			w = Math.Max(8, w);
			h = Math.Max(8, h);
			if (_svBmp != null && _svBmpW == w && _svBmpH == h && Math.Abs(_svBmpHue - _hue) < 0.08f)
			{
				return;
			}
			_svBmpHue = _hue;
			if (_svBmp == null || _svBmpW != w || _svBmpH != h)
			{
				if (_svBmp != null)
				{
					_svBmp.Dispose();
				}
				_svBmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
				_svBmpW = w;
				_svBmpH = h;
			}
			Color color = HsvToRgb(_hue, 1f, 1f);
			float num = (int)color.R;
			float num2 = (int)color.G;
			float num3 = (int)color.B;
			BitmapData bitmapData = _svBmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
			try
			{
				int stride = bitmapData.Stride;
				byte[] array = new byte[stride * h];
				float num4 = 1f / (float)Math.Max(1, w - 1);
				float num5 = 1f / (float)Math.Max(1, h - 1);
				for (int i = 0; i < h; i++)
				{
					float num6 = 1f - (float)i * num5;
					int num7 = i * stride;
					for (int j = 0; j < w; j++)
					{
						float num8 = (float)j * num4;
						float num9 = 1f - num8;
						byte b = (byte)((255f * num9 + num * num8) * num6 + 0.5f);
						byte b2 = (byte)((255f * num9 + num2 * num8) * num6 + 0.5f);
						byte b3 = (byte)((255f * num9 + num3 * num8) * num6 + 0.5f);
						int num10 = num7 + j * 4;
						array[num10] = b3;
						array[num10 + 1] = b2;
						array[num10 + 2] = b;
						array[num10 + 3] = byte.MaxValue;
					}
				}
				Marshal.Copy(array, 0, bitmapData.Scan0, array.Length);
			}
			finally
			{
				_svBmp.UnlockBits(bitmapData);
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
			_lastScale = num;
			float num2 = 10f * num;
			float num3 = 8f * num;
			float num4 = panelRect.Width - num2 * 2f;
			float num5 = panelRect.X + num2;
			float y = panelRect.Y + num3;
			float height = 128f * num;
			float num6 = 20f * num;
			float num7 = 8f * num;
			float width = Math.Max(40f * num, num4 - num6 - num7);
			_svRect = new RectangleF(num5, y, width, height);
			_hueRect = new RectangleF(_svRect.Right + num7, y, num6, height);
			int w = (int)Math.Max(8.0, Math.Round(_svRect.Width));
			int h = (int)Math.Max(8.0, Math.Round(_svRect.Height));
			EnsureSvBitmap(w, h);
			GraphicsState gstate = g.Save();
			using (GraphicsPath clip = DesktopTools.CreateRoundedRect(_svRect, 8f * num))
			{
				g.SetClip(clip);
				g.DrawImage(_svBmp, _svRect);
			}
			g.Restore(gstate);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(_svRect, 8f * num))
			{
				using (Pen pen = new Pen(isLight ? Color.FromArgb(65, 15, 23, 42) : Color.FromArgb(72, 148, 163, 184), 1f))
				{
					g.DrawPath(pen, path);
				}
			}
			float num8 = _svRect.Left + _sat * _svRect.Width;
			float num9 = _svRect.Top + (1f - _val) * _svRect.Height;
			float num10 = 6.2f * num;
			using (SolidBrush brush = new SolidBrush(_color))
			{
				using (Pen pen2 = new Pen(Color.FromArgb(185, 0, 0, 0), 2.8f * num))
				{
					using (Pen pen3 = new Pen(Color.White, 1.7f * num))
					{
						g.FillEllipse(brush, num8 - num10, num9 - num10, num10 * 2f, num10 * 2f);
						g.DrawEllipse(pen2, num8 - num10, num9 - num10, num10 * 2f, num10 * 2f);
						g.DrawEllipse(pen3, num8 - num10, num9 - num10, num10 * 2f, num10 * 2f);
					}
				}
			}
			int w2 = (int)Math.Max(4.0, Math.Round(_hueRect.Width));
			int h2 = (int)Math.Max(8.0, Math.Round(_hueRect.Height));
			EnsureHueBitmap(w2, h2);
			GraphicsState gstate2 = g.Save();
			using (GraphicsPath clip2 = DesktopTools.CreateRoundedRect(_hueRect, 7f * num))
			{
				g.SetClip(clip2);
				g.DrawImage(_hueBmp, _hueRect);
			}
			g.Restore(gstate2);
			using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(_hueRect, 7f * num))
			{
				using (Pen pen4 = new Pen(isLight ? Color.FromArgb(65, 15, 23, 42) : Color.FromArgb(72, 148, 163, 184), 1f))
				{
					g.DrawPath(pen4, path2);
				}
			}
			float num11 = _hueRect.Top + _hue / 360f * _hueRect.Height;
			float num12 = 8.5f * num;
			RectangleF rect = new RectangleF(_hueRect.Left - 2f * num, num11 - num12 * 0.5f, _hueRect.Width + 4f * num, num12);
			using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(rect, num12 * 0.5f))
			{
				using (SolidBrush brush2 = new SolidBrush(HsvToRgb(_hue, 1f, 1f)))
				{
					using (Pen pen5 = new Pen(Color.FromArgb(160, 0, 0, 0), 2.5f * num))
					{
						using (Pen pen6 = new Pen(Color.White, 1.5f * num))
						{
							g.FillPath(brush2, path3);
							g.DrawPath(pen5, path3);
							g.DrawPath(pen6, path3);
						}
					}
				}
			}
			y = _svRect.Bottom + 8f * num;
			float height2 = 34f * num;
			float num13 = Math.Min(108f * num, num4 * 0.42f);
			_previewRect = new RectangleF(num5, y, num4 - num13 - num7, height2);
			_btnEyedropRect = new RectangleF(_previewRect.Right + num7, y, num13, height2);
			using (GraphicsPath path4 = DesktopTools.CreateRoundedRect(_previewRect, 8f * num))
			{
				using (SolidBrush brush3 = new SolidBrush(_color))
				{
					using (Pen pen7 = new Pen((hoverId == 32) ? Color.White : (isLight ? Color.FromArgb(70, 15, 23, 42) : Color.FromArgb(85, 255, 255, 255)), 1.1f))
					{
						g.FillPath(brush3, path4);
						g.DrawPath(pen7, path4);
					}
				}
			}
			double num14 = (0.299 * (double)(int)_color.R + 0.587 * (double)(int)_color.G + 0.114 * (double)(int)_color.B) / 255.0;
			Color color = ((num14 > 0.6) ? Color.FromArgb(15, 23, 42) : Color.White);
			Color color2 = ((num14 > 0.6) ? Color.FromArgb(145, 15, 23, 42) : Color.FromArgb(190, 255, 255, 255));
			string text = FormatHex(_color);
			using (Font font = new Font("Consolas", 13f * num, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (Font font2 = new Font("Microsoft YaHei UI", 9.5f * num, FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush4 = new SolidBrush(color))
					{
						using (SolidBrush brush5 = new SolidBrush(color2))
						{
							using (StringFormat stringFormat = new StringFormat())
							{
								using (StringFormat stringFormat2 = new StringFormat())
								{
									stringFormat.LineAlignment = StringAlignment.Center;
									stringFormat2.LineAlignment = StringAlignment.Center;
									stringFormat2.Alignment = StringAlignment.Far;
									g.DrawString(text, font, brush4, new RectangleF(_previewRect.Left + 10f * num, _previewRect.Top, _previewRect.Width - 18f * num, _previewRect.Height), stringFormat);
									if (_previewRect.Width > 138f * num)
									{
										g.DrawString((hoverId == 32) ? "点击复制" : ((num14 > 0.6) ? "亮色" : "暗色"), font2, brush5, new RectangleF(_previewRect.Left + 10f * num, _previewRect.Top, _previewRect.Width - 18f * num, _previewRect.Height), stringFormat2);
									}
								}
							}
						}
					}
				}
			}
			using (GraphicsPath path5 = DesktopTools.CreateRoundedRect(_btnEyedropRect, 8f * num))
			{
				using (LinearGradientBrush brush6 = new LinearGradientBrush(_btnEyedropRect, (hoverId == 33) ? Color.FromArgb(148, 95, 250) : Color.FromArgb(124, 58, 237), (hoverId == 33) ? Color.FromArgb(72, 185, 255) : Color.FromArgb(56, 189, 248), LinearGradientMode.Horizontal))
				{
					using (Pen pen8 = new Pen(Color.FromArgb(80, 255, 255, 255), 1f))
					{
						g.FillPath(brush6, path5);
						g.DrawPath(pen8, path5);
					}
				}
			}
			DrawEyedropperIcon(g, _btnEyedropRect.Left + 18f * num, _btnEyedropRect.Top + _btnEyedropRect.Height * 0.5f, num * 0.85f);
			using (Font font3 = new Font("Microsoft YaHei UI", 11.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (StringFormat stringFormat3 = new StringFormat())
				{
					stringFormat3.LineAlignment = StringAlignment.Center;
					stringFormat3.Alignment = StringAlignment.Near;
					g.DrawString("屏幕取色", font3, Brushes.White, new RectangleF(_btnEyedropRect.Left + 30f * num, _btnEyedropRect.Top, _btnEyedropRect.Width - 33f * num, _btnEyedropRect.Height), stringFormat3);
				}
			}
			y = _previewRect.Bottom + 8f * num;
			float num15 = 26f * num;
			float num16 = 4f * num;
			float num17 = 6f * num;
			float height3 = num17 * 2f + num15 * 3f + num16 * 2f;
			RectangleF rect2 = new RectangleF(num5, y, num4, height3);
			Color color3 = (isLight ? Color.FromArgb(14, 15, 23, 42) : Color.FromArgb(24, 255, 255, 255));
			Color color4 = (isLight ? Color.FromArgb(235, 255, 255, 255) : Color.FromArgb(170, 15, 23, 42));
			Color color5 = (isLight ? Color.White : Color.FromArgb(215, 24, 34, 56));
			Color color6 = (isLight ? Color.FromArgb(40, 15, 23, 42) : Color.FromArgb(52, 148, 163, 184));
			using (GraphicsPath path6 = DesktopTools.CreateRoundedRect(rect2, 8f * num))
			{
				using (SolidBrush brush7 = new SolidBrush(color3))
				{
					using (Pen pen9 = new Pen(divider, 1f))
					{
						g.FillPath(brush7, path6);
						g.DrawPath(pen9, path6);
					}
				}
			}
			float num18 = 32f * num;
			float num19 = 44f * num;
			float num20 = rect2.Left + num17 + num18;
			float num21 = Math.Max(60f * num, rect2.Width - num17 * 2f - num18 - num19 - 6f * num);
			float x = num20 + num21 + 6f * num;
			int hOut;
			int sOut;
			int lOut;
			RgbToHsl(_color, out hOut, out sOut, out lOut);
			string[] array = new string[3] { "HEX", "RGB", "HSL" };
			string[] array2 = new string[3]
			{
				text,
				string.Format("{0}, {1}, {2}", _color.R, _color.G, _color.B),
				string.Format("{0}°, {1}%, {2}%", hOut, sOut, lOut)
			};
			using (Font font4 = new Font("Consolas", 10.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (Font font5 = new Font("Consolas", 11.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (Font font6 = new Font("Microsoft YaHei UI", 10f * num, FontStyle.Regular, GraphicsUnit.Pixel))
					{
						using (SolidBrush brush8 = new SolidBrush(textSecondary))
						{
							using (SolidBrush brush10 = new SolidBrush(textPrimary))
							{
								using (StringFormat stringFormat4 = new StringFormat())
								{
									using (StringFormat stringFormat5 = new StringFormat())
									{
										using (StringFormat stringFormat6 = new StringFormat())
										{
											stringFormat4.LineAlignment = StringAlignment.Center;
											stringFormat4.FormatFlags = StringFormatFlags.NoWrap;
											stringFormat4.Trimming = StringTrimming.EllipsisCharacter;
											stringFormat5.Alignment = StringAlignment.Center;
											stringFormat5.LineAlignment = StringAlignment.Center;
											stringFormat6.Alignment = StringAlignment.Far;
											stringFormat6.LineAlignment = StringAlignment.Center;
											for (int i = 0; i < 3; i++)
											{
												float y2 = rect2.Top + num17 + (float)i * (num15 + num16);
												RectangleF rectangleF = new RectangleF(num20, y2, num21, num15);
												RectangleF rectangleF2 = new RectangleF(x, y2, num19, num15);
												switch (i)
												{
												case 0:
													_hexEditRect = rectangleF;
													break;
												case 1:
													_rgbEditRect = rectangleF;
													break;
												default:
													_hslEditRect = rectangleF;
													break;
												}
												_copyRects[i] = rectangleF2;
												g.DrawString(array[i], font4, brush8, new RectangleF(rect2.Left + num17, y2, num18, num15), stringFormat4);
												bool flag = hoverId == 34 + i;
												using (GraphicsPath path7 = DesktopTools.CreateRoundedRect(rectangleF, 5.5f * num))
												{
													using (SolidBrush brush9 = new SolidBrush(flag ? color5 : color4))
													{
														using (Pen pen10 = new Pen(flag ? accentBright : color6, flag ? 1.2f : 1f))
														{
															g.FillPath(brush9, path7);
															g.DrawPath(pen10, path7);
														}
													}
												}
												g.DrawString(array2[i], font5, brush10, new RectangleF(rectangleF.Left + 8f * num, rectangleF.Top, rectangleF.Width - 22f * num, rectangleF.Height), stringFormat4);
												if (flag)
												{
													using (SolidBrush brush11 = new SolidBrush(accentBright))
													{
														g.DrawString("✎", font6, brush11, new RectangleF(rectangleF.Left, rectangleF.Top, rectangleF.Width - 6f * num, rectangleF.Height), stringFormat6);
													}
												}
												bool flag2 = hoverId == 37 + i;
												bool flag3 = _copiedFlashIdx == i;
												Color color7 = (flag3 ? Color.FromArgb(34, 197, 94) : ((!flag2) ? (isLight ? Color.FromArgb(16, 15, 23, 42) : Color.FromArgb(24, 255, 255, 255)) : (isLight ? Color.FromArgb(32, 15, 23, 42) : Color.FromArgb(52, 255, 255, 255))));
												using (GraphicsPath path8 = DesktopTools.CreateRoundedRect(rectangleF2, 5.5f * num))
												{
													using (SolidBrush brush12 = new SolidBrush(color7))
													{
														using (Pen pen11 = new Pen(flag3 ? Color.FromArgb(74, 222, 128) : (flag2 ? accentBright : divider), 1f))
														{
															using (SolidBrush brush13 = new SolidBrush(flag3 ? Color.White : (flag2 ? textPrimary : textSecondary)))
															{
																g.FillPath(brush12, path8);
																g.DrawPath(pen11, path8);
																g.DrawString(flag3 ? "已复制" : "复制", font6, brush13, rectangleF2, stringFormat5);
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
			y = rect2.Bottom + 8f * num;
			float num22 = 16f * num;
			float num23 = 46f * num;
			_btnRandomRect = new RectangleF(num5 + num4 - num23, y - 1f * num, num23, num22 + 2f * num);
			using (Font font7 = new Font("Microsoft YaHei UI", 10f * num, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush14 = new SolidBrush(textSecondary))
				{
					using (StringFormat stringFormat7 = new StringFormat())
					{
						using (StringFormat stringFormat8 = new StringFormat())
						{
							stringFormat7.LineAlignment = StringAlignment.Center;
							stringFormat8.Alignment = StringAlignment.Center;
							stringFormat8.LineAlignment = StringAlignment.Center;
							string s = ((_recentColors.Count > 0) ? "最近取色 / 常用色（点数值可输入）" : "常用色板（点上方数值可直接输入）");
							g.DrawString(s, font7, brush14, new RectangleF(num5, y, num4 - num23 - 4f * num, num22), stringFormat7);
							bool flag4 = hoverId == 40;
							using (GraphicsPath path9 = DesktopTools.CreateRoundedRect(_btnRandomRect, 4.5f * num))
							{
								using (SolidBrush brush15 = new SolidBrush((!flag4) ? (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255)) : (isLight ? Color.FromArgb(28, 15, 23, 42) : Color.FromArgb(44, 255, 255, 255))))
								{
									using (Pen pen12 = new Pen(flag4 ? accentBright : divider, 1f))
									{
										using (SolidBrush brush16 = new SolidBrush(flag4 ? textPrimary : textSecondary))
										{
											g.FillPath(brush15, path9);
											g.DrawPath(pen12, path9);
											g.DrawString("随机色", font7, brush16, _btnRandomRect, stringFormat8);
										}
									}
								}
							}
						}
					}
				}
			}
			float y3 = y + num22 + 4f * num;
			float num24 = 5f * num;
			float num25 = Math.Min(22f * num, (num4 - num24 * 9f) / 10f);
			float num26 = num25 * 10f + num24 * 9f;
			float num27 = num5 + (num4 - num26) * 0.5f;
			for (int j = 0; j < 10; j++)
			{
				RectangleF rectangleF3 = new RectangleF(num27 + (float)j * (num25 + num24), y3, num25, num25);
				_swatchRects[j] = rectangleF3;
				Color color8 = _displaySwatches[j];
				bool flag5 = hoverId == 41 + j;
				bool flag6 = color8.ToArgb() == _color.ToArgb();
				RectangleF rect3 = (flag5 ? RectangleF.Inflate(rectangleF3, 1.2f * num, 1.2f * num) : rectangleF3);
				using (GraphicsPath path10 = DesktopTools.CreateRoundedRect(rect3, 5f * num))
				{
					using (SolidBrush brush17 = new SolidBrush(color8))
					{
						using (Pen pen13 = new Pen((!flag6) ? (flag5 ? accentBright : (isLight ? Color.FromArgb(55, 15, 23, 42) : Color.FromArgb(70, 255, 255, 255))) : (isLight ? Color.FromArgb(15, 23, 42) : Color.White), flag6 ? 1.8f : 1f))
						{
							g.FillPath(brush17, path10);
							g.DrawPath(pen13, path10);
						}
					}
				}
			}
		}

		private static void DrawEyedropperIcon(Graphics g, float cx, float cy, float s)
		{
			using (Pen pen = new Pen(Color.White, Math.Max(1.3f, 1.6f * s)))
			{
				using (SolidBrush brush = new SolidBrush(Color.White))
				{
					pen.StartCap = LineCap.Round;
					pen.EndCap = LineCap.Round;
					pen.LineJoin = LineJoin.Round;
					float num = 2.4f * s;
					g.FillEllipse(brush, cx + 2.2f * s - num, cy - 3.3f * s - num, num * 2f, num * 2f);
					g.DrawLine(pen, cx - 0.5f * s, cy - 3.8f * s, cx + 3.8f * s, cy + 0.5f * s);
					g.DrawLine(pen, cx + 1f * s, cy - 1f * s, cx - 4f * s, cy + 4f * s);
					float num2 = 1.2f * s;
					g.FillEllipse(brush, cx - 5.1f * s - num2, cy + 5.1f * s - num2, num2 * 2f, num2 * 2f);
				}
			}
		}

		public static void DisposeAll()
		{
			CloseEditor();
			_dragMode = 0;
			_dragOwner = null;
			try
			{
				if (_svBmp != null)
				{
					_svBmp.Dispose();
					_svBmp = null;
				}
			}
			catch
			{
			}
			try
			{
				if (_hueBmp != null)
				{
					_hueBmp.Dispose();
					_hueBmp = null;
				}
			}
			catch
			{
			}
			try
			{
				if (_copiedTimer != null)
				{
					_copiedTimer.Stop();
					_copiedTimer.Dispose();
					_copiedTimer = null;
				}
			}
			catch
			{
			}
		}
	}
}
