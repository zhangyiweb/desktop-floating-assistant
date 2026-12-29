using System.Collections.Generic;

namespace ClashTunWidget
{
	internal sealed class TunConfigSnapshot
	{
		public bool Enable;

		public string Device = "Meta";

		public string Stack = "gvisor";

		public bool AutoRoute = true;

		public bool StrictRoute;

		public bool AutoDetectInterface = true;

		public List<string> DnsHijack = new List<string> { "any:53" };

		public int Mtu = 1500;

		public List<string> Inet4Address = new List<string> { "198.18.0.1/30" };
	}
}
