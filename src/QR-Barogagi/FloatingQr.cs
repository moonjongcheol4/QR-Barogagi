using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QrBarogagi
{
    /// <summary>
    /// 저장하지 않고 화면에 바로 띄우는 QR 창. 테두리 없이 늘 맨 위에 떠 있다.
    /// 끌면 옮겨지고, 마우스 휠로 크기를 바꾸고, 더블클릭(또는 Esc)하면 사라진다.
    /// </summary>
    public class FloatingQr : Form
    {
        private const int SourceSize = 1024;   // 크게 키워도 선명하도록 원본은 늘 크게 만들어 둔다
        private const int MinWidth = 120;
        private const double Step = 1.12;      // 휠 한 칸에 바뀌는 비율

        private static readonly List<FloatingQr> Opened = new List<FloatingQr>();

        /// <summary>떠 있는 QR 하나 (except는 빼고). 없으면 null.</summary>
        public static FloatingQr AnyOpen(object except)
        {
            return Opened.Find(f => !ReferenceEquals(f, except));
        }

        private readonly Bitmap _image;
        private readonly string _key;
        private readonly ContextMenuStrip _menu;
        private ToolStripItem _closeAllItem;
        private int _firstWidth;
        private bool _dragging;
        private Point _dragStart, _formStart;

        /// <summary>QR을 띄운다. 같은 QR이 이미 떠 있으면 새로 만들지 않고 그것을 앞으로 가져온다.</summary>
        /// <param name="width">처음 보여 줄 너비(px). 화면보다 크면 화면에 맞게 줄인다.</param>
        /// <param name="screen">띄울 모니터</param>
        public static FloatingQr Popup(string content, string caption, int width, Screen screen)
        {
            var key = content + "\n\n" + (caption ?? string.Empty).Trim();
            foreach (var f in Opened)
            {
                if (f._key != key) continue;
                f._firstWidth = width;
                f.SetWidth(width);
                f.Activate();
                return f;
            }

            var made = QrMaker.Render(content, SourceSize, caption);
            if (made.Image == null) return null;
            var form = new FloatingQr(made.Image, key, width, screen);
            Opened.Add(form);
            form.Show();
            form.Activate();
            return form;
        }

        private FloatingQr(Bitmap image, string key, int width, Screen screen)
        {
            _image = image;
            _key = key;
            _firstWidth = width;

            Text = "띄운 QR";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.White;
            Cursor = Cursors.SizeAll;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            // 화면 가운데. 여러 개면 겹쳐서 안 보이지 않게 조금씩 비껴 놓는다.
            var area = screen.WorkingArea;
            var size = FitSize(width, area);
            int shift = (Opened.Count % 6) * 36;
            Bounds = new Rectangle(
                Math.Min(area.X + (area.Width - size.Width) / 2 + shift, area.Right - size.Width),
                Math.Min(area.Y + (area.Height - size.Height) / 2 + shift, area.Bottom - size.Height),
                size.Width, size.Height);

            _menu = BuildMenu();
            ContextMenuStrip = _menu;
        }

        // 흰 문서 위에서도 구분되게 윈도우 기본 그림자를 붙인다
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        // ================= 크기 =================

        /// <summary>그림 비율을 지키면서 화면 안에 들어가는 크기</summary>
        private Size FitSize(int width, Rectangle area)
        {
            double ratio = (double)_image.Height / _image.Width;
            int max = (int)Math.Min(area.Width, area.Height / ratio);
            int w = Math.Max(Math.Min(MinWidth, max), Math.Min(width, max));
            return new Size(w, (int)Math.Round(w * ratio));
        }

        /// <summary>가운데를 그대로 둔 채 크기를 바꾼다. 화면 밖으로 밀려나지 않게 한다.</summary>
        private void SetWidth(int width)
        {
            var area = Screen.FromControl(this).WorkingArea;
            var size = FitSize(width, area);
            if (size == Size) return;
            int x = Left + (Width - size.Width) / 2;
            int y = Top + (Height - size.Height) / 2;
            x = Math.Max(area.Left, Math.Min(x, area.Right - size.Width));
            y = Math.Max(area.Top, Math.Min(y, area.Bottom - size.Height));
            Bounds = new Rectangle(x, y, size.Width, size.Height);
        }

        private void Zoom(int steps) { SetWidth((int)Math.Round(Width * Math.Pow(Step, steps))); }

        // 배율이 다른 모니터로 옮길 때 윈도우가 크기를 멋대로 바꾸지 않게 한다
        protected override void OnDpiChanged(DpiChangedEventArgs e) { e.Cancel = true; base.OnDpiChanged(e); }

        // ================= 마우스·키보드 =================

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragStart = Cursor.Position;
                _formStart = Location;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging)
            {
                var p = Cursor.Position;
                Location = new Point(_formStart.X + p.X - _dragStart.X, _formStart.Y + p.Y - _dragStart.Y);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) _dragging = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left) Close();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!_dragging && e.Delta != 0) Zoom(e.Delta > 0 ? 1 : -1);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape: Close(); return true;
                case Keys.Add: case Keys.Oemplus: Zoom(1); return true;
                case Keys.Subtract: case Keys.OemMinus: Zoom(-1); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>오른쪽 클릭 메뉴. 휠이 없는 전자칠판에서는 길게 눌러 여기서 크기를 바꾼다.</summary>
        private ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip { Font = Theme.InputBody, ShowImageMargin = false, Cursor = Cursors.Default };
            menu.Items.Add("더 크게", null, (s, e) => Zoom(2));
            menu.Items.Add("더 작게", null, (s, e) => Zoom(-2));
            menu.Items.Add("처음 크기로", null, (s, e) => SetWidth(_firstWidth));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("닫기", null, (s, e) => BeginInvoke((Action)Close));
            _closeAllItem = menu.Items.Add("띄운 QR 모두 닫기", null, (s, e) => BeginInvoke((Action)CloseAll));
            menu.Opening += (s, e) => _closeAllItem.Visible = Opened.Count > 1;
            return menu;
        }

        public static void CloseAll()
        {
            foreach (var f in Opened.ToArray()) f.Close();
        }

        // ================= 그리기·정리 =================

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(_image, new Rectangle(0, 0, Width, Height));
            using (var pen = new Pen(Theme.AccentBorder))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Opened.Remove(this);
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_menu != null) _menu.Dispose();
                if (_image != null) _image.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
