using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace QrBarogagi.SmokeTest
{
    internal static class Program
    {
        private const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private static string _outDir;
        private static string _imgDir;
        private static int _failures;

        [STAThread]
        private static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            _imgDir = args.Length > 0 ? args[0] : Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\..\..\..\test-images"));
            _outDir = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "qrb-smoke");
            Directory.CreateDirectory(_outDir);
            Console.WriteLine("images: " + _imgDir);
            Console.WriteLine("output: " + _outDir);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => { Report(false, "ThreadException: " + e.Exception); };

            var form = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0) };
            var t = typeof(MainForm);
            var enqueueFiles = t.GetMethod("EnqueueFiles", Priv);
            var working = t.GetField("_working", Priv);
            var panelField = t.GetField("_resultsPanel", Priv);
            var statusField = t.GetField("_statusLabel", Priv);
            var clearBtn = t.GetField("_btnClear", Priv);
            var extractImage = t.GetMethod("ExtractImage", Priv);
            var capture = t.GetMethod("CaptureScreenAsync", Priv);

            Func<FlowLayoutPanel> panel = () => (FlowLayoutPanel)panelField.GetValue(form);
            Func<string> status = () => ((Label)statusField.GetValue(form)).Text;
            Func<List<Control>> cards = () => panel().Controls.Cast<Control>().Where(c => c.GetType().Name == "ResultCard").ToList();
            Func<string, string> img = n => Path.Combine(_imgDir, n);

            var steps = new Queue<Action>();

            steps.Enqueue(() =>
            {
                Snapshot(form, "01_empty.png");
                Report(cards().Count == 0, "빈 창: 카드 0개");
            });

            steps.Enqueue(() => enqueueFiles.Invoke(form, new object[] { new[] { img("01_https_link.png"), img("02_short_url.png"), img("08_at_sign_trick.png"), img("14_no_qr.png") } }));
            steps.Enqueue(() =>
            {
                var list = cards();
                Console.WriteLine("status: " + status());
                DumpCards(list);
                Report(list.Count == 4, "파일 4장 → 카드 4개 (실제 " + list.Count + ")");
                Report(status().Contains("3개") && status().Contains("1건"), "상태 문구: 3개 찾음/1건 실패");
                Report(CardText(list[0]).Contains("01_https_link"), "가장 최근 묶음의 첫 파일이 맨 위");
                Report(CardText(list[1]).Contains("단축 주소"), "단축 주소 경고 표시");
                Report(CardText(list[2]).Contains("evil-site.example") && CardText(list[2]).Contains("'@'"), "@ 속임수 경고 표시");
                Report(CardText(list[3]).Contains("찾지 못했어요"), "QR 없는 그림 → 실패 카드");
                Snapshot(form, "02_four_files.png");
            });

            steps.Enqueue(() => ((Button)clearBtn.GetValue(form)).PerformClick());
            steps.Enqueue(() =>
            {
                Report(cards().Count == 0, "목록 지우기 → 카드 0개");
                enqueueFiles.Invoke(form, new object[] { new[] { img("04_wifi.png"), img("05_contact_vcard.png"), img("10_two_qr_in_one.png"), img("11_small_blurry.png") } });
            });
            steps.Enqueue(() =>
            {
                var list = cards();
                Console.WriteLine("status: " + status());
                DumpCards(list);
                Report(list.Count == 5, "파일 4장(그중 1장은 QR 2개) → 카드 5개 (실제 " + list.Count + ")");
                Report(CardText(list[0]).Contains("와이파이") && !CardText(list[0]).Contains("[열기]"), "와이파이: 열기 버튼 없음");
                Report(CardText(list[1]).Contains("연락처") && CardText(list[1]).Contains("홍길동"), "연락처 풀어쓰기");
                Report(CardText(list[2]).Contains("[열기]"), "링크: 열기 버튼 있음");
                Snapshot(form, "03_mixed.png");
            });

            steps.Enqueue(() =>
            {
                form.Size = new Size(700, 640);
            });
            steps.Enqueue(() =>
            {
                var list = cards();
                var p = panel();
                int w = p.Width;
                Report(list.All(c => c.Width < w && c.Width > w - 60), "좁은 창에서 카드 너비 맞춤 (" + list[0].Width + "/" + w + ")");
                Report(!p.HorizontalScroll.Visible, "가로 스크롤바 없음");
                Console.WriteLine("   panel size=" + p.Size + " client=" + p.ClientSize + " display=" + p.DisplayRectangle
                    + " hscroll vis=" + p.HorizontalScroll.Visible + " max=" + p.HorizontalScroll.Maximum + " large=" + p.HorizontalScroll.LargeChange
                    + " vscroll vis=" + p.VerticalScroll.Visible + " scrollbarW=" + SystemInformation.VerticalScrollBarWidth);
                foreach (Control c in p.Controls)
                    Console.WriteLine("     child " + c.GetType().Name + " bounds=" + c.Bounds + " visible=" + c.Visible + " margin=" + c.Margin + " max=" + c.MaximumSize);
                Snapshot(form, "04_narrow.png");
                form.Size = new Size(900, 700);
            });

            // README 용 화면 그림
            steps.Enqueue(() => ((Button)clearBtn.GetValue(form)).PerformClick());
            steps.Enqueue(() => enqueueFiles.Invoke(form, new object[] { new[] { img("13_document_screenshot.png"), img("02_short_url.png") } }));
            steps.Enqueue(() => Snapshot(form, "readme.png"));

            // 클립보드 논리: 시스템 클립보드 없이 DataObject로 ExtractImage 검사
            steps.Enqueue(() =>
            {
                {
                    // ExtractImage는 꺼낸 그림을 스스로 정리(dispose)하므로 매번 새 Image를 준다
                    var dobj = new DataObject(DataFormats.Bitmap, Image.FromFile(img("10_two_qr_in_one.png")));
                    var bmp = (Bitmap)extractImage.Invoke(null, new object[] { dobj });
                    Report(bmp != null && bmp.PixelFormat == PixelFormat.Format24bppRgb, "DataObject(Bitmap)에서 그림 꺼내기");
                    var res = QrDecoder.Decode(bmp);
                    Report(res.Count == 2, "꺼낸 그림에서 QR 2개 인식");
                    // PNG 형식 (브라우저 복사 시 흔함)
                    var ms = new MemoryStream(File.ReadAllBytes(img("10_two_qr_in_one.png")));
                    var dobj2 = new DataObject();
                    dobj2.SetData("PNG", ms);
                    var bmp2 = (Bitmap)extractImage.Invoke(null, new object[] { dobj2 });
                    Report(bmp2 != null && QrDecoder.Decode(bmp2).Count == 2, "DataObject(PNG 스트림)에서 그림 꺼내기");
                }
            });
            steps.Enqueue(() =>
            {
                // 실제 시스템 클립보드 (잠금 화면 등에서는 실패할 수 있음)
                try
                {
                    using (var src = Image.FromFile(img("13_document_screenshot.png")))
                        Clipboard.SetImage(src);
                    t.GetMethod("PasteFromClipboard", Priv).Invoke(form, null);
                    Console.WriteLine("   (시스템 클립보드 붙여넣기 실행됨)");
                }
                catch (Exception ex)
                {
                    Console.WriteLine("   (시스템 클립보드 사용 불가, 건너뜀: " + (ex.InnerException ?? ex).Message + ")");
                }
            });
            steps.Enqueue(() =>
            {
                var list = cards();
                Console.WriteLine("status: " + status());
                if (list.Count > 5) Report(CardText(list[0]).Contains("forms.gle") && CardText(list[0]).Contains("붙여넣기"), "클립보드 붙여넣기 → forms.gle 카드");
            });

            // ===== QR 만들기 =====
            steps.Enqueue(() =>
            {
                // 엔진: 만들기 → 다시 읽기 왕복
                var cases = new[]
                {
                    "https://www.moe.go.kr/main.do?s=moe",
                    "안녕하세요 선생님! 학급 안내문입니다. 11월 셋째 주 수요일 체험학습 안내",
                    "https://ko.wikipedia.org/wiki/큐싱",
                    "https://example.com/very/long/path/" + new string('a', 300) + "?q=" + new string('1', 100),
                    QrMaker.BuildWifi("School-Guest", "password1234", QrMaker.WifiWpa, false),
                    QrMaker.BuildWifi("교무실 Wi-Fi;2층", "p:a;s,s\"w\\d", QrMaker.WifiWpa, false),
                };
                foreach (var c in cases)
                {
                    foreach (var size in new[] { 256, 512, 1024 })
                    {
                        var r = QrMaker.Render(c, size, size == 512 ? "설문 참여" : null);
                        bool ok = r.Image != null && QrMaker.Verify(r.Image, c);
                        Report(ok, "만들기→읽기 왕복 " + size + "px: " + (c.Length > 40 ? c.Substring(0, 40) + "…" : c));
                        if (r.Image != null) r.Image.Dispose();
                    }
                }
                var tooLong = QrMaker.Render(new string('가', 1200), 512, null);
                Report(tooLong.Image == null && tooLong.Error != null && tooLong.Error.Contains("너무 길"), "너무 긴 내용 → 안내 문구");
                Report(QrMaker.SuggestFileName("https://forms.gle/abc123", false, null) == "QR_forms.gle_abc123.png", "파일 이름 제안(링크)");
                Report(QrMaker.SuggestFileName("x", true, "School Guest") == "QR_와이파이_School_Guest.png", "파일 이름 제안(와이파이)");
            });

            var makerField = t.GetField("_makerPage", Priv);
            var selectTab = t.GetMethod("SelectTab", Priv);
            Func<MakerPanel> maker = () => (MakerPanel)makerField.GetValue(form);
            Func<string, object> mk = name => typeof(MakerPanel).GetField(name, Priv).GetValue(maker());

            steps.Enqueue(() =>
            {
                selectTab.Invoke(form, new object[] { 1 });
                Report(maker().Visible, "[QR 만들기] 탭 전환");
                ((TextBox)mk("_txtContent")).Text = "https://ko.wikipedia.org/wiki/큐싱";
            });
            steps.Enqueue(() =>
            {
                var status = ((Label)mk("_lblStatus")).Text;
                var img = (Bitmap)mk("_current");
                Report(status.Contains("정상 작동 확인"), "링크 입력 → ✔ 정상 작동 확인 (" + status + ")");
                Report(img != null && img.Width == 512 && img.Height == 512, "기본 크기 512px");
                Snapshot(form, "06_maker_link.png");
                try
                {
                    ((Button)mk("_btnCopy")).PerformClick();
                    var data = Clipboard.GetDataObject();
                    bool hasBmp = data != null && data.GetDataPresent(DataFormats.Bitmap);
                    bool hasPng = data != null && data.GetDataPresent("PNG");
                    Report(hasBmp && hasPng, "이미지로 복사: 클립보드에 Bitmap + PNG 형식 (" + hasBmp + "/" + hasPng + ")");
                    using (var clip = Clipboard.GetImage())
                    {
                        var read = clip == null ? new System.Collections.Generic.List<string>() : QrDecoder.Decode(new Bitmap(clip));
                        Report(read.Count == 1 && read[0] == "https://ko.wikipedia.org/wiki/큐싱", "클립보드의 그림을 다시 읽으면 같은 링크");
                    }
                }
                catch (Exception ex) { Console.WriteLine("   (클립보드 사용 불가, 건너뜀: " + ex.Message + ")"); }
            });
            steps.Enqueue(() =>
            {
                // 화면에 띄우기: 같은 QR은 하나만, 더블클릭하면 사라짐
                Func<List<Form>> floats = () => Application.OpenForms.Cast<Form>().Where(f => f is FloatingQr).ToList();
                var btn = (Button)mk("_btnFloat");
                btn.PerformClick();
                btn.PerformClick();
                var list = floats();
                Report(list.Count == 1, "화면에 띄우기: 같은 QR은 하나만 (실제 " + list.Count + ")");
                if (list.Count == 0) return;
                Report(list[0].TopMost && list[0].Width == list[0].Height, "띄운 QR: 맨 위 + 정사각형 " + list[0].Size);
                typeof(FloatingQr).GetMethod("OnMouseDoubleClick", Priv).Invoke(list[0], new object[] { new MouseEventArgs(MouseButtons.Left, 2, 10, 10, 0) });
                Report(floats().Count == 0, "띄운 QR: 더블클릭하면 사라짐");
                Report(form.Visible, "띄운 QR을 닫아도 본 창은 그대로");
            });
            steps.Enqueue(() =>
            {
                ((RadioButton)mk("_rbWifi")).Checked = true;
                ((TextBox)mk("_txtSsid")).Text = "School-Guest";
                ((TextBox)mk("_txtPass")).Text = "password1234";
                ((TextBox)mk("_txtCaption")).Text = "교무실 와이파이";
                ((RadioButton)mk("_rbLarge")).Checked = true;
            });
            steps.Enqueue(() =>
            {
                var status = ((Label)mk("_lblStatus")).Text;
                var img = (Bitmap)mk("_current");
                Report(status.Contains("정상 작동 확인"), "와이파이 + 설명 글 + 크게 → ✔ (" + status + ")");
                Report(img != null && img.Width == 1024 && img.Height > 1024, "1024px + 설명 글 영역 (" + (img == null ? "null" : img.Width + "x" + img.Height) + ")");
                if (img != null)
                {
                    var read = QrDecoder.Decode(new Bitmap(img));
                    Report(read.Count == 1 && read[0] == "WIFI:T:WPA;S:School-Guest;P:password1234;;", "와이파이 QR 내용 형식");
                }
                Snapshot(form, "07_maker_wifi.png");
                ((TextBox)mk("_txtPass")).Text = "";
            });
            steps.Enqueue(() =>
            {
                var status = ((Label)mk("_lblStatus")).Text;
                Report(status.Contains("비밀번호"), "비밀번호 비우면 안내 (" + status + ")");
                ((RadioButton)mk("_rbLink")).Checked = true;
                ((TextBox)mk("_txtContent")).Text = new string('가', 1200);
            });
            steps.Enqueue(() =>
            {
                var status = ((Label)mk("_lblStatus")).Text;
                Report(status.Contains("너무 길"), "너무 긴 글자 → 안내 (" + status + ")");
                Report(!((Button)mk("_btnCopy")).Enabled, "만들 수 없을 때 복사 버튼 비활성");
                selectTab.Invoke(form, new object[] { 0 });
                Report(!maker().Visible && cards().Count >= 0, "[QR 읽기] 탭으로 복귀");
                int before = cards().Count;
                enqueueFiles.Invoke(form, new object[] { new[] { img("06_korean_path.png") } });
                form.Tag = before;
            });
            steps.Enqueue(() =>
            {
                int before = (int)form.Tag;
                Report(cards().Count == before + 1 && CardText(cards()[0]).Contains("ko.wikipedia.org"), "탭 전환 뒤에도 QR 읽기 정상");
                form.Tag = null;
            });

            // 화면 캡처 버튼 (잠금 화면이면 실패 안내가 떠야 함)
            steps.Enqueue(() =>
            {
                // 화면에 QR을 띄워 놓고 캡처되는지 본다
                var qrWin = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(950, 50), Size = new Size(420, 420), Text = "QR 표시용" };
                var pb = new PictureBox { Dock = DockStyle.Fill, Image = Image.FromFile(img("06_korean_path.png")), SizeMode = PictureBoxSizeMode.Zoom };
                qrWin.Controls.Add(pb);
                qrWin.Show();
                qrWin.Tag = "qrwin";
                form.Tag = qrWin;
                capture.Invoke(form, null);
            });
            steps.Enqueue(() =>
            {
                var list = cards();
                Console.WriteLine("status: " + status());
                var qrWin = form.Tag as Form;
                if (qrWin != null) qrWin.Close();
                bool captured = list.Count > 0 && CardText(list[0]).Contains("화면 캡처") && CardText(list[0]).Contains("ko.wikipedia.org");
                if (IsSessionLocked() && !captured)
                    Console.WriteLine("  SKIP  화면 캡처 검사: 화면이 잠겨 있어 확인 불가 (잠금 해제 후 다시 실행하세요)");
                else
                    Report(captured, "화면 캡처 → 화면에 띄운 QR 인식 (ko.wikipedia.org)");
                Report(form.Visible && form.Opacity == 1, "캡처 후 창 복귀");
                Snapshot(form, "05_after_capture.png");
            });

            var timer = new Timer { Interval = 700 };
            timer.Tick += (s, e) =>
            {
                if ((bool)working.GetValue(form)) return;
                if (steps.Count == 0)
                {
                    timer.Stop();
                    Console.WriteLine(_failures == 0 ? "\n모든 검사 통과" : "\n실패 " + _failures + "건");
                    form.Close();
                    return;
                }
                try { steps.Dequeue()(); }
                catch (Exception ex) { Report(false, "단계 예외: " + (ex.InnerException ?? ex)); }
            };
            form.Shown += (s, e) => timer.Start();
            Application.Run(form);
            Environment.ExitCode = _failures == 0 ? 0 : 1;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool CloseDesktop(IntPtr h);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

        /// <summary>잠금 화면(보안 데스크톱 또는 LockApp 덮개)이 떠 있으면 true</summary>
        private static bool IsSessionLocked()
        {
            var h = OpenInputDesktop(0, false, 0x0100 /* DESKTOP_SWITCHDESKTOP */);
            if (h == IntPtr.Zero) return true;
            CloseDesktop(h);
            try
            {
                uint pid;
                GetWindowThreadProcessId(GetForegroundWindow(), out pid);
                if (pid != 0 && System.Diagnostics.Process.GetProcessById((int)pid).ProcessName.Equals("LockApp", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch { }
            return false;
        }

        private static void Report(bool ok, string what)
        {
            if (!ok) _failures++;
            Console.WriteLine((ok ? "  PASS  " : "  FAIL  ") + what);
        }

        private static string CardText(Control card)
        {
            var sb = new StringBuilder();
            Collect(card, sb);
            return sb.ToString();
        }

        private static void Collect(Control c, StringBuilder sb)
        {
            if (c is Button) sb.Append('[').Append(c.Text).Append("] ");
            else if (!(c is Panel) && !(c is TableLayoutPanel)) sb.Append(c.Text).Append(" | ");
            foreach (Control child in c.Controls) Collect(child, sb);
        }

        private static void DumpCards(List<Control> list)
        {
            foreach (var c in list)
                Console.WriteLine("   card h=" + c.Height + " w=" + c.Width + " :: " + CardText(c).Replace("\n", " / "));
        }

        private static void Snapshot(Form form, string name)
        {
            var root = form.Controls[0];
            using (var bmp = new Bitmap(root.Width, root.Height))
            {
                root.DrawToBitmap(bmp, new Rectangle(0, 0, root.Width, root.Height));
                bmp.Save(Path.Combine(_outDir, name), ImageFormat.Png);
            }
            Console.WriteLine("   snapshot: " + name);
        }
    }
}
