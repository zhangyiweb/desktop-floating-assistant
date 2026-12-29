using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ClashTunWidget
{
	internal sealed class ParticleTextEngine
	{
		private struct TextDot
		{
			public float StartX;

			public float StartY;

			public float TargetX;

			public float TargetY;

			public float NormX;

			public float SwirlAmp;

			public float SwirlSign;

			public float Delay;

			public float ConvergeDur;

			public float Radius;

			public float Phase;

			public float DriftFreq;

			public float DissolveVx;

			public float DissolveVy;

			public byte R;

			public byte G;

			public byte B;

			public byte IsStar;

			public byte IsAura;
		}

		private readonly TextDot[] _dots;

		private readonly float _cx;

		private readonly float _cy;

		private readonly int _theme;

		public ParticleTextEngine(string text, int w, int h, float cx, float cy, float fontSizePx, int theme)
		{
			_cx = cx;
			_cy = cy;
			_theme = theme;
			Random random = new Random(Environment.TickCount ^ (theme * 7919));
			string familyName = PickCalligraphyFont();
			string[] array = text.Split('\n');
			int num = 1;
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].Length > num)
				{
					num = array[i].Length;
				}
			}
			int num2 = Math.Max(1, array.Length);
			int length = text.Replace("\n", "").Length;
			int num3 = (int)Math.Ceiling(fontSizePx * ((float)num + 1.6f));
			int num4 = (int)Math.Ceiling(fontSizePx * (1.38f * (float)num2 + 0.55f));
			if (num3 > w)
			{
				num3 = w;
			}
			if (num4 > h)
			{
				num4 = h;
			}
			List<TextDot> list = new List<TextDot>(2800);
			using (Bitmap bitmap = new Bitmap(num3, num4, PixelFormat.Format32bppArgb))
			{
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.Clear(Color.Transparent);
					graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
					using (Font font = new Font(familyName, fontSizePx, FontStyle.Regular, GraphicsUnit.Pixel))
					{
						using (StringFormat stringFormat = new StringFormat())
						{
							using (SolidBrush brush = new SolidBrush(Color.White))
							{
								stringFormat.Alignment = StringAlignment.Center;
								stringFormat.LineAlignment = StringAlignment.Center;
								graphics.DrawString(text, font, brush, new RectangleF(0f, 0f, num3, num4), stringFormat);
							}
						}
					}
				}
				BitmapData bitmapData = bitmap.LockBits(new Rectangle(0, 0, num3, num4), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
				int[] array2 = new int[num3 * num4];
				try
				{
					Marshal.Copy(bitmapData.Scan0, array2, 0, array2.Length);
				}
				finally
				{
					bitmap.UnlockBits(bitmapData);
				}
				int num5 = num3;
				int num6 = 0;
				for (int j = 0; j < num4; j += 2)
				{
					int num7 = j * num3;
					for (int k = 0; k < num3; k += 2)
					{
						if (((array2[num7 + k] >> 24) & 0xFF) > 90)
						{
							if (k < num5)
							{
								num5 = k;
							}
							if (k > num6)
							{
								num6 = k;
							}
						}
					}
				}
				if (num6 <= num5)
				{
					num5 = 0;
					num6 = num3;
				}
				int num8 = ((length < 10) ? ((h < 1200) ? ((length >= 6) ? 4 : 3) : ((length >= 6) ? 5 : 4)) : ((h >= 1200) ? 4 : 3));
				float num9 = cx - (float)num3 * 0.5f;
				float num10 = cy - (float)num4 * 0.5f;
				byte[,] themePalette = GetThemePalette(theme);
				int length2 = themePalette.GetLength(0);
				double num11 = ((length >= 10) ? 0.68 : ((length >= 6) ? 0.52 : 0.62));
				for (int l = num8; l < num4 - num8; l += num8)
				{
					int num12 = l * num3;
					for (int m = num8; m < num3 - num8; m += num8)
					{
						int num13 = (array2[num12 + m] >> 24) & 0xFF;
						if (num13 < 85)
						{
							continue;
						}
						bool flag = ((array2[(l - num8) * num3 + m] >> 24) & 0xFF) < 85 || ((array2[(l + num8) * num3 + m] >> 24) & 0xFF) < 85 || ((array2[num12 + m - num8] >> 24) & 0xFF) < 85 || ((array2[num12 + m + num8] >> 24) & 0xFF) < 85;
						if (flag || !(random.NextDouble() > num11))
						{
							float normX = (float)(m - num5) / (float)Math.Max(1, num6 - num5);
							float num14 = (flag ? 1.15f : 1.95f);
							float num15 = num9 + (float)m + (float)(random.NextDouble() * 2.0 - 1.0) * num14;
							float num16 = num10 + (float)l + (float)(random.NextDouble() * 2.0 - 1.0) * num14;
							TextDot item = MakeDot(num15, num16, normX, flag, false, w, h, themePalette, length2, random);
							list.Add(item);
							if (flag && random.NextDouble() < 0.16)
							{
								double num17 = random.NextDouble() * Math.PI * 2.0;
								float num18 = 7f + (float)random.NextDouble() * 22f;
								TextDot item2 = MakeDot(num15 + (float)Math.Cos(num17) * num18, num16 + (float)Math.Sin(num17) * num18, normX, false, true, w, h, themePalette, length2, random);
								list.Add(item2);
							}
						}
					}
				}
			}
			_dots = list.ToArray();
		}

		private TextDot MakeDot(float tx, float ty, float normX, bool isEdge, bool isAura, int w, int h, byte[,] pal, int palLen, Random rng)
		{
			TextDot result = default(TextDot);
			result.TargetX = tx;
			result.TargetY = ty;
			result.NormX = normX;
			result.IsAura = (byte)(isAura ? 1u : 0u);
			result.IsStar = (byte)((!isAura && isEdge && rng.NextDouble() < 0.085) ? 1u : 0u);
			result.Phase = (float)(rng.NextDouble() * 6.283);
			result.DriftFreq = 2f + (float)rng.NextDouble() * 2.4f;
			result.SwirlSign = ((rng.Next(2) == 0) ? 1f : (-1f));
			if (isAura)
			{
				result.Radius = 1.8f + (float)rng.NextDouble() * 1.5f;
			}
			else if (result.IsStar == 1)
			{
				result.Radius = 3.6f + (float)rng.NextDouble() * 1.4f;
			}
			else if (isEdge)
			{
				result.Radius = 2.6f + (float)rng.NextDouble() * 1.3f;
			}
			else
			{
				result.Radius = 2.2f + (float)rng.NextDouble() * 1.2f;
			}
			int num = rng.Next(palLen);
			result.R = pal[num, 0];
			result.G = pal[num, 1];
			result.B = pal[num, 2];
			if (_theme == 0)
			{
				double num2 = rng.NextDouble() * Math.PI * 2.0;
				double num3 = 18.0 + rng.NextDouble() * 210.0;
				result.StartX = _cx + (float)(Math.Cos(num2) * num3);
				result.StartY = _cy + (float)(Math.Sin(num2) * num3);
				result.SwirlAmp = 36f + (float)rng.NextDouble() * 88f;
				result.Delay = normX * 0.36f + (float)rng.NextDouble() * 0.24f;
				result.ConvergeDur = 0.85f + (float)rng.NextDouble() * 0.35f;
				result.DissolveVx = (tx - _cx) * 0.45f + (float)(rng.NextDouble() - 0.5) * 90f;
				result.DissolveVy = -85f - (float)rng.NextDouble() * 145f;
			}
			else if (_theme == 1)
			{
				result.StartX = tx - 260f - (float)rng.NextDouble() * 380f;
				result.StartY = ty - 220f - (float)rng.NextDouble() * 260f;
				result.SwirlAmp = 52f + (float)rng.NextDouble() * 110f;
				result.Delay = normX * 0.52f + (float)rng.NextDouble() * 0.28f;
				result.ConvergeDur = 1.05f + (float)rng.NextDouble() * 0.4f;
				result.DissolveVx = 160f + (float)rng.NextDouble() * 180f;
				result.DissolveVy = 35f + (float)rng.NextDouble() * 110f;
			}
			else if (_theme == 2)
			{
				result.StartX = tx - 320f - (float)rng.NextDouble() * 360f;
				result.StartY = ty - 160f + (float)(rng.NextDouble() - 0.5) * 320f;
				result.SwirlAmp = 65f + (float)rng.NextDouble() * 125f;
				result.Delay = normX * 0.55f + (float)rng.NextDouble() * 0.28f;
				result.ConvergeDur = 1.05f + (float)rng.NextDouble() * 0.42f;
				result.DissolveVx = 190f + (float)rng.NextDouble() * 190f;
				result.DissolveVy = -45f + (float)rng.NextDouble() * 135f;
			}
			else if (_theme == 6)
			{
				result.StartX = tx - 180f + (float)(rng.NextDouble() - 0.5) * 260f;
				result.StartY = ty - 260f - (float)rng.NextDouble() * 240f;
				result.SwirlAmp = 45f + (float)rng.NextDouble() * 90f;
				result.Delay = normX * 0.6f + (float)rng.NextDouble() * 0.25f;
				result.ConvergeDur = 1.05f + (float)rng.NextDouble() * 0.38f;
				result.DissolveVx = 90f + (float)(rng.NextDouble() - 0.5) * 140f;
				result.DissolveVy = -140f - (float)rng.NextDouble() * 160f;
			}
			else if (_theme == 7)
			{
				result.StartX = tx + (float)(rng.NextDouble() - 0.5) * 300f;
				result.StartY = Math.Min((float)h + 80f, ty + 200f + (float)rng.NextDouble() * 280f);
				result.SwirlAmp = 55f + (float)rng.NextDouble() * 105f;
				result.Delay = normX * 0.55f + (float)rng.NextDouble() * 0.28f;
				result.ConvergeDur = 1.05f + (float)rng.NextDouble() * 0.4f;
				result.DissolveVx = (float)(rng.NextDouble() - 0.5) * 130f;
				result.DissolveVy = -130f - (float)rng.NextDouble() * 170f;
			}
			else if (_theme == 8)
			{
				result.StartX = tx - 340f - (float)rng.NextDouble() * 340f;
				result.StartY = ty + 140f + (float)(rng.NextDouble() - 0.5) * 240f;
				result.SwirlAmp = 50f + (float)rng.NextDouble() * 95f;
				result.Delay = normX * 0.58f + (float)rng.NextDouble() * 0.26f;
				result.ConvergeDur = 1.05f + (float)rng.NextDouble() * 0.38f;
				result.DissolveVx = 220f + (float)rng.NextDouble() * 200f;
				result.DissolveVy = -110f - (float)rng.NextDouble() * 140f;
			}
			else if (_theme == 9)
			{
				result.StartX = tx + (float)(rng.NextDouble() - 0.5) * 280f;
				result.StartY = Math.Min((float)h + 90f, ty + 240f + (float)rng.NextDouble() * 300f);
				result.SwirlAmp = 42f + (float)rng.NextDouble() * 82f;
				result.Delay = normX * 0.52f + (float)rng.NextDouble() * 0.28f;
				result.ConvergeDur = 0.98f + (float)rng.NextDouble() * 0.38f;
				result.DissolveVx = (float)(rng.NextDouble() - 0.5) * 110f;
				result.DissolveVy = -165f - (float)rng.NextDouble() * 175f;
			}
			else
			{
				result.StartX = tx + (float)(rng.NextDouble() - 0.5) * 360f;
				result.StartY = Math.Min((float)h + 80f, ty + 240f + (float)rng.NextDouble() * 300f);
				result.SwirlAmp = 48f + (float)rng.NextDouble() * 98f;
				result.Delay = normX * 0.48f + (float)rng.NextDouble() * 0.28f;
				result.ConvergeDur = 1f + (float)rng.NextDouble() * 0.38f;
				result.DissolveVx = (float)(rng.NextDouble() - 0.5) * 140f;
				result.DissolveVy = -140f - (float)rng.NextDouble() * 180f;
			}
			return result;
		}

		private static string PickCalligraphyFont()
		{
			string[] array = new string[10] { "华文行楷", "STXingkai", "华文楷体", "STKaiti", "楷体", "KaiTi", "华文隶书", "STLiti", "华文宋体", "STSong" };
			try
			{
				using (InstalledFontCollection installedFontCollection = new InstalledFontCollection())
				{
					for (int i = 0; i < array.Length; i++)
					{
						for (int j = 0; j < installedFontCollection.Families.Length; j++)
						{
							string name = installedFontCollection.Families[j].Name;
							string a = "";
							try
							{
								a = installedFontCollection.Families[j].GetName(1033);
							}
							catch
							{
							}
							if (string.Equals(name, array[i], StringComparison.OrdinalIgnoreCase) || string.Equals(a, array[i], StringComparison.OrdinalIgnoreCase))
							{
								return name;
							}
						}
					}
				}
			}
			catch
			{
			}
			return "Microsoft YaHei UI";
		}

		private static byte[,] GetThemePalette(int theme)
		{
			switch (theme)
			{
			case 1:
				return new byte[4, 3]
				{
					{ 246, 253, 255 },
					{ 154, 228, 255 },
					{ 102, 196, 255 },
					{ 214, 240, 255 }
				};
			case 2:
				return new byte[4, 3]
				{
					{ 255, 174, 212 },
					{ 255, 118, 180 },
					{ 255, 240, 248 },
					{ 255, 206, 204 }
				};
			case 3:
				return new byte[4, 3]
				{
					{ 255, 92, 156 },
					{ 255, 154, 204 },
					{ 255, 218, 128 },
					{ 236, 134, 255 }
				};
			case 4:
				return new byte[4, 3]
				{
					{ 255, 224, 124 },
					{ 128, 226, 255 },
					{ 255, 250, 232 },
					{ 255, 186, 98 }
				};
			case 5:
				return new byte[4, 3]
				{
					{ 56, 212, 255 },
					{ 255, 218, 96 },
					{ 84, 242, 178 },
					{ 196, 136, 255 }
				};
			case 6:
				return new byte[4, 3]
				{
					{ 72, 248, 194 },
					{ 78, 226, 255 },
					{ 236, 255, 250 },
					{ 176, 152, 255 }
				};
			case 7:
				return new byte[4, 3]
				{
					{ 255, 240, 128 },
					{ 255, 208, 88 },
					{ 184, 248, 126 },
					{ 255, 252, 224 }
				};
			case 8:
				return new byte[4, 3]
				{
					{ 255, 250, 232 },
					{ 255, 224, 146 },
					{ 164, 226, 255 },
					{ 255, 212, 176 }
				};
			case 9:
				return new byte[4, 3]
				{
					{ 128, 236, 255 },
					{ 206, 168, 255 },
					{ 255, 186, 218 },
					{ 134, 248, 218 }
				};
			default:
				return new byte[4, 3]
				{
					{ 255, 224, 132 },
					{ 255, 126, 192 },
					{ 255, 248, 236 },
					{ 255, 176, 214 }
				};
			}
		}

		public void Render(int[] pixels, int w, int h, float elapsed, float startAt, float dissolveAt, float totalDur)
		{
			float num = elapsed - startAt;
			if (num <= 0f)
			{
				return;
			}
			float num2 = ((elapsed > totalDur - 0.55f) ? Math.Max(0f, (totalDur - elapsed) / 0.55f) : 1f);
			if (num2 <= 0.01f)
			{
				return;
			}
			float num3 = num * 0.56f % 1.45f - 0.22f;
			float num4 = 1f + 0.018f * (float)Math.Sin(num * 3f);
			for (int i = 0; i < _dots.Length; i++)
			{
				TextDot textDot = _dots[i];
				float num5 = num - textDot.Delay;
				if (num5 <= 0f)
				{
					continue;
				}
				float num6 = num5 / textDot.ConvergeDur;
				if (num6 > 1f)
				{
					num6 = 1f;
				}
				float num7 = 1f - num6;
				float num8 = 1f - num7 * num7 * num7;
				float num9 = textDot.TargetX - textDot.StartX;
				float num10 = textDot.TargetY - textDot.StartY;
				float num11 = (float)Math.Sqrt(num9 * num9 + num10 * num10);
				float num12 = ((num11 > 1f) ? ((0f - num10) / num11) : 0f);
				float num13 = ((num11 > 1f) ? (num9 / num11) : 1f);
				float num14 = (float)Math.Sin((double)num6 * Math.PI) * textDot.SwirlAmp * textDot.SwirlSign;
				float num15 = textDot.StartX + num9 * num8 + num12 * num14;
				float num16 = textDot.StartY + num10 * num8 + num13 * num14;
				float num17 = num8 * num8;
				if (num17 > 0.25f)
				{
					float num18 = _cx + (textDot.TargetX - _cx) * num4 - textDot.TargetX;
					float num19 = _cy + (textDot.TargetY - _cy) * num4 - textDot.TargetY;
					float num20 = ((textDot.IsAura == 1) ? 4.8f : 1.75f);
					num15 += (num18 + (float)Math.Cos(num * textDot.DriftFreq + textDot.Phase) * num20) * num17;
					num16 += (num19 + (float)Math.Sin(num * (textDot.DriftFreq * 1.13f) + textDot.Phase * 1.4f) * num20) * num17;
				}
				float num21 = Math.Min(1f, num5 / 0.28f) * num2;
				float num22 = (elapsed - (dissolveAt + textDot.NormX * 0.42f)) / 1.15f;
				if (num22 > 0f)
				{
					if (num22 >= 1f)
					{
						continue;
					}
					float num23 = num22 * num22;
					num15 += textDot.DissolveVx * num23 + (float)Math.Sin(num22 * 6.5f + textDot.Phase) * 26f * num22;
					num16 += textDot.DissolveVy * num23;
					num21 *= (1f - num22) * (1f - num22 * 0.5f);
				}
				if (textDot.IsAura == 1)
				{
					num21 *= 0.42f;
				}
				if (!(num21 < 0.025f))
				{
					float num24 = 0.74f + 0.26f * (float)Math.Sin(num * 9.5f + textDot.Phase * 3.1f);
					float num25 = Math.Abs(textDot.NormX - num3);
					float num26 = ((num6 >= 0.85f && num25 < 0.14f) ? (1f - num25 / 0.14f) : 0f);
					num26 *= num26;
					float num27 = num21 * num24 * (0.86f + 0.44f * num26);
					byte cr = (byte)Math.Min(255, (int)((float)(int)textDot.R + (float)(255 - textDot.R) * num26 * 0.7f));
					byte cg = (byte)Math.Min(255, (int)((float)(int)textDot.G + (float)(255 - textDot.G) * num26 * 0.7f));
					byte cb = (byte)Math.Min(255, (int)((float)(int)textDot.B + (float)(255 - textDot.B) * num26 * 0.7f));
					if (num6 < 0.94f)
					{
						float num28 = Math.Max(0f, num6 - 0.07f);
						float num29 = 1f - num28;
						float num30 = 1f - num29 * num29 * num29;
						float num31 = (float)Math.Sin((double)num28 * Math.PI) * textDot.SwirlAmp * textDot.SwirlSign;
						float num32 = textDot.StartX + num9 * num30 + num12 * num31;
						float num33 = textDot.StartY + num10 * num30 + num13 * num31;
						AddGlowDot(pixels, w, h, (num15 + num32) * 0.5f, (num16 + num33) * 0.5f, textDot.Radius * 1.25f, cr, cg, cb, num27 * 0.5f);
						AddGlowDot(pixels, w, h, num32, num33, textDot.Radius * 0.92f, cr, cg, cb, num27 * 0.28f);
					}
					float radius = textDot.Radius * (1.48f + 0.4f * num26);
					AddGlowDot(pixels, w, h, num15, num16, radius, cr, cg, cb, Math.Min(1f, num27));
					if (textDot.IsStar == 1 && (num26 > 0.1f || Math.Sin(num * 5.2f + textDot.Phase * 4f) > 0.65))
					{
						float armLen = 9f + 11f * num26;
						AddStarFlare(pixels, w, h, num15, num16, armLen, cr, cg, cb, Math.Min(1f, num21 * (0.55f + 0.45f * num26)));
					}
				}
			}
		}

		public static void AddGlowDot(int[] pix, int w, int h, float fx, float fy, float radius, byte cr, byte cg, byte cb, float intensity)
		{
			int num = (int)Math.Ceiling(radius);
			int num2 = (int)fx;
			int num3 = (int)fy;
			int num4 = num2 - num;
			if (num4 < 0)
			{
				num4 = 0;
			}
			int num5 = num3 - num;
			if (num5 < 0)
			{
				num5 = 0;
			}
			int num6 = num2 + num;
			if (num6 >= w)
			{
				num6 = w - 1;
			}
			int num7 = num3 + num;
			if (num7 >= h)
			{
				num7 = h - 1;
			}
			if (num4 > num6 || num5 > num7)
			{
				return;
			}
			float num8 = 1f / (radius * radius);
			for (int i = num5; i <= num7; i++)
			{
				float num9 = (float)i - fy;
				float num10 = num9 * num9;
				int num11 = i * w;
				for (int j = num4; j <= num6; j++)
				{
					float num12 = (float)j - fx;
					float num13 = (num12 * num12 + num10) * num8;
					if (!(num13 >= 1f))
					{
						float num14 = 1f - num13;
						float num15 = num14 * num14 * intensity;
						float num16 = ((num13 < 0.2f) ? ((0.2f - num13) * 3f * intensity) : 0f);
						int num17 = (int)(num15 * 235f + num16 * 145f);
						int num18 = (int)((float)(int)cr * num15 + 255f * num16);
						int num19 = (int)((float)(int)cg * num15 + 248f * num16);
						int num20 = (int)((float)(int)cb * num15 + 240f * num16);
						int num21 = num11 + j;
						int num22 = pix[num21];
						int num23 = ((num22 >> 24) & 0xFF) + num17;
						if (num23 > 255)
						{
							num23 = 255;
						}
						int num24 = ((num22 >> 16) & 0xFF) + num18;
						if (num24 > num23)
						{
							num24 = num23;
						}
						int num25 = ((num22 >> 8) & 0xFF) + num19;
						if (num25 > num23)
						{
							num25 = num23;
						}
						int num26 = (num22 & 0xFF) + num20;
						if (num26 > num23)
						{
							num26 = num23;
						}
						pix[num21] = (num23 << 24) | (num24 << 16) | (num25 << 8) | num26;
					}
				}
			}
		}

		public static void AddStarFlare(int[] pix, int w, int h, float fx, float fy, float armLen, byte cr, byte cg, byte cb, float intensity)
		{
			int num = (int)fx;
			int num2 = (int)fy;
			int num3 = (int)Math.Ceiling(armLen);
			if (num < 0 || num >= w || num2 < 0 || num2 >= h)
			{
				return;
			}
			for (int i = -num3; i <= num3; i++)
			{
				float num4 = 1f - (float)Math.Abs(i) / (armLen + 0.5f);
				if (num4 <= 0f)
				{
					continue;
				}
				float num5 = num4 * num4 * intensity * 0.85f;
				int num6 = (int)(num5 * 220f);
				int num7 = (int)(((float)(int)cr * 0.5f + 127f) * num5);
				int num8 = (int)(((float)(int)cg * 0.5f + 127f) * num5);
				int num9 = (int)(((float)(int)cb * 0.5f + 127f) * num5);
				int num10 = num + i;
				if (num10 >= 0 && num10 < w)
				{
					int num11 = num2 * w + num10;
					int num12 = pix[num11];
					int num13 = ((num12 >> 24) & 0xFF) + num6;
					if (num13 > 255)
					{
						num13 = 255;
					}
					int num14 = ((num12 >> 16) & 0xFF) + num7;
					if (num14 > num13)
					{
						num14 = num13;
					}
					int num15 = ((num12 >> 8) & 0xFF) + num8;
					if (num15 > num13)
					{
						num15 = num13;
					}
					int num16 = (num12 & 0xFF) + num9;
					if (num16 > num13)
					{
						num16 = num13;
					}
					pix[num11] = (num13 << 24) | (num14 << 16) | (num15 << 8) | num16;
				}
				int num17 = num2 + i;
				if (i != 0 && num17 >= 0 && num17 < h)
				{
					int num18 = num17 * w + num;
					int num19 = pix[num18];
					int num20 = ((num19 >> 24) & 0xFF) + num6;
					if (num20 > 255)
					{
						num20 = 255;
					}
					int num21 = ((num19 >> 16) & 0xFF) + num7;
					if (num21 > num20)
					{
						num21 = num20;
					}
					int num22 = ((num19 >> 8) & 0xFF) + num8;
					if (num22 > num20)
					{
						num22 = num20;
					}
					int num23 = (num19 & 0xFF) + num9;
					if (num23 > num20)
					{
						num23 = num20;
					}
					pix[num18] = (num20 << 24) | (num21 << 16) | (num22 << 8) | num23;
				}
			}
		}
	}
}
