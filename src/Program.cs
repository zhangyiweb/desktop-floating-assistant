using System;
using System.Threading;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal static class Program
	{
		private const string MutexName = "Global\\ClashTunFloatingWidget_SingleInstance_v1";

		private static readonly int WM_SHOW_EXISTING = NativeMethods.RegisterWindowMessage("ClashTunFloatingWidget_ShowExisting");

		[STAThread]
		private static void Main(string[] args)
		{
			EnableDpiAwareness();
			bool flag = false;
			if (args != null)
			{
				foreach (string a in args)
				{
					if (string.Equals(a, "--restart", StringComparison.OrdinalIgnoreCase))
					{
						flag = true;
					}
				}
			}
			bool createdNew;
			using (Mutex mutex = new Mutex(true, "Global\\ClashTunFloatingWidget_SingleInstance_v1", out createdNew))
			{
				if (!createdNew)
				{
					if (!flag)
					{
						NativeMethods.PostMessage((IntPtr)65535, WM_SHOW_EXISTING, IntPtr.Zero, IntPtr.Zero);
						return;
					}
					bool flag2 = false;
					try
					{
						flag2 = mutex.WaitOne(4000, false);
					}
					catch (AbandonedMutexException)
					{
						flag2 = true;
					}
					if (!flag2)
					{
						return;
					}
				}
				Application.EnableVisualStyles();
				Application.SetCompatibleTextRenderingDefault(false);
				Application.Run(new FloatingPillForm(WM_SHOW_EXISTING));
			}
		}

		private static void EnableDpiAwareness()
		{
			try
			{
				if (NativeMethods.SetProcessDpiAwarenessContext(new IntPtr(-4)))
				{
					return;
				}
			}
			catch
			{
			}
			try
			{
				NativeMethods.SetProcessDPIAware();
			}
			catch
			{
			}
		}
	}
}
