using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ClashTunWidget
{
	internal static class VergeSyncHelper
	{
		public const string DefaultTunHotkey = "CTRL+ALT+SHIFT+F11";

		public const string DefaultRuleHotkey = "CTRL+ALT+SHIFT+F8";

		public const string DefaultGlobalHotkey = "CTRL+ALT+SHIFT+F9";

		public const string DefaultDirectHotkey = "CTRL+ALT+SHIFT+F10";

		public static string VergeDir
		{
			get
			{
				string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
				return Path.Combine(folderPath, "io.github.clash-verge-rev.clash-verge-rev");
			}
		}

		public static string VergeYamlPath
		{
			get
			{
				return Path.Combine(VergeDir, "verge.yaml");
			}
		}

		public static bool DetectClashEnvironment()
		{
			try
			{
				if (IsClashVergeRunning())
				{
					return true;
				}
				if (Process.GetProcessesByName("verge-mihomo").Length > 0)
				{
					return true;
				}
				if (Process.GetProcessesByName("clash-verge-service").Length > 0)
				{
					return true;
				}
				if (File.Exists(VergeYamlPath))
				{
					return true;
				}
				if (!string.IsNullOrEmpty(FindClashVergeExe()))
				{
					return true;
				}
				string[] files = Directory.GetFiles("\\\\.\\pipe\\");
				foreach (string text in files)
				{
					if (text.IndexOf("verge-mihomo", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						return true;
					}
				}
			}
			catch
			{
			}
			return false;
		}

		public static bool IsClashVergeRunning()
		{
			try
			{
				return Process.GetProcessesByName("clash-verge").Length > 0;
			}
			catch
			{
				return false;
			}
		}

		public static string FindClashVergeExe()
		{
			try
			{
				Process[] processesByName = Process.GetProcessesByName("clash-verge");
				foreach (Process process in processesByName)
				{
					try
					{
						return process.MainModule.FileName;
					}
					catch
					{
					}
				}
			}
			catch
			{
			}
			string[] array = new string[3]
			{
				"D:\\feigou\\Clash Verge\\clash-verge.exe",
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Clash Verge\\clash-verge.exe"),
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs\\Clash Verge\\clash-verge.exe")
			};
			string[] array2 = array;
			foreach (string text in array2)
			{
				if (File.Exists(text))
				{
					return text;
				}
			}
			return null;
		}

		public static Dictionary<string, string> ReadHotkeys(out bool globalEnabled)
		{
			globalEnabled = true;
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			try
			{
				string vergeYamlPath = VergeYamlPath;
				if (!File.Exists(vergeYamlPath))
				{
					return dictionary;
				}
				string[] array = File.ReadAllLines(vergeYamlPath, Encoding.UTF8);
				bool flag = false;
				string[] array2 = array;
				foreach (string text in array2)
				{
					string text2 = text.Trim();
					if (text2.StartsWith("enable_global_hotkey:"))
					{
						string text3 = text2.Substring("enable_global_hotkey:".Length).Trim().ToLowerInvariant();
						globalEnabled = text3 != "false";
					}
					if (text2 == "hotkeys:" || text2.StartsWith("hotkeys:"))
					{
						string value = text2.Substring("hotkeys:".Length).Trim();
						flag = string.IsNullOrEmpty(value);
					}
					else
					{
						if (!flag || text2.Length == 0 || text2.StartsWith("#"))
						{
							continue;
						}
						if (text2.StartsWith("- "))
						{
							string text4 = text2.Substring(2).Trim().Trim('\'', '"');
							int num = text4.IndexOf(',');
							if (num > 0)
							{
								string text5 = text4.Substring(0, num).Trim();
								string value2 = text4.Substring(num + 1).Trim();
								if (!string.IsNullOrEmpty(text5) && !string.IsNullOrEmpty(value2))
								{
									dictionary[text5] = value2;
								}
							}
						}
						else if (!text.StartsWith(" ") && !text.StartsWith("\t"))
						{
							flag = false;
						}
					}
				}
			}
			catch
			{
			}
			return dictionary;
		}

		public static bool TryGetFunctionHotkey(string funcName, out string combo)
		{
			combo = null;
			bool globalEnabled;
			Dictionary<string, string> dictionary = ReadHotkeys(out globalEnabled);
			if (!globalEnabled)
			{
				return false;
			}
			if (dictionary.TryGetValue(funcName, out combo))
			{
				return !string.IsNullOrEmpty(combo);
			}
			return false;
		}

		public static bool ConfigureSyncHotkeysAndRestartVerge(out string errorMsg)
		{
			errorMsg = null;
			try
			{
				string vergeYamlPath = VergeYamlPath;
				if (!File.Exists(vergeYamlPath))
				{
					errorMsg = "未找到 Clash Verge 配置文件 (verge.yaml)";
					return false;
				}
				string text = FindClashVergeExe();
				if (IsClashVergeRunning())
				{
					Process[] processesByName = Process.GetProcessesByName("clash-verge");
					foreach (Process process in processesByName)
					{
						try
						{
							if (process.MainWindowHandle != IntPtr.Zero)
							{
								process.CloseMainWindow();
							}
						}
						catch
						{
						}
					}
					for (int j = 0; j < 15; j++)
					{
						if (!IsClashVergeRunning())
						{
							break;
						}
						Thread.Sleep(150);
					}
					if (IsClashVergeRunning())
					{
						Process[] processesByName2 = Process.GetProcessesByName("clash-verge");
						foreach (Process process2 in processesByName2)
						{
							try
							{
								process2.Kill();
								process2.WaitForExit(3000);
							}
							catch
							{
							}
						}
						Thread.Sleep(300);
					}
				}
				bool globalEnabled;
				Dictionary<string, string> dictionary = ReadHotkeys(out globalEnabled);
				if (!dictionary.ContainsKey("toggle_tun_mode"))
				{
					dictionary["toggle_tun_mode"] = "CTRL+ALT+SHIFT+F11";
				}
				if (!dictionary.ContainsKey("clash_mode_rule"))
				{
					dictionary["clash_mode_rule"] = "CTRL+ALT+SHIFT+F8";
				}
				if (!dictionary.ContainsKey("clash_mode_global"))
				{
					dictionary["clash_mode_global"] = "CTRL+ALT+SHIFT+F9";
				}
				if (!dictionary.ContainsKey("clash_mode_direct"))
				{
					dictionary["clash_mode_direct"] = "CTRL+ALT+SHIFT+F10";
				}
				string[] array = File.ReadAllLines(vergeYamlPath, Encoding.UTF8);
				List<string> list = new List<string>(array.Length + 8);
				bool flag = false;
				bool flag2 = false;
				bool flag3 = false;
				foreach (string text2 in array)
				{
					string text3 = text2.Trim();
					if (flag3)
					{
						if (text3.StartsWith("- ") || text3.Length == 0 || text2.StartsWith(" ") || text2.StartsWith("\t"))
						{
							continue;
						}
						flag3 = false;
					}
					if (!text2.StartsWith(" ") && !text2.StartsWith("\t") && text3.StartsWith("enable_global_hotkey:"))
					{
						list.Add("enable_global_hotkey: true");
						flag = true;
					}
					else if (!text2.StartsWith(" ") && !text2.StartsWith("\t") && text3.StartsWith("hotkeys:"))
					{
						list.Add("hotkeys:");
						foreach (KeyValuePair<string, string> item in dictionary)
						{
							list.Add("- " + item.Key + "," + item.Value);
						}
						flag2 = true;
						string value = text3.Substring("hotkeys:".Length).Trim();
						if (string.IsNullOrEmpty(value))
						{
							flag3 = true;
						}
					}
					else
					{
						list.Add(text2);
					}
				}
				if (!flag)
				{
					list.Add("enable_global_hotkey: true");
				}
				if (!flag2)
				{
					list.Add("hotkeys:");
					foreach (KeyValuePair<string, string> item2 in dictionary)
					{
						list.Add("- " + item2.Key + "," + item2.Value);
					}
				}
				File.WriteAllLines(vergeYamlPath, list.ToArray(), new UTF8Encoding(false));
				if (!string.IsNullOrEmpty(text) && File.Exists(text))
				{
					ProcessStartInfo processStartInfo = new ProcessStartInfo(text);
					processStartInfo.UseShellExecute = true;
					processStartInfo.WorkingDirectory = Path.GetDirectoryName(text);
					Process.Start(processStartInfo);
				}
				return true;
			}
			catch (Exception ex)
			{
				errorMsg = ex.Message;
				return false;
			}
		}

		public static bool SendShortcutCombo(string combo)
		{
			List<ushort> modifiers;
			ushort mainVk;
			if (!TryParseShortcut(combo, out modifiers, out mainVk))
			{
				return false;
			}
			try
			{
				foreach (ushort item in modifiers)
				{
					SendKey(item, false);
				}
				if (modifiers.Count > 0)
				{
					Thread.Sleep(18);
				}
				SendKey(mainVk, false);
				Thread.Sleep(35);
				SendKey(mainVk, true);
				if (modifiers.Count > 0)
				{
					Thread.Sleep(18);
				}
				for (int num = modifiers.Count - 1; num >= 0; num--)
				{
					SendKey(modifiers[num], true);
				}
				return true;
			}
			catch
			{
				return false;
			}
		}

		private static void SendKey(ushort vk, bool keyUp)
		{
			uint num = (keyUp ? 2u : 0u);
			if (IsExtendedKey(vk))
			{
				num |= 1u;
			}
			ushort wScan = (ushort)NativeMethods.MapVirtualKey(vk, 0u);
			NativeMethods.INPUT iNPUT = default(NativeMethods.INPUT);
			iNPUT.type = 1u;
			iNPUT.U = new NativeMethods.InputUnion
			{
				ki = new NativeMethods.KEYBDINPUT
				{
					wVk = vk,
					wScan = wScan,
					dwFlags = num,
					time = 0u,
					dwExtraInfo = UIntPtr.Zero
				}
			};
			NativeMethods.INPUT iNPUT2 = iNPUT;
			NativeMethods.SendInput(1u, new NativeMethods.INPUT[1] { iNPUT2 }, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
		}

		private static bool IsExtendedKey(ushort vk)
		{
			switch (vk)
			{
			case 33:
			case 34:
			case 35:
			case 36:
			case 37:
			case 38:
			case 39:
			case 40:
			case 45:
			case 46:
			case 91:
			case 92:
				return true;
			default:
				return false;
			}
		}

		public static bool TryParseShortcut(string combo, out List<ushort> modifiers, out ushort mainVk)
		{
			modifiers = new List<ushort>();
			mainVk = 0;
			if (string.IsNullOrEmpty(combo))
			{
				return false;
			}
			string[] array = combo.Split(new char[1] { '+' }, StringSplitOptions.RemoveEmptyEntries);
			foreach (string text in array)
			{
				string text2 = text.Trim().ToUpperInvariant();
				switch (text2)
				{
				case "CTRL":
				case "CONTROL":
				case "CMDORCTRL":
				case "COMMANDORCONTROL":
					if (!modifiers.Contains(17))
					{
						modifiers.Add(17);
					}
					continue;
				case "ALT":
				case "OPTION":
					if (!modifiers.Contains(18))
					{
						modifiers.Add(18);
					}
					continue;
				case "SHIFT":
					if (!modifiers.Contains(16))
					{
						modifiers.Add(16);
					}
					continue;
				case "WIN":
				case "SUPER":
				case "CMD":
				case "COMMAND":
				case "META":
					if (!modifiers.Contains(91))
					{
						modifiers.Add(91);
					}
					continue;
				}
				ushort num = ParseMainKey(text2);
				if (num == 0)
				{
					return false;
				}
				mainVk = num;
			}
			return mainVk != 0;
		}

		private static ushort ParseMainKey(string k)
		{
			if (k.StartsWith("KEY") && k.Length == 4)
			{
				k = k.Substring(3);
			}
			if (k.StartsWith("DIGIT") && k.Length == 6)
			{
				k = k.Substring(5);
			}
			if (k.Length == 1)
			{
				char c = k[0];
				if (c >= 'A' && c <= 'Z')
				{
					return c;
				}
				if (c >= '0' && c <= '9')
				{
					return c;
				}
				switch (c)
				{
				case '-':
					return 189;
				case '=':
					return 187;
				case '[':
					return 219;
				case ']':
					return 221;
				case '\\':
					return 220;
				case ';':
					return 186;
				case '\'':
					return 222;
				case ',':
					return 188;
				case '.':
					return 190;
				case '/':
					return 191;
				case '`':
					return 192;
				}
			}
			int result;
			if (k.StartsWith("F") && int.TryParse(k.Substring(1), out result) && result >= 1 && result <= 24)
			{
				return (ushort)(111 + result);
			}
			int result2;
			if (k.StartsWith("NUMPAD") && int.TryParse(k.Substring(6), out result2) && result2 >= 0 && result2 <= 9)
			{
				return (ushort)(96 + result2);
			}
			switch (k)
			{
			case "SPACE":
				return 32;
			case "TAB":
				return 9;
			case "ENTER":
			case "RETURN":
				return 13;
			case "BACKSPACE":
				return 8;
			case "ESC":
			case "ESCAPE":
				return 27;
			case "INSERT":
				return 45;
			case "DELETE":
				return 46;
			case "HOME":
				return 36;
			case "END":
				return 35;
			case "PAGEUP":
				return 33;
			case "PAGEDOWN":
				return 34;
			case "UP":
			case "ARROWUP":
				return 38;
			case "DOWN":
			case "ARROWDOWN":
				return 40;
			case "LEFT":
			case "ARROWLEFT":
				return 37;
			case "RIGHT":
			case "ARROWRIGHT":
				return 39;
			case "MINUS":
				return 189;
			case "EQUAL":
				return 187;
			case "BRACKETLEFT":
				return 219;
			case "BRACKETRIGHT":
				return 221;
			case "BACKSLASH":
				return 220;
			case "SEMICOLON":
				return 186;
			case "QUOTE":
				return 222;
			case "COMMA":
				return 188;
			case "PERIOD":
				return 190;
			case "SLASH":
				return 191;
			case "BACKQUOTE":
				return 192;
			default:
				return 0;
			}
		}
	}
}
