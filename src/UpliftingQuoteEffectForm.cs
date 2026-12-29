using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class UpliftingQuoteEffectForm : Form
	{
		private struct POINT
		{
			public int X;

			public int Y;

			public POINT(int x, int y)
			{
				X = x;
				Y = y;
			}
		}

		private struct SIZE
		{
			public int cx;

			public int cy;

			public SIZE(int w, int h)
			{
				cx = w;
				cy = h;
			}
		}

		[StructLayout(LayoutKind.Sequential, Pack = 1)]
		private struct BLENDFUNCTION
		{
			public byte BlendOp;

			public byte BlendFlags;

			public byte SourceConstantAlpha;

			public byte AlphaFormat;
		}

		private struct BITMAPINFOHEADER
		{
			public int biSize;

			public int biWidth;

			public int biHeight;

			public short biPlanes;

			public short biBitCount;

			public int biCompression;

			public int biSizeImage;

			public int biXPelsPerMeter;

			public int biYPelsPerMeter;

			public int biClrUsed;

			public int biClrImportant;
		}

		private struct BITMAPINFO
		{
			public BITMAPINFOHEADER bmiHeader;

			public int bmiColors;
		}

		private struct Mote
		{
			public float X;

			public float Y;

			public float Vx;

			public float Vy;

			public float Size;

			public float Angle;

			public float Spin;

			public float Phase;

			public float SwayAmp;

			public float SwayFreq;

			public float Alpha;

			public float PulseFreq;

			public float Life;

			public float MaxLife;

			public Color Color;

			public Color Color2;

			public int Variant;
		}

		private const float TextFadeIn = 0.65f;

		private const float TextHoldEnd = 5.65f;

		private const float TextFadeOutEnd = 6.35f;

		private const float TotalDur = 7f;

		private readonly int _mode;

		private readonly string _quoteFormatted;

		private readonly int _w;

		private readonly int _h;

		private readonly float _dpi;

		private readonly Random _rng = new Random();

		private readonly Mote[] _motes;

		private readonly Timer _timer;

		private readonly DateTime _startUtc;

		private float _lastElapsed;

		private IntPtr _memDc;

		private IntPtr _hDib;

		private IntPtr _oldObj;

		private IntPtr _dibBits;

		private readonly string _artFontName;

		private readonly string _subFontName;

		private readonly string _dateCaption;

		private GraphicsPath[] _cachedLinePaths;

		private float[] _cachedLineWidths;

		private float _cachedMaxLineW;

		private float _cachedLineHeight;

		protected override bool ShowWithoutActivation
		{
			get
			{
				return true;
			}
		}

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 524288;
				createParams.ExStyle |= 32;
				createParams.ExStyle |= 128;
				createParams.ExStyle |= 134217728;
				return createParams;
			}
		}

		[DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
		private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

		[DllImport("user32.dll", ExactSpelling = true)]
		private static extern IntPtr GetDC(IntPtr hWnd);

		[DllImport("user32.dll", ExactSpelling = true)]
		private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

		[DllImport("gdi32.dll", ExactSpelling = true)]
		private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

		[DllImport("gdi32.dll", ExactSpelling = true)]
		private static extern bool DeleteDC(IntPtr hdc);

		[DllImport("gdi32.dll", ExactSpelling = true)]
		private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

		[DllImport("gdi32.dll", ExactSpelling = true)]
		private static extern bool DeleteObject(IntPtr hObject);

		[DllImport("gdi32.dll")]
		private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

		public UpliftingQuoteEffectForm(int mode, string quote)
		{
			_mode = ((mode >= 6 && mode <= 21) ? mode : 6);
			_quoteFormatted = DailyQuoteController.FormatMultilineQuote(quote);
			if (string.IsNullOrEmpty(_quoteFormatted))
			{
				_quoteFormatted = "愿你攒足勇气，\n迎接新的太阳。";
			}
			Rectangle bounds = Screen.FromPoint(Cursor.Position).Bounds;
			_w = bounds.Width;
			_h = bounds.Height;
			_dpi = Math.Max(1f, (float)_h / 1080f);
			_artFontName = PickInstalledFont(new string[8] { "华文行楷", "STXingkai", "华文楷体", "STKaiti", "Noto Serif SC SemiBold", "Noto Serif SC", "楷体", "KaiTi" }, "KaiTi");
			_subFontName = PickInstalledFont(new string[6] { "Noto Serif SC Light", "Noto Serif SC", "STSong", "华文宋体", "STFangsong", "FangSong" }, "Microsoft YaHei UI");
			_dateCaption = DateTime.Now.ToString("yyyy · MM · dd");
			BuildCachedCalligraphyPaths();
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = bounds;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			InitDib();
			int num = ((_mode == 6) ? 115 : ((_mode == 7) ? 140 : ((_mode == 8) ? 88 : ((_mode == 9) ? 84 : ((_mode == 10) ? 42 : ((_mode == 11) ? 120 : ((_mode == 12) ? 58 : ((_mode == 13) ? 34 : ((_mode == 14) ? 64 : ((_mode == 15) ? 72 : ((_mode == 16) ? 46 : ((_mode == 17) ? 36 : ((_mode == 18) ? 62 : ((_mode == 19) ? 38 : ((_mode != 20) ? 72 : 52)))))))))))))));
			_motes = new Mote[num];
			for (int i = 0; i < num; i++)
			{
				_motes[i] = SpawnMote(true);
			}
			_startUtc = DateTime.UtcNow;
			_timer = new Timer();
			_timer.Interval = 20;
			_timer.Tick += OnTick;
		}

		private static string PickInstalledFont(string[] prefs, string fallback)
		{
			try
			{
				using (InstalledFontCollection installedFontCollection = new InstalledFontCollection())
				{
					for (int i = 0; i < prefs.Length; i++)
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
							if (string.Equals(name, prefs[i], StringComparison.OrdinalIgnoreCase) || string.Equals(a, prefs[i], StringComparison.OrdinalIgnoreCase))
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
			return fallback;
		}

		private void InitDib()
		{
			IntPtr dC = GetDC(IntPtr.Zero);
			try
			{
				_memDc = CreateCompatibleDC(dC);
				BITMAPINFO pbmi = default(BITMAPINFO);
				pbmi.bmiHeader.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
				pbmi.bmiHeader.biWidth = _w;
				pbmi.bmiHeader.biHeight = -_h;
				pbmi.bmiHeader.biPlanes = 1;
				pbmi.bmiHeader.biBitCount = 32;
				pbmi.bmiHeader.biCompression = 0;
				_hDib = CreateDIBSection(dC, ref pbmi, 0u, out _dibBits, IntPtr.Zero, 0u);
				if (_hDib != IntPtr.Zero)
				{
					_oldObj = SelectObject(_memDc, _hDib);
				}
			}
			finally
			{
				ReleaseDC(IntPtr.Zero, dC);
			}
		}

		private Mote SpawnMote(bool initial)
		{
			Mote result = default(Mote);
			result.Phase = (float)(_rng.NextDouble() * 6.283);
			result.Variant = _rng.Next(3);
			result.PulseFreq = 1.8f + (float)_rng.NextDouble() * 2.8f;
			if (_mode == 6)
			{
				result.X = (float)(_rng.NextDouble() * (double)_w);
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)_h)) : ((float)_h + 20f + (float)_rng.NextDouble() * 80f));
				result.Size = (3.2f + (float)_rng.NextDouble() * 7.5f) * _dpi;
				result.Vx = (float)(_rng.NextDouble() - 0.5) * 28f;
				result.Vy = -38f - (float)_rng.NextDouble() * 65f;
				result.SwayAmp = 18f + (float)_rng.NextDouble() * 34f;
				result.SwayFreq = 0.9f + (float)_rng.NextDouble() * 1.1f;
				result.Alpha = 0.5f + (float)_rng.NextDouble() * 0.45f;
				result.Color = ((result.Variant == 0) ? Color.FromArgb(42, 235, 180) : ((result.Variant == 1) ? Color.FromArgb(56, 205, 255) : Color.FromArgb(172, 136, 255)));
			}
			else if (_mode == 7)
			{
				result.X = (float)(_rng.NextDouble() * (double)_w);
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)_h)) : ((float)_h + 20f + (float)_rng.NextDouble() * 120f));
				float num = 0.55f + (float)_rng.NextDouble() * 1f;
				result.Size = (5.5f + (float)_rng.NextDouble() * 9.5f) * num * _dpi;
				result.Vx = (float)(_rng.NextDouble() - 0.5) * 42f;
				result.Vy = (-30f - (float)_rng.NextDouble() * 68f) * num;
				result.SwayAmp = 36f + (float)_rng.NextDouble() * 64f;
				result.SwayFreq = 0.8f + (float)_rng.NextDouble() * 1.4f;
				result.Alpha = 0.68f + (float)_rng.NextDouble() * 0.3f;
				result.Color = ((result.Variant == 0) ? Color.FromArgb(250, 218, 62) : ((result.Variant == 1) ? Color.FromArgb(163, 230, 53) : Color.FromArgb(52, 211, 153)));
			}
			else if (_mode == 8)
			{
				result.X = (initial ? ((float)(_rng.NextDouble() * (double)(_w + 180) - 120.0)) : (-40f - (float)_rng.NextDouble() * 120f));
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)_h)) : ((float)((double)_h * 0.15 + _rng.NextDouble() * (double)_h * 0.9)));
				float num2 = 0.6f + (float)_rng.NextDouble() * 0.9f;
				result.Size = ((result.Variant == 2) ? (12f + (float)_rng.NextDouble() * 22f) : ((15f + (float)_rng.NextDouble() * 14f) * num2)) * _dpi;
				result.Vx = (70f + (float)_rng.NextDouble() * 95f) * num2;
				result.Vy = (-26f - (float)_rng.NextDouble() * 52f) * num2;
				result.Angle = -28f + (float)(_rng.NextDouble() * 56.0);
				result.Spin = (float)(_rng.NextDouble() - 0.5) * 26f;
				result.SwayAmp = 18f + (float)_rng.NextDouble() * 34f;
				result.SwayFreq = 1.1f + (float)_rng.NextDouble() * 1.2f;
				result.Alpha = ((result.Variant == 2) ? (0.3f + (float)_rng.NextDouble() * 0.24f) : (0.76f + (float)_rng.NextDouble() * 0.22f));
				result.Color = ((result.Variant == 0) ? Color.FromArgb(255, 248, 220) : ((result.Variant == 1) ? Color.FromArgb(253, 224, 148) : Color.FromArgb(245, 198, 92)));
			}
			else if (_mode == 9)
			{
				result.X = (float)(_rng.NextDouble() * (double)_w);
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)(_h + 120))) : ((float)_h + 30f + (float)_rng.NextDouble() * 140f));
				float num3 = 0.55f + (float)_rng.NextDouble() * 1.1f;
				result.Size = (13f + (float)_rng.NextDouble() * 25f) * num3 * _dpi;
				result.Vx = (float)(_rng.NextDouble() - 0.5) * 24f;
				result.Vy = (-62f - (float)_rng.NextDouble() * 95f) * num3;
				result.SwayAmp = 24f + (float)_rng.NextDouble() * 44f;
				result.SwayFreq = 1f + (float)_rng.NextDouble() * 1.3f;
				result.Alpha = 0.62f + (float)_rng.NextDouble() * 0.34f;
				Color[] array = new Color[4]
				{
					Color.FromArgb(34, 211, 238),
					Color.FromArgb(168, 85, 247),
					Color.FromArgb(244, 114, 182),
					Color.FromArgb(52, 211, 153)
				};
				Color[] array2 = new Color[4]
				{
					Color.FromArgb(244, 144, 202),
					Color.FromArgb(56, 189, 248),
					Color.FromArgb(251, 191, 36),
					Color.FromArgb(129, 140, 248)
				};
				int num4 = _rng.Next(array.Length);
				result.Color = array[num4];
				result.Color2 = array2[num4];
			}
			else if (_mode == 10)
			{
				result.X = (initial ? ((float)(_rng.NextDouble() * (double)_w)) : (-40f - (float)_rng.NextDouble() * 100f));
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)_h)) : ((float)((double)_h * 0.2 + _rng.NextDouble() * (double)_h * 0.75)));
				float num5 = 0.65f + (float)_rng.NextDouble() * 0.85f;
				result.Size = (15f + (float)_rng.NextDouble() * 14f) * num5 * _dpi;
				result.Vx = (75f + (float)_rng.NextDouble() * 105f) * num5;
				result.Vy = (-24f - (float)_rng.NextDouble() * 58f) * num5;
				result.SwayAmp = 28f + (float)_rng.NextDouble() * 48f;
				result.SwayFreq = 1.5f + (float)_rng.NextDouble() * 1.6f;
				result.PulseFreq = 8.5f + (float)_rng.NextDouble() * 5.5f;
				result.Alpha = 0.78f + (float)_rng.NextDouble() * 0.22f;
				Color[] array3 = new Color[4]
				{
					Color.FromArgb(56, 189, 248),
					Color.FromArgb(168, 85, 247),
					Color.FromArgb(251, 191, 36),
					Color.FromArgb(45, 212, 191)
				};
				Color[] array4 = new Color[4]
				{
					Color.FromArgb(99, 102, 241),
					Color.FromArgb(236, 72, 153),
					Color.FromArgb(249, 115, 22),
					Color.FromArgb(56, 189, 248)
				};
				int num6 = _rng.Next(array3.Length);
				result.Color = array3[num6];
				result.Color2 = array4[num6];
			}
			else if (_mode == 11)
			{
				result.X = (float)(_rng.NextDouble() * (double)_w);
				result.Y = (float)(_rng.NextDouble() * (double)_h);
				float num7 = 0.5f + (float)_rng.NextDouble() * 1.1f;
				result.Size = (4f + (float)_rng.NextDouble() * 11f) * num7 * _dpi;
				result.Vx = (24f + (float)_rng.NextDouble() * 42f) * num7;
				result.Vy = (14f + (float)_rng.NextDouble() * 30f) * num7;
				result.SwayAmp = 14f + (float)_rng.NextDouble() * 24f;
				result.SwayFreq = 0.8f + (float)_rng.NextDouble() * 1.2f;
				result.Alpha = 0.45f + (float)_rng.NextDouble() * 0.48f;
				result.Color = ((result.Variant == 0) ? Color.FromArgb(254, 240, 138) : ((result.Variant == 1) ? Color.FromArgb(251, 191, 36) : Color.FromArgb(255, 237, 213)));
			}
			else if (_mode == 12)
			{
				result.X = (initial ? ((float)(_rng.NextDouble() * (double)(_w + 140) - 70.0)) : ((float)(_rng.NextDouble() * (double)_w - 60.0)));
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)_h)) : (-40f - (float)_rng.NextDouble() * 100f));
				float num8 = 0.65f + (float)_rng.NextDouble() * 0.8f;
				result.Size = (18f + (float)_rng.NextDouble() * 16f) * num8 * _dpi;
				result.Vx = 38f + (float)_rng.NextDouble() * 58f;
				result.Vy = (52f + (float)_rng.NextDouble() * 72f) * num8;
				result.Angle = (float)(_rng.NextDouble() * 360.0);
				result.Spin = (float)(_rng.NextDouble() - 0.5) * 48f;
				result.SwayAmp = 42f + (float)_rng.NextDouble() * 60f;
				result.SwayFreq = 1.1f + (float)_rng.NextDouble() * 1.2f;
				result.Alpha = 0.72f + (float)_rng.NextDouble() * 0.25f;
				Color[] array5 = new Color[4]
				{
					Color.FromArgb(125, 211, 252),
					Color.FromArgb(253, 186, 116),
					Color.FromArgb(196, 181, 253),
					Color.FromArgb(110, 231, 183)
				};
				Color[] array6 = new Color[4]
				{
					Color.FromArgb(224, 242, 254),
					Color.FromArgb(255, 237, 213),
					Color.FromArgb(237, 233, 254),
					Color.FromArgb(209, 250, 229)
				};
				int num9 = _rng.Next(array5.Length);
				result.Color = array5[num9];
				result.Color2 = array6[num9];
			}
			else if (_mode == 13)
			{
				result.X = (float)(_rng.NextDouble() * (double)_w);
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)(_h + 140))) : ((float)_h + 50f + (float)_rng.NextDouble() * 140f));
				float num10 = 0.55f + (float)_rng.NextDouble() * 1.05f;
				result.Size = (22f + (float)_rng.NextDouble() * 20f) * num10 * _dpi;
				result.Vx = (float)(_rng.NextDouble() - 0.5) * 20f;
				result.Vy = (-42f - (float)_rng.NextDouble() * 58f) * num10;
				result.SwayAmp = 16f + (float)_rng.NextDouble() * 28f;
				result.SwayFreq = 0.7f + (float)_rng.NextDouble() * 0.9f;
				result.Alpha = 0.78f + (float)_rng.NextDouble() * 0.2f;
				result.Color = ((result.Variant == 0) ? Color.FromArgb(251, 146, 60) : ((result.Variant == 1) ? Color.FromArgb(245, 158, 11) : Color.FromArgb(244, 114, 148)));
				result.Color2 = Color.FromArgb(254, 240, 138);
			}
			else if (_mode == 14)
			{
				result.X = (initial ? ((float)(_rng.NextDouble() * (double)(_w + 160) - 80.0)) : ((float)(_rng.NextDouble() * (double)_w - 100.0)));
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)_h)) : (-45f - (float)_rng.NextDouble() * 110f));
				float num11 = 0.65f + (float)_rng.NextDouble() * 0.85f;
				result.Size = (16f + (float)_rng.NextDouble() * 14f) * num11 * _dpi;
				result.Vx = 48f + (float)_rng.NextDouble() * 72f;
				result.Vy = (68f + (float)_rng.NextDouble() * 95f) * num11;
				result.Angle = (float)(_rng.NextDouble() * 360.0);
				result.Spin = (float)(_rng.NextDouble() - 0.5) * 95f;
				result.SwayAmp = 45f + (float)_rng.NextDouble() * 62f;
				result.SwayFreq = 1.3f + (float)_rng.NextDouble() * 1.4f;
				result.Alpha = 0.8f + (float)_rng.NextDouble() * 0.2f;
				Color[] array7 = new Color[4]
				{
					Color.FromArgb(239, 68, 68),
					Color.FromArgb(249, 115, 22),
					Color.FromArgb(234, 88, 12),
					Color.FromArgb(245, 158, 11)
				};
				Color[] array8 = new Color[4]
				{
					Color.FromArgb(251, 146, 60),
					Color.FromArgb(250, 204, 21),
					Color.FromArgb(248, 113, 113),
					Color.FromArgb(254, 240, 138)
				};
				int num12 = _rng.Next(array7.Length);
				result.Color = array7[num12];
				result.Color2 = array8[num12];
			}
			else if (_mode == 15)
			{
				result.X = (float)(_rng.NextDouble() * (double)_w);
				result.Y = (float)(_rng.NextDouble() * (double)_h);
				result.Size = (3f + (float)_rng.NextDouble() * 6.5f) * _dpi;
				result.Vx = (float)(_rng.NextDouble() - 0.5) * 38f;
				result.Vy = (float)(_rng.NextDouble() - 0.5) * 32f;
				result.SwayAmp = 0f;
				result.SwayFreq = 0f;
				result.Alpha = 0.65f + (float)_rng.NextDouble() * 0.35f;
				Color[] array9 = new Color[4]
				{
					Color.FromArgb(125, 211, 252),
					Color.FromArgb(196, 181, 253),
					Color.FromArgb(254, 240, 138),
					Color.FromArgb(240, 249, 255)
				};
				result.Color = array9[_rng.Next(array9.Length)];
			}
			else if (_mode == 16)
			{
				result.X = (float)(_rng.NextDouble() * (double)(_w - 120) + 60.0);
				result.Y = (float)(_rng.NextDouble() * (double)(_h - 120) + 60.0);
				result.MaxLife = 1.6f + (float)_rng.NextDouble() * 1.4f;
				result.Life = (initial ? ((float)(_rng.NextDouble() * (double)result.MaxLife)) : 0f);
				result.Size = (42f + (float)_rng.NextDouble() * 58f) * _dpi;
				result.Alpha = 0.65f + (float)_rng.NextDouble() * 0.3f;
				result.Color = ((result.Variant == 0) ? Color.FromArgb(45, 212, 191) : ((result.Variant == 1) ? Color.FromArgb(56, 189, 248) : Color.FromArgb(148, 226, 213)));
			}
			else if (_mode == 17)
			{
				result.X = (initial ? ((float)(_rng.NextDouble() * (double)_w)) : (-60f - (float)_rng.NextDouble() * 140f));
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)_h)) : ((float)((double)_h * 0.25 + _rng.NextDouble() * (double)_h * 0.72)));
				float num13 = 0.65f + (float)_rng.NextDouble() * 0.85f;
				result.Size = (18f + (float)_rng.NextDouble() * 14f) * num13 * _dpi;
				result.Vx = (88f + (float)_rng.NextDouble() * 96f) * num13;
				result.Vy = (-28f - (float)_rng.NextDouble() * 44f) * num13;
				result.SwayAmp = 22f + (float)_rng.NextDouble() * 34f;
				result.SwayFreq = 1.3f + (float)_rng.NextDouble() * 1.2f;
				result.PulseFreq = 4.2f + (float)_rng.NextDouble() * 2.5f;
				result.Alpha = 0.8f + (float)_rng.NextDouble() * 0.2f;
				Color[] array10 = new Color[5]
				{
					Color.FromArgb(56, 189, 248),
					Color.FromArgb(244, 114, 182),
					Color.FromArgb(52, 211, 153),
					Color.FromArgb(251, 191, 36),
					Color.FromArgb(167, 139, 250)
				};
				Color[] array11 = new Color[5]
				{
					Color.FromArgb(186, 230, 253),
					Color.FromArgb(251, 207, 232),
					Color.FromArgb(167, 243, 208),
					Color.FromArgb(254, 240, 138),
					Color.FromArgb(221, 214, 254)
				};
				int num14 = _rng.Next(array10.Length);
				result.Color = array10[num14];
				result.Color2 = array11[num14];
			}
			else if (_mode == 18)
			{
				result.X = (float)(_rng.NextDouble() * (double)_w);
				result.Y = (float)(_rng.NextDouble() * (double)_h);
				float num15 = 0.55f + (float)_rng.NextDouble() * 1.3f;
				result.Size = (18f + (float)_rng.NextDouble() * 38f) * num15 * _dpi;
				result.Vx = (float)(_rng.NextDouble() - 0.5) * 32f;
				result.Vy = (-18f - (float)_rng.NextDouble() * 36f) * num15;
				result.SwayAmp = 16f + (float)_rng.NextDouble() * 26f;
				result.SwayFreq = 0.6f + (float)_rng.NextDouble() * 0.9f;
				result.Alpha = 0.38f + (float)_rng.NextDouble() * 0.38f;
				Color[] array12 = new Color[5]
				{
					Color.FromArgb(244, 114, 182),
					Color.FromArgb(56, 189, 248),
					Color.FromArgb(250, 204, 21),
					Color.FromArgb(167, 139, 250),
					Color.FromArgb(52, 211, 153)
				};
				result.Color = array12[_rng.Next(array12.Length)];
				result.Color2 = array12[_rng.Next(array12.Length)];
			}
			else if (_mode == 19)
			{
				result.X = (float)(_rng.NextDouble() * (double)_w);
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)(_h + 120))) : ((float)_h + 40f + (float)_rng.NextDouble() * 120f));
				float num16 = 0.65f + (float)_rng.NextDouble() * 0.85f;
				result.Size = (18f + (float)_rng.NextDouble() * 15f) * num16 * _dpi;
				result.Vx = (float)(_rng.NextDouble() - 0.5) * 26f;
				result.Vy = (-34f - (float)_rng.NextDouble() * 48f) * num16;
				result.Angle = (float)(_rng.NextDouble() - 0.5) * 24f;
				result.Spin = (float)(_rng.NextDouble() - 0.5) * 14f;
				result.SwayAmp = 22f + (float)_rng.NextDouble() * 32f;
				result.SwayFreq = 0.9f + (float)_rng.NextDouble() * 1f;
				result.Alpha = 0.78f + (float)_rng.NextDouble() * 0.22f;
				result.Color = ((result.Variant == 0) ? Color.FromArgb(244, 114, 182) : ((result.Variant == 1) ? Color.FromArgb(251, 168, 206) : Color.FromArgb(216, 180, 254)));
				result.Color2 = Color.FromArgb(255, 245, 250);
			}
			else if (_mode == 20)
			{
				result.X = (initial ? ((float)(_rng.NextDouble() * (double)_w)) : (-30f - (float)_rng.NextDouble() * 90f));
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)_h)) : ((float)((double)_h * 0.15 + _rng.NextDouble() * (double)_h * 0.75)));
				float num17 = 0.65f + (float)_rng.NextDouble() * 0.85f;
				result.Size = (18f + (float)_rng.NextDouble() * 14f) * num17 * _dpi;
				result.Vx = (55f + (float)_rng.NextDouble() * 75f) * num17;
				result.Vy = (-18f - (float)_rng.NextDouble() * 38f) * num17;
				result.SwayAmp = 26f + (float)_rng.NextDouble() * 40f;
				result.SwayFreq = 1.6f + (float)_rng.NextDouble() * 1.6f;
				result.Alpha = 0.76f + (float)_rng.NextDouble() * 0.24f;
				Color[] array13 = new Color[5]
				{
					Color.FromArgb(56, 189, 248),
					Color.FromArgb(168, 85, 247),
					Color.FromArgb(250, 204, 21),
					Color.FromArgb(244, 114, 182),
					Color.FromArgb(52, 211, 153)
				};
				result.Color = array13[_rng.Next(array13.Length)];
			}
			else
			{
				result.X = (initial ? ((float)(_rng.NextDouble() * (double)(_w + 140) - 70.0)) : ((float)(_rng.NextDouble() * (double)_w - 80.0)));
				result.Y = (initial ? ((float)(_rng.NextDouble() * (double)_h)) : (-40f - (float)_rng.NextDouble() * 100f));
				float num18 = 0.65f + (float)_rng.NextDouble() * 0.85f;
				result.Size = (15f + (float)_rng.NextDouble() * 14f) * num18 * _dpi;
				result.Vx = 42f + (float)_rng.NextDouble() * 68f;
				result.Vy = (62f + (float)_rng.NextDouble() * 88f) * num18;
				result.Angle = (float)(_rng.NextDouble() * 360.0);
				result.Spin = (float)(_rng.NextDouble() - 0.5) * 110f;
				result.SwayAmp = 42f + (float)_rng.NextDouble() * 58f;
				result.SwayFreq = 1.4f + (float)_rng.NextDouble() * 1.4f;
				result.Alpha = 0.8f + (float)_rng.NextDouble() * 0.2f;
				result.Color = ((result.Variant == 0) ? Color.FromArgb(250, 204, 21) : ((result.Variant == 1) ? Color.FromArgb(245, 158, 11) : Color.FromArgb(253, 224, 71)));
				result.Color2 = Color.FromArgb(254, 249, 195);
			}
			return result;
		}

		private Color GetThemeAccent()
		{
			if (_mode == 6)
			{
				return Color.FromArgb(52, 211, 153);
			}
			if (_mode == 7)
			{
				return Color.FromArgb(250, 204, 21);
			}
			if (_mode == 8)
			{
				return Color.FromArgb(251, 191, 36);
			}
			if (_mode == 9)
			{
				return Color.FromArgb(56, 189, 248);
			}
			if (_mode == 10)
			{
				return Color.FromArgb(129, 140, 248);
			}
			if (_mode == 11)
			{
				return Color.FromArgb(245, 158, 11);
			}
			if (_mode == 12)
			{
				return Color.FromArgb(167, 139, 250);
			}
			if (_mode == 13)
			{
				return Color.FromArgb(251, 146, 60);
			}
			if (_mode == 14)
			{
				return Color.FromArgb(249, 115, 22);
			}
			if (_mode == 15)
			{
				return Color.FromArgb(96, 165, 250);
			}
			if (_mode == 16)
			{
				return Color.FromArgb(45, 212, 191);
			}
			if (_mode == 17)
			{
				return Color.FromArgb(56, 189, 248);
			}
			if (_mode == 18)
			{
				return Color.FromArgb(244, 114, 182);
			}
			if (_mode == 19)
			{
				return Color.FromArgb(244, 114, 182);
			}
			if (_mode == 20)
			{
				return Color.FromArgb(168, 85, 247);
			}
			return Color.FromArgb(250, 204, 21);
		}

		private Color GetThemeAccent2()
		{
			if (_mode == 6)
			{
				return Color.FromArgb(56, 189, 248);
			}
			if (_mode == 7)
			{
				return Color.FromArgb(163, 230, 53);
			}
			if (_mode == 8)
			{
				return Color.FromArgb(125, 211, 252);
			}
			if (_mode == 9)
			{
				return Color.FromArgb(232, 121, 249);
			}
			if (_mode == 10)
			{
				return Color.FromArgb(56, 189, 248);
			}
			if (_mode == 11)
			{
				return Color.FromArgb(254, 240, 138);
			}
			if (_mode == 12)
			{
				return Color.FromArgb(56, 189, 248);
			}
			if (_mode == 13)
			{
				return Color.FromArgb(254, 215, 102);
			}
			if (_mode == 14)
			{
				return Color.FromArgb(250, 204, 21);
			}
			if (_mode == 15)
			{
				return Color.FromArgb(196, 181, 253);
			}
			if (_mode == 16)
			{
				return Color.FromArgb(125, 211, 252);
			}
			if (_mode == 17)
			{
				return Color.FromArgb(244, 114, 182);
			}
			if (_mode == 18)
			{
				return Color.FromArgb(56, 189, 248);
			}
			if (_mode == 19)
			{
				return Color.FromArgb(254, 240, 138);
			}
			if (_mode == 20)
			{
				return Color.FromArgb(56, 189, 248);
			}
			return Color.FromArgb(251, 146, 60);
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			RenderFrame(0f);
			_timer.Start();
		}

		private void OnTick(object sender, EventArgs e)
		{
			float num = (float)(DateTime.UtcNow - _startUtc).TotalSeconds;
			float num2 = Math.Max(0.005f, Math.Min(0.05f, num - _lastElapsed));
			_lastElapsed = num;
			if (num >= 7f)
			{
				_timer.Stop();
				Close();
				return;
			}
			for (int i = 0; i < _motes.Length; i++)
			{
				Mote mote = _motes[i];
				if (_mode == 16)
				{
					mote.Life += num2;
					if (mote.Life >= mote.MaxLife && num < 6f)
					{
						mote = SpawnMote(false);
					}
				}
				else if (_mode == 15)
				{
					mote.X += mote.Vx * num2;
					mote.Y += mote.Vy * num2;
					if (mote.X < 0f)
					{
						mote.X = 0f;
						mote.Vx = Math.Abs(mote.Vx);
					}
					else if (mote.X > (float)_w)
					{
						mote.X = _w;
						mote.Vx = 0f - Math.Abs(mote.Vx);
					}
					if (mote.Y < 0f)
					{
						mote.Y = 0f;
						mote.Vy = Math.Abs(mote.Vy);
					}
					else if (mote.Y > (float)_h)
					{
						mote.Y = _h;
						mote.Vy = 0f - Math.Abs(mote.Vy);
					}
				}
				else if (_mode == 8 || _mode == 10 || _mode == 17 || _mode == 20)
				{
					mote.X += mote.Vx * num2;
					mote.Y += (mote.Vy + (float)Math.Sin(num * mote.SwayFreq + mote.Phase) * mote.SwayAmp) * num2;
					mote.Angle += mote.Spin * num2;
					if ((mote.X > (float)_w + 100f || mote.Y < -100f) && num < 6f)
					{
						mote = SpawnMote(false);
					}
				}
				else if (_mode == 11 || _mode == 12 || _mode == 14 || _mode == 21)
				{
					mote.Y += mote.Vy * num2;
					mote.X += (mote.Vx + (float)Math.Sin(num * mote.SwayFreq + mote.Phase) * mote.SwayAmp) * num2;
					mote.Angle += mote.Spin * num2;
					if ((mote.Y > (float)_h + 85f || mote.X > (float)_w + 100f || mote.X < -100f) && num < 6f)
					{
						mote = SpawnMote(false);
					}
				}
				else
				{
					mote.Y += mote.Vy * num2;
					mote.X += (mote.Vx + (float)Math.Sin(num * mote.SwayFreq + mote.Phase) * mote.SwayAmp) * num2;
					mote.Angle += mote.Spin * num2;
					if ((mote.Y < -100f || mote.X < -100f || mote.X > (float)_w + 100f) && num < 6f)
					{
						mote = SpawnMote(false);
					}
				}
				_motes[i] = mote;
			}
			RenderFrame(num);
		}

		public void RenderFrameToBitmap(Bitmap target, float elapsed)
		{
			if (target == null)
			{
				return;
			}
			using (Graphics g = Graphics.FromImage(target))
			{
				DrawFullFrame(g, elapsed);
			}
		}

		private void RenderFrame(float elapsed)
		{
			if (base.IsDisposed || !base.IsHandleCreated || _dibBits == IntPtr.Zero)
			{
				return;
			}
			using (Bitmap image = new Bitmap(_w, _h, _w * 4, PixelFormat.Format32bppPArgb, _dibBits))
			{
				using (Graphics graphics = Graphics.FromImage(image))
				{
					graphics.Clear(Color.Transparent);
					DrawFullFrame(graphics, elapsed);
				}
			}
			IntPtr dC = GetDC(IntPtr.Zero);
			try
			{
				SIZE psize = new SIZE(_w, _h);
				POINT pptSrc = new POINT(0, 0);
				POINT pptDst = new POINT(base.Left, base.Top);
				BLENDFUNCTION pblend = default(BLENDFUNCTION);
				pblend.BlendOp = 0;
				pblend.BlendFlags = 0;
				pblend.SourceConstantAlpha = byte.MaxValue;
				pblend.AlphaFormat = 1;
				UpdateLayeredWindow(base.Handle, dC, ref pptDst, ref psize, _memDc, ref pptSrc, 0, ref pblend, 2);
			}
			finally
			{
				ReleaseDC(IntPtr.Zero, dC);
			}
		}

		private void DrawFullFrame(Graphics g, float elapsed)
		{
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
			float num = Math.Min(1f, elapsed / 0.45f);
			float num2 = ((elapsed > 6.15f) ? Math.Max(0f, (7f - elapsed) / 0.85f) : 1f);
			float num3 = num * num2;
			if (_mode == 6)
			{
				DrawAuroraCurtains(g, elapsed, num3);
			}
			else if (_mode == 11)
			{
				DrawMorningSunbeams(g, elapsed, num3);
			}
			else if (_mode == 15)
			{
				DrawConstellationLines(g, num3);
			}
			else if (_mode == 20)
			{
				DrawMusicalStaffWave(g, elapsed, num3);
			}
			for (int i = 0; i < _motes.Length; i++)
			{
				Mote m = _motes[i];
				if (m.X < -100f || m.X > (float)_w + 100f || m.Y < -100f || m.Y > (float)_h + 100f)
				{
					continue;
				}
				int num4 = Math.Max(0, Math.Min(255, (int)(m.Alpha * num3 * 255f)));
				if (num4 >= 5)
				{
					if (_mode == 6)
					{
						DrawAuroraMote(g, m, num4, elapsed);
					}
					else if (_mode == 7)
					{
						DrawFirefly(g, m, num4, elapsed);
					}
					else if (_mode == 8)
					{
						DrawDandelionOrBokeh(g, m, num4);
					}
					else if (_mode == 9)
					{
						DrawPrismBubble(g, m, num4, elapsed);
					}
					else if (_mode == 10)
					{
						DrawButterfly(g, m, num4, elapsed);
					}
					else if (_mode == 11)
					{
						DrawSunbeamMote(g, m, num4, elapsed);
					}
					else if (_mode == 12)
					{
						DrawFeather(g, m, num4, elapsed);
					}
					else if (_mode == 13)
					{
						DrawSkyLantern(g, m, num4, elapsed);
					}
					else if (_mode == 14)
					{
						DrawMapleLeaf(g, m, num4, elapsed);
					}
					else if (_mode == 15)
					{
						DrawConstellationStar(g, m, num4, elapsed);
					}
					else if (_mode == 16)
					{
						DrawRainRipple(g, m, num4);
					}
					else if (_mode == 17)
					{
						DrawOrigamiCrane(g, m, num4, elapsed);
					}
					else if (_mode == 18)
					{
						DrawBokehRing(g, m, num4, elapsed);
					}
					else if (_mode == 19)
					{
						DrawLotusBlossom(g, m, num4, elapsed);
					}
					else if (_mode == 20)
					{
						DrawMusicalNote(g, m, num4, elapsed);
					}
					else
					{
						DrawGinkgoLeaf(g, m, num4, elapsed);
					}
				}
			}
			DrawQuoteCard(g, elapsed);
		}

		private void BuildCachedCalligraphyPaths()
		{
			string[] array = _quoteFormatted.Split('\n');
			int num = 1;
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].Length > num)
				{
					num = array[i].Length;
				}
			}
			float val = (float)_w * 0.74f / Math.Max(5f, (float)num * 1.12f);
			float val2 = ((array.Length >= 2) ? (62f * _dpi) : (72f * _dpi));
			float num2 = Math.Max(42f * _dpi, Math.Min(val2, val));
			float num3 = num2 * 0.11f;
			_cachedLineHeight = num2 * 1.38f;
			_cachedLinePaths = new GraphicsPath[array.Length];
			_cachedLineWidths = new float[array.Length];
			_cachedMaxLineW = 0f;
			FontFamily fontFamily;
			try
			{
				fontFamily = new FontFamily(_artFontName);
			}
			catch
			{
				fontFamily = FontFamily.GenericSerif;
			}
			try
			{
				for (int j = 0; j < array.Length; j++)
				{
					GraphicsPath graphicsPath = new GraphicsPath();
					string text = array[j].Trim();
					float num4 = 0f;
					using (StringFormat stringFormat = StringFormat.GenericTypographic)
					{
						stringFormat.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
						for (int k = 0; k < text.Length; k++)
						{
							string text2 = text.Substring(k, 1);
							using (GraphicsPath graphicsPath2 = new GraphicsPath())
							{
								graphicsPath2.AddString(text2, fontFamily, 0, num2, new PointF(0f, 0f), stringFormat);
								RectangleF bounds = graphicsPath2.GetBounds();
								float num5 = ((bounds.Width > 1f) ? bounds.Width : (num2 * 0.42f));
								float num6;
								switch (text2)
								{
								default:
									if (!(text2 == "."))
									{
										num6 = num3;
										break;
									}
									goto case "，";
								case "，":
								case "。":
								case "！":
								case "？":
								case "、":
								case "；":
								case ",":
									num6 = num3 * 0.35f;
									break;
								}
								float num7 = num6;
								float offsetX = num4 - ((bounds.Width > 1f) ? bounds.Left : 0f);
								using (Matrix matrix = new Matrix())
								{
									matrix.Translate(offsetX, 0f);
									graphicsPath2.Transform(matrix);
								}
								graphicsPath.AddPath(graphicsPath2, false);
								num4 += num5 + num7;
							}
						}
					}
					RectangleF bounds2 = graphicsPath.GetBounds();
					float num8 = ((bounds2.Width > 1f) ? bounds2.Width : num4);
					if (bounds2.Width > 1f)
					{
						using (Matrix matrix2 = new Matrix())
						{
							matrix2.Translate(0f - bounds2.Left, 0f);
							graphicsPath.Transform(matrix2);
						}
					}
					_cachedLinePaths[j] = graphicsPath;
					_cachedLineWidths[j] = num8;
					if (num8 > _cachedMaxLineW)
					{
						_cachedMaxLineW = num8;
					}
				}
			}
			finally
			{
				if (fontFamily != null)
				{
					fontFamily.Dispose();
				}
			}
		}

		private void DrawQuoteCard(Graphics g, float elapsed)
		{
			if (elapsed > 6.35f || _cachedLinePaths == null || _cachedLinePaths.Length == 0)
			{
				return;
			}
			float num4;
			float num5;
			float num6;
			if (elapsed < 0.65f)
			{
				float num = elapsed / 0.65f;
				float num2 = 1f - num;
				float num3 = 1f - num2 * num2 * num2;
				num4 = num3;
				num5 = (1f - num3) * (20f * _dpi);
				num6 = num3;
			}
			else if (elapsed <= 5.65f)
			{
				num4 = 1f;
				num5 = 0f;
				num6 = 1f;
			}
			else
			{
				float num7 = (elapsed - 5.65f) / 0.6999998f;
				float num8 = num7 * num7;
				num4 = Math.Max(0f, 1f - num8);
				num5 = (0f - num8) * (16f * _dpi);
				num6 = Math.Max(0f, 1f - num8 * 0.45f);
			}
			if (num4 < 0.02f)
			{
				return;
			}
			Color themeAccent = GetThemeAccent();
			Color themeAccent2 = GetThemeAccent2();
			int num9 = _cachedLinePaths.Length;
			float cachedLineHeight = _cachedLineHeight;
			float cachedMaxLineW = _cachedMaxLineW;
			float num10 = (float)num9 * cachedLineHeight;
			float num11 = (float)_w * 0.5f;
			float num12 = (float)_h * 0.46f + num5;
			float num13 = num12 - num10 * 0.5f;
			float num14 = Math.Max(520f * _dpi, cachedMaxLineW + 260f * _dpi);
			float num15 = num10 + 200f * _dpi;
			RectangleF rect = new RectangleF(num11 - num14 * 0.5f, num12 - num15 * 0.5f, num14, num15);
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddEllipse(rect);
				using (PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath))
				{
					pathGradientBrush.CenterPoint = new PointF(num11, num12);
					pathGradientBrush.CenterColor = Color.FromArgb(Math.Max(0, Math.Min(255, (int)(172f * num4))), 9, 14, 28);
					pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, 9, 14, 28) };
					Blend blend = new Blend();
					blend.Positions = new float[4] { 0f, 0.38f, 0.72f, 1f };
					blend.Factors = new float[4] { 0f, 0.25f, 0.78f, 1f };
					pathGradientBrush.Blend = blend;
					g.FillPath(pathGradientBrush, graphicsPath);
				}
			}
			float num16 = num14 * 0.78f;
			float num17 = num15 * 0.72f;
			RectangleF rect2 = new RectangleF(num11 - num16 * 0.5f, num12 - num17 * 0.5f, num16, num17);
			using (GraphicsPath graphicsPath2 = new GraphicsPath())
			{
				graphicsPath2.AddEllipse(rect2);
				using (PathGradientBrush pathGradientBrush2 = new PathGradientBrush(graphicsPath2))
				{
					pathGradientBrush2.CenterColor = Color.FromArgb(Math.Max(0, Math.Min(255, (int)(44f * num4))), themeAccent);
					pathGradientBrush2.SurroundColors = new Color[1] { Color.FromArgb(0, themeAccent2) };
					g.FillPath(pathGradientBrush2, graphicsPath2);
				}
			}
			float num18 = Math.Min((float)_w * 0.52f, Math.Max(220f * _dpi, cachedMaxLineW * 0.62f)) * num6;
			float num19 = num13 - 22f * _dpi;
			if (num18 > 20f)
			{
				float num20 = 14f * _dpi;
				DrawFadingHairline(g, num11 - num18 * 0.5f, num19, num11 - num20, num19, themeAccent, num4 * 0.85f, true, _dpi);
				DrawFadingHairline(g, num11 + num20, num19, num11 + num18 * 0.5f, num19, themeAccent2, num4 * 0.85f, false, _dpi);
				DrawDiamondStar(g, num11, num19, 6.5f * _dpi, themeAccent, num4);
			}
			for (int i = 0; i < num9; i++)
			{
				float num21 = (float)i * 0.12f;
				float num22 = num4;
				float num23 = 0f;
				if (elapsed < 0.65f + num21)
				{
					float num24 = Math.Max(0f, Math.Min(1f, (elapsed - num21) / Math.Max(0.2f, 0.599999964f)));
					float num25 = 1f - num24;
					float num26 = 1f - num25 * num25 * num25;
					num22 = num26;
					num23 = (1f - num26) * (12f * _dpi);
				}
				if (num22 < 0.02f)
				{
					continue;
				}
				GraphicsPath graphicsPath3 = _cachedLinePaths[i];
				if (graphicsPath3 == null)
				{
					continue;
				}
				RectangleF bounds = graphicsPath3.GetBounds();
				float offsetX = num11 - _cachedLineWidths[i] * 0.5f;
				float offsetY = num13 + (float)i * cachedLineHeight + (cachedLineHeight - bounds.Height) * 0.5f - bounds.Top + num23;
				using (GraphicsPath graphicsPath4 = (GraphicsPath)graphicsPath3.Clone())
				{
					using (Matrix matrix = new Matrix())
					{
						matrix.Translate(offsetX, offsetY);
						graphicsPath4.Transform(matrix);
						RectangleF bounds2 = graphicsPath4.GetBounds();
						if (bounds2.Width < 1f || bounds2.Height < 1f)
						{
							continue;
						}
						using (GraphicsPath graphicsPath5 = (GraphicsPath)graphicsPath4.Clone())
						{
							using (Matrix matrix2 = new Matrix())
							{
								matrix2.Translate(0f, 3f * _dpi);
								graphicsPath5.Transform(matrix2);
								using (Pen pen = new Pen(Color.FromArgb((int)(95f * num22), 4, 8, 18), 6.5f * _dpi))
								{
									pen.LineJoin = LineJoin.Round;
									g.DrawPath(pen, graphicsPath5);
								}
							}
						}
						using (Pen pen2 = new Pen(Color.FromArgb((int)(62f * num22), themeAccent), 4.2f * _dpi))
						{
							pen2.LineJoin = LineJoin.Round;
							g.DrawPath(pen2, graphicsPath4);
						}
						using (Pen pen3 = new Pen(Color.FromArgb((int)(150f * num22), 8, 12, 24), 1.8f * _dpi))
						{
							pen3.LineJoin = LineJoin.Round;
							g.DrawPath(pen3, graphicsPath4);
						}
						Color color = Color.FromArgb((int)(255f * num22), 255, 253, 248);
						Color color2 = Color.FromArgb((int)(250f * num22), (byte)(215 + themeAccent2.R * 40 / 255), (byte)(215 + themeAccent2.G * 40 / 255), (byte)(215 + themeAccent2.B * 40 / 255));
						RectangleF rect3 = RectangleF.Inflate(bounds2, 2f, 4f);
						using (LinearGradientBrush brush = new LinearGradientBrush(rect3, color, color2, LinearGradientMode.Vertical))
						{
							g.FillPath(brush, graphicsPath4);
						}
						float num27 = (elapsed - 0.7f - (float)i * 0.25f) % 2.8f;
						if (elapsed > 0.7f + (float)i * 0.25f && num27 >= 0f && num27 < 1.55f)
						{
							float num28 = num27 / 1.55f;
							float num29 = bounds2.Left - bounds2.Width * 0.2f + num28 * (bounds2.Width * 1.4f);
							float num30 = Math.Max(60f * _dpi, bounds2.Width * 0.24f);
							RectangleF rect4 = new RectangleF(num29, bounds2.Top - 4f, num30, bounds2.Height + 8f);
							GraphicsState gstate = g.Save();
							g.SetClip(graphicsPath4);
							using (LinearGradientBrush linearGradientBrush = new LinearGradientBrush(rect4, Color.Transparent, Color.Transparent, 18f))
							{
								ColorBlend colorBlend = new ColorBlend();
								colorBlend.Positions = new float[3] { 0f, 0.5f, 1f };
								colorBlend.Colors = new Color[3]
								{
									Color.FromArgb(0, 255, 255, 255),
									Color.FromArgb((int)(140f * num22), 255, 255, 255),
									Color.FromArgb(0, 255, 255, 255)
								};
								linearGradientBrush.InterpolationColors = colorBlend;
								g.FillRectangle(linearGradientBrush, rect4);
							}
							g.Restore(gstate);
						}
					}
				}
			}
			float num31 = num13 + num10 + 22f * _dpi;
			using (Font font = new Font(_subFontName, 14f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
			{
				using (StringFormat stringFormat = new StringFormat())
				{
					stringFormat.Alignment = StringAlignment.Center;
					stringFormat.LineAlignment = StringAlignment.Center;
					string s = "·  " + _dateCaption + "  ·";
					float num32 = g.MeasureString(s, font).Width * 0.5f + 10f * _dpi;
					float num33 = Math.Max(num32 + 40f * _dpi, num18 * 0.55f);
					DrawFadingHairline(g, num11 - num33, num31, num11 - num32, num31, themeAccent2, num4 * 0.65f, true, _dpi);
					DrawFadingHairline(g, num11 + num32, num31, num11 + num33, num31, themeAccent, num4 * 0.65f, false, _dpi);
					using (SolidBrush brush2 = new SolidBrush(Color.FromArgb((int)(135f * num4), 6, 10, 20)))
					{
						using (SolidBrush brush3 = new SolidBrush(Color.FromArgb((int)(218f * num4), (byte)(210 + themeAccent.R * 45 / 255), (byte)(210 + themeAccent.G * 45 / 255), (byte)(210 + themeAccent.B * 45 / 255))))
						{
							g.DrawString(s, font, brush2, num11, num31 + 1.5f * _dpi, stringFormat);
							g.DrawString(s, font, brush3, num11, num31, stringFormat);
						}
					}
				}
			}
		}

		private static void DrawFadingHairline(Graphics g, float x1, float y1, float x2, float y2, Color col, float alpha, bool fadeFromLeft, float dpi)
		{
			if (Math.Abs(x2 - x1) < 4f || alpha <= 0.02f)
			{
				return;
			}
			Color color = (fadeFromLeft ? Color.FromArgb(0, col) : Color.FromArgb((int)(210f * alpha), col));
			Color color2 = (fadeFromLeft ? Color.FromArgb((int)(210f * alpha), col) : Color.FromArgb(0, col));
			using (LinearGradientBrush brush = new LinearGradientBrush(new PointF(x1, y1), new PointF(x2, y2), color, color2))
			{
				using (Pen pen = new Pen(brush, Math.Max(1.2f, 1.35f * dpi)))
				{
					g.DrawLine(pen, x1, y1, x2, y2);
				}
			}
		}

		private static void DrawDiamondStar(Graphics g, float cx, float cy, float r, Color col, float alpha)
		{
			int num = Math.Max(0, Math.Min(255, (int)(235f * alpha)));
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(num / 3, col)))
			{
				g.FillEllipse(brush, cx - r * 1.4f, cy - r * 1.4f, r * 2.8f, r * 2.8f);
			}
			PointF[] points = new PointF[8]
			{
				new PointF(cx, cy - r),
				new PointF(cx + r * 0.28f, cy - r * 0.28f),
				new PointF(cx + r, cy),
				new PointF(cx + r * 0.28f, cy + r * 0.28f),
				new PointF(cx, cy + r),
				new PointF(cx - r * 0.28f, cy + r * 0.28f),
				new PointF(cx - r, cy),
				new PointF(cx - r * 0.28f, cy - r * 0.28f)
			};
			using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(num, 255, 253, 245)))
			{
				g.FillPolygon(brush2, points);
			}
		}

		private void DrawAuroraCurtains(Graphics g, float elapsed, float env)
		{
			Color[] array = new Color[4]
			{
				Color.FromArgb(46, 242, 188),
				Color.FromArgb(56, 206, 255),
				Color.FromArgb(164, 126, 255),
				Color.FromArgb(72, 236, 212)
			};
			for (int i = 0; i < 6; i++)
			{
				float num = (float)i * 1.35f;
				float num2 = (float)_w * (0.12f + (float)i * 0.16f) + (float)Math.Sin(elapsed * (0.42f + (float)i * 0.07f) + num) * ((float)_w * 0.08f);
				float num3 = (float)_h * (0.16f + (float)(i % 3) * 0.075f) + (float)Math.Cos(elapsed * (0.35f + (float)i * 0.06f) + num) * ((float)_h * 0.045f);
				float num4 = (float)_w * (0.28f + (float)(i % 2) * 0.09f);
				float num5 = (float)_h * (0.18f + (float)(i % 3) * 0.05f);
				float num6 = 0.65f + 0.35f * (float)Math.Sin(elapsed * 1.15f + num);
				int num7 = Math.Max(0, Math.Min(255, (int)(64f * env * num6)));
				if (num7 < 4)
				{
					continue;
				}
				Color baseColor = array[i % array.Length];
				RectangleF rect = new RectangleF(num2 - num4, num3 - num5, num4 * 2f, num5 * 2f);
				using (GraphicsPath graphicsPath = new GraphicsPath())
				{
					graphicsPath.AddEllipse(rect);
					using (PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath))
					{
						pathGradientBrush.CenterPoint = new PointF(num2, num3);
						pathGradientBrush.CenterColor = Color.FromArgb(num7, baseColor);
						pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, baseColor) };
						g.FillPath(pathGradientBrush, graphicsPath);
					}
				}
			}
		}

		private static void DrawAuroraMote(Graphics g, Mote m, int a, float elapsed)
		{
			float num = 0.55f + 0.45f * (float)Math.Sin(elapsed * m.PulseFreq + m.Phase);
			int num2 = Math.Max(0, Math.Min(255, (int)((float)a * num)));
			float size = m.Size;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(num2 / 4, m.Color)))
			{
				using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(num2, Color.White)))
				{
					g.FillEllipse(brush, m.X - size * 1.4f, m.Y - size * 1.4f, size * 2.8f, size * 2.8f);
					g.FillEllipse(brush2, m.X - size * 0.38f, m.Y - size * 0.38f, size * 0.76f, size * 0.76f);
				}
			}
		}

		private static void DrawFirefly(Graphics g, Mote m, int a, float elapsed)
		{
			float num = 0.5f + 0.5f * (float)Math.Sin(elapsed * m.PulseFreq + m.Phase);
			float num2 = 0.25f + 0.75f * (num * num);
			int num3 = Math.Max(0, Math.Min(255, (int)((float)a * num2)));
			if (num3 < 6)
			{
				return;
			}
			float num4 = m.Size * (0.85f + 0.35f * num);
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(num3 / 6, m.Color)))
			{
				g.FillEllipse(brush, m.X - m.Vx * 0.06f - num4 * 0.8f, m.Y - m.Vy * 0.06f - num4 * 0.8f, num4 * 1.6f, num4 * 1.6f);
			}
			using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(num3 / 5, m.Color)))
			{
				using (SolidBrush brush3 = new SolidBrush(Color.FromArgb((int)((float)num3 * 0.48f), m.Color)))
				{
					using (SolidBrush brush4 = new SolidBrush(Color.FromArgb(num3, 255, 254, 232)))
					{
						g.FillEllipse(brush2, m.X - num4 * 2f, m.Y - num4 * 2f, num4 * 4f, num4 * 4f);
						g.FillEllipse(brush3, m.X - num4 * 1f, m.Y - num4 * 1f, num4 * 2f, num4 * 2f);
						g.FillEllipse(brush4, m.X - num4 * 0.36f, m.Y - num4 * 0.36f, num4 * 0.72f, num4 * 0.72f);
					}
				}
			}
		}

		private static void DrawDandelionOrBokeh(Graphics g, Mote m, int a)
		{
			if (m.Variant == 2)
			{
				float size = m.Size;
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(a / 2, m.Color)))
				{
					using (Pen pen = new Pen(Color.FromArgb((int)((float)a * 0.72f), 255, 248, 210), 1.2f))
					{
						g.FillEllipse(brush, m.X - size, m.Y - size, size * 2f, size * 2f);
						g.DrawEllipse(pen, m.X - size, m.Y - size, size * 2f, size * 2f);
						return;
					}
				}
			}
			GraphicsState gstate = g.Save();
			g.TranslateTransform(m.X, m.Y);
			g.RotateTransform(m.Angle);
			float size2 = m.Size;
			using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(a / 5, m.Color)))
			{
				g.FillEllipse(brush2, (0f - size2) * 0.75f, (0f - size2) * 1.15f, size2 * 1.5f, size2 * 1.2f);
			}
			using (Pen pen2 = new Pen(Color.FromArgb((int)((float)a * 0.88f), 245, 230, 195), Math.Max(1.2f, size2 * 0.06f)))
			{
				pen2.StartCap = LineCap.Round;
				pen2.EndCap = LineCap.Round;
				g.DrawLine(pen2, 0f, size2 * 0.55f, 0f, (0f - size2) * 0.45f);
			}
			using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(a, 235, 175, 72)))
			{
				g.FillEllipse(brush3, (0f - size2) * 0.11f, size2 * 0.4f, size2 * 0.22f, size2 * 0.35f);
			}
			using (Pen pen3 = new Pen(Color.FromArgb(a, 255, 252, 240), Math.Max(1.1f, size2 * 0.055f)))
			{
				pen3.EndCap = LineCap.Round;
				for (int i = -3; i <= 3; i++)
				{
					double num = (-90.0 + (double)i * 21.0) * Math.PI / 180.0;
					float num2 = size2 * (0.62f - (float)Math.Abs(i) * 0.045f);
					g.DrawLine(pen3, 0f, (0f - size2) * 0.45f, (float)Math.Cos(num) * num2, (0f - size2) * 0.45f + (float)Math.Sin(num) * num2);
				}
			}
			g.Restore(gstate);
		}

		private static void DrawPrismBubble(Graphics g, Mote m, int a, float elapsed)
		{
			float size = m.Size;
			float num = 1f + 0.045f * (float)Math.Sin(elapsed * 3.8f + m.Phase);
			float num2 = size * num;
			float num3 = size / num;
			RectangleF rect = new RectangleF(m.X - num2, m.Y - num3, num2 * 2f, num3 * 2f);
			using (LinearGradientBrush brush = new LinearGradientBrush(rect, Color.FromArgb(a / 6, m.Color), Color.FromArgb(a / 6, m.Color2), 45f))
			{
				g.FillEllipse(brush, rect);
			}
			using (LinearGradientBrush brush2 = new LinearGradientBrush(rect, Color.FromArgb((int)((float)a * 0.88f), m.Color), Color.FromArgb((int)((float)a * 0.88f), m.Color2), 135f))
			{
				using (Pen pen = new Pen(brush2, Math.Max(1.5f, size * 0.08f)))
				{
					g.DrawEllipse(pen, rect);
				}
			}
			RectangleF rect2 = new RectangleF(m.X - num2 * 0.68f, m.Y - num3 * 0.68f, num2 * 1.36f, num3 * 1.36f);
			using (Pen pen2 = new Pen(Color.FromArgb(Math.Min(255, (int)((float)a * 0.92f)), Color.White), Math.Max(1.6f, size * 0.1f)))
			{
				pen2.StartCap = LineCap.Round;
				pen2.EndCap = LineCap.Round;
				g.DrawArc(pen2, rect2, 200f, 52f);
			}
			float num4 = Math.Max(1.8f, size * 0.13f);
			using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(a / 2, Color.White)))
			{
				g.FillEllipse(brush3, m.X + num2 * 0.34f, m.Y + num3 * 0.36f, num4, num4);
			}
		}

		private static void DrawButterfly(Graphics g, Mote m, int a, float elapsed)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(m.X, m.Y);
			float num = (float)(Math.Atan2(m.Vy, m.Vx) * 180.0 / Math.PI) + 90f;
			g.RotateTransform(num * 0.45f);
			float num2 = 0.28f + 0.72f * Math.Abs((float)Math.Cos(elapsed * m.PulseFreq + m.Phase));
			float size = m.Size;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(a / 5, m.Color)))
			{
				g.FillEllipse(brush, (0f - size) * 1.1f, (0f - size) * 0.9f, size * 2.2f, size * 1.8f);
			}
			for (int i = -1; i <= 1; i += 2)
			{
				GraphicsState gstate2 = g.Save();
				g.ScaleTransform((float)i * num2, 1f);
				using (GraphicsPath graphicsPath = new GraphicsPath())
				{
					graphicsPath.AddBezier(0f, (0f - size) * 0.05f, size * 0.35f, (0f - size) * 0.95f, size * 1.25f, (0f - size) * 0.78f, size * 0.92f, (0f - size) * 0.02f);
					graphicsPath.AddBezier(size * 0.92f, (0f - size) * 0.02f, size * 0.65f, size * 0.16f, size * 0.25f, size * 0.12f, 0f, (0f - size) * 0.05f);
					graphicsPath.CloseFigure();
					using (LinearGradientBrush brush2 = new LinearGradientBrush(new RectangleF(0f, 0f - size, size * 1.3f, size * 1.2f), Color.FromArgb(a, m.Color), Color.FromArgb((int)((float)a * 0.85f), m.Color2), 35f))
					{
						using (Pen pen = new Pen(Color.FromArgb(Math.Min(255, (int)((float)a * 0.9f)), Color.White), 1.1f))
						{
							g.FillPath(brush2, graphicsPath);
							g.DrawPath(pen, graphicsPath);
						}
					}
				}
				using (GraphicsPath graphicsPath2 = new GraphicsPath())
				{
					graphicsPath2.AddBezier(0f, size * 0.05f, size * 0.68f, size * 0.1f, size * 0.78f, size * 0.8f, size * 0.26f, size * 0.72f);
					graphicsPath2.AddBezier(size * 0.26f, size * 0.72f, size * 0.06f, size * 0.56f, 0f, size * 0.32f, 0f, size * 0.05f);
					graphicsPath2.CloseFigure();
					using (SolidBrush brush3 = new SolidBrush(Color.FromArgb((int)((float)a * 0.82f), m.Color2)))
					{
						g.FillPath(brush3, graphicsPath2);
					}
				}
				g.Restore(gstate2);
			}
			using (SolidBrush brush4 = new SolidBrush(Color.FromArgb(a, 255, 255, 245)))
			{
				g.FillEllipse(brush4, (0f - size) * 0.09f, (0f - size) * 0.34f, size * 0.18f, size * 0.72f);
			}
			g.Restore(gstate);
		}

		private void DrawMorningSunbeams(Graphics g, float elapsed, float env)
		{
			float num = (float)(-_w) * 0.08f;
			float num2 = (float)(-_h) * 0.12f;
			float num3 = (float)Math.Sqrt(_w * _w + _h * _h) * 1.18f;
			float num4 = (float)_h * 0.42f;
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddEllipse(num - num4, num2 - num4, num4 * 2f, num4 * 2f);
				using (PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath))
				{
					pathGradientBrush.CenterColor = Color.FromArgb(Math.Max(0, Math.Min(255, (int)(92f * env))), 254, 240, 158);
					pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, 251, 191, 36) };
					g.FillPath(pathGradientBrush, graphicsPath);
				}
			}
			for (int i = 0; i < 7; i++)
			{
				float num5 = 14f + (float)i * 10.5f + (float)Math.Sin(elapsed * (0.45f + (float)i * 0.08f) + (float)i) * 2.4f;
				float num6 = 2.8f + (float)(i % 3) * 1.4f;
				double num7 = (double)(num5 - num6) * Math.PI / 180.0;
				double num8 = (double)(num5 + num6) * Math.PI / 180.0;
				float num9 = 0.62f + 0.38f * (float)Math.Sin(elapsed * 1.4f + (float)i * 1.3f);
				int num10 = Math.Max(0, Math.Min(255, (int)(62f * env * num9)));
				if (num10 < 3)
				{
					continue;
				}
				PointF pointF = new PointF(num, num2);
				PointF pointF2 = new PointF(num + (float)Math.Cos(num7) * num3, num2 + (float)Math.Sin(num7) * num3);
				PointF pointF3 = new PointF(num + (float)Math.Cos(num8) * num3, num2 + (float)Math.Sin(num8) * num3);
				using (GraphicsPath graphicsPath2 = new GraphicsPath())
				{
					graphicsPath2.AddPolygon(new PointF[3] { pointF, pointF2, pointF3 });
					using (LinearGradientBrush brush = new LinearGradientBrush(pointF, new PointF((pointF2.X + pointF3.X) * 0.5f, (pointF2.Y + pointF3.Y) * 0.5f), Color.FromArgb(num10, 255, 204, 72), Color.FromArgb(0, 245, 158, 11)))
					{
						g.FillPath(brush, graphicsPath2);
					}
				}
			}
		}

		private static void DrawSunbeamMote(Graphics g, Mote m, int a, float elapsed)
		{
			float num = 0.45f + 0.55f * (float)Math.Sin(elapsed * m.PulseFreq + m.Phase);
			int num2 = Math.Max(0, Math.Min(255, (int)((float)a * num)));
			float size = m.Size;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(num2 / 4, m.Color)))
			{
				using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(num2, 255, 252, 232)))
				{
					g.FillEllipse(brush, m.X - size * 1.3f, m.Y - size * 1.3f, size * 2.6f, size * 2.6f);
					g.FillEllipse(brush2, m.X - size * 0.45f, m.Y - size * 0.45f, size * 0.9f, size * 0.9f);
				}
			}
		}

		private static void DrawFeather(Graphics g, Mote m, int a, float elapsed)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(m.X, m.Y);
			g.RotateTransform(m.Angle + (float)Math.Sin(elapsed * 2.2f + m.Phase) * 20f);
			float size = m.Size;
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddBezier(0f, (0f - size) * 0.85f, size * 0.44f, (0f - size) * 0.45f, size * 0.38f, size * 0.35f, 0f, size * 0.72f);
				graphicsPath.AddBezier(0f, size * 0.72f, (0f - size) * 0.38f, size * 0.35f, (0f - size) * 0.44f, (0f - size) * 0.45f, 0f, (0f - size) * 0.85f);
				graphicsPath.CloseFigure();
				using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF((0f - size) * 0.5f, (0f - size) * 0.9f, size, size * 1.7f), Color.FromArgb(a, m.Color), Color.FromArgb((int)((float)a * 0.88f), m.Color2), LinearGradientMode.Vertical))
				{
					using (Pen pen = new Pen(Color.FromArgb((int)((float)a * 0.75f), Color.White), 1f))
					{
						g.FillPath(brush, graphicsPath);
						g.DrawPath(pen, graphicsPath);
					}
				}
			}
			using (Pen pen2 = new Pen(Color.FromArgb(Math.Min(255, (int)((float)a * 0.95f)), Color.White), Math.Max(1.2f, size * 0.055f)))
			{
				pen2.StartCap = LineCap.Round;
				pen2.EndCap = LineCap.Round;
				g.DrawBezier(pen2, 0f, (0f - size) * 0.82f, size * 0.06f, (0f - size) * 0.1f, (0f - size) * 0.04f, size * 0.5f, 0f, size * 1.02f);
			}
			g.Restore(gstate);
		}

		private static void DrawSkyLantern(Graphics g, Mote m, int a, float elapsed)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(m.X, m.Y);
			g.RotateTransform((float)Math.Sin(elapsed * 1.3f + m.Phase) * 6f);
			float num = m.Size * 0.78f;
			float num2 = m.Size * 1.05f;
			float num3 = 0.82f + 0.18f * (float)Math.Sin(elapsed * 6.5f + m.Phase * 2f);
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(Math.Max(0, (int)((float)a * 0.22f * num3)), m.Color)))
			{
				g.FillEllipse(brush, (0f - num) * 1.25f, (0f - num2) * 0.95f, num * 2.5f, num2 * 2.1f);
			}
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddBezier((0f - num) * 0.34f, num2 * 0.5f, (0f - num) * 0.62f, num2 * 0.05f, (0f - num) * 0.58f, (0f - num2) * 0.45f, 0f, (0f - num2) * 0.55f);
				graphicsPath.AddBezier(0f, (0f - num2) * 0.55f, num * 0.58f, (0f - num2) * 0.45f, num * 0.62f, num2 * 0.05f, num * 0.34f, num2 * 0.5f);
				graphicsPath.CloseFigure();
				using (LinearGradientBrush brush2 = new LinearGradientBrush(new RectangleF((0f - num) * 0.65f, (0f - num2) * 0.6f, num * 1.3f, num2 * 1.2f), Color.FromArgb((int)((float)a * 0.9f), m.Color), Color.FromArgb(a, m.Color2), LinearGradientMode.Vertical))
				{
					using (Pen pen = new Pen(Color.FromArgb((int)((float)a * 0.85f), 255, 232, 168), 1.1f))
					{
						g.FillPath(brush2, graphicsPath);
						g.DrawPath(pen, graphicsPath);
					}
				}
			}
			float num4 = num * 0.24f * num3;
			using (SolidBrush brush3 = new SolidBrush(Color.FromArgb((int)((float)a * 0.75f), 254, 240, 138)))
			{
				using (SolidBrush brush4 = new SolidBrush(Color.FromArgb(a, 255, 255, 245)))
				{
					g.FillEllipse(brush3, (0f - num4) * 1.5f, num2 * 0.26f - num4 * 1.2f, num4 * 3f, num4 * 2.4f);
					g.FillEllipse(brush4, (0f - num4) * 0.6f, num2 * 0.3f - num4 * 0.6f, num4 * 1.2f, num4 * 1.2f);
				}
			}
			g.Restore(gstate);
		}

		private static void DrawMapleLeaf(Graphics g, Mote m, int a, float elapsed)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(m.X, m.Y);
			g.RotateTransform(m.Angle);
			float sy = 0.45f + 0.55f * Math.Abs((float)Math.Cos(elapsed * 2.4f + m.Phase));
			g.ScaleTransform(1f, sy);
			float num = m.Size * 0.62f;
			PointF[] points = new PointF[14]
			{
				new PointF(0f, (0f - num) * 1.25f),
				new PointF(num * 0.28f, (0f - num) * 0.55f),
				new PointF(num * 0.92f, (0f - num) * 0.78f),
				new PointF(num * 0.56f, (0f - num) * 0.14f),
				new PointF(num * 1.1f, num * 0.14f),
				new PointF(num * 0.42f, num * 0.42f),
				new PointF(num * 0.55f, num * 0.85f),
				new PointF(0f, num * 0.52f),
				new PointF((0f - num) * 0.55f, num * 0.85f),
				new PointF((0f - num) * 0.42f, num * 0.42f),
				new PointF((0f - num) * 1.1f, num * 0.14f),
				new PointF((0f - num) * 0.56f, (0f - num) * 0.14f),
				new PointF((0f - num) * 0.92f, (0f - num) * 0.78f),
				new PointF((0f - num) * 0.28f, (0f - num) * 0.55f)
			};
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddPolygon(points);
				using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF((0f - num) * 1.2f, (0f - num) * 1.3f, num * 2.4f, num * 2.2f), Color.FromArgb(a, m.Color), Color.FromArgb(a, m.Color2), 45f))
				{
					using (Pen pen = new Pen(Color.FromArgb((int)((float)a * 0.6f), 255, 240, 200), 1f))
					{
						g.FillPath(brush, graphicsPath);
						g.DrawPath(pen, graphicsPath);
					}
				}
			}
			using (Pen pen2 = new Pen(Color.FromArgb((int)((float)a * 0.72f), 255, 232, 185), Math.Max(1f, num * 0.07f)))
			{
				g.DrawLine(pen2, 0f, num * 1.05f, 0f, (0f - num) * 0.95f);
				g.DrawLine(pen2, 0f, num * 0.2f, num * 0.72f, (0f - num) * 0.45f);
				g.DrawLine(pen2, 0f, num * 0.2f, (0f - num) * 0.72f, (0f - num) * 0.45f);
			}
			g.Restore(gstate);
		}

		private void DrawConstellationLines(Graphics g, float env)
		{
			float num = 175f * _dpi;
			float num2 = num * num;
			for (int i = 0; i < _motes.Length; i++)
			{
				Mote mote = _motes[i];
				for (int j = i + 1; j < _motes.Length; j++)
				{
					Mote mote2 = _motes[j];
					float num3 = mote.X - mote2.X;
					float num4 = mote.Y - mote2.Y;
					float num5 = num3 * num3 + num4 * num4;
					if (!(num5 < num2))
					{
						continue;
					}
					float num6 = 1f - (float)Math.Sqrt(num5) / num;
					int num7 = Math.Max(0, Math.Min(255, (int)(num6 * num6 * 125f * env)));
					if (num7 >= 6)
					{
						using (Pen pen = new Pen(Color.FromArgb(num7, 148, 210, 255), Math.Max(1f, 1.15f * _dpi)))
						{
							g.DrawLine(pen, mote.X, mote.Y, mote2.X, mote2.Y);
						}
					}
				}
			}
		}

		private static void DrawConstellationStar(Graphics g, Mote m, int a, float elapsed)
		{
			float num = 0.55f + 0.45f * (float)Math.Sin(elapsed * m.PulseFreq + m.Phase);
			int num2 = Math.Max(0, Math.Min(255, (int)((float)a * num)));
			float size = m.Size;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(num2 / 4, m.Color)))
			{
				using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(num2, Color.White)))
				{
					g.FillEllipse(brush, m.X - size * 1.8f, m.Y - size * 1.8f, size * 3.6f, size * 3.6f);
					g.FillEllipse(brush2, m.X - size * 0.45f, m.Y - size * 0.45f, size * 0.9f, size * 0.9f);
				}
			}
			if (size > 5.5f)
			{
				using (Pen pen = new Pen(Color.FromArgb((int)((float)num2 * 0.7f), m.Color), 1.1f))
				{
					g.DrawLine(pen, m.X - size * 1.9f, m.Y, m.X + size * 1.9f, m.Y);
					g.DrawLine(pen, m.X, m.Y - size * 1.9f, m.X, m.Y + size * 1.9f);
				}
			}
		}

		private static void DrawRainRipple(Graphics g, Mote m, int a)
		{
			float num = m.Life / Math.Max(0.1f, m.MaxLife);
			if (num < 0f || num > 1f)
			{
				return;
			}
			if (num < 0.14f)
			{
				float num2 = num / 0.14f;
				float num3 = (1f - num2) * m.Size * 1.6f;
				int alpha = (int)((float)a * num2);
				using (Pen pen = new Pen(Color.FromArgb(alpha, m.Color), 1.8f))
				{
					pen.StartCap = LineCap.Round;
					pen.EndCap = LineCap.Round;
					g.DrawLine(pen, m.X, m.Y - num3 - 16f, m.X, m.Y - num3);
					return;
				}
			}
			float num4 = (num - 0.14f) / 0.86f;
			float num5 = 1f - (1f - num4) * (1f - num4);
			float num6 = (1f - num4) * (1f - num4 * 0.35f);
			int num7 = Math.Max(0, Math.Min(255, (int)((float)a * num6)));
			if (num7 < 5)
			{
				return;
			}
			float num8 = m.Size * num5;
			float num9 = num8 * 0.56f;
			using (Pen pen2 = new Pen(Color.FromArgb(num7, m.Color), 1.8f))
			{
				g.DrawEllipse(pen2, m.X - num8, m.Y - num9, num8 * 2f, num9 * 2f);
			}
			if (!(num4 > 0.16f))
			{
				return;
			}
			float num10 = num8 * 0.64f;
			float num11 = num9 * 0.64f;
			using (Pen pen3 = new Pen(Color.FromArgb((int)((float)num7 * 0.62f), 224, 248, 255), 1.2f))
			{
				g.DrawEllipse(pen3, m.X - num10, m.Y - num11, num10 * 2f, num11 * 2f);
			}
		}

		private static void DrawOrigamiCrane(Graphics g, Mote m, int a, float elapsed)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(m.X, m.Y);
			float num = (float)(Math.Atan2(m.Vy, m.Vx) * 180.0 / Math.PI);
			g.RotateTransform(num * 0.55f);
			float size = m.Size;
			float num2 = (float)Math.Sin(elapsed * m.PulseFreq + m.Phase) * size * 0.42f;
			PointF[] points = new PointF[3]
			{
				new PointF((0f - size) * 0.18f, (0f - size) * 0.05f),
				new PointF(size * 0.25f, (0f - size) * 0.1f),
				new PointF((0f - size) * 0.12f, (0f - size) * 0.88f + num2 * 0.65f)
			};
			using (SolidBrush brush = new SolidBrush(Color.FromArgb((int)((float)a * 0.78f), m.Color2)))
			{
				g.FillPolygon(brush, points);
			}
			PointF[] points2 = new PointF[8]
			{
				new PointF((0f - size) * 0.92f, (0f - size) * 0.42f),
				new PointF((0f - size) * 0.3f, size * 0.12f),
				new PointF(size * 0.42f, size * 0.18f),
				new PointF(size * 0.78f, (0f - size) * 0.36f),
				new PointF(size * 1.02f, (0f - size) * 0.24f),
				new PointF(size * 0.62f, (0f - size) * 0.08f),
				new PointF(size * 0.18f, (0f - size) * 0.1f),
				new PointF((0f - size) * 0.32f, (0f - size) * 0.05f)
			};
			using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(a, m.Color)))
			{
				using (Pen pen = new Pen(Color.FromArgb((int)((float)a * 0.8f), Color.White), 1f))
				{
					g.FillPolygon(brush2, points2);
					g.DrawPolygon(pen, points2);
				}
			}
			PointF[] points3 = new PointF[3]
			{
				new PointF((0f - size) * 0.22f, size * 0.02f),
				new PointF(size * 0.36f, size * 0.06f),
				new PointF((0f - size) * 0.25f, (0f - size) * 0.72f - num2)
			};
			using (LinearGradientBrush brush3 = new LinearGradientBrush(new RectangleF(0f - size, (0f - size) * 1.2f, size * 2f, size * 1.6f), Color.FromArgb(a, m.Color2), Color.FromArgb(a, m.Color), 45f))
			{
				using (Pen pen2 = new Pen(Color.FromArgb((int)((float)a * 0.85f), Color.White), 1f))
				{
					g.FillPolygon(brush3, points3);
					g.DrawPolygon(pen2, points3);
				}
			}
			g.Restore(gstate);
		}

		private static void DrawBokehRing(Graphics g, Mote m, int a, float elapsed)
		{
			float num = 0.65f + 0.35f * (float)Math.Sin(elapsed * m.PulseFreq + m.Phase);
			int num2 = Math.Max(0, Math.Min(255, (int)((float)a * num)));
			float size = m.Size;
			RectangleF rect = new RectangleF(m.X - size, m.Y - size, size * 2f, size * 2f);
			if (m.Variant == 0)
			{
				PointF[] array = new PointF[6];
				for (int i = 0; i < 6; i++)
				{
					double num3 = ((double)i * 60.0 + (double)m.Phase * 20.0) * Math.PI / 180.0;
					array[i] = new PointF(m.X + (float)Math.Cos(num3) * size, m.Y + (float)Math.Sin(num3) * size);
				}
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(num2 / 4, m.Color)))
				{
					using (Pen pen = new Pen(Color.FromArgb((int)((float)num2 * 0.85f), m.Color), Math.Max(1.6f, size * 0.08f)))
					{
						g.FillPolygon(brush, array);
						g.DrawPolygon(pen, array);
						return;
					}
				}
			}
			using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(num2 / 5, m.Color)))
			{
				using (Pen pen2 = new Pen(Color.FromArgb((int)((float)num2 * 0.82f), m.Color), Math.Max(1.8f, size * 0.09f)))
				{
					using (Pen pen3 = new Pen(Color.FromArgb((int)((float)num2 * 0.48f), m.Color2), Math.Max(1f, size * 0.05f)))
					{
						g.FillEllipse(brush2, rect);
						g.DrawEllipse(pen2, rect);
						g.DrawEllipse(pen3, RectangleF.Inflate(rect, (0f - size) * 0.16f, (0f - size) * 0.16f));
					}
				}
			}
		}

		private static void DrawLotusBlossom(Graphics g, Mote m, int a, float elapsed)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(m.X, m.Y);
			g.RotateTransform(m.Angle);
			float size = m.Size;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(a / 5, m.Color)))
			{
				g.FillEllipse(brush, (0f - size) * 1.15f, (0f - size) * 0.85f, size * 2.3f, size * 1.7f);
			}
			float[] array = new float[5] { -54f, 54f, -26f, 26f, 0f };
			float[] array2 = new float[5] { 0.84f, 0.84f, 0.94f, 0.94f, 1.05f };
			for (int i = 0; i < array.Length; i++)
			{
				GraphicsState gstate2 = g.Save();
				g.RotateTransform(array[i]);
				float num = size * array2[i];
				float num2 = num * 0.44f;
				using (GraphicsPath graphicsPath = new GraphicsPath())
				{
					graphicsPath.AddBezier(0f, size * 0.28f, num2, size * 0.05f, num2 * 0.95f, (0f - num) * 0.55f, 0f, 0f - num);
					graphicsPath.AddBezier(0f, 0f - num, (0f - num2) * 0.95f, (0f - num) * 0.55f, 0f - num2, size * 0.05f, 0f, size * 0.28f);
					graphicsPath.CloseFigure();
					using (LinearGradientBrush brush2 = new LinearGradientBrush(new RectangleF(0f - num2, 0f - num, num2 * 2f, num + size * 0.3f), Color.FromArgb(a, m.Color2), Color.FromArgb((int)((float)a * 0.88f), m.Color), LinearGradientMode.Vertical))
					{
						using (Pen pen = new Pen(Color.FromArgb((int)((float)a * 0.72f), Color.White), 0.9f))
						{
							g.FillPath(brush2, graphicsPath);
							g.DrawPath(pen, graphicsPath);
						}
					}
				}
				g.Restore(gstate2);
			}
			float num3 = size * 0.22f;
			using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(a, 254, 240, 138)))
			{
				g.FillEllipse(brush3, 0f - num3, size * 0.06f - num3 * 0.6f, num3 * 2f, num3 * 1.3f);
			}
			g.Restore(gstate);
		}

		private void DrawMusicalStaffWave(Graphics g, float elapsed, float env)
		{
			int num = 32;
			float num2 = (float)_w / (float)num;
			int num3 = Math.Max(0, Math.Min(255, (int)(34f * env)));
			if (num3 < 3)
			{
				return;
			}
			for (int i = -2; i <= 2; i++)
			{
				PointF[] array = new PointF[num + 1];
				for (int j = 0; j <= num; j++)
				{
					float num4 = (float)j * num2;
					float num5 = (float)j / (float)num;
					float num6 = (float)_h * 0.52f + (float)i * (16f * _dpi) + (float)Math.Sin(num5 * 6.28f - elapsed * 1.1f + (float)i * 0.12f) * ((float)_h * 0.075f);
					array[j] = new PointF(num4, num6);
				}
				using (Pen pen = new Pen(Color.FromArgb(num3, 148, 195, 255), Math.Max(1f, 1.2f * _dpi)))
				{
					g.DrawCurve(pen, array);
				}
			}
		}

		private static void DrawMusicalNote(Graphics g, Mote m, int a, float elapsed)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(m.X, m.Y);
			g.RotateTransform((float)Math.Sin(elapsed * 2.4f + m.Phase) * 14f);
			float size = m.Size;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(a / 5, m.Color)))
			{
				g.FillEllipse(brush, (0f - size) * 0.8f, (0f - size) * 0.8f, size * 1.6f, size * 1.6f);
			}
			using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(a, m.Color)))
			{
				using (Pen pen = new Pen(Color.FromArgb(a, m.Color), Math.Max(1.8f, size * 0.11f)))
				{
					pen.StartCap = LineCap.Round;
					pen.EndCap = LineCap.Round;
					if (m.Variant == 0)
					{
						g.FillEllipse(brush2, (0f - size) * 0.34f, size * 0.14f, size * 0.44f, size * 0.32f);
						g.DrawLine(pen, size * 0.06f, size * 0.28f, size * 0.06f, (0f - size) * 0.58f);
						g.DrawBezier(pen, size * 0.06f, (0f - size) * 0.58f, size * 0.46f, (0f - size) * 0.42f, size * 0.44f, (0f - size) * 0.08f, size * 0.22f, size * 0.04f);
					}
					else
					{
						g.FillEllipse(brush2, (0f - size) * 0.56f, size * 0.2f, size * 0.38f, size * 0.28f);
						g.FillEllipse(brush2, size * 0.12f, size * 0.1f, size * 0.38f, size * 0.28f);
						g.DrawLine(pen, (0f - size) * 0.2f, size * 0.32f, (0f - size) * 0.2f, (0f - size) * 0.46f);
						g.DrawLine(pen, size * 0.46f, size * 0.22f, size * 0.46f, (0f - size) * 0.56f);
						using (Pen pen2 = new Pen(Color.FromArgb(a, m.Color), Math.Max(3f, size * 0.18f)))
						{
							g.DrawLine(pen2, (0f - size) * 0.2f, (0f - size) * 0.44f, size * 0.46f, (0f - size) * 0.54f);
						}
					}
				}
			}
			g.Restore(gstate);
		}

		private static void DrawGinkgoLeaf(Graphics g, Mote m, int a, float elapsed)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(m.X, m.Y);
			g.RotateTransform(m.Angle);
			float sy = 0.42f + 0.58f * Math.Abs((float)Math.Cos(elapsed * 2.8f + m.Phase));
			g.ScaleTransform(1f, sy);
			float num = m.Size * 0.65f;
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddBezier(0f, num * 0.62f, (0f - num) * 0.72f, num * 0.12f, (0f - num) * 1.12f, (0f - num) * 0.52f, (0f - num) * 0.54f, (0f - num) * 0.88f);
				graphicsPath.AddBezier((0f - num) * 0.54f, (0f - num) * 0.88f, (0f - num) * 0.22f, (0f - num) * 1.02f, (0f - num) * 0.08f, (0f - num) * 0.62f, 0f, (0f - num) * 0.42f);
				graphicsPath.AddBezier(0f, (0f - num) * 0.42f, num * 0.08f, (0f - num) * 0.62f, num * 0.22f, (0f - num) * 1.02f, num * 0.54f, (0f - num) * 0.88f);
				graphicsPath.AddBezier(num * 0.54f, (0f - num) * 0.88f, num * 1.12f, (0f - num) * 0.52f, num * 0.72f, num * 0.12f, 0f, num * 0.62f);
				graphicsPath.CloseFigure();
				using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF((0f - num) * 1.1f, 0f - num, num * 2.2f, num * 1.7f), Color.FromArgb(a, m.Color2), Color.FromArgb(a, m.Color), LinearGradientMode.Vertical))
				{
					using (Pen pen = new Pen(Color.FromArgb((int)((float)a * 0.7f), 255, 250, 215), 1f))
					{
						g.FillPath(brush, graphicsPath);
						g.DrawPath(pen, graphicsPath);
					}
				}
			}
			using (Pen pen2 = new Pen(Color.FromArgb((int)((float)a * 0.88f), 217, 152, 22), Math.Max(1.2f, num * 0.08f)))
			{
				pen2.StartCap = LineCap.Round;
				pen2.EndCap = LineCap.Round;
				g.DrawLine(pen2, 0f, num * 0.58f, num * 0.08f, num * 1.25f);
			}
			g.Restore(gstate);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (_timer != null)
				{
					_timer.Dispose();
				}
				if (_cachedLinePaths != null)
				{
					for (int i = 0; i < _cachedLinePaths.Length; i++)
					{
						try
						{
							if (_cachedLinePaths[i] != null)
							{
								_cachedLinePaths[i].Dispose();
							}
						}
						catch
						{
						}
					}
					_cachedLinePaths = null;
				}
			}
			if (_hDib != IntPtr.Zero)
			{
				if (_memDc != IntPtr.Zero && _oldObj != IntPtr.Zero)
				{
					SelectObject(_memDc, _oldObj);
				}
				DeleteObject(_hDib);
				_hDib = IntPtr.Zero;
			}
			if (_memDc != IntPtr.Zero)
			{
				DeleteDC(_memDc);
				_memDc = IntPtr.Zero;
			}
			_dibBits = IntPtr.Zero;
			base.Dispose(disposing);
		}
	}
}
