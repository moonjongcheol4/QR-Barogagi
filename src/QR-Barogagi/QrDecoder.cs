using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ZXing;
using ZXing.Common;

namespace QrBarogagi
{
    /// <summary>
    /// 이미지에서 QR 코드를 찾아 내용(문자열) 목록을 돌려준다.
    /// 화면(UI)과 완전히 분리되어 있어서, 나중에 다른 형태(웹 버전 등)로 옮길 때
    /// 이 파일의 "어떤 순서로 시도하는지"만 그대로 가져가면 된다.
    ///
    /// 인식률을 높이기 위해 한 번에 안 되면 여러 방법을 차례로 시도한다:
    ///   1. 원본 그대로 (일반 이진화)
    ///   2. 원본 그대로 (전체 히스토그램 이진화 - 조명이 고르지 않을 때 유리)
    ///   3. 작은 이미지는 3배로 키워서
    ///   4. 흑백 변환 + 명암 늘리기 + 선명하게
    ///   5. 3배 확대 + 선명하게
    ///   6. 아주 큰 이미지는 절반으로 줄여서
    /// </summary>
    public static class QrDecoder
    {
        public static List<string> Decode(Bitmap source)
        {
            var results = new List<string>();
            if (source == null) return results;

            using (var normalized = Normalize(source))
            {
                int maxDim = Math.Max(normalized.Width, normalized.Height);

                // 1. 원본
                if (TryDecode(normalized, false, results)) return results;

                // 2. 다른 이진화 방식
                if (TryDecode(normalized, true, results)) return results;

                // 3. 작은 이미지 확대 (또렷하게, 가까운 픽셀 복사 방식)
                if (maxDim < 1000)
                {
                    using (var up = Resize(normalized, 3.0, InterpolationMode.NearestNeighbor))
                    {
                        if (TryDecode(up, false, results)) return results;
                    }
                }

                // 4. 명암 보정 + 선명화
                using (var enhanced = Enhance(normalized))
                {
                    if (TryDecode(enhanced, false, results)) return results;
                    if (TryDecode(enhanced, true, results)) return results;
                }

                // 5. 확대 + 보정 (작고 흐린 QR 대비)
                if (maxDim < 1000)
                {
                    using (var up = Resize(normalized, 3.0, InterpolationMode.HighQualityBicubic))
                    using (var enhanced = Enhance(up))
                    {
                        if (TryDecode(enhanced, false, results)) return results;
                    }
                }

                // 6. 아주 큰 이미지 축소
                if (maxDim > 2400)
                {
                    using (var down = Resize(normalized, 0.5, InterpolationMode.HighQualityBicubic))
                    {
                        if (TryDecode(down, false, results)) return results;
                    }
                }
            }

            return results;
        }

        // ---------- ZXing 호출 ----------

        private static BarcodeReader CreateReader(bool globalHistogram)
        {
            BarcodeReader reader;
            if (globalHistogram)
            {
                reader = new BarcodeReader(
                    null,
                    bmp => new BitmapLuminanceSource(bmp),
                    ls => new GlobalHistogramBinarizer(ls));
            }
            else
            {
                reader = new BarcodeReader();
            }

            reader.AutoRotate = false; // QR은 회전해도 인식되므로 불필요
            reader.Options.TryHarder = true;
            reader.Options.TryInverted = true;       // 색 반전 QR도 인식
            reader.Options.PureBarcode = false;
            reader.Options.CharacterSet = "UTF-8";   // 한글 내용이 깨지지 않도록
            reader.Options.PossibleFormats = new List<BarcodeFormat> { BarcodeFormat.QR_CODE };
            return reader;
        }

        private static bool TryDecode(Bitmap bitmap, bool globalHistogram, List<string> results)
        {
            var reader = CreateReader(globalHistogram);

            Result[] multiple = null;
            try { multiple = reader.DecodeMultiple(bitmap); }
            catch { /* 라이브러리 내부 오류는 무시하고 다음 방법으로 */ }

            if (multiple != null)
            {
                foreach (var r in multiple)
                    AddUnique(results, r);
            }

            if (results.Count == 0)
            {
                Result single = null;
                try { single = reader.Decode(bitmap); }
                catch { }
                if (single != null) AddUnique(results, single);
            }

            return results.Count > 0;
        }

        private static void AddUnique(List<string> results, Result r)
        {
            if (r == null || string.IsNullOrEmpty(r.Text)) return;
            var text = r.Text;
            foreach (var existing in results)
                if (string.Equals(existing, text, StringComparison.Ordinal)) return;
            results.Add(text);
        }

        // ---------- 이미지 전처리 ----------

        /// <summary>
        /// 어떤 형식의 이미지든 24비트 RGB로 통일한다.
        /// 투명한 PNG는 투명 부분을 흰색으로 채운다(안 그러면 검게 되어 QR을 못 읽음).
        /// </summary>
        public static Bitmap Normalize(Image source)
        {
            var bmp = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
            bmp.SetResolution(96, 96);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height),
                    0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
            }
            return bmp;
        }

        private static Bitmap Resize(Bitmap source, double factor, InterpolationMode mode)
        {
            int w = Math.Max(1, (int)Math.Round(source.Width * factor));
            int h = Math.Max(1, (int)Math.Round(source.Height * factor));
            var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            bmp.SetResolution(96, 96);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.InterpolationMode = mode;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.SmoothingMode = SmoothingMode.None;
                g.DrawImage(source, new Rectangle(0, 0, w, h),
                    0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
            }
            return bmp;
        }

        /// <summary>
        /// 흑백으로 바꾸고, 가장 어두운 1%~가장 밝은 99% 범위를 0~255로 늘린 뒤(명암 보정),
        /// 가벼운 선명화 필터를 적용한다. 흐릿하거나 색이 바랜 사진에 효과가 있다.
        /// </summary>
        private static Bitmap Enhance(Bitmap source)
        {
            int w = source.Width, h = source.Height;
            var gray = new byte[w * h];

            var rect = new Rectangle(0, 0, w, h);
            var data = source.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = data.Stride;
                var row = new byte[stride];
                var hist = new int[256];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * stride), row, 0, stride);
                    int o = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int b = row[x * 3], g = row[x * 3 + 1], r = row[x * 3 + 2];
                        byte v = (byte)((r * 299 + g * 587 + b * 114) / 1000);
                        gray[o + x] = v;
                        hist[v]++;
                    }
                }

                // 명암 늘리기
                int total = w * h;
                int lo = 0, hi = 255, acc = 0;
                for (int i = 0; i < 256; i++) { acc += hist[i]; if (acc >= total * 0.01) { lo = i; break; } }
                acc = 0;
                for (int i = 255; i >= 0; i--) { acc += hist[i]; if (acc >= total * 0.01) { hi = i; break; } }
                if (hi - lo < 10) { lo = 0; hi = 255; }
                var lut = new byte[256];
                for (int i = 0; i < 256; i++)
                {
                    int v = (i - lo) * 255 / (hi - lo);
                    lut[i] = (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
                }
                for (int i = 0; i < gray.Length; i++) gray[i] = lut[gray[i]];
            }
            finally
            {
                source.UnlockBits(data);
            }

            // 선명화 (3x3 커널: 가운데 5, 상하좌우 -1)
            var sharp = new byte[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (x == 0 || y == 0 || x == w - 1 || y == h - 1) { sharp[i] = gray[i]; continue; }
                    int v = gray[i] * 5 - gray[i - 1] - gray[i + 1] - gray[i - w] - gray[i + w];
                    sharp[i] = (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
                }
            }

            var result = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            result.SetResolution(96, 96);
            var outData = result.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = outData.Stride;
                var row = new byte[stride];
                for (int y = 0; y < h; y++)
                {
                    int o = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        byte v = sharp[o + x];
                        row[x * 3] = v; row[x * 3 + 1] = v; row[x * 3 + 2] = v;
                    }
                    Marshal.Copy(row, 0, IntPtr.Add(outData.Scan0, y * stride), stride);
                }
            }
            finally
            {
                result.UnlockBits(outData);
            }
            return result;
        }
    }
}
