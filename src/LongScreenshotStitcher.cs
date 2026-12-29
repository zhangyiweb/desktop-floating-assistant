using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ClashTunWidget
{
	internal sealed class LongScreenshotStitcher : IDisposable
	{
		private Bitmap _stitched;

		private Bitmap _lastFrame;

		private int[] _lastPixels;

		private int _frameCount;

		public Bitmap CurrentImage
		{
			get
			{
				return _stitched;
			}
		}

		public int FrameCount
		{
			get
			{
				return _frameCount;
			}
		}

		public int TotalHeight
		{
			get
			{
				if (_stitched == null)
				{
					return 0;
				}
				return _stitched.Height;
			}
		}

		public LongScreenshotStitcher(Bitmap firstFrame)
		{
			_stitched = (Bitmap)firstFrame.Clone();
			_lastFrame = (Bitmap)firstFrame.Clone();
			_lastPixels = LockToIntArray(_lastFrame);
			_frameCount = 1;
		}

		private static int[] LockToIntArray(Bitmap bmp)
		{
			int width = bmp.Width;
			int height = bmp.Height;
			int[] array = new int[width * height];
			BitmapData bitmapData = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			try
			{
				Marshal.Copy(bitmapData.Scan0, array, 0, array.Length);
				return array;
			}
			finally
			{
				bmp.UnlockBits(bitmapData);
			}
		}

		public bool TryAppend(Bitmap nextFrame)
		{
			if (nextFrame == null || _stitched == null)
			{
				return false;
			}
			int width = nextFrame.Width;
			int height = nextFrame.Height;
			if (width != _lastFrame.Width || height != _lastFrame.Height)
			{
				return false;
			}
			if (_stitched.Height >= 18000)
			{
				return false;
			}
			int[] array = LockToIntArray(nextFrame);
			int num = Math.Min(width / 8, 12);
			int num2 = Math.Max(num + 16, width - Math.Max(26, width / 8));
			int num3 = Math.Max(2, (num2 - num) / 36);
			long num4 = 0L;
			int num5 = 0;
			for (int i = height / 6; i < height - height / 6; i += Math.Max(3, height / 24))
			{
				int num6 = i * width;
				for (int j = num; j < num2; j += num3)
				{
					int num7 = _lastPixels[num6 + j];
					int num8 = array[num6 + j];
					num4 += Math.Abs(((num7 >> 16) & 0xFF) - ((num8 >> 16) & 0xFF)) + Math.Abs(((num7 >> 8) & 0xFF) - ((num8 >> 8) & 0xFF)) + Math.Abs((num7 & 0xFF) - (num8 & 0xFF));
					num5++;
				}
			}
			if (num5 == 0 || (double)num4 / (double)(num5 * 3) < 1.1)
			{
				return false;
			}
			int num9 = Math.Min(36, Math.Max(14, height / 6));
			int[] array2 = new int[3]
			{
				height - num9 - 12,
				height - num9 - Math.Max(48, height / 5),
				height / 2
			};
			int num10 = -1;
			double num11 = 9999.0;
			for (int k = 0; k < array2.Length; k++)
			{
				int num12 = array2[k];
				if (num12 < 16 || num12 + num9 >= height)
				{
					continue;
				}
				int num13 = 255;
				int num14 = 0;
				for (int l = 0; l < num9; l += 3)
				{
					int num15 = (num12 + l) * width;
					for (int m = num; m < num2; m += num3)
					{
						int num16 = (_lastPixels[num15 + m] >> 8) & 0xFF;
						if (num16 < num13)
						{
							num13 = num16;
						}
						if (num16 > num14)
						{
							num14 = num16;
						}
					}
				}
				if (num14 - num13 < 14 && k < array2.Length - 1)
				{
					continue;
				}
				for (int n = 0; n < num12 - 8; n++)
				{
					long num17 = 0L;
					int num18 = 0;
					for (int num19 = 0; num19 < num9; num19 += 2)
					{
						int num20 = (num12 + num19) * width;
						int num21 = (n + num19) * width;
						for (int num22 = num; num22 < num2; num22 += num3)
						{
							int num23 = _lastPixels[num20 + num22];
							int num24 = array[num21 + num22];
							num17 += Math.Abs(((num23 >> 16) & 0xFF) - ((num24 >> 16) & 0xFF)) + Math.Abs(((num23 >> 8) & 0xFF) - ((num24 >> 8) & 0xFF)) + Math.Abs((num23 & 0xFF) - (num24 & 0xFF));
							num18++;
						}
						if (num18 > 0 && (double)num17 / (double)(num18 * 3) > num11)
						{
							break;
						}
					}
					double num25 = (double)num17 / (double)(num18 * 3);
					if (num25 < num11)
					{
						num11 = num25;
						num10 = num12 - n;
					}
				}
				if (num11 < 6.5)
				{
					break;
				}
			}
			if (num10 <= 8 || num10 >= height - 10 || num11 > 18.0)
			{
				return false;
			}
			int height2 = _stitched.Height + num10;
			Bitmap bitmap = new Bitmap(width, height2, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.DrawImageUnscaled(_stitched, 0, 0);
				graphics.DrawImage(nextFrame, new Rectangle(0, _stitched.Height, width, num10), new Rectangle(0, height - num10, width, num10), GraphicsUnit.Pixel);
			}
			_stitched.Dispose();
			_stitched = bitmap;
			_lastFrame.Dispose();
			_lastFrame = (Bitmap)nextFrame.Clone();
			_lastPixels = array;
			_frameCount++;
			return true;
		}

		public void Dispose()
		{
			if (_stitched != null)
			{
				_stitched.Dispose();
				_stitched = null;
			}
			if (_lastFrame != null)
			{
				_lastFrame.Dispose();
				_lastFrame = null;
			}
		}
	}
}
