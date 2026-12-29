using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ClashTunWidget
{
	internal static class GdiCache
	{
		private static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>(64);

		private static readonly Dictionary<int, SolidBrush> _brushes = new Dictionary<int, SolidBrush>(64);

		private static readonly Dictionary<long, Pen> _pens = new Dictionary<long, Pen>(64);

		public static readonly StringFormat SfCenter = CreateFormat(StringAlignment.Center, StringAlignment.Center, false, false);

		public static readonly StringFormat SfLeftCenter = CreateFormat(StringAlignment.Near, StringAlignment.Center, true, false);

		public static readonly StringFormat SfLeftEllipsis = CreateFormat(StringAlignment.Near, StringAlignment.Center, true, true);

		public static readonly StringFormat SfRightCenter = CreateFormat(StringAlignment.Far, StringAlignment.Center, true, false);

		public static readonly StringFormat SfTypoNear = CreateTypoFormat(StringAlignment.Near, false);

		public static readonly StringFormat SfTypoFar = CreateTypoFormat(StringAlignment.Far, false);

		public static readonly StringFormat SfTypoNearEllipsis = CreateTypoFormat(StringAlignment.Near, true);

		private static StringFormat CreateFormat(StringAlignment align, StringAlignment lineAlign, bool noWrap, bool ellipsis)
		{
			StringFormat sf = new StringFormat();
			sf.Alignment = align;
			sf.LineAlignment = lineAlign;
			if (noWrap) sf.FormatFlags = StringFormatFlags.NoWrap;
			if (ellipsis) sf.Trimming = StringTrimming.EllipsisCharacter;
			return sf;
		}

		private static StringFormat CreateTypoFormat(StringAlignment align, bool ellipsis)
		{
			StringFormat sf = new StringFormat(StringFormat.GenericTypographic);
			sf.Alignment = align;
			sf.LineAlignment = StringAlignment.Center;
			sf.FormatFlags = StringFormatFlags.NoWrap;
			if (ellipsis) sf.Trimming = StringTrimming.EllipsisCharacter;
			return sf;
		}

		public static Font GetFont(string family, float sizePx, FontStyle style)
		{
			int qSize = Math.Max(4, (int)Math.Round(sizePx * 4f));
			string key = family + "|" + qSize + "|" + (int)style;
			Font f;
			if (_fonts.TryGetValue(key, out f))
			{
				return f;
			}
			if (_fonts.Count >= 160)
			{
				// Cap cache growth cleanly (rarely hit)
				return new Font(family, qSize * 0.25f, style, GraphicsUnit.Pixel);
			}
			f = new Font(family, qSize * 0.25f, style, GraphicsUnit.Pixel);
			_fonts[key] = f;
			return f;
		}

		public static SolidBrush GetBrush(Color color)
		{
			int argb = color.ToArgb();
			SolidBrush b;
			if (_brushes.TryGetValue(argb, out b))
			{
				return b;
			}
			if (_brushes.Count >= 192)
			{
				ClearBrushes();
			}
			b = new SolidBrush(color);
			_brushes[argb] = b;
			return b;
		}

		public static Pen GetPen(Color color, float width)
		{
			int qW = Math.Max(1, (int)Math.Round(width * 4f));
			long key = ((long)(uint)color.ToArgb() << 16) | (uint)qW;
			Pen p;
			if (_pens.TryGetValue(key, out p))
			{
				return p;
			}
			if (_pens.Count >= 128)
			{
				ClearPens();
			}
			p = new Pen(color, qW * 0.25f);
			_pens[key] = p;
			return p;
		}

		private static void ClearBrushes()
		{
			foreach (SolidBrush b in _brushes.Values)
			{
				try { b.Dispose(); } catch { }
			}
			_brushes.Clear();
		}

		private static void ClearPens()
		{
			foreach (Pen p in _pens.Values)
			{
				try { p.Dispose(); } catch { }
			}
			_pens.Clear();
		}

		public static void DisposeAll()
		{
			foreach (Font f in _fonts.Values)
			{
				try { f.Dispose(); } catch { }
			}
			_fonts.Clear();
			ClearBrushes();
			ClearPens();
		}
	}

	internal sealed class LayeredSurface : IDisposable
	{
		private IntPtr _screenDc = IntPtr.Zero;

		private IntPtr _memDc = IntPtr.Zero;

		private IntPtr _hDib = IntPtr.Zero;

		private IntPtr _oldObj = IntPtr.Zero;

		private IntPtr _bits = IntPtr.Zero;

		private Bitmap _bitmap;

		private Graphics _graphics;

		private int _width;

		private int _height;

		public Graphics Graphics
		{
			get
			{
				return _graphics;
			}
		}

		public bool EnsureSize(int width, int height)
		{
			if (width <= 0 || height <= 0)
			{
				return false;
			}
			if (_width == width && _height == height && _graphics != null && _memDc != IntPtr.Zero && _hDib != IntPtr.Zero)
			{
				return true;
			}
			ReleaseBuffers();
			try
			{
				if (_screenDc == IntPtr.Zero)
				{
					_screenDc = NativeMethods.GetDC(IntPtr.Zero);
				}
				if (_memDc == IntPtr.Zero)
				{
					_memDc = NativeMethods.CreateCompatibleDC(_screenDc);
				}

				NativeMethods.BITMAPINFO bmi = default(NativeMethods.BITMAPINFO);
				bmi.bmiHeader.biSize = Marshal.SizeOf(typeof(NativeMethods.BITMAPINFOHEADER));
				bmi.bmiHeader.biWidth = width;
				bmi.bmiHeader.biHeight = -height; // Top-down DIB matches GDI+ scanline order
				bmi.bmiHeader.biPlanes = 1;
				bmi.bmiHeader.biBitCount = 32;
				bmi.bmiHeader.biCompression = 0; // BI_RGB

				IntPtr bits;
				_hDib = NativeMethods.CreateDIBSection(_memDc, ref bmi, 0u, out bits, IntPtr.Zero, 0u);
				if (_hDib == IntPtr.Zero || bits == IntPtr.Zero)
				{
					ReleaseBuffers();
					return false;
				}
				_bits = bits;
				_oldObj = NativeMethods.SelectObject(_memDc, _hDib);
				_bitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, _bits);
				_graphics = Graphics.FromImage(_bitmap);
				_graphics.SmoothingMode = SmoothingMode.AntiAlias;
				_graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
				_graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
				_width = width;
				_height = height;
				return true;
			}
			catch
			{
				ReleaseBuffers();
				return false;
			}
		}

		public void ClearFast()
		{
			if (_bits != IntPtr.Zero && _width > 0 && _height > 0)
			{
				NativeMethods.ZeroMemory(_bits, new IntPtr(_width * _height * 4));
			}
		}

		public void Present(IntPtr hwnd, int left, int top, byte constantAlpha)
		{
			if (_memDc == IntPtr.Zero || _screenDc == IntPtr.Zero || _width <= 0 || _height <= 0)
			{
				return;
			}
			if (_graphics != null)
			{
				_graphics.Flush(FlushIntention.Sync);
			}
			NativeMethods.SIZE sz = new NativeMethods.SIZE(_width, _height);
			NativeMethods.POINT src = new NativeMethods.POINT(0, 0);
			NativeMethods.POINT dst = new NativeMethods.POINT(left, top);
			NativeMethods.BLENDFUNCTION blend = default(NativeMethods.BLENDFUNCTION);
			blend.BlendOp = 0;
			blend.BlendFlags = 0;
			blend.SourceConstantAlpha = constantAlpha;
			blend.AlphaFormat = 1;
			NativeMethods.UpdateLayeredWindow(hwnd, _screenDc, ref dst, ref sz, _memDc, ref src, 0, ref blend, 2);
		}

		private void ReleaseBuffers()
		{
			if (_graphics != null)
			{
				try { _graphics.Dispose(); } catch { }
				_graphics = null;
			}
			if (_bitmap != null)
			{
				try { _bitmap.Dispose(); } catch { }
				_bitmap = null;
			}
			if (_hDib != IntPtr.Zero)
			{
				if (_memDc != IntPtr.Zero && _oldObj != IntPtr.Zero)
				{
					try { NativeMethods.SelectObject(_memDc, _oldObj); } catch { }
				}
				try { NativeMethods.DeleteObject(_hDib); } catch { }
				_hDib = IntPtr.Zero;
				_oldObj = IntPtr.Zero;
				_bits = IntPtr.Zero;
			}
			_width = 0;
			_height = 0;
		}

		public void Dispose()
		{
			ReleaseBuffers();
			if (_memDc != IntPtr.Zero)
			{
				try { NativeMethods.DeleteDC(_memDc); } catch { }
				_memDc = IntPtr.Zero;
			}
			if (_screenDc != IntPtr.Zero)
			{
				try { NativeMethods.ReleaseDC(IntPtr.Zero, _screenDc); } catch { }
				_screenDc = IntPtr.Zero;
			}
		}
	}
}
