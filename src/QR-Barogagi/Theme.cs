using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QrBarogagi
{
    /// <summary>
    /// 색상과 글꼴을 한 곳에서 관리한다. 어두운 남색 바탕 + 밝은 파란색 포인트 (다크 테마).
    /// </summary>
    public static class Theme
    {
        // ---- 바탕 (어두운 순서: Background < Surface < SurfaceHigh) ----
        public static readonly Color Background = Color.FromArgb(28, 31, 42);     // #1C1F2A 창 바탕
        public static readonly Color Surface = Color.FromArgb(37, 41, 55);        // #252937 카드·입력 영역
        public static readonly Color SurfaceHigh = Color.FromArgb(46, 51, 67);    // #2E3343 보조 버튼·입력칸
        public static readonly Color SurfaceHover = Color.FromArgb(56, 62, 80);   // 보조 버튼에 마우스를 올렸을 때

        // ---- 포인트 색 ----
        public static readonly Color Accent = Color.FromArgb(46, 140, 255);       // #2E8CFF 주 버튼
        public static readonly Color AccentDark = Color.FromArgb(30, 115, 225);   // 눌렀을 때
        public static readonly Color AccentHover = Color.FromArgb(74, 157, 255);  // 마우스를 올렸을 때
        public static readonly Color AccentText = Color.FromArgb(94, 176, 255);   // #5EB0FF 어두운 바탕 위 파란 글자
        public static readonly Color AccentBorder = Color.FromArgb(62, 69, 88);   // #3E4558 점선 테두리
        public static readonly Color AccentLight = Color.FromArgb(34, 52, 82);    // 끌어다 놓을 때 입력 영역 바탕

        // ---- 글자 ----
        public static readonly Color TextMain = Color.FromArgb(228, 231, 240);    // #E4E7F0
        public static readonly Color TextMuted = Color.FromArgb(150, 157, 178);   // #969DB2
        public static readonly Color TextDisabled = Color.FromArgb(105, 111, 130);

        // ---- 기타 ----
        public static readonly Color Border = Color.FromArgb(52, 58, 75);         // 카드 테두리
        public static readonly Color CardMuted = Color.FromArgb(33, 36, 49);      // 실패 카드 바탕
        public static readonly Color WarnBack = Color.FromArgb(58, 48, 30);       // 주의 문구 바탕 (어두운 호박색)
        public static readonly Color WarnText = Color.FromArgb(245, 213, 138);    // 주의 문구 글자
        public static readonly Color Success = Color.FromArgb(94, 214, 150);      // 정상 작동 확인 (초록)

        public const int ButtonRadius = 10;
        public const int CardRadius = 14;

        public const string FontFamily = "Malgun Gothic";

        public static Font Body = new Font(FontFamily, 11f, FontStyle.Regular, GraphicsUnit.Point);
        public static Font BodyBold = new Font(FontFamily, 11f, FontStyle.Bold, GraphicsUnit.Point);
        public static Font Small = new Font(FontFamily, 9.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static Font Content = new Font(FontFamily, 12.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static Font ContentBold = new Font(FontFamily, 12.5f, FontStyle.Bold, GraphicsUnit.Point);
        public static Font Title = new Font(FontFamily, 15f, FontStyle.Bold, GraphicsUnit.Point);
        public static Font Header = new Font(FontFamily, 12f, FontStyle.Bold, GraphicsUnit.Point);

        public static Button MakeButton(string text, bool primary)
        {
            return new RoundButton
            {
                Text = text,
                Primary = primary,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(16, 6, 16, 6),
                MinimumSize = new Size(110, 44),
                Font = BodyBold,
                Margin = new Padding(0, 0, 10, 0),
                TabStop = true,
            };
        }

        /// <summary>모서리가 둥근 사각형 경로.</summary>
        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            var path = new GraphicsPath();
            if (d <= 0) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // ================= 윈도우 다크 모드 (제목 표시줄·스크롤바) =================
        // 윈도우 10(1809) 이상에서만 동작하고, 그보다 오래된 윈도우에서는 아무 일도 하지 않는다.

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        /// <summary>창 제목 표시줄을 어둡게 한다.</summary>
        public static void UseDarkTitleBar(Form form)
        {
            try
            {
                int on = 1;
                // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (윈도우 10 20H1 이후), 19 = 그 이전 버전용 번호
                if (DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref on, sizeof(int));
            }
            catch { }
        }

        /// <summary>스크롤바 등 시스템이 그리는 부분을 어두운 모양으로 바꾼다.</summary>
        public static void UseDarkScrollBars(Control c)
        {
            if (c == null) return;
            EventHandler apply = (s, e) =>
            {
                try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
            };
            if (c.IsHandleCreated) apply(c, EventArgs.Empty);
            c.HandleCreated += apply;
        }
    }

    /// <summary>
    /// 모서리가 둥근 버튼. 주 버튼(Primary)은 파란색, 보조 버튼은 어두운 회색.
    /// 탭 머리처럼 '선택됨' 상태가 필요하면 Selected를 쓴다.
    /// </summary>
    public class RoundButton : Button
    {
        private bool _primary, _hover, _down;

        public RoundButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>true = 파란 주 버튼, false = 어두운 보조 버튼</summary>
        public bool Primary
        {
            get { return _primary; }
            set { _primary = value; Invalidate(); }
        }

        /// <summary>탭 머리에서 고른 탭을 파랗게 보이게 할 때 쓴다 (Primary와 같은 모양).</summary>
        public bool Selected
        {
            get { return _primary; }
            set { Primary = value; }
        }

        public int Radius { get; set; } = Theme.ButtonRadius;

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            // 둥근 모서리 바깥은 부모 바탕색으로 채운다
            var parentBack = Parent != null ? Parent.BackColor : Theme.Background;
            if (parentBack == Color.Transparent || parentBack.A < 255) parentBack = FindOpaqueBack(Parent);
            g.Clear(parentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill, text;
            if (!Enabled)
            {
                fill = Theme.SurfaceHigh;
                text = Theme.TextDisabled;
            }
            else if (_primary)
            {
                fill = _down ? Theme.AccentDark : _hover ? Theme.AccentHover : Theme.Accent;
                text = Color.White;
            }
            else
            {
                fill = _down ? Theme.Surface : _hover ? Theme.SurfaceHover : Theme.SurfaceHigh;
                text = Theme.TextMain;
            }

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.RoundedRect(rect, Radius))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);

            // 키보드(Tab)로 고른 버튼은 바깥에 얇은 테두리를 그려 표시한다
            if (Focused && ShowFocusCues)
            {
                var fr = new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 3.5f);
                using (var path = Theme.RoundedRect(fr, Radius - 1))
                using (var pen = new Pen(Theme.AccentText, 1.5f))
                    g.DrawPath(pen, path);
            }

            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        private static Color FindOpaqueBack(Control c)
        {
            while (c != null)
            {
                if (c.BackColor.A == 255) return c.BackColor;
                c = c.Parent;
            }
            return Theme.Background;
        }
    }
}
