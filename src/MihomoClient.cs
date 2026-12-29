using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace ClashTunWidget
{
	internal sealed class MihomoClient
	{
		private readonly object _epLock = new object();

		private MihomoEndpoint _endpoint;

		private TunConfigSnapshot _lastKnownTun = new TunConfigSnapshot();

		private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

		public MihomoClient()
		{
			LoadTunDefaultsFromYaml();
		}

		private void LoadTunDefaultsFromYaml()
		{
			try
			{
				string[] array = new string[2]
				{
					Path.Combine(VergeSyncHelper.VergeDir, "clash-verge.yaml"),
					Path.Combine(VergeSyncHelper.VergeDir, "config.yaml")
				};
				string[] array2 = array;
				foreach (string path in array2)
				{
					if (!File.Exists(path))
					{
						continue;
					}
					string input = File.ReadAllText(path, Encoding.UTF8);
					Match match = Regex.Match(input, "(?m)^tun:\\s*\\r?\\n((?:[ \\t]+.*\\r?\\n?)*)");
					if (match.Success)
					{
						string value = match.Groups[1].Value;
						Match match2 = Regex.Match(value, "(?m)^\\s+stack:\\s*([^\\r\\n#]+)");
						if (match2.Success)
						{
							_lastKnownTun.Stack = match2.Groups[1].Value.Trim().Trim('\'', '"');
						}
						Match match3 = Regex.Match(value, "(?m)^\\s+device:\\s*([^\\r\\n#]+)");
						if (match3.Success)
						{
							_lastKnownTun.Device = match3.Groups[1].Value.Trim().Trim('\'', '"');
						}
						Match match4 = Regex.Match(value, "(?m)^\\s+auto-route:\\s*(true|false)", RegexOptions.IgnoreCase);
						if (match4.Success)
						{
							_lastKnownTun.AutoRoute = string.Equals(match4.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
						}
						Match match5 = Regex.Match(value, "(?m)^\\s+strict-route:\\s*(true|false)", RegexOptions.IgnoreCase);
						if (match5.Success)
						{
							_lastKnownTun.StrictRoute = string.Equals(match5.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
						}
						Match match6 = Regex.Match(value, "(?m)^\\s+auto-detect-interface:\\s*(true|false)", RegexOptions.IgnoreCase);
						if (match6.Success)
						{
							_lastKnownTun.AutoDetectInterface = string.Equals(match6.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
						}
						Match match7 = Regex.Match(value, "(?m)^\\s+mtu:\\s*(\\d+)");
						int result;
						if (match7.Success && int.TryParse(match7.Groups[1].Value, out result) && result > 0)
						{
							_lastKnownTun.Mtu = result;
						}
						break;
					}
				}
			}
			catch
			{
			}
		}

		private List<MihomoEndpoint> EnumerateCandidates()
		{
			List<MihomoEndpoint> list = new List<MihomoEndpoint>();
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			try
			{
				string[] files = Directory.GetFiles("\\\\.\\pipe\\");
				List<string> list2 = new List<string>();
				List<string> list3 = new List<string>();
				string[] array = files;
				foreach (string text in array)
				{
					string text2 = (text.StartsWith("\\\\.\\pipe\\", StringComparison.OrdinalIgnoreCase) ? text.Substring(9) : text);
					if (text2.IndexOf("verge-mihomo", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						if (text2.IndexOf("production", StringComparison.OrdinalIgnoreCase) >= 0)
						{
							list2.Add(text2);
						}
						else
						{
							list3.Add(text2);
						}
					}
				}
				foreach (string item in list2)
				{
					if (hashSet.Add(item))
					{
						list.Add(new MihomoEndpoint
						{
							IsPipe = true,
							PipeName = item
						});
					}
				}
				foreach (string item2 in list3)
				{
					if (hashSet.Add(item2))
					{
						list.Add(new MihomoEndpoint
						{
							IsPipe = true,
							PipeName = item2
						});
					}
				}
			}
			catch
			{
			}
			try
			{
				string[] array2 = new string[2]
				{
					Path.Combine(VergeSyncHelper.VergeDir, "clash-verge.yaml"),
					Path.Combine(VergeSyncHelper.VergeDir, "config.yaml")
				};
				string[] array3 = array2;
				foreach (string path in array3)
				{
					if (!File.Exists(path))
					{
						continue;
					}
					string input = File.ReadAllText(path, Encoding.UTF8);
					string secret = "";
					Match match = Regex.Match(input, "(?m)^secret:\\s*([^\\r\\n#]+)");
					if (match.Success)
					{
						secret = match.Groups[1].Value.Trim().Trim('\'', '"');
					}
					Match match2 = Regex.Match(input, "(?m)^external-controller-pipe:\\s*([^\\r\\n#]+)");
					if (match2.Success)
					{
						string text3 = match2.Groups[1].Value.Trim().Trim('\'', '"');
						string text4 = (text3.StartsWith("\\\\.\\pipe\\", StringComparison.OrdinalIgnoreCase) ? text3.Substring(9) : text3);
						if (!string.IsNullOrEmpty(text4) && hashSet.Add(text4))
						{
							list.Add(new MihomoEndpoint
							{
								IsPipe = true,
								PipeName = text4,
								Secret = secret
							});
						}
					}
					Match match3 = Regex.Match(input, "(?m)^external-controller:\\s*([^\\r\\n#]+)");
					if (!match3.Success)
					{
						continue;
					}
					string text5 = match3.Groups[1].Value.Trim().Trim('\'', '"');
					int num = text5.LastIndexOf(':');
					if (num > 0)
					{
						string text6 = text5.Substring(0, num);
						if (text6 == "0.0.0.0" || text6 == "::")
						{
							text6 = "127.0.0.1";
						}
						int result;
						if (int.TryParse(text5.Substring(num + 1), out result) && result > 0)
						{
							list.Add(new MihomoEndpoint
							{
								IsPipe = false,
								Host = text6,
								Port = result,
								Secret = secret
							});
						}
					}
				}
			}
			catch
			{
			}
			return list;
		}

		private Stream OpenRawStream(MihomoEndpoint ep, int timeoutMs)
		{
			if (ep.IsPipe)
			{
				NamedPipeClientStream namedPipeClientStream = new NamedPipeClientStream(".", ep.PipeName, PipeDirection.InOut);
				namedPipeClientStream.Connect(timeoutMs);
				return namedPipeClientStream;
			}
			TcpClient tcpClient = new TcpClient();
			IAsyncResult asyncResult = tcpClient.BeginConnect(ep.Host, ep.Port, null, null);
			if (!asyncResult.AsyncWaitHandle.WaitOne(timeoutMs))
			{
				tcpClient.Close();
				throw new TimeoutException("TCP connect timeout");
			}
			tcpClient.EndConnect(asyncResult);
			tcpClient.ReceiveTimeout = timeoutMs;
			tcpClient.SendTimeout = timeoutMs;
			return tcpClient.GetStream();
		}

		private bool SendRequest(MihomoEndpoint ep, string method, string path, string jsonBody, out int statusCode, out string responseBody, int timeoutMs = 2500)
		{
			statusCode = 0;
			responseBody = "";
			try
			{
				using (Stream stream = OpenRawStream(ep, timeoutMs))
				{
					byte[] array = (string.IsNullOrEmpty(jsonBody) ? new byte[0] : Encoding.UTF8.GetBytes(jsonBody));
					StringBuilder stringBuilder = new StringBuilder();
					stringBuilder.Append(method).Append(' ').Append(path)
						.Append(" HTTP/1.1\r\nHost: localhost\r\n");
					if (!ep.IsPipe && !string.IsNullOrEmpty(ep.Secret))
					{
						stringBuilder.Append("Authorization: Bearer ").Append(ep.Secret).Append("\r\n");
					}
					if (array.Length > 0)
					{
						stringBuilder.Append("Content-Type: application/json\r\nContent-Length: ").Append(array.Length).Append("\r\n");
					}
					stringBuilder.Append("Connection: close\r\n\r\n");
					byte[] bytes = Encoding.ASCII.GetBytes(stringBuilder.ToString());
					stream.Write(bytes, 0, bytes.Length);
					if (array.Length > 0)
					{
						stream.Write(array, 0, array.Length);
					}
					stream.Flush();
					using (MemoryStream memoryStream = new MemoryStream())
					{
						byte[] array2 = new byte[4096];
						int count;
						while ((count = stream.Read(array2, 0, array2.Length)) > 0)
						{
							memoryStream.Write(array2, 0, count);
						}
						byte[] array3 = memoryStream.ToArray();
						int num = FindHeaderEnd(array3);
						if (num < 0)
						{
							return false;
						}
						string @string = Encoding.ASCII.GetString(array3, 0, num);
						int num2 = @string.IndexOf('\n');
						string text = ((num2 > 0) ? @string.Substring(0, num2).Trim() : @string.Trim());
						string[] array4 = text.Split(' ');
						if (array4.Length < 2 || !int.TryParse(array4[1], out statusCode))
						{
							return false;
						}
						int num3 = num + 4;
						int num4 = array3.Length - num3;
						if (num4 > 0)
						{
							if (@string.IndexOf("Transfer-Encoding: chunked", StringComparison.OrdinalIgnoreCase) >= 0)
							{
								responseBody = DecodeChunked(array3, num3, num4);
							}
							else
							{
								responseBody = Encoding.UTF8.GetString(array3, num3, num4);
							}
						}
						return true;
					}
				}
			}
			catch
			{
				return false;
			}
		}

		private static int FindHeaderEnd(byte[] data)
		{
			for (int i = 0; i <= data.Length - 4; i++)
			{
				if (data[i] == 13 && data[i + 1] == 10 && data[i + 2] == 13 && data[i + 3] == 10)
				{
					return i;
				}
			}
			return -1;
		}

		private static string DecodeChunked(byte[] raw, int offset, int length)
		{
			StringBuilder stringBuilder = new StringBuilder();
			int num = offset;
			int num2 = offset + length;
			while (num < num2)
			{
				int num3 = -1;
				for (int i = num; i < num2 - 1; i++)
				{
					if (raw[i] == 13 && raw[i + 1] == 10)
					{
						num3 = i;
						break;
					}
				}
				if (num3 < 0)
				{
					break;
				}
				string text = Encoding.ASCII.GetString(raw, num, num3 - num).Trim();
				int num4 = text.IndexOf(';');
				if (num4 >= 0)
				{
					text = text.Substring(0, num4);
				}
				int result;
				if (!int.TryParse(text, NumberStyles.HexNumber, null, out result) || result <= 0)
				{
					break;
				}
				num = num3 + 2;
				if (num + result > num2)
				{
					result = num2 - num;
				}
				stringBuilder.Append(Encoding.UTF8.GetString(raw, num, result));
				num += result + 2;
			}
			return stringBuilder.ToString();
		}

		private MihomoEndpoint EnsureEndpoint(out string initialConfigBody)
		{
			initialConfigBody = null;
			MihomoEndpoint endpoint;
			lock (_epLock)
			{
				endpoint = _endpoint;
			}
			int statusCode;
			string responseBody;
			if (endpoint != null && SendRequest(endpoint, "GET", "/configs", null, out statusCode, out responseBody, 1500) && statusCode == 200)
			{
				initialConfigBody = responseBody;
				return endpoint;
			}
			foreach (MihomoEndpoint item in EnumerateCandidates())
			{
				int statusCode2;
				string responseBody2;
				if (SendRequest(item, "GET", "/configs", null, out statusCode2, out responseBody2, 1500) && statusCode2 == 200)
				{
					lock (_epLock)
					{
						_endpoint = item;
					}
					initialConfigBody = responseBody2;
					return item;
				}
			}
			lock (_epLock)
			{
				_endpoint = null;
			}
			return null;
		}

		public MihomoStatus GetStatus()
		{
			MihomoStatus mihomoStatus = new MihomoStatus();
			mihomoStatus.Connected = false;
			MihomoStatus mihomoStatus2 = mihomoStatus;
			string initialConfigBody;
			MihomoEndpoint mihomoEndpoint = EnsureEndpoint(out initialConfigBody);
			if (mihomoEndpoint == null || string.IsNullOrEmpty(initialConfigBody))
			{
				return mihomoStatus2;
			}
			try
			{
				Dictionary<string, object> dictionary = _json.Deserialize<Dictionary<string, object>>(initialConfigBody);
				if (dictionary == null)
				{
					return mihomoStatus2;
				}
				mihomoStatus2.Connected = true;
				if (dictionary.ContainsKey("mode") && dictionary["mode"] != null)
				{
					mihomoStatus2.ProxyMode = dictionary["mode"].ToString().ToLowerInvariant();
				}
				if (dictionary.ContainsKey("tun") && dictionary["tun"] is Dictionary<string, object>)
				{
					Dictionary<string, object> dictionary2 = (Dictionary<string, object>)dictionary["tun"];
					bool enable = (mihomoStatus2.TunEnabled = dictionary2.ContainsKey("enable") && Convert.ToBoolean(dictionary2["enable"]));
					TunConfigSnapshot tunConfigSnapshot = new TunConfigSnapshot();
					tunConfigSnapshot.Enable = enable;
					tunConfigSnapshot.Device = GetStr(dictionary2, "device", _lastKnownTun.Device);
					tunConfigSnapshot.Stack = GetStr(dictionary2, "stack", _lastKnownTun.Stack);
					tunConfigSnapshot.AutoRoute = GetBool(dictionary2, "auto-route", _lastKnownTun.AutoRoute);
					tunConfigSnapshot.StrictRoute = GetBool(dictionary2, "strict-route", _lastKnownTun.StrictRoute);
					tunConfigSnapshot.AutoDetectInterface = GetBool(dictionary2, "auto-detect-interface", _lastKnownTun.AutoDetectInterface);
					tunConfigSnapshot.Mtu = GetInt(dictionary2, "mtu", _lastKnownTun.Mtu);
					tunConfigSnapshot.DnsHijack = GetStrList(dictionary2, "dns-hijack", _lastKnownTun.DnsHijack);
					tunConfigSnapshot.Inet4Address = GetStrList(dictionary2, "inet4-address", _lastKnownTun.Inet4Address);
					TunConfigSnapshot tunConfigSnapshot2 = tunConfigSnapshot;
					if (string.IsNullOrEmpty(tunConfigSnapshot2.Device))
					{
						tunConfigSnapshot2.Device = "Meta";
					}
					if (string.IsNullOrEmpty(tunConfigSnapshot2.Stack))
					{
						tunConfigSnapshot2.Stack = "gvisor";
					}
					if (tunConfigSnapshot2.Mtu <= 0)
					{
						tunConfigSnapshot2.Mtu = 1500;
					}
					if (tunConfigSnapshot2.DnsHijack == null || tunConfigSnapshot2.DnsHijack.Count == 0)
					{
						tunConfigSnapshot2.DnsHijack = new List<string> { "any:53" };
					}
					if (tunConfigSnapshot2.Inet4Address == null || tunConfigSnapshot2.Inet4Address.Count == 0)
					{
						tunConfigSnapshot2.Inet4Address = new List<string> { "198.18.0.1/30" };
					}
					_lastKnownTun = tunConfigSnapshot2;
					mihomoStatus2.TunConfig = tunConfigSnapshot2;
				}
			}
			catch
			{
				mihomoStatus2.Connected = false;
			}
			return mihomoStatus2;
		}

		public bool SetTunEnabledDirect(bool enable, out string errorMsg)
		{
			errorMsg = null;
			string initialConfigBody;
			MihomoEndpoint mihomoEndpoint = EnsureEndpoint(out initialConfigBody);
			if (mihomoEndpoint == null)
			{
				errorMsg = "未检测到正在运行的 Clash Verge 内核";
				return false;
			}
			string jsonBody;
			if (!enable)
			{
				jsonBody = "{\"tun\":{\"enable\":false}}";
			}
			else
			{
				TunConfigSnapshot tunConfigSnapshot = _lastKnownTun ?? new TunConfigSnapshot();
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("enable", true);
				dictionary.Add("device", string.IsNullOrEmpty(tunConfigSnapshot.Device) ? "Meta" : tunConfigSnapshot.Device);
				dictionary.Add("stack", string.IsNullOrEmpty(tunConfigSnapshot.Stack) ? "gvisor" : tunConfigSnapshot.Stack.ToLowerInvariant());
				dictionary.Add("auto-route", tunConfigSnapshot.AutoRoute);
				dictionary.Add("strict-route", tunConfigSnapshot.StrictRoute);
				dictionary.Add("auto-detect-interface", tunConfigSnapshot.AutoDetectInterface);
				dictionary.Add("dns-hijack", (tunConfigSnapshot.DnsHijack != null && tunConfigSnapshot.DnsHijack.Count > 0) ? tunConfigSnapshot.DnsHijack : new List<string> { "any:53" });
				dictionary.Add("mtu", (tunConfigSnapshot.Mtu > 0) ? tunConfigSnapshot.Mtu : 1500);
				dictionary.Add("inet4-address", (tunConfigSnapshot.Inet4Address != null && tunConfigSnapshot.Inet4Address.Count > 0) ? tunConfigSnapshot.Inet4Address : new List<string> { "198.18.0.1/30" });
				Dictionary<string, object> value = dictionary;
				jsonBody = _json.Serialize(new Dictionary<string, object> { { "tun", value } });
			}
			int statusCode;
			string responseBody;
			if (!SendRequest(mihomoEndpoint, "PATCH", "/configs", jsonBody, out statusCode, out responseBody, 5000))
			{
				errorMsg = "通信失败，请检查 Clash Verge 是否正常运行";
				return false;
			}
			if (statusCode < 200 || statusCode >= 300)
			{
				errorMsg = string.Format("切换失败 (HTTP {0})：{1}", statusCode, string.IsNullOrEmpty(responseBody) ? "请确认已开启服务模式或管理员权限" : responseBody.Trim());
				return false;
			}
			return true;
		}

		public bool SetProxyModeDirect(string mode, out string errorMsg)
		{
			errorMsg = null;
			string initialConfigBody;
			MihomoEndpoint mihomoEndpoint = EnsureEndpoint(out initialConfigBody);
			if (mihomoEndpoint == null)
			{
				errorMsg = "未检测到 Clash Verge 内核";
				return false;
			}
			string jsonBody = _json.Serialize(new Dictionary<string, object> { { "mode", mode } });
			int statusCode;
			string responseBody;
			if (!SendRequest(mihomoEndpoint, "PATCH", "/configs", jsonBody, out statusCode, out responseBody, 3000) || statusCode < 200 || statusCode >= 300)
			{
				errorMsg = "切换代理模式失败";
				return false;
			}
			return true;
		}

		public void StreamTraffic(Func<bool> shouldStop, Action<long, long, long, long> onTraffic, Action onDisconnected)
		{
			int disconnectBackoffMs = 1500;
			while (!shouldStop())
			{
				MihomoEndpoint mihomoEndpoint;
				lock (_epLock)
				{
					mihomoEndpoint = _endpoint;
				}
				if (mihomoEndpoint == null)
				{
					string initialConfigBody;
					mihomoEndpoint = EnsureEndpoint(out initialConfigBody);
				}
				if (mihomoEndpoint == null)
				{
					onDisconnected();
					SleepInterruptible(disconnectBackoffMs, shouldStop);
					disconnectBackoffMs = Math.Min(6000, disconnectBackoffMs + 1500);
					continue;
				}
				disconnectBackoffMs = 1500;
				try
				{
					using (Stream stream = OpenRawStream(mihomoEndpoint, 2500))
					{
						StringBuilder stringBuilder = new StringBuilder();
						stringBuilder.Append("GET /traffic HTTP/1.1\r\nHost: localhost\r\n");
						if (!mihomoEndpoint.IsPipe && !string.IsNullOrEmpty(mihomoEndpoint.Secret))
						{
							stringBuilder.Append("Authorization: Bearer ").Append(mihomoEndpoint.Secret).Append("\r\n");
						}
						stringBuilder.Append("\r\n");
						byte[] bytes = Encoding.ASCII.GetBytes(stringBuilder.ToString());
						stream.Write(bytes, 0, bytes.Length);
						stream.Flush();
						using (StreamReader streamReader = new StreamReader(stream, Encoding.UTF8))
						{
							string text;
							while (!shouldStop() && (text = streamReader.ReadLine()) != null && text.Length != 0)
							{
							}
							while (!shouldStop() && (text = streamReader.ReadLine()) != null)
							{
								text = text.Trim();
								long up;
								long down;
								long upTotal;
								long downTotal;
								if (text.Length != 0 && text[0] == '{' && TryParseTraffic(text, out up, out down, out upTotal, out downTotal))
								{
									onTraffic(up, down, upTotal, downTotal);
								}
							}
						}
					}
				}
				catch
				{
				}
				if (!shouldStop())
				{
					onDisconnected();
					SleepInterruptible(1500, shouldStop);
				}
			}
		}

		private static bool TryParseTraffic(string jsonLine, out long up, out long down, out long upTotal, out long downTotal)
		{
			up = 0L;
			down = 0L;
			upTotal = -1L;
			downTotal = -1L;
			if (!TryExtractJsonLong(jsonLine, "\"up\"", out up) || !TryExtractJsonLong(jsonLine, "\"down\"", out down))
			{
				return false;
			}
			long tmp;
			if (TryExtractJsonLong(jsonLine, "\"upTotal\"", out tmp))
			{
				upTotal = tmp;
			}
			if (TryExtractJsonLong(jsonLine, "\"downTotal\"", out tmp))
			{
				downTotal = tmp;
			}
			return true;
		}

		private static bool TryExtractJsonLong(string json, string quotedKey, out long value)
		{
			value = 0L;
			int idx = json.IndexOf(quotedKey, StringComparison.Ordinal);
			if (idx < 0)
			{
				return false;
			}
			int pos = idx + quotedKey.Length;
			int len = json.Length;
			while (pos < len && (json[pos] == ' ' || json[pos] == '\t' || json[pos] == ':'))
			{
				pos++;
			}
			if (pos >= len || json[pos] < '0' || json[pos] > '9')
			{
				return false;
			}
			long acc = 0L;
			while (pos < len)
			{
				char ch = json[pos];
				if (ch < '0' || ch > '9')
				{
					break;
				}
				acc = acc * 10L + (ch - '0');
				pos++;
			}
			value = acc;
			return true;
		}

		private static void SleepInterruptible(int totalMs, Func<bool> shouldStop)
		{
			for (int i = 0; i < totalMs; i += 100)
			{
				if (shouldStop())
				{
					break;
				}
				Thread.Sleep(100);
			}
		}

		private static string GetStr(Dictionary<string, object> d, string k, string def)
		{
			if (d.ContainsKey(k) && d[k] != null)
			{
				string text = d[k].ToString().Trim();
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
			}
			return def;
		}

		private static bool GetBool(Dictionary<string, object> d, string k, bool def)
		{
			if (d.ContainsKey(k) && d[k] != null)
			{
				try
				{
					return Convert.ToBoolean(d[k]);
				}
				catch
				{
				}
			}
			return def;
		}

		private static int GetInt(Dictionary<string, object> d, string k, int def)
		{
			if (d.ContainsKey(k) && d[k] != null)
			{
				try
				{
					return Convert.ToInt32(d[k]);
				}
				catch
				{
				}
			}
			return def;
		}

		private static List<string> GetStrList(Dictionary<string, object> d, string k, List<string> def)
		{
			if (d.ContainsKey(k) && d[k] is IEnumerable && !(d[k] is string))
			{
				List<string> list = new List<string>();
				foreach (object item in (IEnumerable)d[k])
				{
					if (item != null)
					{
						list.Add(item.ToString());
					}
				}
				if (list.Count > 0)
				{
					return list;
				}
			}
			return def;
		}
	}
}
