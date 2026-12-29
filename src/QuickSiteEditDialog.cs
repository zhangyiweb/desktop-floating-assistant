using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class QuickSiteEditDialog : Form
	{
		private readonly float _dpi;

		private readonly bool _isEdit;

		private readonly TextBox _tbUrl;

		private readonly TextBox _tbName;

		private readonly TextBox _tbNewGroup;

		private readonly System.Windows.Forms.Timer _autoFetchDebounce;

		private readonly List<string> _groups;

		private string _selectedGroup;

		private bool _addingGroup;

		private Bitmap _previewIcon;

		private bool _iconChanged;

		private bool _userEditedName;

		private bool _userPickedCustomIcon;

		private bool _fetching;

		private int _fetchSeq;

		private string _fetchStatus = "输入网址后自动获取网站名称和图标";

		private Color _fetchStatusColor = Color.FromArgb(148, 163, 184);

		private Rectangle _closeRect;

		private Rectangle _iconBoxRect;

		private Rectangle _btnAutoFetchRect;

		private Rectangle _btnPickIconRect;

		private Rectangle _urlBoxRect;

		private Rectangle _nameBoxRect;

		private Rectangle _groupAreaRect;

		private Rectangle _newGroupBoxRect;

		private Rectangle _btnNewGroupOkRect;

		private Rectangle _btnNewGroupCancelRect;

		private Rectangle _chipDefaultRect;

		private Rectangle _chipAddGroupRect;

		private readonly List<Rectangle> _chipGroupRects = new List<Rectangle>();

		private Rectangle _btnSaveRect;

		private Rectangle _btnCancelRect;

		private Rectangle _btnDeleteRect;

		private int _hoverId;

		private TextBox _focusedBox;

		private bool _dragging;

		private Point _dragStartScreen;

		private Point _dragStartLoc;

		public string SiteUrl
		{
			get
			{
				return QuickSitesController.NormalizeUrl(_tbUrl.Text);
			}
		}

		public string SiteName
		{
			get
			{
				string text = (_tbName.Text ?? "").Trim();
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
				return QuickSitesController.ExtractHostLabel(_tbUrl.Text);
			}
		}

		public string SelectedGroup
		{
			get
			{
				return _selectedGroup ?? "";
			}
		}

		public Bitmap ResultIcon
		{
			get
			{
				return _previewIcon;
			}
		}

		public bool IconChanged
		{
			get
			{
				return _iconChanged;
			}
		}

		public QuickSiteEditDialog(QuickSiteItem editing, string defaultGroup)
		{
			_isEdit = editing != null;
			_groups = QuickSitesController.GetGroupsSnapshot();
			_selectedGroup = QuickSitesController.CleanGroupName((editing != null) ? editing.Group : defaultGroup);
			if (!string.IsNullOrEmpty(_selectedGroup) && !_groups.Contains(_selectedGroup))
			{
				_groups.Add(_selectedGroup);
			}
			float dpi = 1f;
			try
			{
				using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
				{
					dpi = Math.Max(1f, graphics.DpiX / 96f);
				}
			}
			catch
			{
				dpi = 1f;
			}
			_dpi = dpi;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.CenterScreen;
			base.Size = new Size(S(444f), S(408f));
			base.TopMost = true;
			base.ShowInTaskbar = false;
			DoubleBuffered = true;
			base.KeyPreview = true;
			BackColor = Color.FromArgb(15, 22, 38);
			if (editing != null)
			{
				if (editing.CachedIcon != null)
				{
					_previewIcon = (Bitmap)editing.CachedIcon.Clone();
				}
				_userEditedName = !string.IsNullOrEmpty(editing.Name);
				_fetchStatus = "可修改网址/名称/分组，或重新自动获取 / 自选图标";
			}
			ComputeLayout();
			_tbUrl = CreateDarkTextBox(_urlBoxRect, 260);
			_tbName = CreateDarkTextBox(_nameBoxRect, 32);
			_tbNewGroup = CreateDarkTextBox(_newGroupBoxRect, 12);
			_tbNewGroup.Visible = false;
			if (editing != null)
			{
				_tbUrl.Text = editing.Url ?? "";
				_tbName.Text = editing.Name ?? "";
			}
			_autoFetchDebounce = new System.Windows.Forms.Timer();
			_autoFetchDebounce.Interval = 700;
			_autoFetchDebounce.Tick += delegate
			{
				_autoFetchDebounce.Stop();
				string raw = (_tbUrl.Text ?? "").Trim();
				if (LooksLikeDomain(raw))
				{
					TriggerAutoFetch(false);
				}
			};
			_tbUrl.TextChanged += delegate
			{
				_autoFetchDebounce.Stop();
				if (LooksLikeDomain((_tbUrl.Text ?? "").Trim()))
				{
					_autoFetchDebounce.Start();
				}
			};
			_tbUrl.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Return)
				{
					e.SuppressKeyPress = true;
					TriggerAutoFetch(true);
				}
			};
			_tbName.KeyPress += delegate
			{
				_userEditedName = true;
			};
			_tbName.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Return)
				{
					e.SuppressKeyPress = true;
					TrySaveAndClose();
				}
			};
			_tbNewGroup.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Return)
				{
					e.SuppressKeyPress = true;
					CommitNewGroup();
				}
				else if (e.KeyCode == Keys.Escape)
				{
					e.SuppressKeyPress = true;
					CancelNewGroup();
				}
			};
			base.Controls.Add(_tbUrl);
			base.Controls.Add(_tbName);
			base.Controls.Add(_tbNewGroup);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, base.Width, base.Height), 16f * _dpi))
			{
				base.Region = new Region(path);
			}
		}

		private int S(float v)
		{
			return (int)Math.Round(v * _dpi);
		}

		private static bool LooksLikeDomain(string raw)
		{
			if (string.IsNullOrEmpty(raw) || raw.Length < 4 || raw.IndexOf(' ') >= 0)
			{
				return false;
			}
			int num = raw.IndexOf('.');
			if (num > 0)
			{
				return num < raw.Length - 2;
			}
			return false;
		}

		private void ComputeLayout()
		{
			int num = S(20f);
			int num2 = base.Width - num * 2;
			int num3 = S(28f);
			_closeRect = new Rectangle(base.Width - num - num3, S(12f), num3, num3);
			int num4 = S(50f);
			int num5 = S(52f);
			_iconBoxRect = new Rectangle(num, num4, num5, num5);
			int num6 = num4 + S(26f);
			int num7 = S(26f);
			_btnAutoFetchRect = new Rectangle(_iconBoxRect.Right + S(14f), num6, S(86f), num7);
			_btnPickIconRect = new Rectangle(_btnAutoFetchRect.Right + S(8f), num6, S(86f), num7);
			int num8 = num4 + num5 + S(30f);
			_urlBoxRect = new Rectangle(num, num8, num2, S(34f));
			int num9 = _urlBoxRect.Bottom + S(30f);
			_nameBoxRect = new Rectangle(num, num9, num2, S(34f));
			int num10 = _nameBoxRect.Bottom + S(30f);
			_groupAreaRect = new Rectangle(num, num10, num2, S(64f));
			int num11 = S(56f);
			int num12 = S(6f);
			_newGroupBoxRect = new Rectangle(num, num10 + S(4f), num2 - num11 * 2 - num12 * 2, S(32f));
			_btnNewGroupOkRect = new Rectangle(_newGroupBoxRect.Right + num12, num10 + S(4f), num11, S(32f));
			_btnNewGroupCancelRect = new Rectangle(_btnNewGroupOkRect.Right + num12, num10 + S(4f), num11, S(32f));
			int num13 = base.Height - num - S(36f);
			int num14 = S(36f);
			int num15 = S(78f);
			int num16 = S(104f);
			_btnCancelRect = new Rectangle(base.Width - num - num15, num13, num15, num14);
			_btnSaveRect = new Rectangle(_btnCancelRect.Left - S(10f) - num16, num13, num16, num14);
			_btnDeleteRect = (_isEdit ? new Rectangle(num, num13, S(72f), num14) : Rectangle.Empty);
		}

		private TextBox CreateDarkTextBox(Rectangle container, int maxLen)
		{
			TextBox tb = new TextBox();
			tb.BorderStyle = BorderStyle.None;
			tb.BackColor = Color.FromArgb(24, 33, 52);
			tb.ForeColor = Color.FromArgb(241, 245, 249);
			tb.Font = new Font("Microsoft YaHei UI", 12.8f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel);
			tb.MaxLength = maxLen;
			int num = S(10f);
			int preferredHeight = tb.PreferredHeight;
			int num2 = Math.Max(2, (container.Height - preferredHeight) / 2);
			tb.Bounds = new Rectangle(container.Left + num, container.Top + num2, Math.Max(40, container.Width - num * 2), preferredHeight);
			tb.Enter += delegate
			{
				_focusedBox = tb;
				Invalidate();
			};
			tb.Leave += delegate
			{
				if (_focusedBox == tb)
				{
					_focusedBox = null;
				}
				Invalidate();
			};
			return tb;
		}

		private void BeginAddGroup()
		{
			_addingGroup = true;
			_tbNewGroup.Text = "";
			_tbNewGroup.Visible = true;
			_tbNewGroup.Focus();
			Invalidate();
		}

		private void CommitNewGroup()
		{
			string text = QuickSitesController.CleanGroupName(_tbNewGroup.Text);
			if (string.IsNullOrEmpty(text))
			{
				_fetchStatus = "请输入有效的分组名称（不能为“全部”或空）";
				_fetchStatusColor = Color.FromArgb(245, 158, 11);
				Invalidate();
				return;
			}
			QuickSitesController.AddGroupIfMissing(text);
			if (!_groups.Contains(text))
			{
				_groups.Add(text);
			}
			_selectedGroup = text;
			_addingGroup = false;
			_tbNewGroup.Visible = false;
			_fetchStatus = "✓ 已创建并选中分组「" + text + "」";
			_fetchStatusColor = Color.FromArgb(74, 222, 128);
			Invalidate();
		}

		private void CancelNewGroup()
		{
			_addingGroup = false;
			_tbNewGroup.Visible = false;
			Invalidate();
		}

		private void TriggerAutoFetch(bool forceOverwrite)
		{
			string raw = (_tbUrl.Text ?? "").Trim();
			if (string.IsNullOrEmpty(raw))
			{
				_fetchStatus = "请先输入网站地址";
				_fetchStatusColor = Color.FromArgb(245, 158, 11);
				Invalidate();
				return;
			}
			int seq = ++_fetchSeq;
			_fetching = true;
			_fetchStatus = "正在获取网站名称与图标...";
			_fetchStatusColor = Color.FromArgb(56, 189, 248);
			Invalidate();
			Thread thread = new Thread((ThreadStart)delegate
			{
				string title;
				Bitmap icon;
				QuickSitesController.FetchWebsiteMetadata(raw, out title, out icon);
				if (base.IsDisposed || !base.IsHandleCreated)
				{
					if (icon != null)
					{
						icon.Dispose();
					}
					return;
				}
				try
				{
					BeginInvoke((MethodInvoker)delegate
					{
						if (base.IsDisposed || seq != _fetchSeq)
						{
							if (icon != null)
							{
								icon.Dispose();
							}
						}
						else
						{
							_fetching = false;
							bool flag = false;
							if (!string.IsNullOrEmpty(title) && (forceOverwrite || !_userEditedName || string.IsNullOrWhiteSpace(_tbName.Text)))
							{
								_tbName.Text = title;
								flag = true;
							}
							if (icon != null && (forceOverwrite || !_userPickedCustomIcon || _previewIcon == null))
							{
								try
								{
									if (_previewIcon != null)
									{
										_previewIcon.Dispose();
									}
								}
								catch
								{
								}
								_previewIcon = icon;
								_iconChanged = true;
								flag = true;
							}
							else if (icon != null)
							{
								icon.Dispose();
							}
							if (flag)
							{
								_fetchStatus = "✓ 已自动获取名称与图标（可手动修改）";
								_fetchStatusColor = Color.FromArgb(74, 222, 128);
							}
							else
							{
								_fetchStatus = "未获取到图标，已使用默认首字徽标（可自选图标）";
								_fetchStatusColor = Color.FromArgb(245, 158, 11);
							}
							Invalidate();
						}
					});
				}
				catch
				{
					if (icon != null)
					{
						icon.Dispose();
					}
				}
			});
			thread.IsBackground = true;
			thread.Start();
		}

		private void PickCustomIcon()
		{
			using (OpenFileDialog openFileDialog = new OpenFileDialog())
			{
				openFileDialog.Title = "选择自定义网站图标";
				openFileDialog.Filter = "图片或图标 (*.png;*.ico;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.ico;*.jpg;*.jpeg;*.bmp;*.gif";
				if (openFileDialog.ShowDialog(this) != DialogResult.OK)
				{
					return;
				}
				try
				{
					Bitmap bitmap = QuickSitesController.DecodeIconBytes(File.ReadAllBytes(openFileDialog.FileName));
					if (bitmap != null)
					{
						try
						{
							if (_previewIcon != null)
							{
								_previewIcon.Dispose();
							}
						}
						catch
						{
						}
						_previewIcon = bitmap;
						_iconChanged = true;
						_userPickedCustomIcon = true;
						_fetchStatus = "✓ 已应用自定义图标";
						_fetchStatusColor = Color.FromArgb(74, 222, 128);
						Invalidate();
					}
					else
					{
						DesktopTools.ShowToast("无法解析所选图标文件", Color.FromArgb(239, 68, 68));
					}
				}
				catch
				{
					DesktopTools.ShowToast("读取图标文件失败", Color.FromArgb(239, 68, 68));
				}
			}
		}

		private void TrySaveAndClose()
		{
			if (_addingGroup && !string.IsNullOrWhiteSpace(_tbNewGroup.Text))
			{
				CommitNewGroup();
			}
			string value = (_tbUrl.Text ?? "").Trim();
			if (string.IsNullOrEmpty(value))
			{
				_fetchStatus = "请输入网站地址";
				_fetchStatusColor = Color.FromArgb(239, 68, 68);
				_tbUrl.Focus();
				Invalidate();
			}
			else
			{
				base.DialogResult = DialogResult.OK;
				Close();
			}
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			_tbUrl.Focus();
			_tbUrl.SelectionStart = _tbUrl.Text.Length;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			using (LinearGradientBrush brush = new LinearGradientBrush(base.ClientRectangle, Color.FromArgb(20, 28, 48), Color.FromArgb(12, 18, 32), LinearGradientMode.Vertical))
			{
				graphics.FillRectangle(brush, base.ClientRectangle);
			}
			int num = S(20f);
			using (Font font = new Font("Microsoft YaHei UI", 15f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				using (Font font3 = new Font("Microsoft YaHei UI", 11.5f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using (Font font2 = new Font("Microsoft YaHei UI", 11f * _dpi, FontStyle.Regular, GraphicsUnit.Pixel))
					{
						using (Font font4 = new Font("Microsoft YaHei UI", 11f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
						{
							using (Font font5 = new Font("Microsoft YaHei UI", 11.5f * _dpi, FontStyle.Bold, GraphicsUnit.Pixel))
							{
								using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(241, 245, 249)))
								{
									using (SolidBrush brush6 = new SolidBrush(Color.FromArgb(148, 163, 184)))
									{
										using (StringFormat stringFormat = new StringFormat())
										{
											using (StringFormat stringFormat2 = new StringFormat())
											{
												stringFormat.Alignment = StringAlignment.Center;
												stringFormat.LineAlignment = StringAlignment.Center;
												stringFormat2.LineAlignment = StringAlignment.Center;
												stringFormat2.FormatFlags = StringFormatFlags.NoWrap;
												stringFormat2.Trimming = StringTrimming.EllipsisCharacter;
												graphics.DrawString(_isEdit ? "编辑常用网站" : "添加常用网站", font, brush2, num, S(14f));
												using (GraphicsPath path = DesktopTools.CreateRoundedRect(_closeRect, (float)_closeRect.Width * 0.5f))
												{
													using (SolidBrush brush3 = new SolidBrush((_hoverId == 1) ? Color.FromArgb(239, 68, 68) : Color.FromArgb(30, 41, 64)))
													{
														graphics.FillPath(brush3, path);
													}
												}
												float num2 = (float)_closeRect.Left + (float)_closeRect.Width * 0.5f;
												float num3 = (float)_closeRect.Top + (float)_closeRect.Height * 0.5f;
												float num4 = 4.2f * _dpi;
												using (Pen pen = new Pen((_hoverId == 1) ? Color.White : Color.FromArgb(148, 163, 184), Math.Max(1.5f, 1.7f * _dpi)))
												{
													pen.StartCap = LineCap.Round;
													pen.EndCap = LineCap.Round;
													graphics.DrawLine(pen, num2 - num4, num3 - num4, num2 + num4, num3 + num4);
													graphics.DrawLine(pen, num2 + num4, num3 - num4, num2 - num4, num3 + num4);
												}
												using (GraphicsPath path2 = DesktopTools.CreateRoundedRect(_iconBoxRect, 12f * _dpi))
												{
													using (SolidBrush brush4 = new SolidBrush(Color.FromArgb(24, 34, 56)))
													{
														using (Pen pen2 = new Pen(Color.FromArgb(58, 76, 112), 1.2f))
														{
															graphics.FillPath(brush4, path2);
															graphics.DrawPath(pen2, path2);
														}
													}
												}
												RectangleF rectangleF = RectangleF.Inflate(_iconBoxRect, -S(6f), -S(6f));
												if (_previewIcon != null)
												{
													GraphicsState gstate = graphics.Save();
													using (GraphicsPath clip = DesktopTools.CreateRoundedRect(rectangleF, 8f * _dpi))
													{
														graphics.SetClip(clip);
														graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
														graphics.DrawImage(_previewIcon, rectangleF);
													}
													graphics.Restore(gstate);
												}
												else
												{
													QuickSitesController.DrawMonogramBadge(graphics, rectangleF, _tbName.Text, _tbUrl.Text, _dpi);
												}
												using (SolidBrush brush5 = new SolidBrush(_fetchStatusColor))
												{
													graphics.DrawString(_fetchStatus, font2, brush5, new RectangleF(_iconBoxRect.Right + S(14f), _iconBoxRect.Top + S(2f), base.Width - _iconBoxRect.Right - num - S(14f), S(20f)), stringFormat2);
												}
												DrawSmallBtn(graphics, _btnAutoFetchRect, _fetching ? "获取中..." : "自动获取", _hoverId == 2, true, font2);
												DrawSmallBtn(graphics, _btnPickIconRect, "选择图标", _hoverId == 3, false, font2);
												graphics.DrawString("网站地址（如 bilibili.com 或 https://...）", font3, brush6, num, _urlBoxRect.Top - S(20f));
												DrawInputPill(graphics, _urlBoxRect, _focusedBox == _tbUrl);
												graphics.DrawString("显示名称（可自由修改）", font3, brush6, num, _nameBoxRect.Top - S(20f));
												DrawInputPill(graphics, _nameBoxRect, _focusedBox == _tbName);
												graphics.DrawString(_addingGroup ? "新建分组名称（回车确认）" : "所属分组（书签文件夹）", font3, brush6, num, _groupAreaRect.Top - S(20f));
												_chipGroupRects.Clear();
												_chipDefaultRect = Rectangle.Empty;
												_chipAddGroupRect = Rectangle.Empty;
												if (_addingGroup)
												{
													DrawInputPill(graphics, _newGroupBoxRect, _focusedBox == _tbNewGroup);
													DrawSmallBtn(graphics, _btnNewGroupOkRect, "确定", _hoverId == 9, true, font2);
													DrawSmallBtn(graphics, _btnNewGroupCancelRect, "取消", _hoverId == 10, false, font2);
												}
												else
												{
													int num5 = S(26f);
													int num6 = S(6f);
													int left = _groupAreaRect.Left;
													int num7 = _groupAreaRect.Top + S(2f);
													int right = _groupAreaRect.Right;
													int num8 = 1;
													int num9 = S(58f);
													_chipDefaultRect = new Rectangle(left, num7, num9, num5);
													DrawGroupChip(graphics, _chipDefaultRect, "不分组", false, string.IsNullOrEmpty(_selectedGroup), _hoverId == 7, font4);
													left = _chipDefaultRect.Right + num6;
													for (int i = 0; i < _groups.Count && i < 16; i++)
													{
														string b = _groups[i];
														int num10 = Math.Min(S(130f), (int)Math.Ceiling(graphics.MeasureString(b, font4).Width) + S(26f));
														if (left + num10 > right && left > _groupAreaRect.Left)
														{
															if (num8 >= 2)
															{
																break;
															}
															num8++;
															left = _groupAreaRect.Left;
															num7 += num5 + num6;
														}
														Rectangle rectangle = new Rectangle(left, num7, num10, num5);
														_chipGroupRects.Add(rectangle);
														bool selected = string.Equals(_selectedGroup, b, StringComparison.OrdinalIgnoreCase);
														DrawGroupChip(graphics, rectangle, b, true, selected, _hoverId == 100 + i, font4);
														left = rectangle.Right + num6;
													}
													int num11 = S(80f);
													if (left + num11 > right && num8 < 2)
													{
														left = _groupAreaRect.Left;
														num7 += num5 + num6;
													}
													_chipAddGroupRect = new Rectangle(left, num7, num11, num5);
													using (GraphicsPath path3 = DesktopTools.CreateRoundedRect(_chipAddGroupRect, 7f * _dpi))
													{
														using (SolidBrush brush7 = new SolidBrush((_hoverId == 8) ? Color.FromArgb(48, 56, 189, 248) : Color.FromArgb(20, 56, 189, 248)))
														{
															using (Pen pen3 = new Pen(Color.FromArgb(120, 56, 189, 248), 1f))
															{
																using (SolidBrush brush8 = new SolidBrush(Color.FromArgb(125, 211, 252)))
																{
																	pen3.DashStyle = DashStyle.Dash;
																	graphics.FillPath(brush7, path3);
																	graphics.DrawPath(pen3, path3);
																	graphics.DrawString("+ 新建分组", font2, brush8, _chipAddGroupRect, stringFormat);
																}
															}
														}
													}
												}
												if (!_btnDeleteRect.IsEmpty)
												{
													using (GraphicsPath path4 = DesktopTools.CreateRoundedRect(_btnDeleteRect, 9f * _dpi))
													{
														using (SolidBrush brush9 = new SolidBrush((_hoverId == 6) ? Color.FromArgb(220, 38, 38) : Color.FromArgb(40, 239, 68, 68)))
														{
															using (Pen pen4 = new Pen(Color.FromArgb(130, 239, 68, 68), 1f))
															{
																using (SolidBrush brush10 = new SolidBrush((_hoverId == 6) ? Color.White : Color.FromArgb(248, 113, 113)))
																{
																	graphics.FillPath(brush9, path4);
																	graphics.DrawPath(pen4, path4);
																	graphics.DrawString("删除", font5, brush10, _btnDeleteRect, stringFormat);
																}
															}
														}
													}
												}
												using (GraphicsPath path5 = DesktopTools.CreateRoundedRect(_btnSaveRect, 9f * _dpi))
												{
													using (LinearGradientBrush brush11 = new LinearGradientBrush(_btnSaveRect, (_hoverId == 4) ? Color.FromArgb(72, 198, 252) : Color.FromArgb(14, 165, 233), (_hoverId == 4) ? Color.FromArgb(129, 140, 248) : Color.FromArgb(99, 102, 241), LinearGradientMode.Horizontal))
													{
														graphics.FillPath(brush11, path5);
														graphics.DrawString("保存网站", font5, Brushes.White, _btnSaveRect, stringFormat);
													}
												}
												using (GraphicsPath path6 = DesktopTools.CreateRoundedRect(_btnCancelRect, 9f * _dpi))
												{
													using (SolidBrush brush12 = new SolidBrush((_hoverId == 5) ? Color.FromArgb(46, 61, 89) : Color.FromArgb(28, 38, 58)))
													{
														using (Pen pen5 = new Pen(Color.FromArgb(58, 74, 106), 1f))
														{
															using (SolidBrush brush13 = new SolidBrush(Color.FromArgb(203, 213, 225)))
															{
																graphics.FillPath(brush12, path6);
																graphics.DrawPath(pen5, path6);
																graphics.DrawString("取消", font5, brush13, _btnCancelRect, stringFormat);
															}
														}
													}
												}
											}
										}
									}
								}
							}
						}
					}
				}
			}
			using (GraphicsPath path7 = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f), 15.5f * _dpi))
			{
				using (Pen pen6 = new Pen(Color.FromArgb(58, 76, 112), 1.2f))
				{
					graphics.DrawPath(pen6, path7);
				}
			}
		}

		private void DrawGroupChip(Graphics g, Rectangle r, string text, bool withFolder, bool selected, bool hovered, Font f)
		{
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(r, 7f * _dpi))
			{
				using (SolidBrush brush = new SolidBrush(selected ? Color.FromArgb(62, 16, 185, 129) : (hovered ? Color.FromArgb(42, 56, 84) : Color.FromArgb(26, 36, 56))))
				{
					using (Pen pen = new Pen(selected ? Color.FromArgb(52, 211, 153) : (hovered ? Color.FromArgb(99, 120, 160) : Color.FromArgb(50, 66, 98)), 1f))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
			float num = r.Left + S(4f);
			if (withFolder)
			{
				QuickSitesController.DrawMiniFolderIcon(g, r.Left + S(7f), (float)r.Top + (float)(r.Height - S(9f)) * 0.5f, S(10.5f), S(9f), selected ? Color.FromArgb(52, 211, 153) : Color.FromArgb(245, 180, 62));
				num = r.Left + S(20f);
			}
			using (SolidBrush brush2 = new SolidBrush(selected ? Color.FromArgb(110, 231, 183) : Color.FromArgb(215, 224, 240)))
			{
				using (StringFormat stringFormat = new StringFormat())
				{
					stringFormat.Alignment = ((!withFolder) ? StringAlignment.Center : StringAlignment.Near);
					stringFormat.LineAlignment = StringAlignment.Center;
					stringFormat.FormatFlags = StringFormatFlags.NoWrap;
					stringFormat.Trimming = StringTrimming.EllipsisCharacter;
					g.DrawString(text, f, brush2, new RectangleF(num, r.Top, (float)r.Right - num - (float)S(4f), r.Height), stringFormat);
				}
			}
		}

		private void DrawSmallBtn(Graphics g, Rectangle r, string text, bool hovered, bool accentTint, Font f)
		{
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(r, 7f * _dpi))
			{
				using (SolidBrush brush = new SolidBrush((!accentTint) ? (hovered ? Color.FromArgb(46, 61, 90) : Color.FromArgb(28, 39, 60)) : (hovered ? Color.FromArgb(72, 56, 189, 248) : Color.FromArgb(42, 56, 189, 248))))
				{
					using (Pen pen = new Pen(accentTint ? Color.FromArgb(130, 56, 189, 248) : Color.FromArgb(60, 78, 112), 1f))
					{
						using (SolidBrush brush2 = new SolidBrush(accentTint ? Color.FromArgb(125, 211, 252) : Color.FromArgb(215, 224, 240)))
						{
							using (StringFormat stringFormat = new StringFormat())
							{
								stringFormat.Alignment = StringAlignment.Center;
								stringFormat.LineAlignment = StringAlignment.Center;
								g.FillPath(brush, path);
								g.DrawPath(pen, path);
								g.DrawString(text, f, brush2, r, stringFormat);
							}
						}
					}
				}
			}
		}

		private void DrawInputPill(Graphics g, Rectangle r, bool focused)
		{
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(r, 8f * _dpi))
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(24, 33, 52)))
				{
					using (Pen pen = new Pen(focused ? Color.FromArgb(56, 189, 248) : Color.FromArgb(50, 66, 98), focused ? 1.5f : 1f))
					{
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
				}
			}
		}

		private int HitTest(Point pt)
		{
			if (_closeRect.Contains(pt))
			{
				return 1;
			}
			if (_btnAutoFetchRect.Contains(pt))
			{
				return 2;
			}
			if (_btnPickIconRect.Contains(pt))
			{
				return 3;
			}
			if (_btnSaveRect.Contains(pt))
			{
				return 4;
			}
			if (_btnCancelRect.Contains(pt))
			{
				return 5;
			}
			if (!_btnDeleteRect.IsEmpty && _btnDeleteRect.Contains(pt))
			{
				return 6;
			}
			if (_addingGroup)
			{
				if (_btnNewGroupOkRect.Contains(pt))
				{
					return 9;
				}
				if (_btnNewGroupCancelRect.Contains(pt))
				{
					return 10;
				}
			}
			else
			{
				if (!_chipDefaultRect.IsEmpty && _chipDefaultRect.Contains(pt))
				{
					return 7;
				}
				if (!_chipAddGroupRect.IsEmpty && _chipAddGroupRect.Contains(pt))
				{
					return 8;
				}
				for (int i = 0; i < _chipGroupRects.Count; i++)
				{
					if (_chipGroupRects[i].Contains(pt))
					{
						return 100 + i;
					}
				}
			}
			return 0;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			if (_urlBoxRect.Contains(e.Location))
			{
				_tbUrl.Focus();
				return;
			}
			if (_nameBoxRect.Contains(e.Location))
			{
				_tbName.Focus();
				return;
			}
			if (_addingGroup && _newGroupBoxRect.Contains(e.Location))
			{
				_tbNewGroup.Focus();
				return;
			}
			int num = HitTest(e.Location);
			if (num == 1 || num == 5)
			{
				base.DialogResult = DialogResult.Cancel;
				Close();
			}
			else if (num == 2)
			{
				TriggerAutoFetch(true);
			}
			else if (num == 3)
			{
				PickCustomIcon();
			}
			else if (num == 4)
			{
				TrySaveAndClose();
			}
			else if (num == 6)
			{
				base.DialogResult = DialogResult.Abort;
				Close();
			}
			else if (num == 7)
			{
				_selectedGroup = "";
				Invalidate();
			}
			else if (num == 8)
			{
				BeginAddGroup();
			}
			else if (num == 9)
			{
				CommitNewGroup();
			}
			else if (num == 10)
			{
				CancelNewGroup();
			}
			else if (num >= 100 && num - 100 < _groups.Count)
			{
				_selectedGroup = _groups[num - 100];
				Invalidate();
			}
			else if (e.Y < S(46f))
			{
				_dragging = true;
				_dragStartScreen = Cursor.Position;
				_dragStartLoc = base.Location;
				base.Capture = true;
			}
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (_dragging)
			{
				Point position = Cursor.Position;
				base.Location = new Point(_dragStartLoc.X + (position.X - _dragStartScreen.X), _dragStartLoc.Y + (position.Y - _dragStartScreen.Y));
				return;
			}
			if (_urlBoxRect.Contains(e.Location) || _nameBoxRect.Contains(e.Location) || (_addingGroup && _newGroupBoxRect.Contains(e.Location)))
			{
				Cursor = Cursors.IBeam;
				return;
			}
			int num = HitTest(e.Location);
			if (num != _hoverId)
			{
				_hoverId = num;
				Cursor = ((num > 0) ? Cursors.Hand : Cursors.Default);
				Invalidate();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			_dragging = false;
			base.Capture = false;
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Escape)
			{
				if (_addingGroup)
				{
					CancelNewGroup();
					return;
				}
				base.DialogResult = DialogResult.Cancel;
				Close();
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				try
				{
					if (_autoFetchDebounce != null)
					{
						_autoFetchDebounce.Stop();
						_autoFetchDebounce.Dispose();
					}
				}
				catch
				{
				}
				try
				{
					if (_previewIcon != null)
					{
						_previewIcon.Dispose();
						_previewIcon = null;
					}
				}
				catch
				{
				}
			}
			base.Dispose(disposing);
		}
	}
}
