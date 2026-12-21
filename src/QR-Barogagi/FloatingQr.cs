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

        // ---- 부드러운 크기 바꾸기 ----
        // 휠을 굴리면 '목표 너비'만 바꾸고, 창은 1초에 60번쯤 조금씩 그 너비로 다가간다.
        // 움직이는 동안은 가볍게(빠른 방식으로) 그리고, 멈추면 한 번만 선명하게 다시 그려 둔다.
        private readonly Timer _anim = new Timer { Interval = 15 };
        private double _targetWidth;
        private double _wheelRest;          // 터치패드처럼 휠이 잘게 들어올 때 모아 두는 값
        private Bitmap _sharp;              // 지금 크기로 미리 선명하게 그려 둔 그림
        private PointF _center;             // 크기를 바꾸는 동안 지킬 가운데 (조금씩 옆으로 밀리지 않게)
        private bool Animating => _anim.Enabled;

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
            _targetWidth = Width;
            _anim.Tick += (s, e) => StepAnimation();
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

        /// <summary>가운데를 그대로 둔 채 그 너비로 부드럽게 바꾼다.</summary>
        private void SetWidth(int width)
        {
            _targetWidth = FitSize(width, Screen.FromControl(this).WorkingArea).Width;
            if (!_anim.Enabled) _center = new PointF(Left + Width / 2f, Top + Height / 2f);
            if (!SystemInformation.UIEffectsEnabled) { ApplyWidth((int)_targetWidth); Settle(); return; }   // 윈도우 '애니메이션 효과'를 끈 컴퓨터는 바로
            if (!_anim.Enabled) _anim.Start();
        }

        /// <summary>목표 너비를 한 번에 steps칸 바꾼다. 움직이는 중이면 그 목표에서 이어서 바꾼다(끊기지 않게).</summary>
        private void Zoom(double steps)
        {
            double from = Animating ? _targetWidth : Width;
            SetWidth((int)Math.Round(from * Math.Pow(Step, steps)));
        }

        private void StepAnimation()
        {
            double gap = _targetWidth - Width;
            if (Math.Abs(gap) < 1.5) { ApplyWidth((int)Math.Round(_targetWidth)); _anim.Stop(); Settle(); return; }
            ApplyWidth((int)Math.Round(Width + gap * 0.32));   // 남은 거리의 1/3씩: 처음엔 빠르고 끝에서 부드럽게 멈춘다(튕기지 않음)
        }

        /// <summary>가운데를 그대로 둔 채 창 크기를 한 번에 바꾼다. 화면 밖으로 밀려나지 않게 한다.</summary>
        private void ApplyWidth(int width)
        {
            var area = Screen.FromControl(this).WorkingArea;
            var size = FitSize(width, area);
            if (size == Size) return;
            int x = (int)Math.Round(_center.X - size.Width / 2f);
            int y = (int)Math.Round(_center.Y - size.Height / 2f);
            x = Math.Max(area.Left, Math.Min(x, area.Right - size.Width));
            y = Math.Max(area.Top, Math.Min(y, area.Bottom - size.Height));
            SetBounds(x, y, size.Width, size.Height);   // 위치와 크기를 한 번에 (두 번 그리지 않게)
        }

        /// <summary>멈춘 크기로 선명한 그림을 한 번만 만들어 둔다.</summary>
        private void Settle()
        {
            if (_sharp != null && _sharp.Size == ClientSize) { Invalidate(); return; }
            if (_sharp != null) _sharp.Dispose();
            _sharp = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
            using (var g = Graphics.FromImage(_sharp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(_image, new Rectangle(0, 0, _sharp.Width, _sharp.Height));
            }
            Invalidate();
        }

        // 배율이 다른 모니터로 옮길 때 윈도우가 크기를 멋대로 바꾸지 않게 한다
        protected override void OnDpiChanged(DpiChangedEventArgs e) { e.Cancel = true; base.OnDpiChanged(e); }

        // ================= 마우스·키보드 =================

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_anim.Enabled) { _anim.Stop(); _targetWidth = Width; Settle(); }   // 크기가 바뀌는 중에 잡으면 그 자리에서 멈춘다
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
            if (_dragging || e.Delta == 0) return;
            // 일반 마우스는 한 칸이 120, 터치패드는 더 잘게 온다 → 굴린 만큼만 바꾼다
            _wheelRest += e.Delta / 120.0;
            double use = Math.Max(-3, Math.Min(3, _wheelRest));
            _wheelRest = 0;
            Zoom(use);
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
            if (!Animating && _sharp != null && _sharp.Size == ClientSize)
                g.DrawImageUnscaled(_sharp, 0, 0);          // 멈춰 있을 때: 미리 그려 둔 선명한 그림
            else
            {
                g.InterpolationMode = Animating ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBicubic;   // 움직이는 중엔 가볍게
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(_image, new Rectangle(0, 0, Width, Height));
                if (!Animating) BeginInvoke((Action)Settle);
            }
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
                _anim.Dispose();
                if (_sharp != null) _sharp.Dispose();
                if (_menu != null) _menu.Dispose();
                if (_image != null) _image.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
