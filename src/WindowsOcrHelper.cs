using System;
using System.Collections;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ClashTunWidget
{
	internal static class WindowsOcrHelper
	{
		public static void RecognizeAndShow(Bitmap bmp)
		{
			if (bmp == null)
			{
				return;
			}
			DesktopTools.ShowToast("正在识别屏幕文字...", Color.FromArgb(56, 189, 248));
			Bitmap workBmp = (Bitmap)bmp.Clone();
			ThreadPool.QueueUserWorkItem(delegate
			{
				string resultText = null;
				string err = null;
				try
				{
					resultText = RunWinRtOcr(workBmp);
				}
				catch (Exception ex)
				{
					err = ex.Message;
				}
				finally
				{
					workBmp.Dispose();
				}
				Thread thread = new Thread((ThreadStart)delegate
				{
					using (OcrResultForm ocrResultForm = new OcrResultForm(resultText, err))
					{
						ocrResultForm.ShowDialog();
					}
				});
				thread.SetApartmentState(ApartmentState.STA);
				thread.IsBackground = true;
				thread.Start();
			});
		}

		private static object AwaitWinRt(object winRtOp, Type resultType, MethodInfo asTaskGeneric)
		{
			MethodInfo methodInfo = asTaskGeneric.MakeGenericMethod(resultType);
			Task task = (Task)methodInfo.Invoke(null, new object[1] { winRtOp });
			task.Wait();
			return task.GetType().GetProperty("Result").GetValue(task, null);
		}

		private static bool IsCjk(char c)
		{
			if ((c < '一' || c > '\u9fff') && (c < '㐀' || c > '\u4dbf') && (c < '\u3000' || c > '〿'))
			{
				if (c >= '\uff00')
				{
					return c <= '\uffef';
				}
				return false;
			}
			return true;
		}

		private static string CleanCjkSpaces(string line)
		{
			if (string.IsNullOrEmpty(line))
			{
				return "";
			}
			StringBuilder stringBuilder = new StringBuilder(line.Length);
			for (int i = 0; i < line.Length; i++)
			{
				char c = line[i];
				if (c != ' ' || i <= 0 || i + 1 >= line.Length || !IsCjk(line[i - 1]) || !IsCjk(line[i + 1]))
				{
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString().Trim();
		}

		public static string RunWinRtOcr(Bitmap src)
		{
			Assembly assembly = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
			Type type = assembly.GetType("System.WindowsRuntimeSystemExtensions");
			MethodInfo methodInfo = null;
			MethodInfo[] methods = type.GetMethods();
			foreach (MethodInfo methodInfo2 in methods)
			{
				if (methodInfo2.Name == "AsTask" && methodInfo2.IsGenericMethodDefinition)
				{
					ParameterInfo[] parameters = methodInfo2.GetParameters();
					if (parameters.Length == 1 && parameters[0].ParameterType.Name == "IAsyncOperation`1")
					{
						methodInfo = methodInfo2;
						break;
					}
				}
			}
			if (methodInfo == null)
			{
				throw new Exception("当前系统不支持 Windows WinRT OCR 接口。");
			}
			Type type2 = Type.GetType("Windows.Storage.StorageFile, Windows.Storage, ContentType=WindowsRuntime");
			Type type3 = Type.GetType("Windows.Storage.FileAccessMode, Windows.Storage, ContentType=WindowsRuntime");
			Type type4 = Type.GetType("Windows.Storage.Streams.IRandomAccessStream, Windows.Storage.Streams, ContentType=WindowsRuntime");
			Type type5 = Type.GetType("Windows.Graphics.Imaging.BitmapDecoder, Windows.Graphics.Imaging, ContentType=WindowsRuntime");
			Type type6 = Type.GetType("Windows.Graphics.Imaging.SoftwareBitmap, Windows.Graphics.Imaging, ContentType=WindowsRuntime");
			Type type7 = Type.GetType("Windows.Media.Ocr.OcrEngine, Windows.Media.Ocr, ContentType=WindowsRuntime");
			Type type8 = Type.GetType("Windows.Media.Ocr.OcrResult, Windows.Media.Ocr, ContentType=WindowsRuntime");
			if (type7 == null)
			{
				throw new Exception("未找到系统离线 OCR 组件。");
			}
			int num = ((src.Width >= 700 || src.Height >= 700) ? 1 : 2);
			int num2 = 16;
			string text = Path.Combine(Path.GetTempPath(), "ctw_ocr_" + Guid.NewGuid().ToString("N") + ".png");
			try
			{
				using (Bitmap bitmap = new Bitmap(src.Width * num + num2 * 2, src.Height * num + num2 * 2, PixelFormat.Format32bppArgb))
				{
					using (Graphics graphics = Graphics.FromImage(bitmap))
					{
						graphics.Clear(Color.White);
						graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
						graphics.DrawImage(src, num2, num2, src.Width * num, src.Height * num);
					}
					bitmap.Save(text, ImageFormat.Png);
				}
				object obj = AwaitWinRt(type2.GetMethod("GetFileFromPathAsync").Invoke(null, new object[1] { text }), type2, methodInfo);
				object obj2 = AwaitWinRt(type2.GetMethod("OpenAsync", new Type[1] { type3 }).Invoke(obj, new object[1] { Enum.ToObject(type3, 0) }), type4, methodInfo);
				try
				{
					object obj3 = AwaitWinRt(type5.GetMethod("CreateAsync", new Type[1] { type4 }).Invoke(null, new object[1] { obj2 }), type5, methodInfo);
					object obj4 = AwaitWinRt(type5.GetMethod("GetSoftwareBitmapAsync", Type.EmptyTypes).Invoke(obj3, null), type6, methodInfo);
					object obj5 = type7.GetMethod("TryCreateFromUserProfileLanguages").Invoke(null, null);
					if (obj5 == null)
					{
						throw new Exception("系统未安装可用的 OCR 语言包。");
					}
					object obj6 = AwaitWinRt(type7.GetMethod("RecognizeAsync").Invoke(obj5, new object[1] { obj4 }), type8, methodInfo);
					IEnumerable enumerable = (IEnumerable)type8.GetProperty("Lines").GetValue(obj6, null);
					StringBuilder stringBuilder = new StringBuilder();
					foreach (object item in enumerable)
					{
						string line = (string)item.GetType().GetProperty("Text").GetValue(item, null);
						string text2 = CleanCjkSpaces(line);
						if (text2.Length > 0)
						{
							if (stringBuilder.Length > 0)
							{
								stringBuilder.AppendLine();
							}
							stringBuilder.Append(text2);
						}
					}
					return stringBuilder.ToString();
				}
				finally
				{
					IDisposable disposable = obj2 as IDisposable;
					if (disposable != null)
					{
						disposable.Dispose();
					}
				}
			}
			finally
			{
				try
				{
					File.Delete(text);
				}
				catch
				{
				}
			}
		}
	}
}
