using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace ClashTunWidget
{
	internal sealed class HardwareMonitor : IDisposable
	{
		[DllImport("iphlpapi.dll")]
		private static extern int GetIfEntry2(ref MIB_IF_ROW2 pIfRow);

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct MIB_IF_ROW2
		{
			public ulong InterfaceLuid;

			public uint InterfaceIndex;

			public Guid InterfaceGuid;

			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
			public string Alias;

			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
			public string Description;

			public uint PhysicalAddressLength;

			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
			public byte[] PhysicalAddress;

			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
			public byte[] PermanentPhysicalAddress;

			public uint Mtu;

			public uint Type;

			public int TunnelType;

			public int MediaType;

			public int PhysicalMediumType;

			public int AccessType;

			public int DirectionType;

			public byte InterfaceAndOperStatusFlags;

			public int OperStatus;

			public int AdminStatus;

			public int MediaConnectState;

			public Guid NetworkGuid;

			public int ConnectionType;

			public ulong TransmitLinkSpeed;

			public ulong ReceiveLinkSpeed;

			public ulong InOctets;

			public ulong InUcastPkts;

			public ulong InNUcastPkts;

			public ulong InDiscards;

			public ulong InErrors;

			public ulong InUnknownProtos;

			public ulong InUcastOctets;

			public ulong InMulticastOctets;

			public ulong InBroadcastOctets;

			public ulong OutOctets;

			public ulong OutUcastPkts;

			public ulong OutNUcastPkts;

			public ulong OutDiscards;

			public ulong OutErrors;

			public ulong OutUcastOctets;

			public ulong OutMulticastOctets;

			public ulong OutBroadcastOctets;

			public ulong OutQLen;
		}

		private bool _hasCpuBase;

		private ulong _prevIdle;

		private ulong _prevKernel;

		private ulong _prevUser;

		private IntPtr _pdhQuery = IntPtr.Zero;

		private IntPtr _pdhGpuCounter = IntPtr.Zero;

		private IntPtr _pdhBuf = IntPtr.Zero;

		private uint _pdhBufSize;

		private bool _pdhPrimed;

		private bool _pdhInitTried;

		private readonly Dictionary<string, double> _gpuEngineBuckets = new Dictionary<string, double>(16);

		public int CpuPercent;

		public int GpuPercent;

		public int RamPercent;

		public double RamUsedGb;

		public double RamTotalGb;

		public long SysUpBytesPerSec;

		public long SysDownBytesPerSec;

		private bool _hasNetBase;

		private ulong _prevNetSent;

		private ulong _prevNetRecv;

		private long _prevNetTicks;

		private uint[] _cachedNicIndices = new uint[0];

		private long _lastNicEnumTicks;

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
			case NetworkInterfaceType.Ethernet:
			case NetworkInterfaceType.Ppp:
			case NetworkInterfaceType.FastEthernetT:
			case NetworkInterfaceType.FastEthernetFx:
			case NetworkInterfaceType.Wireless80211:
			case NetworkInterfaceType.GigabitEthernet:
			{
				string text = (nic.Description ?? "").ToLowerInvariant();
				string text2 = (nic.Name ?? "").ToLowerInvariant();
				for (int i = 0; i < VirtualKeywords.Length; i++)
				{
					string value = VirtualKeywords[i];
					if (text.IndexOf(value, StringComparison.Ordinal) >= 0 || text2.IndexOf(value, StringComparison.Ordinal) >= 0)
					{
						return false;
					}
				}
				return true;
			}
			default:
				return false;
			}
		}

		private void RefreshCachedNicIndices()
		{
			_lastNicEnumTicks = Stopwatch.GetTimestamp();
			try
			{
				NetworkInterface[] all = NetworkInterface.GetAllNetworkInterfaces();
				List<uint> physical = new List<uint>(4);
				List<uint> fallback = new List<uint>(4);
				for (int i = 0; i < all.Length; i++)
				{
					NetworkInterface nic = all[i];
					if (nic.OperationalStatus != OperationalStatus.Up)
					{
						continue;
					}
					int idx = TryGetNicIndex(nic);
					if (idx <= 0)
					{
						continue;
					}
					if (IsPhysicalActiveNic(nic))
					{
						physical.Add((uint)idx);
					}
					else if (nic.NetworkInterfaceType != NetworkInterfaceType.Loopback && nic.NetworkInterfaceType != NetworkInterfaceType.Tunnel && nic.NetworkInterfaceType != (NetworkInterfaceType)53)
					{
						fallback.Add((uint)idx);
					}
				}
				_cachedNicIndices = (physical.Count > 0) ? physical.ToArray() : fallback.ToArray();
			}
			catch
			{
			}
		}

		private static int TryGetNicIndex(NetworkInterface nic)
		{
			try
			{
				IPInterfaceProperties props = nic.GetIPProperties();
				if (props != null)
				{
					IPv4InterfaceProperties v4 = props.GetIPv4Properties();
					if (v4 != null && v4.Index > 0)
					{
						return v4.Index;
					}
				}
			}
			catch
			{
			}
			return 0;
		}

		private void SampleSystemNetwork()
		{
			try
			{
				long nowTicks = Stopwatch.GetTimestamp();
				double sinceEnum = (double)(nowTicks - _lastNicEnumTicks) / (double)Stopwatch.Frequency;
				if (_cachedNicIndices.Length == 0 || _lastNicEnumTicks == 0L || sinceEnum >= 20.0)
				{
					RefreshCachedNicIndices();
				}

				ulong totalSent = 0UL;
				ulong totalRecv = 0UL;
				bool anyOk = false;

				if (_cachedNicIndices.Length > 0)
				{
					for (int i = 0; i < _cachedNicIndices.Length; i++)
					{
						MIB_IF_ROW2 row = default(MIB_IF_ROW2);
						row.InterfaceIndex = _cachedNicIndices[i];
						if (GetIfEntry2(ref row) == 0 && row.OperStatus == 1)
						{
							totalSent += row.OutOctets;
							totalRecv += row.InOctets;
							anyOk = true;
						}
						else
						{
							// Adapter state changed; trigger refresh next cycle
							_lastNicEnumTicks = 0L;
						}
					}
				}

				if (!anyOk)
				{
					// Fallback if native GetIfEntry2 failed or adapter changed
					RefreshCachedNicIndices();
					for (int i = 0; i < _cachedNicIndices.Length; i++)
					{
						MIB_IF_ROW2 row = default(MIB_IF_ROW2);
						row.InterfaceIndex = _cachedNicIndices[i];
						if (GetIfEntry2(ref row) == 0 && row.OperStatus == 1)
						{
							totalSent += row.OutOctets;
							totalRecv += row.InOctets;
							anyOk = true;
						}
					}
				}

				if (anyOk && _hasNetBase)
				{
					double dt = (double)(nowTicks - _prevNetTicks) / (double)Stopwatch.Frequency;
					if (dt > 0.1)
					{
						ulong dSent = (totalSent >= _prevNetSent) ? (totalSent - _prevNetSent) : 0UL;
						ulong dRecv = (totalRecv >= _prevNetRecv) ? (totalRecv - _prevNetRecv) : 0UL;
						SysUpBytesPerSec = (long)Math.Round((double)dSent / dt);
						SysDownBytesPerSec = (long)Math.Round((double)dRecv / dt);
					}
				}
				if (anyOk)
				{
					_prevNetSent = totalSent;
					_prevNetRecv = totalRecv;
					_prevNetTicks = nowTicks;
					_hasNetBase = true;
				}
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
			Sample(true, true);
		}

		public void Sample(bool needHardware, bool needSystemNet)
		{
			if (needHardware)
			{
				SampleCpu();
				SampleRam();
				SampleGpu();
			}
			if (needSystemNet)
			{
				SampleSystemNetwork();
			}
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
				NativeMethods.MEMORYSTATUSEX lpBuffer = default(NativeMethods.MEMORYSTATUSEX);
				lpBuffer.dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX));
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
				uint lpdwBufferSize = _pdhBufSize;
				uint lpdwItemCount = 0u;
				uint status = (_pdhBuf != IntPtr.Zero && lpdwBufferSize > 0u)
					? NativeMethods.PdhGetFormattedCounterArray(_pdhGpuCounter, 512u, ref lpdwBufferSize, ref lpdwItemCount, _pdhBuf)
					: 1u;
				if (status != 0u)
				{
					lpdwBufferSize = 0u;
					lpdwItemCount = 0u;
					NativeMethods.PdhGetFormattedCounterArray(_pdhGpuCounter, 512u, ref lpdwBufferSize, ref lpdwItemCount, IntPtr.Zero);
					if (lpdwBufferSize == 0u || lpdwItemCount == 0u)
					{
						return;
					}
					if (lpdwBufferSize > _pdhBufSize || _pdhBuf == IntPtr.Zero)
					{
						if (_pdhBuf != IntPtr.Zero)
						{
							Marshal.FreeHGlobal(_pdhBuf);
						}
						uint allocSize = lpdwBufferSize + 4096u;
						_pdhBuf = Marshal.AllocHGlobal((int)allocSize);
						_pdhBufSize = allocSize;
					}
					lpdwBufferSize = _pdhBufSize;
					if (NativeMethods.PdhGetFormattedCounterArray(_pdhGpuCounter, 512u, ref lpdwBufferSize, ref lpdwItemCount, _pdhBuf) != 0)
					{
						return;
					}
				}
				if (lpdwItemCount == 0u)
				{
					return;
				}
				int itemSize = Marshal.SizeOf(typeof(NativeMethods.PDH_FMT_COUNTERVALUE_ITEM));
				_gpuEngineBuckets.Clear();
				for (int i = 0; i < lpdwItemCount; i++)
				{
					NativeMethods.PDH_FMT_COUNTERVALUE_ITEM item = (NativeMethods.PDH_FMT_COUNTERVALUE_ITEM)Marshal.PtrToStructure(IntPtr.Add(_pdhBuf, i * itemSize), typeof(NativeMethods.PDH_FMT_COUNTERVALUE_ITEM));
					if (item.FmtValue.CStatus == 0 && item.FmtValue.doubleValue > 0.0)
					{
						string text = Marshal.PtrToStringUni(item.szName) ?? "";
						int num2 = text.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
						string key = ((num2 >= 0) ? text.Substring(num2) : text);
						double value;
						_gpuEngineBuckets.TryGetValue(key, out value);
						_gpuEngineBuckets[key] = value + item.FmtValue.doubleValue;
					}
				}
				double maxVal = 0.0;
				foreach (double v in _gpuEngineBuckets.Values)
				{
					if (v > maxVal)
					{
						maxVal = v;
					}
				}
				GpuPercent = (int)Math.Round(Math.Max(0.0, Math.Min(100.0, maxVal)));
			}
			catch
			{
			}
		}

		public void Dispose()
		{
			if (_pdhBuf != IntPtr.Zero)
			{
				try { Marshal.FreeHGlobal(_pdhBuf); } catch { }
				_pdhBuf = IntPtr.Zero;
				_pdhBufSize = 0u;
			}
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
