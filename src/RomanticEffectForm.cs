using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class RomanticEffectForm : Form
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

		private struct Flake
		{
			public float X;

			public float Y;

			public float Vx;

			public float Vy;

			public float Size;

			public float Angle;

			public float Spin;

			public float SwayAmp;

			public float SwayFreq;

			public float Phase;

			public float Alpha;

			public Color Color;

			public int Variant;
		}

		private const float TotalDur = 7.2f;

		private readonly int _mode;

		private readonly int _w;

		private readonly int _h;

		private readonly float _cx;

		private readonly float _cy;

		private readonly Timer _timer;

		private readonly DateTime _startUtc;

		private readonly Random _rng = new Random();

		private readonly Flake[] _flakes;

		private float _lastElapsed;

		private IntPtr _memDc = IntPtr.Zero;

		private IntPtr _hDib = IntPtr.Zero;

		private IntPtr _oldObj = IntPtr.Zero;

		private IntPtr _dibBits = IntPtr.Zero;

		private int[] _pixels;

		private readonly ParticleTextEngine _textEngine;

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

		public RomanticEffectForm(int mode)
			: this(mode, "杜丹丹")
		{
		}

		public RomanticEffectForm(int mode, string displayText)
		{
			_mode = mode;
			if (string.IsNullOrEmpty(displayText))
			{
				displayText = "杜丹丹";
			}
			Rectangle bounds = Screen.FromPoint(Cursor.Position).Bounds;
			_w = bounds.Width;
			_h = bounds.Height;
			_cx = (float)_w * 0.5f;
			_cy = (float)_h * 0.46f;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = bounds;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			float fontSizePx;
			if (displayText.Length <= 4)
			{
				fontSizePx = Math.Max(155f, Math.Min(230f, (float)_h * 0.16f));
			}
			else
			{
				float val = (float)_w * 0.8f / Math.Max(4f, (float)displayText.Length + 0.4f);
				fontSizePx = Math.Max(90f, Math.Min(Math.Min(205f, (float)_h * 0.148f), val));
			}
			_pixels = new int[_w * _h];
			_textEngine = new ParticleTextEngine(displayText, _w, _h, _cx, _cy, fontSizePx, mode);
			InitDib();
			int num;
			switch (mode)
			{
			default:
				num = 155;
				break;
			case 5:
				num = 175;
				break;
			case 4:
				num = 110;
				break;
			case 2:
				num = 145;
				break;
			case 1:
				num = 185;
				break;
			}
			int num2 = num;
			_flakes = new Flake[num2];
			for (int i = 0; i < num2; i++)
			{
				_flakes[i] = SpawnFlake(true);
			}
			_startUtc = DateTime.UtcNow;
			_timer = new Timer();
			_timer.Interval = 20;
			_timer.Tick += OnTick;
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

		private Flake SpawnFlake(bool initialSpread)
		{
			Flake result = default(Flake);
			result.X = (float)(_rng.NextDouble() * (double)(_w + 180) - 90.0);
			result.Y = (initialSpread ? ((float)(_rng.NextDouble() * (double)(_h + 260) - 260.0)) : ((float)(-20.0 - _rng.NextDouble() * 120.0)));
			result.Phase = (float)(_rng.NextDouble() * 6.283);
			result.Angle = (float)(_rng.NextDouble() * 360.0);
			result.Variant = _rng.Next(3);
			if (_mode == 1)
			{
				float num = 0.45f + (float)_rng.NextDouble() * 0.95f;
				result.Size = (4f + (float)_rng.NextDouble() * 11f) * num;
				result.Vx = (float)(_rng.NextDouble() - 0.5) * 35f;
				result.Vy = (85f + (float)_rng.NextDouble() * 130f) * num;
				result.Spin = (float)(_rng.NextDouble() - 0.5) * 75f;
				result.SwayAmp = 24f + (float)_rng.NextDouble() * 48f;
				result.SwayFreq = 1.2f + (float)_rng.NextDouble() * 1.4f;
				result.Alpha = 0.55f + (float)_rng.NextDouble() * 0.45f;
				result.Color = ((result.Variant == 0) ? Color.FromArgb(255, 255, 255) : ((result.Variant == 1) ? Color.FromArgb(215, 240, 255) : Color.FromArgb(182, 224, 255)));
			}
			else if (_mode == 2)
			{
				float num2 = 0.6f + (float)_rng.NextDouble() * 0.85f;
				result.Size = (10f + (float)_rng.NextDouble() * 12f) * num2;
				result.Vx = 55f + (float)_rng.NextDouble() * 85f;
				result.Vy = (95f + (float)_rng.NextDouble() * 130f) * num2;
				result.Spin = (float)(_rng.NextDouble() - 0.5) * 160f;
				result.SwayAmp = 36f + (float)_rng.NextDouble() * 52f;
				result.SwayFreq = 1.4f + (float)_rng.NextDouble() * 1.6f;
				result.Alpha = 0.72f + (float)_rng.NextDouble() * 0.28f;
				result.Color = ((result.Variant == 0) ? Color.FromArgb(255, 182, 213) : ((result.Variant == 1) ? Color.FromArgb(255, 218, 235) : Color.FromArgb(255, 134, 184)));
			}
			else if (_mode == 4)
			{
				if (result.Variant == 0)
				{
					result.X = (initialSpread ? ((float)(_rng.NextDouble() * (double)(_w + 300) - 200.0)) : ((float)(_rng.NextDouble() * (double)_w - 180.0)));
					result.Y = (initialSpread ? ((float)(_rng.NextDouble() * (double)_h - 200.0)) : ((float)(-30.0 - _rng.NextDouble() * 140.0)));
					result.Size = 45f + (float)_rng.NextDouble() * 85f;
					result.Vx = 420f + (float)_rng.NextDouble() * 340f;
					result.Vy = 260f + (float)_rng.NextDouble() * 210f;
					result.SwayAmp = 0f;
					result.SwayFreq = 0f;
					result.Spin = 0f;
					result.Alpha = 0.72f + (float)_rng.NextDouble() * 0.28f;
					result.Color = ((_rng.Next(2) == 0) ? Color.FromArgb(255, 224, 130) : Color.FromArgb(125, 232, 255));
				}
				else
				{
					result.Size = 5f + (float)_rng.NextDouble() * 9f;
					result.Vx = 24f + (float)_rng.NextDouble() * 35f;
					result.Vy = 55f + (float)_rng.NextDouble() * 75f;
					result.Spin = (float)(_rng.NextDouble() - 0.5) * 60f;
					result.SwayAmp = 14f + (float)_rng.NextDouble() * 22f;
					result.SwayFreq = 1.6f + (float)_rng.NextDouble() * 1.4f;
					result.Alpha = 0.6f + (float)_rng.NextDouble() * 0.4f;
					result.Color = ((result.Variant == 1) ? Color.FromArgb(255, 238, 178) : Color.FromArgb(165, 232, 255));
				}
			}
			else if (_mode == 5)
			{
				float num3 = 0.6f + (float)_rng.NextDouble() * 0.85f;
				result.Size = (9f + (float)_rng.NextDouble() * 10f) * num3;
				result.Vx = (float)(_rng.NextDouble() - 0.5) * 65f;
				result.Vy = (115f + (float)_rng.NextDouble() * 165f) * num3;
				result.Spin = (float)(_rng.NextDouble() - 0.5) * 260f;
				result.SwayAmp = 34f + (float)_rng.NextDouble() * 52f;
				result.SwayFreq = 1.8f + (float)_rng.NextDouble() * 1.8f;
				result.Alpha = 0.8f + (float)_rng.NextDouble() * 0.2f;
				Color[] array = new Color[6]
				{
					Color.FromArgb(56, 189, 248),
					Color.FromArgb(250, 204, 21),
					Color.FromArgb(52, 211, 153),
					Color.FromArgb(168, 85, 247),
					Color.FromArgb(251, 146, 60),
					Color.FromArgb(244, 114, 182)
				};
				result.Color = array[_rng.Next(array.Length)];
			}
			else
			{
				float num4 = 0.55f + (float)_rng.NextDouble() * 0.95f;
				result.Size = (10f + (float)_rng.NextDouble() * 16f) * num4;
				result.Vx = (float)(_rng.NextDouble() - 0.5) * 32f;
				result.Vy = (120f + (float)_rng.NextDouble() * 175f) * num4;
				result.Spin = (float)(_rng.NextDouble() - 0.5) * 55f;
				result.SwayAmp = 22f + (float)_rng.NextDouble() * 38f;
				result.SwayFreq = 1.5f + (float)_rng.NextDouble() * 1.6f;
				result.Alpha = 0.72f + (float)_rng.NextDouble() * 0.28f;
				Color[] array2 = new Color[5]
				{
					Color.FromArgb(255, 72, 138),
					Color.FromArgb(255, 118, 178),
					Color.FromArgb(255, 168, 198),
					Color.FromArgb(255, 206, 118),
					Color.FromArgb(232, 118, 255)
				};
				result.Color = array2[_rng.Next(array2.Length)];
			}
			return result;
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
			if (num >= 7.2f)
			{
				_timer.Stop();
				Close();
				return;
			}
			for (int i = 0; i < _flakes.Length; i++)
			{
				Flake flake = _flakes[i];
				flake.Y += flake.Vy * num2;
				flake.X += (flake.Vx + (float)Math.Sin(num * flake.SwayFreq + flake.Phase) * flake.SwayAmp) * num2;
				flake.Angle += flake.Spin * num2;
				if ((flake.Y > (float)_h + 40f || flake.X > (float)_w + 140f || flake.X < -140f) && num < 5.7f)
				{
					flake = SpawnFlake(false);
				}
				_flakes[i] = flake;
			}
			RenderFrame(num);
		}

		private void RenderFrame(float elapsed)
		{
			if (base.IsDisposed || !base.IsHandleCreated || _dibBits == IntPtr.Zero)
			{
				return;
			}
			float num = Math.Min(1f, elapsed / 0.55f);
			float num2 = ((elapsed > 6f) ? Math.Max(0f, (7.2f - elapsed) / 1.2f) : 1f);
			float num3 = num * num2;
			using (Bitmap image = new Bitmap(_w, _h, _w * 4, PixelFormat.Format32bppPArgb, _dibBits))
			{
				using (Graphics graphics = Graphics.FromImage(image))
				{
					graphics.Clear(Color.Transparent);
					graphics.SmoothingMode = SmoothingMode.AntiAlias;
					graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
					for (int i = 0; i < _flakes.Length; i++)
					{
						Flake f = _flakes[i];
						if (f.Y < -40f || f.Y > (float)_h + 40f || f.X < -40f || f.X > (float)_w + 40f)
						{
							continue;
						}
						int num4 = Math.Max(0, Math.Min(255, (int)(f.Alpha * num3 * 255f)));
						if (num4 >= 5)
						{
							if (_mode == 1)
							{
								DrawSnowflake(graphics, f, num4);
							}
							else if (_mode == 2)
							{
								DrawSakuraPetal(graphics, f, num4, elapsed);
							}
							else if (_mode == 4)
							{
								DrawMeteorOrStar(graphics, f, num4, elapsed);
							}
							else if (_mode == 5)
							{
								DrawConfetti(graphics, f, num4, elapsed);
							}
							else
							{
								DrawRainHeart(graphics, f, num4);
							}
						}
					}
				}
			}
			Marshal.Copy(_dibBits, _pixels, 0, _pixels.Length);
			_textEngine.Render(_pixels, _w, _h, elapsed, 0.08f, 5.64999962f, 7.2f);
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

		private static void DrawSnowflake(Graphics g, Flake f, int a)
		{
			if (f.Variant == 2 || f.Size < 7.5f)
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(a / 3, f.Color)))
				{
					using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(a, f.Color)))
					{
						g.FillEllipse(brush, f.X - f.Size * 0.9f, f.Y - f.Size * 0.9f, f.Size * 1.8f, f.Size * 1.8f);
						g.FillEllipse(brush2, f.X - f.Size * 0.45f, f.Y - f.Size * 0.45f, f.Size * 0.9f, f.Size * 0.9f);
						return;
					}
				}
			}
			GraphicsState gstate = g.Save();
			g.TranslateTransform(f.X, f.Y);
			g.RotateTransform(f.Angle);
			float num = f.Size * 0.85f;
			using (Pen pen = new Pen(Color.FromArgb(a, f.Color), Math.Max(1.2f, f.Size * 0.12f)))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				for (int i = 0; i < 6; i++)
				{
					g.DrawLine(pen, 0f, 0f, 0f, 0f - num);
					g.DrawLine(pen, 0f, (0f - num) * 0.58f, (0f - num) * 0.25f, (0f - num) * 0.78f);
					g.DrawLine(pen, 0f, (0f - num) * 0.58f, num * 0.25f, (0f - num) * 0.78f);
					g.RotateTransform(60f);
				}
			}
			g.Restore(gstate);
		}

		private static void DrawSakuraPetal(Graphics g, Flake f, int a, float elapsed)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(f.X, f.Y);
			g.RotateTransform(f.Angle);
			float sy = 0.45f + 0.55f * Math.Abs((float)Math.Cos(elapsed * 2.6f + f.Phase));
			g.ScaleTransform(1f, sy);
			float num = f.Size * 0.6f;
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddBezier(0f, num, (0f - num) * 1.05f, num * 0.25f, (0f - num) * 0.95f, (0f - num) * 0.95f, (0f - num) * 0.18f, (0f - num) * 0.82f);
				graphicsPath.AddLine((0f - num) * 0.18f, (0f - num) * 0.82f, 0f, (0f - num) * 0.48f);
				graphicsPath.AddLine(0f, (0f - num) * 0.48f, num * 0.18f, (0f - num) * 0.82f);
				graphicsPath.AddBezier(num * 0.18f, (0f - num) * 0.82f, num * 0.95f, (0f - num) * 0.95f, num * 1.05f, num * 0.25f, 0f, num);
				graphicsPath.CloseFigure();
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(a, f.Color)))
				{
					using (Pen pen = new Pen(Color.FromArgb(a / 2, 255, 245, 250), 1f))
					{
						g.FillPath(brush, graphicsPath);
						g.DrawPath(pen, graphicsPath);
					}
				}
			}
			g.Restore(gstate);
		}

		private static void DrawMeteorOrStar(Graphics g, Flake f, int a, float elapsed)
		{
			if (f.Variant == 0)
			{
				float size = f.Size;
				float vx = f.Vx;
				float vy = f.Vy;
				float num = (float)Math.Sqrt(vx * vx + vy * vy);
				if (num < 1f)
				{
					return;
				}
				float num2 = vx / num;
				float num3 = vy / num;
				float x = f.X - num2 * size;
				float y = f.Y - num3 * size;
				using (LinearGradientBrush brush = new LinearGradientBrush(new PointF(x, y), new PointF(f.X, f.Y), Color.FromArgb(0, f.Color), Color.FromArgb(a, f.Color)))
				{
					using (Pen pen = new Pen(brush, 2.8f))
					{
						pen.EndCap = LineCap.Round;
						g.DrawLine(pen, x, y, f.X, f.Y);
					}
				}
				using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(a / 2, f.Color)))
				{
					using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(a, 255, 255, 248)))
					{
						g.FillEllipse(brush2, f.X - 6f, f.Y - 6f, 12f, 12f);
						g.FillEllipse(brush3, f.X - 2.6f, f.Y - 2.6f, 5.2f, 5.2f);
						return;
					}
				}
			}
			float num4 = 0.55f + 0.45f * (float)Math.Sin(elapsed * 7.5f + f.Phase);
			int alpha = Math.Max(0, Math.Min(255, (int)((float)a * num4)));
			float num5 = f.Size * 0.72f;
			using (Pen pen2 = new Pen(Color.FromArgb(alpha, f.Color), 1.5f))
			{
				pen2.StartCap = LineCap.Round;
				pen2.EndCap = LineCap.Round;
				g.DrawLine(pen2, f.X - num5, f.Y, f.X + num5, f.Y);
				g.DrawLine(pen2, f.X, f.Y - num5, f.X, f.Y + num5);
			}
			using (SolidBrush brush4 = new SolidBrush(Color.FromArgb(alpha, Color.White)))
			{
				g.FillEllipse(brush4, f.X - 2f, f.Y - 2f, 4f, 4f);
			}
		}

		private static void DrawConfetti(Graphics g, Flake f, int a, float elapsed)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(f.X, f.Y);
			g.RotateTransform(f.Angle);
			float sy = 0.35f + 0.65f * Math.Abs((float)Math.Cos(elapsed * 4.2f + f.Phase));
			g.ScaleTransform(1f, sy);
			float num = f.Size * 0.95f;
			float num2 = f.Size * 0.5f;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(a, f.Color)))
			{
				if (f.Variant == 0)
				{
					g.FillRectangle(brush, (0f - num) * 0.5f, (0f - num2) * 0.5f, num, num2);
				}
				else if (f.Variant == 1)
				{
					g.FillEllipse(brush, (0f - num2) * 0.6f, (0f - num2) * 0.6f, num2 * 1.2f, num2 * 1.2f);
				}
				else
				{
					PointF[] points = new PointF[3]
					{
						new PointF(0f, (0f - num2) * 0.8f),
						new PointF((0f - num) * 0.45f, num2 * 0.7f),
						new PointF(num * 0.45f, num2 * 0.7f)
					};
					g.FillPolygon(brush, points);
				}
			}
			g.Restore(gstate);
		}

		private static void DrawRainHeart(Graphics g, Flake f, int a)
		{
			GraphicsState gstate = g.Save();
			g.TranslateTransform(f.X, f.Y);
			g.RotateTransform((float)Math.Sin(f.Angle * 0.04f) * 18f);
			float num = f.Size * 0.52f;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(a / 4, f.Color)))
			{
				g.FillEllipse(brush, (0f - num) * 1.5f, (0f - num) * 1.4f, num * 3f, num * 2.8f);
			}
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddBezier(0f, num * 1.15f, (0f - num) * 1.65f, num * 0.15f, (0f - num) * 1.35f, (0f - num) * 1.15f, 0f, (0f - num) * 0.35f);
				graphicsPath.AddBezier(0f, (0f - num) * 0.35f, num * 1.35f, (0f - num) * 1.15f, num * 1.65f, num * 0.15f, 0f, num * 1.15f);
				graphicsPath.CloseFigure();
				using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(a, f.Color)))
				{
					g.FillPath(brush2, graphicsPath);
				}
			}
			g.Restore(gstate);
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
