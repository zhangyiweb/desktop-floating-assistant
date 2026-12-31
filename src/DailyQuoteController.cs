using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal static class DailyQuoteController
	{
		public static bool Enabled = false;

		private static readonly List<int> _modeBag = new List<int>();

		private static readonly Random _rng = new Random();

		private static int _lastMode = -1;

		private static volatile bool _fetching;

		private static readonly List<string> _history = new List<string>();

		private static int _historyIndex = -1;

		public static void LoadSettings(RegistryKey key)
		{
			if (key == null)
			{
				Enabled = false;
				return;
			}
			try
			{
				object value = key.GetValue("EnableStartupQuoteV2", 0);
				Enabled = Convert.ToInt32(value) != 0;
				object value2 = key.GetValue("StartupQuoteHistory", null);
				string text = value2 as string;
				if (string.IsNullOrEmpty(text))
				{
					return;
				}
				_history.Clear();
				string[] array = text.Split(new char[1] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
				for (int i = 0; i < array.Length; i++)
				{
					string text2 = array[i].Trim();
					if (text2.Length > 0)
					{
						_history.Add(text2);
					}
				}
				_historyIndex = _history.Count - 1;
			}
			catch
			{
				Enabled = false;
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
				key.SetValue("EnableStartupQuoteV2", Enabled ? 1 : 0, RegistryValueKind.DWord);
				if (_history.Count > 0)
				{
					key.SetValue("StartupQuoteHistory", string.Join("\n", _history.ToArray()), RegistryValueKind.String);
				}
			}
			catch
			{
			}
		}

		private static void RecordShownQuote(string quote)
		{
			if (string.IsNullOrEmpty(quote))
			{
				return;
			}
			string text = quote.Replace("\r", "").Replace("\n", " ").Trim();
			if (text.Length == 0)
			{
				return;
			}
			if (_history.Count == 0 || _history[_history.Count - 1] != text)
			{
				_history.Add(text);
				if (_history.Count > 15)
				{
					_history.RemoveAt(0);
				}
			}
			_historyIndex = _history.Count - 1;
			try
			{
				using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\ClashTunWidget"))
				{
					if (registryKey != null)
					{
						registryKey.SetValue("StartupQuoteHistory", string.Join("\n", _history.ToArray()), RegistryValueKind.String);
					}
				}
			}
			catch
			{
			}
		}

		public static void PreviewPreviousQuote(Form uiOwner)
		{
			if (_history.Count == 0)
			{
				DesktopTools.ShowToast("暂无历史语录，请先预览一句", Color.FromArgb(245, 158, 11));
				return;
			}
			if (_history.Count == 1)
			{
				_historyIndex = 0;
			}
			else
			{
				_historyIndex--;
				if (_historyIndex < 0)
				{
					_historyIndex = _history.Count - 1;
				}
			}
			string quote = _history[_historyIndex];
			int mode = PickNextUpliftingMode();
			try
			{
				UpliftingQuoteEffectForm upliftingQuoteEffectForm = new UpliftingQuoteEffectForm(mode, quote);
				upliftingQuoteEffectForm.Show();
			}
			catch
			{
			}
		}

		public static void PreviewNextQuote(Form uiOwner)
		{
			if (_history.Count > 0 && _historyIndex >= 0 && _historyIndex < _history.Count - 1)
			{
				_historyIndex++;
				string quote = _history[_historyIndex];
				int mode = PickNextUpliftingMode();
				try
				{
					UpliftingQuoteEffectForm upliftingQuoteEffectForm = new UpliftingQuoteEffectForm(mode, quote);
					upliftingQuoteEffectForm.Show();
					return;
				}
				catch
				{
					return;
				}
			}
			FetchAndLaunchAsync(uiOwner, true);
		}

		public static int PickNextUpliftingMode()
		{
			if (_modeBag.Count == 0)
			{
				for (int i = 6; i <= 21; i++)
				{
					_modeBag.Add(i);
				}
			}
			int num = _rng.Next(_modeBag.Count);
			if (_modeBag.Count > 1 && _modeBag[num] == _lastMode)
			{
				num = (num + 1) % _modeBag.Count;
			}
			int num2 = _modeBag[num];
			_modeBag.RemoveAt(num);
			_lastMode = num2;
			return num2;
		}

		public static void FetchAndLaunchAsync(Form uiOwner, bool forceEvenIfDisabled)
		{
			if ((!forceEvenIfDisabled && (!Enabled || !string.IsNullOrEmpty(DesktopTools.GetSpecialDateGreeting(DateTime.Now)))) || _fetching)
			{
				return;
			}
			_fetching = true;
			Thread thread = new Thread((ThreadStart)delegate
			{
				try
				{
					string quote = FetchOnlineQuote();
					if (!string.IsNullOrEmpty(quote))
					{
						int mode = PickNextUpliftingMode();
						if (uiOwner != null && !uiOwner.IsDisposed && uiOwner.IsHandleCreated)
						{
							try
							{
								uiOwner.BeginInvoke((MethodInvoker)delegate
								{
									try
									{
										RecordShownQuote(quote);
										UpliftingQuoteEffectForm upliftingQuoteEffectForm = new UpliftingQuoteEffectForm(mode, quote);
										upliftingQuoteEffectForm.Show();
									}
									catch
									{
									}
								});
								return;
							}
							catch
							{
								return;
							}
						}
					}
				}
				catch
				{
				}
				finally
				{
					_fetching = false;
				}
			});
			thread.IsBackground = true;
			thread.Start();
		}

		public static string FetchOnlineQuote()
		{
			try
			{
				ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
			}
			catch
			{
			}
			try
			{
				DateTime dateTime = new DateTime(2020, 1, 1);
				DateTime dateTime2 = new DateTime(2025, 12, 31);
				DateTime dateTime3 = ((DateTime.Today.AddDays(-1.0) < dateTime2) ? DateTime.Today.AddDays(-1.0) : dateTime2);
				int maxValue = Math.Max(30, (int)(dateTime3 - dateTime).TotalDays);
				Random random = new Random(Guid.NewGuid().GetHashCode());
				DateTime dateTime4 = dateTime.AddDays(random.Next(maxValue));
				string url = string.Format("https://open.iciba.com/dsapi/?date={0:yyyy-MM-dd}", dateTime4);
				string json = HttpGetUtf8(url, 3800);
				string raw = ExtractJsonStringField(json, "note");
				raw = CleanQuote(raw);
				if (IsAcceptableQuote(raw))
				{
					return raw;
				}
			}
			catch
			{
			}
			try
			{
				string url2 = "https://v1.hitokoto.cn/?c=d&c=i&c=k&max_length=24&encode=json";
				string json2 = HttpGetUtf8(url2, 3500);
				string raw2 = ExtractJsonStringField(json2, "hitokoto");
				raw2 = CleanQuote(raw2);
				if (IsAcceptableQuote(raw2))
				{
					return raw2;
				}
			}
			catch
			{
			}
			return null;
		}

		private static string HttpGetUtf8(string url, int timeoutMs)
		{
			HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(url);
			httpWebRequest.Method = "GET";
			httpWebRequest.Timeout = timeoutMs;
			httpWebRequest.ReadWriteTimeout = timeoutMs;
			httpWebRequest.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
			httpWebRequest.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
			using (HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse())
			{
				using (Stream stream = httpWebResponse.GetResponseStream())
				{
					using (StreamReader streamReader = new StreamReader(stream, Encoding.UTF8))
					{
						return streamReader.ReadToEnd();
					}
				}
			}
		}

		public static string ExtractJsonStringField(string json, string fieldName)
		{
			if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(fieldName))
			{
				return null;
			}
			Match match = Regex.Match(json, "\"" + Regex.Escape(fieldName) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
			if (!match.Success)
			{
				return null;
			}
			return UnescapeJsonString(match.Groups[1].Value);
		}

		private static string UnescapeJsonString(string s)
		{
			if (string.IsNullOrEmpty(s))
			{
				return "";
			}
			StringBuilder stringBuilder = new StringBuilder(s.Length);
			for (int i = 0; i < s.Length; i++)
			{
				char c = s[i];
				if (c == '\\' && i + 1 < s.Length)
				{
					char c2 = s[i + 1];
					if (c2 == 'u' && i + 5 < s.Length)
					{
						int result;
						if (int.TryParse(s.Substring(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result))
						{
							stringBuilder.Append((char)result);
							i += 5;
							continue;
						}
					}
					else
					{
						switch (c2)
						{
						case 'n':
							stringBuilder.Append(' ');
							i++;
							continue;
						case 'r':
						case 't':
							i++;
							continue;
						case '"':
						case '/':
						case '\\':
							stringBuilder.Append(c2);
							i++;
							continue;
						}
					}
				}
				stringBuilder.Append(c);
			}
			return stringBuilder.ToString();
		}

		private static string CleanQuote(string raw)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return null;
			}
			string text = raw.Trim();
			text = text.Replace("\r", "").Replace("\n", " ");
			while (text.IndexOf("  ", StringComparison.Ordinal) >= 0)
			{
				text = text.Replace("  ", " ");
			}
			if ((text.StartsWith("“") && text.EndsWith("”")) || (text.StartsWith("\"") && text.EndsWith("\"")))
			{
				text = text.Substring(1, text.Length - 2).Trim();
			}
			return text;
		}

		private static bool IsAcceptableQuote(string s)
		{
			if (string.IsNullOrEmpty(s))
			{
				return false;
			}
			if (s.Length < 4 || s.Length > 42)
			{
				return false;
			}
			string[] array = new string[10] { "死亡", "绝望", "痛苦", "悲伤", "泪水", "哭泣", "放弃吧", "孤独终老", "后悔", "抑郁" };
			for (int i = 0; i < array.Length; i++)
			{
				if (s.IndexOf(array[i], StringComparison.Ordinal) >= 0)
				{
					return false;
				}
			}
			return true;
		}

		public static string FormatMultilineQuote(string raw)
		{
			if (string.IsNullOrEmpty(raw))
			{
				return "";
			}
			string text = raw.Trim();
			if (text.Length <= 15 || text.IndexOf('\n') >= 0)
			{
				return text;
			}
			int num = text.Length / 2;
			int num2 = -1;
			int num3 = 999;
			char[] array = new char[8] { '，', '；', '。', '！', '？', '、', ',', ';' };
			for (int i = 4; i < text.Length - 4; i++)
			{
				char c = text[i];
				bool flag = false;
				for (int j = 0; j < array.Length; j++)
				{
					if (c == array[j])
					{
						flag = true;
						break;
					}
				}
				if (flag)
				{
					int num4 = i + 1;
					int num5 = Math.Abs(num4 - num);
					if (num5 < num3 && num4 <= 20 && text.Length - num4 <= 20)
					{
						num3 = num5;
						num2 = num4;
					}
				}
			}
			if (num2 > 0)
			{
				return text.Substring(0, num2).Trim() + "\n" + text.Substring(num2).Trim();
			}
			return text.Substring(0, num) + "\n" + text.Substring(num);
		}
	}
}
