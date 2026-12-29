using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class FireworkLoveForm : Form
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

		private struct Particle
		{
			public float X;

			public float Y;

			public float PrevX;

			public float PrevY;

			public float Prev2X;

			public float Prev2Y;

			public float Vx;

			public float Vy;

			public float TargetX;

			public float TargetY;

			public float Age;

			public float Life;

			public float Delay;

			public float Radius;

			public float Drag;

			public float Gravity;

			public float Phase;

			public byte R;

			public byte G;

			public byte B;

			public byte Kind;

			public byte Crackle;
		}

		private sealed class RocketCue
		{
			public float StartTime;

			public float LaunchDur;

			public float StartX;

			public float TargetX;

			public float TargetY;

			public int PaletteId;

			public bool IsMainCenter;

			public bool Bursted;

			public float FlashAge;
		}

		private const float TotalDur = 7.4f;

		private readonly Rectangle _bounds;

		private readonly int _w;

		private readonly int _h;

		private readonly float _cx;

		private readonly float _cy;

		private readonly float _heartScale;

		private readonly Timer _timer;

		private readonly DateTime _startUtc;

		private readonly Random _rng = new Random();

		private readonly List<Particle> _particles = new List<Particle>(2600);

		private readonly List<RocketCue> _rockets = new List<RocketCue>();

		private bool _mainBursted;

		private float _mainBurstTime;

		private float _lastElapsed;

		private IntPtr _memDc = IntPtr.Zero;

		private IntPtr _hDib = IntPtr.Zero;

		private IntPtr _oldObj = IntPtr.Zero;

		private IntPtr _dibBits = IntPtr.Zero;

		private int[] _pixels;

		private readonly string _displayText;

		private ParticleTextEngine _textEngine;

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

		[DllImport("user32.dll", SetLastError = true)]
		private static extern IntPtr GetDC(IntPtr hWnd);

		[DllImport("user32.dll")]
		private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

		[DllImport("gdi32.dll", SetLastError = true)]
		private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

		[DllImport("gdi32.dll", SetLastError = true)]
		private static extern bool DeleteDC(IntPtr hdc);

		[DllImport("gdi32.dll")]
		private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

		[DllImport("gdi32.dll", SetLastError = true)]
		private static extern bool DeleteObject(IntPtr hObject);

		[DllImport("gdi32.dll", SetLastError = true)]
		private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

		[DllImport("user32.dll", SetLastError = true)]
		private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

		public FireworkLoveForm()
			: this("杜丹丹")
		{
		}

		public FireworkLoveForm(string displayText)
		{
			_displayText = (string.IsNullOrEmpty(displayText) ? "杜丹丹" : displayText);
			Rectangle rectangle = (_bounds = Screen.FromPoint(Cursor.Position).Bounds);
			_w = rectangle.Width;
			_h = rectangle.Height;
			_cx = (float)_w * 0.5f;
			_cy = (float)_h * 0.47f;
			_heartScale = Math.Max(18f, Math.Min(29.5f, (float)Math.Min(_w, _h) * 0.0255f));
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = _bounds;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			_pixels = new int[_w * _h];
			InitDibSurface();
			BuildChoreography();
			_startUtc = DateTime.UtcNow;
			_timer = new Timer();
			_timer.Interval = 16;
			_timer.Tick += OnTick;
		}

		private void BuildChoreography()
		{
			AddRocket(0f, 0.56f, (float)_w * 0.22f, (float)_w * 0.2f, (float)_h * 0.3f, 0, false);
			AddRocket(0.18f, 0.58f, (float)_w * 0.78f, (float)_w * 0.8f, (float)_h * 0.28f, 1, false);
			AddRocket(0.35f, 0.6f, (float)_w * 0.36f, (float)_w * 0.33f, (float)_h * 0.22f, 3, false);
			AddRocket(0.45f, 0.64f, _cx, _cx, _cy, 2, true);
			AddRocket(1.15f, 0.56f, (float)_w * 0.86f, (float)_w * 0.84f, (float)_h * 0.48f, 4, false);
			AddRocket(1.55f, 0.58f, (float)_w * 0.14f, (float)_w * 0.16f, (float)_h * 0.46f, 5, false);
			AddRocket(1.95f, 0.56f, (float)_w * 0.68f, (float)_w * 0.7f, (float)_h * 0.2f, 6, false);
			AddRocket(2.35f, 0.58f, (float)_w * 0.25f, (float)_w * 0.24f, (float)_h * 0.64f, 1, false);
			AddRocket(2.75f, 0.56f, (float)_w * 0.76f, (float)_w * 0.77f, (float)_h * 0.62f, 3, false);
			AddRocket(3.15f, 0.56f, (float)_w * 0.17f, (float)_w * 0.18f, (float)_h * 0.22f, 0, false);
			AddRocket(3.7f, 0.58f, (float)_w * 0.26f, (float)_w * 0.24f, (float)_h * 0.28f, 6, false);
			AddRocket(3.86f, 0.58f, (float)_w * 0.74f, (float)_w * 0.76f, (float)_h * 0.26f, 5, false);
			AddRocket(4.02f, 0.56f, (float)_w * 0.5f, (float)_w * 0.5f, (float)_h * 0.15f, 3, false);
			AddRocket(4.18f, 0.58f, (float)_w * 0.85f, (float)_w * 0.84f, (float)_h * 0.56f, 4, false);
		}

		private void AddRocket(float startTime, float dur, float sx, float tx, float ty, int paletteId, bool isMain)
		{
			RocketCue rocketCue = new RocketCue();
			rocketCue.StartTime = startTime;
			rocketCue.LaunchDur = dur;
			rocketCue.StartX = sx;
			rocketCue.TargetX = tx;
			rocketCue.TargetY = ty;
			rocketCue.PaletteId = paletteId;
			rocketCue.IsMainCenter = isMain;
			rocketCue.FlashAge = -1f;
			_rockets.Add(rocketCue);
		}

		private void InitDibSurface()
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

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			RenderFrame(0f);
			_timer.Start();
		}

		private static byte[,] GetPalette(int id)
		{
			switch (id)
			{
			case 0:
				return new byte[4, 3]
				{
					{ 56, 224, 255 },
					{ 80, 155, 255 },
					{ 185, 245, 255 },
					{ 168, 120, 255 }
				};
			case 1:
				return new byte[4, 3]
				{
					{ 216, 102, 255 },
					{ 255, 78, 196 },
					{ 255, 198, 255 },
					{ 255, 214, 118 }
				};
			case 2:
				return new byte[4, 3]
				{
					{ 255, 82, 162 },
					{ 255, 214, 108 },
					{ 255, 140, 204 },
					{ 255, 244, 205 }
				};
			case 3:
				return new byte[4, 3]
				{
					{ 255, 216, 98 },
					{ 255, 162, 64 },
					{ 255, 242, 178 },
					{ 255, 124, 72 }
				};
			case 4:
				return new byte[4, 3]
				{
					{ 52, 245, 178 },
					{ 56, 224, 255 },
					{ 190, 255, 128 },
					{ 255, 234, 132 }
				};
			case 5:
				return new byte[4, 3]
				{
					{ 255, 84, 104 },
					{ 255, 132, 178 },
					{ 255, 184, 112 },
					{ 255, 232, 210 }
				};
			default:
				return new byte[6, 3]
				{
					{ 255, 84, 148 },
					{ 255, 210, 88 },
					{ 56, 226, 255 },
					{ 84, 245, 168 },
					{ 210, 112, 255 },
					{ 255, 136, 76 }
				};
			}
		}

		private void SpawnShellBurst(RocketCue rc)
		{
			byte[,] palette = GetPalette(rc.PaletteId);
			int length = palette.GetLength(0);
			bool flag = rc.PaletteId == 3;
			int num = (rc.IsMainCenter ? 240 : (flag ? 155 : 175));
			double num2 = Math.Max(1.0, Math.Min(1.9, (double)_w / 1360.0));
			float num3 = (float)Math.Max(1.0, Math.Min(1.5, (double)_w / 1600.0));
			for (int i = 0; i < num; i++)
			{
				double num4 = _rng.NextDouble() * Math.PI * 2.0;
				double num5 = ((!((double)i < (double)num * 0.48)) ? ((!((double)i < (double)num * 0.82)) ? 0.38 : 0.68) : 1.0);
				double num6 = (flag ? (175.0 + _rng.NextDouble() * 270.0) : (200.0 + _rng.NextDouble() * 340.0));
				double num7 = num6 * num5 * num2;
				int num8 = i % length;
				Particle item = default(Particle);
				item.Kind = 0;
				item.X = rc.TargetX;
				item.Y = rc.TargetY;
				item.PrevX = rc.TargetX;
				item.PrevY = rc.TargetY;
				item.Prev2X = rc.TargetX;
				item.Prev2Y = rc.TargetY;
				item.Vx = (float)(Math.Cos(num4) * num7);
				item.Vy = (float)(Math.Sin(num4) * num7);
				item.Age = 0f;
				item.Life = (flag ? (1.55f + (float)_rng.NextDouble() * 1.15f) : (1.15f + (float)_rng.NextDouble() * 0.95f));
				item.Drag = (flag ? 1.12f : 1.55f);
				item.Gravity = (float)((flag ? 210.0 : 155.0) * num2);
				item.Radius = ((i % 6 == 0) ? 4.8f : (2.6f + (float)_rng.NextDouble() * 2f)) * num3;
				item.Phase = (float)(_rng.NextDouble() * 6.283);
				item.Crackle = ((i % 4 == 0) ? ((byte)1) : ((byte)0));
				item.R = palette[num8, 0];
				item.G = palette[num8, 1];
				item.B = palette[num8, 2];
				_particles.Add(item);
			}
		}

		private static string FormatHeartText(string raw)
		{
			if (string.IsNullOrEmpty(raw) || raw.Length <= 5 || raw.IndexOf('\n') >= 0)
			{
				return raw;
			}
			int num = raw.IndexOf("生日快乐", StringComparison.Ordinal);
			if (num > 0)
			{
				return raw.Substring(0, num) + "\n" + raw.Substring(num);
			}
			num = raw.IndexOf("快乐", StringComparison.Ordinal);
			if (num > 0)
			{
				return raw.Substring(0, num) + "\n" + raw.Substring(num);
			}
			int num2 = raw.Length / 2;
			return raw.Substring(0, num2) + "\n" + raw.Substring(num2);
		}

		private void SpawnTextAndHeartFormation()
		{
			string text = FormatHeartText(_displayText);
			string[] array = text.Split('\n');
			int num = 1;
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].Length > num)
				{
					num = array[i].Length;
				}
			}
			float fontSizePx;
			float cy;
			if (array.Length == 1)
			{
				fontSizePx = Math.Max(150f, Math.Min(218f, (float)_h * 0.152f));
				cy = _cy + 28f;
			}
			else
			{
				float num2 = _heartScale * 22.8f;
				fontSizePx = Math.Max(84f, Math.Min(136f, num2 / Math.Max(4.2f, (float)num + 0.3f)));
				cy = _cy + 48f;
			}
			_textEngine = new ParticleTextEngine(text, _w, _h, _cx, cy, fontSizePx, 0);
			for (int j = 0; j < 620; j++)
			{
				double num3 = Math.PI * 2.0 * (double)j / 620.0;
				double num4 = 16.0 * Math.Pow(Math.Sin(num3), 3.0);
				double num5 = 0.0 - (13.0 * Math.Cos(num3) - 5.0 * Math.Cos(2.0 * num3) - 2.0 * Math.Cos(3.0 * num3) - Math.Cos(4.0 * num3));
				float num6 = (float)((_rng.NextDouble() + _rng.NextDouble() - 1.0) * 20.0);
				float num7 = (float)Math.Sqrt(num4 * num4 + num5 * num5);
				float num8 = ((num7 > 0.01f) ? ((float)(num4 / (double)num7)) : 0f);
				float num9 = ((num7 > 0.01f) ? ((float)(num5 / (double)num7)) : 0f);
				float targetX = _cx + (float)(num4 * (double)_heartScale) + num8 * num6;
				float targetY = _cy + (float)(num5 * (double)_heartScale) + 20f + num9 * num6;
				double num10 = _rng.NextDouble() * Math.PI * 2.0;
				double num11 = 20.0 + _rng.NextDouble() * 140.0;
				Particle item = default(Particle);
				item.Kind = 2;
				item.X = _cx + (float)(Math.Cos(num10) * num11);
				item.Y = _cy + (float)(Math.Sin(num10) * num11);
				item.PrevX = item.X;
				item.PrevY = item.Y;
				item.Prev2X = item.X;
				item.Prev2Y = item.Y;
				item.TargetX = targetX;
				item.TargetY = targetY;
				item.Delay = 0.08f + (float)_rng.NextDouble() * 0.44f;
				item.Crackle = ((j % 19 == 0) ? ((byte)1) : ((byte)0));
				item.Radius = ((item.Crackle == 1) ? 4.4f : (2.1f + (float)_rng.NextDouble() * 1.9f));
				item.Phase = (float)num3;
				switch (j % 5)
				{
				case 0:
					item.R = byte.MaxValue;
					item.G = 72;
					item.B = 152;
					break;
				case 1:
					item.R = byte.MaxValue;
					item.G = 136;
					item.B = 198;
					break;
				case 2:
					item.R = byte.MaxValue;
					item.G = 218;
					item.B = 122;
					break;
				case 3:
					item.R = 242;
					item.G = 132;
					item.B = byte.MaxValue;
					break;
				default:
					item.R = byte.MaxValue;
					item.G = 244;
					item.B = 236;
					break;
				}
				_particles.Add(item);
			}
			for (int k = 0; k < 180; k++)
			{
				double num12 = Math.PI * 2.0 * (double)k / 180.0;
				double num13 = 16.0 * Math.Pow(Math.Sin(num12), 3.0);
				double num14 = 0.0 - (13.0 * Math.Cos(num12) - 5.0 * Math.Cos(2.0 * num12) - 2.0 * Math.Cos(3.0 * num12) - Math.Cos(4.0 * num12));
				float num15 = _heartScale * (1.05f + (float)_rng.NextDouble() * 0.13f);
				Particle item2 = default(Particle);
				item2.Kind = 2;
				item2.X = _cx;
				item2.Y = _cy;
				item2.PrevX = _cx;
				item2.PrevY = _cy;
				item2.Prev2X = _cx;
				item2.Prev2Y = _cy;
				item2.TargetX = _cx + (float)(num13 * (double)num15);
				item2.TargetY = _cy + (float)(num14 * (double)num15) + 20f;
				item2.Delay = 0.22f + (float)_rng.NextDouble() * 0.55f;
				item2.Radius = 1.8f + (float)_rng.NextDouble() * 1.5f;
				item2.Phase = (float)(num12 + 1.5);
				item2.R = byte.MaxValue;
				item2.G = 204;
				item2.B = 238;
				_particles.Add(item2);
			}
			for (int l = 0; l < 42; l++)
			{
				double num16 = Math.PI * 2.0 * (double)l / 42.0 + (_rng.NextDouble() - 0.5) * 0.1;
				double num17 = 16.0 * Math.Pow(Math.Sin(num16), 3.0);
				double num18 = 0.0 - (13.0 * Math.Cos(num16) - 5.0 * Math.Cos(2.0 * num16) - 2.0 * Math.Cos(3.0 * num16) - Math.Cos(4.0 * num16));
				float num19 = _heartScale * (0.97f + (float)_rng.NextDouble() * 0.08f);
				Particle item3 = default(Particle);
				item3.Kind = 3;
				item3.X = _cx;
				item3.Y = _cy;
				item3.PrevX = _cx;
				item3.PrevY = _cy;
				item3.Prev2X = _cx;
				item3.Prev2Y = _cy;
				item3.TargetX = _cx + (float)(num17 * (double)num19);
				item3.TargetY = _cy + (float)(num18 * (double)num19) + 20f;
				item3.Delay = 0.18f + (float)_rng.NextDouble() * 0.45f;
				item3.Radius = 9f + (float)_rng.NextDouble() * 5f;
				item3.Phase = (float)(num16 * 2.0);
				if (l % 2 == 0)
				{
					item3.R = byte.MaxValue;
					item3.G = 92;
					item3.B = 168;
				}
				else
				{
					item3.R = byte.MaxValue;
					item3.G = 206;
					item3.B = 128;
				}
				_particles.Add(item3);
			}
		}

		private void OnTick(object sender, EventArgs e)
		{
			float num = (float)(DateTime.UtcNow - _startUtc).TotalSeconds;
			float num2 = Math.Max(0.004f, Math.Min(0.045f, num - _lastElapsed));
			_lastElapsed = num;
			if (num >= 7.4f)
			{
				_timer.Stop();
				Close();
				return;
			}
			for (int i = 0; i < _rockets.Count; i++)
			{
				RocketCue rocketCue = _rockets[i];
				if (num < rocketCue.StartTime)
				{
					continue;
				}
				float num3 = num - rocketCue.StartTime;
				if (!rocketCue.Bursted)
				{
					if (num3 < rocketCue.LaunchDur)
					{
						float num4 = num3 / rocketCue.LaunchDur;
						float num5 = 1f - (1f - num4) * (1f - num4);
						float num6 = rocketCue.StartX + (rocketCue.TargetX - rocketCue.StartX) * num4;
						float num7 = (float)_h - 18f + (rocketCue.TargetY - ((float)_h - 18f)) * num5;
						byte[,] palette = GetPalette(rocketCue.PaletteId);
						for (int j = 0; j < 3; j++)
						{
							Particle item = default(Particle);
							item.Kind = 0;
							item.X = num6 + (float)(_rng.NextDouble() - 0.5) * 6f;
							item.Y = num7 + 3f;
							item.PrevX = item.X;
							item.PrevY = item.Y;
							item.Prev2X = item.X;
							item.Prev2Y = item.Y;
							item.Vx = (float)(_rng.NextDouble() - 0.5) * 46f;
							item.Vy = 42f + (float)_rng.NextDouble() * 88f;
							item.Age = 0f;
							item.Life = 0.22f + (float)_rng.NextDouble() * 0.24f;
							item.Drag = 1.6f;
							item.Gravity = 110f;
							item.Radius = 2f + (float)_rng.NextDouble() * 1.8f;
							item.Phase = (float)(_rng.NextDouble() * 6.28);
							int num8 = j % palette.GetLength(0);
							item.R = palette[num8, 0];
							item.G = palette[num8, 1];
							item.B = palette[num8, 2];
							_particles.Add(item);
						}
					}
					else
					{
						rocketCue.Bursted = true;
						rocketCue.FlashAge = 0f;
						SpawnShellBurst(rocketCue);
						if (rocketCue.IsMainCenter && !_mainBursted)
						{
							_mainBursted = true;
							_mainBurstTime = num;
							SpawnTextAndHeartFormation();
						}
					}
				}
				else if (rocketCue.FlashAge >= 0f && rocketCue.FlashAge < 0.5f)
				{
					rocketCue.FlashAge += num2;
				}
			}
			float num9 = (_mainBursted ? (num - _mainBurstTime) : (-1f));
			float num10 = ((num > 6.25f) ? ((num - 6.25f) / 1.15f) : 0f);
			if (_mainBursted && num9 > 0.5f && num10 < 0.2f)
			{
				for (int k = 0; k < 6; k++)
				{
					double num11 = ((double)num9 * 1.85 + (double)k * (Math.PI / 3.0)) % (Math.PI * 2.0);
					double num12 = 16.0 * Math.Pow(Math.Sin(num11), 3.0);
					double num13 = 0.0 - (13.0 * Math.Cos(num11) - 5.0 * Math.Cos(2.0 * num11) - 2.0 * Math.Cos(3.0 * num11) - Math.Cos(4.0 * num11));
					Particle item2 = default(Particle);
					item2.Kind = 0;
					item2.X = _cx + (float)(num12 * (double)_heartScale);
					item2.Y = _cy + (float)(num13 * (double)_heartScale) + 20f;
					item2.PrevX = item2.X;
					item2.PrevY = item2.Y;
					item2.Prev2X = item2.X;
					item2.Prev2Y = item2.Y;
					item2.Vx = (float)(_rng.NextDouble() - 0.5) * 34f;
					item2.Vy = -14f + (float)(_rng.NextDouble() - 0.5) * 34f;
					item2.Age = 0f;
					item2.Life = 0.34f + (float)_rng.NextDouble() * 0.24f;
					item2.Drag = 1.8f;
					item2.Gravity = 60f;
					item2.Radius = 3.2f;
					item2.Phase = (float)num11;
					item2.R = byte.MaxValue;
					item2.G = 232;
					item2.B = 152;
					_particles.Add(item2);
				}
			}
			for (int num14 = _particles.Count - 1; num14 >= 0; num14--)
			{
				Particle value = _particles[num14];
				if (value.Kind == 0)
				{
					value.Age += num2;
					if (value.Age >= value.Life)
					{
						_particles.RemoveAt(num14);
					}
					else
					{
						value.Prev2X = value.PrevX;
						value.Prev2Y = value.PrevY;
						value.PrevX = value.X;
						value.PrevY = value.Y;
						float num15 = Math.Max(0.2f, 1f - value.Drag * num2);
						value.Vx *= num15;
						value.Vy = value.Vy * num15 + value.Gravity * num2;
						value.X += value.Vx * num2;
						value.Y += value.Vy * num2;
						_particles[num14] = value;
					}
				}
				else if (_mainBursted && !(num9 < value.Delay))
				{
					value.Prev2X = value.PrevX;
					value.Prev2Y = value.PrevY;
					value.PrevX = value.X;
					value.PrevY = value.Y;
					if (num10 > 0f)
					{
						float num16 = value.X - _cx;
						float num17 = value.Y - _cy;
						value.X += num16 * num2 * 0.85f;
						value.Y += (num17 * 0.85f - 28f) * num2;
					}
					else
					{
						float num18 = ((value.Kind == 2) ? (1f + 0.032f * (float)Math.Sin(num9 * 4.5f)) : 1f);
						float num19 = _cx + (value.TargetX - _cx) * num18;
						float num20 = _cy + (value.TargetY - _cy) * num18;
						float num21 = ((value.Kind == 2) ? 1.8f : 0.7f);
						num19 += (float)Math.Cos(num9 * 3.8f + value.Phase) * num21;
						num20 += (float)Math.Sin(num9 * 4.2f + value.Phase * 1.3f) * num21;
						float num22 = Math.Min(1f, num2 * ((value.Kind == 1) ? 6.8f : 5.4f));
						value.X += (num19 - value.X) * num22;
						value.Y += (num20 - value.Y) * num22;
					}
					_particles[num14] = value;
				}
			}
			RenderFrame(num);
		}

		private void RenderFrame(float elapsed)
		{
			if (base.IsDisposed || !base.IsHandleCreated || _dibBits == IntPtr.Zero)
			{
				return;
			}
			Array.Clear(_pixels, 0, _pixels.Length);
			float num = 1f;
			if (elapsed > 6.25f)
			{
				num = Math.Max(0f, (7.4f - elapsed) / 1.15f);
			}
			for (int i = 0; i < _rockets.Count; i++)
			{
				RocketCue rocketCue = _rockets[i];
				if (!(elapsed < rocketCue.StartTime))
				{
					float num2 = elapsed - rocketCue.StartTime;
					byte[,] palette = GetPalette(rocketCue.PaletteId);
					if (!rocketCue.Bursted && num2 < rocketCue.LaunchDur)
					{
						float num3 = num2 / rocketCue.LaunchDur;
						float num4 = 1f - (1f - num3) * (1f - num3);
						float fx = rocketCue.StartX + (rocketCue.TargetX - rocketCue.StartX) * num3;
						float fy = (float)_h - 18f + (rocketCue.TargetY - ((float)_h - 18f)) * num4;
						AddGlowDot(fx, fy, 17f, palette[0, 0], palette[0, 1], palette[0, 2], 0.58f);
						AddGlowDot(fx, fy, 6.5f, byte.MaxValue, 252, 236, 1f);
					}
					else if (rocketCue.Bursted && rocketCue.FlashAge >= 0f && rocketCue.FlashAge < 0.42f)
					{
						float num5 = 1f - rocketCue.FlashAge / 0.42f;
						float num6 = (rocketCue.IsMainCenter ? 105f : 72f);
						AddGlowDot(rocketCue.TargetX, rocketCue.TargetY, num6 * (1f - num5 * 0.35f), palette[0, 0], palette[0, 1], palette[0, 2], num5 * num5 * 0.68f);
						AddGlowDot(rocketCue.TargetX, rocketCue.TargetY, num6 * 0.42f, byte.MaxValue, 250, 235, num5 * num5 * 0.92f);
					}
				}
			}
			float num7 = (_mainBursted ? (elapsed - _mainBurstTime) : (-1f));
			for (int j = 0; j < _particles.Count; j++)
			{
				Particle particle = _particles[j];
				if (particle.Kind == 0)
				{
					float num8 = 1f - particle.Age / particle.Life;
					float num9 = 0.72f + 0.28f * (float)Math.Sin(elapsed * 26f + particle.Phase);
					bool flag = particle.Crackle == 1 && num8 < 0.45f && num8 > 0.08f && Math.Sin(elapsed * 48f + particle.Phase * 7f) > 0.72;
					float num10 = num8 * num8 * num9 * num;
					if (flag)
					{
						num10 = Math.Min(1f, num10 * 2.1f);
					}
					if (!(num10 < 0.03f))
					{
						byte cr = (flag ? byte.MaxValue : particle.R);
						byte cg = (byte)(flag ? 252 : particle.G);
						byte cb = (byte)(flag ? 242 : particle.B);
						float fx2 = (particle.PrevX + particle.X) * 0.5f;
						float fy2 = (particle.PrevY + particle.Y) * 0.5f;
						float fx3 = (particle.Prev2X + particle.PrevX) * 0.5f;
						float fy3 = (particle.Prev2Y + particle.PrevY) * 0.5f;
						AddGlowDot(particle.Prev2X, particle.Prev2Y, particle.Radius * 0.6f, particle.R, particle.G, particle.B, num10 * 0.24f);
						AddGlowDot(fx3, fy3, particle.Radius * 0.78f, particle.R, particle.G, particle.B, num10 * 0.42f);
						AddGlowDot(particle.PrevX, particle.PrevY, particle.Radius * 0.95f, particle.R, particle.G, particle.B, num10 * 0.62f);
						AddGlowDot(fx2, fy2, particle.Radius * 1.15f, particle.R, particle.G, particle.B, num10 * 0.8f);
						AddGlowDot(particle.X, particle.Y, particle.Radius * (flag ? 2f : 1.5f), cr, cg, cb, num10);
					}
				}
				else
				{
					if (!_mainBursted || num7 < particle.Delay)
					{
						continue;
					}
					float num11 = Math.Min(1f, (num7 - particle.Delay) / 0.42f);
					float num12 = 0.65f + 0.35f * (float)Math.Sin(elapsed * 5f - particle.Phase * 2f);
					float num13 = 0.66f + 0.34f * (float)Math.Sin(elapsed * 12.5f + particle.Phase * 5f);
					float num14 = num11 * num13 * num;
					if (num14 < 0.025f)
					{
						continue;
					}
					if (particle.Kind == 3)
					{
						AddGlowDot(particle.X, particle.Y, particle.Radius * 1.15f, particle.R, particle.G, particle.B, num14 * 0.3f * num12);
						continue;
					}
					float radius = particle.Radius * (1.62f + 0.34f * num12);
					AddGlowDot(particle.X, particle.Y, radius, particle.R, particle.G, particle.B, Math.Min(1f, num14 * (0.82f + 0.28f * num12)));
					if (particle.Crackle == 1 && (num12 > 0.72f || Math.Sin(elapsed * 6f + particle.Phase * 3f) > 0.58))
					{
						ParticleTextEngine.AddStarFlare(_pixels, _w, _h, particle.X, particle.Y, 11f + 6.5f * num12, particle.R, particle.G, particle.B, num14 * 0.92f);
					}
				}
			}
			if (_mainBursted && _textEngine != null)
			{
				_textEngine.Render(_pixels, _w, _h, elapsed, _mainBurstTime, 5.95f, 7.4f);
			}
			Marshal.Copy(_pixels, 0, _dibBits, _pixels.Length);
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

		private void AddGlowDot(float fx, float fy, float radius, byte cr, byte cg, byte cb, float intensity)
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
			if (num6 >= _w)
			{
				num6 = _w - 1;
			}
			int num7 = num3 + num;
			if (num7 >= _h)
			{
				num7 = _h - 1;
			}
			if (num4 > num6 || num5 > num7)
			{
				return;
			}
			float num8 = 1f / (radius * radius);
			int[] pixels = _pixels;
			int w = _w;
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
						float num16 = ((num13 < 0.22f) ? ((0.22f - num13) * 3.2f * intensity) : 0f);
						int num17 = (int)(num15 * 255f + num16 * 140f);
						int num18 = (int)((float)(int)cr * num15 + 255f * num16);
						int num19 = (int)((float)(int)cg * num15 + 245f * num16);
						int num20 = (int)((float)(int)cb * num15 + 235f * num16);
						int num21 = num11 + j;
						int num22 = pixels[num21];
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
						pixels[num21] = (num23 << 24) | (num24 << 16) | (num25 << 8) | num26;
					}
				}
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing && _timer != null)
			{
				_timer.Dispose();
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
