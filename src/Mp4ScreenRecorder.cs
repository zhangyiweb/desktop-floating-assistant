using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace ClashTunWidget
{
	internal sealed class Mp4ScreenRecorder : IDisposable
	{
		private struct POINT
		{
			public int X;

			public int Y;
		}

		private struct CURSORINFO
		{
			public int cbSize;

			public int flags;

			public IntPtr hCursor;

			public POINT ptScreenPos;
		}

		private struct ICONINFO
		{
			public bool fIcon;

			public int xHotspot;

			public int yHotspot;

			public IntPtr hbmMask;

			public IntPtr hbmColor;
		}

		[ComImport]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		[Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3")]
		private interface IMFAttributes
		{
			void GetItem(ref Guid guidKey, IntPtr pValue);

			void GetItemType(ref Guid guidKey, out int pType);

			void CompareItem(ref Guid guidKey, IntPtr value, out bool pbResult);

			void Compare(IMFAttributes pTheirs, int matchType, out bool pbResult);

			void GetUINT32(ref Guid guidKey, out int punValue);

			void GetUINT64(ref Guid guidKey, out ulong punValue);

			void GetDouble(ref Guid guidKey, out double pfValue);

			void GetGUID(ref Guid guidKey, out Guid pguidValue);

			void GetStringLength(ref Guid guidKey, out int pcchLength);

			void GetString(ref Guid guidKey, IntPtr pwszValue, int cchBufSize, out int pcchLength);

			void GetAllocatedString(ref Guid guidKey, out IntPtr ppwszValue, out int pcchLength);

			void GetBlobSize(ref Guid guidKey, out int pcbBlobSize);

			void GetBlob(ref Guid guidKey, byte[] pBuf, int cbBufSize, out int pcbBlobSize);

			void GetAllocatedBlob(ref Guid guidKey, out IntPtr ppBuf, out int pcbSize);

			void GetUnknown(ref Guid guidKey, ref Guid riid, out IntPtr ppv);

			void SetItem(ref Guid guidKey, IntPtr value);

			void DeleteItem(ref Guid guidKey);

			void DeleteAllItems();

			void SetUINT32(ref Guid guidKey, int unValue);

			void SetUINT64(ref Guid guidKey, ulong unValue);

			void SetDouble(ref Guid guidKey, double fValue);

			void SetGUID(ref Guid guidKey, ref Guid guidValue);

			void SetString(ref Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);

			void SetBlob(ref Guid guidKey, byte[] pBuf, int cbBufSize);

			void SetUnknown(ref Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);

			void LockStore();

			void UnlockStore();

			void GetCount(out int pcItems);

			void GetItemByIndex(int unIndex, out Guid pguidKey, IntPtr pValue);

			void CopyAllItems(IMFAttributes pDest);
		}

		[ComImport]
		[Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555")]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IMFMediaType : IMFAttributes
		{
			new void GetItem(ref Guid guidKey, IntPtr pValue);

			new void GetItemType(ref Guid guidKey, out int pType);

			new void CompareItem(ref Guid guidKey, IntPtr value, out bool pbResult);

			new void Compare(IMFAttributes pTheirs, int matchType, out bool pbResult);

			new void GetUINT32(ref Guid guidKey, out int punValue);

			new void GetUINT64(ref Guid guidKey, out ulong punValue);

			new void GetDouble(ref Guid guidKey, out double pfValue);

			new void GetGUID(ref Guid guidKey, out Guid pguidValue);

			new void GetStringLength(ref Guid guidKey, out int pcchLength);

			new void GetString(ref Guid guidKey, IntPtr pwszValue, int cchBufSize, out int pcchLength);

			new void GetAllocatedString(ref Guid guidKey, out IntPtr ppwszValue, out int pcchLength);

			new void GetBlobSize(ref Guid guidKey, out int pcbBlobSize);

			new void GetBlob(ref Guid guidKey, byte[] pBuf, int cbBufSize, out int pcbBlobSize);

			new void GetAllocatedBlob(ref Guid guidKey, out IntPtr ppBuf, out int pcbSize);

			new void GetUnknown(ref Guid guidKey, ref Guid riid, out IntPtr ppv);

			new void SetItem(ref Guid guidKey, IntPtr value);

			new void DeleteItem(ref Guid guidKey);

			new void DeleteAllItems();

			new void SetUINT32(ref Guid guidKey, int unValue);

			new void SetUINT64(ref Guid guidKey, ulong unValue);

			new void SetDouble(ref Guid guidKey, double fValue);

			new void SetGUID(ref Guid guidKey, ref Guid guidValue);

			new void SetString(ref Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);

			new void SetBlob(ref Guid guidKey, byte[] pBuf, int cbBufSize);

			new void SetUnknown(ref Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);

			new void LockStore();

			new void UnlockStore();

			new void GetCount(out int pcItems);

			new void GetItemByIndex(int unIndex, out Guid pguidKey, IntPtr pValue);

			new void CopyAllItems(IMFAttributes pDest);

			void GetMajorType(out Guid pguidMajorType);

			void IsCompressedFormat(out bool pfCompressed);

			void IsEqual(IMFMediaType pIMediaType, out int pdwFlags);

			void GetRepresentation(Guid guidRepresentation, out IntPtr ppvRepresentation);

			void FreeRepresentation(Guid guidRepresentation, IntPtr pvRepresentation);
		}

		[ComImport]
		[Guid("045fa593-8799-42b8-bc8d-8968c6453507")]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IMFMediaBuffer
		{
			void Lock(out IntPtr ppbBuffer, out int pcbMaxLength, out int pcbCurrentLength);

			void Unlock();

			void GetCurrentLength(out int pcbCurrentLength);

			void SetCurrentLength(int cbCurrentLength);

			void GetMaxLength(out int pcbMaxLength);
		}

		[ComImport]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		[Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4")]
		private interface IMFSample : IMFAttributes
		{
			new void GetItem(ref Guid guidKey, IntPtr pValue);

			new void GetItemType(ref Guid guidKey, out int pType);

			new void CompareItem(ref Guid guidKey, IntPtr value, out bool pbResult);

			new void Compare(IMFAttributes pTheirs, int matchType, out bool pbResult);

			new void GetUINT32(ref Guid guidKey, out int punValue);

			new void GetUINT64(ref Guid guidKey, out ulong punValue);

			new void GetDouble(ref Guid guidKey, out double pfValue);

			new void GetGUID(ref Guid guidKey, out Guid pguidValue);

			new void GetStringLength(ref Guid guidKey, out int pcchLength);

			new void GetString(ref Guid guidKey, IntPtr pwszValue, int cchBufSize, out int pcchLength);

			new void GetAllocatedString(ref Guid guidKey, out IntPtr ppwszValue, out int pcchLength);

			new void GetBlobSize(ref Guid guidKey, out int pcbBlobSize);

			new void GetBlob(ref Guid guidKey, byte[] pBuf, int cbBufSize, out int pcbBlobSize);

			new void GetAllocatedBlob(ref Guid guidKey, out IntPtr ppBuf, out int pcbSize);

			new void GetUnknown(ref Guid guidKey, ref Guid riid, out IntPtr ppv);

			new void SetItem(ref Guid guidKey, IntPtr value);

			new void DeleteItem(ref Guid guidKey);

			new void DeleteAllItems();

			new void SetUINT32(ref Guid guidKey, int unValue);

			new void SetUINT64(ref Guid guidKey, ulong unValue);

			new void SetDouble(ref Guid guidKey, double fValue);

			new void SetGUID(ref Guid guidKey, ref Guid guidValue);

			new void SetString(ref Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);

			new void SetBlob(ref Guid guidKey, byte[] pBuf, int cbBufSize);

			new void SetUnknown(ref Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);

			new void LockStore();

			new void UnlockStore();

			new void GetCount(out int pcItems);

			new void GetItemByIndex(int unIndex, out Guid pguidKey, IntPtr pValue);

			new void CopyAllItems(IMFAttributes pDest);

			void GetSampleFlags(out int pdwSampleFlags);

			void SetSampleFlags(int dwSampleFlags);

			void GetSampleTime(out long phnsSampleTime);

			void SetSampleTime(long hnsSampleTime);

			void GetSampleDuration(out long phnsSampleDuration);

			void SetSampleDuration(long hnsSampleDuration);

			void GetBufferCount(out int pdwBufferCount);

			void GetBufferByIndex(int dwIndex, out IMFMediaBuffer ppBuffer);

			void ConvertToContiguousBuffer(out IMFMediaBuffer ppBuffer);

			void AddBuffer(IMFMediaBuffer pBuffer);

			void RemoveBufferByIndex(int dwIndex);

			void RemoveAllBuffers();

			void GetTotalLength(out int pcbTotalLength);

			void CopyToBuffer(IMFMediaBuffer pBuffer);
		}

		[ComImport]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		[Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d")]
		private interface IMFSinkWriter
		{
			void AddStream(IMFMediaType pTargetMediaType, out int pdwStreamIndex);

			void SetInputMediaType(int dwStreamIndex, IMFMediaType pInputMediaType, IMFAttributes pEncodingParameters);

			void BeginWriting();

			void WriteSample(int dwStreamIndex, IMFSample pSample);

			void SendStreamTick(int dwStreamIndex, long llTimestamp);

			void PlaceMarker(int dwStreamIndex, IntPtr pvContext);

			void NotifyEndOfSegment(int dwStreamIndex);

			void Flush(int dwStreamIndex);

			void FinalizeWriter();

			void GetServiceForStream(int dwStreamIndex, ref Guid guidService, ref Guid riid, out IntPtr ppvObject);

			void GetStatistics(int dwStreamIndex, IntPtr pStats);
		}

		private const uint MF_VERSION = 131184u;

		private const uint MFSTARTUP_NOSOCKET = 1u;

		private static readonly Guid MF_MT_MAJOR_TYPE = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");

		private static readonly Guid MF_MT_SUBTYPE = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");

		private static readonly Guid MF_MT_AVG_BITRATE = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");

		private static readonly Guid MF_MT_INTERLACE_MODE = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");

		private static readonly Guid MF_MT_FRAME_SIZE = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");

		private static readonly Guid MF_MT_FRAME_RATE = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");

		private static readonly Guid MF_MT_PIXEL_ASPECT_RATIO = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");

		private static readonly Guid MF_MT_DEFAULT_STRIDE = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");

		private static readonly Guid MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS = new Guid("a634a91c-822b-41b9-a494-4de4643612b0");

		private static readonly Guid MF_MT_AUDIO_NUM_CHANNELS = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a");

		private static readonly Guid MF_MT_AUDIO_SAMPLES_PER_SECOND = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba");

		private static readonly Guid MF_MT_AUDIO_AVG_BYTES_PER_SECOND = new Guid("1aab75c8-cfef-451c-ab95-ac034b8e1731");

		private static readonly Guid MF_MT_AUDIO_BLOCK_ALIGNMENT = new Guid("322de230-9eeb-43bd-ab7a-ff412251541d");

		private static readonly Guid MF_MT_AUDIO_BITS_PER_SAMPLE = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");

		private static readonly Guid MFMediaType_Video = new Guid("73646976-0000-0010-8000-00aa00389b71");

		private static readonly Guid MFMediaType_Audio = new Guid("73647561-0000-0010-8000-00aa00389b71");

		private static readonly Guid MFVideoFormat_H264 = new Guid("34363248-0000-0010-8000-00aa00389b71");

		private static readonly Guid MFVideoFormat_RGB32 = new Guid("00000016-0000-0010-8000-00aa00389b71");

		private static readonly Guid MFAudioFormat_AAC = new Guid("00001610-0000-0010-8000-00aa00389b71");

		private static readonly Guid MFAudioFormat_PCM = new Guid("00000001-0000-0010-8000-00aa00389b71");

		private readonly Rectangle _rect;

		private readonly int _outW;

		private readonly int _outH;

		private readonly int _fps;

		private readonly string _outputPath;

		private readonly bool _captureCursor;

		private readonly int _audioMode;

		private Thread _worker;

		private volatile bool _stopRequested;

		private volatile bool _discardRequested;

		private volatile bool _paused;

		private volatile int _framesWritten;

		private volatile int _audioChunksWritten;

		private long _recordedMs;

		private string _lastError;

		private WasapiAudioSource _sysAudio;

		private WasapiAudioSource _micAudio;

		public string OutputPath
		{
			get
			{
				return _outputPath;
			}
		}

		public int OutputWidth
		{
			get
			{
				return _outW;
			}
		}

		public int OutputHeight
		{
			get
			{
				return _outH;
			}
		}

		public bool IsPaused
		{
			get
			{
				return _paused;
			}
		}

		public int FramesWritten
		{
			get
			{
				return _framesWritten;
			}
		}

		public int AudioChunksWritten
		{
			get
			{
				return _audioChunksWritten;
			}
		}

		public long RecordedMs
		{
			get
			{
				return Interlocked.Read(ref _recordedMs);
			}
		}

		public string LastError
		{
			get
			{
				return _lastError;
			}
		}

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFStartup(uint version, uint dwFlags);

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFShutdown();

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFCreateMediaType(out IMFMediaType ppMFType);

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFCreateSample(out IMFSample ppIMFSample);

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFCreateMemoryBuffer(int cbMaxLength, out IMFMediaBuffer ppBuffer);

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFCreateAttributes(out IMFAttributes ppMFAttributes, int cInitialSize);

		[DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
		private static extern int MFCreateSinkWriterFromURL([MarshalAs(UnmanagedType.LPWStr)] string pwszOutputURL, IntPtr pByteStream, IMFAttributes pAttributes, out IMFSinkWriter ppSinkWriter);

		[DllImport("user32.dll")]
		private static extern bool GetCursorInfo(ref CURSORINFO pci);

		[DllImport("user32.dll")]
		private static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);

		[DllImport("user32.dll")]
		private static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop, IntPtr hIcon, int cxWidth, int cyHeight, int istepIfAniCur, IntPtr hbrFlickerFreeDraw, int diFlags);

		[DllImport("gdi32.dll")]
		private static extern bool DeleteObject(IntPtr hObject);

		public Mp4ScreenRecorder(Rectangle rect, int fps, string outputPath, bool captureCursor, int audioMode, int maxHeight)
		{
			int num = Math.Max(160, rect.Width & -2);
			int num2 = Math.Max(120, rect.Height & -2);
			_rect = new Rectangle(rect.X, rect.Y, num, num2);
			if (maxHeight > 0 && num2 > maxHeight)
			{
				_outH = Math.Max(120, maxHeight & -2);
				_outW = Math.Max(160, (int)Math.Round((double)num * ((double)_outH / (double)num2)) & -2);
			}
			else
			{
				_outW = num;
				_outH = num2;
			}
			_fps = Math.Max(10, Math.Min(30, fps));
			_outputPath = outputPath;
			_captureCursor = captureCursor;
			_audioMode = audioMode;
		}

		private static ulong Pack2UInt32(uint hi, uint lo)
		{
			return ((ulong)hi << 32) | lo;
		}

		public void Start()
		{
			string directoryName = Path.GetDirectoryName(_outputPath);
			if (!string.IsNullOrEmpty(directoryName) && !Directory.Exists(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			_stopRequested = false;
			_discardRequested = false;
			_paused = false;
			_framesWritten = 0;
			_audioChunksWritten = 0;
			Interlocked.Exchange(ref _recordedMs, 0L);
			if (_audioMode == 1 || _audioMode == 2)
			{
				_sysAudio = new WasapiAudioSource(true);
				_sysAudio.Start();
			}
			if (_audioMode == 2 || _audioMode == 3)
			{
				_micAudio = new WasapiAudioSource(false);
				_micAudio.Start();
			}
			_worker = new Thread(RecordLoop);
			_worker.IsBackground = true;
			_worker.SetApartmentState(ApartmentState.MTA);
			_worker.Start();
		}

		public void SetPaused(bool paused)
		{
			_paused = paused;
			if (_sysAudio != null)
			{
				_sysAudio.SetPaused(paused);
			}
			if (_micAudio != null)
			{
				_micAudio.SetPaused(paused);
			}
		}

		public bool Stop(bool discard, out string err)
		{
			_discardRequested = discard;
			_stopRequested = true;
			if (_worker != null && _worker.IsAlive)
			{
				_worker.Join(8000);
			}
			if (_sysAudio != null)
			{
				_sysAudio.Dispose();
				_sysAudio = null;
			}
			if (_micAudio != null)
			{
				_micAudio.Dispose();
				_micAudio = null;
			}
			err = _lastError;
			if (discard)
			{
				try
				{
					if (File.Exists(_outputPath))
					{
						File.Delete(_outputPath);
					}
				}
				catch
				{
				}
				return true;
			}
			if (string.IsNullOrEmpty(_lastError))
			{
				return File.Exists(_outputPath);
			}
			return false;
		}

		private void RecordLoop()
		{
			bool flag = false;
			IMFAttributes ppMFAttributes = null;
			IMFSinkWriter ppSinkWriter = null;
			IMFMediaType ppMFType = null;
			IMFMediaType ppMFType2 = null;
			IMFMediaType ppMFType3 = null;
			IMFMediaType ppMFType4 = null;
			try
			{
				int num = MFStartup(131184u, 1u);
				if (num < 0)
				{
					Marshal.ThrowExceptionForHR(num);
				}
				flag = true;
				int width = _rect.Width;
				int height = _rect.Height;
				int outW = _outW;
				int outH = _outH;
				bool flag2 = outW != width || outH != height;
				MFCreateAttributes(out ppMFAttributes, 1);
				Guid guidKey = MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS;
				ppMFAttributes.SetUINT32(ref guidKey, 1);
				num = MFCreateSinkWriterFromURL(_outputPath, IntPtr.Zero, ppMFAttributes, out ppSinkWriter);
				if (num < 0)
				{
					Marshal.ThrowExceptionForHR(num);
				}
				Guid guidKey2 = MF_MT_MAJOR_TYPE;
				Guid guidKey3 = MF_MT_SUBTYPE;
				MFCreateMediaType(out ppMFType);
				Guid guidValue = MFMediaType_Video;
				Guid guidValue2 = MFVideoFormat_H264;
				Guid guidKey4 = MF_MT_AVG_BITRATE;
				Guid guidKey5 = MF_MT_INTERLACE_MODE;
				Guid guidKey6 = MF_MT_FRAME_SIZE;
				Guid guidKey7 = MF_MT_FRAME_RATE;
				Guid guidKey8 = MF_MT_PIXEL_ASPECT_RATIO;
				int unValue = Math.Max(2200000, Math.Min(12000000, (int)((long)outW * (long)outH * _fps * 14 / 100)));
				ppMFType.SetGUID(ref guidKey2, ref guidValue);
				ppMFType.SetGUID(ref guidKey3, ref guidValue2);
				ppMFType.SetUINT32(ref guidKey4, unValue);
				ppMFType.SetUINT32(ref guidKey5, 2);
				ppMFType.SetUINT64(ref guidKey6, Pack2UInt32((uint)outW, (uint)outH));
				ppMFType.SetUINT64(ref guidKey7, Pack2UInt32((uint)_fps, 1u));
				ppMFType.SetUINT64(ref guidKey8, Pack2UInt32(1u, 1u));
				int pdwStreamIndex;
				ppSinkWriter.AddStream(ppMFType, out pdwStreamIndex);
				int pdwStreamIndex2 = -1;
				bool flag3 = _audioMode != 0;
				if (flag3)
				{
					try
					{
						MFCreateMediaType(out ppMFType3);
						Guid guidValue3 = MFMediaType_Audio;
						Guid guidValue4 = MFAudioFormat_AAC;
						Guid guidKey9 = MF_MT_AUDIO_NUM_CHANNELS;
						Guid guidKey10 = MF_MT_AUDIO_SAMPLES_PER_SECOND;
						Guid guidKey11 = MF_MT_AUDIO_BITS_PER_SAMPLE;
						Guid guidKey12 = MF_MT_AUDIO_AVG_BYTES_PER_SECOND;
						ppMFType3.SetGUID(ref guidKey2, ref guidValue3);
						ppMFType3.SetGUID(ref guidKey3, ref guidValue4);
						ppMFType3.SetUINT32(ref guidKey9, 2);
						ppMFType3.SetUINT32(ref guidKey10, 48000);
						ppMFType3.SetUINT32(ref guidKey11, 16);
						ppMFType3.SetUINT32(ref guidKey12, 20000);
						ppSinkWriter.AddStream(ppMFType3, out pdwStreamIndex2);
					}
					catch
					{
						flag3 = false;
						pdwStreamIndex2 = -1;
					}
				}
				MFCreateMediaType(out ppMFType2);
				Guid guidValue5 = MFVideoFormat_RGB32;
				Guid guidKey13 = MF_MT_DEFAULT_STRIDE;
				ppMFType2.SetGUID(ref guidKey2, ref guidValue);
				ppMFType2.SetGUID(ref guidKey3, ref guidValue5);
				ppMFType2.SetUINT32(ref guidKey5, 2);
				ppMFType2.SetUINT64(ref guidKey6, Pack2UInt32((uint)outW, (uint)outH));
				ppMFType2.SetUINT64(ref guidKey7, Pack2UInt32((uint)_fps, 1u));
				ppMFType2.SetUINT64(ref guidKey8, Pack2UInt32(1u, 1u));
				ppMFType2.SetUINT32(ref guidKey13, outW * 4);
				ppSinkWriter.SetInputMediaType(pdwStreamIndex, ppMFType2, null);
				if (flag3 && pdwStreamIndex2 >= 0)
				{
					MFCreateMediaType(out ppMFType4);
					Guid guidValue6 = MFMediaType_Audio;
					Guid guidValue7 = MFAudioFormat_PCM;
					Guid guidKey14 = MF_MT_AUDIO_NUM_CHANNELS;
					Guid guidKey15 = MF_MT_AUDIO_SAMPLES_PER_SECOND;
					Guid guidKey16 = MF_MT_AUDIO_BITS_PER_SAMPLE;
					Guid guidKey17 = MF_MT_AUDIO_AVG_BYTES_PER_SECOND;
					Guid guidKey18 = MF_MT_AUDIO_BLOCK_ALIGNMENT;
					ppMFType4.SetGUID(ref guidKey2, ref guidValue6);
					ppMFType4.SetGUID(ref guidKey3, ref guidValue7);
					ppMFType4.SetUINT32(ref guidKey14, 2);
					ppMFType4.SetUINT32(ref guidKey15, 48000);
					ppMFType4.SetUINT32(ref guidKey16, 16);
					ppMFType4.SetUINT32(ref guidKey18, 4);
					ppMFType4.SetUINT32(ref guidKey17, 192000);
					ppSinkWriter.SetInputMediaType(pdwStreamIndex2, ppMFType4, null);
				}
				ppSinkWriter.BeginWriting();
				if (_sysAudio != null)
				{
					_sysAudio.ClearBuffer();
				}
				if (_micAudio != null)
				{
					_micAudio.ClearBuffer();
				}
				int num2 = outW * outH * 4;
				byte[] array = new byte[num2];
				long num3 = 10000000L / (long)_fps;
				double num4 = 1000.0 / (double)_fps;
				float[] array2 = new float[1920];
				byte[] array3 = new byte[3840];
				long num5 = 0L;
				Stopwatch stopwatch = Stopwatch.StartNew();
				long num6 = 0L;
				using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb))
				{
					using (Graphics graphics2 = Graphics.FromImage(bitmap))
					{
						using (Bitmap bitmap2 = (flag2 ? new Bitmap(outW, outH, PixelFormat.Format32bppRgb) : null))
						{
							using (Graphics graphics = (flag2 ? Graphics.FromImage(bitmap2) : null))
							{
								if (graphics != null)
								{
									graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
									graphics.CompositingQuality = CompositingQuality.HighSpeed;
								}
								while (!_stopRequested)
								{
									if (_paused)
									{
										if (stopwatch.IsRunning)
										{
											stopwatch.Stop();
										}
										Thread.Sleep(35);
										continue;
									}
									if (!stopwatch.IsRunning)
									{
										stopwatch.Start();
									}
									double totalMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
									Interlocked.Exchange(ref _recordedMs, (long)totalMilliseconds);
									long num7 = (long)(totalMilliseconds * 10000.0);
									if (flag3 && pdwStreamIndex2 >= 0)
									{
										int num8 = 0;
										while (num5 + 200000 <= num7 + 100000 && num8 < 8 && !_stopRequested)
										{
											Array.Clear(array2, 0, array2.Length);
											if (_sysAudio != null)
											{
												_sysAudio.MixInto(array2, 960);
											}
											if (_micAudio != null)
											{
												_micAudio.MixInto(array2, 960);
											}
											for (int i = 0; i < array2.Length; i++)
											{
												float num9 = array2[i];
												if (num9 > 0.999f)
												{
													num9 = 0.999f;
												}
												else if (num9 < -0.999f)
												{
													num9 = -0.999f;
												}
												short num10 = (short)(num9 * 32767f);
												array3[i * 2] = (byte)((uint)num10 & 0xFFu);
												array3[i * 2 + 1] = (byte)((uint)(num10 >> 8) & 0xFFu);
											}
											IMFMediaBuffer ppBuffer = null;
											IMFSample ppIMFSample = null;
											try
											{
												MFCreateMemoryBuffer(array3.Length, out ppBuffer);
												IntPtr ppbBuffer;
												int pcbMaxLength;
												int pcbCurrentLength;
												ppBuffer.Lock(out ppbBuffer, out pcbMaxLength, out pcbCurrentLength);
												Marshal.Copy(array3, 0, ppbBuffer, array3.Length);
												ppBuffer.Unlock();
												ppBuffer.SetCurrentLength(array3.Length);
												MFCreateSample(out ppIMFSample);
												ppIMFSample.AddBuffer(ppBuffer);
												ppIMFSample.SetSampleTime(num5);
												ppIMFSample.SetSampleDuration(200000L);
												ppSinkWriter.WriteSample(pdwStreamIndex2, ppIMFSample);
												_audioChunksWritten++;
												num5 += 200000;
												num8++;
											}
											finally
											{
												if (ppIMFSample != null)
												{
													Marshal.ReleaseComObject(ppIMFSample);
												}
												if (ppBuffer != null)
												{
													Marshal.ReleaseComObject(ppBuffer);
												}
											}
										}
									}
									if (_framesWritten == 0 || num7 >= num6)
									{
										graphics2.CopyFromScreen(_rect.Left, _rect.Top, 0, 0, _rect.Size, CopyPixelOperation.SourceCopy);
										if (_captureCursor)
										{
											DrawCursorOnto(graphics2, _rect.Left, _rect.Top);
										}
										Bitmap bitmap3 = bitmap;
										if (flag2 && graphics != null)
										{
											graphics.DrawImage(bitmap, new Rectangle(0, 0, outW, outH), new Rectangle(0, 0, width, height), GraphicsUnit.Pixel);
											bitmap3 = bitmap2;
										}
										BitmapData bitmapData = bitmap3.LockBits(new Rectangle(0, 0, outW, outH), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
										try
										{
											Marshal.Copy(bitmapData.Scan0, array, 0, num2);
										}
										finally
										{
											bitmap3.UnlockBits(bitmapData);
										}
										IMFMediaBuffer ppBuffer2 = null;
										IMFSample ppIMFSample2 = null;
										try
										{
											MFCreateMemoryBuffer(num2, out ppBuffer2);
											IntPtr ppbBuffer2;
											int pcbMaxLength2;
											int pcbCurrentLength2;
											ppBuffer2.Lock(out ppbBuffer2, out pcbMaxLength2, out pcbCurrentLength2);
											Marshal.Copy(array, 0, ppbBuffer2, num2);
											ppBuffer2.Unlock();
											ppBuffer2.SetCurrentLength(num2);
											MFCreateSample(out ppIMFSample2);
											ppIMFSample2.AddBuffer(ppBuffer2);
											long num11 = ((_framesWritten == 0) ? 0 : Math.Max(num6, num7));
											ppIMFSample2.SetSampleTime(num11);
											ppIMFSample2.SetSampleDuration(num3);
											ppSinkWriter.WriteSample(pdwStreamIndex, ppIMFSample2);
											_framesWritten++;
											num6 = num11 + num3;
										}
										finally
										{
											if (ppIMFSample2 != null)
											{
												Marshal.ReleaseComObject(ppIMFSample2);
											}
											if (ppBuffer2 != null)
											{
												Marshal.ReleaseComObject(ppBuffer2);
											}
										}
									}
									double num12 = stopwatch.Elapsed.TotalMilliseconds - totalMilliseconds;
									int num13 = (int)Math.Min(12.0, num4 - num12 - 1.0);
									if (num13 > 0 && !_stopRequested)
									{
										Thread.Sleep(num13);
									}
								}
							}
						}
					}
				}
				if (ppSinkWriter != null && !_discardRequested && _framesWritten > 0)
				{
					ppSinkWriter.FinalizeWriter();
				}
			}
			catch (Exception ex)
			{
				_lastError = ex.Message;
			}
			finally
			{
				if (ppMFType4 != null)
				{
					try
					{
						Marshal.ReleaseComObject(ppMFType4);
					}
					catch
					{
					}
				}
				if (ppMFType3 != null)
				{
					try
					{
						Marshal.ReleaseComObject(ppMFType3);
					}
					catch
					{
					}
				}
				if (ppMFType2 != null)
				{
					try
					{
						Marshal.ReleaseComObject(ppMFType2);
					}
					catch
					{
					}
				}
				if (ppMFType != null)
				{
					try
					{
						Marshal.ReleaseComObject(ppMFType);
					}
					catch
					{
					}
				}
				if (ppSinkWriter != null)
				{
					try
					{
						Marshal.ReleaseComObject(ppSinkWriter);
					}
					catch
					{
					}
				}
				if (ppMFAttributes != null)
				{
					try
					{
						Marshal.ReleaseComObject(ppMFAttributes);
					}
					catch
					{
					}
				}
				if (flag)
				{
					try
					{
						MFShutdown();
					}
					catch
					{
					}
				}
			}
		}

		private static void DrawCursorOnto(Graphics g, int originX, int originY)
		{
			try
			{
				CURSORINFO pci = default(CURSORINFO);
				pci.cbSize = Marshal.SizeOf(typeof(CURSORINFO));
				if (!GetCursorInfo(ref pci) || (pci.flags & 1) == 0 || pci.hCursor == IntPtr.Zero)
				{
					return;
				}
				int num = 0;
				int num2 = 0;
				ICONINFO piconinfo;
				if (GetIconInfo(pci.hCursor, out piconinfo))
				{
					num = piconinfo.xHotspot;
					num2 = piconinfo.yHotspot;
					if (piconinfo.hbmMask != IntPtr.Zero)
					{
						DeleteObject(piconinfo.hbmMask);
					}
					if (piconinfo.hbmColor != IntPtr.Zero)
					{
						DeleteObject(piconinfo.hbmColor);
					}
				}
				int xLeft = pci.ptScreenPos.X - originX - num;
				int yTop = pci.ptScreenPos.Y - originY - num2;
				IntPtr hdc = g.GetHdc();
				try
				{
					DrawIconEx(hdc, xLeft, yTop, pci.hCursor, 0, 0, 0, IntPtr.Zero, 3);
				}
				finally
				{
					g.ReleaseHdc(hdc);
				}
			}
			catch
			{
			}
		}

		public void Dispose()
		{
			string err;
			Stop(true, out err);
		}
	}
}
