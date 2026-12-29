using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal sealed class LanPeerInfo
	{
		public string Id;

		public string Nickname;

		public string MachineName;

		public string IpAddress;

		public int TcpPort;

		public DateTime LastSeenUtc;
	}

	internal sealed class LanOfferFile
	{
		public string FileName;

		public long Size;
	}

	internal static class LanFileTransferController
	{
		public static bool ShowLanTransferBtn = true;

		public const int DiscoveryUdpPort = 45831;

		public const int DefaultTcpPort = 45832;

		private const int PanelModeValue = 10;

		private const string DiscoveryMagic = "DFA_LAN1";

		private static readonly byte[] TransferMagic = Encoding.ASCII.GetBytes("DFATXN01");

		private static readonly string _instanceId = Guid.NewGuid().ToString("N").Substring(0, 12);

		private static string _nickname = "";

		private static string _saveDir = "";

		private static string _lastDirectIp = "";

		private static readonly object _peerLock = new object();

		private static readonly Dictionary<string, LanPeerInfo> _peersById = new Dictionary<string, LanPeerInfo>(StringComparer.OrdinalIgnoreCase);

		private static readonly List<LanPeerInfo> _peerSnapshot = new List<LanPeerInfo>();

		private static readonly object _serviceLock = new object();

		private static volatile bool _serviceRunning;

		private static UdpClient _udpListener;

		private static TcpListener _tcpListener;

		private static int _boundTcpPort = DefaultTcpPort;

		private static Thread _udpRecvThread;

		private static Thread _udpBeaconThread;

		private static Thread _tcpAcceptThread;

		private static string _cachedLocalIp = "";

		private static DateTime _lastLocalIpCheckUtc = DateTime.MinValue;

		private static List<KeyValuePair<IPAddress, IPAddress>> _cachedBroadcastTargets;

		private static DateTime _lastBroadcastCacheUtc = DateTime.MinValue;

		private static ManualResetEvent _beaconStopEvent;

		private static volatile bool _panelCurrentlyOpen;

		// Transfer state (shared with UI)
		private static readonly object _txLock = new object();

		private static volatile bool _txActive;

		private static volatile bool _txIsSending;

		private static volatile bool _txWaitingConfirm;

		private static volatile bool _txCancelFlag;

		private static string _txPeerName = "";

		private static string _txCurrentFile = "";

		private static int _txFileIndex;

		private static int _txFileCount;

		private static long _txDoneBytes;

		private static long _txTotalBytes;

		private static double _txSpeedBps;

		private static string _lastDoneNotice = "";

		private static DateTime _lastDoneUtc = DateTime.MinValue;

		// Panel layout & hit rects
		private static Form _ownerForm;

		private static Action<string> _redrawCallback;

		private static System.Windows.Forms.Timer _uiTimer;

		private static bool _lastIsLight;

		private static Color _lastAccent = Color.FromArgb(139, 92, 246);

		private static Color _lastAccentBright = Color.FromArgb(167, 139, 250);

		private static float _scrollY;

		private static float _maxScrollY;

		private static RectangleF _btnOpenDir;

		private static RectangleF _btnRefresh;

		private static RectangleF _btnEditNick;

		private static RectangleF _myProfileRect;

		private static RectangleF _btnCancelTx;

		private static RectangleF _btnDirectIp;

		private static RectangleF _listViewportRect;

		private static readonly List<RectangleF> _peerRowRects = new List<RectangleF>();

		private static readonly List<RectangleF> _peerSendRects = new List<RectangleF>();

		private static readonly List<string> _peerRowIds = new List<string>();

		private static FieldInfo _panelModeField;

		private static Type _panelModeType;

		private static MethodInfo _renderLayeredMethod;

		public static bool IsTransferActive
		{
			get
			{
				return _txActive;
			}
		}

		public static string MyNickname
		{
			get
			{
				if (string.IsNullOrEmpty(_nickname))
				{
					_nickname = CleanNickname(Environment.UserName);
					if (string.IsNullOrEmpty(_nickname))
					{
						_nickname = CleanNickname(Environment.MachineName);
					}
					if (string.IsNullOrEmpty(_nickname))
					{
						_nickname = "我的电脑";
					}
				}
				return _nickname;
			}
		}

		public static string SaveDirectory
		{
			get
			{
				if (string.IsNullOrWhiteSpace(_saveDir))
				{
					string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
					string downloads = Path.Combine(userProfile, "Downloads");
					if (!Directory.Exists(downloads))
					{
						downloads = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
					}
					_saveDir = Path.Combine(downloads, "桌面悬浮助手快传");
				}
				return _saveDir;
			}
		}

		public static int BoundTcpPort
		{
			get
			{
				return _boundTcpPort;
			}
		}

		public static string CleanNickname(string raw)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return "";
			}
			string s = raw.Trim().Replace("\r", "").Replace("\n", "").Replace("\t", " ");
			if (s.Length > 20)
			{
				s = s.Substring(0, 20).Trim();
			}
			return s;
		}

		public static void LoadSettings(RegistryKey key)
		{
			if (key == null)
			{
				ShowLanTransferBtn = true;
				return;
			}
			try
			{
				object v = key.GetValue("ShowLanTransferBtn", 1);
				ShowLanTransferBtn = Convert.ToInt32(v) != 0;
				string nick = key.GetValue("LanTransferNickname") as string;
				if (!string.IsNullOrWhiteSpace(nick))
				{
					_nickname = CleanNickname(nick);
				}
				string dir = key.GetValue("LanTransferSaveDir") as string;
				if (!string.IsNullOrWhiteSpace(dir))
				{
					_saveDir = dir.Trim();
				}
				string ip = key.GetValue("LanTransferLastIp") as string;
				if (!string.IsNullOrWhiteSpace(ip))
				{
					_lastDirectIp = ip.Trim();
				}
			}
			catch
			{
				ShowLanTransferBtn = true;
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
				key.SetValue("ShowLanTransferBtn", ShowLanTransferBtn ? 1 : 0, RegistryValueKind.DWord);
				key.SetValue("LanTransferNickname", MyNickname, RegistryValueKind.String);
				key.SetValue("LanTransferSaveDir", SaveDirectory, RegistryValueKind.String);
				if (!string.IsNullOrEmpty(_lastDirectIp))
				{
					key.SetValue("LanTransferLastIp", _lastDirectIp, RegistryValueKind.String);
				}
			}
			catch
			{
			}
		}

		private static void EnsureReflection(Form owner)
		{
			if (owner != null && _panelModeField == null)
			{
				Type t = owner.GetType();
				_panelModeField = t.GetField("_panelMode", BindingFlags.Instance | BindingFlags.NonPublic);
				if (_panelModeField != null)
				{
					_panelModeType = _panelModeField.FieldType;
				}
				_renderLayeredMethod = t.GetMethod("RenderLayered", BindingFlags.Instance | BindingFlags.NonPublic);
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

		private static void RequestUiRepaint(bool layoutChanged)
		{
			Form owner = _ownerForm;
			if (owner == null || owner.IsDisposed || !owner.IsHandleCreated)
			{
				return;
			}
			try
			{
				owner.BeginInvoke((MethodInvoker)delegate
				{
					try
					{
						if (owner.IsDisposed)
						{
							return;
						}
						if (layoutChanged && _redrawCallback != null)
						{
							_redrawCallback("redraw");
						}
						else if (_renderLayeredMethod != null)
						{
							_renderLayeredMethod.Invoke(owner, null);
						}
					}
					catch
					{
					}
				});
			}
			catch
			{
			}
		}

		private static void ShowToastOnUi(string text, Color swatch)
		{
			Form owner = _ownerForm;
			if (owner == null || owner.IsDisposed || !owner.IsHandleCreated)
			{
				return;
			}
			try
			{
				owner.BeginInvoke((MethodInvoker)delegate
				{
					DesktopTools.ShowToast(text, swatch);
				});
			}
			catch
			{
			}
		}

		public static void SyncWithPanelState(Form owner)
		{
			if (owner != null)
			{
				_ownerForm = owner;
				EnsureReflection(owner);
			}
			if (ShowLanTransferBtn && !_serviceRunning)
			{
				StartNetworkService();
			}
			else if (!ShowLanTransferBtn && _serviceRunning && !_txActive)
			{
				StopNetworkService();
			}

			bool open = IsPanelOpen(owner);
			_panelCurrentlyOpen = open;
			if (open)
			{
				EnsureUiTimerRunning();
			}
			else
			{
				_scrollY = 0f;
				StopUiTimer();
			}
		}

		private static void EnsureUiTimerRunning()
		{
			if (_uiTimer == null)
			{
				_uiTimer = new System.Windows.Forms.Timer();
				_uiTimer.Interval = 250;
				_uiTimer.Tick += delegate
				{
					if (_ownerForm == null || _ownerForm.IsDisposed || !IsPanelOpen(_ownerForm))
					{
						StopUiTimer();
						return;
					}
					bool peersChanged = PruneExpiredPeers();
					if (peersChanged)
					{
						if (_redrawCallback != null)
						{
							_redrawCallback("redraw");
						}
					}
					else if (_txActive)
					{
						if (_renderLayeredMethod != null)
						{
							try
							{
								_renderLayeredMethod.Invoke(_ownerForm, null);
							}
							catch
							{
							}
						}
					}
				};
			}
			if (!_uiTimer.Enabled)
			{
				_uiTimer.Start();
			}
		}

		private static void StopUiTimer()
		{
			if (_uiTimer != null && _uiTimer.Enabled)
			{
				_uiTimer.Stop();
			}
		}

		public static void ToggleFromHeaderButton(Form owner, Action<string> redrawCallback)
		{
			_ownerForm = owner;
			_redrawCallback = redrawCallback;
			if (IsPanelOpen(owner))
			{
				SetPanelMode(owner, 0, redrawCallback);
				return;
			}
			_scrollY = 0f;
			StartNetworkService();
			BroadcastHelloAsync();
			SetPanelMode(owner, PanelModeValue, redrawCallback);
			EnsureUiTimerRunning();
		}

		// ======================== Network Service (UDP Discovery + TCP Transfer) ========================

		public static void StartNetworkService()
		{
			lock (_serviceLock)
			{
				if (_serviceRunning)
				{
					return;
				}
				_serviceRunning = true;

				// 1. Start TCP listener (prefer DefaultTcpPort, fallback to ephemeral port)
				try
				{
					_tcpListener = new TcpListener(IPAddress.Any, DefaultTcpPort);
					_tcpListener.Start();
					_boundTcpPort = DefaultTcpPort;
				}
				catch
				{
					try
					{
						_tcpListener = new TcpListener(IPAddress.Any, 0);
						_tcpListener.Start();
						_boundTcpPort = ((IPEndPoint)_tcpListener.LocalEndpoint).Port;
					}
					catch
					{
						_tcpListener = null;
					}
				}

				if (_tcpListener != null)
				{
					_tcpAcceptThread = new Thread(TcpAcceptLoop);
					_tcpAcceptThread.IsBackground = true;
					_tcpAcceptThread.Name = "LanTransferTcpAccept";
					_tcpAcceptThread.Start();
				}

				// 2. Start UDP discovery listener with ReuseAddress
				try
				{
					UdpClient udp = new UdpClient();
					udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
					udp.ExclusiveAddressUse = false;
					udp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryUdpPort));
					udp.EnableBroadcast = true;
					try
					{
						// Ignore ICMP Port Unreachable SIO_UDP_CONNRESET on Windows
						udp.Client.IOControl(-1744830452, new byte[4], null);
					}
					catch
					{
					}
					_udpListener = udp;
				}
				catch
				{
					_udpListener = null;
				}

				if (_udpListener != null)
				{
					_udpRecvThread = new Thread(UdpReceiveLoop);
					_udpRecvThread.IsBackground = true;
					_udpRecvThread.Name = "LanTransferUdpRecv";
					_udpRecvThread.Start();
				}

				if (_beaconStopEvent != null)
				{
					try { _beaconStopEvent.Dispose(); } catch { }
				}
				_beaconStopEvent = new ManualResetEvent(false);
				_udpBeaconThread = new Thread(UdpBeaconLoop);
				_udpBeaconThread.IsBackground = true;
				_udpBeaconThread.Name = "LanTransferUdpBeacon";
				_udpBeaconThread.Start();
			}
		}

		public static void StopNetworkService()
		{
			lock (_serviceLock)
			{
				if (!_serviceRunning)
				{
					return;
				}
				_serviceRunning = false;
				if (_beaconStopEvent != null)
				{
					try { _beaconStopEvent.Set(); } catch { }
				}
				try
				{
					SendByeBroadcast();
				}
				catch
				{
				}
				try
				{
					if (_udpListener != null)
					{
						_udpListener.Close();
					}
				}
				catch
				{
				}
				_udpListener = null;

				try
				{
					if (_tcpListener != null)
					{
						_tcpListener.Stop();
					}
				}
				catch
				{
				}
				_tcpListener = null;
			}
			lock (_peerLock)
			{
				_peersById.Clear();
			}
		}

		private static string BuildDiscoveryPacket(string verb)
		{
			string nickB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(MyNickname));
			string hostB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(Environment.MachineName ?? ""));
			return DiscoveryMagic + "|" + verb + "|" + _instanceId + "|" + _boundTcpPort + "|" + nickB64 + "|" + hostB64;
		}

		public static void BroadcastHelloAsync()
		{
			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					SendDiscoveryBroadcast("HELLO");
				}
				catch
				{
				}
			});
		}

		private static void SendByeBroadcast()
		{
			byte[] data = Encoding.UTF8.GetBytes(DiscoveryMagic + "|BYE|" + _instanceId);
			SendUdpToAllLanSubnets(data);
		}

		private static void SendDiscoveryBroadcast(string verb)
		{
			byte[] data = Encoding.UTF8.GetBytes(BuildDiscoveryPacket(verb));
			SendUdpToAllLanSubnets(data);
		}

		private static void SendUdpToAllLanSubnets(byte[] data)
		{
			List<KeyValuePair<IPAddress, IPAddress>> targets = GetLanBroadcastTargets();
			for (int i = 0; i < targets.Count; i++)
			{
				try
				{
					using (UdpClient sender = new UdpClient(new IPEndPoint(targets[i].Key, 0)))
					{
						sender.EnableBroadcast = true;
						sender.Send(data, data.Length, new IPEndPoint(targets[i].Value, DiscoveryUdpPort));
					}
				}
				catch
				{
				}
			}
			// Also send generic 255.255.255.255 fallback
			try
			{
				using (UdpClient fallback = new UdpClient())
				{
					fallback.EnableBroadcast = true;
					fallback.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryUdpPort));
				}
			}
			catch
			{
			}
		}

		private static List<KeyValuePair<IPAddress, IPAddress>> GetLanBroadcastTargets()
		{
			if (_cachedBroadcastTargets != null && (DateTime.UtcNow - _lastBroadcastCacheUtc).TotalSeconds < 30.0)
			{
				return _cachedBroadcastTargets;
			}
			List<KeyValuePair<IPAddress, IPAddress>> list = new List<KeyValuePair<IPAddress, IPAddress>>();
			HashSet<string> seen = new HashSet<string>();
			try
			{
				NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
				for (int i = 0; i < nics.Length; i++)
				{
					NetworkInterface nic = nics[i];
					if (nic.OperationalStatus != OperationalStatus.Up) continue;
					if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
					if (IsVirtualOrTunAdapter(nic)) continue;

					IPInterfaceProperties props = nic.GetIPProperties();
					for (int j = 0; j < props.UnicastAddresses.Count; j++)
					{
						UnicastIPAddressInformation ua = props.UnicastAddresses[j];
						if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
						byte[] ipBytes = ua.Address.GetAddressBytes();
						if (ipBytes[0] == 127 || (ipBytes[0] == 169 && ipBytes[1] == 254) || (ipBytes[0] == 198 && ipBytes[1] == 18)) continue;

						IPAddress bcast = IPAddress.Broadcast;
						if (ua.IPv4Mask != null)
						{
							byte[] maskBytes = ua.IPv4Mask.GetAddressBytes();
							if (maskBytes.Length == 4)
							{
								byte[] bcBytes = new byte[4];
								for (int b = 0; b < 4; b++)
								{
									bcBytes[b] = (byte)(ipBytes[b] | (byte)(~maskBytes[b]));
								}
								bcast = new IPAddress(bcBytes);
							}
						}
						string key = ua.Address.ToString() + "->" + bcast.ToString();
						if (seen.Add(key))
						{
							list.Add(new KeyValuePair<IPAddress, IPAddress>(ua.Address, bcast));
						}
					}
				}
			}
			catch
			{
			}
			_cachedBroadcastTargets = list;
			_lastBroadcastCacheUtc = DateTime.UtcNow;
			return list;
		}

		private static bool IsVirtualOrTunAdapter(NetworkInterface nic)
		{
			string d = ((nic.Description ?? "") + " " + (nic.Name ?? "")).ToLowerInvariant();
			return d.Contains("clash") || d.Contains("mihomo") || d.Contains("wintun") || d.Contains("sing-box")
				|| d.Contains("meta") || d.Contains("vmware") || d.Contains("virtualbox") || d.Contains("vethernet")
				|| d.Contains("hyper-v") || d.Contains("zerotier") || d.Contains("tailscale") || d.Contains("tap-windows");
		}

		public static string GetPrimaryLocalIp()
		{
			if (!string.IsNullOrEmpty(_cachedLocalIp) && (DateTime.UtcNow - _lastLocalIpCheckUtc).TotalSeconds < 5.0)
			{
				return _cachedLocalIp;
			}
			_lastLocalIpCheckUtc = DateTime.UtcNow;
			string best = "";
			int bestScore = -1;
			try
			{
				NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
				for (int i = 0; i < nics.Length; i++)
				{
					NetworkInterface nic = nics[i];
					if (nic.OperationalStatus != OperationalStatus.Up) continue;
					if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
					bool isVirtual = IsVirtualOrTunAdapter(nic);
					IPInterfaceProperties props = nic.GetIPProperties();
					bool hasGateway = props.GatewayAddresses != null && props.GatewayAddresses.Count > 0;
					for (int j = 0; j < props.UnicastAddresses.Count; j++)
					{
						UnicastIPAddressInformation ua = props.UnicastAddresses[j];
						if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
						byte[] b = ua.Address.GetAddressBytes();
						if (b[0] == 127 || (b[0] == 169 && b[1] == 254)) continue;
						if (b[0] == 198 && b[1] == 18) continue; // Clash TUN fake-ip range

						int score = 10;
						if (!isVirtual) score += 50;
						if (hasGateway) score += 30;
						if (b[0] == 192 && b[1] == 168) score += 20;
						else if (b[0] == 10) score += 15;
						else if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) score += 15;
						if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
						{
							score += 10;
						}
						if (score > bestScore)
						{
							bestScore = score;
							best = ua.Address.ToString();
						}
					}
				}
			}
			catch
			{
			}
			_cachedLocalIp = string.IsNullOrEmpty(best) ? "127.0.0.1" : best;
			return _cachedLocalIp;
		}

		private static void UdpBeaconLoop()
		{
			while (_serviceRunning)
			{
				try
				{
					SendDiscoveryBroadcast("HELLO");
				}
				catch
				{
				}
				int waitMs = _panelCurrentlyOpen ? 3000 : 8000;
				ManualResetEvent evt = _beaconStopEvent;
				if (evt == null)
				{
					break;
				}
				try
				{
					if (evt.WaitOne(waitMs))
					{
						break;
					}
				}
				catch
				{
					break;
				}
			}
		}

		private static void UdpReceiveLoop()
		{
			while (_serviceRunning && _udpListener != null)
			{
				try
				{
					IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
					byte[] bytes = _udpListener.Receive(ref remote);
					if (bytes == null || bytes.Length < 10) continue;
					string msg = Encoding.UTF8.GetString(bytes);
					HandleDiscoveryMessage(msg, remote);
				}
				catch (SocketException)
				{
					if (!_serviceRunning) break;
					Thread.Sleep(120);
				}
				catch (ObjectDisposedException)
				{
					break;
				}
				catch
				{
					if (!_serviceRunning) break;
					Thread.Sleep(120);
				}
			}
		}

		private static void HandleDiscoveryMessage(string msg, IPEndPoint remote)
		{
			string[] parts = msg.Split('|');
			if (parts.Length < 3 || parts[0] != DiscoveryMagic)
			{
				return;
			}
			string verb = parts[1];
			string peerId = parts[2];
			if (string.IsNullOrEmpty(peerId) || string.Equals(peerId, _instanceId, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			if (verb == "BYE")
			{
				bool removed = false;
				lock (_peerLock)
				{
					removed = _peersById.Remove(peerId);
				}
				if (removed)
				{
					RequestUiRepaint(true);
				}
				return;
			}

			if ((verb == "HELLO" || verb == "REPLY") && parts.Length >= 6)
			{
				int tcpPort;
				if (!int.TryParse(parts[3], out tcpPort) || tcpPort <= 0 || tcpPort > 65535)
				{
					tcpPort = DefaultTcpPort;
				}
				string nick = DecodeBase64Safe(parts[4], "局域网用户");
				string host = DecodeBase64Safe(parts[5], "");
				string ipStr = remote.Address.ToString();

				bool structuralChange = false;
				lock (_peerLock)
				{
					LanPeerInfo existing;
					if (_peersById.TryGetValue(peerId, out existing))
					{
						if (existing.Nickname != nick || existing.IpAddress != ipStr || existing.TcpPort != tcpPort)
						{
							structuralChange = true;
						}
						existing.Nickname = nick;
						existing.MachineName = host;
						existing.IpAddress = ipStr;
						existing.TcpPort = tcpPort;
						existing.LastSeenUtc = DateTime.UtcNow;
					}
					else
					{
						LanPeerInfo info = new LanPeerInfo();
						info.Id = peerId;
						info.Nickname = nick;
						info.MachineName = host;
						info.IpAddress = ipStr;
						info.TcpPort = tcpPort;
						info.LastSeenUtc = DateTime.UtcNow;
						_peersById[peerId] = info;
						structuralChange = true;
					}
				}

				if (verb == "HELLO")
				{
					// Immediate unicast reply so peer discovers us instantly
					try
					{
						byte[] reply = Encoding.UTF8.GetBytes(BuildDiscoveryPacket("REPLY"));
						using (UdpClient uc = new UdpClient())
						{
							uc.Send(reply, reply.Length, new IPEndPoint(remote.Address, DiscoveryUdpPort));
						}
					}
					catch
					{
					}
				}

				if (structuralChange)
				{
					RequestUiRepaint(true);
				}
			}
		}

		private static bool PruneExpiredPeers()
		{
			bool removed = false;
			DateTime cutoff = DateTime.UtcNow.AddSeconds(-25.0);
			lock (_peerLock)
			{
				List<string> dead = null;
				foreach (KeyValuePair<string, LanPeerInfo> kv in _peersById)
				{
					if (kv.Value.LastSeenUtc < cutoff)
					{
						if (dead == null) dead = new List<string>();
						dead.Add(kv.Key);
					}
				}
				if (dead != null)
				{
					for (int i = 0; i < dead.Count; i++)
					{
						_peersById.Remove(dead[i]);
					}
					removed = true;
				}
			}
			return removed;
		}

		private static void RefreshPeerSnapshot()
		{
			_peerSnapshot.Clear();
			lock (_peerLock)
			{
				foreach (LanPeerInfo p in _peersById.Values)
				{
					_peerSnapshot.Add(p);
				}
			}
			_peerSnapshot.Sort(delegate(LanPeerInfo a, LanPeerInfo b)
			{
				return string.Compare(a.Nickname, b.Nickname, StringComparison.CurrentCultureIgnoreCase);
			});
		}

		private static string DecodeBase64Safe(string b64, string fallback)
		{
			if (string.IsNullOrEmpty(b64)) return fallback;
			try
			{
				string s = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
				return string.IsNullOrWhiteSpace(s) ? fallback : s.Trim();
			}
			catch
			{
				return fallback;
			}
		}

		// ======================== TCP Incoming File Receiver ========================

		private static void TcpAcceptLoop()
		{
			while (_serviceRunning && _tcpListener != null)
			{
				try
				{
					TcpClient client = _tcpListener.AcceptTcpClient();
					Thread t = new Thread(delegate()
					{
						HandleIncomingTcpClient(client);
					});
					t.IsBackground = true;
					t.Name = "LanTransferRecvWorker";
					t.Start();
				}
				catch (SocketException)
				{
					if (!_serviceRunning) break;
					Thread.Sleep(100);
				}
				catch (ObjectDisposedException)
				{
					break;
				}
				catch
				{
					if (!_serviceRunning) break;
					Thread.Sleep(100);
				}
			}
		}

		private static void HandleIncomingTcpClient(TcpClient client)
		{
			string remoteIp = "";
			try
			{
				IPEndPoint ep = client.Client.RemoteEndPoint as IPEndPoint;
				if (ep != null) remoteIp = ep.Address.ToString();
			}
			catch
			{
			}

			using (client)
			{
				try
				{
					client.ReceiveBufferSize = 131072;
					client.SendBufferSize = 131072;
					client.ReceiveTimeout = 65000;
					client.SendTimeout = 15000;
					NetworkStream ns = client.GetStream();

					// 1. Verify magic
					byte[] magic = ReadExact(ns, 8);
					if (magic == null) return;
					for (int i = 0; i < 8; i++)
					{
						if (magic[i] != TransferMagic[i]) return;
					}

					// 2. Read offer metadata
					byte[] lenBytes = ReadExact(ns, 4);
					if (lenBytes == null) return;
					int headerLen = BitConverter.ToInt32(lenBytes, 0);
					if (headerLen <= 0 || headerLen > 262144) return;

					byte[] headerBytes = ReadExact(ns, headerLen);
					if (headerBytes == null) return;
					string[] lines = Encoding.UTF8.GetString(headerBytes).Split(new char[1] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
					if (lines.Length < 4) return;

					string senderNick = DecodeBase64Safe(lines[1].Trim(), "局域网用户");
					int fileCount;
					if (!int.TryParse(lines[2].Trim(), out fileCount) || fileCount <= 0 || fileCount > 500 || lines.Length < 3 + fileCount)
					{
						return;
					}

					List<LanOfferFile> files = new List<LanOfferFile>(fileCount);
					long totalBytes = 0L;
					for (int i = 0; i < fileCount; i++)
					{
						string[] fp = lines[3 + i].Trim().Split('|');
						if (fp.Length != 2) return;
						string fname = SanitizeFileName(DecodeBase64Safe(fp[0], "file"));
						long fsize;
						if (!long.TryParse(fp[1], out fsize) || fsize < 0L) return;
						LanOfferFile f = new LanOfferFile();
						f.FileName = fname;
						f.Size = fsize;
						files.Add(f);
						totalBytes += fsize;
					}

					// Reject if already busy with another transfer
					if (_txActive)
					{
						ns.WriteByte(2);
						ns.Flush();
						return;
					}

					// 3. Prompt user to accept or reject
					bool accepted = PromptUserAcceptTransfer(senderNick, remoteIp, files, totalBytes, client);
					if (!accepted)
					{
						try
						{
							ns.WriteByte(2);
							ns.Flush();
						}
						catch
						{
						}
						return;
					}

					// Mark active transfer
					lock (_txLock)
					{
						if (_txActive)
						{
							ns.WriteByte(2);
							ns.Flush();
							return;
						}
						_txActive = true;
						_txIsSending = false;
						_txWaitingConfirm = false;
						_txCancelFlag = false;
						_txPeerName = senderNick;
						_txCurrentFile = files[0].FileName;
						_txFileIndex = 0;
						_txFileCount = files.Count;
						_txDoneBytes = 0L;
						_txTotalBytes = totalBytes;
						_txSpeedBps = 0.0;
					}
					RequestUiRepaint(true);

					// Send ACCEPT byte
					ns.WriteByte(1);
					ns.Flush();

					string targetDir = SaveDirectory;
					Directory.CreateDirectory(targetDir);

					byte[] buf = new byte[65536];
					Stopwatch sw = Stopwatch.StartNew();
					long lastSampleBytes = 0L;
					double lastSampleSec = 0.0;
					bool aborted = false;

					for (int i = 0; i < files.Count; i++)
					{
						LanOfferFile f = files[i];
						lock (_txLock)
						{
							_txFileIndex = i + 1;
							_txCurrentFile = f.FileName;
						}
						string finalPath = GetUniqueFilePath(targetDir, f.FileName);
						string partPath = finalPath + ".part";
						long remaining = f.Size;

						try
						{
							using (FileStream fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
							{
								while (remaining > 0L)
								{
									if (_txCancelFlag || !_serviceRunning)
									{
										aborted = true;
										break;
									}
									int toRead = (int)Math.Min(buf.Length, remaining);
									int n = ns.Read(buf, 0, toRead);
									if (n <= 0)
									{
										aborted = true;
										break;
									}
									fs.Write(buf, 0, n);
									remaining -= n;
									lock (_txLock)
									{
										_txDoneBytes += n;
										double sec = sw.Elapsed.TotalSeconds;
										if (sec - lastSampleSec >= 0.25)
										{
											_txSpeedBps = (_txDoneBytes - lastSampleBytes) / Math.Max(0.05, sec - lastSampleSec);
											lastSampleBytes = _txDoneBytes;
											lastSampleSec = sec;
										}
									}
								}
							}
							if (aborted)
							{
								try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
								break;
							}
							if (File.Exists(finalPath))
							{
								finalPath = GetUniqueFilePath(targetDir, f.FileName);
							}
							File.Move(partPath, finalPath);
						}
						catch
						{
							try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
							aborted = true;
							break;
						}
					}

					if (!aborted)
					{
						try
						{
							ns.WriteByte(6); // ACK
							ns.Flush();
						}
						catch
						{
						}
						string doneMsg = "已接收来自「" + senderNick + "」的 " + files.Count + " 个文件";
						lock (_txLock)
						{
							_lastDoneNotice = doneMsg;
							_lastDoneUtc = DateTime.UtcNow;
						}
						ShowToastOnUi(doneMsg, Color.FromArgb(34, 197, 94));
					}
					else
					{
						ShowToastOnUi(_txCancelFlag ? "已取消接收文件" : "接收文件中断", Color.FromArgb(245, 158, 11));
					}
				}
				catch
				{
				}
				finally
				{
					lock (_txLock)
					{
						if (!_txIsSending)
						{
							_txActive = false;
							_txWaitingConfirm = false;
							_txCancelFlag = false;
						}
					}
					RequestUiRepaint(true);
				}
			}
		}

		private static bool PromptUserAcceptTransfer(string senderNick, string senderIp, List<LanOfferFile> files, long totalBytes, TcpClient client)
		{
			Form owner = _ownerForm;
			if (owner == null || owner.IsDisposed || !owner.IsHandleCreated)
			{
				return false;
			}
			string fileSummary = (files.Count == 1)
				? files[0].FileName
				: (files[0].FileName + " 等 " + files.Count + " 个文件");
			string sizeSummary = FormatBytes(totalBytes);

			ManualResetEvent doneEvt = new ManualResetEvent(false);
			bool accepted = false;
			LanIncomingTransferDialog dlgRef = null;

			try
			{
				owner.BeginInvoke((MethodInvoker)delegate
				{
					try
					{
						LanIncomingTransferDialog dlg = new LanIncomingTransferDialog(senderNick, senderIp, fileSummary, sizeSummary, SaveDirectory, _lastIsLight, delegate(bool ok)
						{
							accepted = ok;
							try { doneEvt.Set(); } catch { }
						});
						dlgRef = dlg;
						dlg.Show();
						dlg.Activate();
					}
					catch
					{
						try { doneEvt.Set(); } catch { }
					}
				});

				// Wait up to 60s for user decision while monitoring sender disconnect
				int waitedMs = 0;
				while (waitedMs < 60000 && _serviceRunning)
				{
					if (doneEvt.WaitOne(250))
					{
						return accepted;
					}
					waitedMs += 250;
					try
					{
						if (client.Client.Poll(0, SelectMode.SelectRead) && client.Client.Available == 0)
						{
							// Sender disconnected before we answered
							break;
						}
					}
					catch
					{
						break;
					}
				}

				if (dlgRef != null && !owner.IsDisposed && owner.IsHandleCreated)
				{
					try
					{
						owner.BeginInvoke((MethodInvoker)delegate
						{
							if (dlgRef != null) dlgRef.SafeCancelFromSender();
						});
					}
					catch
					{
					}
				}
				return false;
			}
			finally
			{
				doneEvt.Dispose();
			}
		}

		// ======================== TCP Outgoing File Sender ========================

		public static void StartSendFilesToTarget(string targetIp, int targetPort, string targetName, string[] filePaths)
		{
			if (filePaths == null || filePaths.Length == 0) return;
			if (_txActive)
			{
				DesktopTools.ShowToast("当前有文件正在传输中，请稍候", Color.FromArgb(245, 158, 11));
				return;
			}

			List<FileInfo> validFiles = new List<FileInfo>();
			long totalBytes = 0L;
			for (int i = 0; i < filePaths.Length; i++)
			{
				try
				{
					FileInfo fi = new FileInfo(filePaths[i]);
					if (fi.Exists)
					{
						validFiles.Add(fi);
						totalBytes += fi.Length;
					}
				}
				catch
				{
				}
			}
			if (validFiles.Count == 0)
			{
				DesktopTools.ShowToast("未找到可发送的有效文件", Color.FromArgb(239, 68, 68));
				return;
			}

			lock (_txLock)
			{
				_txActive = true;
				_txIsSending = true;
				_txWaitingConfirm = true;
				_txCancelFlag = false;
				_txPeerName = targetName;
				_txCurrentFile = validFiles[0].Name;
				_txFileIndex = 1;
				_txFileCount = validFiles.Count;
				_txDoneBytes = 0L;
				_txTotalBytes = totalBytes;
				_txSpeedBps = 0.0;
			}
			RequestUiRepaint(true);

			Thread t = new Thread(delegate()
			{
				RunSendWorker(targetIp, targetPort, targetName, validFiles, totalBytes);
			});
			t.IsBackground = true;
			t.Name = "LanTransferSendWorker";
			t.Start();
		}

		private static void RunSendWorker(string targetIp, int targetPort, string targetName, List<FileInfo> files, long totalBytes)
		{
			try
			{
				using (TcpClient client = new TcpClient())
				{
					client.ReceiveBufferSize = 131072;
					client.SendBufferSize = 131072;
					client.SendTimeout = 15000;
					client.ReceiveTimeout = 65000;

					IAsyncResult ar = client.BeginConnect(targetIp, targetPort, null, null);
					if (!ar.AsyncWaitHandle.WaitOne(5000, false))
					{
						ShowToastOnUi("连接「" + targetName + "」超时，请确认对方在线且防火墙放行", Color.FromArgb(239, 68, 68));
						return;
					}
					client.EndConnect(ar);

					NetworkStream ns = client.GetStream();

					// Build offer header
					StringBuilder sb = new StringBuilder();
					sb.Append(_instanceId).Append('\n');
					sb.Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(MyNickname))).Append('\n');
					sb.Append(files.Count).Append('\n');
					for (int i = 0; i < files.Count; i++)
					{
						string nameB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(files[i].Name));
						sb.Append(nameB64).Append('|').Append(files[i].Length).Append('\n');
					}
					byte[] headerBytes = Encoding.UTF8.GetBytes(sb.ToString());
					byte[] lenBytes = BitConverter.GetBytes(headerBytes.Length);

					ns.Write(TransferMagic, 0, TransferMagic.Length);
					ns.Write(lenBytes, 0, 4);
					ns.Write(headerBytes, 0, headerBytes.Length);
					ns.Flush();

					// Wait for receiver decision (poll periodically to honor local Cancel)
					int decision = -1;
					int waited = 0;
					while (waited < 62000)
					{
						if (_txCancelFlag || !_serviceRunning)
						{
							ShowToastOnUi("已取消发送给「" + targetName + "」", Color.FromArgb(245, 158, 11));
							return;
						}
						if (client.Client.Poll(200000, SelectMode.SelectRead))
						{
							decision = ns.ReadByte();
							break;
						}
						waited += 200;
					}

					if (decision != 1)
					{
						string reason = (decision == 2)
							? ("「" + targetName + "」拒绝了文件接收")
							: ("等待「" + targetName + "」确认超时或连接已断开");
						ShowToastOnUi(reason, Color.FromArgb(245, 158, 11));
						return;
					}

					lock (_txLock)
					{
						_txWaitingConfirm = false;
					}
					RequestUiRepaint(false);

					byte[] buf = new byte[65536];
					Stopwatch sw = Stopwatch.StartNew();
					long lastSampleBytes = 0L;
					double lastSampleSec = 0.0;

					for (int i = 0; i < files.Count; i++)
					{
						FileInfo fi = files[i];
						lock (_txLock)
						{
							_txFileIndex = i + 1;
							_txCurrentFile = fi.Name;
						}
						using (FileStream fs = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
						{
							int n;
							while ((n = fs.Read(buf, 0, buf.Length)) > 0)
							{
								if (_txCancelFlag || !_serviceRunning)
								{
									ShowToastOnUi("已取消发送", Color.FromArgb(245, 158, 11));
									return;
								}
								ns.Write(buf, 0, n);
								lock (_txLock)
								{
									_txDoneBytes += n;
									double sec = sw.Elapsed.TotalSeconds;
									if (sec - lastSampleSec >= 0.25)
									{
										_txSpeedBps = (_txDoneBytes - lastSampleBytes) / Math.Max(0.05, sec - lastSampleSec);
										lastSampleBytes = _txDoneBytes;
										lastSampleSec = sec;
									}
								}
							}
						}
					}
					ns.Flush();

					// Wait for receiver ACK (0x06)
					client.ReceiveTimeout = 10000;
					int ack = ns.ReadByte();
					if (ack == 6)
					{
						string doneMsg = "已发送 " + files.Count + " 个文件给「" + targetName + "」";
						lock (_txLock)
						{
							_lastDoneNotice = doneMsg;
							_lastDoneUtc = DateTime.UtcNow;
						}
						ShowToastOnUi(doneMsg, Color.FromArgb(34, 197, 94));
					}
					else
					{
						ShowToastOnUi("发送未收到确认，对方可能已中断", Color.FromArgb(245, 158, 11));
					}
				}
			}
			catch
			{
				if (!_txCancelFlag)
				{
					ShowToastOnUi("发送给「" + targetName + "」失败，请检查网络连接", Color.FromArgb(239, 68, 68));
				}
			}
			finally
			{
				lock (_txLock)
				{
					if (_txIsSending)
					{
						_txActive = false;
						_txWaitingConfirm = false;
						_txCancelFlag = false;
					}
				}
				RequestUiRepaint(true);
			}
		}

		private static byte[] ReadExact(NetworkStream ns, int count)
		{
			byte[] buf = new byte[count];
			int offset = 0;
			while (offset < count)
			{
				int n = ns.Read(buf, offset, count - offset);
				if (n <= 0) return null;
				offset += n;
			}
			return buf;
		}

		private static string SanitizeFileName(string raw)
		{
			string name = raw ?? "file";
			name = name.Replace('/', '_').Replace('\\', '_');
			try
			{
				name = Path.GetFileName(name);
			}
			catch
			{
			}
			char[] invalid = Path.GetInvalidFileNameChars();
			for (int i = 0; i < invalid.Length; i++)
			{
				name = name.Replace(invalid[i], '_');
			}
			name = name.Trim().Trim('.');
			if (string.IsNullOrEmpty(name))
			{
				name = "unnamed_file";
			}
			return name;
		}

		private static string GetUniqueFilePath(string dir, string fileName)
		{
			string candidate = Path.Combine(dir, fileName);
			if (!File.Exists(candidate) && !File.Exists(candidate + ".part"))
			{
				return candidate;
			}
			string baseName = Path.GetFileNameWithoutExtension(fileName);
			string ext = Path.GetExtension(fileName);
			for (int i = 1; i < 10000; i++)
			{
				string next = Path.Combine(dir, baseName + " (" + i + ")" + ext);
				if (!File.Exists(next) && !File.Exists(next + ".part"))
				{
					return next;
				}
			}
			return Path.Combine(dir, baseName + "_" + DateTime.Now.ToString("HHmmssfff") + ext);
		}

		public static string FormatBytes(long bytes)
		{
			if (bytes < 1024L) return bytes + " B";
			double kb = bytes / 1024.0;
			if (kb < 1024.0) return kb.ToString("0.0") + " KB";
			double mb = kb / 1024.0;
			if (mb < 1024.0) return mb.ToString("0.0") + " MB";
			double gb = mb / 1024.0;
			return gb.ToString("0.00") + " GB";
		}

		// ======================== Panel Layout, Interaction & Rendering ========================

		public static int GetLogicalPanelHeight(int cardW)
		{
			PruneExpiredPeers();
			RefreshPeerSnapshot();
			int h = 30; // Header
			h += 38; // My nickname & IP identity strip
			if (_txActive)
			{
				h += 50; // Active transfer progress card
			}
			h += 22; // "局域网在线设备" subheader
			if (_peerSnapshot.Count == 0)
			{
				h += 60; // Empty state card
			}
			else
			{
				int vis = Math.Min(_peerSnapshot.Count, 4);
				h += vis * 42 + (vis - 1) * 4;
			}
			h += 14; // Bottom padding
			return h;
		}

		public static bool HandleMouseWheel(int delta, Form owner)
		{
			if (!IsPanelOpen(owner) || _maxScrollY <= 0.5f)
			{
				return false;
			}
			float step = (0f - (float)delta / 120f) * 46f;
			float next = Math.Max(0f, Math.Min(_maxScrollY, _scrollY + step));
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
			if (!_btnOpenDir.IsEmpty && _btnOpenDir.Contains(p)) return 1002;
			if (!_btnRefresh.IsEmpty && _btnRefresh.Contains(p)) return 1003;
			if (!_btnEditNick.IsEmpty && _btnEditNick.Contains(p)) return 1001;
			if (!_myProfileRect.IsEmpty && _myProfileRect.Contains(p)) return 1001;
			if (_txActive && !_btnCancelTx.IsEmpty && _btnCancelTx.Contains(p)) return 1004;
			if (!_btnDirectIp.IsEmpty && _btnDirectIp.Contains(p)) return 1005;

			if (!_listViewportRect.IsEmpty && _listViewportRect.Contains(p))
			{
				for (int i = 0; i < _peerSendRects.Count; i++)
				{
					if (!_peerSendRects[i].IsEmpty && _peerSendRects[i].Contains(p))
					{
						return 1100 + i;
					}
				}
				for (int j = 0; j < _peerRowRects.Count; j++)
				{
					if (!_peerRowRects[j].IsEmpty && _peerRowRects[j].Contains(p))
					{
						return 1100 + j;
					}
				}
			}
			return 0;
		}

		public static void ExecutePanelButton(int id, Form owner, Action<string> redrawCallback)
		{
			_ownerForm = owner;
			_redrawCallback = redrawCallback;
			switch (id)
			{
			case 1001:
				OpenProfileSettingsDialog(owner, redrawCallback);
				return;
			case 1002:
				OpenSaveDirectory();
				return;
			case 1003:
				_cachedLocalIp = "";
				_cachedBroadcastTargets = null;
				StartNetworkService();
				BroadcastHelloAsync();
				DesktopTools.ShowToast("正在刷新局域网在线设备...", Color.FromArgb(167, 139, 250));
				if (redrawCallback != null) redrawCallback("redraw");
				return;
			case 1004:
				_txCancelFlag = true;
				return;
			case 1005:
				OpenDirectIpSendFlow(owner);
				return;
			}

			if (id >= 1100 && id < 1500)
			{
				int rowIdx = id - 1100;
				if (rowIdx >= 0 && rowIdx < _peerRowIds.Count)
				{
					string peerId = _peerRowIds[rowIdx];
					LanPeerInfo target = null;
					lock (_peerLock)
					{
						_peersById.TryGetValue(peerId, out target);
					}
					if (target != null)
					{
						PickFilesAndSend(owner, target.IpAddress, target.TcpPort, target.Nickname);
					}
					else
					{
						DesktopTools.ShowToast("该设备已离线，请刷新列表", Color.FromArgb(245, 158, 11));
						if (redrawCallback != null) redrawCallback("redraw");
					}
				}
			}
		}

		private static void OpenProfileSettingsDialog(Form owner, Action<string> redrawCallback)
		{
			bool prevTop = owner != null && owner.TopMost;
			try
			{
				if (owner != null) owner.TopMost = false;
				using (LanProfileSettingsDialog dlg = new LanProfileSettingsDialog(MyNickname, SaveDirectory, _lastIsLight, _lastAccent, _lastAccentBright))
				{
					if (dlg.ShowDialog(owner) == DialogResult.OK)
					{
						string nick = CleanNickname(dlg.ResultNickname);
						if (!string.IsNullOrEmpty(nick))
						{
							_nickname = nick;
						}
						if (!string.IsNullOrWhiteSpace(dlg.ResultSaveDir))
						{
							_saveDir = dlg.ResultSaveDir.Trim();
						}
						try
						{
							using (RegistryKey k = Registry.CurrentUser.CreateSubKey("Software\\ClashTunWidget"))
							{
								SaveSettings(k);
							}
						}
						catch
						{
						}
						BroadcastHelloAsync();
						DesktopTools.ShowToast("已更新局域网昵称为「" + MyNickname + "」", Color.FromArgb(34, 197, 94));
						if (redrawCallback != null) redrawCallback("redraw");
					}
				}
			}
			catch
			{
			}
			finally
			{
				if (owner != null && !owner.IsDisposed) owner.TopMost = prevTop;
			}
		}

		private static void OpenDirectIpSendFlow(Form owner)
		{
			bool prevTop = owner != null && owner.TopMost;
			string targetIp = null;
			int targetPort = DefaultTcpPort;
			try
			{
				if (owner != null) owner.TopMost = false;
				using (LanDirectIpDialog dlg = new LanDirectIpDialog(_lastDirectIp, _lastIsLight, _lastAccentBright))
				{
					if (dlg.ShowDialog(owner) == DialogResult.OK)
					{
						targetIp = dlg.TargetHost;
						targetPort = dlg.TargetPort;
						_lastDirectIp = targetIp;
						try
						{
							using (RegistryKey k = Registry.CurrentUser.CreateSubKey("Software\\ClashTunWidget"))
							{
								SaveSettings(k);
							}
						}
						catch
						{
						}
					}
				}
			}
			catch
			{
			}
			finally
			{
				if (owner != null && !owner.IsDisposed) owner.TopMost = prevTop;
			}
			if (!string.IsNullOrEmpty(targetIp))
			{
				PickFilesAndSend(owner, targetIp, targetPort, targetIp);
			}
		}

		private static void PickFilesAndSend(Form owner, string targetIp, int targetPort, string targetName)
		{
			if (_txActive)
			{
				DesktopTools.ShowToast("当前有文件正在传输中，请稍候", Color.FromArgb(245, 158, 11));
				return;
			}
			bool prevTop = owner != null && owner.TopMost;
			string[] selected = null;
			try
			{
				if (owner != null) owner.TopMost = false;
				using (OpenFileDialog ofd = new OpenFileDialog())
				{
					ofd.Title = "选择要发送给「" + targetName + "」的文件（可多选）";
					ofd.Multiselect = true;
					ofd.Filter = "所有文件 (*.*)|*.*";
					if (ofd.ShowDialog(owner) == DialogResult.OK)
					{
						selected = ofd.FileNames;
					}
				}
			}
			catch
			{
			}
			finally
			{
				if (owner != null && !owner.IsDisposed) owner.TopMost = prevTop;
			}
			if (selected != null && selected.Length > 0)
			{
				StartSendFilesToTarget(targetIp, targetPort, targetName, selected);
			}
		}

		private static void OpenSaveDirectory()
		{
			try
			{
				string dir = SaveDirectory;
				if (!Directory.Exists(dir))
				{
					Directory.CreateDirectory(dir);
				}
				ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "\"" + dir + "\"");
				psi.UseShellExecute = true;
				Process.Start(psi);
			}
			catch
			{
				DesktopTools.ShowToast("无法打开保存目录", Color.FromArgb(239, 68, 68));
			}
		}

		public static void DrawPanel(Graphics g, RectangleF panelRect, bool isLight, Color divider, Color textPrimary, Color textSecondary, Color accent, Color accentBright, float scale, int hoverId)
		{
			if (g == null || panelRect.IsEmpty)
			{
				return;
			}
			PruneExpiredPeers();
			RefreshPeerSnapshot();

			float s = (scale > 0.1f) ? scale : 1f;
			_lastIsLight = isLight;
			_lastAccent = accent;
			_lastAccentBright = accentBright;
			_btnOpenDir = RectangleF.Empty;
			_btnRefresh = RectangleF.Empty;
			_btnEditNick = RectangleF.Empty;
			_myProfileRect = RectangleF.Empty;
			_btnCancelTx = RectangleF.Empty;
			_btnDirectIp = RectangleF.Empty;
			_listViewportRect = RectangleF.Empty;
			_peerRowRects.Clear();
			_peerSendRects.Clear();
			_peerRowIds.Clear();
			_maxScrollY = 0f;

			float padX = 10f * s;
			float padTop = 7f * s;
			float innerW = panelRect.Width - padX * 2f;
			float x = panelRect.X + padX;
			float y = panelRect.Y + padTop;
			float headerH = 22f * s;

			// 1. Header Row: [dot] 局域网快传   [目录] [刷新]
			float refreshW = 42f * s;
			float dirW = 42f * s;
			float gap = 5f * s;
			_btnRefresh = new RectangleF(x + innerW - refreshW, y, refreshW, headerH);
			_btnOpenDir = new RectangleF(_btnRefresh.Left - gap - dirW, y, dirW, headerH);

			float dotSz = 6.5f * s;
			using (SolidBrush dotB = new SolidBrush(_serviceRunning ? Color.FromArgb(34, 197, 94) : Color.FromArgb(245, 158, 11)))
			{
				g.FillEllipse(dotB, x + 1f * s, y + (headerH - dotSz) * 0.5f, dotSz, dotSz);
			}
			float titleLeft = x + dotSz + 6f * s;
			float titleMaxW = Math.Max(40f * s, _btnOpenDir.Left - titleLeft - 6f * s);
			using (Font tf = new Font("Microsoft YaHei UI", 11f * s, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush tb = new SolidBrush(textPrimary))
			using (StringFormat sfL = new StringFormat())
			{
				sfL.LineAlignment = StringAlignment.Center;
				sfL.FormatFlags = StringFormatFlags.NoWrap;
				sfL.Trimming = StringTrimming.EllipsisCharacter;
				string title = "局域网快传";
				float tw = g.MeasureString(title, tf).Width;
				g.DrawString(title, tf, tb, new RectangleF(titleLeft, y, Math.Min(titleMaxW, tw + 4f * s), headerH), sfL);

				if (titleMaxW - tw > 48f * s)
				{
					string st = (_peerSnapshot.Count > 0) ? ("在线 " + _peerSnapshot.Count + " 人") : "已就绪";
					using (Font sfSmall = new Font("Microsoft YaHei UI", 9.6f * s, FontStyle.Regular, GraphicsUnit.Pixel))
					using (SolidBrush sbSmall = new SolidBrush(isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184)))
					{
						g.DrawString(st, sfSmall, sbSmall, new RectangleF(titleLeft + tw + 6f * s, y + 0.5f * s, titleMaxW - tw - 6f * s, headerH), sfL);
					}
				}
			}

			using (Font bf = new Font("Microsoft YaHei UI", 10f * s, FontStyle.Bold, GraphicsUnit.Pixel))
			using (StringFormat csf = new StringFormat())
			{
				csf.Alignment = StringAlignment.Center;
				csf.LineAlignment = StringAlignment.Center;

				DrawSmallHeaderBtn(g, _btnOpenDir, "目录", hoverId == 1002, isLight, divider, textPrimary, textSecondary, accentBright, bf, csf, s);
				DrawSmallHeaderBtn(g, _btnRefresh, "刷新", hoverId == 1003, isLight, divider, textPrimary, textSecondary, accentBright, bf, csf, s);
			}

			y += headerH + 6f * s;

			// 2. My Identity Strip: [Avatar] 我的昵称 (192.168.x.x) [改昵称]
			float profH = 34f * s;
			_myProfileRect = new RectangleF(x, y, innerW, profH);
			bool hoverMe = hoverId == 1001;
			Color profBgStart = isLight
				? Color.FromArgb(hoverMe ? 34 : 22, 139, 92, 246)
				: Color.FromArgb(hoverMe ? 50 : 34, 139, 92, 246);
			Color profBgEnd = isLight
				? Color.FromArgb(hoverMe ? 26 : 16, 14, 165, 233)
				: Color.FromArgb(hoverMe ? 40 : 24, 14, 165, 233);
			Color profBorder = hoverMe ? Color.FromArgb(180, 167, 139, 250) : Color.FromArgb(isLight ? 90 : 105, 139, 92, 246);
			using (GraphicsPath pp = DesktopTools.CreateRoundedRect(_myProfileRect, 7.5f * s))
			using (LinearGradientBrush pb = new LinearGradientBrush(_myProfileRect, profBgStart, profBgEnd, LinearGradientMode.Horizontal))
			using (Pen ppen = new Pen(profBorder, 1f))
			{
				g.FillPath(pb, pp);
				g.DrawPath(ppen, pp);
			}

			float avSz = 22f * s;
			RectangleF avRect = new RectangleF(_myProfileRect.X + 7f * s, _myProfileRect.Y + (profH - avSz) * 0.5f, avSz, avSz);
			DrawAvatarCircle(g, avRect, MyNickname, Color.FromArgb(139, 92, 246), Color.FromArgb(56, 189, 248), s);

			float editW = 50f * s;
			_btnEditNick = new RectangleF(_myProfileRect.Right - 7f * s - editW, _myProfileRect.Y + (profH - 20f * s) * 0.5f, editW, 20f * s);
			using (GraphicsPath ep = DesktopTools.CreateRoundedRect(_btnEditNick, 5f * s))
			using (SolidBrush eb = new SolidBrush(hoverMe ? Color.FromArgb(200, 139, 92, 246) : (isLight ? Color.FromArgb(24, 139, 92, 246) : Color.FromArgb(42, 139, 92, 246))))
			using (Pen epen = new Pen(Color.FromArgb(130, 167, 139, 250), 1f))
			using (Font ef = new Font("Microsoft YaHei UI", 9.6f * s, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush etb = new SolidBrush(hoverMe ? Color.White : (isLight ? Color.FromArgb(109, 40, 217) : Color.FromArgb(196, 181, 253))))
			using (StringFormat esf = new StringFormat())
			{
				esf.Alignment = StringAlignment.Center;
				esf.LineAlignment = StringAlignment.Center;
				g.FillPath(eb, ep);
				g.DrawPath(epen, ep);
				g.DrawString("改昵称", ef, etb, _btnEditNick, esf);
			}

			float meTextLeft = avRect.Right + 7f * s;
			float meTextW = Math.Max(40f * s, _btnEditNick.Left - meTextLeft - 6f * s);
			using (StringFormat sfL = new StringFormat())
			{
				sfL.LineAlignment = StringAlignment.Center;
				sfL.FormatFlags = StringFormatFlags.NoWrap;
				sfL.Trimming = StringTrimming.EllipsisCharacter;

				string myNameLine = "我：" + MyNickname;
				using (Font nf = new Font("Microsoft YaHei UI", 10.6f * s, FontStyle.Bold, GraphicsUnit.Pixel))
				using (SolidBrush nb = new SolidBrush(textPrimary))
				{
					g.DrawString(myNameLine, nf, nb, new RectangleF(meTextLeft, _myProfileRect.Y + 2f * s, meTextW, 16f * s), sfL);
				}
				string myIpLine = "本机 IP " + GetPrimaryLocalIp();
				using (Font ipf = new Font("Consolas", 9.4f * s, FontStyle.Regular, GraphicsUnit.Pixel))
				using (SolidBrush ipb = new SolidBrush(isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(165, 180, 212)))
				{
					g.DrawString(myIpLine, ipf, ipb, new RectangleF(meTextLeft, _myProfileRect.Y + 17f * s, meTextW, 14f * s), sfL);
				}
			}

			y += profH + 5f * s;

			// 3. Active Transfer Progress Card (if active)
			if (_txActive)
			{
				float txH = 44f * s;
				RectangleF txRect = new RectangleF(x, y, innerW, txH);
				using (GraphicsPath txp = DesktopTools.CreateRoundedRect(txRect, 7.5f * s))
				using (SolidBrush txb = new SolidBrush(isLight ? Color.FromArgb(20, 16, 185, 129) : Color.FromArgb(30, 16, 185, 129)))
				using (Pen txpen = new Pen(Color.FromArgb(135, 52, 211, 153), 1f))
				{
					g.FillPath(txb, txp);
					g.DrawPath(txpen, txp);
				}

				float cancelW = 38f * s;
				_btnCancelTx = new RectangleF(txRect.Right - 7f * s - cancelW, txRect.Y + 5f * s, cancelW, 18f * s);
				bool hoverCancel = hoverId == 1004;
				using (GraphicsPath cp = DesktopTools.CreateRoundedRect(_btnCancelTx, 4.5f * s))
				using (SolidBrush cb = new SolidBrush(hoverCancel ? Color.FromArgb(220, 239, 68, 68) : Color.FromArgb(55, 239, 68, 68)))
				using (SolidBrush ctb = new SolidBrush(hoverCancel ? Color.White : (isLight ? Color.FromArgb(185, 28, 28) : Color.FromArgb(252, 165, 165))))
				using (Font cf = new Font("Microsoft YaHei UI", 9.2f * s, FontStyle.Bold, GraphicsUnit.Pixel))
				using (StringFormat csf = new StringFormat())
				{
					csf.Alignment = StringAlignment.Center;
					csf.LineAlignment = StringAlignment.Center;
					g.FillPath(cb, cp);
					g.DrawString("取消", cf, ctb, _btnCancelTx, csf);
				}

				string txTitle;
				float pct = 0f;
				string rightInfo = "";
				lock (_txLock)
				{
					if (_txWaitingConfirm)
					{
						txTitle = "等待「" + _txPeerName + "」确认接收...";
					}
					else
					{
						string dirLabel = _txIsSending ? "发送给「" : "接收自「";
						txTitle = dirLabel + _txPeerName + "」" + _txCurrentFile + " (" + _txFileIndex + "/" + _txFileCount + ")";
					}
					if (_txTotalBytes > 0L)
					{
						pct = Math.Max(0f, Math.Min(1f, (float)((double)_txDoneBytes / (double)_txTotalBytes)));
					}
					rightInfo = _txWaitingConfirm ? "" : ((int)Math.Round(pct * 100f) + "% · " + FormatBytes((long)_txSpeedBps) + "/s");
				}

				using (Font txf = new Font("Microsoft YaHei UI", 9.8f * s, FontStyle.Bold, GraphicsUnit.Pixel))
				using (SolidBrush tstb = new SolidBrush(textPrimary))
				using (StringFormat tsf = new StringFormat())
				{
					tsf.LineAlignment = StringAlignment.Center;
					tsf.FormatFlags = StringFormatFlags.NoWrap;
					tsf.Trimming = StringTrimming.EllipsisCharacter;
					g.DrawString(txTitle, txf, tstb, new RectangleF(txRect.X + 8f * s, txRect.Y + 4f * s, _btnCancelTx.Left - txRect.X - 14f * s, 18f * s), tsf);
				}

				// Progress bar
				float barW = txRect.Width - 16f * s;
				float barY = txRect.Y + 27f * s;
				float barH = 5.5f * s;
				if (!string.IsNullOrEmpty(rightInfo))
				{
					using (Font infF = new Font("Consolas", 9.2f * s, FontStyle.Bold, GraphicsUnit.Pixel))
					using (SolidBrush infB = new SolidBrush(isLight ? Color.FromArgb(5, 120, 87) : Color.FromArgb(110, 231, 183)))
					using (StringFormat isf = new StringFormat())
					{
						float iw = g.MeasureString(rightInfo, infF).Width + 4f * s;
						isf.Alignment = StringAlignment.Far;
						isf.LineAlignment = StringAlignment.Center;
						g.DrawString(rightInfo, infF, infB, new RectangleF(txRect.Right - 8f * s - iw, barY - 4f * s, iw, 14f * s), isf);
						barW = Math.Max(40f * s, txRect.Width - 22f * s - iw);
					}
				}
				RectangleF track = new RectangleF(txRect.X + 8f * s, barY, barW, barH);
				using (GraphicsPath tp = DesktopTools.CreateRoundedRect(track, barH * 0.5f))
				using (SolidBrush tb = new SolidBrush(isLight ? Color.FromArgb(24, 15, 23, 42) : Color.FromArgb(30, 255, 255, 255)))
				{
					g.FillPath(tb, tp);
				}
				float fillW = _txWaitingConfirm ? (barW * 0.28f) : Math.Max(barH, barW * pct);
				RectangleF fill = new RectangleF(track.X, track.Y, Math.Min(barW, fillW), barH);
				using (GraphicsPath fp = DesktopTools.CreateRoundedRect(fill, barH * 0.5f))
				using (LinearGradientBrush fb = new LinearGradientBrush(track, Color.FromArgb(16, 185, 129), Color.FromArgb(56, 189, 248), LinearGradientMode.Horizontal))
				{
					g.FillPath(fb, fp);
				}

				y += txH + 6f * s;
			}

			// 4. Online Peers Subheader + [IP直连] button
			float subH = 18f * s;
			float ipBtnW = 50f * s;
			_btnDirectIp = new RectangleF(x + innerW - ipBtnW, y, ipBtnW, subH);
			bool hoverIp = hoverId == 1005;
			using (GraphicsPath ipP = DesktopTools.CreateRoundedRect(_btnDirectIp, 4.5f * s))
			using (SolidBrush ipBg = new SolidBrush(hoverIp ? Color.FromArgb(isLight ? 28 : 42, 139, 92, 246) : (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255))))
			using (Pen ipPen = new Pen(hoverIp ? accentBright : divider, 1f))
			using (Font ipF = new Font("Microsoft YaHei UI", 9.2f * s, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush ipTb = new SolidBrush(hoverIp ? accentBright : textSecondary))
			using (StringFormat ipSf = new StringFormat())
			{
				ipSf.Alignment = StringAlignment.Center;
				ipSf.LineAlignment = StringAlignment.Center;
				g.FillPath(ipBg, ipP);
				g.DrawPath(ipPen, ipP);
				g.DrawString("IP直连", ipF, ipTb, _btnDirectIp, ipSf);
			}

			using (Font subF = new Font("Microsoft YaHei UI", 10f * s, FontStyle.Bold, GraphicsUnit.Pixel))
			using (SolidBrush subB = new SolidBrush(textSecondary))
			using (StringFormat subSf = new StringFormat())
			{
				subSf.LineAlignment = StringAlignment.Center;
				subSf.FormatFlags = StringFormatFlags.NoWrap;
				string subTitle = "局域网在线设备（" + _peerSnapshot.Count + "）";
				g.DrawString(subTitle, subF, subB, new RectangleF(x + 2f * s, y, _btnDirectIp.Left - x - 8f * s, subH), subSf);
			}

			y += subH + 4f * s;

			// 5. Empty state OR Peer List
			if (_peerSnapshot.Count == 0)
			{
				RectangleF emptyRect = new RectangleF(x, y, innerW, 56f * s);
				using (GraphicsPath ep = DesktopTools.CreateRoundedRect(emptyRect, 8f * s))
				using (SolidBrush eb = new SolidBrush(isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(15, 255, 255, 255)))
				using (Pen epen = new Pen(divider, 1f))
				{
					epen.DashStyle = DashStyle.Dash;
					g.FillPath(eb, ep);
					g.DrawPath(epen, ep);
				}
				using (StringFormat esf = new StringFormat())
				{
					esf.Alignment = StringAlignment.Center;
					esf.LineAlignment = StringAlignment.Center;
					using (Font ef1 = new Font("Microsoft YaHei UI", 10.6f * s, FontStyle.Bold, GraphicsUnit.Pixel))
					using (SolidBrush eb1 = new SolidBrush(textSecondary))
					{
						g.DrawString("暂未发现局域网内其他在线设备", ef1, eb1, new RectangleF(emptyRect.X + 8f * s, emptyRect.Y + 8f * s, emptyRect.Width - 16f * s, 20f * s), esf);
					}
					using (Font ef2 = new Font("Microsoft YaHei UI", 9.4f * s, FontStyle.Regular, GraphicsUnit.Pixel))
					using (SolidBrush eb2 = new SolidBrush(isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184)))
					{
						g.DrawString("对方打开本助手将自动出现，也可点击右上角「IP直连」发送", ef2, eb2, new RectangleF(emptyRect.X + 8f * s, emptyRect.Y + 29f * s, emptyRect.Width - 16f * s, 18f * s), esf);
					}
				}
				return;
			}

			float rowH = 42f * s;
			float rowGap = 4f * s;
			int maxVis = Math.Min(_peerSnapshot.Count, 4);
			float viewH = maxVis * rowH + (maxVis - 1) * rowGap;
			float totalH = _peerSnapshot.Count * rowH + (_peerSnapshot.Count - 1) * rowGap;
			bool needScroll = totalH > viewH + 0.5f;
			_maxScrollY = needScroll ? ((totalH - viewH) / s) : 0f;
			if (_scrollY > _maxScrollY) _scrollY = _maxScrollY;
			if (_scrollY < 0f) _scrollY = 0f;

			_listViewportRect = new RectangleF(x, y, innerW, viewH);
			float rowW = innerW - (needScroll ? (7f * s) : 0f);

			GraphicsState gstate = g.Save();
			g.SetClip(_listViewportRect);
			try
			{
				float scrollPx = _scrollY * s;
				for (int i = 0; i < _peerSnapshot.Count; i++)
				{
					float ry = y + (float)i * (rowH + rowGap) - scrollPx;
					if (ry + rowH < _listViewportRect.Top - 2f || ry > _listViewportRect.Bottom + 2f)
					{
						continue;
					}
					LanPeerInfo peer = _peerSnapshot[i];
					int hitIdx = _peerRowIds.Count;
					RectangleF rRect = new RectangleF(x, ry, rowW, rowH);
					bool isHover = hoverId == 1100 + hitIdx;

					Color rBg = isHover
						? (isLight ? Color.FromArgb(22, 15, 23, 42) : Color.FromArgb(34, 255, 255, 255))
						: (isLight ? Color.FromArgb(10, 15, 23, 42) : Color.FromArgb(15, 255, 255, 255));
					Color rBorder = isHover ? accentBright : divider;

					using (GraphicsPath rp = DesktopTools.CreateRoundedRect(rRect, 7f * s))
					using (SolidBrush rb = new SolidBrush(rBg))
					using (Pen rpen = new Pen(rBorder, 1f))
					{
						g.FillPath(rb, rp);
						g.DrawPath(rpen, rp);
					}

					// Peer avatar + online dot
					float pAv = 26f * s;
					RectangleF pAvRect = new RectangleF(rRect.X + 7f * s, rRect.Y + (rowH - pAv) * 0.5f, pAv, pAv);
					Color avCol1, avCol2;
					PickPeerColors(peer.Nickname, out avCol1, out avCol2);
					DrawAvatarCircle(g, pAvRect, peer.Nickname, avCol1, avCol2, s);

					float onDot = 6.5f * s;
					using (SolidBrush odB = new SolidBrush(Color.FromArgb(34, 197, 94)))
					using (Pen odP = new Pen(isLight ? Color.White : Color.FromArgb(16, 22, 38), 1.3f))
					{
						RectangleF odR = new RectangleF(pAvRect.Right - onDot + 1f * s, pAvRect.Bottom - onDot + 1f * s, onDot, onDot);
						g.FillEllipse(odB, odR);
						g.DrawEllipse(odP, odR);
					}

					// Right [发文件] button
					float sendW = 52f * s;
					float sendH = 22f * s;
					RectangleF sendRect = new RectangleF(rRect.Right - 7f * s - sendW, rRect.Y + (rowH - sendH) * 0.5f, sendW, sendH);
					using (GraphicsPath sp = DesktopTools.CreateRoundedRect(sendRect, 5.5f * s))
					using (LinearGradientBrush sb = new LinearGradientBrush(sendRect,
						isHover ? Color.FromArgb(167, 139, 250) : Color.FromArgb(139, 92, 246),
						isHover ? Color.FromArgb(56, 189, 248) : Color.FromArgb(14, 165, 233),
						LinearGradientMode.Horizontal))
					using (Font sfBtn = new Font("Microsoft YaHei UI", 9.6f * s, FontStyle.Bold, GraphicsUnit.Pixel))
					using (StringFormat csf = new StringFormat())
					{
						csf.Alignment = StringAlignment.Center;
						csf.LineAlignment = StringAlignment.Center;
						g.FillPath(sb, sp);
						g.DrawString("发文件", sfBtn, Brushes.White, sendRect, csf);
					}

					// Peer Nickname & IP/Host
					float txtLeft = pAvRect.Right + 8f * s;
					float txtW = Math.Max(30f * s, sendRect.Left - txtLeft - 6f * s);
					using (StringFormat lsf = new StringFormat())
					{
						lsf.LineAlignment = StringAlignment.Center;
						lsf.FormatFlags = StringFormatFlags.NoWrap;
						lsf.Trimming = StringTrimming.EllipsisCharacter;

						using (Font nf = new Font("Microsoft YaHei UI", 10.8f * s, FontStyle.Bold, GraphicsUnit.Pixel))
						using (SolidBrush nb = new SolidBrush(textPrimary))
						{
							g.DrawString(peer.Nickname, nf, nb, new RectangleF(txtLeft, rRect.Y + 4f * s, txtW, 18f * s), lsf);
						}
						string subText = peer.IpAddress;
						if (!string.IsNullOrEmpty(peer.MachineName) && !string.Equals(peer.MachineName, peer.Nickname, StringComparison.OrdinalIgnoreCase))
						{
							subText = peer.IpAddress + " · " + peer.MachineName;
						}
						using (Font sfSub = new Font("Microsoft YaHei UI", 9.3f * s, FontStyle.Regular, GraphicsUnit.Pixel))
						using (SolidBrush sbSub = new SolidBrush(isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184)))
						{
							g.DrawString(subText, sfSub, sbSub, new RectangleF(txtLeft, rRect.Y + 22f * s, txtW, 15f * s), lsf);
						}
					}

					_peerRowRects.Add(rRect);
					_peerSendRects.Add(sendRect);
					_peerRowIds.Add(peer.Id);
				}
			}
			finally
			{
				g.Restore(gstate);
			}

			if (needScroll && _maxScrollY > 0.1f)
			{
				float trackW = 3.5f * s;
				RectangleF track = new RectangleF(x + innerW - trackW, y, trackW, viewH);
				float thumbH = Math.Max(22f * s, viewH * (viewH / totalH));
				float thumbY = y + (_scrollY / _maxScrollY) * (viewH - thumbH);
				using (GraphicsPath tp = DesktopTools.CreateRoundedRect(track, trackW * 0.5f))
				using (SolidBrush tb = new SolidBrush(isLight ? Color.FromArgb(18, 15, 23, 42) : Color.FromArgb(22, 255, 255, 255)))
				{
					g.FillPath(tb, tp);
				}
				using (GraphicsPath hp = DesktopTools.CreateRoundedRect(new RectangleF(track.X, thumbY, trackW, thumbH), trackW * 0.5f))
				using (SolidBrush hb = new SolidBrush(Color.FromArgb(145, accentBright)))
				{
					g.FillPath(hb, hp);
				}
			}
		}

		private static void DrawSmallHeaderBtn(Graphics g, RectangleF r, string text, bool hover, bool isLight, Color divider, Color textPrimary, Color textSecondary, Color accentBright, Font f, StringFormat sf, float s)
		{
			Color bg = hover
				? (isLight ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(40, 255, 255, 255))
				: (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255));
			using (GraphicsPath p = DesktopTools.CreateRoundedRect(r, 5.5f * s))
			using (SolidBrush b = new SolidBrush(bg))
			using (Pen pen = new Pen(hover ? accentBright : divider, 1f))
			using (SolidBrush tb = new SolidBrush(hover ? textPrimary : textSecondary))
			{
				g.FillPath(b, p);
				g.DrawPath(pen, p);
				g.DrawString(text, f, tb, r, sf);
			}
		}

		private static void PickPeerColors(string name, out Color c1, out Color c2)
		{
			Color[,] palette = new Color[6, 2]
			{
				{ Color.FromArgb(14, 165, 233), Color.FromArgb(99, 102, 241) },
				{ Color.FromArgb(16, 185, 129), Color.FromArgb(6, 182, 212) },
				{ Color.FromArgb(245, 158, 11), Color.FromArgb(239, 68, 68) },
				{ Color.FromArgb(236, 72, 153), Color.FromArgb(168, 85, 247) },
				{ Color.FromArgb(99, 102, 241), Color.FromArgb(168, 85, 247) },
				{ Color.FromArgb(20, 184, 166), Color.FromArgb(59, 130, 246) }
			};
			int idx = Math.Abs((name ?? "").GetHashCode()) % 6;
			c1 = palette[idx, 0];
			c2 = palette[idx, 1];
		}

		private static void DrawAvatarCircle(Graphics g, RectangleF r, string name, Color c1, Color c2, float s)
		{
			using (LinearGradientBrush b = new LinearGradientBrush(r, c1, c2, 45f))
			{
				g.FillEllipse(b, r);
			}
			string ch = "我";
			if (!string.IsNullOrWhiteSpace(name))
			{
				ch = name.Trim().Substring(0, 1).ToUpperInvariant();
			}
			using (Font f = new Font("Microsoft YaHei UI", r.Height * 0.48f, FontStyle.Bold, GraphicsUnit.Pixel))
			using (StringFormat sf = new StringFormat())
			{
				sf.Alignment = StringAlignment.Center;
				sf.LineAlignment = StringAlignment.Center;
				g.DrawString(ch, f, Brushes.White, r, sf);
			}
		}

		public static void DrawHeaderLanIcon(Graphics g, RectangleF r, Color color, bool busy, float s)
		{
			float cx = r.X + r.Width * 0.5f;
			float cy = r.Y + r.Height * 0.5f;
			float halfW = 4.9f * s;
			float dy = 2.4f * s;
			float head = 2.2f * s;
			using (Pen pen = new Pen(color, Math.Max(1.25f, 1.35f * s)))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				pen.LineJoin = LineJoin.Round;
				// Top arrow -> right
				float y1 = cy - dy;
				g.DrawLine(pen, cx - halfW, y1, cx + halfW, y1);
				g.DrawLines(pen, new PointF[3]
				{
					new PointF(cx + halfW - head, y1 - head),
					new PointF(cx + halfW, y1),
					new PointF(cx + halfW - head, y1 + head)
				});
				// Bottom arrow <- left
				float y2 = cy + dy;
				g.DrawLine(pen, cx + halfW, y2, cx - halfW, y2);
				g.DrawLines(pen, new PointF[3]
				{
					new PointF(cx - halfW + head, y2 - head),
					new PointF(cx - halfW, y2),
					new PointF(cx - halfW + head, y2 + head)
				});
			}
			if (busy)
			{
				float dot = 3.2f * s;
				using (SolidBrush b = new SolidBrush(Color.FromArgb(34, 197, 94)))
				{
					g.FillEllipse(b, r.Right - dot - 3.2f * s, r.Top + 3.2f * s, dot, dot);
				}
			}
		}

		public static void DisposeAll()
		{
			StopUiTimer();
			try
			{
				if (_uiTimer != null)
				{
					_uiTimer.Dispose();
				}
			}
			catch
			{
			}
			_uiTimer = null;
			_txCancelFlag = true;
			StopNetworkService();
		}
	}
}
