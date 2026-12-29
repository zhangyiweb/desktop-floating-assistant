using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClashTunWidget
{
	internal sealed class InlineMessagePopup : Form
	{
		private readonly TextBox _tb;

		private readonly Action<string> _onCommit;

		private readonly Color _accent;

		private readonly float _s;

		private bool _done;

		private int _shownTick;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 128;
				return createParams;
			}
		}

		[DllImport("user32.dll")]
		private static extern bool SetForegroundWindow(IntPtr hWnd);

		public InlineMessagePopup(Rectangle screenRect, string initial, bool isLight, Color accent, float scale, Action<string> onCommit)
		{
			_accent = accent;
			_s = ((scale > 0.1f) ? scale : 1f);
			_onCommit = onCommit;
			base.FormBorderStyle = FormBorderStyle.None;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = screenRect;
			base.TopMost = true;
			base.ShowInTaskbar = false;
			BackColor = (isLight ? Color.White : Color.FromArgb(26, 35, 56));
			_tb = new TextBox();
			_tb.BorderStyle = BorderStyle.None;
			_tb.BackColor = BackColor;
			_tb.ForeColor = (isLight ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249));
			_tb.Font = new Font("Microsoft YaHei UI", 11f * _s, FontStyle.Regular, GraphicsUnit.Pixel);
			_tb.MaxLength = 16;
			_tb.Text = initial ?? "";
			int num = (int)Math.Round(7f * _s);
			int num2 = Math.Max(2, (screenRect.Height - _tb.PreferredHeight) / 2);
			_tb.Bounds = new Rectangle(num, num2, Math.Max(20, screenRect.Width - num * 2), screenRect.Height - num2);
			_tb.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Return)
				{
					e.SuppressKeyPress = true;
					Commit(true);
				}
				else if (e.KeyCode == Keys.Escape)
				{
					e.SuppressKeyPress = true;
					Commit(false);
				}
			};
			base.Controls.Add(_tb);
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0f, 0f, base.Width, base.Height), 6.5f * _s))
			{
				base.Region = new Region(path);
			}
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			_shownTick = Environment.TickCount;
			try
			{
				if (base.IsHandleCreated && !base.IsDisposed)
				{
					SetForegroundWindow(base.Handle);
				}
				Activate();
			}
			catch
			{
			}
			_tb.Focus();
			_tb.SelectAll();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			using (GraphicsPath path = DesktopTools.CreateRoundedRect(new RectangleF(0.5f, 0.5f, (float)base.Width - 1f, (float)base.Height - 1f), 6f * _s))
			{
				using (Pen pen = new Pen(_accent, 1.5f))
				{
					graphics.DrawPath(pen, path);
				}
			}
		}

		public void SafeDismiss()
		{
			Commit(false);
		}

		private void Commit(bool save)
		{
			if (_done)
			{
				return;
			}
			_done = true;
			string txt = _tb.Text;
			try
			{
				Hide();
			}
			catch
			{
			}
			if (base.IsHandleCreated && !base.IsDisposed)
			{
				BeginInvoke((MethodInvoker)delegate
				{
					try
					{
						if (!base.IsDisposed)
						{
							Close();
						}
					}
					catch
					{
					}
					try
					{
						if (save && _onCommit != null)
						{
							_onCommit(txt);
						}
					}
					catch
					{
					}
				});
				return;
			}
			try
			{
				if (!base.IsDisposed)
				{
					Close();
				}
			}
			catch
			{
			}
			if (save && _onCommit != null)
			{
				_onCommit(txt);
			}
		}

		protected override void OnDeactivate(EventArgs e)
		{
			base.OnDeactivate(e);
			if (_shownTick != 0 && Environment.TickCount - _shownTick >= 120)
			{
				Commit(true);
			}
		}
	}
}
