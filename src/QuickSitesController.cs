using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal static class QuickSitesController
	{
		public static bool ShowQuickSitesBtn = true;

		private static readonly List<QuickSiteItem> _sites = new List<QuickSiteItem>();

		private static readonly List<string> _groups = new List<string>();

		private static readonly List<QuickSiteItem> _visibleSites = new List<QuickSiteItem>();

		private static bool _loaded;

		private static bool _manageMode;

		private static string _activeGroup = "";

		private static RectangleF _btnAdd;

		private static RectangleF _btnManage;

		private static RectangleF _btnEmptyAdd;

		private static RectangleF _btnGroupDrop;

		private static RectangleF _btnDelActiveGroup;

		private static readonly List<RectangleF> _tileRects = new List<RectangleF>();

		private static readonly List<RectangleF> _delRects = new List<RectangleF>();

		private static readonly List<RectangleF> _moveLeftRects = new List<RectangleF>();

		private static QuickGroupDropdownForm _activeDropdown;

		private static bool _lastIsLight;

		private static Color _lastAccent = Color.FromArgb(16, 185, 129);

		private static Color _lastAccentBright = Color.FromArgb(52, 211, 153);

		private static float _lastScale = 1f;

		private static FieldInfo _panelModeField;

		private static Type _panelModeType;

		private static MethodInfo _renderLayeredMethod;

		private static string DataDir
		{
			get
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClashTunWidget");
			}
		}

		private static string IconsDir
		{
			get
			{
				return Path.Combine(DataDir, "site_icons");
			}
		}

		private static string SitesFilePath
		{
			get
			{
				return Path.Combine(DataDir, "quick_sites.tsv");
			}
		}

		private static string GroupsFilePath
		{
			get
			{
				return Path.Combine(DataDir, "quick_site_groups.txt");
			}
		}

		public static List<string> GetGroupsSnapshot()
		{
			EnsureSitesLoaded();
			return new List<string>(_groups);
		}

		public static bool AddGroupIfMissing(string name)
		{
			EnsureSitesLoaded();
			string text = CleanGroupName(name);
			if (string.IsNullOrEmpty(text))
			{
				return false;
			}
			for (int i = 0; i < _groups.Count; i++)
			{
				if (string.Equals(_groups[i], text, StringComparison.OrdinalIgnoreCase))
				{
					return false;
				}
			}
			_groups.Add(text);
			SaveGroupsToDisk();
			return true;
		}

		public static string CleanGroupName(string raw)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return "";
			}
			string text = raw.Trim().Replace("\t", " ").Replace("\r", "")
				.Replace("\n", "");
			if (text.Length > 12)
			{
				text = text.Substring(0, 12).Trim();
			}
			if (text == "全部" || text == "默认")
			{
				return "";
			}
			return text;
		}

		public static void LoadSettings(RegistryKey key)
		{
			if (key != null)
			{
				try
				{
					object value = key.GetValue("ShowQuickSitesBtn", 1);
					ShowQuickSitesBtn = Convert.ToInt32(value) != 0;
				}
				catch
				{
					ShowQuickSitesBtn = true;
				}
			}
			EnsureSitesLoaded();
		}

		public static void SaveSettings(RegistryKey key)
		{
			if (key != null)
			{
				try
				{
					key.SetValue("ShowQuickSitesBtn", ShowQuickSitesBtn ? 1 : 0, RegistryValueKind.DWord);
				}
				catch
				{
				}
			}
			SaveSitesToDisk();
			SaveGroupsToDisk();
		}

		public static void EnsureSitesLoaded()
		{
			if (_loaded)
			{
				return;
			}
			_loaded = true;
			_sites.Clear();
			_groups.Clear();
			try
			{
				if (File.Exists(GroupsFilePath))
				{
					string[] array = File.ReadAllLines(GroupsFilePath, Encoding.UTF8);
					for (int i = 0; i < array.Length; i++)
					{
						string text = CleanGroupName(array[i]);
						if (!string.IsNullOrEmpty(text) && !_groups.Contains(text))
						{
							_groups.Add(text);
						}
					}
				}
			}
			catch
			{
			}
			try
			{
				if (!File.Exists(SitesFilePath))
				{
					return;
				}
				string[] array2 = File.ReadAllLines(SitesFilePath, Encoding.UTF8);
				foreach (string text2 in array2)
				{
					if (string.IsNullOrWhiteSpace(text2))
					{
						continue;
					}
					string[] array3 = text2.Split('\t');
					if (array3.Length < 3)
					{
						continue;
					}
					QuickSiteItem quickSiteItem = new QuickSiteItem();
					quickSiteItem.Id = array3[0].Trim();
					quickSiteItem.Name = array3[1].Trim();
					quickSiteItem.Url = array3[2].Trim();
					quickSiteItem.IconFile = ((array3.Length >= 4) ? array3[3].Trim() : "");
					quickSiteItem.Group = ((array3.Length >= 5) ? CleanGroupName(array3[4]) : "");
					if (string.IsNullOrEmpty(quickSiteItem.Id))
					{
						quickSiteItem.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
					}
					if (!string.IsNullOrEmpty(quickSiteItem.Url))
					{
						if (string.IsNullOrEmpty(quickSiteItem.Name))
						{
							quickSiteItem.Name = ExtractHostLabel(quickSiteItem.Url);
						}
						quickSiteItem.CachedIcon = LoadCachedIconBitmap(quickSiteItem.IconFile);
						_sites.Add(quickSiteItem);
						if (!string.IsNullOrEmpty(quickSiteItem.Group) && !_groups.Contains(quickSiteItem.Group))
						{
							_groups.Add(quickSiteItem.Group);
						}
					}
				}
			}
			catch
			{
			}
		}

		private static void SaveSitesToDisk()
		{
			try
			{
				if (!Directory.Exists(DataDir))
				{
					Directory.CreateDirectory(DataDir);
				}
				StringBuilder stringBuilder = new StringBuilder();
				for (int i = 0; i < _sites.Count; i++)
				{
					QuickSiteItem quickSiteItem = _sites[i];
					string value = (quickSiteItem.Name ?? "").Replace("\t", " ").Replace("\r", "").Replace("\n", "");
					string value2 = (quickSiteItem.Url ?? "").Replace("\t", " ").Replace("\r", "").Replace("\n", "");
					string value3 = (quickSiteItem.IconFile ?? "").Replace("\t", " ").Replace("\r", "").Replace("\n", "");
					string value4 = CleanGroupName(quickSiteItem.Group);
					stringBuilder.Append(quickSiteItem.Id).Append('\t').Append(value)
						.Append('\t')
						.Append(value2)
						.Append('\t')
						.Append(value3)
						.Append('\t')
						.Append(value4)
						.AppendLine();
				}
				File.WriteAllText(SitesFilePath, stringBuilder.ToString(), Encoding.UTF8);
			}
			catch
			{
			}
		}

		private static void SaveGroupsToDisk()
		{
			try
			{
				if (!Directory.Exists(DataDir))
				{
					Directory.CreateDirectory(DataDir);
				}
				File.WriteAllLines(GroupsFilePath, _groups.ToArray(), Encoding.UTF8);
			}
			catch
			{
			}
		}

		private static Bitmap LoadCachedIconBitmap(string fileName)
		{
			if (string.IsNullOrEmpty(fileName))
			{
				return null;
			}
			try
			{
				string path = Path.Combine(IconsDir, fileName);
				if (!File.Exists(path))
				{
					return null;
				}
				byte[] buffer = File.ReadAllBytes(path);
				using (MemoryStream stream = new MemoryStream(buffer))
				{
					using (Image src = Image.FromStream(stream))
					{
						return NormalizeIcon64(src);
					}
				}
			}
			catch
			{
				return null;
			}
		}

		private static string SaveIconBitmap(string siteId, Bitmap bmp)
		{
			if (bmp == null)
			{
				return "";
			}
			try
			{
				if (!Directory.Exists(IconsDir))
				{
					Directory.CreateDirectory(IconsDir);
				}
				string text = siteId + ".png";
				string filename = Path.Combine(IconsDir, text);
				using (Bitmap bitmap = NormalizeIcon64(bmp))
				{
					bitmap.Save(filename, ImageFormat.Png);
				}
				return text;
			}
			catch
			{
				return "";
			}
		}

		public static Bitmap NormalizeIcon64(Image src)
		{
			Bitmap bitmap = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.Clear(Color.Transparent);
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
				float num = Math.Min(60f / (float)Math.Max(1, src.Width), 60f / (float)Math.Max(1, src.Height));
				float num2 = (float)src.Width * num;
				float num3 = (float)src.Height * num;
				graphics.DrawImage(src, (64f - num2) * 0.5f, (64f - num3) * 0.5f, num2, num3);
				return bitmap;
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
				return Convert.ToInt32(_panelModeField.GetValue(owner)) == 8;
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

		public static void CloseDropdown()
		{
			QuickGroupDropdownForm activeDropdown = _activeDropdown;
			_activeDropdown = null;
			if (activeDropdown != null && !activeDropdown.IsDisposed)
			{
				try
				{
					activeDropdown.SafeDismiss();
				}
				catch
				{
				}
			}
		}

		public static void SyncWithPanelState(Form owner)
		{
			if (!IsPanelOpen(owner))
			{
				_manageMode = false;
				CloseDropdown();
			}
		}

		public static void ToggleFromHeaderButton(Form owner, Action<string> redrawCallback)
		{
			EnsureSitesLoaded();
			CloseDropdown();
			if (IsPanelOpen(owner))
			{
				_manageMode = false;
				SetPanelMode(owner, 0, redrawCallback);
			}
			else
			{
				_manageMode = false;
				SetPanelMode(owner, 8, redrawCallback);
			}
		}

		private static void RebuildVisibleList()
		{
			_visibleSites.Clear();
			if (string.IsNullOrEmpty(_activeGroup))
			{
				for (int i = 0; i < _sites.Count; i++)
				{
					_visibleSites.Add(_sites[i]);
				}
				return;
			}
			for (int j = 0; j < _sites.Count; j++)
			{
				if (string.Equals(_sites[j].Group ?? "", _activeGroup, StringComparison.OrdinalIgnoreCase))
				{
					_visibleSites.Add(_sites[j]);
				}
			}
		}

		private static int ComputeColumns(int cardW)
		{
			int num = Math.Max(180, cardW - 20);
			int num2 = (num + 6) / 62;
			if (num2 < 3)
			{
				num2 = 3;
			}
			if (num2 > 12)
			{
				num2 = 12;
			}
			return num2;
		}

		public static int GetLogicalPanelHeight(int cardW)
		{
			EnsureSitesLoaded();
			RebuildVisibleList();
			if (_visibleSites.Count == 0)
			{
				return 28 + ((_sites.Count == 0) ? 86 : 56) + 14;
			}
			int num = ComputeColumns(cardW);
			int num2 = (_visibleSites.Count + num - 1) / num;
			if (num2 > 4)
			{
				num2 = 4;
			}
			return 28 + num2 * 48 + (num2 - 1) * 4 + 14;
		}

		public static int HitTestPanel(Form owner, Point pt)
		{
			if (!IsPanelOpen(owner))
			{
				return 0;
			}
			PointF pt2 = new PointF(pt.X, pt.Y);
			if (!_btnAdd.IsEmpty && _btnAdd.Contains(pt2))
			{
				return 61;
			}
			if (!_btnManage.IsEmpty && _btnManage.Contains(pt2))
			{
				return 62;
			}
			if (!_btnEmptyAdd.IsEmpty && _btnEmptyAdd.Contains(pt2))
			{
				return 63;
			}
			if (!_btnGroupDrop.IsEmpty && _btnGroupDrop.Contains(pt2))
			{
				return 64;
			}
			if (_manageMode && !_btnDelActiveGroup.IsEmpty && _btnDelActiveGroup.Contains(pt2))
			{
				return 65;
			}
			if (_manageMode)
			{
				for (int i = 0; i < _delRects.Count; i++)
				{
					if (!_delRects[i].IsEmpty && _delRects[i].Contains(pt2))
					{
						return 200 + i;
					}
				}
				for (int j = 0; j < _moveLeftRects.Count; j++)
				{
					if (!_moveLeftRects[j].IsEmpty && _moveLeftRects[j].Contains(pt2))
					{
						return 300 + j;
					}
				}
			}
			for (int k = 0; k < _tileRects.Count; k++)
			{
				if (!_tileRects[k].IsEmpty && _tileRects[k].Contains(pt2))
				{
					return 100 + k;
				}
			}
			return 0;
		}

		private static int CountSitesInGroup(string groupName)
		{
			if (string.IsNullOrEmpty(groupName))
			{
				return _sites.Count;
			}
			int num = 0;
			for (int i = 0; i < _sites.Count; i++)
			{
				if (string.Equals(_sites[i].Group ?? "", groupName, StringComparison.OrdinalIgnoreCase))
				{
					num++;
				}
			}
			return num;
		}

		private static void ShowGroupDropdown(Form owner, Action<string> redrawCallback)
		{
			if (_activeDropdown != null && !_activeDropdown.IsDisposed && _activeDropdown.Visible)
			{
				CloseDropdown();
				TriggerRepaint(owner);
				return;
			}
			CloseDropdown();
			if (owner == null || owner.IsDisposed || _btnGroupDrop.IsEmpty)
			{
				return;
			}
			List<string> list = new List<string>();
			List<int> list2 = new List<int>();
			list.Add("全部");
			list2.Add(_sites.Count);
			int selectedIdx = 0;
			for (int i = 0; i < _groups.Count; i++)
			{
				list.Add(_groups[i]);
				list2.Add(CountSitesInGroup(_groups[i]));
				if (string.Equals(_activeGroup, _groups[i], StringComparison.OrdinalIgnoreCase))
				{
					selectedIdx = i + 1;
				}
			}
			Point anchorTopLeft = owner.PointToScreen(new Point((int)Math.Round(_btnGroupDrop.Left), (int)Math.Round(_btnGroupDrop.Top)));
			Point anchorBotLeft = owner.PointToScreen(new Point((int)Math.Round(_btnGroupDrop.Left), (int)Math.Round(_btnGroupDrop.Bottom)));
			int anchorW = (int)Math.Round(_btnGroupDrop.Width);
			_activeDropdown = new QuickGroupDropdownForm(list.ToArray(), list2.ToArray(), selectedIdx, _lastIsLight, _lastAccent, _lastAccentBright, _lastScale, anchorTopLeft, anchorBotLeft, anchorW, delegate(int pickedIdx)
			{
				CloseDropdown();
				if (pickedIdx == -1)
				{
					OpenNewGroupDialog(owner, redrawCallback);
				}
				else
				{
					if (pickedIdx == 0)
					{
						_activeGroup = "";
					}
					else if (pickedIdx - 1 >= 0 && pickedIdx - 1 < _groups.Count)
					{
						_activeGroup = _groups[pickedIdx - 1];
					}
					if (redrawCallback != null)
					{
						redrawCallback("redraw");
					}
				}
			}, delegate
			{
				_activeDropdown = null;
				TriggerRepaint(owner);
			});
			_activeDropdown.Show(owner);
			TriggerRepaint(owner);
		}

		private static void OpenNewGroupDialog(Form owner, Action<string> redrawCallback)
		{
			bool topMost = owner != null && owner.TopMost;
			try
			{
				if (owner != null)
				{
					owner.TopMost = false;
				}
				using (QuickGroupCreateDialog quickGroupCreateDialog = new QuickGroupCreateDialog(_lastIsLight, _lastAccent, _lastAccentBright))
				{
					if (quickGroupCreateDialog.ShowDialog(owner) != DialogResult.OK)
					{
						return;
					}
					string text = CleanGroupName(quickGroupCreateDialog.GroupName);
					if (!string.IsNullOrEmpty(text))
					{
						AddGroupIfMissing(text);
						_activeGroup = text;
						DesktopTools.ShowToast("已新建分组「" + text + "」", Color.FromArgb(34, 197, 94));
						if (redrawCallback != null)
						{
							redrawCallback("redraw");
						}
					}
				}
			}
			catch
			{
			}
			finally
			{
				if (owner != null && !owner.IsDisposed)
				{
					owner.TopMost = topMost;
				}
			}
		}

		public static void ExecutePanelButton(int id, Form owner, Action<string> redrawCallback)
		{
			EnsureSitesLoaded();
			RebuildVisibleList();
			if (id == 64)
			{
				ShowGroupDropdown(owner, redrawCallback);
				return;
			}
			CloseDropdown();
			switch (id)
			{
			case 61:
			case 63:
				OpenSiteDialog(owner, null, _activeGroup, redrawCallback);
				return;
			case 62:
				_manageMode = !_manageMode;
				if (redrawCallback != null)
				{
					redrawCallback("redraw");
				}
				return;
			case 65:
			{
				if (string.IsNullOrEmpty(_activeGroup))
				{
					break;
				}
				string delGroup = _activeGroup;
				_groups.RemoveAll((string g) => string.Equals(g, delGroup, StringComparison.OrdinalIgnoreCase));
				for (int i = 0; i < _sites.Count; i++)
				{
					if (string.Equals(_sites[i].Group ?? "", delGroup, StringComparison.OrdinalIgnoreCase))
					{
						_sites[i].Group = "";
					}
				}
				_activeGroup = "";
				SaveGroupsToDisk();
				SaveSitesToDisk();
				DesktopTools.ShowToast("已删除分组「" + delGroup + "」，组内网站已保留", Color.FromArgb(245, 158, 11));
				if (redrawCallback != null)
				{
					redrawCallback("redraw");
				}
				return;
			}
			}
			if (id >= 200 && id < 300)
			{
				int num = id - 200;
				if (num >= 0 && num < _visibleSites.Count)
				{
					QuickSiteItem quickSiteItem = _visibleSites[num];
					_sites.Remove(quickSiteItem);
					DeleteSiteIconFile(quickSiteItem);
					if (_sites.Count == 0 && _groups.Count == 0)
					{
						_manageMode = false;
					}
					SaveSitesToDisk();
					DesktopTools.ShowToast("已删除 " + quickSiteItem.Name, Color.FromArgb(245, 158, 11));
					if (redrawCallback != null)
					{
						redrawCallback("redraw");
					}
				}
			}
			else if (id >= 300 && id < 400)
			{
				int num2 = id - 300;
				if (num2 <= 0 || num2 >= _visibleSites.Count)
				{
					return;
				}
				QuickSiteItem quickSiteItem2 = _visibleSites[num2];
				QuickSiteItem quickSiteItem3 = _visibleSites[num2 - 1];
				int num3 = _sites.IndexOf(quickSiteItem2);
				int num4 = _sites.IndexOf(quickSiteItem3);
				if (num3 >= 0 && num4 >= 0)
				{
					_sites[num3] = quickSiteItem3;
					_sites[num4] = quickSiteItem2;
					SaveSitesToDisk();
					if (redrawCallback != null)
					{
						redrawCallback("redraw");
					}
				}
			}
			else
			{
				if (id < 100 || id >= 200)
				{
					return;
				}
				int num5 = id - 100;
				if (num5 >= 0 && num5 < _visibleSites.Count)
				{
					QuickSiteItem quickSiteItem4 = _visibleSites[num5];
					if (_manageMode)
					{
						OpenSiteDialog(owner, quickSiteItem4, quickSiteItem4.Group, redrawCallback);
						return;
					}
					OpenSiteUrl(quickSiteItem4.Url);
					SetPanelMode(owner, 0, redrawCallback);
				}
			}
		}

		private static void DeleteSiteIconFile(QuickSiteItem item)
		{
			if (item == null)
			{
				return;
			}
			try
			{
				if (item.CachedIcon != null)
				{
					item.CachedIcon.Dispose();
					item.CachedIcon = null;
				}
			}
			catch
			{
			}
			try
			{
				if (!string.IsNullOrEmpty(item.IconFile))
				{
					string path = Path.Combine(IconsDir, item.IconFile);
					if (File.Exists(path))
					{
						File.Delete(path);
					}
				}
			}
			catch
			{
			}
		}

		private static void OpenSiteUrl(string url)
		{
			if (string.IsNullOrWhiteSpace(url))
			{
				return;
			}
			try
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(NormalizeUrl(url));
				processStartInfo.UseShellExecute = true;
				Process.Start(processStartInfo);
			}
			catch
			{
				DesktopTools.ShowToast("无法打开网址：" + url, Color.FromArgb(239, 68, 68));
			}
		}

		private static void OpenSiteDialog(Form owner, QuickSiteItem editing, string defaultGroup, Action<string> redrawCallback)
		{
			bool topMost = owner != null && owner.TopMost;
			try
			{
				if (owner != null)
				{
					owner.TopMost = false;
				}
				using (QuickSiteEditDialog quickSiteEditDialog = new QuickSiteEditDialog(editing, defaultGroup))
				{
					switch (quickSiteEditDialog.ShowDialog(owner))
					{
					case DialogResult.OK:
					{
						string text = CleanGroupName(quickSiteEditDialog.SelectedGroup);
						if (!string.IsNullOrEmpty(text))
						{
							AddGroupIfMissing(text);
						}
						if (editing == null)
						{
							QuickSiteItem quickSiteItem = new QuickSiteItem();
							quickSiteItem.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
							quickSiteItem.Name = quickSiteEditDialog.SiteName;
							quickSiteItem.Url = quickSiteEditDialog.SiteUrl;
							quickSiteItem.Group = text;
							if (quickSiteEditDialog.ResultIcon != null)
							{
								quickSiteItem.IconFile = SaveIconBitmap(quickSiteItem.Id, quickSiteEditDialog.ResultIcon);
								quickSiteItem.CachedIcon = NormalizeIcon64(quickSiteEditDialog.ResultIcon);
							}
							_sites.Add(quickSiteItem);
							SaveSitesToDisk();
							SaveGroupsToDisk();
							DesktopTools.ShowToast("已添加 " + quickSiteItem.Name, Color.FromArgb(34, 197, 94));
						}
						else
						{
							editing.Name = quickSiteEditDialog.SiteName;
							editing.Url = quickSiteEditDialog.SiteUrl;
							editing.Group = text;
							if (quickSiteEditDialog.IconChanged)
							{
								try
								{
									if (editing.CachedIcon != null)
									{
										editing.CachedIcon.Dispose();
										editing.CachedIcon = null;
									}
								}
								catch
								{
								}
								if (quickSiteEditDialog.ResultIcon != null)
								{
									editing.IconFile = SaveIconBitmap(editing.Id, quickSiteEditDialog.ResultIcon);
									editing.CachedIcon = NormalizeIcon64(quickSiteEditDialog.ResultIcon);
								}
								else
								{
									editing.IconFile = "";
								}
							}
							SaveSitesToDisk();
							SaveGroupsToDisk();
							DesktopTools.ShowToast("已更新 " + editing.Name, Color.FromArgb(56, 189, 248));
						}
						if (redrawCallback != null)
						{
							redrawCallback("redraw");
						}
						break;
					}
					case DialogResult.Abort:
						if (editing != null)
						{
							_sites.Remove(editing);
							DeleteSiteIconFile(editing);
							if (_sites.Count == 0 && _groups.Count == 0)
							{
								_manageMode = false;
							}
							SaveSitesToDisk();
							DesktopTools.ShowToast("已删除 " + editing.Name, Color.FromArgb(245, 158, 11));
							if (redrawCallback != null)
							{
								redrawCallback("redraw");
							}
							break;
						}
						goto default;
					default:
						if (redrawCallback != null)
						{
							redrawCallback("redraw");
						}
						break;
					}
				}
			}
			catch
			{
			}
			finally
			{
				if (owner != null && !owner.IsDisposed)
				{
					owner.TopMost = topMost;
				}
			}
		}

		public static string NormalizeUrl(string raw)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return "";
			}
			string text = raw.Trim();
			if (!text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
			{
				text = "https://" + text;
			}
			return text;
		}

		public static string ExtractHostLabel(string url)
		{
			try
			{
				Uri uri = new Uri(NormalizeUrl(url));
				string text = uri.Host;
				if (text.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
				{
					text = text.Substring(4);
				}
				return text;
			}
			catch
			{
				return url ?? "";
			}
		}

		public static void FetchWebsiteMetadata(string rawUrl, out string outTitle, out Bitmap outIcon)
		{
			outTitle = null;
			outIcon = null;
			string text = NormalizeUrl(rawUrl);
			Uri uri;
			try
			{
				uri = new Uri(text);
			}
			catch
			{
				return;
			}
			try
			{
				ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
			}
			catch
			{
			}
			string text2 = null;
			Uri uri2 = uri;
			try
			{
				HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(text);
				httpWebRequest.Method = "GET";
				httpWebRequest.Timeout = 4500;
				httpWebRequest.ReadWriteTimeout = 4500;
				httpWebRequest.AllowAutoRedirect = true;
				httpWebRequest.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";
				httpWebRequest.Accept = "text/html,application/xhtml+xml,*/*;q=0.8";
				httpWebRequest.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
				using (HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse())
				{
					using (Stream st = httpWebResponse.GetResponseStream())
					{
						if (httpWebResponse.ResponseUri != null)
						{
							uri2 = httpWebResponse.ResponseUri;
						}
						byte[] bytes = ReadUpToBytes(st, 163840);
						string html = DecodeHtmlSmart(bytes, httpWebResponse.CharacterSet, httpWebResponse.ContentType);
						outTitle = ExtractHtmlTitle(html);
						text2 = ExtractIconHref(html);
					}
				}
			}
			catch
			{
			}
			List<string> list = new List<string>();
			if (!string.IsNullOrEmpty(text2))
			{
				try
				{
					list.Add(new Uri(uri2, text2).AbsoluteUri);
				}
				catch
				{
				}
			}
			string text3 = uri2.Scheme + "://" + uri2.Authority;
			list.Add(text3 + "/favicon.ico");
			list.Add(text3 + "/apple-touch-icon.png");
			string host = uri2.Host;
			list.Add("https://favicon.im/" + host + "?larger=true");
			list.Add("https://www.google.com/s2/favicons?sz=64&domain=" + Uri.EscapeDataString(host));
			for (int i = 0; i < list.Count; i++)
			{
				if (outIcon != null)
				{
					break;
				}
				outIcon = TryDownloadIconBitmap(list[i]);
			}
			if (string.IsNullOrEmpty(outTitle))
			{
				outTitle = ExtractHostLabel(uri2.AbsoluteUri);
			}
		}

		private static byte[] ReadUpToBytes(Stream st, int maxBytes)
		{
			using (MemoryStream memoryStream = new MemoryStream())
			{
				byte[] array = new byte[8192];
				int num;
				for (int i = 0; i < maxBytes; i += num)
				{
					num = st.Read(array, 0, Math.Min(array.Length, maxBytes - i));
					if (num <= 0)
					{
						break;
					}
					memoryStream.Write(array, 0, num);
				}
				return memoryStream.ToArray();
			}
		}

		private static string DecodeHtmlSmart(byte[] bytes, string respCharset, string contentType)
		{
			if (bytes == null || bytes.Length == 0)
			{
				return "";
			}
			string @string = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 4096));
			string text = null;
			Match match = Regex.Match(@string, "charset\\s*=\\s*[\"']?([a-zA-Z0-9_\\-]+)", RegexOptions.IgnoreCase);
			if (match.Success)
			{
				text = match.Groups[1].Value;
			}
			else if (!string.IsNullOrEmpty(respCharset))
			{
				text = respCharset;
			}
			else if (!string.IsNullOrEmpty(contentType))
			{
				Match match2 = Regex.Match(contentType, "charset=([a-zA-Z0-9_\\-]+)", RegexOptions.IgnoreCase);
				if (match2.Success)
				{
					text = match2.Groups[1].Value;
				}
			}
			if (!string.IsNullOrEmpty(text))
			{
				string text2 = text.Trim().ToLowerInvariant();
				try
				{
					switch (text2)
					{
					case "gb2312":
					case "gbk":
					case "gb18030":
						return Encoding.GetEncoding(936).GetString(bytes);
					default:
						return Encoding.GetEncoding(text.Trim()).GetString(bytes);
					}
				}
				catch
				{
				}
			}
			return Encoding.UTF8.GetString(bytes);
		}

		private static string ExtractHtmlTitle(string html)
		{
			if (string.IsNullOrEmpty(html))
			{
				return null;
			}
			Match match = Regex.Match(html, "<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
			if (!match.Success)
			{
				return null;
			}
			string s = Regex.Replace(match.Groups[1].Value, "\\s+", " ").Trim();
			s = DecodeHtmlEntities(s);
			if (string.IsNullOrEmpty(s))
			{
				return null;
			}
			if (s.Length > 18)
			{
				int num = s.IndexOfAny(new char[6] { '-', '_', '|', '—', '–', '·' });
				if (num >= 2 && num <= 16)
				{
					s = s.Substring(0, num).Trim();
				}
			}
			if (s.Length > 20)
			{
				s = s.Substring(0, 20).Trim();
			}
			return s;
		}

		private static string DecodeHtmlEntities(string s)
		{
			if (string.IsNullOrEmpty(s))
			{
				return "";
			}
			s = s.Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">")
				.Replace("&quot;", "\"")
				.Replace("&#39;", "'")
				.Replace("&nbsp;", " ");
			int result2;
			s = Regex.Replace(s, "&#(\\d+);", (Match m) => (int.TryParse(m.Groups[1].Value, out result2) && result2 > 0 && result2 < 65536) ? ((char)result2).ToString() : m.Value);
			int result;
			s = Regex.Replace(s, "&#x([0-9a-fA-F]+);", (Match m) => (int.TryParse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result) && result > 0 && result < 65536) ? ((char)result).ToString() : m.Value);
			return s;
		}

		private static string ExtractIconHref(string html)
		{
			if (string.IsNullOrEmpty(html))
			{
				return null;
			}
			MatchCollection matchCollection = Regex.Matches(html, "<link\\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
			string result = null;
			int num = -1;
			for (int i = 0; i < matchCollection.Count; i++)
			{
				string value = matchCollection[i].Value;
				Match match = Regex.Match(value, "\\brel\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
				if (!match.Success)
				{
					continue;
				}
				string text = match.Groups[1].Value.ToLowerInvariant();
				if (!text.Contains("icon"))
				{
					continue;
				}
				Match match2 = Regex.Match(value, "\\bhref\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
				if (!match2.Success)
				{
					continue;
				}
				string text2 = match2.Groups[1].Value.Trim();
				if (!string.IsNullOrEmpty(text2) && !text2.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && !text2.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
				{
					int num2 = 10;
					if (text.Contains("apple-touch-icon"))
					{
						num2 = 30;
					}
					else if (text2.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
					{
						num2 = 25;
					}
					else if (text2.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
					{
						num2 = 15;
					}
					if (num2 > num)
					{
						num = num2;
						result = text2;
					}
				}
			}
			return result;
		}

		private static Bitmap TryDownloadIconBitmap(string iconUrl)
		{
			try
			{
				HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(iconUrl);
				httpWebRequest.Method = "GET";
				httpWebRequest.Timeout = 3200;
				httpWebRequest.ReadWriteTimeout = 3200;
				httpWebRequest.AllowAutoRedirect = true;
				httpWebRequest.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
				using (HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse())
				{
					using (Stream st = httpWebResponse.GetResponseStream())
					{
						byte[] array = ReadUpToBytes(st, 524288);
						if (array.Length < 20)
						{
							return null;
						}
						return DecodeIconBytes(array);
					}
				}
			}
			catch
			{
				return null;
			}
		}

		public static Bitmap DecodeIconBytes(byte[] data)
		{
			if (data == null || data.Length < 16)
			{
				return null;
			}
			try
			{
				using (MemoryStream stream = new MemoryStream(data))
				{
					using (Image image = Image.FromStream(stream))
					{
						if (image.Width >= 8 && image.Height >= 8)
						{
							return NormalizeIcon64(image);
						}
					}
				}
			}
			catch
			{
			}
			try
			{
				using (MemoryStream stream2 = new MemoryStream(data))
				{
					using (Icon icon = new Icon(stream2, 64, 64))
					{
						using (Bitmap src = icon.ToBitmap())
						{
							return NormalizeIcon64(src);
						}
					}
				}
			}
			catch
			{
			}
			return null;
		}

		public static void DrawPanel(Graphics g, RectangleF panelRect, bool isLight, Color divider, Color textPrimary, Color textSecondary, Color accent, Color accentBright, float scale, int hoverId)
		{
			EnsureSitesLoaded();
			RebuildVisibleList();
			if (g == null || panelRect.IsEmpty)
			{
				return;
			}
			float num = ((scale > 0.1f) ? scale : 1f);
			_lastIsLight = isLight;
			_lastAccent = accent;
			_lastAccentBright = accentBright;
			_lastScale = num;
			_btnGroupDrop = RectangleF.Empty;
			_btnDelActiveGroup = RectangleF.Empty;
			_tileRects.Clear();
			_delRects.Clear();
			_moveLeftRects.Clear();
			_btnEmptyAdd = RectangleF.Empty;
			float num2 = 10f * num;
			float num3 = 7f * num;
			float num4 = panelRect.Width - num2 * 2f;
			float num5 = panelRect.X + num2;
			float num6 = panelRect.Y + num3;
			float num7 = 22f * num;
			float num8 = 54f * num;
			bool flag = _sites.Count > 0 || _groups.Count > 0;
			float num9 = (flag ? (42f * num) : 0f);
			float num10 = 5f * num;
			_btnAdd = new RectangleF(num5 + num4 - num8, num6, num8, num7);
			_btnManage = (flag ? new RectangleF(_btnAdd.Left - num10 - num9, num6, num9, num7) : RectangleF.Empty);
			float num11 = (flag ? (_btnManage.Left - 6f * num) : (_btnAdd.Left - 6f * num));
			float num12 = 6.5f * num;
			using (SolidBrush brush = new SolidBrush(_manageMode ? Color.FromArgb(245, 158, 11) : accentBright))
			{
				g.FillEllipse(brush, num5 + 1f * num, num6 + (num7 - num12) * 0.5f, num12, num12);
			}
			string text = (_manageMode ? "管理" : "常用页面");
			float num13;
			using (Font font = new Font("Microsoft YaHei UI", 11f * num, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (SolidBrush brush2 = new SolidBrush(_manageMode ? Color.FromArgb(245, 158, 11) : textPrimary))
				{
					using (StringFormat stringFormat = new StringFormat())
					{
						stringFormat.LineAlignment = StringAlignment.Center;
						stringFormat.FormatFlags = StringFormatFlags.NoWrap;
						float width = g.MeasureString(text, font).Width;
						g.DrawString(text, font, brush2, new RectangleF(num5 + num12 + 6f * num, num6, width + 4f * num, num7), stringFormat);
						num13 = num5 + num12 + 6f * num + width + 6f * num;
					}
				}
			}
			bool flag2 = _manageMode && !string.IsNullOrEmpty(_activeGroup);
			float num14 = (flag2 ? (18f * num) : 0f);
			float num15 = num11 - num13 - (flag2 ? (num14 + 4f * num) : 0f);
			if (num15 >= 54f * num)
			{
				string text2 = (string.IsNullOrEmpty(_activeGroup) ? "全部" : _activeGroup);
				bool flag3 = _activeDropdown != null && !_activeDropdown.IsDisposed && _activeDropdown.Visible;
				bool flag4 = hoverId == 64;
				using (Font font2 = new Font("Microsoft YaHei UI", 10.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					float width2 = g.MeasureString(text2, font2).Width;
					float width3 = Math.Max(64f * num, Math.Min(num15, width2 + 34f * num));
					_btnGroupDrop = new RectangleF(num13, num6, width3, num7);
					bool flag5 = !string.IsNullOrEmpty(_activeGroup);
					Color color = ((flag3 || flag5) ? Color.FromArgb(isLight ? 28 : 44, accent) : ((!flag4) ? (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(20, 255, 255, 255)) : (isLight ? Color.FromArgb(24, 15, 23, 42) : Color.FromArgb(36, 255, 255, 255))));
					Color color2 = ((flag3 || flag4 || flag5) ? accentBright : divider);
					using (GraphicsPath path = DesktopTools.CreateRoundedRect(_btnGroupDrop, 6f * num))
					{
						using (SolidBrush brush3 = new SolidBrush(color))
						{
							using (Pen pen = new Pen(color2, 1f))
							{
								g.FillPath(brush3, path);
								g.DrawPath(pen, path);
							}
						}
					}
					float x = _btnGroupDrop.Left + 6.5f * num;
					float num16 = _btnGroupDrop.Top + (_btnGroupDrop.Height - 9f * num) * 0.5f;
					if (flag5)
					{
						DrawMiniFolderIcon(g, x, num16 + 0.5f * num, 10f * num, 8.2f * num, Color.FromArgb(245, 180, 62));
					}
					else
					{
						DrawMiniGridIcon(g, x, num16, 9f * num, (flag3 || flag4) ? accentBright : textSecondary);
					}
					using (SolidBrush brush4 = new SolidBrush((flag3 || flag5) ? accentBright : (flag4 ? textPrimary : textSecondary)))
					{
						using (StringFormat stringFormat2 = new StringFormat())
						{
							stringFormat2.LineAlignment = StringAlignment.Center;
							stringFormat2.FormatFlags = StringFormatFlags.NoWrap;
							stringFormat2.Trimming = StringTrimming.EllipsisCharacter;
							g.DrawString(text2, font2, brush4, new RectangleF(_btnGroupDrop.Left + 19f * num, _btnGroupDrop.Top, _btnGroupDrop.Width - 33f * num, _btnGroupDrop.Height), stringFormat2);
						}
					}
					float num17 = _btnGroupDrop.Right - 9.5f * num;
					float num18 = _btnGroupDrop.Top + _btnGroupDrop.Height * 0.5f;
					using (Pen pen2 = new Pen((flag3 || flag5) ? accentBright : textSecondary, Math.Max(1.2f, 1.35f * num)))
					{
						pen2.StartCap = LineCap.Round;
						pen2.EndCap = LineCap.Round;
						pen2.LineJoin = LineJoin.Round;
						if (flag3)
						{
							g.DrawLines(pen2, new PointF[3]
							{
								new PointF(num17 - 3f * num, num18 + 1.4f * num),
								new PointF(num17, num18 - 1.6f * num),
								new PointF(num17 + 3f * num, num18 + 1.4f * num)
							});
						}
						else
						{
							g.DrawLines(pen2, new PointF[3]
							{
								new PointF(num17 - 3f * num, num18 - 1.4f * num),
								new PointF(num17, num18 + 1.6f * num),
								new PointF(num17 + 3f * num, num18 - 1.4f * num)
							});
						}
					}
				}
				if (flag2)
				{
					_btnDelActiveGroup = new RectangleF(_btnGroupDrop.Right + 4f * num, num6 + 2f * num, num14, num7 - 4f * num);
					bool flag6 = hoverId == 65;
					using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(_btnDelActiveGroup, 5f * num))
					{
						using (SolidBrush brush5 = new SolidBrush(flag6 ? Color.FromArgb(239, 68, 68) : Color.FromArgb(60, 239, 68, 68)))
						{
							using (Font font3 = new Font("Microsoft YaHei UI", 10f * num, FontStyle.Bold, GraphicsUnit.Pixel))
							{
								using (StringFormat stringFormat3 = new StringFormat())
								{
									stringFormat3.Alignment = StringAlignment.Center;
									stringFormat3.LineAlignment = StringAlignment.Center;
									g.FillPath(brush5, path2);
									g.DrawString("×", font3, Brushes.White, _btnDelActiveGroup, stringFormat3);
								}
							}
						}
					}
				}
			}
			using (Font font4 = new Font("Microsoft YaHei UI", 10.2f * num, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (StringFormat stringFormat4 = new StringFormat())
				{
					stringFormat4.Alignment = StringAlignment.Center;
					stringFormat4.LineAlignment = StringAlignment.Center;
					if (!_btnManage.IsEmpty)
					{
						bool flag7 = hoverId == 62;
						Color color3 = (_manageMode ? Color.FromArgb(flag7 ? 90 : 60, 245, 158, 11) : ((!flag7) ? (isLight ? Color.FromArgb(14, 15, 23, 42) : Color.FromArgb(20, 255, 255, 255)) : (isLight ? Color.FromArgb(28, 15, 23, 42) : Color.FromArgb(44, 255, 255, 255))));
						using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(_btnManage, 5.5f * num))
						{
							using (SolidBrush brush6 = new SolidBrush(color3))
							{
								using (Pen pen3 = new Pen(_manageMode ? Color.FromArgb(245, 158, 11) : (flag7 ? accentBright : divider), 1f))
								{
									using (SolidBrush brush7 = new SolidBrush(_manageMode ? Color.FromArgb(251, 191, 36) : (flag7 ? textPrimary : textSecondary)))
									{
										g.FillPath(brush6, path3);
										g.DrawPath(pen3, path3);
										g.DrawString(_manageMode ? "完成" : "管理", font4, brush7, _btnManage, stringFormat4);
									}
								}
							}
						}
					}
					bool flag8 = hoverId == 61;
					using (GraphicsPath path4 = DesktopTools.CreateRoundedRect(_btnAdd, 5.5f * num))
					{
						using (LinearGradientBrush brush8 = new LinearGradientBrush(_btnAdd, flag8 ? Color.FromArgb(72, 198, 252) : Color.FromArgb(14, 165, 233), flag8 ? Color.FromArgb(129, 140, 248) : Color.FromArgb(99, 102, 241), LinearGradientMode.Horizontal))
						{
							g.FillPath(brush8, path4);
							g.DrawString("+ 添加", font4, Brushes.White, _btnAdd, stringFormat4);
						}
					}
				}
			}
			num6 += num7 + 6f * num;
			if (_visibleSites.Count == 0)
			{
				float height = ((_sites.Count == 0) ? (84f * num) : (58f * num));
				RectangleF rectangleF = new RectangleF(num5, num6, num4, height);
				Color color4 = (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(16, 255, 255, 255));
				using (GraphicsPath path5 = DesktopTools.CreateRoundedRect(rectangleF, 8f * num))
				{
					using (SolidBrush brush9 = new SolidBrush(color4))
					{
						using (Pen pen4 = new Pen(divider, 1f))
						{
							pen4.DashStyle = DashStyle.Dash;
							g.FillPath(brush9, path5);
							g.DrawPath(pen4, path5);
						}
					}
				}
				using (Font font5 = new Font("Microsoft YaHei UI", 11f * num, FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush10 = new SolidBrush(textSecondary))
					{
						using (StringFormat stringFormat5 = new StringFormat())
						{
							stringFormat5.Alignment = StringAlignment.Center;
							stringFormat5.LineAlignment = StringAlignment.Center;
							if (_sites.Count == 0)
							{
								g.DrawString("添加常用网站，自动抓取图标和名称", font5, brush10, new RectangleF(rectangleF.X, rectangleF.Y + 10f * num, rectangleF.Width, 22f * num), stringFormat5);
								float num19 = Math.Min(148f * num, num4 - 24f * num);
								float height2 = 30f * num;
								_btnEmptyAdd = new RectangleF(rectangleF.X + (rectangleF.Width - num19) * 0.5f, rectangleF.Y + 42f * num, num19, height2);
								bool flag9 = hoverId == 63;
								using (GraphicsPath path6 = DesktopTools.CreateRoundedRect(_btnEmptyAdd, 7.5f * num))
								{
									using (LinearGradientBrush brush11 = new LinearGradientBrush(_btnEmptyAdd, flag9 ? Color.FromArgb(72, 198, 252) : Color.FromArgb(14, 165, 233), flag9 ? Color.FromArgb(129, 140, 248) : Color.FromArgb(99, 102, 241), LinearGradientMode.Horizontal))
									{
										using (Font font6 = new Font("Microsoft YaHei UI", 11f * num, FontStyle.Bold, GraphicsUnit.Pixel))
										{
											g.FillPath(brush11, path6);
											g.DrawString("+ 添加第一个网站", font6, Brushes.White, _btnEmptyAdd, stringFormat5);
											return;
										}
									}
								}
							}
							g.DrawString("「" + _activeGroup + "」分组暂无网站，点击右上角 + 添加", font5, brush10, rectangleF, stringFormat5);
							return;
						}
					}
				}
			}
			int cardW = (int)Math.Round(panelRect.Width / num);
			int num20 = ComputeColumns(cardW);
			int num21 = Math.Min(_visibleSites.Count, num20 * 4);
			float num22 = 6f * num;
			float num23 = Math.Min(58f * num, (num4 - num22 * (float)(num20 - 1)) / (float)num20);
			float num24 = 48f * num;
			for (int i = 0; i < num21; i++)
			{
				QuickSiteItem quickSiteItem = _visibleSites[i];
				int num25 = i / num20;
				int num26 = i % num20;
				RectangleF rectangleF2 = new RectangleF(num5 + (float)num26 * (num23 + num22), num6 + (float)num25 * (num24 + 4f * num), num23, num24);
				_tileRects.Add(rectangleF2);
				bool flag10 = hoverId == 100 + i || hoverId == 200 + i || hoverId == 300 + i;
				if (flag10 || _manageMode)
				{
					Color color5 = ((!flag10) ? (isLight ? Color.FromArgb(10, 15, 23, 42) : Color.FromArgb(14, 255, 255, 255)) : (isLight ? Color.FromArgb(24, 15, 23, 42) : Color.FromArgb(36, 255, 255, 255)));
					Color color6 = (flag10 ? accentBright : Color.FromArgb(80, 245, 158, 11));
					using (GraphicsPath path7 = DesktopTools.CreateRoundedRect(rectangleF2, 7.5f * num))
					{
						using (SolidBrush brush12 = new SolidBrush(color5))
						{
							using (Pen pen5 = new Pen(color6, 1f))
							{
								g.FillPath(brush12, path7);
								g.DrawPath(pen5, path7);
							}
						}
					}
				}
				float num27 = 24f * num;
				RectangleF rectangleF3 = new RectangleF(rectangleF2.Left + (rectangleF2.Width - num27) * 0.5f, rectangleF2.Top + 4f * num, num27, num27);
				if (quickSiteItem.CachedIcon != null)
				{
					GraphicsState gstate = g.Save();
					using (GraphicsPath clip = DesktopTools.CreateRoundedRect(rectangleF3, 6f * num))
					{
						g.SetClip(clip);
						g.InterpolationMode = InterpolationMode.HighQualityBicubic;
						g.DrawImage(quickSiteItem.CachedIcon, rectangleF3);
					}
					g.Restore(gstate);
				}
				else
				{
					DrawMonogramBadge(g, rectangleF3, quickSiteItem.Name, quickSiteItem.Url, num);
				}
				using (Font font7 = new Font("Microsoft YaHei UI", 10f * num, flag10 ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (SolidBrush brush13 = new SolidBrush(flag10 ? textPrimary : (isLight ? Color.FromArgb(30, 41, 59) : Color.FromArgb(220, 228, 242))))
					{
						using (StringFormat stringFormat6 = new StringFormat())
						{
							stringFormat6.Alignment = StringAlignment.Center;
							stringFormat6.LineAlignment = StringAlignment.Center;
							stringFormat6.FormatFlags = StringFormatFlags.NoWrap;
							stringFormat6.Trimming = StringTrimming.EllipsisCharacter;
							g.DrawString(quickSiteItem.Name, font7, brush13, new RectangleF(rectangleF2.Left + 1f * num, rectangleF2.Top + 30f * num, rectangleF2.Width - 2f * num, 16f * num), stringFormat6);
						}
					}
				}
				if (!_manageMode)
				{
					continue;
				}
				float num28 = 14f * num;
				RectangleF rectangleF4 = new RectangleF(rectangleF2.Right - num28 - 1f * num, rectangleF2.Top + 1f * num, num28, num28);
				RectangleF rectangleF5 = ((i > 0) ? new RectangleF(rectangleF2.Left + 1f * num, rectangleF2.Top + 1f * num, num28, num28) : RectangleF.Empty);
				_delRects.Add(rectangleF4);
				_moveLeftRects.Add(rectangleF5);
				using (SolidBrush brush14 = new SolidBrush((hoverId == 200 + i) ? Color.FromArgb(239, 68, 68) : Color.FromArgb(200, 220, 38, 38)))
				{
					g.FillEllipse(brush14, rectangleF4);
				}
				using (Font font8 = new Font("Microsoft YaHei UI", 9.5f * num, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (StringFormat stringFormat7 = new StringFormat())
					{
						stringFormat7.Alignment = StringAlignment.Center;
						stringFormat7.LineAlignment = StringAlignment.Center;
						g.DrawString("×", font8, Brushes.White, rectangleF4, stringFormat7);
					}
				}
				if (rectangleF5.IsEmpty)
				{
					continue;
				}
				using (SolidBrush brush15 = new SolidBrush((hoverId == 300 + i) ? accent : Color.FromArgb(165, 51, 65, 85)))
				{
					g.FillEllipse(brush15, rectangleF5);
				}
				using (Font font9 = new Font("Microsoft YaHei UI", 10f * num, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using (StringFormat stringFormat8 = new StringFormat())
					{
						stringFormat8.Alignment = StringAlignment.Center;
						stringFormat8.LineAlignment = StringAlignment.Center;
						g.DrawString("‹", font9, Brushes.White, rectangleF5, stringFormat8);
					}
				}
			}
		}

		private static void DrawFolderTab(Graphics g, RectangleF r, string label, bool withFolderIcon, bool selected, bool hovered, bool withDelRoom, bool isLight, Color divider, Color textPrimary, Color textSec, Color accent, Color accentBright, Font f, float s)
		{
			Color color = (selected ? Color.FromArgb(isLight ? 36 : 58, accent) : ((!hovered) ? (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255)) : (isLight ? Color.FromArgb(24, 15, 23, 42) : Color.FromArgb(36, 255, 255, 255))));
			Color color2 = (selected ? accentBright : (hovered ? accentBright : divider));
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(r, 6f * s))
			{
				using (SolidBrush brush = new SolidBrush(color))
				{
					using (Pen pen = new Pen(color2, 1f))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
			Color color3 = (selected ? accentBright : (hovered ? textPrimary : textSec));
			float num = r.Left + 4f * s;
			if (withFolderIcon)
			{
				DrawMiniFolderIcon(g, r.Left + 6f * s, r.Top + (r.Height - 8.5f * s) * 0.5f, 10f * s, 8.5f * s, selected ? accentBright : Color.FromArgb(245, 180, 62));
				num = r.Left + 18f * s;
			}
			float num2 = (withDelRoom ? (r.Right - 17f * s) : (r.Right - 4f * s));
			using (SolidBrush brush2 = new SolidBrush(color3))
			{
				using (StringFormat stringFormat = new StringFormat())
				{
					stringFormat.Alignment = ((!withFolderIcon) ? StringAlignment.Center : StringAlignment.Near);
					stringFormat.LineAlignment = StringAlignment.Center;
					stringFormat.FormatFlags = StringFormatFlags.NoWrap;
					stringFormat.Trimming = StringTrimming.EllipsisCharacter;
					g.DrawString(label, f, brush2, new RectangleF(num, r.Top, Math.Max(10f, num2 - num), r.Height), stringFormat);
				}
			}
		}

		public static void DrawMiniGridIcon(Graphics g, float x, float y, float sz, Color col)
		{
			float num = sz * 0.42f;
			float num2 = sz - num * 2f;
			float radius = Math.Max(1f, sz * 0.14f);
			using (SolidBrush brush = new SolidBrush(col))
			{
				using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(x, y, num, num), radius))
				{
					g.FillPath(brush, path);
				}
				using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(new RectangleF(x + num + num2, y, num, num), radius))
				{
					g.FillPath(brush, path2);
				}
				using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(new RectangleF(x, y + num + num2, num, num), radius))
				{
					g.FillPath(brush, path3);
				}
				using (GraphicsPath path4 = DesktopTools.CreateRoundedRect(new RectangleF(x + num + num2, y + num + num2, num, num), radius))
				{
					g.FillPath(brush, path4);
				}
			}
		}

		public static void DrawMiniFolderIcon(Graphics g, float x, float y, float w, float h, Color col)
		{
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddLines(new PointF[6]
				{
					new PointF(x, y + h * 0.15f),
					new PointF(x + w * 0.42f, y + h * 0.15f),
					new PointF(x + w * 0.54f, y + h * 0.32f),
					new PointF(x + w, y + h * 0.32f),
					new PointF(x + w, y + h),
					new PointF(x, y + h)
				});
				graphicsPath.CloseFigure();
				using (SolidBrush brush = new SolidBrush(col))
				{
					g.FillPath(brush, graphicsPath);
				}
			}
		}

		public static void DrawMonogramBadge(Graphics g, RectangleF r, string name, string url, float s)
		{
			Color[] array = new Color[6]
			{
				Color.FromArgb(99, 102, 241),
				Color.FromArgb(14, 165, 233),
				Color.FromArgb(16, 185, 129),
				Color.FromArgb(245, 158, 11),
				Color.FromArgb(236, 72, 153),
				Color.FromArgb(168, 85, 247)
			};
			int num = Math.Abs(((name ?? "") + (url ?? "")).GetHashCode());
			Color color = array[num % array.Length];
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(r, r.Width * 0.28f))
			{
				using (LinearGradientBrush brush = new LinearGradientBrush(r, color, ControlPaint.Dark(color, 0.12f), 45f))
				{
					g.FillPath(brush, path);
				}
			}
			string s2 = "?";
			string text = ((!string.IsNullOrWhiteSpace(name)) ? name.Trim() : ExtractHostLabel(url));
			if (!string.IsNullOrEmpty(text))
			{
				s2 = text.Substring(0, 1).ToUpperInvariant();
			}
			using (Font font = new Font("Microsoft YaHei UI", r.Height * 0.5f, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (StringFormat stringFormat = new StringFormat())
				{
					stringFormat.Alignment = StringAlignment.Center;
					stringFormat.LineAlignment = StringAlignment.Center;
					g.DrawString(s2, font, Brushes.White, r, stringFormat);
				}
			}
		}

		public static void DisposeAll()
		{
			CloseDropdown();
			for (int i = 0; i < _sites.Count; i++)
			{
				try
				{
					if (_sites[i].CachedIcon != null)
					{
						_sites[i].CachedIcon.Dispose();
						_sites[i].CachedIcon = null;
					}
				}
				catch
				{
				}
			}
		}
	}
}
