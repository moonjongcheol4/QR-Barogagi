using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QrBarogagi
{
    /// <summary>
    /// 색상과 글꼴을 한 곳에서 관리한다. 한결과 같은 밝은 바탕 + 청록색 포인트.
    /// </summary>
    public static class Theme
    {
        // ---- 바탕 (한결과 같은 색) ----
        public static readonly Color Background = Hex("#F3F4F1");    // 창 바탕
        public static readonly Color Surface = Hex("#FFFFFF");       // 카드·입력 영역
        public static readonly Color SurfaceHigh = Hex("#E3ECEB");   // 보조 버튼
        public static readonly Color SurfaceHover = Hex("#D5E3E2");  // 보조 버튼에 마우스를 올렸을 때
        public static readonly Color InputBack = Hex("#FFFFFF");     // 글자 입력칸

        // ---- 포인트 색 (한결에서 QR의 색인 청록) ----
        public static readonly Color Accent = Hex("#1F7A80");        // 주 버튼
        public static readonly Color AccentDark = Hex("#155C61");    // 눌렀을 때
        public static readonly Color AccentHover = Hex("#1A7076");   // 마우스를 올렸을 때 (흰 글자 대비 5.8:1)
        public static readonly Color AccentText = Hex("#17676C");    // 밝은 바탕 위 청록 글자
        public static readonly Color AccentBorder = Hex("#9CC3C4");  // 점선 테두리
        public static readonly Color AccentLight = Hex("#DDEFEF");   // 끌어다 놓을 때 입력 영역 바탕

        // ---- 글자 ----
        public static readonly Color TextMain = Hex("#2B302E");
        public static readonly Color TextMuted = Hex("#5F6865");
        public static readonly Color TextDisabled = Hex("#939B98");

        // ---- 기타 ----
        public static readonly Color Border = Hex("#E1E3DD");        // 카드 테두리
        public static readonly Color CardMuted = Hex("#F9F9F7");     // 실패 카드 바탕
        public static readonly Color WarnBack = Hex("#FCEFD9");      // 주의 문구 바탕
        public static readonly Color WarnText = Hex("#8A4B05");      // 주의 문구 글자
        public static readonly Color Success = Hex("#1E7A45");       // 정상 작동 확인 (초록)

        private static Color Hex(string s) { return ColorTranslator.FromHtml(s); }

        public const int ButtonRadius = 10;
        public const int CardRadius = 14;

        public const string FontFamily = "Malgun Gothic";

        // 화면 글자: 한결에서 고른 글꼴, 없으면 맑은 고딕
        public static Font Body = Make(11f, false);
        public static Font BodyBold = Make(11f, true);
        public static Font Small = Make(9.5f, false);
        public static Font Content = Make(12.5f, false);
        public static Font ContentBold = Make(12.5f, true);
        public static Font Title = Make(15f, true);
        public static Font Header = Make(12f, true);

        // 입력칸·목록·주소 칸: 윈도우가 직접 그려서 파일로 올린 글꼴을 못 쓴다. 늘 맑은 고딕.
        public static Font InputBody = Plain(11f, false);
        public static Font InputContent = Plain(12.5f, false);
        public static Font InputContentBold = Plain(12.5f, true);

        private static Font Make(float size, bool bold) { return SamTheme.Make(size, bold) ?? Plain(size, bold); }

        private static Font Plain(float size, bool bold)
        {
            return new Font(FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }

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
    }

    /// <summary>
    /// 모서리가 둥근 버튼. 주 버튼(Primary)은 청록색, 보조 버튼은 연한 회색.
    /// 탭 머리처럼 '선택됨' 상태가 필요하면 Selected를 쓴다.
    /// </summary>
    public class RoundButton : Button
    {
        private bool _primary, _hover, _down;

        public RoundButton()
        {
            UseCompatibleTextRendering = SamTheme.On;   // 글자 폭을 그리는 방식과 같게 잰다
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>true = 청록색 주 버튼, false = 연한 보조 버튼</summary>
        public bool Primary
        {
            get { return _primary; }
            set { _primary = value; Invalidate(); }
        }

        /// <summary>탭 머리에서 고른 탭을 진하게 보이게 할 때 쓴다 (Primary와 같은 모양).</summary>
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

            if (SamTheme.On)
            {
                SamTheme.Smooth(g);
                using (var brush = new SolidBrush(text))
                using (var center = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(Text, Font, brush, ClientRectangle, center);
                return;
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
