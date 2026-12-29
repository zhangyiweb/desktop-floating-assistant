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
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal static class SpeedTestController
	{
		private sealed class volatile_box
		{
			public volatile bool Flag;
		}

		public static bool ShowSpeedTestBtn = true;

		private static volatile int _phase;

		private static volatile bool _cancelFlag;

		private static volatile bool _tunBlocked;

		private static string _tunReason = "";

		private static double _liveMbps;

		private static double _pingMs = -1.0;

		private static double _jitterMs = -1.0;

		private static double _downMbps = -1.0;

		private static double _upMbps = -1.0;

		private static float _progress;

		private static string _statusNote = "";

		private static string _activeNodeName = "";

		private static readonly object _sampleLock = new object();

		private static readonly List<float> _sparkSamples = new List<float>();

		private static System.Windows.Forms.Timer _uiTimer;

		private static Form _panelOwner;

		private static DateTime _lastTunCheckUtc = DateTime.MinValue;

		private static RectangleF _btnAction;

		private static FieldInfo _panelModeField;

		private static Type _panelModeType;

		private static FieldInfo _connectedField;

		private static FieldInfo _tunEnabledField;

		private static MethodInfo _renderLayeredMethod;

		private static readonly string[] DownloadUrls = new string[3] { "https://dldir1v6.qq.com/weixin/Windows/WeChatSetup.exe", "https://dl.hdslb.com/mobile/fixed/bili_win/bili_win-install.exe", "https://speed.cloudflare.com/__down?bytes=50000000" };

		private static readonly string[] DownloadLabels = new string[3] { "腾讯高速节点", "哔哩哔哩 CDN", "Cloudflare 节点" };

		public static bool IsTesting
		{
			get
			{
				if (_phase != 1 && _phase != 2)
				{
					return _phase == 3;
				}
				return true;
			}
		}

		public static void LoadSettings(RegistryKey key)
		{
			if (key == null)
			{
				return;
			}
			try
			{
				object value = key.GetValue("ShowSpeedTestBtn", 1);
				ShowSpeedTestBtn = Convert.ToInt32(value) != 0;
			}
			catch
			{
				ShowSpeedTestBtn = true;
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
				key.SetValue("ShowSpeedTestBtn", ShowSpeedTestBtn ? 1 : 0, RegistryValueKind.DWord);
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
				_connectedField = type.GetField("_connected", BindingFlags.Instance | BindingFlags.NonPublic);
				_tunEnabledField = type.GetField("_tunEnabled", BindingFlags.Instance | BindingFlags.NonPublic);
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
				return Convert.ToInt32(_panelModeField.GetValue(owner)) == 7;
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
			if (!IsPanelOpen(owner) && _uiTimer != null && _uiTimer.Enabled && !IsTesting)
			{
				_uiTimer.Stop();
			}
		}

		public static void ToggleFromHeaderButton(Form owner, Action<string> redrawCallback)
		{
			_panelOwner = owner;
			if (IsPanelOpen(owner))
			{
				StopTest();
				if (_uiTimer != null)
				{
					_uiTimer.Stop();
				}
				SetPanelMode(owner, 0, redrawCallback);
			}
			else
			{
				RefreshTunStatus(owner, true);
				SetPanelMode(owner, 7, redrawCallback);
				EnsureUiTimer(owner);
			}
		}

		public static int GetLogicalPanelHeight(int cardW)
		{
			return 222;
		}

		public static int HitTestPanel(Form owner, Point pt)
		{
			if (!IsPanelOpen(owner))
			{
				return 0;
			}
			PointF pt2 = new PointF(pt.X, pt.Y);
			if (!_btnAction.IsEmpty && _btnAction.Contains(pt2))
			{
				return 51;
			}
			return 0;
		}

		public static void ExecutePanelButton(int id, Form owner, Action<string> redrawCallback)
		{
			_panelOwner = owner;
			if (id == 51)
			{
				if (IsTesting)
				{
					StopTest();
					_phase = ((_downMbps >= 0.0 || _pingMs >= 0.0) ? 4 : 0);
					_statusNote = "已手动停止测速";
					TriggerRepaint(owner);
				}
				else if (RefreshTunStatus(owner, true))
				{
					DesktopTools.ShowToast("TUN 模式已开启，请先关闭 TUN 模式后再测速", Color.FromArgb(245, 158, 11));
					TriggerRepaint(owner);
				}
				else
				{
					StartTest(owner);
				}
			}
		}

		public static bool RefreshTunStatus(Form owner, bool force)
		{
			DateTime utcNow = DateTime.UtcNow;
			if (!force && (utcNow - _lastTunCheckUtc).TotalMilliseconds < 900.0)
			{
				return _tunBlocked;
			}
			_lastTunCheckUtc = utcNow;
			string text = DetectTunEnabled(owner);
			bool result = (_tunBlocked = !string.IsNullOrEmpty(text));
			_tunReason = text ?? "";
			return result;
		}

		public static string DetectTunEnabled(Form owner)
		{
			try
			{
				EnsureReflection(owner);
				if (owner != null && !owner.IsDisposed && _tunEnabledField != null)
				{
					if (Convert.ToBoolean(_tunEnabledField.GetValue(owner)))
					{
						return "TUN 模式已开启";
					}
					if (_connectedField != null && Convert.ToBoolean(_connectedField.GetValue(owner)))
					{
						return null;
					}
				}
			}
			catch
			{
			}
			try
			{
				NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
				foreach (NetworkInterface networkInterface in allNetworkInterfaces)
				{
					if (networkInterface.OperationalStatus == OperationalStatus.Up)
					{
						string text = (networkInterface.Name ?? "").ToLowerInvariant();
						string text2 = (networkInterface.Description ?? "").ToLowerInvariant();
						if (text.Contains("mihomo") || text.Contains("clash") || text == "meta" || text.Contains("utun") || text2.Contains("wintun") || text2.Contains("mihomo") || text2.Contains("clash"))
						{
							return "检测到 TUN 网卡 (" + networkInterface.Name + ")";
						}
					}
				}
			}
			catch
			{
			}
			return null;
		}

		public static string EstimateBroadbandTier(double downMbps)
		{
			if (downMbps <= 0.0)
			{
				return "--";
			}
			if (downMbps >= 780.0)
			{
				return "1000M（千兆）宽带";
			}
			if (downMbps >= 420.0)
			{
				return "500M 宽带";
			}
			if (downMbps >= 250.0)
			{
				return "300M 宽带";
			}
			if (downMbps >= 165.0)
			{
				return "200M 宽带";
			}
			if (downMbps >= 80.0)
			{
				return "100M 宽带";
			}
			if (downMbps >= 42.0)
			{
				return "50M 宽带";
			}
			if (downMbps >= 18.0)
			{
				return "20M 宽带";
			}
			int num = Math.Max(1, (int)Math.Round(downMbps));
			return string.Format("{0}M 宽带", num);
		}

		private static void EnsureUiTimer(Form owner)
		{
			if (_uiTimer == null)
			{
				_uiTimer = new System.Windows.Forms.Timer();
				_uiTimer.Interval = 120;
				_uiTimer.Tick += delegate
				{
					if (_panelOwner == null || _panelOwner.IsDisposed)
					{
						_uiTimer.Stop();
					}
					else
					{
						bool flag = IsPanelOpen(_panelOwner);
						if (!flag && !IsTesting)
						{
							_uiTimer.Stop();
						}
						else
						{
							bool tunBlocked = _tunBlocked;
							bool flag2 = RefreshTunStatus(_panelOwner, false);
							if (flag2 && IsTesting)
							{
								StopTest();
								_phase = 0;
								_statusNote = "检测到 TUN 模式已开启，测速已中止";
								DesktopTools.ShowToast("检测到 TUN 模式已开启，测速已自动中止", Color.FromArgb(245, 158, 11));
							}
							if (flag && (IsTesting || tunBlocked != flag2))
							{
								TriggerRepaint(_panelOwner);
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

		private static void StartTest(Form owner)
		{
			_cancelFlag = false;
			_phase = 1;
			_liveMbps = 0.0;
			_pingMs = -1.0;
			_jitterMs = -1.0;
			_downMbps = -1.0;
			_upMbps = -1.0;
			_progress = 0.03f;
			_statusNote = "正在探测延迟...";
			_activeNodeName = "";
			lock (_sampleLock)
			{
				_sparkSamples.Clear();
			}
			EnsureUiTimer(owner);
			TriggerRepaint(owner);
			Thread thread = new Thread((ThreadStart)delegate
			{
				RunSpeedTestPipeline(owner);
			});
			thread.IsBackground = true;
			thread.Start();
		}

		public static void StopTest()
		{
			_cancelFlag = true;
		}

		private static void RunSpeedTestPipeline(Form owner)
		{
			try
			{
				ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
				if (ServicePointManager.DefaultConnectionLimit < 16)
				{
					ServicePointManager.DefaultConnectionLimit = 16;
				}
				ServicePointManager.Expect100Continue = false;
			}
			catch
			{
			}
			try
			{
				MeasurePingAndJitter();
				if (_cancelFlag || _tunBlocked)
				{
					return;
				}
				_phase = 2;
				_statusNote = "正在测下载速度...";
				MeasureDownloadSpeed();
				if (_cancelFlag || _tunBlocked)
				{
					return;
				}
				_phase = 3;
				_statusNote = "正在测上传速度...";
				MeasureUploadSpeed();
				if (!_cancelFlag && !_tunBlocked)
				{
					if (_downMbps < 0.0 && _pingMs < 0.0)
					{
						_phase = 5;
						_statusNote = "测速失败，请检查网络连接";
						return;
					}
					_phase = 4;
					_progress = 1f;
					_liveMbps = ((_downMbps >= 0.0) ? _downMbps : 0.0);
					_statusNote = ((_downMbps > 0.0) ? ("相当于 " + EstimateBroadbandTier(_downMbps)) : "测速完成");
				}
			}
			catch
			{
				if (!_cancelFlag)
				{
					_phase = 5;
					_statusNote = "测速异常，请稍后重试";
				}
			}
			finally
			{
				try
				{
					if (owner != null && !owner.IsDisposed && owner.IsHandleCreated)
					{
						owner.BeginInvoke((MethodInvoker)delegate
						{
							TriggerRepaint(owner);
						});
					}
				}
				catch
				{
				}
			}
		}

		private static void MeasurePingAndJitter()
		{
			string[] array = new string[3] { "www.baidu.com", "dldir1v6.qq.com", "dl.hdslb.com" };
			string text = null;
			List<double> list = new List<double>();
			for (int i = 0; i < array.Length; i++)
			{
				if (text != null)
				{
					break;
				}
				if (_cancelFlag)
				{
					break;
				}
				double num = TcpPingOnce(array[i], 443, 2200);
				if (num > 0.0)
				{
					text = array[i];
					list.Add(num);
					_pingMs = num;
					_progress = 0.06f;
				}
			}
			if (text == null)
			{
				return;
			}
			for (int j = 0; j < 4; j++)
			{
				if (_cancelFlag)
				{
					break;
				}
				double num2 = TcpPingOnce(text, 443, 2000);
				if (num2 > 0.0)
				{
					list.Add(num2);
					double num3 = 0.0;
					for (int k = 0; k < list.Count; k++)
					{
						num3 += list[k];
					}
					_pingMs = num3 / (double)list.Count;
				}
				_progress = 0.06f + (float)(j + 1) * 0.03f;
				Thread.Sleep(70);
			}
			if (list.Count >= 2)
			{
				double num4 = 0.0;
				for (int l = 1; l < list.Count; l++)
				{
					num4 += Math.Abs(list[l] - list[l - 1]);
				}
				_jitterMs = num4 / (double)(list.Count - 1);
			}
			else
			{
				_jitterMs = 0.0;
			}
		}

		private static double TcpPingOnce(string host, int port, int timeoutMs)
		{
			TcpClient tcpClient = null;
			try
			{
				tcpClient = new TcpClient();
				Stopwatch stopwatch = Stopwatch.StartNew();
				IAsyncResult asyncResult = tcpClient.BeginConnect(host, port, null, null);
				bool flag = asyncResult.AsyncWaitHandle.WaitOne(timeoutMs, false);
				stopwatch.Stop();
				if (!flag)
				{
					return -1.0;
				}
				tcpClient.EndConnect(asyncResult);
				return Math.Max(1.0, stopwatch.Elapsed.TotalMilliseconds);
			}
			catch
			{
				return -1.0;
			}
			finally
			{
				try
				{
					if (tcpClient != null)
					{
						tcpClient.Close();
					}
				}
				catch
				{
				}
			}
		}

		private static void MeasureDownloadSpeed()
		{
			string chosenUrl = null;
			for (int i = 0; i < DownloadUrls.Length && !_cancelFlag; i++)
			{
				try
				{
					HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(DownloadUrls[i]);
					httpWebRequest.Method = "HEAD";
					httpWebRequest.Proxy = null;
					httpWebRequest.Timeout = 2800;
					httpWebRequest.UserAgent = "Mozilla/5.0";
					using ((HttpWebResponse)httpWebRequest.GetResponse())
					{
						chosenUrl = DownloadUrls[i];
						_activeNodeName = DownloadLabels[i];
					}
				}
				catch
				{
					continue;
				}
				break;
			}
			if (chosenUrl == null)
			{
				chosenUrl = DownloadUrls[0];
				_activeNodeName = DownloadLabels[0];
			}
			long totalBytes = 0L;
			long postWarmupBytes = 0L;
			volatile_box warmed = new volatile_box();
			Stopwatch sw = Stopwatch.StartNew();
			Thread[] array = new Thread[4];
			for (int j = 0; j < 4; j++)
			{
				int idx = j;
				array[j] = new Thread((ThreadStart)delegate
				{
					byte[] array2 = new byte[65536];
					while (!_cancelFlag && sw.ElapsedMilliseconds < 5500)
					{
						HttpWebRequest httpWebRequest2 = null;
						try
						{
							string text = chosenUrl;
							if (idx > 0 && text.IndexOf('?') < 0)
							{
								text = text + "?t=" + idx + "_" + Environment.TickCount;
							}
							httpWebRequest2 = (HttpWebRequest)WebRequest.Create(text);
							httpWebRequest2.Method = "GET";
							httpWebRequest2.Proxy = null;
							httpWebRequest2.Timeout = 3500;
							httpWebRequest2.ReadWriteTimeout = 3500;
							httpWebRequest2.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
							using (HttpWebResponse httpWebResponse2 = (HttpWebResponse)httpWebRequest2.GetResponse())
							{
								using (Stream stream = httpWebResponse2.GetResponseStream())
								{
									while (!_cancelFlag && sw.ElapsedMilliseconds < 5500)
									{
										int num11 = stream.Read(array2, 0, array2.Length);
										if (num11 <= 0)
										{
											break;
										}
										Interlocked.Add(ref totalBytes, num11);
										if (warmed.Flag)
										{
											Interlocked.Add(ref postWarmupBytes, num11);
										}
									}
								}
							}
						}
						catch
						{
							if (idx == 0 && chosenUrl != DownloadUrls[DownloadUrls.Length - 1])
							{
								chosenUrl = DownloadUrls[DownloadUrls.Length - 1];
							}
							Thread.Sleep(150);
						}
						finally
						{
							try
							{
								if (httpWebRequest2 != null)
								{
									httpWebRequest2.Abort();
								}
							}
							catch
							{
							}
						}
					}
				});
				array[j].IsBackground = true;
				array[j].Start();
			}
			long num = 0L;
			long num2 = 0L;
			long num3 = 0L;
			while (!_cancelFlag && sw.ElapsedMilliseconds < 5500)
			{
				Thread.Sleep(180);
				long elapsedMilliseconds = sw.ElapsedMilliseconds;
				long num4 = Interlocked.Read(ref totalBytes);
				if (!warmed.Flag && elapsedMilliseconds >= 600)
				{
					warmed.Flag = true;
					num3 = elapsedMilliseconds;
				}
				long num5 = Math.Max(1L, elapsedMilliseconds - num2);
				long num6 = Math.Max(0L, num4 - num);
				double num7 = (double)num6 * 8.0 / ((double)num5 * 1000.0);
				num = num4;
				num2 = elapsedMilliseconds;
				_liveMbps = ((_liveMbps <= 0.01) ? num7 : (_liveMbps * 0.45 + num7 * 0.55));
				if (warmed.Flag && elapsedMilliseconds > num3 + 100)
				{
					long num8 = Interlocked.Read(ref postWarmupBytes);
					_downMbps = (double)num8 * 8.0 / ((double)(elapsedMilliseconds - num3) * 1000.0);
				}
				else if (elapsedMilliseconds > 100)
				{
					_downMbps = (double)num4 * 8.0 / ((double)elapsedMilliseconds * 1000.0);
				}
				lock (_sampleLock)
				{
					_sparkSamples.Add((float)Math.Max(0.0, _liveMbps));
					if (_sparkSamples.Count > 36)
					{
						_sparkSamples.RemoveAt(0);
					}
				}
				_progress = 0.18f + 0.5f * Math.Min(1f, (float)elapsedMilliseconds / 5500f);
			}
			for (int k = 0; k < 4; k++)
			{
				try
				{
					array[k].Join(350);
				}
				catch
				{
				}
			}
			long num9 = Interlocked.Read(ref postWarmupBytes);
			long num10 = Math.Max(1L, sw.ElapsedMilliseconds - num3);
			if (num9 > 0 && num3 > 0)
			{
				_downMbps = (double)num9 * 8.0 / ((double)num10 * 1000.0);
			}
			else if (totalBytes > 0)
			{
				_downMbps = (double)totalBytes * 8.0 / ((double)Math.Max(1L, sw.ElapsedMilliseconds) * 1000.0);
			}
		}

		private static void MeasureUploadSpeed()
		{
			long sentBytes = 0L;
			byte[] chunk = new byte[524288];
			for (int i = 0; i < chunk.Length; i += 64)
			{
				chunk[i] = (byte)((uint)i & 0xFFu);
			}
			Stopwatch sw = Stopwatch.StartNew();
			Thread[] array = new Thread[2];
			for (int j = 0; j < array.Length; j++)
			{
				array[j] = new Thread((ThreadStart)delegate
				{
					while (!_cancelFlag && sw.ElapsedMilliseconds < 4000)
					{
						HttpWebRequest httpWebRequest = null;
						try
						{
							httpWebRequest = (HttpWebRequest)WebRequest.Create("https://speed.cloudflare.com/__up");
							httpWebRequest.Method = "POST";
							httpWebRequest.Proxy = null;
							httpWebRequest.Timeout = 3500;
							httpWebRequest.ReadWriteTimeout = 3500;
							httpWebRequest.ContentType = "application/octet-stream";
							httpWebRequest.ContentLength = chunk.Length;
							httpWebRequest.UserAgent = "Mozilla/5.0";
							using (Stream stream = httpWebRequest.GetRequestStream())
							{
								int num8 = 0;
								while (num8 < chunk.Length && !_cancelFlag && sw.ElapsedMilliseconds < 4000)
								{
									int num9 = Math.Min(32768, chunk.Length - num8);
									stream.Write(chunk, num8, num9);
									num8 += num9;
									Interlocked.Add(ref sentBytes, num9);
								}
							}
							using ((HttpWebResponse)httpWebRequest.GetResponse())
							{
							}
						}
						catch
						{
							Thread.Sleep(200);
							break;
						}
						finally
						{
							try
							{
								if (httpWebRequest != null)
								{
									httpWebRequest.Abort();
								}
							}
							catch
							{
							}
						}
					}
				});
				array[j].IsBackground = true;
				array[j].Start();
			}
			long num = 0L;
			long num2 = 0L;
			while (!_cancelFlag && sw.ElapsedMilliseconds < 4000)
			{
				Thread.Sleep(180);
				long elapsedMilliseconds = sw.ElapsedMilliseconds;
				long num3 = Interlocked.Read(ref sentBytes);
				long num4 = Math.Max(1L, elapsedMilliseconds - num2);
				long num5 = Math.Max(0L, num3 - num);
				double num6 = (double)num5 * 8.0 / ((double)num4 * 1000.0);
				num = num3;
				num2 = elapsedMilliseconds;
				if (num3 > 0)
				{
					_liveMbps = ((_liveMbps <= 0.01) ? num6 : (_liveMbps * 0.45 + num6 * 0.55));
					_upMbps = (double)num3 * 8.0 / ((double)Math.Max(1L, elapsedMilliseconds) * 1000.0);
					lock (_sampleLock)
					{
						_sparkSamples.Add((float)Math.Max(0.0, _liveMbps));
						if (_sparkSamples.Count > 36)
						{
							_sparkSamples.RemoveAt(0);
						}
					}
				}
				_progress = 0.68f + 0.3f * Math.Min(1f, (float)elapsedMilliseconds / 4000f);
			}
			for (int k = 0; k < array.Length; k++)
			{
				try
				{
					array[k].Join(350);
				}
				catch
				{
				}
			}
			long num7 = Interlocked.Read(ref sentBytes);
			if (num7 > 0)
			{
				_upMbps = (double)num7 * 8.0 / ((double)Math.Max(1L, sw.ElapsedMilliseconds) * 1000.0);
			}
		}

		private static string FormatNum(double val)
		{
			if (val < 0.0)
			{
				return "--";
			}
			if (val >= 100.0)
			{
				return val.ToString("F0");
			}
			if (val >= 10.0)
			{
				return val.ToString("F1");
			}
			return val.ToString("F2");
		}

		private static string FormatMBps(double mbps)
		{
			if (mbps < 0.0)
			{
				return "--";
			}
			return FormatNum(mbps / 8.0) + " MB/s";
		}

		public static void DrawPanel(Graphics g, RectangleF panelRect, bool isLight, Color divider, Color textPrimary, Color textSecondary, Color accent, Color accentBright, float scale, int hoverId)
		{
			if (g == null || panelRect.IsEmpty)
			{
				return;
			}
			float num = ((scale > 0.1f) ? scale : 1f);
			float num2 = 10f * num;
			float num3 = 8f * num;
			float num4 = panelRect.Width - num2 * 2f;
			float num5 = panelRect.X + num2;
			float num6 = panelRect.Y + num3;
			bool tunBlocked = _tunBlocked;
			bool isTesting = IsTesting;
			float num7 = 22f * num;
			Color color;
			string s;
			if (tunBlocked)
			{
				color = Color.FromArgb(245, 158, 11);
				s = "TUN 模式已开启 · 禁止测速";
			}
			else if (_phase == 1)
			{
				color = Color.FromArgb(56, 189, 248);
				s = "正在探测网络延迟...";
			}
			else if (_phase == 2)
			{
				color = Color.FromArgb(56, 189, 248);
				s = "正在测下载" + (string.IsNullOrEmpty(_activeNodeName) ? "..." : (" · " + _activeNodeName));
			}
			else if (_phase == 3)
			{
				color = Color.FromArgb(168, 85, 247);
				s = "正在测上传速度...";
			}
			else if (_phase == 4)
			{
				color = Color.FromArgb(34, 197, 94);
				s = "测速完成 · 带宽评估结果";
			}
			else if (_phase == 5)
			{
				color = Color.FromArgb(239, 68, 68);
				s = (string.IsNullOrEmpty(_statusNote) ? "测速失败" : _statusNote);
			}
			else
			{
				color = accentBright;
				s = "网络测速 · TUN 已关闭就绪";
			}
			float num8 = 7f * num;
			using (SolidBrush brush = new SolidBrush(color))
			{
				g.FillEllipse(brush, num5 + 1f * num, num6 + (num7 - num8) * 0.5f, num8, num8);
			}
			using (Font font = new Font("Microsoft YaHei UI", 11f * num, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush2 = new SolidBrush(tunBlocked ? Color.FromArgb(245, 158, 11) : textPrimary))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.LineAlignment = StringAlignment.Center;
						stringFormat.FormatFlags = StringFormatFlags.NoWrap;
						stringFormat.Trimming = StringTrimming.EllipsisCharacter;
						g.DrawString(s, font, brush2, new RectangleF(num5 + num8 + 7f * num, num6, num4 - num8 - 10f * num, num7), stringFormat);
					}
				}
			}
			num6 += num7 + 7f * num;
			float height = 76f * num;
			RectangleF rect = new RectangleF(num5, num6, num4, height);
			if (tunBlocked)
			{
				Color color2 = (isLight ? Color.FromArgb(24, 245, 158, 11) : Color.FromArgb(28, 245, 158, 11));
				Color color3 = Color.FromArgb(125, 245, 158, 11);
				using (GraphicsPath path = DesktopTools.CreateRoundedRect(rect, 9f * num))
				{
					using (SolidBrush brush3 = new SolidBrush(color2))
					{
						using (Pen pen = new Pen(color3, 1.1f))
						{
							g.FillPath(brush3, path);
							g.DrawPath(pen, path);
						}
					}
				}
				DrawLockBadge(g, rect.Left + 26f * num, rect.Top + rect.Height * 0.5f, num);
				using (Font font2 = new Font("Microsoft YaHei UI", 12.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (Font font3 = new Font("Microsoft YaHei UI", 10.5f * num, FontStyle.Regular, GraphicsUnit.Pixel))
					{
						using (SolidBrush brush4 = new SolidBrush(isLight ? Color.FromArgb(180, 83, 9) : Color.FromArgb(251, 191, 36)))
						{
							using (SolidBrush brush5 = new SolidBrush(textSecondary))
							{
								using (StringFormat stringFormat2 = new StringFormat())
								{
									stringFormat2.LineAlignment = StringAlignment.Center;
									stringFormat2.FormatFlags = StringFormatFlags.NoWrap;
									stringFormat2.Trimming = StringTrimming.EllipsisCharacter;
									float x = rect.Left + 48f * num;
									float width = rect.Width - 56f * num;
									g.DrawString("检测到 TUN 模式已开启，已禁用测速", font2, brush4, new RectangleF(x, rect.Top + 15f * num, width, 22f * num), stringFormat2);
									g.DrawString("请先关闭 TUN 模式后再测速，以免影响宽带真实速度", font3, brush5, new RectangleF(x, rect.Top + 39f * num, width, 20f * num), stringFormat2);
								}
							}
						}
					}
				}
			}
			else
			{
				Color color4 = (isLight ? Color.FromArgb(14, 15, 23, 42) : Color.FromArgb(22, 255, 255, 255));
				using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(rect, 9f * num))
				{
					using (SolidBrush brush6 = new SolidBrush(color4))
					{
						using (Pen pen2 = new Pen(divider, 1f))
						{
							g.FillPath(brush6, path2);
							g.DrawPath(pen2, path2);
						}
					}
				}
				float[] array;
				lock (_sampleLock)
				{
					array = _sparkSamples.ToArray();
				}
				Color color5 = ((_phase == 3) ? Color.FromArgb(168, 85, 247) : ((_phase == 4) ? Color.FromArgb(34, 197, 94) : Color.FromArgb(56, 189, 248)));
				GraphicsState gstate = g.Save();
				using (GraphicsPath clip = DesktopTools.CreateRoundedRect(rect, 9f * num))
				{
					g.SetClip(clip);
					if (array.Length >= 2)
					{
						float num9 = 10f;
						for (int i = 0; i < array.Length; i++)
						{
							if (array[i] > num9)
							{
								num9 = array[i];
							}
						}
						num9 *= 1.15f;
						float num10 = ((_phase == 4) ? 0.58f : 0.46f);
						RectangleF rect2 = new RectangleF(rect.Left + rect.Width * num10, rect.Top + 10f * num, rect.Width * (0.98f - num10), rect.Height - 16f * num);
						PointF[] array2 = new PointF[array.Length];
						for (int j = 0; j < array.Length; j++)
						{
							float x2 = rect2.Left + (float)j / (float)(array.Length - 1) * rect2.Width;
							float y = rect2.Bottom - array[j] / num9 * rect2.Height;
							array2[j] = new PointF(x2, y);
						}
						using (GraphicsPath graphicsPath = new GraphicsPath())
						{
							graphicsPath.AddLines(array2);
							graphicsPath.AddLine(array2[array2.Length - 1].X, rect2.Bottom, array2[0].X, rect2.Bottom);
							graphicsPath.CloseFigure();
							using (LinearGradientBrush brush7 = new LinearGradientBrush(rect2, Color.FromArgb(68, color5), Color.FromArgb(0, color5), LinearGradientMode.Vertical))
							{
								g.FillPath(brush7, graphicsPath);
							}
						}
						using (Pen pen3 = new Pen(color5, Math.Max(1.6f, 1.9f * num)))
						{
							pen3.LineJoin = LineJoin.Round;
							g.DrawLines(pen3, array2);
						}
					}
					if (isTesting && _progress > 0.01f)
					{
						float width2 = rect.Width * Math.Max(0.03f, Math.Min(1f, _progress));
						RectangleF rect3 = new RectangleF(rect.Left, rect.Bottom - 3f * num, width2, 3f * num);
						using (LinearGradientBrush brush8 = new LinearGradientBrush(rect, Color.FromArgb(56, 189, 248), Color.FromArgb(129, 140, 248), LinearGradientMode.Horizontal))
						{
							g.FillRectangle(brush8, rect3);
						}
					}
				}
				g.Restore(gstate);
				float num11 = rect.Left + 12f * num;
				if (_phase == 4 && _downMbps > 0.0)
				{
					string s2 = "相当于 " + EstimateBroadbandTier(_downMbps);
					string arg = FormatNum(_downMbps / 8.0);
					string s3 = ((_upMbps >= 0.0) ? string.Format("下载 {0} MB/秒 · 上传 {1} MB/秒", arg, FormatNum(_upMbps / 8.0)) : string.Format("下载速度约 {0} MB/秒", arg));
					using (Font font4 = new Font("Microsoft YaHei UI", 17.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
					{
						using (Font font5 = new Font("Microsoft YaHei UI", 11f * num, FontStyle.Regular, GraphicsUnit.Pixel))
						{
							using (SolidBrush brush9 = new SolidBrush(isLight ? Color.FromArgb(5, 150, 105) : Color.FromArgb(74, 222, 128)))
							{
								using (SolidBrush brush10 = new SolidBrush(textPrimary))
								{
									g.DrawString(s2, font4, brush9, num11, rect.Top + 14f * num);
									g.DrawString(s3, font5, brush10, num11 + 1f * num, rect.Top + 44f * num);
								}
							}
						}
					}
				}
				else
				{
					double num12 = (isTesting ? _liveMbps : (-1.0));
					string text = ((num12 >= 0.0) ? FormatNum(num12 / 8.0) : "0.0");
					string s4 = ((_phase == 2) ? "正在测量实时下载速率..." : ((_phase == 3) ? "正在测量实时上传速率..." : ((_phase == 1) ? "正在探测网络延迟..." : "点击下方按钮检测宽带速度")));
					using (Font font6 = new Font("Consolas", 26f * num, FontStyle.Bold, GraphicsUnit.Pixel))
					{
						using (Font font7 = new Font("Consolas", 11.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
						{
							using (Font font8 = new Font("Microsoft YaHei UI", 10.5f * num, FontStyle.Regular, GraphicsUnit.Pixel))
							{
								using (SolidBrush brush11 = new SolidBrush(isTesting ? color5 : textPrimary))
								{
									using (SolidBrush brush12 = new SolidBrush(textSecondary))
									{
										g.DrawString(text, font6, brush11, num11, rect.Top + 11f * num);
										g.DrawString("MB/s", font7, brush12, num11 + g.MeasureString(text, font6).Width - 2f * num, rect.Top + 23f * num);
										g.DrawString(s4, font8, brush12, num11 + 2f * num, rect.Top + 47f * num);
									}
								}
							}
						}
					}
				}
			}
			num6 = rect.Bottom + 7f * num;
			float num13 = 50f * num;
			float num14 = 6f * num;
			float num15 = (num4 - num14 * 2f) / 3f;
			string value = ((_pingMs >= 0.0) ? string.Format("{0:F0} ms", _pingMs) : "--");
			string label = ((_jitterMs >= 0.0) ? string.Format("延迟 · 抖动{0:F0}ms", _jitterMs) : "网络延迟");
			Color valColor = ((_pingMs < 0.0) ? textPrimary : ((_pingMs < 45.0) ? Color.FromArgb(34, 197, 94) : ((_pingMs < 110.0) ? Color.FromArgb(245, 158, 11) : Color.FromArgb(239, 68, 68))));
			string value2 = FormatMBps(_downMbps);
			string value3 = FormatMBps(_upMbps);
			DrawMetricCard(g, new RectangleF(num5, num6, num15, num13), label, value, valColor, _phase == 1, isLight, divider, textSecondary, Color.FromArgb(56, 189, 248), num);
			DrawMetricCard(g, new RectangleF(num5 + num15 + num14, num6, num15, num13), "下载速度", value2, (_downMbps >= 0.0) ? Color.FromArgb(56, 189, 248) : textPrimary, _phase == 2, isLight, divider, textSecondary, Color.FromArgb(56, 189, 248), num);
			DrawMetricCard(g, new RectangleF(num5 + (num15 + num14) * 2f, num6, num4 - (num15 + num14) * 2f, num13), "上传速度", value3, (_upMbps >= 0.0) ? Color.FromArgb(192, 132, 252) : textPrimary, _phase == 3, isLight, divider, textSecondary, Color.FromArgb(168, 85, 247), num);
			num6 += num13 + 8f * num;
			float height2 = 34f * num;
			_btnAction = new RectangleF(num5, num6, num4, height2);
			bool flag = hoverId == 51;
			using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(_btnAction, 8.5f * num))
			{
				if (tunBlocked)
				{
					Color color6 = (isLight ? Color.FromArgb(22, 15, 23, 42) : Color.FromArgb(24, 255, 255, 255));
					using (SolidBrush brush13 = new SolidBrush(color6))
					{
						using (Pen pen4 = new Pen(Color.FromArgb(90, 245, 158, 11), 1f))
						{
							g.FillPath(brush13, path3);
							g.DrawPath(pen4, path3);
						}
					}
				}
				else if (isTesting)
				{
					Color color7 = (flag ? Color.FromArgb(248, 113, 113) : Color.FromArgb(239, 68, 68));
					Color color8 = (flag ? Color.FromArgb(251, 146, 60) : Color.FromArgb(234, 88, 12));
					using (LinearGradientBrush brush14 = new LinearGradientBrush(_btnAction, color7, color8, LinearGradientMode.Horizontal))
					{
						g.FillPath(brush14, path3);
					}
				}
				else
				{
					Color color9 = (flag ? Color.FromArgb(72, 198, 252) : Color.FromArgb(14, 165, 233));
					Color color10 = (flag ? Color.FromArgb(129, 140, 248) : Color.FromArgb(99, 102, 241));
					using (LinearGradientBrush brush15 = new LinearGradientBrush(_btnAction, color9, color10, LinearGradientMode.Horizontal))
					{
						using (Pen pen5 = new Pen(Color.FromArgb(70, 255, 255, 255), 1f))
						{
							g.FillPath(brush15, path3);
							g.DrawPath(pen5, path3);
						}
					}
				}
			}
			string s5 = (tunBlocked ? "请先关闭 TUN 模式后再测速" : (isTesting ? "■ 停止测速" : ((_phase == 4) ? "↻ 重新测速" : "▶ 开始测速")));
			using (Font font9 = new Font("Microsoft YaHei UI", 12.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush16 = new SolidBrush(tunBlocked ? Color.FromArgb(245, 158, 11) : Color.White))
				{
					using (StringFormat stringFormat3 = new StringFormat())
					{
						stringFormat3.Alignment = StringAlignment.Center;
						stringFormat3.LineAlignment = StringAlignment.Center;
						g.DrawString(s5, font9, brush16, _btnAction, stringFormat3);
					}
				}
			}
		}

		private static void DrawMetricCard(Graphics g, RectangleF r, string label, string value, Color valColor, bool active, bool isLight, Color divider, Color textSec, Color activeCol, float s)
		{
			Color color = (active ? Color.FromArgb(isLight ? 24 : 34, activeCol) : (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(20, 255, 255, 255)));
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(r, 7.5f * s))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					using (Pen pen = new Pen(active ? activeCol : divider, active ? 1.2f : 1f))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
			using (Font font = new Font("Microsoft YaHei UI", 9.6f * s, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (Font font2 = new Font("Consolas", 12.5f * s, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush2 = new SolidBrush(textSec))
					{
						using (SolidBrush brush3 = new SolidBrush(valColor))
						{
							using (StringFormat stringFormat = new StringFormat())
							{
								stringFormat.Alignment = StringAlignment.Center;
								stringFormat.LineAlignment = StringAlignment.Center;
								stringFormat.FormatFlags = StringFormatFlags.NoWrap;
								stringFormat.Trimming = StringTrimming.EllipsisCharacter;
								g.DrawString(label, font, brush2, new RectangleF(r.Left + 2f * s, r.Top + 5f * s, r.Width - 4f * s, 16f * s), stringFormat);
								g.DrawString(value, font2, brush3, new RectangleF(r.Left + 2f * s, r.Top + 23f * s, r.Width - 4f * s, 22f * s), stringFormat);
							}
						}
					}
				}
			}
		}

		private static void DrawLockBadge(Graphics g, float cx, float cy, float s)
		{
			float num = 14f * s;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(42, 245, 158, 11)))
			{
				g.FillEllipse(brush, cx - num, cy - num, num * 2f, num * 2f);
			}
			Color color = Color.FromArgb(245, 158, 11);
			using (Pen pen = new Pen(color, Math.Max(1.6f, 1.8f * s)))
			{
				using (SolidBrush brush2 = new SolidBrush(color))
				{
					g.DrawArc(pen, cx - 4.2f * s, cy - 8.5f * s, 8.4f * s, 9.5f * s, 180f, 180f);
					using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(cx - 6.2f * s, cy - 2.2f * s, 12.4f * s, 9.2f * s), 2.2f * s))
					{
						g.FillPath(brush2, path);
					}
				}
			}
		}

		public static void DisposeAll()
		{
			StopTest();
			try
			{
				if (_uiTimer != null)
				{
					_uiTimer.Stop();
					_uiTimer.Dispose();
					_uiTimer = null;
				}
			}
			catch
			{
			}
		}
	}
}
