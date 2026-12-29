using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal sealed class WifiProfileEntry
	{
		public string Ssid;

		public string ProfileName;

		public string Password;

		public string AuthLabel;

		public bool IsConnected;

		public int SignalQuality;

		public bool IsOpen;

		public bool IsEnterprise;

		public bool NeedsAdmin;

		public bool HasPassword
		{
			get
			{
				return !string.IsNullOrEmpty(Password);
			}
		}
	}

	internal static class WifiPasswordController
	{
		public static bool ShowWifiBtn = false;

		private const int PanelModeValue = 9;

		private const uint WLAN_PROFILE_GET_PLAINTEXT_KEY = 4u;

		private const int WLAN_INTF_OPCODE_CURRENT_CONNECTION = 7;

		private const uint ERROR_ACCESS_DENIED = 5u;

		private const uint ERROR_SERVICE_NOT_ACTIVE = 1062u;

		private static readonly List<WifiProfileEntry> _allProfiles = new List<WifiProfileEntry>();

		private static readonly List<WifiProfileEntry> _historyProfiles = new List<WifiProfileEntry>();

		private static WifiProfileEntry _connectedProfile;

		private static bool _loaded;

		private static bool _maskPasswords;

		private static string _statusMessage = "";

		private static float _scrollY;

		private static float _maxScrollY;

		private static RectangleF _btnToggleMask;

		private static RectangleF _btnRefresh;

		private static RectangleF _btnCopyCurrent;

		private static RectangleF _currentCardRect;

		private static RectangleF _listViewportRect;

		private static readonly List<RectangleF> _rowRects = new List<RectangleF>();

		private static readonly List<RectangleF> _rowCopyRects = new List<RectangleF>();

		private static readonly List<int> _rowProfileIndices = new List<int>();

		private static FieldInfo _panelModeField;

		private static Type _panelModeType;

		private static MethodInfo _renderLayeredMethod;

		[DllImport("wlanapi.dll")]
		private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

		[DllImport("wlanapi.dll")]
		private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

		[DllImport("wlanapi.dll")]
		private static extern uint WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);

		[DllImport("wlanapi.dll")]
		private static extern uint WlanGetProfileList(IntPtr hClientHandle, ref Guid pInterfaceGuid, IntPtr pReserved, out IntPtr ppProfileList);

		[DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
		private static extern uint WlanGetProfile(IntPtr hClientHandle, ref Guid pInterfaceGuid, string strProfileName, IntPtr pReserved, out IntPtr pstrProfileXml, ref uint pdwFlags, out uint pdwGrantedAccess);

		[DllImport("wlanapi.dll")]
		private static extern uint WlanQueryInterface(IntPtr hClientHandle, ref Guid pInterfaceGuid, int OpCode, IntPtr pReserved, out uint pdwDataSize, out IntPtr ppData, out int pWlanOpcodeValueType);

		[DllImport("wlanapi.dll")]
		private static extern void WlanFreeMemory(IntPtr pMemory);

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct WLAN_INTERFACE_INFO
		{
			public Guid InterfaceGuid;

			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
			public string strInterfaceDescription;

			public int isState;
		}

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct WLAN_PROFILE_INFO
		{
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
			public string strProfileName;

			public uint dwFlags;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct DOT11_SSID
		{
			public uint uSSIDLength;

			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
			public byte[] ucSSID;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct WLAN_ASSOCIATION_ATTRIBUTES
		{
			public DOT11_SSID dot11Ssid;

			public int dot11BssType;

			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
			public byte[] dot11Bssid;

			public int dot11PhyType;

			public uint uDot11PhyIndex;

			public uint wlanSignalQuality;

			public uint ulRxRate;

			public uint ulTxRate;
		}

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct WLAN_CONNECTION_ATTRIBUTES
		{
			public int isState;

			public int wlanConnectionMode;

			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
			public string strProfileName;

			public WLAN_ASSOCIATION_ATTRIBUTES wlanAssociationAttributes;
		}

		public static void LoadSettings(RegistryKey key)
		{
			if (key == null)
			{
				ShowWifiBtn = false;
				return;
			}
			try
			{
				object value = key.GetValue("ShowWifiBtn", 0);
				ShowWifiBtn = Convert.ToInt32(value) != 0;
			}
			catch
			{
				ShowWifiBtn = false;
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
				key.SetValue("ShowWifiBtn", ShowWifiBtn ? 1 : 0, RegistryValueKind.DWord);
			}
			catch
			{
			}
		}

		private static void EnsureReflection(Form owner)
		{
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

		public static void ClosePanel(Form owner, Action<string> redrawCallback)
		{
			if (IsPanelOpen(owner))
			{
				SetPanelMode(owner, 0, redrawCallback);
			}
		}

		public static void SyncWithPanelState(Form owner)
		{
			if (!IsPanelOpen(owner))
			{
				_scrollY = 0f;
			}
		}

		public static void ToggleFromHeaderButton(Form owner, Action<string> redrawCallback)
		{
			if (IsPanelOpen(owner))
			{
				SetPanelMode(owner, 0, redrawCallback);
				return;
			}
			_scrollY = 0f;
			RefreshWifiProfiles();
			SetPanelMode(owner, PanelModeValue, redrawCallback);
		}

		public static void RefreshWifiProfiles()
		{
			_loaded = true;
			_allProfiles.Clear();
			_historyProfiles.Clear();
			_connectedProfile = null;
			_statusMessage = "";
			_scrollY = 0f;

			IntPtr clientHandle = IntPtr.Zero;
			try
			{
				uint negotiated;
				uint openRes = WlanOpenHandle(2u, IntPtr.Zero, out negotiated, out clientHandle);
				if (openRes != 0u)
				{
					if (openRes == ERROR_SERVICE_NOT_ACTIVE)
					{
						_statusMessage = "WLAN 自动配置服务未启动，无法读取 Wi-Fi 列表";
					}
					else
					{
						_statusMessage = "无法访问系统 WLAN 服务（错误码 " + openRes + "）";
					}
					return;
				}

				IntPtr pIfList = IntPtr.Zero;
				uint enumRes = WlanEnumInterfaces(clientHandle, IntPtr.Zero, out pIfList);
				if (enumRes != 0u || pIfList == IntPtr.Zero)
				{
					_statusMessage = "未能枚举本机无线网卡";
					return;
				}

				try
				{
					int ifCount = Marshal.ReadInt32(pIfList, 0);
					if (ifCount <= 0)
					{
						_statusMessage = "未检测到无线网卡（WLAN 适配器）";
						return;
					}

					Dictionary<string, WifiProfileEntry> byKey = new Dictionary<string, WifiProfileEntry>(StringComparer.OrdinalIgnoreCase);
					int ifSize = Marshal.SizeOf(typeof(WLAN_INTERFACE_INFO));
					long ifBase = pIfList.ToInt64() + 8L;

					for (int i = 0; i < ifCount; i++)
					{
						WLAN_INTERFACE_INFO ifInfo = (WLAN_INTERFACE_INFO)Marshal.PtrToStructure(new IntPtr(ifBase + (long)i * (long)ifSize), typeof(WLAN_INTERFACE_INFO));
						Guid ifGuid = ifInfo.InterfaceGuid;

						string activeProfileName = null;
						string activeSsid = null;
						int activeSignal = 0;

						if (ifInfo.isState == 1)
						{
							uint dataSize;
							IntPtr pConn;
							int valType;
							if (WlanQueryInterface(clientHandle, ref ifGuid, WLAN_INTF_OPCODE_CURRENT_CONNECTION, IntPtr.Zero, out dataSize, out pConn, out valType) == 0u && pConn != IntPtr.Zero)
							{
								try
								{
									WLAN_CONNECTION_ATTRIBUTES conn = (WLAN_CONNECTION_ATTRIBUTES)Marshal.PtrToStructure(pConn, typeof(WLAN_CONNECTION_ATTRIBUTES));
									activeProfileName = (conn.strProfileName ?? "").Trim();
									activeSignal = (int)conn.wlanAssociationAttributes.wlanSignalQuality;
									if (conn.wlanAssociationAttributes.dot11Ssid.ucSSID != null && conn.wlanAssociationAttributes.dot11Ssid.uSSIDLength > 0u)
									{
										int len = (int)Math.Min(conn.wlanAssociationAttributes.dot11Ssid.uSSIDLength, (uint)conn.wlanAssociationAttributes.dot11Ssid.ucSSID.Length);
										activeSsid = DecodeSsidBytes(conn.wlanAssociationAttributes.dot11Ssid.ucSSID, len);
									}
								}
								finally
								{
									WlanFreeMemory(pConn);
								}
							}
						}

						IntPtr pProfList = IntPtr.Zero;
						if (WlanGetProfileList(clientHandle, ref ifGuid, IntPtr.Zero, out pProfList) == 0u && pProfList != IntPtr.Zero)
						{
							try
							{
								int profCount = Marshal.ReadInt32(pProfList, 0);
								int profSize = Marshal.SizeOf(typeof(WLAN_PROFILE_INFO));
								long profBase = pProfList.ToInt64() + 8L;

								for (int j = 0; j < profCount; j++)
								{
									WLAN_PROFILE_INFO profInfo = (WLAN_PROFILE_INFO)Marshal.PtrToStructure(new IntPtr(profBase + (long)j * (long)profSize), typeof(WLAN_PROFILE_INFO));
									string profName = profInfo.strProfileName ?? "";
									if (string.IsNullOrEmpty(profName))
									{
										continue;
									}

									WifiProfileEntry entry = ReadProfileEntry(clientHandle, ref ifGuid, profName);
									bool isConn = !string.IsNullOrEmpty(activeProfileName) && string.Equals(activeProfileName, profName, StringComparison.OrdinalIgnoreCase);
									if (!isConn && !string.IsNullOrEmpty(activeSsid) && string.Equals(activeSsid, entry.Ssid, StringComparison.OrdinalIgnoreCase))
									{
										isConn = true;
									}
									if (isConn)
									{
										entry.IsConnected = true;
										entry.SignalQuality = activeSignal;
									}

									string dedupKey = string.IsNullOrEmpty(entry.Ssid) ? profName : entry.Ssid;
									WifiProfileEntry existing;
									if (byKey.TryGetValue(dedupKey, out existing))
									{
										if (entry.IsConnected && !existing.IsConnected)
										{
											existing.IsConnected = true;
											existing.SignalQuality = entry.SignalQuality;
										}
										if (!existing.HasPassword && entry.HasPassword)
										{
											existing.Password = entry.Password;
											existing.NeedsAdmin = entry.NeedsAdmin;
											existing.IsOpen = entry.IsOpen;
											existing.IsEnterprise = entry.IsEnterprise;
											existing.AuthLabel = entry.AuthLabel;
										}
									}
									else
									{
										byKey[dedupKey] = entry;
										_allProfiles.Add(entry);
									}
								}
							}
							finally
							{
								WlanFreeMemory(pProfList);
							}
						}

						// Edge case: connected to an ad-hoc/temporary network not in saved profile list
						if (!string.IsNullOrEmpty(activeProfileName) || !string.IsNullOrEmpty(activeSsid))
						{
							string key = !string.IsNullOrEmpty(activeSsid) ? activeSsid : activeProfileName;
							if (!byKey.ContainsKey(key))
							{
								WifiProfileEntry temp = new WifiProfileEntry();
								temp.ProfileName = activeProfileName ?? key;
								temp.Ssid = key;
								temp.IsConnected = true;
								temp.SignalQuality = activeSignal;
								temp.AuthLabel = "Wi-Fi";
								byKey[key] = temp;
								_allProfiles.Insert(0, temp);
							}
						}
					}

					for (int k = 0; k < _allProfiles.Count; k++)
					{
						WifiProfileEntry item = _allProfiles[k];
						if (item.IsConnected && _connectedProfile == null)
						{
							_connectedProfile = item;
						}
						else
						{
							_historyProfiles.Add(item);
						}
					}
				}
				finally
				{
					WlanFreeMemory(pIfList);
				}
			}
			catch (DllNotFoundException)
			{
				_statusMessage = "当前系统不支持 WLAN API（未找到 wlanapi.dll）";
			}
			catch
			{
				_statusMessage = "读取本机 Wi-Fi 配置失败，请重试";
			}
			finally
			{
				if (clientHandle != IntPtr.Zero)
				{
					try
					{
						WlanCloseHandle(clientHandle, IntPtr.Zero);
					}
					catch
					{
					}
				}
			}
		}

		private static WifiProfileEntry ReadProfileEntry(IntPtr clientHandle, ref Guid ifGuid, string profileName)
		{
			WifiProfileEntry entry = new WifiProfileEntry();
			entry.ProfileName = profileName;
			entry.Ssid = profileName;
			entry.Password = "";
			entry.AuthLabel = "WPA2";

			IntPtr pXml = IntPtr.Zero;
			uint flags = WLAN_PROFILE_GET_PLAINTEXT_KEY;
			uint grantedAccess;
			uint res = WlanGetProfile(clientHandle, ref ifGuid, profileName, IntPtr.Zero, out pXml, ref flags, out grantedAccess);
			string xml = null;
			if (res == 0u && pXml != IntPtr.Zero)
			{
				xml = Marshal.PtrToStringUni(pXml);
				WlanFreeMemory(pXml);
			}
			else if (res == ERROR_ACCESS_DENIED)
			{
				entry.NeedsAdmin = true;
				flags = 0u;
				IntPtr pXmlFallback = IntPtr.Zero;
				if (WlanGetProfile(clientHandle, ref ifGuid, profileName, IntPtr.Zero, out pXmlFallback, ref flags, out grantedAccess) == 0u && pXmlFallback != IntPtr.Zero)
				{
					xml = Marshal.PtrToStringUni(pXmlFallback);
					WlanFreeMemory(pXmlFallback);
				}
			}

			if (!string.IsNullOrEmpty(xml))
			{
				string ssidName = ExtractSsidFromXml(xml);
				if (!string.IsNullOrEmpty(ssidName))
				{
					entry.Ssid = ssidName;
				}
				string auth = ExtractXmlTagValue(xml, "authentication");
				string enc = ExtractXmlTagValue(xml, "encryption");
				string isProtected = ExtractXmlTagValue(xml, "protected");
				string keyMaterial = ExtractXmlTagValue(xml, "keyMaterial");

				entry.AuthLabel = FormatAuthLabel(auth, enc);
				string authLow = (auth ?? "").Trim().ToLowerInvariant();
				string encLow = (enc ?? "").Trim().ToLowerInvariant();

				if (authLow == "open" && (encLow == "none" || string.IsNullOrEmpty(keyMaterial)))
				{
					entry.IsOpen = true;
					entry.NeedsAdmin = false;
				}
				else if (authLow == "wpa" || authLow == "wpa2" || authLow == "wpa3" || authLow == "wpa3ent" || authLow == "wpa3ent192")
				{
					entry.IsEnterprise = true;
					entry.NeedsAdmin = false;
				}
				else if (!string.IsNullOrEmpty(keyMaterial))
				{
					if (string.Equals((isProtected ?? "").Trim(), "true", StringComparison.OrdinalIgnoreCase))
					{
						entry.NeedsAdmin = true;
					}
					else
					{
						entry.Password = keyMaterial;
						entry.NeedsAdmin = false;
					}
				}
			}
			return entry;
		}

		private static string ExtractSsidFromXml(string xml)
		{
			Match m = Regex.Match(xml, "<SSID>\\s*(?:<hex>[^<]*</hex>\\s*)?<name>(.*?)</name>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
			if (m.Success)
			{
				return UnescapeXml(m.Groups[1].Value);
			}
			return null;
		}

		private static string ExtractXmlTagValue(string xml, string tagName)
		{
			Match m = Regex.Match(xml, "<" + tagName + ">(.*?)</" + tagName + ">", RegexOptions.IgnoreCase | RegexOptions.Singleline);
			if (m.Success)
			{
				return UnescapeXml(m.Groups[1].Value);
			}
			return "";
		}

		private static string UnescapeXml(string s)
		{
			if (string.IsNullOrEmpty(s))
			{
				return "";
			}
			string result = s.Replace("&lt;", "<")
				.Replace("&gt;", ">")
				.Replace("&quot;", "\"")
				.Replace("&apos;", "'");
			result = Regex.Replace(result, "&#(\\d+);", delegate(Match m)
			{
				int code;
				if (int.TryParse(m.Groups[1].Value, out code) && code > 0 && code < 65536)
				{
					return ((char)code).ToString();
				}
				return m.Value;
			});
			result = Regex.Replace(result, "&#x([0-9a-fA-F]+);", delegate(Match m)
			{
				int code;
				if (int.TryParse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code) && code > 0 && code < 65536)
				{
					return ((char)code).ToString();
				}
				return m.Value;
			});
			return result.Replace("&amp;", "&");
		}

		private static string DecodeSsidBytes(byte[] bytes, int len)
		{
			try
			{
				return Encoding.UTF8.GetString(bytes, 0, len);
			}
			catch
			{
				try
				{
					return Encoding.Default.GetString(bytes, 0, len);
				}
				catch
				{
					return "";
				}
			}
		}

		private static string FormatAuthLabel(string auth, string enc)
		{
			string a = (auth ?? "").Trim().ToLowerInvariant();
			if (a.StartsWith("wpa3sae"))
			{
				return "WPA3";
			}
			if (a == "wpa2psk")
			{
				return "WPA2";
			}
			if (a == "wpapsk")
			{
				return "WPA";
			}
			if (a == "open")
			{
				return (string.Equals((enc ?? "").Trim(), "none", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(enc)) ? "开放" : "WEP";
			}
			if (a == "shared")
			{
				return "WEP";
			}
			if (a == "wpa" || a == "wpa2" || a == "wpa3" || a.StartsWith("wpa3ent"))
			{
				return "企业";
			}
			return string.IsNullOrEmpty(auth) ? "Wi-Fi" : auth.ToUpperInvariant();
		}

		public static int GetLogicalPanelHeight(int cardW)
		{
			if (!_loaded)
			{
				RefreshWifiProfiles();
			}
			int headerH = 30;
			int bottomPad = 14;

			if (!string.IsNullOrEmpty(_statusMessage) && _allProfiles.Count == 0)
			{
				return headerH + 64 + bottomPad;
			}
			if (_allProfiles.Count == 0)
			{
				return headerH + 64 + bottomPad;
			}

			int bodyH = 0;
			if (_connectedProfile != null)
			{
				bodyH += 56; // Current connected Wi-Fi hero card
			}
			else
			{
				bodyH += 24; // Disconnected status banner
			}

			if (_historyProfiles.Count > 0)
			{
				bodyH += 22; // "本机历史已连接 Wi-Fi (N)" subheader
				int visibleRows = Math.Min(_historyProfiles.Count, 4);
				bodyH += visibleRows * 42 + (visibleRows - 1) * 4;
			}
			else if (_connectedProfile != null)
			{
				bodyH += 22; // "暂无其他历史 Wi-Fi 记录" subtle note
			}

			return headerH + bodyH + bottomPad;
		}

		public static bool HandleMouseWheel(int delta, Form owner)
		{
			if (!IsPanelOpen(owner))
			{
				return false;
			}
			if (_maxScrollY <= 0.5f)
			{
				return false;
			}
			float step = (0f - (float)delta / 120f) * 46f;
			float next = _scrollY + step;
			if (next < 0f)
			{
				next = 0f;
			}
			if (next > _maxScrollY)
			{
				next = _maxScrollY;
			}
			if (Math.Abs(next - _scrollY) < 0.1f)
			{
				return false;
			}
			_scrollY = next;
			return true;
		}

		public static int HitTestPanel(Form owner, Point pt)
		{
			if (!IsPanelOpen(owner))
			{
				return 0;
			}
			PointF p = new PointF(pt.X, pt.Y);
			if (!_btnToggleMask.IsEmpty && _btnToggleMask.Contains(p))
			{
				return 601;
			}
			if (!_btnRefresh.IsEmpty && _btnRefresh.Contains(p))
			{
				return 602;
			}
			if (!_btnCopyCurrent.IsEmpty && _btnCopyCurrent.Contains(p))
			{
				return 603;
			}
			if (!_currentCardRect.IsEmpty && _currentCardRect.Contains(p) && _connectedProfile != null && _connectedProfile.HasPassword)
			{
				return 603;
			}
			if (!_listViewportRect.IsEmpty && _listViewportRect.Contains(p))
			{
				for (int i = 0; i < _rowCopyRects.Count; i++)
				{
					if (!_rowCopyRects[i].IsEmpty && _rowCopyRects[i].Contains(p))
					{
						return 700 + _rowProfileIndices[i];
					}
				}
				for (int j = 0; j < _rowRects.Count; j++)
				{
					if (!_rowRects[j].IsEmpty && _rowRects[j].Contains(p))
					{
						int idx = _rowProfileIndices[j];
						if (idx >= 0 && idx < _historyProfiles.Count)
						{
							return 700 + idx;
						}
					}
				}
			}
			return 0;
		}

		public static void ExecutePanelButton(int id, Form owner, Action<string> redrawCallback)
		{
			if (id == 601)
			{
				_maskPasswords = !_maskPasswords;
				if (redrawCallback != null)
				{
					redrawCallback("redraw");
				}
				return;
			}
			if (id == 602)
			{
				RefreshWifiProfiles();
				DesktopTools.ShowToast("已刷新 Wi-Fi 列表（共 " + _allProfiles.Count + " 个）", Color.FromArgb(56, 189, 248));
				if (redrawCallback != null)
				{
					redrawCallback("redraw");
				}
				return;
			}
			if (id == 603)
			{
				if (_connectedProfile != null)
				{
					CopyProfilePassword(_connectedProfile);
				}
				return;
			}
			if (id >= 700 && id < 1000)
			{
				int idx = id - 700;
				if (idx >= 0 && idx < _historyProfiles.Count)
				{
					CopyProfilePassword(_historyProfiles[idx]);
				}
			}
		}

		private static void CopyProfilePassword(WifiProfileEntry entry)
		{
			if (entry == null)
			{
				return;
			}
			if (entry.HasPassword)
			{
				if (TryCopyClipboard(entry.Password))
				{
					DesktopTools.ShowToast("已复制「" + entry.Ssid + "」密码", Color.FromArgb(34, 197, 94));
				}
				else
				{
					DesktopTools.ShowToast("复制失败，请重试", Color.FromArgb(239, 68, 68));
				}
			}
			else if (entry.IsOpen)
			{
				DesktopTools.ShowToast("「" + entry.Ssid + "」为开放网络，无需密码", Color.FromArgb(56, 189, 248));
			}
			else if (entry.IsEnterprise)
			{
				DesktopTools.ShowToast("「" + entry.Ssid + "」为企业认证网络，无共享密码", Color.FromArgb(245, 158, 11));
			}
			else if (entry.NeedsAdmin)
			{
				DesktopTools.ShowToast("查看此 Wi-Fi 密码需右键「管理员身份重启」", Color.FromArgb(245, 158, 11));
			}
			else
			{
				DesktopTools.ShowToast("未能获取「" + entry.Ssid + "」的密码", Color.FromArgb(245, 158, 11));
			}
		}

		private static bool TryCopyClipboard(string text)
		{
			for (int i = 0; i < 3; i++)
			{
				try
				{
					Clipboard.SetText(text);
					return true;
				}
				catch
				{
					System.Threading.Thread.Sleep(20);
				}
			}
			return false;
		}

		private static string GetPasswordDisplayText(WifiProfileEntry entry, out bool isMuted)
		{
			if (entry.HasPassword)
			{
				isMuted = false;
				if (_maskPasswords)
				{
					int dotCount = Math.Max(6, Math.Min(12, entry.Password.Length));
					return new string('•', dotCount);
				}
				return entry.Password;
			}
			isMuted = true;
			if (entry.IsOpen)
			{
				return "开放网络（无密码）";
			}
			if (entry.IsEnterprise)
			{
				return "企业认证（账号登录）";
			}
			if (entry.NeedsAdmin)
			{
				return "需管理员权限查看";
			}
			return "未保存密码";
		}

		public static void DrawPanel(Graphics g, RectangleF panelRect, bool isLight, Color divider, Color textPrimary, Color textSecondary, Color accent, Color accentBright, float scale, int hoverId)
		{
			if (!_loaded)
			{
				RefreshWifiProfiles();
			}
			if (g == null || panelRect.IsEmpty)
			{
				return;
			}
			float s = ((scale > 0.1f) ? scale : 1f);
			_btnToggleMask = RectangleF.Empty;
			_btnRefresh = RectangleF.Empty;
			_btnCopyCurrent = RectangleF.Empty;
			_currentCardRect = RectangleF.Empty;
			_listViewportRect = RectangleF.Empty;
			_rowRects.Clear();
			_rowCopyRects.Clear();
			_rowProfileIndices.Clear();
			_maxScrollY = 0f;

			float padX = 10f * s;
			float padTop = 7f * s;
			float innerW = panelRect.Width - padX * 2f;
			float x = panelRect.X + padX;
			float y = panelRect.Y + padTop;
			float headerH = 22f * s;

			// Header buttons (right aligned): [明文/隐藏] [刷新]
			float refreshW = 42f * s;
			float maskW = 46f * s;
			float btnGap = 5f * s;
			_btnRefresh = new RectangleF(x + innerW - refreshW, y, refreshW, headerH);
			_btnToggleMask = new RectangleF(_btnRefresh.Left - btnGap - maskW, y, maskW, headerH);

			// Header status dot + title
			float dotSz = 6.5f * s;
			Color dotColor = (_connectedProfile != null) ? Color.FromArgb(34, 197, 94) : accentBright;
			using (SolidBrush dotBrush = new SolidBrush(dotColor))
			{
				g.FillEllipse(dotBrush, x + 1f * s, y + (headerH - dotSz) * 0.5f, dotSz, dotSz);
			}
			float titleLeft = x + dotSz + 6f * s;
			float titleMaxW = Math.Max(40f * s, _btnToggleMask.Left - titleLeft - 6f * s);
			using (Font titleFont = new Font("Microsoft YaHei UI", 11f * s, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush titleBrush = new SolidBrush(textPrimary))
			using (StringFormat sfLeft = new StringFormat())
			{
				sfLeft.LineAlignment = StringAlignment.Center;
				sfLeft.FormatFlags = StringFormatFlags.NoWrap;
				sfLeft.Trimming = StringTrimming.EllipsisCharacter;
				string titleText = "Wi-Fi 密码";
				float tw = g.MeasureString(titleText, titleFont).Width;
				g.DrawString(titleText, titleFont, titleBrush, new RectangleF(titleLeft, y, Math.Min(titleMaxW, tw + 4f * s), headerH), sfLeft);

				if (_allProfiles.Count > 0 && titleMaxW - tw > 42f * s)
				{
					string countText = "共 " + _allProfiles.Count + " 个";
					using (Font countFont = new Font("Microsoft YaHei UI", 9.8f * s, FontStyle.Regular, GraphicsUnit.Pixel))
					using (SolidBrush countBrush = new SolidBrush(isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184)))
					{
						g.DrawString(countText, countFont, countBrush, new RectangleF(titleLeft + tw + 6f * s, y + 0.5f * s, titleMaxW - tw - 6f * s, headerH), sfLeft);
					}
				}
			}

			// Draw [隐藏/明文] & [刷新] buttons
			using (Font btnFont = new Font("Microsoft YaHei UI", 10f * s, FontStyle.Bold, GraphicsUnit.Pixel))
			using (StringFormat sfCenter = new StringFormat())
			{
				sfCenter.Alignment = StringAlignment.Center;
				sfCenter.LineAlignment = StringAlignment.Center;

				bool hoverMask = hoverId == 601;
				Color maskBg = _maskPasswords
					? Color.FromArgb(hoverMask ? 82 : 54, 245, 158, 11)
					: (hoverMask ? (isLight ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(40, 255, 255, 255)) : (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255)));
				Color maskBorder = _maskPasswords ? Color.FromArgb(245, 158, 11) : (hoverMask ? accentBright : divider);
				Color maskText = _maskPasswords ? (isLight ? Color.FromArgb(180, 83, 9) : Color.FromArgb(251, 191, 36)) : (hoverMask ? textPrimary : textSecondary);
				using (GraphicsPath p1 = DesktopTools.CreateRoundedRect(_btnToggleMask, 5.5f * s))
				using (SolidBrush b1 = new SolidBrush(maskBg))
				using (Pen pen1 = new Pen(maskBorder, 1f))
				using (SolidBrush tb1 = new SolidBrush(maskText))
				{
					g.FillPath(b1, p1);
					g.DrawPath(pen1, p1);
					g.DrawString(_maskPasswords ? "显示" : "隐藏", btnFont, tb1, _btnToggleMask, sfCenter);
				}

				bool hoverRefresh = hoverId == 602;
				Color refBg = hoverRefresh
					? (isLight ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(40, 255, 255, 255))
					: (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255));
				using (GraphicsPath p2 = DesktopTools.CreateRoundedRect(_btnRefresh, 5.5f * s))
				using (SolidBrush b2 = new SolidBrush(refBg))
				using (Pen pen2 = new Pen(hoverRefresh ? accentBright : divider, 1f))
				using (SolidBrush tb2 = new SolidBrush(hoverRefresh ? textPrimary : textSecondary))
				{
					g.FillPath(b2, p2);
					g.DrawPath(pen2, p2);
					g.DrawString("刷新", btnFont, tb2, _btnRefresh, sfCenter);
				}
			}

			y += headerH + 6f * s;

			// Empty or error state
			if (_allProfiles.Count == 0)
			{
				RectangleF emptyRect = new RectangleF(x, y, innerW, 56f * s);
				Color emptyBg = isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(16, 255, 255, 255);
				using (GraphicsPath ep = DesktopTools.CreateRoundedRect(emptyRect, 8f * s))
				using (SolidBrush eb = new SolidBrush(emptyBg))
				using (Pen epen = new Pen(divider, 1f))
				{
					epen.DashStyle = DashStyle.Dash;
					g.FillPath(eb, ep);
					g.DrawPath(epen, ep);
				}
				string msg = string.IsNullOrEmpty(_statusMessage) ? "本机暂无已保存的 Wi-Fi 记录" : _statusMessage;
				using (Font ef = new Font("Microsoft YaHei UI", 10.8f * s, FontStyle.Regular, GraphicsUnit.Pixel))
				using (SolidBrush etb = new SolidBrush(textSecondary))
				using (StringFormat esf = new StringFormat())
				{
					esf.Alignment = StringAlignment.Center;
					esf.LineAlignment = StringAlignment.Center;
					g.DrawString(msg, ef, etb, emptyRect, esf);
				}
				return;
			}

			// Current Connected Wi-Fi Hero Card OR compact disconnected bar
			if (_connectedProfile != null)
			{
				float cardH = 52f * s;
				_currentCardRect = new RectangleF(x, y, innerW, cardH);
				bool hoverCur = hoverId == 603;

				Color bgStart = isLight
					? Color.FromArgb(hoverCur ? 38 : 26, 16, 185, 129)
					: Color.FromArgb(hoverCur ? 54 : 38, 16, 185, 129);
				Color bgEnd = isLight
					? Color.FromArgb(hoverCur ? 28 : 18, 14, 165, 233)
					: Color.FromArgb(hoverCur ? 44 : 28, 14, 165, 233);
				Color borderCol = hoverCur
					? Color.FromArgb(200, 52, 211, 153)
					: Color.FromArgb(isLight ? 120 : 135, 16, 185, 129);

				using (GraphicsPath cp = DesktopTools.CreateRoundedRect(_currentCardRect, 8f * s))
				using (LinearGradientBrush cb = new LinearGradientBrush(_currentCardRect, bgStart, bgEnd, LinearGradientMode.Horizontal))
				using (Pen cpen = new Pen(borderCol, 1f))
				{
					g.FillPath(cb, cp);
					g.DrawPath(cpen, cp);
				}

				// Line 1: [已连接] SSID ... [92%] [WPA2]
				float row1Y = _currentCardRect.Y + 5f * s;
				float row1H = 20f * s;
				float badgeW = 46f * s;
				RectangleF connBadge = new RectangleF(_currentCardRect.X + 8f * s, row1Y + 2f * s, badgeW, 16f * s);
				using (GraphicsPath bp = DesktopTools.CreateRoundedRect(connBadge, 4f * s))
				using (SolidBrush bb = new SolidBrush(Color.FromArgb(isLight ? 210 : 195, 16, 185, 129)))
				using (Font bf = new Font("Microsoft YaHei UI", 9.2f * s, FontStyle.Bold, GraphicsUnit.Pixel))
				using (StringFormat bsf = new StringFormat())
				{
					bsf.Alignment = StringAlignment.Center;
					bsf.LineAlignment = StringAlignment.Center;
					g.FillPath(bb, bp);
					g.DrawString("当前连接", bf, Brushes.White, connBadge, bsf);
				}

				float rightEdge = _currentCardRect.Right - 8f * s;
				// Auth tag on right
				if (!string.IsNullOrEmpty(_connectedProfile.AuthLabel))
				{
					using (Font af = new Font("Microsoft YaHei UI", 9f * s, FontStyle.Bold, GraphicsUnit.Pixel))
					{
						float aw = Math.Max(30f * s, g.MeasureString(_connectedProfile.AuthLabel, af).Width + 8f * s);
						RectangleF authRect = new RectangleF(rightEdge - aw, row1Y + 2f * s, aw, 16f * s);
						using (GraphicsPath ap = DesktopTools.CreateRoundedRect(authRect, 4f * s))
						using (SolidBrush ab = new SolidBrush(isLight ? Color.FromArgb(18, 15, 23, 42) : Color.FromArgb(28, 255, 255, 255)))
						using (SolidBrush atb = new SolidBrush(textSecondary))
						using (StringFormat asf = new StringFormat())
						{
							asf.Alignment = StringAlignment.Center;
							asf.LineAlignment = StringAlignment.Center;
							g.FillPath(ab, ap);
							g.DrawString(_connectedProfile.AuthLabel, af, atb, authRect, asf);
						}
						rightEdge = authRect.Left - 5f * s;
					}
				}
				// Signal strength %
				if (_connectedProfile.SignalQuality > 0)
				{
					string sigText = _connectedProfile.SignalQuality + "%";
					using (Font sfSig = new Font("Microsoft YaHei UI", 9.5f * s, FontStyle.Bold, GraphicsUnit.Pixel))
					using (SolidBrush sbSig = new SolidBrush(isLight ? Color.FromArgb(5, 150, 105) : Color.FromArgb(52, 211, 153)))
					using (StringFormat fmtSig = new StringFormat())
					{
						float sw = g.MeasureString(sigText, sfSig).Width + 2f * s;
						fmtSig.Alignment = StringAlignment.Far;
						fmtSig.LineAlignment = StringAlignment.Center;
						g.DrawString(sigText, sfSig, sbSig, new RectangleF(rightEdge - sw, row1Y, sw, row1H), fmtSig);
						rightEdge -= sw + 4f * s;
					}
				}

				// Connected SSID name
				float ssidLeft = connBadge.Right + 6f * s;
				float ssidW = Math.Max(30f * s, rightEdge - ssidLeft);
				using (Font ssidFont = new Font("Microsoft YaHei UI", 11.2f * s, FontStyle.Bold, GraphicsUnit.Pixel))
				using (SolidBrush ssidBrush = new SolidBrush(textPrimary))
				using (StringFormat ssidFmt = new StringFormat())
				{
					ssidFmt.LineAlignment = StringAlignment.Center;
					ssidFmt.FormatFlags = StringFormatFlags.NoWrap;
					ssidFmt.Trimming = StringTrimming.EllipsisCharacter;
					g.DrawString(_connectedProfile.Ssid, ssidFont, ssidBrush, new RectangleF(ssidLeft, row1Y, ssidW, row1H), ssidFmt);
				}

				// Line 2: Password + [复制] button
				float row2Y = _currentCardRect.Y + 26f * s;
				float row2H = 21f * s;
				float copyW = _connectedProfile.HasPassword ? (44f * s) : 0f;
				if (_connectedProfile.HasPassword)
				{
					_btnCopyCurrent = new RectangleF(_currentCardRect.Right - 8f * s - copyW, row2Y + 1f * s, copyW, row2H - 2f * s);
					using (GraphicsPath cpBtn = DesktopTools.CreateRoundedRect(_btnCopyCurrent, 5f * s))
					using (LinearGradientBrush cbBtn = new LinearGradientBrush(_btnCopyCurrent,
						hoverCur ? Color.FromArgb(52, 211, 153) : Color.FromArgb(16, 185, 129),
						hoverCur ? Color.FromArgb(56, 189, 248) : Color.FromArgb(14, 165, 233),
						LinearGradientMode.Horizontal))
					using (Font cf = new Font("Microsoft YaHei UI", 9.8f * s, FontStyle.Bold, GraphicsUnit.Pixel))
					using (StringFormat csf = new StringFormat())
					{
						csf.Alignment = StringAlignment.Center;
						csf.LineAlignment = StringAlignment.Center;
						g.FillPath(cbBtn, cpBtn);
						g.DrawString("复制", cf, Brushes.White, _btnCopyCurrent, csf);
					}
				}

				bool pwdMuted;
				string pwdDisplay = GetPasswordDisplayText(_connectedProfile, out pwdMuted);
				float pwdLeft = _currentCardRect.X + 8f * s;
				float pwdRight = (_connectedProfile.HasPassword ? (_btnCopyCurrent.Left - 6f * s) : (_currentCardRect.Right - 8f * s));
				using (Font lblFont = new Font("Microsoft YaHei UI", 10.2f * s, FontStyle.Regular, GraphicsUnit.Pixel))
				using (SolidBrush lblBrush = new SolidBrush(textSecondary))
				using (StringFormat lsf = new StringFormat())
				{
					lsf.LineAlignment = StringAlignment.Center;
					lsf.FormatFlags = StringFormatFlags.NoWrap;
					string prefix = "密码：";
					float pw = g.MeasureString(prefix, lblFont).Width;
					g.DrawString(prefix, lblFont, lblBrush, new RectangleF(pwdLeft, row2Y, pw + 2f * s, row2H), lsf);
					pwdLeft += pw - 1f * s;
				}
				string pwdFontName = pwdMuted ? "Microsoft YaHei UI" : "Consolas";
				float pwdFontSize = pwdMuted ? (10.2f * s) : (11.5f * s);
				using (Font pwdFont = new Font(pwdFontName, pwdFontSize, pwdMuted ? FontStyle.Regular : FontStyle.Bold, GraphicsUnit.Pixel))
				using (SolidBrush pwdBrush = new SolidBrush(pwdMuted ? textSecondary : (isLight ? Color.FromArgb(5, 120, 87) : Color.FromArgb(110, 231, 183))))
				using (StringFormat psf = new StringFormat())
				{
					psf.LineAlignment = StringAlignment.Center;
					psf.FormatFlags = StringFormatFlags.NoWrap;
					psf.Trimming = StringTrimming.EllipsisCharacter;
					g.DrawString(pwdDisplay, pwdFont, pwdBrush, new RectangleF(pwdLeft, row2Y, Math.Max(20f * s, pwdRight - pwdLeft), row2H), psf);
				}

				y += cardH + 4f * s;
			}
			else
			{
				// Compact disconnected banner
				float banH = 20f * s;
				RectangleF banRect = new RectangleF(x, y, innerW, banH);
				using (GraphicsPath bp = DesktopTools.CreateRoundedRect(banRect, 5f * s))
				using (SolidBrush bb = new SolidBrush(isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(16, 255, 255, 255)))
				{
					g.FillPath(bb, bp);
				}
				using (Font bf = new Font("Microsoft YaHei UI", 9.8f * s, FontStyle.Regular, GraphicsUnit.Pixel))
				using (SolidBrush btb = new SolidBrush(isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184)))
				using (StringFormat bsf = new StringFormat())
				{
					bsf.LineAlignment = StringAlignment.Center;
					bsf.FormatFlags = StringFormatFlags.NoWrap;
					bsf.Trimming = StringTrimming.EllipsisCharacter;
					g.DrawString("当前未连接 Wi-Fi · 以下为本机已保存的 Wi-Fi 与密码", bf, btb, new RectangleF(banRect.X + 7f * s, banRect.Y, banRect.Width - 14f * s, banRect.Height), bsf);
				}
				y += banH + 4f * s;
			}

			// History list section
			if (_historyProfiles.Count == 0)
			{
				using (Font nf = new Font("Microsoft YaHei UI", 10f * s, FontStyle.Regular, GraphicsUnit.Pixel))
				using (SolidBrush nb = new SolidBrush(isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184)))
				using (StringFormat nsf = new StringFormat())
				{
					nsf.Alignment = StringAlignment.Center;
					nsf.LineAlignment = StringAlignment.Center;
					g.DrawString("暂无其他历史连接过的 Wi-Fi", nf, nb, new RectangleF(x, y, innerW, 20f * s), nsf);
				}
				return;
			}

			// Subheader
			float subH = 18f * s;
			using (Font subFont = new Font("Microsoft YaHei UI", 10f * s, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush subBrush = new SolidBrush(textSecondary))
			using (StringFormat subSf = new StringFormat())
			{
				subSf.LineAlignment = StringAlignment.Center;
				subSf.FormatFlags = StringFormatFlags.NoWrap;
				string subTitle = (_connectedProfile != null ? "其他历史 Wi-Fi（" : "本机连接过的 Wi-Fi（") + _historyProfiles.Count + "）";
				g.DrawString(subTitle, subFont, subBrush, new RectangleF(x + 2f * s, y, innerW - 60f * s, subH), subSf);
			}
			if (_historyProfiles.Count > 4)
			{
				using (Font hintFont = new Font("Microsoft YaHei UI", 9.2f * s, FontStyle.Regular, GraphicsUnit.Pixel))
				using (SolidBrush hintBrush = new SolidBrush(isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184)))
				using (StringFormat hintSf = new StringFormat())
				{
					hintSf.Alignment = StringAlignment.Far;
					hintSf.LineAlignment = StringAlignment.Center;
					g.DrawString("滚轮滚动", hintFont, hintBrush, new RectangleF(x, y, innerW - 2f * s, subH), hintSf);
				}
			}
			y += subH + 4f * s;

			// Scrollable viewport for history rows
			float rowH = 42f * s;
			float rowGap = 4f * s;
			int maxVis = Math.Min(_historyProfiles.Count, 4);
			float viewH = maxVis * rowH + (maxVis - 1) * rowGap;
			float totalContentH = _historyProfiles.Count * rowH + (_historyProfiles.Count - 1) * rowGap;
			bool needScroll = totalContentH > viewH + 0.5f;
			_maxScrollY = needScroll ? ((totalContentH - viewH) / s) : 0f;
			if (_scrollY > _maxScrollY)
			{
				_scrollY = _maxScrollY;
			}
			if (_scrollY < 0f)
			{
				_scrollY = 0f;
			}

			_listViewportRect = new RectangleF(x, y, innerW, viewH);
			float scrollBarSpace = needScroll ? (7f * s) : 0f;
			float rowW = innerW - scrollBarSpace;

			GraphicsState savedState = g.Save();
			g.SetClip(_listViewportRect);
			try
			{
				float scrollPx = _scrollY * s;
				for (int i = 0; i < _historyProfiles.Count; i++)
				{
					float ry = y + (float)i * (rowH + rowGap) - scrollPx;
					if (ry + rowH < _listViewportRect.Top - 2f || ry > _listViewportRect.Bottom + 2f)
					{
						continue;
					}
					WifiProfileEntry item = _historyProfiles[i];
					RectangleF rRect = new RectangleF(x, ry, rowW, rowH);
					bool isHover = hoverId == 700 + i;

					Color rowBg = isHover
						? (isLight ? Color.FromArgb(22, 15, 23, 42) : Color.FromArgb(34, 255, 255, 255))
						: (isLight ? Color.FromArgb(10, 15, 23, 42) : Color.FromArgb(15, 255, 255, 255));
					Color rowBorder = isHover ? accentBright : divider;

					using (GraphicsPath rp = DesktopTools.CreateRoundedRect(rRect, 7f * s))
					using (SolidBrush rb = new SolidBrush(rowBg))
					using (Pen rpen = new Pen(rowBorder, 1f))
					{
						g.FillPath(rb, rp);
						g.DrawPath(rpen, rp);
					}

					// Mini wifi icon on left top
					DrawMiniWifiIcon(g, rRect.X + 8f * s, rRect.Y + 6.5f * s, 11f * s, isHover ? accentBright : textSecondary, s);

					// Auth badge on top right
					float topRight = rRect.Right - 7f * s;
					if (!string.IsNullOrEmpty(item.AuthLabel))
					{
						using (Font af = new Font("Microsoft YaHei UI", 8.8f * s, FontStyle.Bold, GraphicsUnit.Pixel))
						{
							float aw = Math.Max(28f * s, g.MeasureString(item.AuthLabel, af).Width + 7f * s);
							RectangleF aRect = new RectangleF(topRight - aw, rRect.Y + 4.5f * s, aw, 14.5f * s);
							using (GraphicsPath ap = DesktopTools.CreateRoundedRect(aRect, 3.5f * s))
							using (SolidBrush ab = new SolidBrush(isLight ? Color.FromArgb(14, 15, 23, 42) : Color.FromArgb(24, 255, 255, 255)))
							using (SolidBrush atb = new SolidBrush(isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184)))
							using (StringFormat asf = new StringFormat())
							{
								asf.Alignment = StringAlignment.Center;
								asf.LineAlignment = StringAlignment.Center;
								g.FillPath(ab, ap);
								g.DrawString(item.AuthLabel, af, atb, aRect, asf);
							}
							topRight = aRect.Left - 5f * s;
						}
					}

					// SSID on top line
					float sLeft = rRect.X + 23f * s;
					using (Font sf = new Font("Microsoft YaHei UI", 10.6f * s, FontStyle.Bold, GraphicsUnit.Pixel))
					using (SolidBrush sb = new SolidBrush(isHover ? textPrimary : textPrimary))
					using (StringFormat sfmt = new StringFormat())
					{
						sfmt.LineAlignment = StringAlignment.Center;
						sfmt.FormatFlags = StringFormatFlags.NoWrap;
						sfmt.Trimming = StringTrimming.EllipsisCharacter;
						g.DrawString(item.Ssid, sf, sb, new RectangleF(sLeft, rRect.Y + 3f * s, Math.Max(24f * s, topRight - sLeft), 18f * s), sfmt);
					}

					// Bottom line: Password + [复制] pill
					RectangleF copyRect = RectangleF.Empty;
					float botRight = rRect.Right - 7f * s;
					if (item.HasPassword)
					{
						float cw = 38f * s;
						float ch = 16.5f * s;
						copyRect = new RectangleF(botRight - cw, rRect.Y + 22f * s, cw, ch);
						Color cBg = isHover ? Color.FromArgb(220, accent) : Color.FromArgb(isLight ? 24 : 38, accent);
						Color cTxt = isHover ? Color.White : accentBright;
						using (GraphicsPath cp = DesktopTools.CreateRoundedRect(copyRect, 4.5f * s))
						using (SolidBrush cb = new SolidBrush(cBg))
						using (Pen cpen = new Pen(isHover ? accentBright : Color.FromArgb(90, accentBright), 1f))
						using (Font cf = new Font("Microsoft YaHei UI", 9.2f * s, FontStyle.Bold, GraphicsUnit.Pixel))
						using (SolidBrush ctb = new SolidBrush(cTxt))
						using (StringFormat csf = new StringFormat())
						{
							csf.Alignment = StringAlignment.Center;
							csf.LineAlignment = StringAlignment.Center;
							g.FillPath(cb, cp);
							g.DrawPath(cpen, cp);
							g.DrawString("复制", cf, ctb, copyRect, csf);
						}
						botRight = copyRect.Left - 6f * s;
					}

					bool isMuted;
					string pwdText = GetPasswordDisplayText(item, out isMuted);
					string pFontName = isMuted ? "Microsoft YaHei UI" : "Consolas";
					float pFontSize = isMuted ? (9.8f * s) : (10.8f * s);
					Color pColor = isMuted
						? (isLight ? Color.FromArgb(115, 128, 148) : Color.FromArgb(148, 163, 184))
						: (isHover ? accentBright : (isLight ? Color.FromArgb(30, 64, 175) : Color.FromArgb(147, 197, 253)));
					using (Font pf = new Font(pFontName, pFontSize, isMuted ? FontStyle.Regular : FontStyle.Bold, GraphicsUnit.Pixel))
					using (SolidBrush pb = new SolidBrush(pColor))
					using (StringFormat pfmt = new StringFormat())
					{
						pfmt.LineAlignment = StringAlignment.Center;
						pfmt.FormatFlags = StringFormatFlags.NoWrap;
						pfmt.Trimming = StringTrimming.EllipsisCharacter;
						g.DrawString(pwdText, pf, pb, new RectangleF(sLeft, rRect.Y + 21f * s, Math.Max(24f * s, botRight - sLeft), 18f * s), pfmt);
					}

					_rowRects.Add(rRect);
					_rowCopyRects.Add(copyRect);
					_rowProfileIndices.Add(i);
				}
			}
			finally
			{
				g.Restore(savedState);
			}

			// Thin custom scrollbar when needed
			if (needScroll && _maxScrollY > 0.1f)
			{
				float trackW = 3.5f * s;
				RectangleF trackRect = new RectangleF(x + innerW - trackW, y, trackW, viewH);
				float thumbH = Math.Max(22f * s, viewH * (viewH / totalContentH));
				float ratio = _scrollY / _maxScrollY;
				float thumbY = y + ratio * (viewH - thumbH);
				RectangleF thumbRect = new RectangleF(trackRect.X, thumbY, trackW, thumbH);
				using (GraphicsPath tp = DesktopTools.CreateRoundedRect(trackRect, trackW * 0.5f))
				using (SolidBrush tb = new SolidBrush(isLight ? Color.FromArgb(18, 15, 23, 42) : Color.FromArgb(22, 255, 255, 255)))
				{
					g.FillPath(tb, tp);
				}
				using (GraphicsPath hp = DesktopTools.CreateRoundedRect(thumbRect, trackW * 0.5f))
				using (SolidBrush hb = new SolidBrush(Color.FromArgb(145, accentBright)))
				{
					g.FillPath(hb, hp);
				}
			}
		}

		private static void DrawMiniWifiIcon(Graphics g, float x, float y, float sz, Color col, float s)
		{
			float cx = x + sz * 0.5f;
			float cy = y + sz * 0.82f;
			using (Pen pen = new Pen(col, Math.Max(1.05f, 1.15f * s)))
			using (SolidBrush brush = new SolidBrush(col))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				float r1 = sz * 0.62f;
				float r2 = sz * 0.36f;
				g.DrawArc(pen, cx - r1, cy - r1, r1 * 2f, r1 * 2f, 225f, 90f);
				g.DrawArc(pen, cx - r2, cy - r2, r2 * 2f, r2 * 2f, 225f, 90f);
				float d = Math.Max(1.8f, 1.8f * s);
				g.FillEllipse(brush, cx - d * 0.5f, cy - d * 0.5f, d, d);
			}
		}

		public static void DrawHeaderWifiIcon(Graphics g, RectangleF r, Color color, float s)
		{
			float cx = r.X + r.Width * 0.5f;
			float cy = r.Y + r.Height * 0.5f + 3.6f * s;
			using (Pen pen = new Pen(color, Math.Max(1.25f, 1.35f * s)))
			using (SolidBrush brush = new SolidBrush(color))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				float r3 = 7.4f * s;
				float r2 = 4.9f * s;
				float r1 = 2.5f * s;
				g.DrawArc(pen, cx - r3, cy - r3, r3 * 2f, r3 * 2f, 226f, 88f);
				g.DrawArc(pen, cx - r2, cy - r2, r2 * 2f, r2 * 2f, 226f, 88f);
				g.DrawArc(pen, cx - r1, cy - r1, r1 * 2f, r1 * 2f, 226f, 88f);
				float dot = 1.9f * s;
				g.FillEllipse(brush, cx - dot * 0.5f, cy - dot * 0.5f, dot, dot);
			}
		}

		public static void DisposeAll()
		{
			_allProfiles.Clear();
			_historyProfiles.Clear();
			_connectedProfile = null;
			_loaded = false;
		}
	}
}
