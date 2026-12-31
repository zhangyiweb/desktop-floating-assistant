using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashTunWidget
{
	internal sealed class UpdateReleaseInfo
	{
		public string CurrentVersion = "";

		public string LatestVersion = "";

		public string SourceLabel = "GitHub Release";

		public string ReleaseNotes = "";

		public string PublishedDate = "";

		public string PrimaryDownloadUrl = "";

		public string FallbackDownloadUrl = "";

		public string PageUrl = "";

		public long ExpectedSizeBytes;
	}

	internal static class AutoUpdateController
	{
		public static bool AutoCheckEnabled = true;

		private const string RepoOwner = "zhangyiweb";

		private const string RepoName = "desktop-floating-assistant";

		private const string ReleaseApiUrl = "https://api.github.com/repos/" + RepoOwner + "/" + RepoName + "/releases/latest";

		private const string ReleaseLatestPageUrl = "https://github.com/" + RepoOwner + "/" + RepoName + "/releases/latest";

		private const string ReleaseLatestDownloadUrl = "https://github.com/" + RepoOwner + "/" + RepoName + "/releases/latest/download/DesktopFloatingAssistant.exe";

		private const string RawAboutUrl = "https://raw.githubusercontent.com/" + RepoOwner + "/" + RepoName + "/main/src/AboutDialogForm.cs";

		private const string RawMainExeUrl = "https://raw.githubusercontent.com/" + RepoOwner + "/" + RepoName + "/main/%E6%A1%8C%E9%9D%A2%E6%82%AC%E6%B5%AE%E5%8A%A9%E6%89%8B.exe";

		private const string MainExeContentsApiUrl = "https://api.github.com/repos/" + RepoOwner + "/" + RepoName + "/contents/%E6%A1%8C%E9%9D%A2%E6%82%AC%E6%B5%AE%E5%8A%A9%E6%89%8B.exe";

		private const string MainExeCommitsApiUrl = "https://api.github.com/repos/" + RepoOwner + "/" + RepoName + "/commits?path=%E6%A1%8C%E9%9D%A2%E6%82%AC%E6%B5%AE%E5%8A%A9%E6%89%8B.exe&per_page=1";

		private const int PanelModeValue = 12;

		public const int HitHeaderBtn = 1600;

		public const int HitUpdateNow = 1601;

		public const int HitOpenReleasePage = 1602;

		public const int HitDismiss = 1603;

		public const int HitRecheck = 1604;

		private static readonly object _syncLock = new object();

		private static UpdateReleaseInfo _availableUpdate;

		private static bool _dismissedInSession;

		private static bool _checking;

		private static bool _downloading;

		private static volatile bool _cancelDownloadRequested;

		private static float _downloadProgress; // 0..1

		private static long _downloadedBytes;

		private static long _totalBytes;

		private static double _downloadSpeedBps;

		private static string _statusText = "";

		private static bool _statusIsError;

		private static bool _toastedForCurrentUpdate;

		private static bool _schedulerStarted;

		private static System.Windows.Forms.Timer _initialDelayTimer;

		private static System.Windows.Forms.Timer _periodicTimer;

		private static Form _ownerForm;

		private static Action<string> _redrawCallback;

		// UI hit rects
		private static RectangleF _btnRecheckRect = RectangleF.Empty;

		private static RectangleF _btnDismissRect = RectangleF.Empty;

		private static RectangleF _btnPrimaryRect = RectangleF.Empty;

		private static RectangleF _btnPageRect = RectangleF.Empty;

		// Reflection hooks into FloatingPillForm
		private static FieldInfo _panelModeField;

		private static Type _panelModeType;

		private static MethodInfo _renderLayeredMethod;

		public static bool HasUpdate
		{
			get
			{
				lock (_syncLock)
				{
					return _availableUpdate != null && !_dismissedInSession;
				}
			}
		}

		public static bool IsDownloading
		{
			get
			{
				lock (_syncLock)
				{
					return _downloading;
				}
			}
		}

		public static string HeaderTooltipText
		{
			get
			{
				lock (_syncLock)
				{
					if (_availableUpdate != null)
					{
						return "发现新版本 " + _availableUpdate.LatestVersion + "（点击更新）";
					}
				}
				return "软件更新";
			}
		}

		#region Settings & Scheduling

		public static void LoadSettings(RegistryKey key)
		{
			if (key == null)
			{
				AutoCheckEnabled = true;
				return;
			}
			try
			{
				AutoCheckEnabled = Convert.ToInt32(key.GetValue("AutoCheckUpdate", 1)) != 0;
			}
			catch
			{
				AutoCheckEnabled = true;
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
				key.SetValue("AutoCheckUpdate", AutoCheckEnabled ? 1 : 0, RegistryValueKind.DWord);
			}
			catch
			{
			}
		}

		public static void BindOwner(Form owner, Action<string> redrawCallback)
		{
			if (owner != null)
			{
				_ownerForm = owner;
			}
			if (redrawCallback != null)
			{
				_redrawCallback = redrawCallback;
			}
			if (!_schedulerStarted && owner != null)
			{
				_schedulerStarted = true;
				owner.Shown += delegate
				{
					StartBackgroundScheduler();
				};
			}
		}

		private static void StartBackgroundScheduler()
		{
			try
			{
				if (_initialDelayTimer == null)
				{
					_initialDelayTimer = new System.Windows.Forms.Timer();
					_initialDelayTimer.Interval = 5000;
					_initialDelayTimer.Tick += delegate
					{
						_initialDelayTimer.Stop();
						if (AutoCheckEnabled)
						{
							CheckForUpdatesAsync(_ownerForm, false);
						}
					};
					_initialDelayTimer.Start();
				}
				if (_periodicTimer == null)
				{
					_periodicTimer = new System.Windows.Forms.Timer();
					_periodicTimer.Interval = 30 * 60 * 1000; // Every 30 minutes
					_periodicTimer.Tick += delegate
					{
						if (AutoCheckEnabled && !IsDownloading)
						{
							CheckForUpdatesAsync(_ownerForm, false);
						}
					};
					_periodicTimer.Start();
				}
			}
			catch
			{
			}
		}

		#endregion

		#region Panel Plumbing

		private static void EnsureReflection(Form owner)
		{
			if (owner != null)
			{
				_ownerForm = owner;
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
				Action<string> cb = redrawCallback ?? _redrawCallback;
				if (cb != null)
				{
					cb("redraw");
				}
			}
			catch
			{
			}
		}

		private static void TriggerRepaint(Form owner)
		{
			Form target = owner ?? _ownerForm;
			EnsureReflection(target);
			if (target == null || target.IsDisposed || _renderLayeredMethod == null)
			{
				return;
			}
			try
			{
				_renderLayeredMethod.Invoke(target, null);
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
			if (owner != null)
			{
				_ownerForm = owner;
			}
		}

		public static void ToggleFromHeaderButton(Form owner, Action<string> redrawCallback)
		{
			if (owner != null)
			{
				_ownerForm = owner;
			}
			if (redrawCallback != null)
			{
				_redrawCallback = redrawCallback;
			}
			if (IsPanelOpen(owner))
			{
				SetPanelMode(owner, 0, redrawCallback);
			}
			else
			{
				SetPanelMode(owner, PanelModeValue, redrawCallback);
			}
		}

		public static int GetLogicalPanelHeight(int cardW)
		{
			return 188;
		}

		#endregion

		#region GitHub Update Checking

		public static void CheckForUpdatesAsync(Form owner, bool userInitiated)
		{
			if (owner != null)
			{
				_ownerForm = owner;
			}
			lock (_syncLock)
			{
				if (_checking || _downloading)
				{
					if (userInitiated)
					{
						DesktopTools.ShowToast(_downloading ? "正在下载更新中..." : "正在检查更新，请稍候...", Color.FromArgb(56, 189, 248));
					}
					return;
				}
				_checking = true;
				if (userInitiated)
				{
					_dismissedInSession = false;
					_statusText = "正在连接 GitHub 检查最新版本...";
					_statusIsError = false;
				}
			}

			if (userInitiated)
			{
				DesktopTools.ShowToast("正在检查 GitHub 更新...", Color.FromArgb(56, 189, 248));
				TriggerRepaint(_ownerForm);
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				UpdateReleaseInfo found = null;
				string errMsg = null;
				try
				{
					EnsureTls();
					found = ProbeGitHubForUpdate();
				}
				catch (Exception ex)
				{
					errMsg = ex.Message;
				}

				SafeInvokeUI(_ownerForm, delegate
				{
					bool newlyFound = false;
					lock (_syncLock)
					{
						_checking = false;
						if (found != null)
						{
							bool sameAsBefore = _availableUpdate != null
								&& string.Equals(_availableUpdate.LatestVersion, found.LatestVersion, StringComparison.OrdinalIgnoreCase)
								&& string.Equals(_availableUpdate.PrimaryDownloadUrl, found.PrimaryDownloadUrl, StringComparison.OrdinalIgnoreCase);
							_availableUpdate = found;
							if (userInitiated)
							{
								_dismissedInSession = false;
							}
							if (!sameAsBefore)
							{
								_dismissedInSession = false;
								_toastedForCurrentUpdate = false;
								newlyFound = true;
							}
							_statusText = "";
							_statusIsError = false;
						}
						else if (errMsg != null)
						{
							_statusText = "检查更新失败：" + ShortError(errMsg);
							_statusIsError = true;
						}
						else
						{
							_availableUpdate = null;
							_statusText = "";
							_statusIsError = false;
						}
					}

					if (found != null)
					{
						if (_redrawCallback != null)
						{
							_redrawCallback("extra");
						}
						if (userInitiated)
						{
							SetPanelMode(_ownerForm, PanelModeValue, _redrawCallback);
						}
						else if (newlyFound && !_toastedForCurrentUpdate)
						{
							_toastedForCurrentUpdate = true;
							DesktopTools.ShowToast("发现新版本 " + found.LatestVersion + "，点击顶栏绿色更新图标升级", Color.FromArgb(16, 185, 129));
						}
					}
					else if (userInitiated)
					{
						if (errMsg != null)
						{
							DesktopTools.ShowToast("检查更新失败，请检查网络连接", Color.FromArgb(245, 158, 11));
						}
						else
						{
							DesktopTools.ShowToast("当前已是最新版本（" + AboutDialogForm.AppVersion + "）", Color.FromArgb(34, 197, 94));
						}
						TriggerRepaint(_ownerForm);
					}
				});
			});
		}

		private static UpdateReleaseInfo ProbeGitHubForUpdate()
		{
			string curVerStr = AboutDialogForm.AppVersion;
			Version curVer = ParseVersion(curVerStr);
			UpdateReleaseInfo best = null;

			// 1) Primary: GitHub Releases Latest API
			try
			{
				string json = HttpGetString(ReleaseApiUrl, 10000);
				if (!string.IsNullOrEmpty(json))
				{
					JavaScriptSerializer ser = new JavaScriptSerializer();
					Dictionary<string, object> obj = ser.DeserializeObject(json) as Dictionary<string, object>;
					if (obj != null)
					{
						string tag = GetStr(obj, "tag_name");
						Version relVer = ParseVersion(tag);
						if (relVer != null && curVer != null && relVer > curVer)
						{
							string assetUrl = "";
							long assetSize = 0L;
							object[] assets = obj.ContainsKey("assets") ? (obj["assets"] as object[]) : null;
							if (assets != null)
							{
								for (int i = 0; i < assets.Length; i++)
								{
									Dictionary<string, object> a = assets[i] as Dictionary<string, object>;
									if (a == null) continue;
									string aName = GetStr(a, "name");
									if (aName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
									{
										assetUrl = GetStr(a, "browser_download_url");
										if (a.ContainsKey("size") && a["size"] != null)
										{
											long.TryParse(a["size"].ToString(), out assetSize);
										}
										break;
									}
								}
							}
							if (string.IsNullOrEmpty(assetUrl))
							{
								assetUrl = ReleaseLatestDownloadUrl;
							}
							best = new UpdateReleaseInfo
							{
								CurrentVersion = curVerStr,
								LatestVersion = FormatTag(tag),
								SourceLabel = "GitHub Release",
								ReleaseNotes = CleanReleaseNotes(GetStr(obj, "body")),
								PublishedDate = FormatIsoDate(GetStr(obj, "published_at")),
								PrimaryDownloadUrl = assetUrl,
								FallbackDownloadUrl = RawMainExeUrl,
								PageUrl = !string.IsNullOrEmpty(GetStr(obj, "html_url")) ? GetStr(obj, "html_url") : ReleaseLatestPageUrl,
								ExpectedSizeBytes = assetSize
							};
						}
					}
				}
			}
			catch
			{
				// Fallback #1 (Zero API rate-limit): Follow 302 redirect on /releases/latest
				try
				{
					string redirectUrl = HttpGetRedirectLocation(ReleaseLatestPageUrl, 8000);
					if (!string.IsNullOrEmpty(redirectUrl))
					{
						int idx = redirectUrl.LastIndexOf("/tag/", StringComparison.OrdinalIgnoreCase);
						if (idx >= 0)
						{
							string tag = redirectUrl.Substring(idx + 5).Trim('/');
							Version relVer = ParseVersion(tag);
							if (relVer != null && curVer != null && relVer > curVer)
							{
								best = new UpdateReleaseInfo
								{
									CurrentVersion = curVerStr,
									LatestVersion = FormatTag(tag),
									SourceLabel = "GitHub Release",
									ReleaseNotes = "GitHub 已发布新版本 " + FormatTag(tag) + "，点击「立即更新」自动下载并重启升级。",
									PublishedDate = DateTime.Now.ToString("yyyy-MM-dd"),
									PrimaryDownloadUrl = ReleaseLatestDownloadUrl,
									FallbackDownloadUrl = RawMainExeUrl,
									PageUrl = redirectUrl
								};
							}
						}
					}
				}
				catch
				{
				}
			}

			// 2) Also check main branch (handles direct git push without creating a GitHub Release!)
			try
			{
				string aboutSrc = HttpGetString(RawAboutUrl, 8000);
				if (!string.IsNullOrEmpty(aboutSrc))
				{
					Match m = Regex.Match(aboutSrc, "AppVersion\\s*=\\s*\"([^\"]+)\"");
					if (m.Success)
					{
						string mainVerStr = m.Groups[1].Value.Trim();
						Version mainVer = ParseVersion(mainVerStr);
						Version bestVer = (best != null) ? ParseVersion(best.LatestVersion) : curVer;
						if (mainVer != null && bestVer != null && mainVer > bestVer)
						{
							string commitMsg = "";
							string commitDate = "";
							TryFetchLatestExeCommitInfo(out commitMsg, out commitDate);
							best = new UpdateReleaseInfo
							{
								CurrentVersion = curVerStr,
								LatestVersion = FormatTag(mainVerStr),
								SourceLabel = "GitHub main",
								ReleaseNotes = !string.IsNullOrEmpty(commitMsg) ? commitMsg : ("GitHub 主分支已提交新版本 " + FormatTag(mainVerStr) + "。"),
								PublishedDate = !string.IsNullOrEmpty(commitDate) ? commitDate : DateTime.Now.ToString("yyyy-MM-dd"),
								PrimaryDownloadUrl = RawMainExeUrl,
								FallbackDownloadUrl = ReleaseLatestDownloadUrl,
								PageUrl = "https://github.com/" + RepoOwner + "/" + RepoName
							};
						}
					}
				}
			}
			catch
			{
			}

			// 3) Same-version newer build pushed to main (detects git push of new exe even if AppVersion wasn't bumped)
			if (best == null)
			{
				try
				{
					UpdateReleaseInfo mainCommitUpdate = CheckMainExeBlobNewer(curVerStr);
					if (mainCommitUpdate != null)
					{
						best = mainCommitUpdate;
					}
				}
				catch
				{
				}
			}

			return best;
		}

		private static UpdateReleaseInfo CheckMainExeBlobNewer(string curVerStr)
		{
			string exePath = GetCurrentExePath();
			if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
			{
				return null;
			}
			string localBlobSha = ComputeGitBlobSha1(exePath);
			if (string.IsNullOrEmpty(localBlobSha))
			{
				return null;
			}
			DateTime localWriteUtc = File.GetLastWriteTimeUtc(exePath);

			string contentJson = HttpGetString(MainExeContentsApiUrl, 8000);
			if (string.IsNullOrEmpty(contentJson))
			{
				return null;
			}
			JavaScriptSerializer ser = new JavaScriptSerializer();
			Dictionary<string, object> contentObj = ser.DeserializeObject(contentJson) as Dictionary<string, object>;
			if (contentObj == null)
			{
				return null;
			}
			string remoteSha = GetStr(contentObj, "sha");
			if (string.IsNullOrEmpty(remoteSha) || string.Equals(remoteSha, localBlobSha, StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}

			// Ensure remote commit is genuinely NEWER than local exe (prevents accidental downgrade during local dev)
			string commitMsg = "";
			string commitDateStr = "";
			DateTime remoteCommitUtc;
			if (!TryFetchLatestExeCommitInfo(out commitMsg, out commitDateStr, out remoteCommitUtc))
			{
				return null;
			}
			if (remoteCommitUtc <= localWriteUtc.AddMinutes(2.0))
			{
				return null;
			}

			long remoteSize = 0L;
			if (contentObj.ContainsKey("size") && contentObj["size"] != null)
			{
				long.TryParse(contentObj["size"].ToString(), out remoteSize);
			}
			string dlUrl = GetStr(contentObj, "download_url");
			if (string.IsNullOrEmpty(dlUrl))
			{
				dlUrl = RawMainExeUrl;
			}

			return new UpdateReleaseInfo
			{
				CurrentVersion = curVerStr,
				LatestVersion = curVerStr + " (新提交)",
				SourceLabel = "GitHub main",
				ReleaseNotes = !string.IsNullOrEmpty(commitMsg) ? commitMsg : "检测到 GitHub 仓库已推送更新后的程序文件，点击即可自动升级。",
				PublishedDate = !string.IsNullOrEmpty(commitDateStr) ? commitDateStr : remoteCommitUtc.ToLocalTime().ToString("yyyy-MM-dd"),
				PrimaryDownloadUrl = dlUrl,
				FallbackDownloadUrl = RawMainExeUrl,
				PageUrl = "https://github.com/" + RepoOwner + "/" + RepoName + "/commits/main",
				ExpectedSizeBytes = remoteSize
			};
		}

		private static bool TryFetchLatestExeCommitInfo(out string message, out string dateStr)
		{
			DateTime dt;
			return TryFetchLatestExeCommitInfo(out message, out dateStr, out dt);
		}

		private static bool TryFetchLatestExeCommitInfo(out string message, out string dateStr, out DateTime commitUtc)
		{
			message = "";
			dateStr = "";
			commitUtc = DateTime.MinValue;
			try
			{
				string json = HttpGetString(MainExeCommitsApiUrl, 8000);
				if (string.IsNullOrEmpty(json))
				{
					return false;
				}
				JavaScriptSerializer ser = new JavaScriptSerializer();
				object[] arr = ser.DeserializeObject(json) as object[];
				if (arr == null || arr.Length == 0)
				{
					return false;
				}
				Dictionary<string, object> item = arr[0] as Dictionary<string, object>;
				if (item == null || !item.ContainsKey("commit"))
				{
					return false;
				}
				Dictionary<string, object> commit = item["commit"] as Dictionary<string, object>;
				if (commit == null)
				{
					return false;
				}
				message = GetStr(commit, "message").Trim();
				Dictionary<string, object> committer = commit.ContainsKey("committer") ? (commit["committer"] as Dictionary<string, object>) : null;
				string iso = (committer != null) ? GetStr(committer, "date") : "";
				if (!string.IsNullOrEmpty(iso))
				{
					DateTime parsed;
					if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out parsed))
					{
						commitUtc = parsed;
						dateStr = parsed.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
						return true;
					}
				}
			}
			catch
			{
			}
			return false;
		}

		private static string ComputeGitBlobSha1(string filePath)
		{
			try
			{
				byte[] data = File.ReadAllBytes(filePath);
				byte[] header = Encoding.ASCII.GetBytes("blob " + data.Length.ToString(CultureInfo.InvariantCulture) + "\0");
				using (SHA1 sha = SHA1.Create())
				{
					sha.TransformBlock(header, 0, header.Length, header, 0);
					sha.TransformFinalBlock(data, 0, data.Length);
					byte[] hash = sha.Hash;
					StringBuilder sb = new StringBuilder(hash.Length * 2);
					for (int i = 0; i < hash.Length; i++)
					{
						sb.Append(hash[i].ToString("x2"));
					}
					return sb.ToString();
				}
			}
			catch
			{
				return null;
			}
		}

		#endregion

		#region Download & Atomic Self-Update

		private static void StartDownloadAndUpdate(Form owner)
		{
			UpdateReleaseInfo info;
			lock (_syncLock)
			{
				if (_downloading)
				{
					_cancelDownloadRequested = true;
					_statusText = "正在取消下载...";
					_statusIsError = false;
					TriggerRepaint(owner);
					return;
				}
				info = _availableUpdate;
				if (info == null)
				{
					return;
				}
				_downloading = true;
				_cancelDownloadRequested = false;
				_downloadProgress = 0f;
				_downloadedBytes = 0L;
				_totalBytes = info.ExpectedSizeBytes;
				_downloadSpeedBps = 0.0;
				_statusText = "正在连接服务器下载新版本...";
				_statusIsError = false;
			}
			TriggerRepaint(owner);

			ThreadPool.QueueUserWorkItem(delegate
			{
				string exePath = GetCurrentExePath();
				string exeDir = Path.GetDirectoryName(exePath);
				int pid = Process.GetCurrentProcess().Id;
				string tmpPath = Path.Combine(exeDir, ".update_tmp_" + pid + ".exe");
				string err = null;

				try
				{
					EnsureTls();
					List<string> urls = new List<string>();
					if (!string.IsNullOrEmpty(info.PrimaryDownloadUrl))
					{
						urls.Add(info.PrimaryDownloadUrl);
					}
					if (!string.IsNullOrEmpty(info.FallbackDownloadUrl) && !urls.Contains(info.FallbackDownloadUrl))
					{
						urls.Add(info.FallbackDownloadUrl);
					}

					bool downloadedOk = false;
					for (int u = 0; u < urls.Count; u++)
					{
						if (_cancelDownloadRequested)
						{
							break;
						}
						try
						{
							if (u > 0)
							{
								lock (_syncLock)
								{
									_statusText = "主线路连接失败，正在切换备用线路...";
									_downloadProgress = 0f;
									_downloadedBytes = 0L;
								}
								SafeInvokeUI(owner, delegate { TriggerRepaint(owner); });
							}
							DownloadFileWithProgress(urls[u], tmpPath, info.ExpectedSizeBytes, owner);
							downloadedOk = true;
							break;
						}
						catch (OperationCanceledException)
						{
							throw;
						}
						catch (Exception exUrl)
						{
							err = exUrl.Message;
							SafeDeleteFile(tmpPath);
						}
					}

					if (_cancelDownloadRequested)
					{
						SafeDeleteFile(tmpPath);
						SafeInvokeUI(owner, delegate
						{
							lock (_syncLock)
							{
								_downloading = false;
								_downloadProgress = 0f;
								_statusText = "已取消下载";
								_statusIsError = false;
							}
							TriggerRepaint(owner);
						});
						return;
					}

					if (!downloadedOk)
					{
						throw new Exception(string.IsNullOrEmpty(err) ? "下载失败" : err);
					}

					// Validate PE executable header ("MZ") & reasonable minimum size
					FileInfo fi = new FileInfo(tmpPath);
					if (!fi.Exists || fi.Length < 150000L)
					{
						throw new Exception("下载文件不完整，已中止替换");
					}
					byte[] magic = new byte[2];
					using (FileStream fs = File.OpenRead(tmpPath))
					{
						if (fs.Read(magic, 0, 2) < 2 || magic[0] != 0x4D || magic[1] != 0x5A)
						{
							throw new Exception("下载内容不是有效可执行文件（可能被网络劫持）");
						}
					}

					lock (_syncLock)
					{
						_downloadProgress = 1f;
						_statusText = "校验通过，正在自动替换并重启...";
						_statusIsError = false;
					}
					SafeInvokeUI(owner, delegate { TriggerRepaint(owner); });

					LaunchSelfReplaceScript(pid, tmpPath, exePath);

					SafeInvokeUI(owner, delegate
					{
						DesktopTools.ShowToast("更新下载完成，正在自动重启...", Color.FromArgb(16, 185, 129));
						System.Windows.Forms.Timer exitTimer = new System.Windows.Forms.Timer();
						exitTimer.Interval = 220;
						exitTimer.Tick += delegate
						{
							exitTimer.Stop();
							exitTimer.Dispose();
							try
							{
								Application.Exit();
							}
							catch
							{
								Environment.Exit(0);
							}
						};
						exitTimer.Start();
					});
				}
				catch (OperationCanceledException)
				{
					SafeDeleteFile(tmpPath);
					SafeInvokeUI(owner, delegate
					{
						lock (_syncLock)
						{
							_downloading = false;
							_downloadProgress = 0f;
							_statusText = "已取消下载";
							_statusIsError = false;
						}
						TriggerRepaint(owner);
					});
				}
				catch (Exception ex)
				{
					SafeDeleteFile(tmpPath);
					string msg = ShortError(ex.Message);
					SafeInvokeUI(owner, delegate
					{
						lock (_syncLock)
						{
							_downloading = false;
							_downloadProgress = 0f;
							_statusText = "更新失败：" + msg;
							_statusIsError = true;
						}
						DesktopTools.ShowToast("自动更新失败：" + msg, Color.FromArgb(239, 68, 68));
						TriggerRepaint(owner);
					});
				}
			});
		}

		private static void DownloadFileWithProgress(string url, string destPath, long expectedSize, Form owner)
		{
			HttpWebRequest req = CreateRequest(url, 30000);
			using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
			{
				if (resp.StatusCode != HttpStatusCode.OK)
				{
					throw new Exception("HTTP " + (int)resp.StatusCode);
				}
				long total = (resp.ContentLength > 0L) ? resp.ContentLength : expectedSize;
				lock (_syncLock)
				{
					_totalBytes = total;
					_statusText = "正在下载新版本...";
				}

				byte[] buf = new byte[32768];
				long received = 0L;
				Stopwatch sw = Stopwatch.StartNew();
				long lastUiMs = 0L;

				using (Stream netStream = resp.GetResponseStream())
				using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
				{
					int n;
					while ((n = netStream.Read(buf, 0, buf.Length)) > 0)
					{
						if (_cancelDownloadRequested)
						{
							throw new OperationCanceledException();
						}
						fs.Write(buf, 0, n);
						received += n;

						long elapsedMs = sw.ElapsedMilliseconds;
						if (elapsedMs - lastUiMs >= 65L)
						{
							lastUiMs = elapsedMs;
							double bps = (elapsedMs > 50L) ? (received * 1000.0 / elapsedMs) : 0.0;
							float pct = (total > 0L) ? Math.Min(0.99f, (float)received / (float)total) : 0.5f;
							lock (_syncLock)
							{
								_downloadedBytes = received;
								_downloadSpeedBps = bps;
								_downloadProgress = pct;
							}
							SafeInvokeUI(owner, delegate { TriggerRepaint(owner); });
						}
					}
				}
				lock (_syncLock)
				{
					_downloadedBytes = received;
					_totalBytes = Math.Max(total, received);
					_downloadProgress = 1f;
				}
			}
		}

		private static void LaunchSelfReplaceScript(int pid, string tmpExePath, string targetExePath)
		{
			string scriptPath = Path.Combine(Path.GetTempPath(), "dfa_updater_" + pid + ".ps1");
			string escapedTmp = tmpExePath.Replace("'", "''");
			string escapedDst = targetExePath.Replace("'", "''");
			string script =
				"$ErrorActionPreference = 'SilentlyContinue'\r\n" +
				"$targetPid = " + pid + "\r\n" +
				"$tmpPath = '" + escapedTmp + "'\r\n" +
				"$dstPath = '" + escapedDst + "'\r\n" +
				"Wait-Process -Id $targetPid -Timeout 15 -ErrorAction SilentlyContinue\r\n" +
				"Start-Sleep -Milliseconds 350\r\n" +
				"$replaced = $false\r\n" +
				"for ($i = 0; $i -lt 25; $i++) {\r\n" +
				"    try {\r\n" +
				"        [System.IO.File]::Copy($tmpPath, $dstPath, $true)\r\n" +
				"        $replaced = $true\r\n" +
				"        break\r\n" +
				"    } catch {\r\n" +
				"        Start-Sleep -Milliseconds 280\r\n" +
				"    }\r\n" +
				"}\r\n" +
				"if ($replaced) {\r\n" +
				"    Remove-Item -LiteralPath $tmpPath -Force -ErrorAction SilentlyContinue\r\n" +
				"    Start-Sleep -Milliseconds 180\r\n" +
				"    Start-Process -FilePath $dstPath\r\n" +
				"}\r\n" +
				"Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue\r\n";

			// UTF-8 with BOM ensures Windows PowerShell 5.1 reads Chinese paths accurately!
			File.WriteAllText(scriptPath, script, new UTF8Encoding(true));

			ProcessStartInfo psi = new ProcessStartInfo();
			psi.FileName = "powershell.exe";
			psi.Arguments = "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + scriptPath + "\"";
			psi.UseShellExecute = false;
			psi.CreateNoWindow = true;
			Process.Start(psi);
		}

		#endregion

		#region Hit Testing & Execution

		public static int HitTestPanel(Form owner, Point pt)
		{
			if (!IsPanelOpen(owner))
			{
				return 0;
			}
			PointF p = new PointF(pt.X, pt.Y);
			if (!_btnRecheckRect.IsEmpty && _btnRecheckRect.Contains(p))
			{
				return HitRecheck;
			}
			if (!_btnDismissRect.IsEmpty && _btnDismissRect.Contains(p))
			{
				return HitDismiss;
			}
			if (!_btnPrimaryRect.IsEmpty && _btnPrimaryRect.Contains(p))
			{
				return HitUpdateNow;
			}
			if (!_btnPageRect.IsEmpty && _btnPageRect.Contains(p))
			{
				return HitOpenReleasePage;
			}
			return 0;
		}

		public static void ExecutePanelButton(int id, Form owner, Action<string> redrawCallback)
		{
			if (owner != null)
			{
				_ownerForm = owner;
			}
			if (redrawCallback != null)
			{
				_redrawCallback = redrawCallback;
			}
			switch (id)
			{
			case HitUpdateNow:
				StartDownloadAndUpdate(owner);
				break;
			case HitOpenReleasePage:
			{
				string url = ReleaseLatestPageUrl;
				lock (_syncLock)
				{
					if (_availableUpdate != null && !string.IsNullOrEmpty(_availableUpdate.PageUrl))
					{
						url = _availableUpdate.PageUrl;
					}
				}
				try
				{
					Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
				}
				catch
				{
				}
				break;
			}
			case HitDismiss:
				lock (_syncLock)
				{
					if (_downloading)
					{
						_cancelDownloadRequested = true;
					}
					_dismissedInSession = true;
				}
				SetPanelMode(owner, 0, redrawCallback);
				if (redrawCallback != null)
				{
					redrawCallback("extra");
				}
				break;
			case HitRecheck:
				CheckForUpdatesAsync(owner, true);
				break;
			}
		}

		#endregion

		#region Drawing

		public static void DrawHeaderUpdateIcon(Graphics g, RectangleF r, Color color, bool isDownloading, float s)
		{
			float cx = r.X + r.Width * 0.5f;
			float cy = r.Y + r.Height * 0.5f;
			using (Pen pen = new Pen(color, Math.Max(1.35f, 1.45f * s)))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				pen.LineJoin = LineJoin.Round;

				// Upward arrow + base tray line (crisp update/upgrade glyph)
				g.DrawLine(pen, cx, cy + 3.2f * s, cx, cy - 4.2f * s);
				g.DrawLines(pen, new PointF[3]
				{
					new PointF(cx - 3.3f * s, cy - 1.1f * s),
					new PointF(cx, cy - 4.4f * s),
					new PointF(cx + 3.3f * s, cy - 1.1f * s)
				});
				g.DrawLine(pen, cx - 4.2f * s, cy + 5.0f * s, cx + 4.2f * s, cy + 5.0f * s);
			}

			// Bright notification dot on top-right corner
			float dotSz = 3.6f * s;
			Color dotCol = isDownloading ? Color.FromArgb(56, 189, 248) : Color.FromArgb(52, 211, 153);
			g.FillEllipse(GdiCache.GetBrush(dotCol), r.Right - dotSz - 2.6f * s, r.Top + 2.6f * s, dotSz, dotSz);
		}

		public static void DrawPanel(Graphics g, RectangleF panelRect, bool isLight, Color divider, Color textPrimary, Color textSecondary, Color accent, Color accentBright, float scale, int hoverId)
		{
			if (g == null || panelRect.IsEmpty)
			{
				return;
			}
			float s = (scale > 0.1f) ? scale : 1f;
			_btnRecheckRect = RectangleF.Empty;
			_btnDismissRect = RectangleF.Empty;
			_btnPrimaryRect = RectangleF.Empty;
			_btnPageRect = RectangleF.Empty;

			UpdateReleaseInfo info;
			bool checking;
			bool downloading;
			float progress;
			long dlBytes;
			long totBytes;
			double speedBps;
			string statusText;
			bool statusIsError;

			lock (_syncLock)
			{
				info = _availableUpdate;
				checking = _checking;
				downloading = _downloading;
				progress = _downloadProgress;
				dlBytes = _downloadedBytes;
				totBytes = _totalBytes;
				speedBps = _downloadSpeedBps;
				statusText = _statusText;
				statusIsError = _statusIsError;
			}

			float padX = 10f * s;
			float padTop = 8f * s;
			float innerW = panelRect.Width - padX * 2f;
			float x = panelRect.X + padX;
			float y = panelRect.Y + padTop;
			float headerH = 22f * s;

			// Header right buttons: [重试/检查] [暂不更新]
			float dismissW = 56f * s;
			float recheckW = 42f * s;
			float btnGap = 5f * s;
			_btnDismissRect = new RectangleF(x + innerW - dismissW, y, dismissW, headerH);
			_btnRecheckRect = new RectangleF(_btnDismissRect.Left - btnGap - recheckW, y, recheckW, headerH);

			// Header left: emerald dot + title + version badge
			float dotSz = 6.5f * s;
			Color dotCol = downloading ? Color.FromArgb(56, 189, 248) : Color.FromArgb(16, 185, 129);
			g.FillEllipse(GdiCache.GetBrush(dotCol), x + 1f * s, y + (headerH - dotSz) * 0.5f, dotSz, dotSz);

			float titleLeft = x + dotSz + 6f * s;
			Font titleFont = GdiCache.GetFont("Microsoft YaHei UI", 11f * s, FontStyle.Bold);
			string titleText = "发现新版本";
			float titleW = g.MeasureString(titleText, titleFont).Width + 2f * s;
			g.DrawString(titleText, titleFont, GdiCache.GetBrush(textPrimary), new RectangleF(titleLeft, y, titleW, headerH), GdiCache.SfLeftCenter);

			if (info != null)
			{
				float badgeLeft = titleLeft + titleW + 4f * s;
				float badgeMaxW = _btnRecheckRect.Left - badgeLeft - 6f * s;
				if (badgeMaxW > 42f * s)
				{
					Font badgeFont = GdiCache.GetFont("Consolas", 9.6f * s, FontStyle.Bold);
					string verText = info.CurrentVersion + " → " + info.LatestVersion;
					float vw = g.MeasureString(verText, badgeFont).Width + 10f * s;
					if (vw > badgeMaxW)
					{
						verText = info.LatestVersion;
						vw = Math.Min(badgeMaxW, g.MeasureString(verText, badgeFont).Width + 10f * s);
					}
					RectangleF vRect = new RectangleF(badgeLeft, y + 2.5f * s, vw, headerH - 5f * s);
					using (GraphicsPath vp = DesktopTools.CreateRoundedRect(vRect, 5f * s))
					{
						g.FillPath(GdiCache.GetBrush(Color.FromArgb(isLight ? 28 : 48, 16, 185, 129)), vp);
						g.DrawPath(GdiCache.GetPen(Color.FromArgb(145, 16, 185, 129), 1f), vp);
					}
					Color vFg = isLight ? Color.FromArgb(5, 150, 105) : Color.FromArgb(52, 211, 153);
					g.DrawString(verText, badgeFont, GdiCache.GetBrush(vFg), vRect, GdiCache.SfCenter);
				}
			}

			Font hdrBtnFont = GdiCache.GetFont("Microsoft YaHei UI", 9.8f * s, FontStyle.Bold);
			bool hoverRecheck = hoverId == HitRecheck;
			Color rcBg = hoverRecheck
				? (isLight ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(40, 255, 255, 255))
				: (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255));
			using (GraphicsPath p1 = DesktopTools.CreateRoundedRect(_btnRecheckRect, 5.5f * s))
			{
				g.FillPath(GdiCache.GetBrush(rcBg), p1);
				g.DrawPath(GdiCache.GetPen(hoverRecheck ? accentBright : divider, 1f), p1);
			}
			g.DrawString(checking ? "..." : "重检", hdrBtnFont, GdiCache.GetBrush(hoverRecheck ? textPrimary : textSecondary), _btnRecheckRect, GdiCache.SfCenter);

			bool hoverDismiss = hoverId == HitDismiss;
			Color dmBg = hoverDismiss
				? (isLight ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(40, 255, 255, 255))
				: (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255));
			using (GraphicsPath p2 = DesktopTools.CreateRoundedRect(_btnDismissRect, 5.5f * s))
			{
				g.FillPath(GdiCache.GetBrush(dmBg), p2);
				g.DrawPath(GdiCache.GetPen(hoverDismiss ? accentBright : divider, 1f), p2);
			}
			g.DrawString("暂不更新", hdrBtnFont, GdiCache.GetBrush(hoverDismiss ? textPrimary : textSecondary), _btnDismissRect, GdiCache.SfCenter);

			y += headerH + 8f * s;

			// Changelog / Info Card
			float notesH = 88f * s;
			RectangleF notesCard = new RectangleF(x, y, innerW, notesH);
			Color cardBg = isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255);
			using (GraphicsPath np = DesktopTools.CreateRoundedRect(notesCard, 7.5f * s))
			{
				g.FillPath(GdiCache.GetBrush(cardBg), np);
				g.DrawPath(GdiCache.GetPen(divider, 1f), np);
			}

			// Card meta top line: source + date
			Font metaFont = GdiCache.GetFont("Microsoft YaHei UI", 9.3f * s, FontStyle.Bold);
			Color metaCol = isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184);
			string metaLeft = (info != null) ? ("来源：" + info.SourceLabel) : "GitHub 仓库";
			string metaRight = (info != null && !string.IsNullOrEmpty(info.PublishedDate)) ? ("发布：" + info.PublishedDate) : "";
			RectangleF metaRow = new RectangleF(notesCard.X + 8f * s, notesCard.Y + 5f * s, notesCard.Width - 16f * s, 15f * s);
			g.DrawString(metaLeft, metaFont, GdiCache.GetBrush(metaCol), metaRow, GdiCache.SfLeftCenter);
			if (!string.IsNullOrEmpty(metaRight))
			{
				g.DrawString(metaRight, metaFont, GdiCache.GetBrush(metaCol), metaRow, GdiCache.SfRightCenter);
			}

			// Release notes body (multiline clipped nicely)
			string bodyText = (info != null && !string.IsNullOrEmpty(info.ReleaseNotes))
				? info.ReleaseNotes
				: "检测到新版本，点击「立即更新」将自动下载并重启完成升级。";
			Font bodyFont = GdiCache.GetFont("Microsoft YaHei UI", 9.8f * s, FontStyle.Regular);
			RectangleF bodyRect = new RectangleF(notesCard.X + 8f * s, notesCard.Y + 23f * s, notesCard.Width - 16f * s, notesCard.Height - 28f * s);
			using (StringFormat bodySf = new StringFormat())
			{
				bodySf.Trimming = StringTrimming.EllipsisCharacter;
				g.DrawString(bodyText, bodyFont, GdiCache.GetBrush(textSecondary), bodyRect, bodySf);
			}

			y += notesH + 8f * s;

			// Progress bar OR status line
			float statusH = 18f * s;
			if (downloading)
			{
				float barH = 5.5f * s;
				RectangleF barRect = new RectangleF(x, y + 12f * s, innerW, barH);
				using (GraphicsPath bp = DesktopTools.CreateRoundedRect(barRect, barH * 0.5f))
				{
					g.FillPath(GdiCache.GetBrush(isLight ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(34, 255, 255, 255)), bp);
				}
				float fillW = Math.Max(barH, innerW * Math.Max(0f, Math.Min(1f, progress)));
				RectangleF fillRect = new RectangleF(x, y + 12f * s, Math.Min(innerW, fillW), barH);
				using (GraphicsPath fp = DesktopTools.CreateRoundedRect(fillRect, barH * 0.5f))
				using (LinearGradientBrush fb = new LinearGradientBrush(barRect, Color.FromArgb(16, 185, 129), Color.FromArgb(56, 189, 248), LinearGradientMode.Horizontal))
				{
					g.FillPath(fb, fp);
				}

				string leftProg = !string.IsNullOrEmpty(statusText) ? statusText : "正在下载...";
				string rightProg = ((int)Math.Round(progress * 100f)) + "%";
				if (dlBytes > 0L)
				{
					rightProg = FormatBytes(dlBytes) + ((totBytes > 0L) ? (" / " + FormatBytes(totBytes)) : "") + ((speedBps > 1024.0) ? (" · " + FormatBytes((long)speedBps) + "/s") : "");
				}
				Font progFont = GdiCache.GetFont("Microsoft YaHei UI", 9.2f * s, FontStyle.Regular);
				RectangleF progRow = new RectangleF(x, y - 2f * s, innerW, 13f * s);
				g.DrawString(leftProg, progFont, GdiCache.GetBrush(textSecondary), progRow, GdiCache.SfLeftEllipsis);
				g.DrawString(rightProg, progFont, GdiCache.GetBrush(isLight ? Color.FromArgb(5, 150, 105) : Color.FromArgb(52, 211, 153)), progRow, GdiCache.SfRightCenter);
			}
			else
			{
				Font stFont = GdiCache.GetFont("Microsoft YaHei UI", 9.4f * s, FontStyle.Regular);
				Color stCol = statusIsError
					? Color.FromArgb(248, 113, 113)
					: (isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184));
				string stText = !string.IsNullOrEmpty(statusText) ? statusText : "自动下载校验后将无缝替换并重启，保留全部设置";
				g.DrawString(stText, stFont, GdiCache.GetBrush(stCol), new RectangleF(x + 1f * s, y, innerW - 2f * s, statusH), GdiCache.SfLeftEllipsis);
			}

			y += statusH + 6f * s;

			// Action buttons row: [立即更新 / 取消下载] (wide primary) + [打开发布页]
			float actH = 26f * s;
			float pageW = 84f * s;
			float actGap = 6f * s;
			_btnPageRect = new RectangleF(x + innerW - pageW, y, pageW, actH);
			_btnPrimaryRect = new RectangleF(x, y, Math.Max(60f * s, _btnPageRect.Left - actGap - x), actH);

			Font actFont = GdiCache.GetFont("Microsoft YaHei UI", 10.5f * s, FontStyle.Bold);
			bool hoverPrimary = hoverId == HitUpdateNow;
			Color pStart = downloading
				? (hoverPrimary ? Color.FromArgb(248, 113, 113) : Color.FromArgb(239, 68, 68))
				: (hoverPrimary ? Color.FromArgb(52, 211, 153) : Color.FromArgb(16, 185, 129));
			Color pEnd = downloading
				? (hoverPrimary ? Color.FromArgb(251, 146, 60) : Color.FromArgb(220, 38, 38))
				: (hoverPrimary ? Color.FromArgb(56, 189, 248) : Color.FromArgb(14, 165, 233));

			using (GraphicsPath pp = DesktopTools.CreateRoundedRect(_btnPrimaryRect, 6.5f * s))
			using (LinearGradientBrush pb = new LinearGradientBrush(_btnPrimaryRect, pStart, pEnd, LinearGradientMode.Horizontal))
			{
				g.FillPath(pb, pp);
			}
			string primaryText = downloading ? "取消下载" : (statusIsError ? "重试更新" : "立即更新");
			g.DrawString(primaryText, actFont, GdiCache.GetBrush(Color.White), _btnPrimaryRect, GdiCache.SfCenter);

			bool hoverPage = hoverId == HitOpenReleasePage;
			Color pgBg = hoverPage
				? (isLight ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(40, 255, 255, 255))
				: (isLight ? Color.FromArgb(12, 15, 23, 42) : Color.FromArgb(18, 255, 255, 255));
			using (GraphicsPath pgp = DesktopTools.CreateRoundedRect(_btnPageRect, 6.5f * s))
			{
				g.FillPath(GdiCache.GetBrush(pgBg), pgp);
				g.DrawPath(GdiCache.GetPen(hoverPage ? accentBright : divider, 1f), pgp);
			}
			g.DrawString("查看详情", actFont, GdiCache.GetBrush(hoverPage ? textPrimary : textSecondary), _btnPageRect, GdiCache.SfCenter);
		}

		#endregion

		#region Helpers & Cleanup

		private static void EnsureTls()
		{
			try
			{
				ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
			}
			catch
			{
			}
		}

		private static HttpWebRequest CreateRequest(string url, int timeoutMs)
		{
			HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
			req.Method = "GET";
			req.UserAgent = "DesktopFloatingAssistant/" + AboutDialogForm.AppVersion;
			req.Accept = "application/vnd.github+json, */*";
			req.Timeout = timeoutMs;
			req.ReadWriteTimeout = timeoutMs;
			req.Proxy = WebRequest.DefaultWebProxy;
			if (req.Proxy != null)
			{
				req.Proxy.Credentials = CredentialCache.DefaultCredentials;
			}
			return req;
		}

		private static string HttpGetString(string url, int timeoutMs)
		{
			HttpWebRequest req = CreateRequest(url, timeoutMs);
			using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
			using (Stream s = resp.GetResponseStream())
			using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
			{
				return sr.ReadToEnd();
			}
		}

		private static string HttpGetRedirectLocation(string url, int timeoutMs)
		{
			HttpWebRequest req = CreateRequest(url, timeoutMs);
			req.AllowAutoRedirect = false;
			using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
			{
				if (resp.StatusCode == HttpStatusCode.Found || resp.StatusCode == HttpStatusCode.MovedPermanently || resp.StatusCode == HttpStatusCode.RedirectKeepVerb)
				{
					return resp.Headers["Location"];
				}
			}
			return null;
		}

		private static Version ParseVersion(string s)
		{
			if (string.IsNullOrEmpty(s))
			{
				return null;
			}
			Match m = Regex.Match(s, "(\\d+)\\.(\\d+)(?:\\.(\\d+))?(?:\\.(\\d+))?");
			if (!m.Success)
			{
				return null;
			}
			int major = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
			int minor = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
			int build = m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
			int rev = m.Groups[4].Success ? int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) : 0;
			return new Version(major, minor, build, rev);
		}

		private static string FormatTag(string tag)
		{
			if (string.IsNullOrEmpty(tag))
			{
				return "";
			}
			string t = tag.Trim();
			return t.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? ("v" + t.Substring(1)) : ("v" + t);
		}

		private static string GetStr(Dictionary<string, object> dict, string key)
		{
			object v;
			if (dict != null && dict.TryGetValue(key, out v) && v != null)
			{
				return v.ToString();
			}
			return "";
		}

		private static string CleanReleaseNotes(string raw)
		{
			if (string.IsNullOrEmpty(raw))
			{
				return "";
			}
			string s = raw.Replace("\r\n", "\n").Replace("\r", "\n");
			s = Regex.Replace(s, "^#+\\s*", "", RegexOptions.Multiline);
			s = s.Replace("**", "").Replace("`", "");
			string[] lines = s.Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
			StringBuilder sb = new StringBuilder();
			int count = 0;
			for (int i = 0; i < lines.Length && count < 4; i++)
			{
				string ln = lines[i].Trim();
				if (ln.Length == 0) continue;
				if (sb.Length > 0) sb.Append('\n');
				sb.Append(ln);
				count++;
			}
			return sb.ToString();
		}

		private static string FormatIsoDate(string iso)
		{
			if (string.IsNullOrEmpty(iso))
			{
				return "";
			}
			DateTime dt;
			if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out dt))
			{
				return dt.ToLocalTime().ToString("yyyy-MM-dd");
			}
			return "";
		}

		private static string FormatBytes(long bytes)
		{
			if (bytes >= 1048576L)
			{
				return (bytes / 1048576.0).ToString("0.0") + " MB";
			}
			if (bytes >= 1024L)
			{
				return (bytes / 1024.0).ToString("0") + " KB";
			}
			return bytes + " B";
		}

		private static string ShortError(string msg)
		{
			if (string.IsNullOrEmpty(msg))
			{
				return "网络异常";
			}
			string s = msg.Replace("\r", " ").Replace("\n", " ").Trim();
			return (s.Length > 42) ? (s.Substring(0, 42) + "…") : s;
		}

		private static string GetCurrentExePath()
		{
			try
			{
				string loc = Assembly.GetExecutingAssembly().Location;
				if (!string.IsNullOrEmpty(loc) && File.Exists(loc))
				{
					return loc;
				}
			}
			catch
			{
			}
			try
			{
				return Process.GetCurrentProcess().MainModule.FileName;
			}
			catch
			{
				return "";
			}
		}

		private static void SafeDeleteFile(string path)
		{
			try
			{
				if (!string.IsNullOrEmpty(path) && File.Exists(path))
				{
					File.Delete(path);
				}
			}
			catch
			{
			}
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

		public static void DisposeAll()
		{
			_cancelDownloadRequested = true;
			try
			{
				if (_initialDelayTimer != null)
				{
					_initialDelayTimer.Stop();
					_initialDelayTimer.Dispose();
					_initialDelayTimer = null;
				}
			}
			catch
			{
			}
			try
			{
				if (_periodicTimer != null)
				{
					_periodicTimer.Stop();
					_periodicTimer.Dispose();
					_periodicTimer = null;
				}
			}
			catch
			{
			}
		}

		#endregion
	}
}
