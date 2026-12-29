using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace ClashTunWidget
{
	internal sealed class HardwareMonitor : IDisposable
	{
		private bool _hasCpuBase;

		private ulong _prevIdle;

		private ulong _prevKernel;

		private ulong _prevUser;

		private IntPtr _pdhQuery = IntPtr.Zero;

		private IntPtr _pdhGpuCounter = IntPtr.Zero;

		private bool _pdhPrimed;

		private bool _pdhInitTried;

		public int CpuPercent;

		public int GpuPercent;

		public int RamPercent;

		public double RamUsedGb;

		public double RamTotalGb;

		public long SysUpBytesPerSec;

		public long SysDownBytesPerSec;

		private bool _hasNetBase;

		private long _prevNetSent;

		private long _prevNetRecv;

		private long _prevNetTicks;

		private static readonly string[] VirtualKeywords = new string[20]
		{
			"virtual", "vmware", "virtualbox", "hyper-v", "vethernet", "tap-", "wintun", "meta tunnel", "loopback", "npcap",
			"bluetooth", "pseudo", "radmin", "zerotier", "tailscale", "wireguard", "oray", "hamachi", "isatap", "teredo"
		};

		private static bool IsPhysicalActiveNic(NetworkInterface nic)
		{
			if (nic.OperationalStatus != OperationalStatus.Up)
			{
				return false;
			}
			switch (nic.NetworkInterfaceType)
			{
			case NetworkInterfaceType.Loopback:
			case (NetworkInterfaceType)53:
			case NetworkInterfaceType.Tunnel:
				return false;
			default:
				return false;
			case NetworkInterfaceType.Ethernet:
			case NetworkInterfaceType.Ppp:
			case NetworkInterfaceType.FastEthernetT:
			case NetworkInterfaceType.FastEthernetFx:
			case NetworkInterfaceType.Wireless80211:
			case NetworkInterfaceType.GigabitEthernet:
			{
				string text = (nic.Description ?? "").ToLowerInvariant();
				string text2 = (nic.Name ?? "").ToLowerInvariant();
				string[] virtualKeywords = VirtualKeywords;
				foreach (string value in virtualKeywords)
				{
					if (text.IndexOf(value, StringComparison.Ordinal) >= 0 || text2.IndexOf(value, StringComparison.Ordinal) >= 0)
					{
						return false;
					}
				}
				return true;
			}
			}
		}

		private void SampleSystemNetwork()
		{
			try
			{
				NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
				long num = 0L;
				long num2 = 0L;
				int num3 = 0;
				NetworkInterface[] array = allNetworkInterfaces;
				foreach (NetworkInterface networkInterface in array)
				{
					if (IsPhysicalActiveNic(networkInterface))
					{
						IPInterfaceStatistics iPStatistics = networkInterface.GetIPStatistics();
						num += iPStatistics.BytesSent;
						num2 += iPStatistics.BytesReceived;
						num3++;
					}
				}
				if (num3 == 0)
				{
					NetworkInterface[] array2 = allNetworkInterfaces;
					foreach (NetworkInterface networkInterface2 in array2)
					{
						if (networkInterface2.OperationalStatus == OperationalStatus.Up)
						{
							NetworkInterfaceType networkInterfaceType = networkInterface2.NetworkInterfaceType;
							if (networkInterfaceType != NetworkInterfaceType.Loopback && networkInterfaceType != NetworkInterfaceType.Tunnel && networkInterfaceType != (NetworkInterfaceType)53)
							{
								IPInterfaceStatistics iPStatistics2 = networkInterface2.GetIPStatistics();
								num += iPStatistics2.BytesSent;
								num2 += iPStatistics2.BytesReceived;
							}
						}
					}
				}
				long timestamp = Stopwatch.GetTimestamp();
				if (_hasNetBase)
				{
					double num4 = (double)(timestamp - _prevNetTicks) / (double)Stopwatch.Frequency;
					if (num4 > 0.1)
					{
						long num5 = ((num >= _prevNetSent) ? (num - _prevNetSent) : 0);
						long num6 = ((num2 >= _prevNetRecv) ? (num2 - _prevNetRecv) : 0);
						SysUpBytesPerSec = (long)Math.Round((double)num5 / num4);
						SysDownBytesPerSec = (long)Math.Round((double)num6 / num4);
					}
				}
				_prevNetSent = num;
				_prevNetRecv = num2;
				_prevNetTicks = timestamp;
				_hasNetBase = true;
			}
			catch
			{
			}
		}

		private void EnsurePdh()
		{
			if (_pdhInitTried)
			{
				return;
			}
			_pdhInitTried = true;
			try
			{
				IntPtr phQuery;
				if (NativeMethods.PdhOpenQuery(null, IntPtr.Zero, out phQuery) == 0)
				{
					IntPtr phCounter;
					if (NativeMethods.PdhAddEnglishCounter(phQuery, "\\GPU Engine(*)\\Utilization Percentage", IntPtr.Zero, out phCounter) == 0)
					{
						_pdhQuery = phQuery;
						_pdhGpuCounter = phCounter;
						NativeMethods.PdhCollectQueryData(_pdhQuery);
						_pdhPrimed = true;
					}
					else
					{
						NativeMethods.PdhCloseQuery(phQuery);
					}
				}
			}
			catch
			{
			}
		}

		public void Sample()
		{
			SampleCpu();
			SampleRam();
			SampleGpu();
			SampleSystemNetwork();
		}

		private void SampleCpu()
		{
			try
			{
				NativeMethods.FILETIME lpIdleTime;
				NativeMethods.FILETIME lpKernelTime;
				NativeMethods.FILETIME lpUserTime;
				if (!NativeMethods.GetSystemTimes(out lpIdleTime, out lpKernelTime, out lpUserTime))
				{
					return;
				}
				ulong num = lpIdleTime.ToUInt64();
				ulong num2 = lpKernelTime.ToUInt64();
				ulong num3 = lpUserTime.ToUInt64();
				if (_hasCpuBase)
				{
					ulong num4 = num - _prevIdle;
					ulong num5 = num2 - _prevKernel;
					ulong num6 = num3 - _prevUser;
					ulong num7 = num5 + num6;
					if (num7 != 0)
					{
						double val = (double)((num7 > num4) ? (num7 - num4) : 0) * 100.0 / (double)num7;
						CpuPercent = (int)Math.Round(Math.Max(0.0, Math.Min(100.0, val)));
					}
				}
				_prevIdle = num;
				_prevKernel = num2;
				_prevUser = num3;
				_hasCpuBase = true;
			}
			catch
			{
			}
		}

		private void SampleRam()
		{
			try
			{
				NativeMethods.MEMORYSTATUSEX mEMORYSTATUSEX = default(NativeMethods.MEMORYSTATUSEX);
				mEMORYSTATUSEX.dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX));
				NativeMethods.MEMORYSTATUSEX lpBuffer = mEMORYSTATUSEX;
				if (NativeMethods.GlobalMemoryStatusEx(ref lpBuffer))
				{
					RamPercent = (int)lpBuffer.dwMemoryLoad;
					RamTotalGb = (double)lpBuffer.ullTotalPhys / 1073741824.0;
					RamUsedGb = (double)(lpBuffer.ullTotalPhys - lpBuffer.ullAvailPhys) / 1073741824.0;
				}
			}
			catch
			{
			}
		}

		private void SampleGpu()
		{
			try
			{
				EnsurePdh();
				if (_pdhQuery == IntPtr.Zero || _pdhGpuCounter == IntPtr.Zero || NativeMethods.PdhCollectQueryData(_pdhQuery) != 0)
				{
					return;
				}
				if (!_pdhPrimed)
				{
					_pdhPrimed = true;
					return;
				}
				uint lpdwBufferSize = 0u;
				uint lpdwItemCount = 0u;
				NativeMethods.PdhGetFormattedCounterArray(_pdhGpuCounter, 512u, ref lpdwBufferSize, ref lpdwItemCount, IntPtr.Zero);
				if (lpdwBufferSize == 0 || lpdwItemCount == 0)
				{
					return;
				}
				IntPtr intPtr = Marshal.AllocHGlobal((int)lpdwBufferSize);
				try
				{
					if (NativeMethods.PdhGetFormattedCounterArray(_pdhGpuCounter, 512u, ref lpdwBufferSize, ref lpdwItemCount, intPtr) != 0)
					{
						return;
					}
					int num = Marshal.SizeOf(typeof(NativeMethods.PDH_FMT_COUNTERVALUE_ITEM));
					Dictionary<string, double> dictionary = new Dictionary<string, double>();
					for (int i = 0; i < lpdwItemCount; i++)
					{
						NativeMethods.PDH_FMT_COUNTERVALUE_ITEM pDH_FMT_COUNTERVALUE_ITEM = (NativeMethods.PDH_FMT_COUNTERVALUE_ITEM)Marshal.PtrToStructure(IntPtr.Add(intPtr, i * num), typeof(NativeMethods.PDH_FMT_COUNTERVALUE_ITEM));
						if (pDH_FMT_COUNTERVALUE_ITEM.FmtValue.CStatus == 0 && pDH_FMT_COUNTERVALUE_ITEM.FmtValue.doubleValue > 0.0)
						{
							string text = Marshal.PtrToStringUni(pDH_FMT_COUNTERVALUE_ITEM.szName) ?? "";
							int num2 = text.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
							string key = ((num2 >= 0) ? text.Substring(num2) : text);
							double value;
							dictionary.TryGetValue(key, out value);
							dictionary[key] = value + pDH_FMT_COUNTERVALUE_ITEM.FmtValue.doubleValue;
						}
					}
					double num3 = 0.0;
					foreach (double value2 in dictionary.Values)
					{
						double num4 = value2;
						if (num4 > num3)
						{
							num3 = num4;
						}
					}
					GpuPercent = (int)Math.Round(Math.Max(0.0, Math.Min(100.0, num3)));
				}
				finally
				{
					Marshal.FreeHGlobal(intPtr);
				}
			}
			catch
			{
			}
		}

		public void Dispose()
		{
			if (_pdhQuery != IntPtr.Zero)
			{
				try
				{
					NativeMethods.PdhCloseQuery(_pdhQuery);
				}
				catch
				{
				}
				_pdhQuery = IntPtr.Zero;
				_pdhGpuCounter = IntPtr.Zero;
			}
		}
	}
}
