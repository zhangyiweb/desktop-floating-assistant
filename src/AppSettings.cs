using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal sealed class AppSettings
	{
		private const string RegPath = "Software\\ClashTunWidget";

		private const string RunRegPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

		private const string RunValueName = "ClashTunFloatingWidget";

		public const int DefaultCardWidth = 380;

		public const int MinCardWidth = 204;

		public const int MaxCardWidth = 1280;

		public int? Left { get; set; }

		public int? Top { get; set; }

		public int CardWidth { get; set; }

		public bool AlwaysOnTop { get; set; }

		public bool Locked { get; set; }

		public string ThemeId { get; set; }

		public int OpacityPercent { get; set; }

		public bool ShowWindowBar { get; set; }

		public bool HardwareMode { get; set; }

		public bool ShowTunSwitch { get; set; }

		public bool ShowWindowsBtn { get; set; }

		public bool ShowWeiboBtn { get; set; }

		public bool ShowShutdownBtn { get; set; }

		public AppSettings()
		{
			CardWidth = 380;
			AlwaysOnTop = true;
			Locked = false;
			ThemeId = "aurora";
			OpacityPercent = 90;
			ShowWindowBar = true;
			HardwareMode = false;
			ShowTunSwitch = true;
			ShowWindowsBtn = true;
			ShowWeiboBtn = true;
			ShowShutdownBtn = true;
		}

		public static AppSettings Load()
		{
			AppSettings appSettings = new AppSettings();
			try
			{
				using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\ClashTunWidget"))
				{
					if (registryKey != null)
					{
						object value = registryKey.GetValue("Left");
						object value2 = registryKey.GetValue("Top");
						if (value is int && value2 is int)
						{
							appSettings.Left = (int)value;
							appSettings.Top = (int)value2;
						}
						int val = Convert.ToInt32(registryKey.GetValue("CardWidth", 380));
						appSettings.CardWidth = Math.Max(204, Math.Min(1280, val));
						appSettings.AlwaysOnTop = Convert.ToInt32(registryKey.GetValue("AlwaysOnTop", 1)) != 0;
						appSettings.Locked = Convert.ToInt32(registryKey.GetValue("Locked", 0)) != 0;
						string text = registryKey.GetValue("ThemeId") as string;
						if (!string.IsNullOrEmpty(text))
						{
							appSettings.ThemeId = text;
						}
						else
						{
							appSettings.ThemeId = "aurora";
						}
						int val2 = Convert.ToInt32(registryKey.GetValue("OpacityPercent", 90));
						appSettings.OpacityPercent = Math.Max(40, Math.Min(100, val2));
						appSettings.ShowWindowBar = Convert.ToInt32(registryKey.GetValue("ShowWindowBar", 1)) != 0;
						appSettings.HardwareMode = Convert.ToInt32(registryKey.GetValue("HardwareMode", 0)) != 0;
						appSettings.ShowTunSwitch = Convert.ToInt32(registryKey.GetValue("ShowTunSwitch", 1)) != 0;
						appSettings.ShowWindowsBtn = Convert.ToInt32(registryKey.GetValue("ShowWindowsBtn", 1)) != 0;
						appSettings.ShowWeiboBtn = Convert.ToInt32(registryKey.GetValue("ShowWeiboBtn", 1)) != 0;
						appSettings.ShowShutdownBtn = Convert.ToInt32(registryKey.GetValue("ShowShutdownBtn", 1)) != 0;
						DesktopTools.LoadExtraSettings(registryKey);
					}
				}
			}
			catch
			{
			}
			return appSettings;
		}

		public void Save()
		{
			try
			{
				using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\ClashTunWidget"))
				{
					if (registryKey != null)
					{
						if (Left.HasValue)
						{
							registryKey.SetValue("Left", Left.Value, RegistryValueKind.DWord);
						}
						if (Top.HasValue)
						{
							registryKey.SetValue("Top", Top.Value, RegistryValueKind.DWord);
						}
						registryKey.SetValue("CardWidth", CardWidth, RegistryValueKind.DWord);
						registryKey.SetValue("AlwaysOnTop", AlwaysOnTop ? 1 : 0, RegistryValueKind.DWord);
						registryKey.SetValue("Locked", Locked ? 1 : 0, RegistryValueKind.DWord);
						registryKey.SetValue("ThemeId", ThemeId ?? "aurora", RegistryValueKind.String);
						registryKey.SetValue("OpacityPercent", OpacityPercent, RegistryValueKind.DWord);
						registryKey.SetValue("ShowWindowBar", ShowWindowBar ? 1 : 0, RegistryValueKind.DWord);
						registryKey.SetValue("HardwareMode", HardwareMode ? 1 : 0, RegistryValueKind.DWord);
						registryKey.SetValue("ShowTunSwitch", ShowTunSwitch ? 1 : 0, RegistryValueKind.DWord);
						registryKey.SetValue("ShowWindowsBtn", ShowWindowsBtn ? 1 : 0, RegistryValueKind.DWord);
						registryKey.SetValue("ShowWeiboBtn", ShowWeiboBtn ? 1 : 0, RegistryValueKind.DWord);
						registryKey.SetValue("ShowShutdownBtn", ShowShutdownBtn ? 1 : 0, RegistryValueKind.DWord);
						DesktopTools.SaveExtraSettings(registryKey);
					}
				}
			}
			catch
			{
			}
		}

		public static bool IsAutoStartEnabled()
		{
			try
			{
				using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run"))
				{
					if (registryKey == null)
					{
						return false;
					}
					string text = registryKey.GetValue("ClashTunFloatingWidget") as string;
					if (string.IsNullOrEmpty(text))
					{
						return false;
					}
					string fileName = Process.GetCurrentProcess().MainModule.FileName;
					return text.IndexOf(fileName, StringComparison.OrdinalIgnoreCase) >= 0;
				}
			}
			catch
			{
				return false;
			}
		}

		public static void SetAutoStart(bool enable)
		{
			try
			{
				using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run"))
				{
					if (registryKey != null)
					{
						if (enable)
						{
							string fileName = Process.GetCurrentProcess().MainModule.FileName;
							registryKey.SetValue("ClashTunFloatingWidget", "\"" + fileName + "\"", RegistryValueKind.String);
						}
						else
						{
							registryKey.DeleteValue("ClashTunFloatingWidget", false);
						}
					}
				}
			}
			catch
			{
			}
		}
	}
}
