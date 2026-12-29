namespace ClashTunWidget
{
	internal sealed class MihomoStatus
	{
		public bool Connected;

		public bool TunEnabled;

		public string ProxyMode = "rule";

		public TunConfigSnapshot TunConfig;
	}
}
