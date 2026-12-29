using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace ClashTunWidget
{
	internal sealed class WasapiAudioSource : IDisposable
	{
		[ComImport]
		[Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
		private class MMDeviceEnumeratorCom
		{
		}

		[ComImport]
		[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IMMDeviceEnumerator
		{
			void EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);

			[PreserveSig]
			int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
		}

		[ComImport]
		[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IMMDevice
		{
			[PreserveSig]
			int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
		}

		[ComImport]
		[Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2")]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IAudioClient
		{
			[PreserveSig]
			int Initialize(int ShareMode, int StreamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, IntPtr AudioSessionGuid);

			[PreserveSig]
			int GetBufferSize(out uint pNumBufferFrames);

			[PreserveSig]
			int GetStreamLatency(out long phnsLatency);

			[PreserveSig]
			int GetCurrentPadding(out uint pNumPaddingFrames);

			[PreserveSig]
			int IsFormatSupported(int ShareMode, IntPtr pFormat, out IntPtr ppClosestMatch);

			[PreserveSig]
			int GetMixFormat(out IntPtr ppDeviceFormat);

			[PreserveSig]
			int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);

			[PreserveSig]
			int Start();

			[PreserveSig]
			int Stop();

			[PreserveSig]
			int Reset();

			[PreserveSig]
			int SetEventHandle(IntPtr eventHandle);

			[PreserveSig]
			int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
		}

		[ComImport]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		[Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317")]
		private interface IAudioCaptureClient
		{
			[PreserveSig]
			int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);

			[PreserveSig]
			int ReleaseBuffer(uint NumFramesRead);

			[PreserveSig]
			int GetNextPacketSize(out uint pNumFramesInNextPacket);
		}

		[StructLayout(LayoutKind.Sequential, Pack = 1)]
		private struct WAVEFORMATEX
		{
			public ushort wFormatTag;

			public ushort nChannels;

			public uint nSamplesPerSec;

			public uint nAvgBytesPerSec;

			public ushort nBlockAlign;

			public ushort wBitsPerSample;

			public ushort cbSize;
		}

		private const int AUDCLNT_STREAMFLAGS_LOOPBACK = 131072;

		private const int TargetSampleRate = 48000;

		private static readonly Guid IID_IAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");

		private static readonly Guid IID_IAudioCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");

		private static readonly Guid KSDATAFORMAT_SUBTYPE_IEEE_FLOAT = new Guid("00000003-0000-0010-8000-00aa00389b71");

		private readonly bool _loopback;

		private readonly object _lock = new object();

		private readonly float[] _ring = new float[192000];

		private int _readPos;

		private int _writePos;

		private int _available;

		private Thread _thread;

		private volatile bool _stop;

		private volatile bool _paused;

		private volatile bool _active;

		public bool IsActive
		{
			get
			{
				return _active;
			}
		}

		public WasapiAudioSource(bool loopback)
		{
			_loopback = loopback;
		}

		public void Start()
		{
			_stop = false;
			_thread = new Thread(CaptureLoop);
			_thread.IsBackground = true;
			_thread.SetApartmentState(ApartmentState.MTA);
			_thread.Start();
		}

		public void SetPaused(bool paused)
		{
			_paused = paused;
			if (paused)
			{
				ClearBuffer();
			}
		}

		public void ClearBuffer()
		{
			lock (_lock)
			{
				_readPos = 0;
				_writePos = 0;
				_available = 0;
			}
		}

		public void MixInto(float[] destStereo, int stereoFrames)
		{
			int val = stereoFrames * 2;
			lock (_lock)
			{
				int num = Math.Min(val, _available);
				int num2 = _ring.Length;
				for (int i = 0; i < num; i++)
				{
					destStereo[i] += _ring[_readPos];
					_readPos++;
					if (_readPos >= num2)
					{
						_readPos = 0;
					}
				}
				_available -= num;
			}
		}

		private void PushStereo(float l, float r)
		{
			int num = _ring.Length;
			if (_available + 2 > num)
			{
				_readPos = (_readPos + 2) % num;
				_available -= 2;
			}
			_ring[_writePos] = l;
			_writePos++;
			if (_writePos >= num)
			{
				_writePos = 0;
			}
			_ring[_writePos] = r;
			_writePos++;
			if (_writePos >= num)
			{
				_writePos = 0;
			}
			_available += 2;
		}

		private void CaptureLoop()
		{
			IMMDeviceEnumerator iMMDeviceEnumerator = null;
			IMMDevice ppEndpoint = null;
			IAudioClient audioClient = null;
			IAudioCaptureClient audioCaptureClient = null;
			IntPtr ppDeviceFormat = IntPtr.Zero;
			try
			{
				iMMDeviceEnumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
				int dataFlow = ((!_loopback) ? 1 : 0);
				if (iMMDeviceEnumerator.GetDefaultAudioEndpoint(dataFlow, 0, out ppEndpoint) != 0 || ppEndpoint == null)
				{
					return;
				}
				Guid iid = IID_IAudioClient;
				object ppInterface;
				if (ppEndpoint.Activate(ref iid, 23, IntPtr.Zero, out ppInterface) != 0 || ppInterface == null)
				{
					return;
				}
				audioClient = (IAudioClient)ppInterface;
				if (audioClient.GetMixFormat(out ppDeviceFormat) != 0 || ppDeviceFormat == IntPtr.Zero)
				{
					return;
				}
				WAVEFORMATEX wAVEFORMATEX = (WAVEFORMATEX)Marshal.PtrToStructure(ppDeviceFormat, typeof(WAVEFORMATEX));
				int channels = Math.Max(1, (int)wAVEFORMATEX.nChannels);
				int num = Math.Max(8000, (int)wAVEFORMATEX.nSamplesPerSec);
				int wBitsPerSample = wAVEFORMATEX.wBitsPerSample;
				int num2 = Math.Max(1, (int)wAVEFORMATEX.nBlockAlign);
				bool isFloat = wAVEFORMATEX.wFormatTag == 3;
				if (wAVEFORMATEX.wFormatTag == 65534 && wAVEFORMATEX.cbSize >= 22)
				{
					byte[] array = new byte[16];
					Marshal.Copy(new IntPtr(ppDeviceFormat.ToInt64() + 24), array, 0, 16);
					Guid guid = new Guid(array);
					if (guid == KSDATAFORMAT_SUBTYPE_IEEE_FLOAT)
					{
						isFloat = true;
					}
				}
				int streamFlags = (_loopback ? 131072 : 0);
				if (audioClient.Initialize(0, streamFlags, 10000000L, 0L, ppDeviceFormat, IntPtr.Zero) != 0)
				{
					return;
				}
				Guid riid = IID_IAudioCaptureClient;
				object ppv;
				if (audioClient.GetService(ref riid, out ppv) != 0 || ppv == null)
				{
					return;
				}
				audioCaptureClient = (IAudioCaptureClient)ppv;
				if (audioClient.Start() != 0)
				{
					return;
				}
				_active = true;
				byte[] array2 = new byte[0];
				double num3 = 0.0;
				double num4 = (double)num / 48000.0;
				while (!_stop)
				{
					uint pNumFramesInNextPacket = 0u;
					if (audioCaptureClient.GetNextPacketSize(out pNumFramesInNextPacket) != 0)
					{
						break;
					}
					if (pNumFramesInNextPacket == 0)
					{
						Thread.Sleep(6);
						continue;
					}
					while (pNumFramesInNextPacket != 0 && !_stop)
					{
						IntPtr ppData;
						uint pNumFramesToRead;
						uint pdwFlags;
						ulong pu64DevicePosition;
						ulong pu64QPCPosition;
						if (audioCaptureClient.GetBuffer(out ppData, out pNumFramesToRead, out pdwFlags, out pu64DevicePosition, out pu64QPCPosition) != 0)
						{
							pNumFramesInNextPacket = 0u;
							break;
						}
						try
						{
							if (!_paused && pNumFramesToRead != 0)
							{
								bool flag = (pdwFlags & 2u) != 0 || ppData == IntPtr.Zero;
								int num5 = (int)pNumFramesToRead * num2;
								if (!flag && array2.Length < num5)
								{
									array2 = new byte[num5];
								}
								if (!flag)
								{
									Marshal.Copy(ppData, array2, 0, num5);
								}
								lock (_lock)
								{
									if (num == 48000)
									{
										for (int i = 0; i < (int)pNumFramesToRead; i++)
										{
											if (flag)
											{
												PushStereo(0f, 0f);
												continue;
											}
											float left;
											float right;
											ReadFrame(array2, i * num2, channels, wBitsPerSample, isFloat, out left, out right);
											PushStereo(left, right);
										}
									}
									else
									{
										for (; num3 < (double)pNumFramesToRead; num3 += num4)
										{
											if (flag)
											{
												PushStereo(0f, 0f);
												continue;
											}
											int num6 = (int)num3;
											int num7 = Math.Min((int)(pNumFramesToRead - 1), num6 + 1);
											float num8 = (float)(num3 - (double)num6);
											float left2;
											float right2;
											ReadFrame(array2, num6 * num2, channels, wBitsPerSample, isFloat, out left2, out right2);
											float left3;
											float right3;
											ReadFrame(array2, num7 * num2, channels, wBitsPerSample, isFloat, out left3, out right3);
											PushStereo(left2 + (left3 - left2) * num8, right2 + (right3 - right2) * num8);
										}
										num3 -= (double)pNumFramesToRead;
									}
								}
							}
						}
						finally
						{
							audioCaptureClient.ReleaseBuffer(pNumFramesToRead);
						}
						audioCaptureClient.GetNextPacketSize(out pNumFramesInNextPacket);
					}
				}
				audioClient.Stop();
			}
			catch
			{
			}
			finally
			{
				_active = false;
				if (ppDeviceFormat != IntPtr.Zero)
				{
					Marshal.FreeCoTaskMem(ppDeviceFormat);
				}
				if (audioCaptureClient != null)
				{
					try
					{
						Marshal.ReleaseComObject(audioCaptureClient);
					}
					catch
					{
					}
				}
				if (audioClient != null)
				{
					try
					{
						Marshal.ReleaseComObject(audioClient);
					}
					catch
					{
					}
				}
				if (ppEndpoint != null)
				{
					try
					{
						Marshal.ReleaseComObject(ppEndpoint);
					}
					catch
					{
					}
				}
				if (iMMDeviceEnumerator != null)
				{
					try
					{
						Marshal.ReleaseComObject(iMMDeviceEnumerator);
					}
					catch
					{
					}
				}
			}
		}

		private static void ReadFrame(byte[] buf, int offset, int channels, int bits, bool isFloat, out float left, out float right)
		{
			if (isFloat && bits == 32)
			{
				left = BitConverter.ToSingle(buf, offset);
				right = ((channels >= 2) ? BitConverter.ToSingle(buf, offset + 4) : left);
				return;
			}
			switch (bits)
			{
			case 16:
				left = (float)BitConverter.ToInt16(buf, offset) / 32768f;
				right = ((channels >= 2) ? ((float)BitConverter.ToInt16(buf, offset + 2) / 32768f) : left);
				break;
			case 32:
				left = (float)BitConverter.ToInt32(buf, offset) / 2.14748365E+09f;
				right = ((channels >= 2) ? ((float)BitConverter.ToInt32(buf, offset + 4) / 2.14748365E+09f) : left);
				break;
			default:
				left = 0f;
				right = 0f;
				break;
			}
		}

		public void Dispose()
		{
			_stop = true;
			if (_thread != null && _thread.IsAlive)
			{
				_thread.Join(1500);
			}
		}
	}
}
