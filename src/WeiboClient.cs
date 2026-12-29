using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace ClashTunWidget
{
	internal static class WeiboClient
	{
		private static readonly JavaScriptSerializer _json = new JavaScriptSerializer
		{
			MaxJsonLength = 4194304
		};

		public static List<WeiboHotItem> FetchHotSearch(out string errorMsg)
		{
			errorMsg = null;
			List<WeiboHotItem> list = new List<WeiboHotItem>();
			try
			{
				ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
			}
			catch
			{
			}
			try
			{
				HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create("https://weibo.com/ajax/side/hotSearch");
				httpWebRequest.Method = "GET";
				httpWebRequest.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";
				httpWebRequest.Referer = "https://weibo.com/";
				httpWebRequest.Accept = "application/json, text/plain, */*";
				httpWebRequest.Timeout = 7000;
				httpWebRequest.ReadWriteTimeout = 7000;
				httpWebRequest.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
				using (HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse())
				{
					using (Stream stream = httpWebResponse.GetResponseStream())
					{
						using (StreamReader streamReader = new StreamReader(stream, Encoding.UTF8))
						{
							string input = streamReader.ReadToEnd();
							Dictionary<string, object> dictionary = _json.Deserialize<Dictionary<string, object>>(input);
							if (dictionary == null || !dictionary.ContainsKey("data") || !(dictionary["data"] is Dictionary<string, object>))
							{
								errorMsg = "数据解析失败";
								return list;
							}
							Dictionary<string, object> dictionary2 = (Dictionary<string, object>)dictionary["data"];
							if (!dictionary2.ContainsKey("realtime") || !(dictionary2["realtime"] is IEnumerable))
							{
								errorMsg = "暂无热搜数据";
								return list;
							}
							int num = 1;
							foreach (object item in (IEnumerable)dictionary2["realtime"])
							{
								Dictionary<string, object> dictionary3 = item as Dictionary<string, object>;
								if (dictionary3 == null)
								{
									continue;
								}
								if (dictionary3.ContainsKey("is_ad") && dictionary3["is_ad"] != null)
								{
									try
									{
										if (Convert.ToInt32(dictionary3["is_ad"]) != 0)
										{
											continue;
										}
									}
									catch
									{
									}
								}
								if (dictionary3.ContainsKey("ad_info") && dictionary3["ad_info"] != null)
								{
									continue;
								}
								string text = ((dictionary3.ContainsKey("word") && dictionary3["word"] != null) ? dictionary3["word"].ToString().Trim() : "");
								if (string.IsNullOrEmpty(text) && dictionary3.ContainsKey("note") && dictionary3["note"] != null)
								{
									text = dictionary3["note"].ToString().Trim();
								}
								if (string.IsNullOrEmpty(text))
								{
									continue;
								}
								long hotNum = 0L;
								if (dictionary3.ContainsKey("num") && dictionary3["num"] != null)
								{
									try
									{
										hotNum = Convert.ToInt64(dictionary3["num"]);
									}
									catch
									{
									}
								}
								string label = "";
								if (dictionary3.ContainsKey("label_name") && dictionary3["label_name"] != null)
								{
									label = dictionary3["label_name"].ToString().Trim();
								}
								string text2 = Uri.EscapeDataString("#" + text + "#");
								list.Add(new WeiboHotItem
								{
									Rank = num++,
									Word = text,
									HotNum = hotNum,
									Label = label,
									Url = "https://s.weibo.com/weibo?q=" + text2
								});
								if (list.Count >= 50)
								{
									break;
								}
							}
						}
					}
				}
			}
			catch (Exception ex)
			{
				errorMsg = "获取失败：" + ex.Message;
			}
			return list;
		}
	}
}
