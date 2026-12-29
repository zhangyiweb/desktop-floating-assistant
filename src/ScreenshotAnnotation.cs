using System.Collections.Generic;
using System.Drawing;

namespace ClashTunWidget
{
	internal sealed class ScreenshotAnnotation
	{
		public AnnotTool Tool;

		public Color Color;

		public float StrokeWidth;

		public Point Start;

		public Point End;

		public List<Point> Points;

		public string Text;
	}
}
