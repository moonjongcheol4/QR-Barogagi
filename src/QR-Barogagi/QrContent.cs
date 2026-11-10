using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace QrBarogagi
{
    public enum ContentKind
    {
        Url,        // http/https 링크 → [열기] 가능
        OtherLink,  // http/https가 아닌 주소 (열지 않음)
        WwwLike,    // "www.xxx" 처럼 http 없는 주소 모양
        Wifi,
        Contact,
        Email,
        Phone,
        Sms,
        Geo,
        Calendar,
        Text
    }

    /// <summary>
    /// QR에서 읽은 문자열이 무엇인지(링크/와이파이/연락처/글자…) 판별하고,
    /// 링크라면 사용자에게 보여줄 경고(단축 주소, @ 속임수, IP 주소 등)를 만든다.
    /// 화면(UI)과 분리되어 있다.
    /// </summary>
    public class QrContent
    {
        public string RawText { get; private set; }
        public ContentKind Kind { get; private set; }
        public string KindLabel { get; private set; }

        /// <summary>화면에 보여줄 글자 (와이파이·연락처는 읽기 쉽게 풀어서)</summary>
        public string DisplayText { get; private set; }
        /// <summary>[복사] 버튼이 복사할 글자</summary>
        public string CopyText { get; private set; }

        public bool CanOpen { get; private set; }
        public Uri Uri { get; private set; }
        /// <summary>사람이 읽는 형태의 도메인 (한글 도메인은 한글로)</summary>
        public string DisplayHost { get; private set; }
        /// <summary>DisplayText 안에서 굵게 표시할 구간 (없으면 -1)</summary>
        public int HighlightStart { get; private set; } = -1;
        public int HighlightLength { get; private set; }

        public List<string> Warnings { get; } = new List<string>();

        // 널리 쓰이는 단축 주소 서비스 (실제 목적지를 숨길 수 있음)
        private static readonly string[] ShortenerHosts =
        {
            "bit.ly", "bitly.com", "j.mp", "goo.gl", "t.co", "tinyurl.com", "tiny.cc", "tiny.one",
            "is.gd", "v.gd", "ow.ly", "buff.ly", "cutt.ly", "rb.gy", "shorturl.at", "t.ly", "s.id",
            "lnkd.in", "rebrand.ly", "bl.ink", "short.io", "shorte.st", "adf.ly", "soo.gd",
            "han.gl", "me2.do", "url.kr", "vo.la", "c11.kr", "zrr.kr", "kko.to", "naver.me", "abit.ly",
            "lrl.kr", "muz.so", "asq.kr", "bit.do", "ift.tt", "dlvr.it", "trib.al", "fb.me",
            "qrco.de", "qrs.ly", "qr.link", "qr.page", "qr1.be", "me-qr.com", "qrfy.io", "linktr.ee",
            "gg.gg", "clck.ru", "vk.cc", "u.to", "x.co", "po.st", "reurl.cc", "pse.is", "lihi.cc",
            "0rz.tw", "tr.im", "bc.vc", "shrtco.de", "surl.li", "lnk.to", "l.ead.me", "urlz.fr",
        };

        public static QrContent Analyze(string raw)
        {
            var c = new QrContent { RawText = raw ?? string.Empty };
            var t = c.RawText.Trim().Trim('﻿', '​');
            c.DisplayText = t;
            c.CopyText = t;

            // 1) http / https 링크
            Uri uri;
            if (Uri.TryCreate(t, UriKind.Absolute, out uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && !string.IsNullOrEmpty(uri.Host))
            {
                c.Kind = ContentKind.Url;
                c.KindLabel = "링크";
                c.Uri = uri;
                c.CanOpen = true;
                c.DisplayHost = ToDisplayHost(uri.Host);
                c.FindHostHighlight(uri.Host);
                c.BuildUrlWarnings(uri);
                return c;
            }

            string upper = t.ToUpperInvariant();

            if (upper.StartsWith("WIFI:"))
            {
                c.Kind = ContentKind.Wifi;
                c.KindLabel = "와이파이 정보";
                var friendly = ParseWifi(t);
                if (friendly != null) { c.DisplayText = friendly; c.CopyText = friendly; }
                return c;
            }
            if (upper.StartsWith("BEGIN:VCARD") || upper.StartsWith("MECARD:"))
            {
                c.Kind = ContentKind.Contact;
                c.KindLabel = "연락처";
                var friendly = upper.StartsWith("MECARD:") ? ParseMeCard(t) : ParseVCard(t);
                if (friendly != null) { c.DisplayText = friendly; c.CopyText = friendly; }
                return c;
            }
            if (upper.StartsWith("MAILTO:") || upper.StartsWith("MATMSG:"))
            {
                c.Kind = ContentKind.Email;
                c.KindLabel = "이메일";
                if (upper.StartsWith("MAILTO:"))
                {
                    var addr = t.Substring(7);
                    int q = addr.IndexOf('?');
                    if (q >= 0) addr = addr.Substring(0, q);
                    addr = Uri.UnescapeDataString(addr);
                    c.DisplayText = "이메일 주소: " + addr;
                    c.CopyText = addr;
                }
                return c;
            }
            if (upper.StartsWith("TEL:"))
            {
                c.Kind = ContentKind.Phone;
                c.KindLabel = "전화번호";
                var num = t.Substring(4);
                c.DisplayText = "전화번호: " + num;
                c.CopyText = num;
                return c;
            }
            if (upper.StartsWith("SMS:") || upper.StartsWith("SMSTO:"))
            {
                c.Kind = ContentKind.Sms;
                c.KindLabel = "문자 메시지";
                return c;
            }
            if (upper.StartsWith("GEO:"))
            {
                c.Kind = ContentKind.Geo;
                c.KindLabel = "위치 좌표";
                return c;
            }
            if (upper.StartsWith("BEGIN:VEVENT") || upper.StartsWith("BEGIN:VCALENDAR"))
            {
                c.Kind = ContentKind.Calendar;
                c.KindLabel = "일정";
                return c;
            }

            // 2) http/https 가 아닌 주소 (ftp://, market://, intent:// 등)
            if (uri != null && t.Contains("://"))
            {
                c.Kind = ContentKind.OtherLink;
                c.KindLabel = "링크 (http/https가 아니라 열 수 없어요)";
                return c;
            }

            // 3) "www.사이트.com" 처럼 http 없이 적힌 주소
            if (Regex.IsMatch(t, @"^(www\.)?[a-z0-9\-]+(\.[a-z0-9\-]+)+(/\S*)?$", RegexOptions.IgnoreCase)
                && t.IndexOf(' ') < 0 && t.IndexOf('.') > 0)
            {
                c.Kind = ContentKind.WwwLike;
                c.KindLabel = "주소 모양의 글자";
                c.Warnings.Add("앞에 http:// 또는 https://가 없어서 [열기] 버튼을 제공하지 않아요. "
                               + "[복사]한 뒤 브라우저 주소창에 붙여넣으면 열 수 있어요.");
                return c;
            }

            c.Kind = ContentKind.Text;
            c.KindLabel = "일반 글자";
            return c;
        }

        // ---------- 링크 경고 ----------

        private void BuildUrlWarnings(Uri uri)
        {
            string host = uri.Host.ToLowerInvariant();

            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                Warnings.Add("주소 안에 '@'가 들어 있어요. 실제로 열리는 사이트는 '" + DisplayHost + "'입니다. "
                             + "앞부분의 익숙한 이름으로 속이는 가짜 QR에 자주 쓰이는 방식이니 주의하세요.");
            }

            if (uri.HostNameType == UriHostNameType.IPv4 || uri.HostNameType == UriHostNameType.IPv6)
            {
                Warnings.Add("사이트 이름 대신 숫자 주소(IP)로 되어 있어요. "
                             + "공공기관이나 회사 사이트는 보통 이런 주소를 쓰지 않아요.");
            }

            if (IsShortener(host))
            {
                Warnings.Add("단축 주소예요. 실제로 어느 사이트로 가는지 미리 알 수 없어요. "
                             + "믿을 수 있는 곳에서 받은 QR인지 확인한 뒤에 여세요.");
            }

            if (host.StartsWith("xn--") || host.Contains(".xn--"))
            {
                Warnings.Add("한글이나 특수문자가 들어간 국제화 도메인이에요. "
                             + "비슷하게 생긴 가짜 사이트일 수 있으니 이름을 꼼꼼히 확인하세요.");
            }

            if (uri.Scheme == Uri.UriSchemeHttp)
            {
                Warnings.Add("암호화되지 않은 주소(http)예요. 이 사이트에서는 개인정보나 비밀번호를 입력하지 마세요.");
            }
        }

        private static bool IsShortener(string host)
        {
            if (host.StartsWith("www.")) host = host.Substring(4);
            foreach (var s in ShortenerHosts)
            {
                if (host == s || host.EndsWith("." + s)) return true;
            }
            return false;
        }

        private static string ToDisplayHost(string host)
        {
            try
            {
                if (host.IndexOf("xn--", StringComparison.OrdinalIgnoreCase) >= 0)
                    return new IdnMapping().GetUnicode(host);
            }
            catch { }
            return host;
        }

        private void FindHostHighlight(string host)
        {
            int idx = -1, len = 0;
            // "://" 뒤부터 찾아야 scheme 부분과 혼동되지 않음
            int from = DisplayText.IndexOf("://", StringComparison.Ordinal);
            from = from < 0 ? 0 : from + 3;

            // '@' 속임수가 있으면 '@' 뒤에서부터 찾는다 (실제 사이트 부분만 강조)
            int at = DisplayText.IndexOf('@', from);
            int firstSlash = DisplayText.IndexOf('/', from);
            if (at >= 0 && (firstSlash < 0 || at < firstSlash)) from = at + 1;

            idx = DisplayText.IndexOf(host, from, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0) len = host.Length;
            else if (!string.IsNullOrEmpty(DisplayHost) && DisplayHost != host)
            {
                idx = DisplayText.IndexOf(DisplayHost, from, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0) len = DisplayHost.Length;
            }
            HighlightStart = idx;
            HighlightLength = len;
        }

        // ---------- 와이파이 / 연락처 풀어쓰기 ----------

        private static string ParseWifi(string t)
        {
            // 형식: WIFI:T:WPA;S:이름;P:비밀번호;H:true;;
            var fields = SplitEscaped(t.Substring(5), ';');
            string ssid = null, pass = null, type = null;
            bool hidden = false;
            foreach (var f in fields)
            {
                int colon = f.IndexOf(':');
                if (colon <= 0) continue;
                string key = f.Substring(0, colon).Trim().ToUpperInvariant();
                string val = f.Substring(colon + 1);
                switch (key)
                {
                    case "S": ssid = val; break;
                    case "P": pass = val; break;
                    case "T": type = val; break;
                    case "H": hidden = val.Trim().ToLowerInvariant() == "true"; break;
                }
            }
            if (ssid == null) return null;
            var sb = new StringBuilder();
            sb.Append("네트워크 이름: ").Append(ssid);
            if (!string.IsNullOrEmpty(pass)) sb.Append("\n비밀번호: ").Append(pass);
            else sb.Append("\n비밀번호: (없음)");
            if (!string.IsNullOrEmpty(type) && type.ToLowerInvariant() != "nopass")
                sb.Append("\n보안 방식: ").Append(type);
            if (hidden) sb.Append("\n숨김 네트워크");
            return sb.ToString();
        }

        private static string ParseMeCard(string t)
        {
            // 형식: MECARD:N:홍길동;TEL:0101234;EMAIL:a@b.c;;
            var fields = SplitEscaped(t.Substring(7), ';');
            var lines = new List<string>();
            foreach (var f in fields)
            {
                int colon = f.IndexOf(':');
                if (colon <= 0) continue;
                string key = f.Substring(0, colon).Trim().ToUpperInvariant();
                string val = f.Substring(colon + 1).Trim();
                if (val.Length == 0) continue;
                switch (key)
                {
                    case "N": lines.Add("이름: " + val.Replace(",", " ").Trim()); break;
                    case "TEL": lines.Add("전화: " + val); break;
                    case "EMAIL": lines.Add("이메일: " + val); break;
                    case "ORG": lines.Add("소속: " + val); break;
                    case "URL": lines.Add("홈페이지: " + val); break;
                    case "ADR": lines.Add("주소: " + val.Replace(",", " ").Trim()); break;
                    case "NOTE": lines.Add("메모: " + val); break;
                }
            }
            return lines.Count > 0 ? string.Join("\n", lines) : null;
        }

        private static string ParseVCard(string t)
        {
            var lines = new List<string>();
            string fallbackName = null;
            foreach (var rawLine in t.Replace("\r\n", "\n").Split('\n'))
            {
                var line = rawLine.Trim();
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string key = line.Substring(0, colon).ToUpperInvariant();
                string val = line.Substring(colon + 1).Trim();
                if (val.Length == 0) continue;
                int semi = key.IndexOf(';');
                string baseKey = semi >= 0 ? key.Substring(0, semi) : key;
                switch (baseKey)
                {
                    case "FN": lines.Insert(0, "이름: " + val); break;
                    case "N":
                        {
                            var parts = val.Split(';');
                            fallbackName = (parts.Length > 1 ? parts[0] + parts[1] : parts[0]).Trim();
                            break;
                        }
                    case "TEL": lines.Add("전화: " + val); break;
                    case "EMAIL": lines.Add("이메일: " + val); break;
                    case "ORG": lines.Add("소속: " + val.Replace(";", " ").Trim()); break;
                    case "TITLE": lines.Add("직책: " + val); break;
                    case "URL": lines.Add("홈페이지: " + val); break;
                    case "ADR": lines.Add("주소: " + val.Replace(";", " ").Trim()); break;
                    case "NOTE": lines.Add("메모: " + val); break;
                }
            }
            bool hasName = lines.Count > 0 && lines[0].StartsWith("이름: ");
            if (!hasName && !string.IsNullOrEmpty(fallbackName)) lines.Insert(0, "이름: " + fallbackName);
            return lines.Count > 0 ? string.Join("\n", lines) : null;
        }

        /// <summary>'\;' 처럼 역슬래시로 보호된 구분자는 무시하고 나눈다.</summary>
        private static List<string> SplitEscaped(string s, char sep)
        {
            var list = new List<string>();
            var cur = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == '\\' && i + 1 < s.Length) { cur.Append(s[i + 1]); i++; continue; }
                if (ch == sep) { list.Add(cur.ToString()); cur.Clear(); continue; }
                cur.Append(ch);
            }
            if (cur.Length > 0) list.Add(cur.ToString());
            return list;
        }
    }
}
