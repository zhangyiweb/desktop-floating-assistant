using System;
using System.Drawing;

namespace ClashTunWidget
{
	internal sealed class ThemePalette
	{
		public string Id;

		public string DisplayName;

		public bool IsLight;

		public Color CardTop;

		public Color CardBottom;

		public Color CardBorder;

		public Color CardBorderHover;

		public Color Accent;

		public Color AccentBright;

		public Color TextPrimary;

		public Color TextSecondary;

		public Color TextMuted;

		public Color Divider;

		public Color TrackOff;

		public Color TrackOffHover;

		public Color UploadColor;

		public Color DownloadColor;

		public Color CpuColor;

		public Color GpuColor;

		public static readonly ThemePalette[] All = new ThemePalette[6]
		{
			new ThemePalette
			{
				Id = "aurora",
				DisplayName = "午夜极光（默认）",
				IsLight = false,
				CardTop = Color.FromArgb(20, 29, 58),
				CardBottom = Color.FromArgb(12, 18, 38),
				CardBorder = Color.FromArgb(58, 99, 102, 241),
				CardBorderHover = Color.FromArgb(110, 56, 189, 248),
				Accent = Color.FromArgb(99, 102, 241),
				AccentBright = Color.FromArgb(56, 189, 248),
				TextPrimary = Color.FromArgb(238, 242, 255),
				TextSecondary = Color.FromArgb(224, 231, 255),
				TextMuted = Color.FromArgb(148, 163, 204),
				Divider = Color.FromArgb(38, 129, 140, 248),
				TrackOff = Color.FromArgb(51, 65, 105),
				TrackOffHover = Color.FromArgb(71, 88, 136),
				UploadColor = Color.FromArgb(244, 114, 182),
				DownloadColor = Color.FromArgb(56, 189, 248),
				CpuColor = Color.FromArgb(45, 212, 191),
				GpuColor = Color.FromArgb(192, 132, 252)
			},
			new ThemePalette
			{
				Id = "dark",
				DisplayName = "深色玻璃",
				IsLight = false,
				CardTop = Color.FromArgb(28, 33, 44),
				CardBottom = Color.FromArgb(17, 21, 29),
				CardBorder = Color.FromArgb(38, 255, 255, 255),
				CardBorderHover = Color.FromArgb(58, 255, 255, 255),
				Accent = Color.FromArgb(22, 119, 255),
				AccentBright = Color.FromArgb(56, 189, 248),
				TextPrimary = Color.FromArgb(241, 245, 249),
				TextSecondary = Color.FromArgb(226, 232, 240),
				TextMuted = Color.FromArgb(148, 163, 184),
				Divider = Color.FromArgb(30, 255, 255, 255),
				TrackOff = Color.FromArgb(68, 79, 97),
				TrackOffHover = Color.FromArgb(88, 101, 122),
				UploadColor = Color.FromArgb(251, 146, 60),
				DownloadColor = Color.FromArgb(56, 189, 248),
				CpuColor = Color.FromArgb(52, 211, 153),
				GpuColor = Color.FromArgb(167, 139, 250)
			},
			new ThemePalette
			{
				Id = "light",
				DisplayName = "浅色玻璃",
				IsLight = true,
				CardTop = Color.FromArgb(255, 255, 255),
				CardBottom = Color.FromArgb(241, 245, 250),
				CardBorder = Color.FromArgb(30, 15, 23, 42),
				CardBorderHover = Color.FromArgb(48, 15, 23, 42),
				Accent = Color.FromArgb(22, 119, 255),
				AccentBright = Color.FromArgb(37, 99, 235),
				TextPrimary = Color.FromArgb(15, 23, 42),
				TextSecondary = Color.FromArgb(30, 41, 59),
				TextMuted = Color.FromArgb(100, 116, 139),
				Divider = Color.FromArgb(24, 15, 23, 42),
				TrackOff = Color.FromArgb(203, 213, 225),
				TrackOffHover = Color.FromArgb(176, 190, 208),
				UploadColor = Color.FromArgb(234, 88, 12),
				DownloadColor = Color.FromArgb(2, 132, 199),
				CpuColor = Color.FromArgb(5, 150, 105),
				GpuColor = Color.FromArgb(124, 58, 237)
			},
			new ThemePalette
			{
				Id = "cyber",
				DisplayName = "赛博霓虹",
				IsLight = false,
				CardTop = Color.FromArgb(30, 16, 44),
				CardBottom = Color.FromArgb(16, 9, 26),
				CardBorder = Color.FromArgb(70, 236, 72, 153),
				CardBorderHover = Color.FromArgb(130, 34, 211, 238),
				Accent = Color.FromArgb(236, 72, 153),
				AccentBright = Color.FromArgb(34, 211, 238),
				TextPrimary = Color.FromArgb(250, 245, 255),
				TextSecondary = Color.FromArgb(233, 213, 255),
				TextMuted = Color.FromArgb(168, 139, 194),
				Divider = Color.FromArgb(42, 236, 72, 153),
				TrackOff = Color.FromArgb(76, 45, 99),
				TrackOffHover = Color.FromArgb(100, 58, 128),
				UploadColor = Color.FromArgb(244, 114, 182),
				DownloadColor = Color.FromArgb(34, 211, 238),
				CpuColor = Color.FromArgb(52, 211, 153),
				GpuColor = Color.FromArgb(244, 114, 182)
			},
			new ThemePalette
			{
				Id = "forest",
				DisplayName = "森林抹茶",
				IsLight = false,
				CardTop = Color.FromArgb(18, 39, 32),
				CardBottom = Color.FromArgb(11, 25, 21),
				CardBorder = Color.FromArgb(55, 52, 211, 153),
				CardBorderHover = Color.FromArgb(105, 52, 211, 153),
				Accent = Color.FromArgb(16, 185, 129),
				AccentBright = Color.FromArgb(52, 211, 153),
				TextPrimary = Color.FromArgb(236, 253, 245),
				TextSecondary = Color.FromArgb(209, 250, 229),
				TextMuted = Color.FromArgb(134, 182, 165),
				Divider = Color.FromArgb(38, 52, 211, 153),
				TrackOff = Color.FromArgb(45, 79, 68),
				TrackOffHover = Color.FromArgb(60, 102, 88),
				UploadColor = Color.FromArgb(251, 191, 36),
				DownloadColor = Color.FromArgb(52, 211, 153),
				CpuColor = Color.FromArgb(110, 231, 183),
				GpuColor = Color.FromArgb(251, 191, 36)
			},
			new ThemePalette
			{
				Id = "cream",
				DisplayName = "暖阳奶茶",
				IsLight = true,
				CardTop = Color.FromArgb(255, 251, 244),
				CardBottom = Color.FromArgb(245, 235, 220),
				CardBorder = Color.FromArgb(42, 146, 64, 14),
				CardBorderHover = Color.FromArgb(80, 180, 83, 9),
				Accent = Color.FromArgb(217, 119, 6),
				AccentBright = Color.FromArgb(234, 88, 12),
				TextPrimary = Color.FromArgb(41, 37, 36),
				TextSecondary = Color.FromArgb(68, 64, 60),
				TextMuted = Color.FromArgb(120, 113, 108),
				Divider = Color.FromArgb(30, 120, 53, 15),
				TrackOff = Color.FromArgb(214, 200, 182),
				TrackOffHover = Color.FromArgb(196, 178, 156),
				UploadColor = Color.FromArgb(234, 88, 12),
				DownloadColor = Color.FromArgb(13, 148, 136),
				CpuColor = Color.FromArgb(21, 128, 61),
				GpuColor = Color.FromArgb(180, 83, 9)
			}
		};

		public static ThemePalette Get(string id)
		{
			if (!string.IsNullOrEmpty(id))
			{
				ThemePalette[] all = All;
				foreach (ThemePalette themePalette in all)
				{
					if (string.Equals(themePalette.Id, id, StringComparison.OrdinalIgnoreCase))
					{
						return themePalette;
					}
				}
			}
			return All[0];
		}
	}
}
