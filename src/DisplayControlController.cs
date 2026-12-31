using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal sealed class DisplayMonitorState
	{
		public int Index;

		public string DeviceName = "";

		public string FriendlyName = "";

		public Rectangle Bounds;

		public bool IsPrimary;

		// Hardware DDC/CI
		public IntPtr PhysicalMonitorHandle = IntPtr.Zero;

		public bool SupportsDdcBrightness;

		public uint DdcBrightMin;

		public uint DdcBrightMax = 100u;

		public bool SupportsDdcContrast;

		public uint DdcContrastMin;

		public uint DdcContrastMax = 100u;

		// Laptop WMI internal panel brightness
		public bool SupportsWmiBrightness;

		public string WmiInstanceName = "";

		// Initial hardware values captured on discovery (for Reset)
		public int InitialHwBrightness = 80;

		public int InitialHwContrast = 50;

		// Live hardware values (0..100)
		public int HwBrightness = 80;

		public int HwContrast = 50;

		// Live software values
		public int SwBrightness = 100; // 10..100

		public int SwContrast = 100; // 30..170

		// Live GPU color temp & gamma
		public int ColorTempK = 6500; // 3200..8500

		public float Gamma = 1.0f; // 0.60..1.80

		// Pending hardware writes (coalesced by worker thread)
		public int DesiredHwBrightness = -1;

		public int DesiredHwContrast = -1;

		public int LastAppliedHwBrightness = -1;

		public int LastAppliedHwContrast = -1;

		// Original GPU Gamma Ramp captured before any modification
		public ushort[] OriginalGammaRamp;

		public bool GammaModified;

		public bool HasAnyDdc
		{
			get
			{
				return SupportsDdcBrightness || SupportsDdcContrast;
			}
		}

		public bool UseHwBrightness(bool preferDdc)
		{
			return SupportsWmiBrightness || (SupportsDdcBrightness && preferDdc);
		}

		public bool UseDdcContrast(bool preferDdc)
		{
			return SupportsDdcContrast && preferDdc;
		}
	}

	internal sealed class SoftwareDimmerOverlayForm : Form
	{
		private const int WS_EX_LAYERED = 0x80000;

		private const int WS_EX_TRANSPARENT = 0x20;

		private const int WS_EX_TOOLWINDOW = 0x80;

		private const int WS_EX_TOPMOST = 0x8;

		private const int WS_EX_NOACTIVATE = 0x08000000;

		protected override bool ShowWithoutActivation
		{
			get
			{
				return true;
			}
		}

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams cp = base.CreateParams;
				cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE;
				return cp;
			}
		}

		public SoftwareDimmerOverlayForm(Rectangle bounds)
		{
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			StartPosition = FormStartPosition.Manual;
			BackColor = Color.Black;
			Bounds = bounds;
			TopMost = true;
			Opacity = 0.0;
		}
	}

	internal static class DisplayControlController
	{
		public static bool ShowDisplayBtn = true;

		// Default false so desktop monitors (including OSD-locked sRGB/Eco/HDR displays) always have instant visible brightness & contrast.
		// Users with unlocked DDC/CI monitors can toggle to hardware DDC/CI with one click on the header mode pill.
		public static bool PreferHardwareDdc = false;

		private const int PanelModeValue = 11;

		public const int HitReset = 1501;

		public const int HitRefresh = 1502;

		public const int HitMonitorSwitch = 1503;

		public const int HitModeToggle = 1504;

		public const int HitDdcHelp = 1505;

		public const int HitSwitchToSoftFromHelp = 1506;

		public const int HitPresetBase = 1510; // 1510..1516

		public const int HitSliderBrightness = 1520;

		public const int HitSliderContrast = 1521;

		public const int HitSliderColorTemp = 1522;

		public const int HitSliderGamma = 1523;

		private const int MinSwBrightness = 10;

		private const int MinSwContrast = 30;

		private const int MaxSwContrast = 170;

		private const int MinColorTempK = 3200;

		private const int DefaultColorTempK = 6500;

		private const int MaxColorTempK = 8500;

		private const float MinGamma = 0.60f;

		private const float DefaultGamma = 1.00f;

		private const float MaxGamma = 1.80f;

		private static readonly string[] PresetNames = new string[7] { "标准", "护眼", "夜间", "阅读", "影院", "游戏", "风景" };

		private static bool _showDdcHelpCard = false;

		private static readonly object _syncLock = new object();

		private static readonly List<DisplayMonitorState> _monitors = new List<DisplayMonitorState>();

		private static readonly Dictionary<string, SoftwareDimmerOverlayForm> _dimOverlays = new Dictionary<string, SoftwareDimmerOverlayForm>(StringComparer.OrdinalIgnoreCase);

		private static int _selectedMonitorIdx = -1; // -1 = all monitors, >= 0 = specific monitor

		private static bool _initialized;

		private static bool _refreshing;

		private static int _activePresetIdx = -1;

		private static Form _lastOwner;

		// UI hit rects
		private static RectangleF _btnResetRect = RectangleF.Empty;

		private static RectangleF _btnRefreshRect = RectangleF.Empty;

		private static RectangleF _btnMonitorRect = RectangleF.Empty;

		private static RectangleF _btnModeRect = RectangleF.Empty;

		private static RectangleF _btnDdcHelpRect = RectangleF.Empty;

		private static RectangleF _btnSwitchSoftRect = RectangleF.Empty;

		private static readonly RectangleF[] _presetRects = new RectangleF[7];

		private static readonly RectangleF[] _sliderRowRects = new RectangleF[4];

		private static readonly RectangleF[] _sliderTrackRects = new RectangleF[4];

		private static float _lastScale = 1f;

		// Drag state
		private static int _dragSliderIdx = -1; // 0=bright, 1=contrast, 2=temp, 3=gamma

		private static Form _dragOwner;

		private static long _lastGammaApplyTicks;

		// Background hardware write worker
		private static Thread _hwWorkerThread;

		private static AutoResetEvent _hwWorkerSignal;

		private static volatile bool _hwWorkerStop;

		// Reflection hooks into FloatingPillForm
		private static FieldInfo _panelModeField;

		private static Type _panelModeType;

		private static MethodInfo _renderLayeredMethod;

		public static bool IsDragging
		{
			get
			{
				return _dragSliderIdx >= 0;
			}
		}

		public static bool HasActiveAdjustment
		{
			get
			{
				lock (_syncLock)
				{
					for (int i = 0; i < _monitors.Count; i++)
					{
						DisplayMonitorState m = _monitors[i];
						if (m.ColorTempK != DefaultColorTempK || Math.Abs(m.Gamma - DefaultGamma) >= 0.015f)
						{
							return true;
						}
						if (!m.UseHwBrightness(PreferHardwareDdc) && m.SwBrightness < 100)
						{
							return true;
						}
						if (!m.UseDdcContrast(PreferHardwareDdc) && m.SwContrast != 100)
						{
							return true;
						}
					}
				}
				return false;
			}
		}

		#region Win32 Display Interop

		private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

		[StructLayout(LayoutKind.Sequential)]
		private struct RECT
		{
			public int Left;

			public int Top;

			public int Right;

			public int Bottom;
		}

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct MONITORINFOEX
		{
			public int cbSize;

			public RECT rcMonitor;

			public RECT rcWork;

			public uint dwFlags;

			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
			public string szDevice;
		}

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct PHYSICAL_MONITOR
		{
			public IntPtr hPhysicalMonitor;

			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
			public string szPhysicalMonitorDescription;
		}

		[DllImport("user32.dll")]
		private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

		[DllImport("user32.dll", SetLastError = true)]
		private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

		[DllImport("dxva2.dll", SetLastError = true)]
		private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

		[DllImport("dxva2.dll", SetLastError = true)]
		private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

		[DllImport("dxva2.dll", SetLastError = true)]
		private static extern bool DestroyPhysicalMonitor(IntPtr hMonitor);

		[DllImport("dxva2.dll", SetLastError = true)]
		private static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

		[DllImport("dxva2.dll", SetLastError = true)]
		private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

		[DllImport("dxva2.dll", SetLastError = true)]
		private static extern bool GetMonitorContrast(IntPtr hMonitor, out uint pdwMinimumContrast, out uint pdwCurrentContrast, out uint pdwMaximumContrast);

		[DllImport("dxva2.dll", SetLastError = true)]
		private static extern bool SetMonitorContrast(IntPtr hMonitor, uint dwNewContrast);

		[DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
		private static extern IntPtr CreateDC(string lpszDriver, string lpszDevice, string lpszOutput, IntPtr lpInitData);

		[DllImport("gdi32.dll")]
		private static extern bool DeleteDC(IntPtr hdc);

		[DllImport("gdi32.dll")]
		private static extern bool GetDeviceGammaRamp(IntPtr hDC, ushort[] lpRamp);

		[DllImport("gdi32.dll")]
		private static extern bool SetDeviceGammaRamp(IntPtr hDC, ushort[] lpRamp);

		#endregion

		#region Settings & Panel Plumbing

		public static void LoadSettings(RegistryKey key)
		{
			if (key == null)
			{
				ShowDisplayBtn = true;
				PreferHardwareDdc = false;
				return;
			}
			try
			{
				ShowDisplayBtn = Convert.ToInt32(key.GetValue("ShowDisplayBtn", 1)) != 0;
				PreferHardwareDdc = Convert.ToInt32(key.GetValue("DisplayPreferDdc", 0)) != 0;
			}
			catch
			{
				ShowDisplayBtn = true;
				PreferHardwareDdc = false;
			}
		}

		public static void SaveSettings(RegistryKey key)
		{
			if (key == null)
			{
				return;
			}
			try
			{
				key.SetValue("ShowDisplayBtn", ShowDisplayBtn ? 1 : 0, RegistryValueKind.DWord);
				key.SetValue("DisplayPreferDdc", PreferHardwareDdc ? 1 : 0, RegistryValueKind.DWord);
			}
			catch
			{
			}
		}

		private static void EnsureReflection(Form owner)
		{
			if (owner != null)
			{
				_lastOwner = owner;
			}
			if (owner != null && _panelModeField == null)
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
				return Convert.ToInt32(_panelModeField.GetValue(owner)) == PanelModeValue;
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

		public static void ClosePanel(Form owner, Action<string> redrawCallback)
		{
			if (IsPanelOpen(owner))
			{
				_dragSliderIdx = -1;
				_dragOwner = null;
				SetPanelMode(owner, 0, redrawCallback);
			}
		}

		public static void SyncWithPanelState(Form owner)
		{
			if (owner != null)
			{
				_lastOwner = owner;
			}
			if (!IsPanelOpen(owner))
			{
				_dragSliderIdx = -1;
				_dragOwner = null;
			}
		}

		public static void ToggleFromHeaderButton(Form owner, Action<string> redrawCallback)
		{
			_lastOwner = owner;
			_dragSliderIdx = -1;
			_dragOwner = null;
			if (IsPanelOpen(owner))
			{
				SetPanelMode(owner, 0, redrawCallback);
				return;
			}
			SetPanelMode(owner, PanelModeValue, redrawCallback);
			if (!_initialized)
			{
				RefreshMonitorsAsync(owner, false);
			}
			else
			{
				SyncLiveHardwareAsync(owner);
			}
		}

		public static int GetLogicalPanelHeight(int cardW)
		{
			bool showHelp = false;
			if (PreferHardwareDdc && _showDdcHelpCard)
			{
				lock (_syncLock)
				{
					DisplayMonitorState rep = GetDisplayRepresentativeLocked();
					showHelp = rep != null && rep.HasAnyDdc && !rep.SupportsWmiBrightness;
				}
			}
			return showHelp ? 296 : 248;
		}

		#endregion

		#region Monitor Discovery & Hardware Worker

		private static void EnsureHwWorkerStarted()
		{
			lock (_syncLock)
			{
				if (_hwWorkerThread != null && _hwWorkerThread.IsAlive)
				{
					return;
				}
				_hwWorkerStop = false;
				if (_hwWorkerSignal == null)
				{
					_hwWorkerSignal = new AutoResetEvent(false);
				}
				_hwWorkerThread = new Thread(HwWorkerLoop);
				_hwWorkerThread.IsBackground = true;
				_hwWorkerThread.Name = "DisplayControlHwWorker";
				_hwWorkerThread.Start();
			}
		}

		private static void HwWorkerLoop()
		{
			while (!_hwWorkerStop)
			{
				try
				{
					_hwWorkerSignal.WaitOne(500);
				}
				catch
				{
					break;
				}
				if (_hwWorkerStop)
				{
					break;
				}

				bool didAnyWork = true;
				while (didAnyWork && !_hwWorkerStop)
				{
					didAnyWork = false;
					List<DisplayMonitorState> snapshot;
					lock (_syncLock)
					{
						snapshot = new List<DisplayMonitorState>(_monitors);
					}
					for (int i = 0; i < snapshot.Count; i++)
					{
						if (_hwWorkerStop)
						{
							break;
						}
						DisplayMonitorState m = snapshot[i];
						int targetB = -1;
						int targetC = -1;
						IntPtr hPhys = IntPtr.Zero;
						bool ddcB = false;
						bool ddcC = false;
						bool wmiB = false;
						string wmiName = "";
						uint bMin = 0u, bMax = 100u, cMin = 0u, cMax = 100u;

						lock (_syncLock)
						{
							if (m.DesiredHwBrightness >= 0 && m.DesiredHwBrightness != m.LastAppliedHwBrightness)
							{
								targetB = m.DesiredHwBrightness;
							}
							if (m.DesiredHwContrast >= 0 && m.DesiredHwContrast != m.LastAppliedHwContrast)
							{
								targetC = m.DesiredHwContrast;
							}
							hPhys = m.PhysicalMonitorHandle;
							ddcB = m.SupportsDdcBrightness;
							ddcC = m.SupportsDdcContrast;
							wmiB = m.SupportsWmiBrightness;
							wmiName = m.WmiInstanceName;
							bMin = m.DdcBrightMin;
							bMax = m.DdcBrightMax;
							cMin = m.DdcContrastMin;
							cMax = m.DdcContrastMax;
						}

						if (targetB >= 0)
						{
							didAnyWork = true;
							if (wmiB)
							{
								SetWmiBrightness(wmiName, targetB);
							}
							else if (ddcB && hPhys != IntPtr.Zero)
							{
								uint rawVal = PercentToRange(targetB, bMin, bMax);
								try
								{
									SetMonitorBrightness(hPhys, rawVal);
								}
								catch
								{
								}
							}
							lock (_syncLock)
							{
								m.LastAppliedHwBrightness = targetB;
							}
						}

						if (targetC >= 0)
						{
							didAnyWork = true;
							if (ddcC && hPhys != IntPtr.Zero)
							{
								uint rawVal = PercentToRange(targetC, cMin, cMax);
								try
								{
									SetMonitorContrast(hPhys, rawVal);
								}
								catch
								{
								}
							}
							lock (_syncLock)
							{
								m.LastAppliedHwContrast = targetC;
							}
						}
					}

					if (didAnyWork && !_hwWorkerStop)
					{
						Thread.Sleep(28);
					}
				}
			}
		}

		private static uint PercentToRange(int pct, uint min, uint max)
		{
			if (max <= min)
			{
				return min;
			}
			int clamped = Math.Max(0, Math.Min(100, pct));
			double val = min + (max - min) * (clamped / 100.0);
			return (uint)Math.Max(min, Math.Min(max, Math.Round(val)));
		}

		private static int RangeToPercent(uint cur, uint min, uint max)
		{
			if (max <= min)
			{
				return 50;
			}
			double pct = (cur - (double)min) / (max - (double)min) * 100.0;
			return Math.Max(0, Math.Min(100, (int)Math.Round(pct)));
		}

		private static void QueryWmiBrightnessInfo(out bool available, out int currentBrightness, out string instanceName)
		{
			available = false;
			currentBrightness = 80;
			instanceName = "";
			try
			{
				ManagementScope scope = new ManagementScope("\\\\.\\root\\wmi");
				ObjectQuery query = new ObjectQuery("SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness");
				using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
				using (ManagementObjectCollection results = searcher.Get())
				{
					foreach (ManagementObject obj in results)
					{
						try
						{
							object cb = obj["CurrentBrightness"];
							object inst = obj["InstanceName"];
							if (cb != null)
							{
								currentBrightness = Math.Max(0, Math.Min(100, Convert.ToInt32(cb)));
								instanceName = (inst != null) ? inst.ToString() : "";
								available = true;
								break;
							}
						}
						finally
						{
							obj.Dispose();
						}
					}
				}
			}
			catch
			{
				available = false;
			}
		}

		private static bool SetWmiBrightness(string instanceName, int brightnessPercent)
		{
			try
			{
				byte level = (byte)Math.Max(0, Math.Min(100, brightnessPercent));
				ManagementScope scope = new ManagementScope("\\\\.\\root\\wmi");
				ObjectQuery query = new ObjectQuery("SELECT * FROM WmiMonitorBrightnessMethods");
				using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
				using (ManagementObjectCollection results = searcher.Get())
				{
					foreach (ManagementObject obj in results)
					{
						try
						{
							string name = (obj["InstanceName"] != null) ? obj["InstanceName"].ToString() : "";
							if (string.IsNullOrEmpty(instanceName) || string.Equals(name, instanceName, StringComparison.OrdinalIgnoreCase))
							{
								obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, level });
								return true;
							}
						}
						finally
						{
							obj.Dispose();
						}
					}
				}
			}
			catch
			{
			}
			return false;
		}

		private static void RefreshMonitorsAsync(Form owner, bool showToast)
		{
			lock (_syncLock)
			{
				if (_refreshing)
				{
					return;
				}
				_refreshing = true;
			}
			EnsureHwWorkerStarted();
			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					DiscoverMonitorsInternal();
				}
				finally
				{
					lock (_syncLock)
					{
						_initialized = true;
						_refreshing = false;
					}
					SafeInvokeUI(owner, delegate
					{
						if (showToast)
						{
							int count;
							lock (_syncLock)
							{
								count = _monitors.Count;
							}
							DesktopTools.ShowToast("已刷新显示器信息（共 " + count + " 台）", Color.FromArgb(245, 158, 11));
						}
						TriggerRepaint(owner);
					});
				}
			});
		}

		private static void SyncLiveHardwareAsync(Form owner)
		{
			ThreadPool.QueueUserWorkItem(delegate
			{
				bool changed = false;
				List<DisplayMonitorState> snapshot;
				lock (_syncLock)
				{
					snapshot = new List<DisplayMonitorState>(_monitors);
				}
				for (int i = 0; i < snapshot.Count; i++)
				{
					DisplayMonitorState m = snapshot[i];
					if (m.SupportsWmiBrightness)
					{
						bool wAvail;
						int wCur;
						string wInst;
						QueryWmiBrightnessInfo(out wAvail, out wCur, out wInst);
						if (wAvail)
						{
							lock (_syncLock)
							{
								if (m.HwBrightness != wCur)
								{
									m.HwBrightness = wCur;
									m.LastAppliedHwBrightness = wCur;
									changed = true;
								}
							}
						}
					}
					else if (m.SupportsDdcBrightness && m.PhysicalMonitorHandle != IntPtr.Zero)
					{
						uint bMin, bCur, bMax;
						if (GetMonitorBrightness(m.PhysicalMonitorHandle, out bMin, out bCur, out bMax))
						{
							int pct = RangeToPercent(bCur, bMin, bMax);
							lock (_syncLock)
							{
								if (m.HwBrightness != pct)
								{
									m.HwBrightness = pct;
									m.LastAppliedHwBrightness = pct;
									changed = true;
								}
							}
						}
					}
					if (m.SupportsDdcContrast && m.PhysicalMonitorHandle != IntPtr.Zero)
					{
						uint cMin, cCur, cMax;
						if (GetMonitorContrast(m.PhysicalMonitorHandle, out cMin, out cCur, out cMax))
						{
							int pct = RangeToPercent(cCur, cMin, cMax);
							lock (_syncLock)
							{
								if (m.HwContrast != pct)
								{
									m.HwContrast = pct;
									m.LastAppliedHwContrast = pct;
									changed = true;
								}
							}
						}
					}
				}
				if (changed)
				{
					SafeInvokeUI(owner, delegate
					{
						TriggerRepaint(owner);
					});
				}
			});
		}

		private static void DiscoverMonitorsInternal()
		{
			Dictionary<string, DisplayMonitorState> prevByDev = new Dictionary<string, DisplayMonitorState>(StringComparer.OrdinalIgnoreCase);
			List<IntPtr> oldHandles = new List<IntPtr>();
			lock (_syncLock)
			{
				for (int i = 0; i < _monitors.Count; i++)
				{
					DisplayMonitorState old = _monitors[i];
					if (!string.IsNullOrEmpty(old.DeviceName) && !prevByDev.ContainsKey(old.DeviceName))
					{
						prevByDev[old.DeviceName] = old;
					}
					if (old.PhysicalMonitorHandle != IntPtr.Zero)
					{
						oldHandles.Add(old.PhysicalMonitorHandle);
						old.PhysicalMonitorHandle = IntPtr.Zero;
					}
				}
			}

			for (int i = 0; i < oldHandles.Count; i++)
			{
				try
				{
					DestroyPhysicalMonitor(oldHandles[i]);
				}
				catch
				{
				}
			}

			bool wmiAvail;
			int wmiCur;
			string wmiInst;
			QueryWmiBrightnessInfo(out wmiAvail, out wmiCur, out wmiInst);
			bool wmiAssigned = false;

			List<DisplayMonitorState> discovered = new List<DisplayMonitorState>();
			int idx = 0;

			EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData)
			{
				MONITORINFOEX mi = new MONITORINFOEX();
				mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
				string devName = "\\\\.\\DISPLAY" + (idx + 1);
				bool isPrimary = idx == 0;
				Rectangle bounds = new Rectangle(lprcMonitor.Left, lprcMonitor.Top, lprcMonitor.Right - lprcMonitor.Left, lprcMonitor.Bottom - lprcMonitor.Top);
				if (GetMonitorInfo(hMonitor, ref mi))
				{
					if (!string.IsNullOrEmpty(mi.szDevice))
					{
						devName = mi.szDevice;
					}
					isPrimary = (mi.dwFlags & 1u) != 0u;
					bounds = new Rectangle(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right - mi.rcMonitor.Left, mi.rcMonitor.Bottom - mi.rcMonitor.Top);
				}

				DisplayMonitorState m = new DisplayMonitorState();
				m.Index = idx;
				m.DeviceName = devName;
				m.IsPrimary = isPrimary;
				m.Bounds = bounds;
				m.FriendlyName = "显示器 " + (idx + 1);

				// Probe DDC/CI
				try
				{
					uint physCount;
					if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out physCount) && physCount > 0u)
					{
						PHYSICAL_MONITOR[] physArr = new PHYSICAL_MONITOR[physCount];
						if (GetPhysicalMonitorsFromHMONITOR(hMonitor, physCount, physArr))
						{
							IntPtr chosenHandle = physArr[0].hPhysicalMonitor;
							string desc = (physArr[0].szPhysicalMonitorDescription ?? "").Trim();
							if (!string.IsNullOrEmpty(desc) && !desc.Equals("Generic PnP Monitor", StringComparison.OrdinalIgnoreCase))
							{
								m.FriendlyName = desc;
							}

							for (int k = 1; k < physArr.Length; k++)
							{
								try
								{
									DestroyPhysicalMonitor(physArr[k].hPhysicalMonitor);
								}
								catch
								{
								}
							}

							m.PhysicalMonitorHandle = chosenHandle;

							uint bMin, bCur, bMax;
							if (GetMonitorBrightness(chosenHandle, out bMin, out bCur, out bMax) && bMax > bMin)
							{
								m.SupportsDdcBrightness = true;
								m.DdcBrightMin = bMin;
								m.DdcBrightMax = bMax;
								m.HwBrightness = RangeToPercent(bCur, bMin, bMax);
								m.InitialHwBrightness = m.HwBrightness;
								m.LastAppliedHwBrightness = m.HwBrightness;
							}

							uint cMin, cCur, cMax;
							if (GetMonitorContrast(chosenHandle, out cMin, out cCur, out cMax) && cMax > cMin)
							{
								m.SupportsDdcContrast = true;
								m.DdcContrastMin = cMin;
								m.DdcContrastMax = cMax;
								m.HwContrast = RangeToPercent(cCur, cMin, cMax);
								m.InitialHwContrast = m.HwContrast;
								m.LastAppliedHwContrast = m.HwContrast;
							}

							if (!m.SupportsDdcBrightness && !m.SupportsDdcContrast)
							{
								try
								{
									DestroyPhysicalMonitor(chosenHandle);
								}
								catch
								{
								}
								m.PhysicalMonitorHandle = IntPtr.Zero;
							}
						}
					}
				}
				catch
				{
				}

				// Check laptop internal WMI brightness
				if (!m.SupportsDdcBrightness && wmiAvail && !wmiAssigned)
				{
					m.SupportsWmiBrightness = true;
					m.WmiInstanceName = wmiInst;
					m.HwBrightness = wmiCur;
					m.InitialHwBrightness = wmiCur;
					m.LastAppliedHwBrightness = wmiCur;
					wmiAssigned = true;
				}

				// Preserve previously captured baseline if refreshing
				DisplayMonitorState prev;
				if (prevByDev.TryGetValue(devName, out prev))
				{
					m.OriginalGammaRamp = prev.OriginalGammaRamp;
					m.GammaModified = prev.GammaModified;
					m.SwBrightness = prev.SwBrightness;
					m.SwContrast = prev.SwContrast;
					m.ColorTempK = prev.ColorTempK;
					m.Gamma = prev.Gamma;
					m.InitialHwBrightness = prev.InitialHwBrightness;
					m.InitialHwContrast = prev.InitialHwContrast;
				}
				else
				{
					m.OriginalGammaRamp = ReadMonitorGammaRamp(devName);
				}

				discovered.Add(m);
				idx++;
				return true;
			}, IntPtr.Zero);

			if (discovered.Count == 0)
			{
				DisplayMonitorState fallback = new DisplayMonitorState();
				fallback.Index = 0;
				fallback.DeviceName = "DISPLAY";
				fallback.FriendlyName = "主显示器";
				fallback.IsPrimary = true;
				fallback.Bounds = Screen.PrimaryScreen.Bounds;
				fallback.OriginalGammaRamp = ReadMonitorGammaRamp("DISPLAY");
				discovered.Add(fallback);
			}

			lock (_syncLock)
			{
				_monitors.Clear();
				_monitors.AddRange(discovered);
				if (_selectedMonitorIdx >= _monitors.Count)
				{
					_selectedMonitorIdx = -1;
				}
			}
		}

		private static ushort[] ReadMonitorGammaRamp(string deviceName)
		{
			IntPtr hdc = IntPtr.Zero;
			try
			{
				hdc = (string.Equals(deviceName, "DISPLAY", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(deviceName))
					? CreateDC("DISPLAY", null, null, IntPtr.Zero)
					: CreateDC(null, deviceName, null, IntPtr.Zero);
				if (hdc == IntPtr.Zero)
				{
					return BuildIdentityRamp();
				}
				ushort[] ramp = new ushort[256 * 3];
				if (GetDeviceGammaRamp(hdc, ramp) && IsSaneGammaRamp(ramp))
				{
					return ramp;
				}
			}
			catch
			{
			}
			finally
			{
				if (hdc != IntPtr.Zero)
				{
					DeleteDC(hdc);
				}
			}
			return BuildIdentityRamp();
		}

		private static bool IsSaneGammaRamp(ushort[] ramp)
		{
			if (ramp == null || ramp.Length < 768)
			{
				return false;
			}
			return ramp[255] > 16384 && ramp[511] > 16384 && ramp[767] > 16384;
		}

		private static ushort[] BuildIdentityRamp()
		{
			ushort[] ramp = new ushort[256 * 3];
			for (int i = 0; i < 256; i++)
			{
				ushort v = (ushort)(i * 257);
				ramp[i] = v;
				ramp[256 + i] = v;
				ramp[512 + i] = v;
			}
			return ramp;
		}

		#endregion

		#region Applying Adjustments & Reset

		private static List<DisplayMonitorState> GetTargetMonitorsLocked()
		{
			List<DisplayMonitorState> list = new List<DisplayMonitorState>();
			if (_monitors.Count == 0)
			{
				return list;
			}
			if (_selectedMonitorIdx >= 0 && _selectedMonitorIdx < _monitors.Count)
			{
				list.Add(_monitors[_selectedMonitorIdx]);
			}
			else
			{
				list.AddRange(_monitors);
			}
			return list;
		}

		private static DisplayMonitorState GetDisplayRepresentativeLocked()
		{
			if (_monitors.Count == 0)
			{
				return null;
			}
			if (_selectedMonitorIdx >= 0 && _selectedMonitorIdx < _monitors.Count)
			{
				return _monitors[_selectedMonitorIdx];
			}
			for (int i = 0; i < _monitors.Count; i++)
			{
				if (_monitors[i].IsPrimary)
				{
					return _monitors[i];
				}
			}
			return _monitors[0];
		}

		private static void ApplyTargetChanges(bool applyBrightness, bool applyContrast, bool applyGamma, bool forceGammaImmediate)
		{
			List<DisplayMonitorState> targets;
			bool needHwSignal = false;
			lock (_syncLock)
			{
				targets = GetTargetMonitorsLocked();
				for (int i = 0; i < targets.Count; i++)
				{
					DisplayMonitorState m = targets[i];
					if (applyBrightness && m.UseHwBrightness(PreferHardwareDdc))
					{
						m.DesiredHwBrightness = m.HwBrightness;
						needHwSignal = true;
					}
					if (applyContrast && m.UseDdcContrast(PreferHardwareDdc))
					{
						m.DesiredHwContrast = m.HwContrast;
						needHwSignal = true;
					}
				}
			}

			if (needHwSignal)
			{
				EnsureHwWorkerStarted();
				try
				{
					if (_hwWorkerSignal != null)
					{
						_hwWorkerSignal.Set();
					}
				}
				catch
				{
				}
			}

			if (applyGamma || applyBrightness || applyContrast)
			{
				long now = Stopwatch.GetTimestamp();
				double elapsedMs = (double)(now - _lastGammaApplyTicks) * 1000.0 / (double)Stopwatch.Frequency;
				if (forceGammaImmediate || elapsedMs >= 16.0)
				{
					_lastGammaApplyTicks = now;
					for (int i = 0; i < targets.Count; i++)
					{
						ApplySoftwareGammaAndDimmer(targets[i]);
					}
				}
			}
		}

		private static void ApplySoftwareGammaAndDimmer(DisplayMonitorState m)
		{
			if (m == null)
			{
				return;
			}
			bool useSwBright = !m.UseHwBrightness(PreferHardwareDdc);
			bool useSwContrast = !m.UseDdcContrast(PreferHardwareDdc);

			int swBright = useSwBright ? m.SwBrightness : 100;
			int swContrast = useSwContrast ? m.SwContrast : 100;
			int tempK = m.ColorTempK;
			float gamma = m.Gamma;

			bool isNeutral = swBright >= 100
				&& swContrast == 100
				&& tempK == DefaultColorTempK
				&& Math.Abs(gamma - DefaultGamma) < 0.008f;

			if (isNeutral)
			{
				UpdateSoftwareDimmerOverlay(m, 0.0);
				if (m.GammaModified)
				{
					ushort[] orig = (m.OriginalGammaRamp != null && m.OriginalGammaRamp.Length == 768)
						? m.OriginalGammaRamp
						: BuildIdentityRamp();
					WriteMonitorGammaRamp(m.DeviceName, orig);
					m.GammaModified = false;
				}
				return;
			}

			double rMult, gMult, bMult;
			ComputeColorTempMultipliers(tempK, out rMult, out gMult, out bMult);
			ushort[] baseRamp = (m.OriginalGammaRamp != null && m.OriginalGammaRamp.Length == 768)
				? m.OriginalGammaRamp
				: BuildIdentityRamp();

			// Dynamically split software brightness between GPU Gamma and click-through Dimmer Overlay
			// so Color Temperature NEVER clips or washes out against Windows GDI's ±32768 gamma floor!
			double minBase = Math.Min(baseRamp[255], Math.Min(baseRamp[511], baseRamp[767])) / 65535.0;
			if (minBase < 0.5) minBase = 0.5;
			double minColorMult = Math.Min(rMult, Math.Min(gMult, bMult));
			double safeGdiFloor = 0.535;
			double minGammaBrightScale = Math.Min(1.0, safeGdiFloor / Math.Max(0.25, minBase * minColorMult));

			double targetBright = Math.Max(0.10, Math.Min(1.0, swBright / 100.0));
			double swBrightGammaScale;
			double overlayOpacity;

			if (!useSwBright || targetBright >= 0.999)
			{
				swBrightGammaScale = 1.0;
				overlayOpacity = 0.0;
			}
			else if (targetBright >= minGammaBrightScale)
			{
				swBrightGammaScale = targetBright;
				overlayOpacity = 0.0;
			}
			else
			{
				swBrightGammaScale = minGammaBrightScale;
				double ratio = targetBright / Math.Max(0.1, minGammaBrightScale);
				overlayOpacity = Math.Max(0.0, Math.Min(0.78, 1.0 - ratio));
			}

			UpdateSoftwareDimmerOverlay(m, overlayOpacity);

			double cFactor = useSwContrast ? (swContrast / 100.0) : 1.0;
			double invGamma = 1.0 / Math.Max(0.5, Math.Min(2.0, (double)gamma));

			ushort[] ramp = BuildAdjustedRamp(baseRamp, rMult * swBrightGammaScale, gMult * swBrightGammaScale, bMult * swBrightGammaScale, invGamma, cFactor, 31200);
			if (!WriteMonitorGammaRamp(m.DeviceName, ramp))
			{
				ramp = BuildAdjustedRamp(baseRamp, rMult * swBrightGammaScale, gMult * swBrightGammaScale, bMult * swBrightGammaScale, invGamma, cFactor, 26500);
				WriteMonitorGammaRamp(m.DeviceName, ramp);
			}
			m.GammaModified = true;
		}

		private static ushort[] BuildAdjustedRamp(ushort[] baseRamp, double rScale, double gScale, double bScale, double invGamma, double contrastFactor, int maxGdiDeviation)
		{
			ushort[] ramp = new ushort[256 * 3];
			double[] scales = new double[3] { rScale, gScale, bScale };

			for (int c = 0; c < 3; c++)
			{
				int offset = c * 256;
				double sc = scales[c];
				int prev = 0;
				for (int i = 0; i < 256; i++)
				{
					double norm = baseRamp[offset + i] / 65535.0;
					double v = (Math.Abs(invGamma - 1.0) > 0.004) ? Math.Pow(norm, invGamma) : norm;
					if (Math.Abs(contrastFactor - 1.0) > 0.004)
					{
						v = (v - 0.5) * contrastFactor + 0.5;
						if (v < 0.0) v = 0.0;
						if (v > 1.0) v = 1.0;
					}
					v *= sc;
					if (v < 0.0) v = 0.0;
					if (v > 1.0) v = 1.0;

					int raw = (int)Math.Round(v * 65535.0);
					int linear = i * 256;
					int minSafe = Math.Max(0, linear - maxGdiDeviation);
					int maxSafe = Math.Min(65535, linear + maxGdiDeviation);
					if (raw < minSafe) raw = minSafe;
					if (raw > maxSafe) raw = maxSafe;
					if (i > 0 && raw < prev) raw = prev;
					prev = raw;
					ramp[offset + i] = (ushort)raw;
				}
			}
			return ramp;
		}

		private static void ComputeColorTempMultipliers(int kelvin, out double r, out double g, out double b)
		{
			if (kelvin == DefaultColorTempK)
			{
				r = 1.0;
				g = 1.0;
				b = 1.0;
				return;
			}
			if (kelvin < DefaultColorTempK)
			{
				double t = (DefaultColorTempK - kelvin) / (double)(DefaultColorTempK - MinColorTempK);
				if (t < 0.0) t = 0.0;
				if (t > 1.0) t = 1.0;
				r = 1.0;
				g = 1.0 - 0.27 * Math.Pow(t, 0.92);
				b = 1.0 - 0.48 * Math.Pow(t, 0.85);
			}
			else
			{
				double t = (kelvin - DefaultColorTempK) / (double)(MaxColorTempK - DefaultColorTempK);
				if (t < 0.0) t = 0.0;
				if (t > 1.0) t = 1.0;
				r = 1.0 - 0.14 * t;
				g = 1.0 - 0.06 * t;
				b = 1.0;
			}
		}

		private static bool WriteMonitorGammaRamp(string deviceName, ushort[] ramp)
		{
			IntPtr hdc = IntPtr.Zero;
			try
			{
				hdc = (string.Equals(deviceName, "DISPLAY", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(deviceName))
					? CreateDC("DISPLAY", null, null, IntPtr.Zero)
					: CreateDC(null, deviceName, null, IntPtr.Zero);
				if (hdc == IntPtr.Zero)
				{
					return false;
				}
				return SetDeviceGammaRamp(hdc, ramp);
			}
			catch
			{
				return false;
			}
			finally
			{
				if (hdc != IntPtr.Zero)
				{
					DeleteDC(hdc);
				}
			}
		}

		private static void UpdateSoftwareDimmerOverlay(DisplayMonitorState m, double opacity)
		{
			if (m == null || string.IsNullOrEmpty(m.DeviceName))
			{
				return;
			}
			try
			{
				SoftwareDimmerOverlayForm form;
				_dimOverlays.TryGetValue(m.DeviceName, out form);
				if (opacity <= 0.01)
				{
					if (form != null && !form.IsDisposed)
					{
						form.Hide();
					}
					return;
				}
				if (form == null || form.IsDisposed)
				{
					Rectangle b = m.Bounds.IsEmpty ? Screen.PrimaryScreen.Bounds : m.Bounds;
					form = new SoftwareDimmerOverlayForm(b);
					_dimOverlays[m.DeviceName] = form;
				}
				form.Opacity = opacity;
				if (!form.Visible)
				{
					form.Show();
				}
				// Place overlay directly behind the floating assistant so sliders and Reset stay bright & crisp
				if (_lastOwner != null && !_lastOwner.IsDisposed && _lastOwner.Visible && _lastOwner.TopMost)
				{
					SetWindowPos(form.Handle, _lastOwner.Handle, 0, 0, 0, 0, 0x0001u | 0x0002u | 0x0010u);
				}
			}
			catch
			{
			}
		}

		private static void ResetTargetMonitors(Form owner)
		{
			_activePresetIdx = -1;
			bool needHwSignal = false;
			lock (_syncLock)
			{
				List<DisplayMonitorState> targets = GetTargetMonitorsLocked();
				for (int i = 0; i < targets.Count; i++)
				{
					DisplayMonitorState m = targets[i];
					m.SwBrightness = 100;
					m.SwContrast = 100;
					m.ColorTempK = DefaultColorTempK;
					m.Gamma = DefaultGamma;

					if (m.SupportsWmiBrightness || m.SupportsDdcBrightness)
					{
						if (m.HwBrightness != m.InitialHwBrightness || m.LastAppliedHwBrightness != m.InitialHwBrightness)
						{
							m.HwBrightness = m.InitialHwBrightness;
							m.DesiredHwBrightness = m.InitialHwBrightness;
							needHwSignal = true;
						}
					}
					if (m.SupportsDdcContrast)
					{
						if (m.HwContrast != m.InitialHwContrast || m.LastAppliedHwContrast != m.InitialHwContrast)
						{
							m.HwContrast = m.InitialHwContrast;
							m.DesiredHwContrast = m.InitialHwContrast;
							needHwSignal = true;
						}
					}
				}
			}

			if (needHwSignal)
			{
				EnsureHwWorkerStarted();
				try
				{
					if (_hwWorkerSignal != null)
					{
						_hwWorkerSignal.Set();
					}
				}
				catch
				{
				}
			}

			ApplyTargetChanges(false, false, true, true);
			DesktopTools.ShowToast("已重置屏幕显示参数", Color.FromArgb(34, 197, 94));
			TriggerRepaint(owner);
		}

		private static void ApplyPreset(int presetIdx, Form owner)
		{
			_activePresetIdx = presetIdx;
			lock (_syncLock)
			{
				List<DisplayMonitorState> targets = GetTargetMonitorsLocked();
				for (int i = 0; i < targets.Count; i++)
				{
					DisplayMonitorState m = targets[i];
					bool hwB = m.UseHwBrightness(PreferHardwareDdc);
					bool hwC = m.UseDdcContrast(PreferHardwareDdc);
					switch (presetIdx)
					{
					case 0: // 标准
						if (hwB) m.HwBrightness = m.InitialHwBrightness; else m.SwBrightness = 100;
						if (hwC) m.HwContrast = m.InitialHwContrast; else m.SwContrast = 100;
						m.ColorTempK = DefaultColorTempK;
						m.Gamma = DefaultGamma;
						break;
					case 1: // 护眼
						if (hwB) m.HwBrightness = 65; else m.SwBrightness = 82;
						if (hwC) m.HwContrast = m.InitialHwContrast; else m.SwContrast = 95;
						m.ColorTempK = 4400;
						m.Gamma = 1.00f;
						break;
					case 2: // 夜间
						if (hwB) m.HwBrightness = 32; else m.SwBrightness = 48;
						if (hwC) m.HwContrast = Math.Max(30, m.InitialHwContrast - 5); else m.SwContrast = 88;
						m.ColorTempK = 3400;
						m.Gamma = 0.94f;
						break;
					case 3: // 阅读
						if (hwB) m.HwBrightness = 58; else m.SwBrightness = 76;
						if (hwC) m.HwContrast = Math.Max(30, m.InitialHwContrast - 6); else m.SwContrast = 90;
						m.ColorTempK = 4800;
						m.Gamma = 0.98f;
						break;
					case 4: // 影院
						if (hwB) m.HwBrightness = 88; else m.SwBrightness = 96;
						if (hwC) m.HwContrast = Math.Min(100, m.InitialHwContrast + 12); else m.SwContrast = 122;
						m.ColorTempK = 6200;
						m.Gamma = 1.08f;
						break;
					case 5: // 游戏
						if (hwB) m.HwBrightness = 95; else m.SwBrightness = 100;
						if (hwC) m.HwContrast = Math.Min(100, m.InitialHwContrast + 8); else m.SwContrast = 115;
						m.ColorTempK = 7000;
						m.Gamma = 1.28f;
						break;
					case 6: // 风景
						if (hwB) m.HwBrightness = 96; else m.SwBrightness = 100;
						if (hwC) m.HwContrast = Math.Min(100, m.InitialHwContrast + 15); else m.SwContrast = 128;
						m.ColorTempK = 7400;
						m.Gamma = 1.04f;
						break;
					}
				}
			}
			ApplyTargetChanges(true, true, true, true);
			if (presetIdx >= 0 && presetIdx < PresetNames.Length)
			{
				DesktopTools.ShowToast("已切换至「" + PresetNames[presetIdx] + "」显示模式", Color.FromArgb(245, 158, 11));
			}
			TriggerRepaint(owner);
		}

		private static bool IsTargetModifiedLocked()
		{
			List<DisplayMonitorState> targets = GetTargetMonitorsLocked();
			for (int i = 0; i < targets.Count; i++)
			{
				DisplayMonitorState m = targets[i];
				bool hwB = m.UseHwBrightness(PreferHardwareDdc);
				bool hwC = m.UseDdcContrast(PreferHardwareDdc);
				if (hwB ? (m.HwBrightness != m.InitialHwBrightness) : (m.SwBrightness < 100))
				{
					return true;
				}
				if (hwC ? (m.HwContrast != m.InitialHwContrast) : (m.SwContrast != 100))
				{
					return true;
				}
				if (m.ColorTempK != DefaultColorTempK || Math.Abs(m.Gamma - DefaultGamma) >= 0.015f)
				{
					return true;
				}
			}
			return false;
		}

		private static void SafeInvokeUI(Form owner, Action action)
		{
			if (owner == null || owner.IsDisposed || action == null)
			{
				return;
			}
			try
			{
				if (owner.InvokeRequired)
				{
					owner.BeginInvoke(action);
				}
				else
				{
					action();
				}
			}
			catch
			{
			}
		}

		#endregion

		#region Hit Testing, Dragging & Mouse Wheel

		public static int HitTestPanel(Form owner, Point pt)
		{
			if (!IsPanelOpen(owner))
			{
				return 0;
			}
			PointF p = new PointF(pt.X, pt.Y);
			if (!_btnResetRect.IsEmpty && _btnResetRect.Contains(p))
			{
				return HitReset;
			}
			if (!_btnRefreshRect.IsEmpty && _btnRefreshRect.Contains(p))
			{
				return HitRefresh;
			}
			if (!_btnModeRect.IsEmpty && _btnModeRect.Contains(p))
			{
				return HitModeToggle;
			}
			if (!_btnDdcHelpRect.IsEmpty && _btnDdcHelpRect.Contains(p))
			{
				return HitDdcHelp;
			}
			if (!_btnSwitchSoftRect.IsEmpty && _btnSwitchSoftRect.Contains(p))
			{
				return HitSwitchToSoftFromHelp;
			}
			if (!_btnMonitorRect.IsEmpty && _btnMonitorRect.Contains(p))
			{
				return HitMonitorSwitch;
			}
			for (int i = 0; i < PresetNames.Length; i++)
			{
				if (!_presetRects[i].IsEmpty && _presetRects[i].Contains(p))
				{
					return HitPresetBase + i;
				}
			}
			float hitPad = 4f * _lastScale;
			for (int j = 0; j < 4; j++)
			{
				if (!_sliderTrackRects[j].IsEmpty && RectangleF.Inflate(_sliderTrackRects[j], hitPad, 7f * _lastScale).Contains(p))
				{
					return HitSliderBrightness + j;
				}
				if (!_sliderRowRects[j].IsEmpty && _sliderRowRects[j].Contains(p))
				{
					return HitSliderBrightness + j;
				}
			}
			return 0;
		}

		public static bool TryBeginDrag(Form owner, int hitId, Point pt)
		{
			if (hitId < HitSliderBrightness || hitId > HitSliderGamma)
			{
				return false;
			}
			_lastOwner = owner;
			_dragSliderIdx = hitId - HitSliderBrightness;
			_dragOwner = owner;
			UpdateSliderFromPoint(_dragSliderIdx, pt, true);
			TriggerRepaint(owner);
			return true;
		}

		public static bool HandleDragMove(Point pt)
		{
			if (_dragSliderIdx < 0)
			{
				return false;
			}
			if ((Control.MouseButtons & MouseButtons.Left) == 0)
			{
				EndDrag();
				return false;
			}
			UpdateSliderFromPoint(_dragSliderIdx, pt, false);
			TriggerRepaint(_dragOwner);
			return true;
		}

		public static void EndDrag()
		{
			if (_dragSliderIdx >= 0)
			{
				int finished = _dragSliderIdx;
				_dragSliderIdx = -1;
				Form owner = _dragOwner;
				_dragOwner = null;
				ApplyTargetChanges(finished == 0, finished == 1, true, true);
				TriggerRepaint(owner);
			}
		}

		private static void UpdateSliderFromPoint(int sliderIdx, Point pt, bool immediate)
		{
			if (sliderIdx < 0 || sliderIdx >= 4 || _sliderTrackRects[sliderIdx].IsEmpty)
			{
				return;
			}
			RectangleF track = _sliderTrackRects[sliderIdx];
			float ratio = (track.Width > 1f) ? ((pt.X - track.X) / track.Width) : 0f;
			if (ratio < 0f) ratio = 0f;
			if (ratio > 1f) ratio = 1f;

			_activePresetIdx = -1;
			bool changed = false;
			lock (_syncLock)
			{
				List<DisplayMonitorState> targets = GetTargetMonitorsLocked();
				for (int i = 0; i < targets.Count; i++)
				{
					DisplayMonitorState m = targets[i];
					switch (sliderIdx)
					{
					case 0: // Brightness
					{
						if (m.UseHwBrightness(PreferHardwareDdc))
						{
							int val = Math.Max(0, Math.Min(100, (int)Math.Round(ratio * 100f)));
							if (m.HwBrightness != val)
							{
								m.HwBrightness = val;
								changed = true;
							}
						}
						else
						{
							int val = (int)Math.Round(MinSwBrightness + ratio * (100 - MinSwBrightness));
							val = Math.Max(MinSwBrightness, Math.Min(100, val));
							if (m.SwBrightness != val)
							{
								m.SwBrightness = val;
								changed = true;
							}
						}
						break;
					}
					case 1: // Contrast
					{
						if (m.UseDdcContrast(PreferHardwareDdc))
						{
							int val = Math.Max(0, Math.Min(100, (int)Math.Round(ratio * 100f)));
							if (m.HwContrast != val)
							{
								m.HwContrast = val;
								changed = true;
							}
						}
						else
						{
							int val = (int)Math.Round(MinSwContrast + ratio * (MaxSwContrast - MinSwContrast));
							val = Math.Max(MinSwContrast, Math.Min(MaxSwContrast, val));
							if (Math.Abs(val - 100) <= 3)
							{
								val = 100;
							}
							if (m.SwContrast != val)
							{
								m.SwContrast = val;
								changed = true;
							}
						}
						break;
					}
					case 2: // Color Temp
					{
						int val = (int)Math.Round((MinColorTempK + ratio * (MaxColorTempK - MinColorTempK)) / 50.0) * 50;
						val = Math.Max(MinColorTempK, Math.Min(MaxColorTempK, val));
						if (Math.Abs(val - DefaultColorTempK) <= 120)
						{
							val = DefaultColorTempK;
						}
						if (m.ColorTempK != val)
						{
							m.ColorTempK = val;
							changed = true;
						}
						break;
					}
					case 3: // Gamma
					{
						float val = (float)Math.Round((MinGamma + ratio * (MaxGamma - MinGamma)) * 50.0) / 50f;
						val = Math.Max(MinGamma, Math.Min(MaxGamma, val));
						if (Math.Abs(val - DefaultGamma) <= 0.03f)
						{
							val = DefaultGamma;
						}
						if (Math.Abs(m.Gamma - val) >= 0.005f)
						{
							m.Gamma = val;
							changed = true;
						}
						break;
					}
					}
				}
			}

			if (changed)
			{
				ApplyTargetChanges(sliderIdx == 0, sliderIdx == 1, sliderIdx >= 2, immediate);
			}
		}

		public static bool HandleMouseWheel(int delta, int hoverId, Form owner)
		{
			if (!IsPanelOpen(owner))
			{
				return false;
			}
			_lastOwner = owner;
			int stepDir = (delta > 0) ? 1 : -1;
			int sliderIdx = 0;
			if (hoverId >= HitSliderBrightness && hoverId <= HitSliderGamma)
			{
				sliderIdx = hoverId - HitSliderBrightness;
			}

			_activePresetIdx = -1;
			bool changed = false;
			lock (_syncLock)
			{
				List<DisplayMonitorState> targets = GetTargetMonitorsLocked();
				for (int i = 0; i < targets.Count; i++)
				{
					DisplayMonitorState m = targets[i];
					switch (sliderIdx)
					{
					case 0:
					{
						if (m.UseHwBrightness(PreferHardwareDdc))
						{
							int next = Math.Max(0, Math.Min(100, m.HwBrightness + stepDir * 4));
							if (next != m.HwBrightness)
							{
								m.HwBrightness = next;
								changed = true;
							}
						}
						else
						{
							int next = Math.Max(MinSwBrightness, Math.Min(100, m.SwBrightness + stepDir * 4));
							if (next != m.SwBrightness)
							{
								m.SwBrightness = next;
								changed = true;
							}
						}
						break;
					}
					case 1:
					{
						if (m.UseDdcContrast(PreferHardwareDdc))
						{
							int next = Math.Max(0, Math.Min(100, m.HwContrast + stepDir * 4));
							if (next != m.HwContrast)
							{
								m.HwContrast = next;
								changed = true;
							}
						}
						else
						{
							int next = Math.Max(MinSwContrast, Math.Min(MaxSwContrast, m.SwContrast + stepDir * 5));
							if (Math.Abs(next - 100) <= 3)
							{
								next = 100;
							}
							if (next != m.SwContrast)
							{
								m.SwContrast = next;
								changed = true;
							}
						}
						break;
					}
					case 2:
					{
						int next = Math.Max(MinColorTempK, Math.Min(MaxColorTempK, m.ColorTempK + stepDir * 150));
						if (Math.Abs(next - DefaultColorTempK) < 100)
						{
							next = DefaultColorTempK;
						}
						if (next != m.ColorTempK)
						{
							m.ColorTempK = next;
							changed = true;
						}
						break;
					}
					case 3:
					{
						float next = (float)Math.Round(Math.Max(MinGamma, Math.Min(MaxGamma, m.Gamma + stepDir * 0.04f)) * 100f) / 100f;
						if (Math.Abs(next - DefaultGamma) < 0.025f)
						{
							next = DefaultGamma;
						}
						if (Math.Abs(next - m.Gamma) >= 0.005f)
						{
							m.Gamma = next;
							changed = true;
						}
						break;
					}
					}
				}
			}

			if (changed)
			{
				ApplyTargetChanges(sliderIdx == 0, sliderIdx == 1, sliderIdx >= 2, true);
				TriggerRepaint(owner);
			}
			return true;
		}

		public static void ExecutePanelButton(int id, Form owner, Action<string> redrawCallback)
		{
			_lastOwner = owner;
			if (id == HitReset)
			{
				ResetTargetMonitors(owner);
				return;
			}
			if (id == HitRefresh)
			{
				RefreshMonitorsAsync(owner, true);
				return;
			}
			if (id == HitModeToggle)
			{
				PreferHardwareDdc = !PreferHardwareDdc;
				_activePresetIdx = -1;
				if (!PreferHardwareDdc)
				{
					_showDdcHelpCard = false;
				}
				ApplyTargetChanges(false, false, true, true);
				if (PreferHardwareDdc)
				{
					SyncLiveHardwareAsync(owner);
					DesktopTools.ShowToast("已切换为硬件 DDC/CI 模式", Color.FromArgb(245, 158, 11));
				}
				else
				{
					DesktopTools.ShowToast("已切换为通用软调光（兼容所有显示器）", Color.FromArgb(56, 189, 248));
				}
				if (redrawCallback != null)
				{
					redrawCallback("extra");
				}
				else
				{
					TriggerRepaint(owner);
				}
				return;
			}
			if (id == HitDdcHelp)
			{
				_showDdcHelpCard = !_showDdcHelpCard;
				if (redrawCallback != null)
				{
					redrawCallback("redraw");
				}
				else
				{
					TriggerRepaint(owner);
				}
				return;
			}
			if (id == HitSwitchToSoftFromHelp)
			{
				PreferHardwareDdc = false;
				_activePresetIdx = -1;
				ApplyTargetChanges(false, false, true, true);
				DesktopTools.ShowToast("已切换为通用软调光（兼容所有显示器）", Color.FromArgb(56, 189, 248));
				if (redrawCallback != null)
				{
					redrawCallback("extra");
				}
				else
				{
					TriggerRepaint(owner);
				}
				return;
			}
			if (id == HitMonitorSwitch)
			{
				lock (_syncLock)
				{
					if (_monitors.Count > 1)
					{
						_selectedMonitorIdx++;
						if (_selectedMonitorIdx >= _monitors.Count)
						{
							_selectedMonitorIdx = -1;
						}
					}
				}
				TriggerRepaint(owner);
				return;
			}
			if (id >= HitPresetBase && id < HitPresetBase + PresetNames.Length)
			{
				ApplyPreset(id - HitPresetBase, owner);
			}
		}

		#endregion

		#region Drawing

		public static void DrawHeaderDisplayIcon(Graphics g, RectangleF r, Color color, bool hasFilterActive, float s)
		{
			float cx = r.X + r.Width * 0.5f;
			float cy = r.Y + r.Height * 0.5f;
			float coreR = 2.65f * s;
			float rayIn = 4.25f * s;
			float rayOut = 5.65f * s;
			using (Pen pen = new Pen(color, Math.Max(1.2f, 1.3f * s)))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				g.DrawEllipse(pen, cx - coreR, cy - coreR, coreR * 2f, coreR * 2f);
				for (int i = 0; i < 8; i++)
				{
					double rad = i * Math.PI / 4.0;
					float cos = (float)Math.Cos(rad);
					float sin = (float)Math.Sin(rad);
					g.DrawLine(pen, cx + cos * rayIn, cy + sin * rayIn, cx + cos * rayOut, cy + sin * rayOut);
				}
			}
			if (hasFilterActive)
			{
				float dotSz = 3.2f * s;
				using (SolidBrush b = new SolidBrush(Color.FromArgb(251, 191, 36)))
				{
					g.FillEllipse(b, r.Right - dotSz - 3.2f * s, r.Top + 3.2f * s, dotSz, dotSz);
				}
			}
		}

		public static void DrawPanel(Graphics g, RectangleF panelRect, bool isLight, Color divider, Color textPrimary, Color textSecondary, Color accent, Color accentBright, float scale, int hoverId)
		{
			if (g == null || panelRect.IsEmpty)
			{
				return;
			}
			float s = (scale > 0.1f) ? scale : 1f;
			_lastScale = s;

			_btnResetRect = RectangleF.Empty;
			_btnRefreshRect = RectangleF.Empty;
			_btnMonitorRect = RectangleF.Empty;
			_btnModeRect = RectangleF.Empty;
			_btnDdcHelpRect = RectangleF.Empty;
			_btnSwitchSoftRect = RectangleF.Empty;
			for (int i = 0; i < PresetNames.Length; i++)
			{
				_presetRects[i] = RectangleF.Empty;
			}
			for (int i = 0; i < 4; i++)
			{
				_sliderRowRects[i] = RectangleF.Empty;
				_sliderTrackRects[i] = RectangleF.Empty;
			}

			int monCount;
			bool isRefreshing;
			bool isModified;
			int selIdx;
			DisplayMonitorState rep = null;
			int curBright = 100;
			int curContrast = 100;
			int curTempK = DefaultColorTempK;
			float curGamma = DefaultGamma;
			bool useHwBright = false;
			bool useDdcContrast = false;
			bool hasAnyDdc = false;
			bool hasWmi = false;
			string monitorLabel = "主显示器";

			lock (_syncLock)
			{
				monCount = _monitors.Count;
				isRefreshing = _refreshing;
				selIdx = _selectedMonitorIdx;
				isModified = IsTargetModifiedLocked();
				rep = GetDisplayRepresentativeLocked();
				if (rep != null)
				{
					hasAnyDdc = rep.HasAnyDdc;
					hasWmi = rep.SupportsWmiBrightness;
					useHwBright = rep.UseHwBrightness(PreferHardwareDdc);
					useDdcContrast = rep.UseDdcContrast(PreferHardwareDdc);
					curBright = useHwBright ? rep.HwBrightness : rep.SwBrightness;
					curContrast = useDdcContrast ? rep.HwContrast : rep.SwContrast;
					curTempK = rep.ColorTempK;
					curGamma = rep.Gamma;
					monitorLabel = (monCount > 1 && selIdx < 0) ? ("全部显示器 (" + monCount + ")") : rep.FriendlyName;
				}
			}

			float padX = 10f * s;
			float padTop = 7f * s;
			float innerW = panelRect.Width - padX * 2f;
			float x = panelRect.X + padX;
			float y = panelRect.Y + padTop;
			float headerH = 22f * s;

			// Header right buttons: [刷新] [重置]
			float resetW = 46f * s;
			float refreshW = 42f * s;
			float btnGap = 5f * s;
			_btnResetRect = new RectangleF(x + innerW - resetW, y, resetW, headerH);
			_btnRefreshRect = new RectangleF(_btnResetRect.Left - btnGap - refreshW, y, refreshW, headerH);

			// Header left: status dot + title
			float dotSz = 6.5f * s;
			Color dotColor = isModified ? Color.FromArgb(245, 158, 11) : Color.FromArgb(34, 197, 94);
			g.FillEllipse(GdiCache.GetBrush(dotColor), x + 1f * s, y + (headerH - dotSz) * 0.5f, dotSz, dotSz);

			float titleLeft = x + dotSz + 6f * s;
			Font titleFont = GdiCache.GetFont("Microsoft YaHei UI", 11f * s, FontStyle.Bold);
			string titleText = "屏幕显示";
			float titleW = g.MeasureString(titleText, titleFont).Width + 2f * s;
			g.DrawString(titleText, titleFont, GdiCache.GetBrush(textPrimary), new RectangleF(titleLeft, y, titleW, headerH), GdiCache.SfLeftCenter);

			// Header chips: [软调光 ⇄ / 硬件DDC ⇄] and (if multi-monitor) [全部屏 ▾]
			float chipX = titleLeft + titleW + 4f * s;
			float chipRightLimit = _btnRefreshRect.Left - 5f * s;
			Font badgeFont = GdiCache.GetFont("Microsoft YaHei UI", 9.2f * s, FontStyle.Bold);

			if (chipRightLimit - chipX > 44f * s)
			{
				string modeText = isRefreshing
					? "检测中..."
					: (hasWmi ? "系统背光" : (hasAnyDdc ? (PreferHardwareDdc ? "硬件DDC ⇄" : "软调光 ⇄") : "软调光"));
				float modeW = Math.Min(chipRightLimit - chipX, g.MeasureString(modeText, badgeFont).Width + 10f * s);
				RectangleF modeRect = new RectangleF(chipX, y + 2.5f * s, modeW, headerH - 5f * s);
				if (hasAnyDdc && !isRefreshing)
				{
					_btnModeRect = modeRect;
				}
				bool hoverMode = !_btnModeRect.IsEmpty && hoverId == HitModeToggle;
				Color modeBg = hoverMode
					? Color.FromArgb(isLight ? 36 : 54, PreferHardwareDdc ? Color.FromArgb(245, 158, 11) : Color.FromArgb(56, 189, 248))
					: (isLight ? Color.FromArgb(14, 15, 23, 42) : Color.FromArgb(22, 255, 255, 255));
				Color modeBorder = hoverMode
					? (PreferHardwareDdc ? Color.FromArgb(245, 158, 11) : Color.FromArgb(56, 189, 248))
					: divider;
				Color modeFg = PreferHardwareDdc
					? (isLight ? Color.FromArgb(180, 83, 9) : Color.FromArgb(251, 191, 36))
					: (isLight ? Color.FromArgb(2, 132, 199) : Color.FromArgb(56, 189, 248));
				using (GraphicsPath mp = DesktopTools.CreateRoundedRect(modeRect, 5f * s))
				{
					g.FillPath(GdiCache.GetBrush(modeBg), mp);
					g.DrawPath(GdiCache.GetPen(modeBorder, 1f), mp);
				}
				g.DrawString(modeText, badgeFont, GdiCache.GetBrush(modeFg), modeRect, GdiCache.SfCenter);
				chipX = modeRect.Right + 4f * s;

				// Right next to [硬件DDC ⇄], show a clear clickable hint pill: [? 若无反应]
				if (PreferHardwareDdc && hasAnyDdc && !hasWmi && !isRefreshing && chipRightLimit - chipX > 22f * s)
				{
					float avail = chipRightLimit - chipX;
					string helpChipText = (avail >= 66f * s) ? "? 若无反应" : "?";
					float helpW = Math.Min(avail, g.MeasureString(helpChipText, badgeFont).Width + 9f * s);
					_btnDdcHelpRect = new RectangleF(chipX, y + 2.5f * s, helpW, headerH - 5f * s);
					bool hoverHelp = hoverId == HitDdcHelp;
					Color helpBg = _showDdcHelpCard
						? Color.FromArgb(hoverHelp ? 72 : 44, 245, 158, 11)
						: (hoverHelp
							? Color.FromArgb(isLight ? 30 : 48, 245, 158, 11)
							: (isLight ? Color.FromArgb(12, 245, 158, 11) : Color.FromArgb(20, 245, 158, 11)));
					Color helpBorder = (_showDdcHelpCard || hoverHelp)
						? Color.FromArgb(180, 245, 158, 11)
						: Color.FromArgb(95, 245, 158, 11);
					Color helpFg = isLight ? Color.FromArgb(180, 83, 9) : Color.FromArgb(253, 224, 71);
					using (GraphicsPath hp = DesktopTools.CreateRoundedRect(_btnDdcHelpRect, 5f * s))
					{
						g.FillPath(GdiCache.GetBrush(helpBg), hp);
						g.DrawPath(GdiCache.GetPen(helpBorder, 1f), hp);
					}
					g.DrawString(helpChipText, badgeFont, GdiCache.GetBrush(helpFg), _btnDdcHelpRect, GdiCache.SfCenter);
					chipX = _btnDdcHelpRect.Right + 4f * s;
				}
			}

			if (monCount > 1 && chipRightLimit - chipX > 40f * s)
			{
				string monChip = (selIdx < 0) ? ("全屏(" + monCount + ") ▾") : ("屏" + (selIdx + 1) + " ▾");
				float monW = Math.Min(chipRightLimit - chipX, g.MeasureString(monChip, badgeFont).Width + 9f * s);
				_btnMonitorRect = new RectangleF(chipX, y + 2.5f * s, monW, headerH - 5f * s);
				bool hoverMon = hoverId == HitMonitorSwitch;
				Color monBg = hoverMon
					? Color.FromArgb(isLight ? 36 : 52, 245, 158, 11)
					: (isLight ? Color.FromArgb(14, 15, 23, 42) : Color.FromArgb(22, 255, 255, 255));
				using (GraphicsPath cp = DesktopTools.CreateRoundedRect(_btnMonitorRect, 5f * s))
				{
					g.FillPath(GdiCache.GetBrush(monBg), cp);
					g.DrawPath(GdiCache.GetPen(hoverMon ? Color.FromArgb(245, 158, 11) : divider, 1f), cp);
				}
				g.DrawString(monChip, badgeFont, GdiCache.GetBrush(hoverMon ? textPrimary : textSecondary), _btnMonitorRect, GdiCache.SfCenter);
			}

			// Draw [刷新] and [重置]
			Font btnFont = GdiCache.GetFont("Microsoft YaHei UI", 10f * s, FontStyle.Bold);

			bool hoverRef = hoverId == HitRefresh;
			Color refBg = hoverRef
				? (isLight ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(40, 255, 255, 255))
				: (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255));
			using (GraphicsPath pRef = DesktopTools.CreateRoundedRect(_btnRefreshRect, 5.5f * s))
			{
				g.FillPath(GdiCache.GetBrush(refBg), pRef);
				g.DrawPath(GdiCache.GetPen(hoverRef ? accentBright : divider, 1f), pRef);
			}
			g.DrawString("刷新", btnFont, GdiCache.GetBrush(hoverRef ? textPrimary : textSecondary), _btnRefreshRect, GdiCache.SfCenter);

			bool hoverReset = hoverId == HitReset;
			Color resetBg = isModified
				? Color.FromArgb(hoverReset ? 95 : 58, 245, 158, 11)
				: (hoverReset
					? (isLight ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(40, 255, 255, 255))
					: (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255)));
			Color resetBorder = isModified
				? Color.FromArgb(hoverReset ? 240 : 185, 245, 158, 11)
				: (hoverReset ? accentBright : divider);
			Color resetFg = isModified
				? (isLight ? Color.FromArgb(180, 83, 9) : Color.FromArgb(253, 224, 71))
				: (hoverReset ? textPrimary : textSecondary);
			using (GraphicsPath pReset = DesktopTools.CreateRoundedRect(_btnResetRect, 5.5f * s))
			{
				g.FillPath(GdiCache.GetBrush(resetBg), pReset);
				g.DrawPath(GdiCache.GetPen(resetBorder, 1f), pReset);
			}
			g.DrawString("重置", btnFont, GdiCache.GetBrush(resetFg), _btnResetRect, GdiCache.SfCenter);

			y += headerH + 6f * s;

			// Inline Hardware DDC troubleshooting banner (when in Hardware DDC mode & help expanded)
			if (PreferHardwareDdc && hasAnyDdc && !hasWmi && _showDdcHelpCard)
			{
				float cardH = 42f * s;
				RectangleF helpCard = new RectangleF(x, y, innerW, cardH);
				Color hcBg = isLight ? Color.FromArgb(26, 245, 158, 11) : Color.FromArgb(32, 245, 158, 11);
				Color hcBorder = isLight ? Color.FromArgb(115, 217, 119, 6) : Color.FromArgb(115, 245, 158, 11);
				using (GraphicsPath hcp = DesktopTools.CreateRoundedRect(helpCard, 6.5f * s))
				{
					g.FillPath(GdiCache.GetBrush(hcBg), hcp);
					g.DrawPath(GdiCache.GetPen(hcBorder, 1f), hcp);
				}

				float swBtnW = 58f * s;
				float swBtnH = 16.5f * s;
				_btnSwitchSoftRect = new RectangleF(helpCard.Right - 6f * s - swBtnW, helpCard.Y + 4.5f * s, swBtnW, swBtnH);
				bool hoverSw = hoverId == HitSwitchToSoftFromHelp;
				Color swBg = Color.FromArgb(hoverSw ? 235 : 200, 14, 165, 233);
				using (GraphicsPath swp = DesktopTools.CreateRoundedRect(_btnSwitchSoftRect, 4.5f * s))
				{
					g.FillPath(GdiCache.GetBrush(swBg), swp);
				}
				Font swFont = GdiCache.GetFont("Microsoft YaHei UI", 9.0f * s, FontStyle.Bold);
				g.DrawString("切回软调光", swFont, GdiCache.GetBrush(Color.White), _btnSwitchSoftRect, GdiCache.SfCenter);

				Font hcTitleFont = GdiCache.GetFont("Microsoft YaHei UI", 9.5f * s, FontStyle.Bold);
				Font hcBodyFont = GdiCache.GetFont("Microsoft YaHei UI", 8.9f * s, FontStyle.Regular);
				Color hcTitleFg = isLight ? Color.FromArgb(180, 83, 9) : Color.FromArgb(253, 224, 71);
				Color hcBodyFg = isLight ? Color.FromArgb(71, 85, 105) : Color.FromArgb(226, 232, 240);

				float textLeft = helpCard.X + 7f * s;
				float topTextW = Math.Max(40f * s, _btnSwitchSoftRect.Left - textLeft - 4f * s);
				g.DrawString("若亮度/对比度无反应，请排查：", hcTitleFont, GdiCache.GetBrush(hcTitleFg),
					new RectangleF(textLeft, helpCard.Y + 4.5f * s, topTextW, 16.5f * s), GdiCache.SfLeftEllipsis);
				g.DrawString("① OSD开启DDC/CI并关闭 sRGB/HDR/Eco 等模式  ② 或切回软调光", hcBodyFont, GdiCache.GetBrush(hcBodyFg),
					new RectangleF(textLeft, helpCard.Y + 23f * s, helpCard.Width - 14f * s, 15f * s), GdiCache.SfLeftEllipsis);

				y += cardH + 6f * s;
			}

			// Quick Preset Row (all 7 in one row): [标准][护眼][夜间][阅读][影院][游戏][风景]
			float presetH = 24f * s;
			float presetGap = 3.5f * s;
			Font presetFont = GdiCache.GetFont("Microsoft YaHei UI", 9.6f * s, FontStyle.Bold);
			Color[] presetDots = new Color[7]
			{
				Color.FromArgb(56, 189, 248),  // 标准
				Color.FromArgb(45, 212, 191),  // 护眼
				Color.FromArgb(249, 115, 22),  // 夜间
				Color.FromArgb(234, 179, 8),   // 阅读
				Color.FromArgb(168, 85, 247),  // 影院
				Color.FromArgb(244, 63, 94),   // 游戏
				Color.FromArgb(34, 197, 94)    // 风景
			};

			int presetCount = PresetNames.Length;
			float presetW = (innerW - presetGap * (presetCount - 1)) / presetCount;
			for (int i = 0; i < presetCount; i++)
			{
				RectangleF pr = new RectangleF(x + i * (presetW + presetGap), y, presetW, presetH);
				DrawPresetPill(g, i, pr, presetDots[i], presetFont, isLight, divider, textPrimary, textSecondary, s, hoverId);
			}

			y += presetH + 8f * s;

			// 4 Sliders
			float rowH = 36f * s;
			float rowGap = 3f * s;

			// 1. Brightness
			int minBright = useHwBright ? 0 : MinSwBrightness;
			float brightRatio = (curBright - minBright) / (float)(100 - minBright);
			DrawSliderRow(g, 0, new RectangleF(x, y, innerW, rowH),
				"屏幕亮度", curBright + "%", brightRatio, -1f,
				Color.FromArgb(245, 158, 11), Color.FromArgb(253, 224, 71),
				false, isLight, divider, textPrimary, textSecondary, s, hoverId);
			y += rowH + rowGap;

			// 2. Contrast
			int minCon = useDdcContrast ? 0 : MinSwContrast;
			int maxCon = useDdcContrast ? 100 : MaxSwContrast;
			float conRatio = (curContrast - minCon) / (float)(maxCon - minCon);
			float conNotch = useDdcContrast ? -1f : ((100f - MinSwContrast) / (float)(MaxSwContrast - MinSwContrast));
			DrawSliderRow(g, 1, new RectangleF(x, y, innerW, rowH),
				"对比度", curContrast + "%", conRatio, conNotch,
				Color.FromArgb(14, 165, 233), Color.FromArgb(56, 189, 248),
				false, isLight, divider, textPrimary, textSecondary, s, hoverId);
			y += rowH + rowGap;

			// 3. Color Temperature
			float tempRatio = (curTempK - MinColorTempK) / (float)(MaxColorTempK - MinColorTempK);
			float tempNotch = (DefaultColorTempK - MinColorTempK) / (float)(MaxColorTempK - MinColorTempK);
			string tempTag = (curTempK <= 3800) ? "极暖" : ((curTempK <= 5400) ? "护眼" : ((curTempK < 6300) ? "微暖" : ((curTempK <= 6700) ? "标准" : "冷白")));
			DrawSliderRow(g, 2, new RectangleF(x, y, innerW, rowH),
				"护眼色温", curTempK + "K · " + tempTag, tempRatio, tempNotch,
				Color.FromArgb(251, 146, 60), Color.FromArgb(56, 189, 248),
				true, isLight, divider, textPrimary, textSecondary, s, hoverId);
			y += rowH + rowGap;

			// 4. Gamma
			float gammaRatio = (curGamma - MinGamma) / (MaxGamma - MinGamma);
			float gammaNotch = (DefaultGamma - MinGamma) / (MaxGamma - MinGamma);
			DrawSliderRow(g, 3, new RectangleF(x, y, innerW, rowH),
				"伽马调节", curGamma.ToString("0.00"), gammaRatio, gammaNotch,
				Color.FromArgb(139, 92, 246), Color.FromArgb(192, 132, 252),
				false, isLight, divider, textPrimary, textSecondary, s, hoverId);
			y += rowH + 4f * s;

			// Footer status line
			Font footFont = GdiCache.GetFont("Microsoft YaHei UI", 9.4f * s, FontStyle.Regular);
			Color footColor = isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(138, 154, 184);
			string footLeft = monitorLabel;
			string footRight = "滚轮可微调 · 点「重置」还原";
			RectangleF footRect = new RectangleF(x + 2f * s, y, innerW - 4f * s, 15f * s);
			float rightW = g.MeasureString(footRight, footFont).Width + 4f * s;
			if (innerW - rightW > 60f * s)
			{
				g.DrawString(footLeft, footFont, GdiCache.GetBrush(footColor), new RectangleF(footRect.X, footRect.Y, innerW - rightW - 6f * s, footRect.Height), GdiCache.SfLeftEllipsis);
				g.DrawString(footRight, footFont, GdiCache.GetBrush(footColor), new RectangleF(footRect.Right - rightW, footRect.Y, rightW, footRect.Height), GdiCache.SfRightCenter);
			}
			else
			{
				g.DrawString(footRight, footFont, GdiCache.GetBrush(footColor), footRect, GdiCache.SfCenter);
			}
		}

		private static void DrawPresetPill(Graphics g, int presetIdx, RectangleF pr, Color pc, Font presetFont, bool isLight, Color divider, Color textPrimary, Color textSecondary, float s, int hoverId)
		{
			_presetRects[presetIdx] = pr;
			bool isActive = _activePresetIdx == presetIdx;
			bool isHover = hoverId == (HitPresetBase + presetIdx);

			Color pBg = isActive
				? Color.FromArgb(isLight ? 44 : 62, pc)
				: (isHover
					? (isLight ? Color.FromArgb(22, 15, 23, 42) : Color.FromArgb(34, 255, 255, 255))
					: (isLight ? Color.FromArgb(10, 15, 23, 42) : Color.FromArgb(15, 255, 255, 255)));
			Color pBorder = isActive
				? Color.FromArgb(190, pc)
				: (isHover ? Color.FromArgb(130, pc) : divider);
			Color pFg = isActive
				? (isLight ? Color.FromArgb(15, 23, 42) : Color.White)
				: (isHover ? textPrimary : textSecondary);

			using (GraphicsPath pp = DesktopTools.CreateRoundedRect(pr, 6f * s))
			{
				g.FillPath(GdiCache.GetBrush(pBg), pp);
				g.DrawPath(GdiCache.GetPen(pBorder, 1f), pp);
			}

			float pDot = 4.2f * s;
			float txtW = g.MeasureString(PresetNames[presetIdx], presetFont, 200, GdiCache.SfTypoNear).Width;
			bool showDot = pr.Width >= (txtW + pDot + 9f * s);
			if (showDot)
			{
				float gap = 3.2f * s;
				float totalW = pDot + gap + txtW;
				float startX = pr.X + (pr.Width - totalW) * 0.5f;
				g.FillEllipse(GdiCache.GetBrush(pc), startX, pr.Y + (pr.Height - pDot) * 0.5f, pDot, pDot);
				g.DrawString(PresetNames[presetIdx], presetFont, GdiCache.GetBrush(pFg), new RectangleF(startX + pDot + gap, pr.Y, txtW + 3f * s, pr.Height), GdiCache.SfTypoNear);
			}
			else
			{
				g.DrawString(PresetNames[presetIdx], presetFont, GdiCache.GetBrush(pFg), pr, GdiCache.SfCenter);
			}
		}

		private static void DrawSliderRow(
			Graphics g,
			int sliderIdx,
			RectangleF rowRect,
			string label,
			string valueText,
			float ratio,
			float notchRatio,
			Color gradStart,
			Color gradEnd,
			bool isColorTempSpectrum,
			bool isLight,
			Color divider,
			Color textPrimary,
			Color textSecondary,
			float s,
			int hoverId)
		{
			if (ratio < 0f) ratio = 0f;
			if (ratio > 1f) ratio = 1f;

			_sliderRowRects[sliderIdx] = rowRect;
			bool isDraggingThis = _dragSliderIdx == sliderIdx;
			bool isHovered = isDraggingThis || hoverId == (HitSliderBrightness + sliderIdx);

			if (isHovered)
			{
				Color rowBg = isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255);
				using (GraphicsPath rp = DesktopTools.CreateRoundedRect(rowRect, 6f * s))
				{
					g.FillPath(GdiCache.GetBrush(rowBg), rp);
				}
			}

			float padH = 5f * s;
			float topY = rowRect.Y + 2f * s;
			float topH = 15f * s;

			RectangleF iconRect = new RectangleF(rowRect.X + padH, topY + 1.5f * s, 12f * s, 12f * s);
			Color iconCol = isHovered ? gradEnd : gradStart;
			DrawSliderMiniIcon(g, sliderIdx, iconRect, iconCol, s);

			Font lblFont = GdiCache.GetFont("Microsoft YaHei UI", 10.2f * s, FontStyle.Bold);
			Font valFont = GdiCache.GetFont("Consolas", 10.4f * s, FontStyle.Bold);
			g.DrawString(label, lblFont, GdiCache.GetBrush(isHovered ? textPrimary : textSecondary),
				new RectangleF(iconRect.Right + 4.5f * s, topY, rowRect.Width * 0.5f, topH), GdiCache.SfLeftCenter);

			Color valCol = isDraggingThis ? gradEnd : (isHovered ? textPrimary : textSecondary);
			Font valDispFont = (sliderIdx == 2) ? GdiCache.GetFont("Microsoft YaHei UI", 9.8f * s, FontStyle.Bold) : valFont;
			g.DrawString(valueText, valDispFont, GdiCache.GetBrush(valCol),
				new RectangleF(rowRect.X + rowRect.Width * 0.4f, topY, rowRect.Width * 0.6f - padH, topH), GdiCache.SfRightCenter);

			float trackH = 5.4f * s;
			float trackY = rowRect.Y + 23f * s;
			float trackX = rowRect.X + padH + 2f * s;
			float trackW = Math.Max(30f * s, rowRect.Width - (padH + 2f * s) * 2f);
			RectangleF trackRect = new RectangleF(trackX, trackY, trackW, trackH);
			_sliderTrackRects[sliderIdx] = trackRect;

			float trackR = trackH * 0.5f;
			if (isColorTempSpectrum)
			{
				using (GraphicsPath tp = DesktopTools.CreateRoundedRect(trackRect, trackR))
				using (LinearGradientBrush tb = new LinearGradientBrush(trackRect, Color.FromArgb(249, 115, 22), Color.FromArgb(56, 189, 248), LinearGradientMode.Horizontal))
				{
					ColorBlend cb = new ColorBlend(3);
					cb.Positions = new float[3] { 0f, Math.Max(0.05f, Math.Min(0.95f, notchRatio)), 1f };
					cb.Colors = new Color[3]
					{
						Color.FromArgb(220, 249, 115, 22),
						isLight ? Color.FromArgb(215, 226, 232, 240) : Color.FromArgb(215, 248, 250, 252),
						Color.FromArgb(220, 56, 189, 248)
					};
					tb.InterpolationColors = cb;
					g.FillPath(tb, tp);
					g.DrawPath(GdiCache.GetPen(divider, 0.8f), tp);
				}
			}
			else
			{
				Color bgTrack = isLight ? Color.FromArgb(30, 15, 23, 42) : Color.FromArgb(36, 255, 255, 255);
				using (GraphicsPath tp = DesktopTools.CreateRoundedRect(trackRect, trackR))
				{
					g.FillPath(GdiCache.GetBrush(bgTrack), tp);
				}

				float fillW = Math.Max(trackH, trackW * ratio);
				if (ratio > 0.005f)
				{
					RectangleF fillRect = new RectangleF(trackX, trackY, Math.Min(trackW, fillW), trackH);
					using (GraphicsPath fp = DesktopTools.CreateRoundedRect(fillRect, trackR))
					using (LinearGradientBrush fb = new LinearGradientBrush(trackRect, gradStart, gradEnd, LinearGradientMode.Horizontal))
					{
						g.FillPath(fb, fp);
					}
				}
			}

			if (notchRatio > 0.02f && notchRatio < 0.98f)
			{
				float nx = trackX + trackW * notchRatio;
				Color notchCol = isLight ? Color.FromArgb(130, 15, 23, 42) : Color.FromArgb(150, 255, 255, 255);
				g.DrawLine(GdiCache.GetPen(notchCol, Math.Max(1.1f, 1.2f * s)), nx, trackY - 2.2f * s, nx, trackY + trackH + 2.2f * s);
			}

			float thumbX = trackX + trackW * ratio;
			float thumbCy = trackY + trackH * 0.5f;
			float thumbR = (isDraggingThis ? 6.6f : (isHovered ? 6.1f : 5.3f)) * s;

			if (isHovered || isDraggingThis)
			{
				float glowR = thumbR + 3.2f * s;
				Color glowCol = Color.FromArgb(isDraggingThis ? 85 : 52, isColorTempSpectrum ? Color.FromArgb(251, 191, 36) : gradStart);
				g.FillEllipse(GdiCache.GetBrush(glowCol), thumbX - glowR, thumbCy - glowR, glowR * 2f, glowR * 2f);
			}

			RectangleF thumbRect = new RectangleF(thumbX - thumbR, thumbCy - thumbR, thumbR * 2f, thumbR * 2f);
			Color thumbFill = isLight ? Color.White : Color.FromArgb(248, 250, 252);
			Color thumbBorder = isColorTempSpectrum
				? ((ratio < notchRatio - 0.03f) ? Color.FromArgb(249, 115, 22) : ((ratio > notchRatio + 0.03f) ? Color.FromArgb(56, 189, 248) : Color.FromArgb(148, 163, 184)))
				: gradStart;
			g.FillEllipse(GdiCache.GetBrush(thumbFill), thumbRect);
			g.DrawEllipse(GdiCache.GetPen(thumbBorder, Math.Max(1.5f, 1.7f * s)), thumbRect);
		}

		private static void DrawSliderMiniIcon(Graphics g, int sliderIdx, RectangleF r, Color color, float s)
		{
			float cx = r.X + r.Width * 0.5f;
			float cy = r.Y + r.Height * 0.5f;
			using (Pen pen = new Pen(color, Math.Max(1.1f, 1.15f * s)))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				switch (sliderIdx)
				{
				case 0:
				{
					float cr = 2.2f * s;
					float r1 = 3.5f * s;
					float r2 = 4.9f * s;
					g.DrawEllipse(pen, cx - cr, cy - cr, cr * 2f, cr * 2f);
					for (int i = 0; i < 8; i++)
					{
						double rad = i * Math.PI / 4.0;
						g.DrawLine(pen, cx + (float)Math.Cos(rad) * r1, cy + (float)Math.Sin(rad) * r1,
							cx + (float)Math.Cos(rad) * r2, cy + (float)Math.Sin(rad) * r2);
					}
					break;
				}
				case 1:
				{
					float cr = 4.3f * s;
					RectangleF circle = new RectangleF(cx - cr, cy - cr, cr * 2f, cr * 2f);
					g.DrawEllipse(pen, circle);
					using (SolidBrush b = new SolidBrush(color))
					{
						g.FillPie(b, circle.X, circle.Y, circle.Width, circle.Height, 270f, 180f);
					}
					break;
				}
				case 2:
				{
					float cr = 4.2f * s;
					RectangleF outer = new RectangleF(cx - cr, cy - cr, cr * 2f, cr * 2f);
					g.DrawArc(pen, outer, 40f, 250f);
					g.DrawArc(pen, cx - 1.2f * s, cy - 3.6f * s, cr * 1.4f, cr * 1.4f, 115f, 140f);
					break;
				}
				case 3:
				{
					PointF p0 = new PointF(r.X + 1.2f * s, r.Bottom - 1.5f * s);
					PointF p1 = new PointF(cx - 0.8f * s, cy + 1.2f * s);
					PointF p2 = new PointF(r.Right - 1.2f * s, r.Y + 1.6f * s);
					g.DrawBezier(pen, p0, p1, new PointF(cx + 0.5f * s, r.Y + 2.2f * s), p2);
					break;
				}
				}
			}
		}

		#endregion

		#region Cleanup

		public static void DisposeAll()
		{
			_hwWorkerStop = true;
			try
			{
				if (_hwWorkerSignal != null)
				{
					_hwWorkerSignal.Set();
				}
			}
			catch
			{
			}
			try
			{
				if (_hwWorkerThread != null && _hwWorkerThread.IsAlive)
				{
					_hwWorkerThread.Join(300);
				}
			}
			catch
			{
			}
			try
			{
				if (_hwWorkerSignal != null)
				{
					_hwWorkerSignal.Dispose();
					_hwWorkerSignal = null;
				}
			}
			catch
			{
			}

			lock (_syncLock)
			{
				for (int i = 0; i < _monitors.Count; i++)
				{
					DisplayMonitorState m = _monitors[i];
					if (m.GammaModified)
					{
						ushort[] orig = (m.OriginalGammaRamp != null && m.OriginalGammaRamp.Length == 768)
							? m.OriginalGammaRamp
							: BuildIdentityRamp();
						WriteMonitorGammaRamp(m.DeviceName, orig);
						m.GammaModified = false;
					}
					if (m.PhysicalMonitorHandle != IntPtr.Zero)
					{
						try
						{
							DestroyPhysicalMonitor(m.PhysicalMonitorHandle);
						}
						catch
						{
						}
						m.PhysicalMonitorHandle = IntPtr.Zero;
					}
				}
				_monitors.Clear();
			}

			foreach (SoftwareDimmerOverlayForm form in _dimOverlays.Values)
			{
				try
				{
					if (form != null && !form.IsDisposed)
					{
						form.Close();
						form.Dispose();
					}
				}
				catch
				{
				}
			}
			_dimOverlays.Clear();
		}

		#endregion
	}
}
