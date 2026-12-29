using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace ClashTunWidget
{
	internal sealed class TaskbarMonitor : IDisposable
	{
		private readonly List<IntPtr> _stableOrder = new List<IntPtr>();

		private readonly Dictionary<IntPtr, Bitmap> _iconCache = new Dictionary<IntPtr, Bitmap>();

		private readonly Dictionary<uint, Bitmap> _pidIconCache = new Dictionary<uint, Bitmap>();

		private readonly uint _selfPid = (uint)Process.GetCurrentProcess().Id;

		private readonly StringBuilder _titleSb = new StringBuilder(256);

		private readonly StringBuilder _classSb = new StringBuilder(128);

		public List<TaskbarWindowInfo> Snapshot(IntPtr selfHwnd, int iconPixelSize)
		{
			IntPtr fg = NativeMethods.GetForegroundWindow();
			uint selfPid = _selfPid;
			Dictionary<IntPtr, TaskbarWindowInfo> foundMap = new Dictionary<IntPtr, TaskbarWindowInfo>();
			NativeMethods.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
			{
				if (hWnd == selfHwnd)
				{
					return true;
				}
				if (!IsTaskbarWindow(hWnd, _classSb))
				{
					return true;
				}
				uint lpdwProcessId;
				NativeMethods.GetWindowThreadProcessId(hWnd, out lpdwProcessId);
				if (lpdwProcessId == selfPid)
				{
					return true;
				}
				int windowTextLength = NativeMethods.GetWindowTextLength(hWnd);
				if (windowTextLength <= 0)
				{
					return true;
				}
				_titleSb.Clear();
				NativeMethods.GetWindowText(hWnd, _titleSb, _titleSb.Capacity);
				string text = _titleSb.ToString().Trim();
				if (string.IsNullOrEmpty(text))
				{
					return true;
				}
				TaskbarWindowInfo value3 = new TaskbarWindowInfo
				{
					Hwnd = hWnd,
					Pid = lpdwProcessId,
					Title = text,
					IsMinimized = NativeMethods.IsIconic(hWnd),
					IsForeground = (hWnd == fg)
				};
				foundMap[hWnd] = value3;
				return true;
			}, IntPtr.Zero);
			for (int num = _stableOrder.Count - 1; num >= 0; num--)
			{
				IntPtr key = _stableOrder[num];
				if (!foundMap.ContainsKey(key))
				{
					_stableOrder.RemoveAt(num);
					Bitmap value;
					if (_iconCache.TryGetValue(key, out value))
					{
						if (value != null)
						{
							value.Dispose();
						}
						_iconCache.Remove(key);
					}
				}
			}
			foreach (IntPtr key2 in foundMap.Keys)
			{
				if (!_stableOrder.Contains(key2))
				{
					_stableOrder.Add(key2);
				}
			}
			if (_pidIconCache.Count > 32)
			{
				HashSet<uint> hashSet = new HashSet<uint>();
				foreach (KeyValuePair<IntPtr, TaskbarWindowInfo> item in foundMap)
				{
					hashSet.Add(item.Value.Pid);
				}
				List<uint> list = new List<uint>();
				foreach (uint key3 in _pidIconCache.Keys)
				{
					if (!hashSet.Contains(key3))
					{
						list.Add(key3);
					}
				}
				foreach (uint item2 in list)
				{
					if (_pidIconCache[item2] != null)
					{
						_pidIconCache[item2].Dispose();
					}
					_pidIconCache.Remove(item2);
				}
			}
			List<TaskbarWindowInfo> list2 = new List<TaskbarWindowInfo>(_stableOrder.Count);
			foreach (IntPtr item3 in _stableOrder)
			{
				TaskbarWindowInfo value2;
				if (foundMap.TryGetValue(item3, out value2))
				{
					EnsureIconCached(value2, iconPixelSize);
					list2.Add(value2);
				}
			}
			return list2;
		}

		public Bitmap GetIconBitmap(IntPtr hWnd, uint pid)
		{
			Bitmap value;
			if (_iconCache.TryGetValue(hWnd, out value) && value != null)
			{
				return value;
			}
			if (_pidIconCache.TryGetValue(pid, out value) && value != null)
			{
				return value;
			}
			return null;
		}

		public void MoveWindowOrder(IntPtr hWnd, int newIndex)
		{
			int num = _stableOrder.IndexOf(hWnd);
			if (num >= 0)
			{
				int num2 = Math.Max(0, Math.Min(_stableOrder.Count - 1, newIndex));
				if (num != num2)
				{
					_stableOrder.RemoveAt(num);
					_stableOrder.Insert(num2, hWnd);
				}
			}
		}

		private void EnsureIconCached(TaskbarWindowInfo info, int targetPx)
		{
			if (_iconCache.ContainsKey(info.Hwnd))
			{
				return;
			}
			Bitmap bitmap = ExtractWindowIcon(info.Hwnd, info.Pid, targetPx);
			_iconCache[info.Hwnd] = bitmap;
			if (bitmap == null || _pidIconCache.ContainsKey(info.Pid))
			{
				return;
			}
			try
			{
				_pidIconCache[info.Pid] = (Bitmap)bitmap.Clone();
			}
			catch
			{
			}
		}

		private static Bitmap ExtractWindowIcon(IntPtr hWnd, uint pid, int sizePx)
		{
			IntPtr intPtr = IntPtr.Zero;
			try
			{
				IntPtr lpdwResult;
				if (NativeMethods.SendMessageTimeout(hWnd, 127u, new IntPtr(2), IntPtr.Zero, 2u, 60u, out lpdwResult) != IntPtr.Zero && lpdwResult != IntPtr.Zero)
				{
					intPtr = lpdwResult;
				}
				if (intPtr == IntPtr.Zero && NativeMethods.SendMessageTimeout(hWnd, 127u, new IntPtr(0), IntPtr.Zero, 2u, 60u, out lpdwResult) != IntPtr.Zero && lpdwResult != IntPtr.Zero)
				{
					intPtr = lpdwResult;
				}
				if (intPtr == IntPtr.Zero && NativeMethods.SendMessageTimeout(hWnd, 127u, new IntPtr(1), IntPtr.Zero, 2u, 60u, out lpdwResult) != IntPtr.Zero && lpdwResult != IntPtr.Zero)
				{
					intPtr = lpdwResult;
				}
				if (intPtr == IntPtr.Zero)
				{
					intPtr = NativeMethods.GetClassLongPtr(hWnd, -34);
				}
				if (intPtr == IntPtr.Zero)
				{
					intPtr = NativeMethods.GetClassLongPtr(hWnd, -14);
				}
				if (intPtr != IntPtr.Zero)
				{
					using (Icon ico = Icon.FromHandle(intPtr))
					{
						return RenderIconToBitmap(ico, sizePx);
					}
				}
				string text = TryGetProcessPath(pid);
				if (!string.IsNullOrEmpty(text) && File.Exists(text))
				{
					using (Icon icon = Icon.ExtractAssociatedIcon(text))
					{
						if (icon != null)
						{
							return RenderIconToBitmap(icon, sizePx);
						}
					}
				}
			}
			catch
			{
			}
			return null;
		}

		private static Bitmap RenderIconToBitmap(Icon ico, int sizePx)
		{
			int num = Math.Max(16, sizePx);
			Bitmap bitmap = new Bitmap(num, num, PixelFormat.Format32bppPArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				graphics.Clear(Color.Transparent);
				using (Bitmap image = ico.ToBitmap())
				{
					graphics.DrawImage(image, 0, 0, num, num);
					return bitmap;
				}
			}
		}

		private static string TryGetProcessPath(uint pid)
		{
			IntPtr intPtr = IntPtr.Zero;
			try
			{
				intPtr = NativeMethods.OpenProcess(4096u, false, pid);
				if (intPtr == IntPtr.Zero)
				{
					return null;
				}
				StringBuilder stringBuilder = new StringBuilder(512);
				int lpdwSize = stringBuilder.Capacity;
				if (NativeMethods.QueryFullProcessImageName(intPtr, 0u, stringBuilder, ref lpdwSize))
				{
					return stringBuilder.ToString();
				}
			}
			catch
			{
			}
			finally
			{
				if (intPtr != IntPtr.Zero)
				{
					NativeMethods.CloseHandle(intPtr);
				}
			}
			return null;
		}

		private static bool IsTaskbarWindow(IntPtr hWnd, StringBuilder classSb)
		{
			if (!NativeMethods.IsWindowVisible(hWnd))
			{
				return false;
			}
			if (NativeMethods.GetWindowTextLength(hWnd) == 0)
			{
				return false;
			}
			int pvAttribute = 0;
			if (NativeMethods.DwmGetWindowAttribute(hWnd, 14, out pvAttribute, 4) == 0 && pvAttribute != 0)
			{
				return false;
			}
			long num = NativeMethods.GetWindowLongPtr(hWnd, -20).ToInt64();
			bool flag = (num & 0x80) != 0;
			bool flag2 = (num & 0x40000) != 0;
			if (flag && !flag2)
			{
				return false;
			}
			classSb.Clear();
			NativeMethods.GetClassName(hWnd, classSb, classSb.Capacity);
			switch (classSb.ToString())
			{
			case "Progman":
			case "WorkerW":
			case "Shell_TrayWnd":
			case "Shell_SecondaryTrayWnd":
			case "Windows.UI.Core.CoreWindow":
				return false;
			default:
			{
				IntPtr ancestor = NativeMethods.GetAncestor(hWnd, 3u);
				if (ancestor != IntPtr.Zero && ancestor != hWnd && !flag2)
				{
					IntPtr lastActivePopup = NativeMethods.GetLastActivePopup(ancestor);
					if (lastActivePopup != hWnd)
					{
						return false;
					}
					if (NativeMethods.IsWindowVisible(ancestor))
					{
						return false;
					}
				}
				IntPtr window = NativeMethods.GetWindow(hWnd, 4u);
				if (window != IntPtr.Zero && !flag2)
				{
					return false;
				}
				return true;
			}
			}
		}

		public static void RestoreAndActivateWindow(IntPtr hWnd)
		{
			if (!NativeMethods.IsWindow(hWnd))
			{
				return;
			}
			if (NativeMethods.IsIconic(hWnd))
			{
				NativeMethods.ShowWindow(hWnd, 9);
			}
			IntPtr foregroundWindow = NativeMethods.GetForegroundWindow();
			uint currentThreadId = NativeMethods.GetCurrentThreadId();
			uint lpdwProcessId;
			uint num = ((foregroundWindow != IntPtr.Zero) ? NativeMethods.GetWindowThreadProcessId(foregroundWindow, out lpdwProcessId) : 0u);
			uint windowThreadProcessId = NativeMethods.GetWindowThreadProcessId(hWnd, out lpdwProcessId);
			bool flag = false;
			bool flag2 = false;
			try
			{
				if (num != 0 && num != currentThreadId)
				{
					flag = NativeMethods.AttachThreadInput(currentThreadId, num, true);
				}
				if (windowThreadProcessId != 0 && windowThreadProcessId != currentThreadId && windowThreadProcessId != num)
				{
					flag2 = NativeMethods.AttachThreadInput(currentThreadId, windowThreadProcessId, true);
				}
				NativeMethods.BringWindowToTop(hWnd);
				NativeMethods.SetForegroundWindow(hWnd);
				NativeMethods.SwitchToThisWindow(hWnd, true);
			}
			finally
			{
				if (flag2)
				{
					NativeMethods.AttachThreadInput(currentThreadId, windowThreadProcessId, false);
				}
				if (flag)
				{
					NativeMethods.AttachThreadInput(currentThreadId, num, false);
				}
			}
		}

		public static void MinimizeWindow(IntPtr hWnd)
		{
			if (NativeMethods.IsWindow(hWnd))
			{
				NativeMethods.ShowWindowAsync(hWnd, 6);
			}
		}

		public static bool CloseWindow(IntPtr hWnd, out bool accessDenied)
		{
			accessDenied = false;
			if (!NativeMethods.IsWindow(hWnd))
			{
				return true;
			}
			bool flag = NativeMethods.PostMessage(hWnd, 16, IntPtr.Zero, IntPtr.Zero);
			if (!flag)
			{
				int lastWin32Error = Marshal.GetLastWin32Error();
				if (lastWin32Error == 5)
				{
					accessDenied = true;
				}
			}
			return flag;
		}

		public static bool IsRunningAsAdmin()
		{
			try
			{
				using (WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent())
				{
					WindowsPrincipal windowsPrincipal = new WindowsPrincipal(ntIdentity);
					return windowsPrincipal.IsInRole(WindowsBuiltInRole.Administrator);
				}
			}
			catch
			{
				return false;
			}
		}

		public void Dispose()
		{
			foreach (KeyValuePair<IntPtr, Bitmap> item in _iconCache)
			{
				if (item.Value != null)
				{
					item.Value.Dispose();
				}
			}
			_iconCache.Clear();
			foreach (KeyValuePair<uint, Bitmap> item2 in _pidIconCache)
			{
				if (item2.Value != null)
				{
					item2.Value.Dispose();
				}
			}
			_pidIconCache.Clear();
		}
	}
}
