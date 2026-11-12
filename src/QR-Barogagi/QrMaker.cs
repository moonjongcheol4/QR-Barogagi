using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Text;
using ZXing;
using ZXing.Common;
using ZXing.QrCode.Internal;

namespace QrBarogagi
{
    public class QrMakeResult
    {
        /// <summary>완성된 QR 그림 (실패하면 null)</summary>
        public Bitmap Image;
        /// <summary>실패 이유 (성공하면 null)</summary>
        public string Error;
        /// <summary>QR 안에 실제로 담긴 내용</summary>
        public string Content;
        /// <summary>QR 부분의 한 변 길이(px). 설명 글이 있으면 그림 전체 높이는 더 크다.</summary>
        public int QrSize;
    }

    /// <summary>
    /// 글자(링크, 와이파이 정보 등)로 QR 코드 그림을 만든다. 화면(UI)과 분리되어 있다.
    /// - 한글은 UTF-8로 넣되 ECI 표식은 붙이지 않는다 (요즘 스마트폰 카메라·스캐너가 가장 잘 읽는 방식)
    /// - 외부 서버·단축 주소를 거치지 않고 입력한 내용을 그대로 담으므로 만료되지 않는다
    /// - 모듈(점) 하나가 정수 픽셀이 되게 그려서 흐릿함이 없고, 4칸 이상의 흰 여백을 둔다
    /// </summary>
    public static class QrMaker
    {
        public const string FontFamily = "Malgun Gothic";

        /// <summary>와이파이 QR 보안 방식 값</summary>
        public const string WifiWpa = "WPA";
        public const string WifiWep = "WEP";
        public const string WifiOpen = "nopass";

        public static BitMatrix Encode(string content)
        {
            var hints = new Dictionary<EncodeHintType, object>
            {
                { EncodeHintType.CHARACTER_SET, "UTF-8" },
                { EncodeHintType.ERROR_CORRECTION, ErrorCorrectionLevel.M },
                { EncodeHintType.MARGIN, 0 },
                { EncodeHintType.DISABLE_ECI, true },
            };
            return new MultiFormatWriter().encode(content, BarcodeFormat.QR_CODE, 0, 0, hints);
        }

        /// <summary>
        /// QR 그림을 만든다.
        /// </summary>
        /// <param name="content">QR에 담을 내용</param>
        /// <param name="size">QR 부분 한 변 길이(px). 256 / 512 / 1024 등</param>
        /// <param name="caption">QR 아래에 넣을 설명 글 (없으면 null 또는 빈 문자열)</param>
        public static QrMakeResult Render(string content, int size, string caption)
        {
            var result = new QrMakeResult { Content = content, QrSize = size };
            if (string.IsNullOrWhiteSpace(content))
            {
                result.Error = "내용을 입력하면 QR이 만들어져요.";
                return result;
            }

            BitMatrix matrix;
            try
            {
                matrix = Encode(content);
            }
            catch (Exception)
            {
                result.Error = "내용이 너무 길어서 QR 하나에 담을 수 없어요. 글자를 줄여 주세요. (한글 약 900자, 영문 약 2,000자까지)";
                return result;
            }

            int modules = matrix.Width;            // 가로 모듈 수 (21 ~ 177)
            const int quiet = 4;                   // 표준 여백: 4모듈
            int modulePx = Math.Max(1, size / (modules + quiet * 2));
            int qrPx = modulePx * modules;
            int offset = (size - qrPx) / 2;        // 가운데 정렬 (여백은 자동으로 4모듈 이상)

            string cap = (caption ?? string.Empty).Trim();
            Font captionFont = null;
            int captionHeight = 0;
            SizeF captionSize = SizeF.Empty;
            if (cap.Length > 0)
            {
                captionFont = new Font(FontFamily, Math.Max(12f, size / 14f), FontStyle.Bold, GraphicsUnit.Pixel);
                using (var measure = Graphics.FromHwnd(IntPtr.Zero))
                {
                    captionSize = measure.MeasureString(cap, captionFont, size - modulePx * 2 * quiet);
                }
                captionHeight = (int)Math.Ceiling(captionSize.Height) + modulePx * quiet;
            }

            var bmp = new Bitmap(size, size + captionHeight, PixelFormat.Format24bppRgb);
            bmp.SetResolution(300, 300); // 인쇄 프로그램이 적당한 크기로 잡도록
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.SmoothingMode = SmoothingMode.None;
                g.PixelOffsetMode = PixelOffsetMode.None;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;

                using (var black = new SolidBrush(Color.Black))
                {
                    for (int y = 0; y < modules; y++)
                    {
                        int x = 0;
                        while (x < modules)
                        {
                            if (!matrix[x, y]) { x++; continue; }
                            int run = x;
                            while (run < modules && matrix[run, y]) run++;
                            g.FillRectangle(black, offset + x * modulePx, offset + y * modulePx, (run - x) * modulePx, modulePx);
                            x = run;
                        }
                    }
                }

                if (captionFont != null)
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    var rect = new RectangleF(modulePx * quiet, size, size - modulePx * 2 * quiet, captionSize.Height + 2);
                    using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
                    using (var brush = new SolidBrush(Color.FromArgb(20, 20, 20)))
                        g.DrawString(cap, captionFont, brush, rect, fmt);
                    captionFont.Dispose();
                }
            }

            result.Image = bmp;
            return result;
        }

        /// <summary>만든 QR 그림을 다시 읽어서 내용이 같은지 확인한다.</summary>
        public static bool Verify(Bitmap image, string expected)
        {
            if (image == null) return false;
            List<string> read;
            try { read = QrDecoder.Decode(image); }
            catch { return false; }
            return read.Count == 1 && string.Equals(read[0], expected, StringComparison.Ordinal);
        }

        /// <summary>와이파이 QR 표준 형식 문자열을 만든다. (안드로이드·아이폰 카메라가 인식하는 형식)</summary>
        public static string BuildWifi(string ssid, string password, string security, bool hidden)
        {
            var sb = new StringBuilder("WIFI:");
            sb.Append("T:").Append(security).Append(';');
            sb.Append("S:").Append(EscapeWifi(ssid)).Append(';');
            if (security != WifiOpen)
                sb.Append("P:").Append(EscapeWifi(password ?? string.Empty)).Append(';');
            if (hidden) sb.Append("H:true;");
            sb.Append(';');
            return sb.ToString();
        }

        private static string EscapeWifi(string s)
        {
            return (s ?? string.Empty)
                .Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\"", "\\\"").Replace(":", "\\:");
        }

        /// <summary>저장할 때 쓸 알아보기 쉬운 파일 이름. 예) QR_forms.gle.png, QR_와이파이_School-Guest.png</summary>
        public static string SuggestFileName(string content, bool isWifi, string ssid)
        {
            string core;
            if (isWifi)
            {
                core = "와이파이_" + (ssid ?? string.Empty).Trim();
            }
            else
            {
                Uri uri;
                var t = (content ?? string.Empty).Trim();
                if (Uri.TryCreate(t, UriKind.Absolute, out uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && !string.IsNullOrEmpty(uri.Host))
                {
                    core = uri.Host.StartsWith("www.") ? uri.Host.Substring(4) : uri.Host;
                    // 경로가 짧고 의미 있으면 덧붙인다 (예: forms.gle_abc123)
                    var path = uri.AbsolutePath.Trim('/');
                    if (path.Length > 0 && path.Length <= 24 && path.IndexOf('/') < 0) core += "_" + path;
                }
                else
                {
                    core = t;
                }
            }

            var sb = new StringBuilder();
            foreach (var ch in core)
            {
                if (Array.IndexOf(Path.GetInvalidFileNameChars(), ch) >= 0 || char.IsControl(ch)) sb.Append('_');
                else if (char.IsWhiteSpace(ch)) sb.Append('_');
                else sb.Append(ch);
            }
            var name = sb.ToString().Trim('_', '.');
            if (name.Length > 40) name = name.Substring(0, 40).TrimEnd('_', '.');
            if (name.Length == 0) name = "코드";
            return "QR_" + name + ".png";
        }

        /// <summary>PNG 바이트로 변환 (클립보드·저장용)</summary>
        public static byte[] ToPng(Bitmap image)
        {
            using (var ms = new MemoryStream())
            {
                image.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }
    }
}
