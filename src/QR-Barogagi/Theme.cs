using System.Drawing;
using System.Windows.Forms;

namespace QrBarogagi
{
    /// <summary>
    /// 색상과 글꼴을 한 곳에서 관리한다. 흰 바탕 + 파란색 포인트 하나.
    /// </summary>
    public static class Theme
    {
        public static readonly Color Accent = Color.FromArgb(30, 99, 214);        // #1E63D6
        public static readonly Color AccentDark = Color.FromArgb(22, 78, 173);
        public static readonly Color AccentLight = Color.FromArgb(243, 247, 255);  // 연한 배경
        public static readonly Color AccentHover = Color.FromArgb(226, 236, 255);
        public static readonly Color AccentBorder = Color.FromArgb(157, 185, 240);
        public static readonly Color TextMain = Color.FromArgb(31, 41, 55);
        public static readonly Color TextMuted = Color.FromArgb(107, 114, 128);
        public static readonly Color Border = Color.FromArgb(217, 225, 236);
        public static readonly Color CardMuted = Color.FromArgb(249, 250, 251);
        public static readonly Color WarnBack = Color.FromArgb(240, 244, 250);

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
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(16, 6, 16, 6),
                MinimumSize = new Size(110, 44),
                FlatStyle = FlatStyle.Flat,
                Font = BodyBold,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                Margin = new Padding(0, 0, 10, 0),
                TabStop = true,
            };
            if (primary)
            {
                b.BackColor = Accent;
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = AccentDark;
                b.FlatAppearance.MouseDownBackColor = AccentDark;
            }
            else
            {
                b.BackColor = Color.White;
                b.ForeColor = Accent;
                b.FlatAppearance.BorderColor = Accent;
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.MouseOverBackColor = AccentLight;
                b.FlatAppearance.MouseDownBackColor = AccentHover;
            }
            return b;
        }
    }
}
