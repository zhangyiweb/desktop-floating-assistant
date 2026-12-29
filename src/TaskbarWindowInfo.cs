using System;
using System.Drawing;

namespace ClashTunWidget
{
	internal sealed class TaskbarWindowInfo
	{
		public IntPtr Hwnd;

		public uint Pid;

		public string Title;

		public bool IsMinimized;

		public bool IsForeground;

		public RectangleF HitRect;

		public RectangleF CloseRect;
	}
}
