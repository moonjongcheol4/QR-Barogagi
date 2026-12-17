using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QrBarogagi
{
    /// <summary>
    /// [QR 만들기] 탭 화면.
    /// 왼쪽: 입력(링크/글자 또는 와이파이, 설명 글, 크기) + 버튼 / 오른쪽: 미리보기
    /// 입력이 바뀌면 잠깐 뒤에 자동으로 QR을 다시 만들고, 만든 QR을 스스로 읽어 확인한다.
    /// </summary>
    public class MakerPanel : UserControl
    {
        private RadioButton _rbLink, _rbWifi;
        private Panel _linkGroup, _wifiGroup;
        private TextBox _txtContent, _txtSsid, _txtPass, _txtCaption;
        private ComboBox _cmbSecurity;
        private RadioButton _rbSmall, _rbMedium, _rbLarge;
        private Button _btnCopy, _btnSave, _btnFloat;
        private Label _lblStatus, _lblSizeInfo, _lblCount;
        private PictureBox _preview;
        private Timer _debounce, _feedback;
        private Bitmap _current;
        private string _currentContent;

        private static readonly string[] SecurityNames = { "WPA / WPA2 / WPA3 (대부분의 공유기)", "WEP (아주 오래된 공유기)", "비밀번호 없음 (개방형)" };
        private static readonly string[] SecurityValues = { QrMaker.WifiWpa, QrMaker.WifiWep, QrMaker.WifiOpen };

        public MakerPanel()
        {
            BackColor = Theme.Background;
            Font = Theme.Body;
            ForeColor = Theme.TextMain;
            DoubleBuffered = true;
            BuildUi();

            _debounce = new Timer { Interval = 350 };
            _debounce.Tick += (s, e) => { _debounce.Stop(); Regenerate(); };
            _feedback = new Timer { Interval = 2500 };
            _feedback.Tick += (s, e) => { _feedback.Stop(); _btnCopy.Text = "이미지로 복사"; };

            UpdateModeVisibility();
            Regenerate();
        }

        public void FocusInput()
        {
            if (_rbWifi.Checked) _txtSsid.Focus(); else _txtContent.Focus();
        }

        // ================= 화면 구성 =================

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(18, 12, 18, 10),
                BackColor = Theme.Background,
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Controls.Add(root);

            // ---------- 왼쪽: 입력 ----------
            var left = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                BackColor = Theme.Background,
                Margin = new Padding(0, 0, 18, 0),
            };
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.Controls.Add(left, 0, 0);

            // 종류 선택
            var typeRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0, 0, 0, 10), BackColor = Theme.Background };
            _rbLink = MakeRadio("링크 또는 글자", true);
            _rbWifi = MakeRadio("와이파이 (찍으면 바로 연결)", false);
            _rbLink.CheckedChanged += (s, e) => { UpdateModeVisibility(); Schedule(); };
            typeRow.Controls.Add(_rbLink);
            typeRow.Controls.Add(_rbWifi);
            AddRow(left, typeRow);

            // 링크/글자 입력
            _linkGroup = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Margin = Padding.Empty, BackColor = Theme.Background };
            var linkTable = MakeStack();
            _txtContent = new TextBox
            {
                Multiline = true,
                Height = 92,
                Font = Theme.InputContent,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.InputBack,
                ForeColor = Theme.TextMain,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 4, 0, 4),
            };
            _txtContent.TextChanged += (s, e) => { UpdateCount(); Schedule(); };
            linkTable.Controls.Add(MakeLabel("링크나 글자를 입력하세요"));
            linkTable.Controls.Add(_txtContent);
            _lblCount = MakeMuted("예: https://forms.gle/…  ·  한글도 그대로 들어가요");
            linkTable.Controls.Add(_lblCount);
            _linkGroup.Controls.Add(linkTable);
            // 두 입력칸(링크/와이파이)을 한 칸에 겹쳐 두고 하나만 보이게 한다 (숨긴 쪽은 자리를 차지하지 않음)
            var groupHost = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, BackColor = Theme.Background };
            groupHost.Controls.Add(_linkGroup);
            AddRow(left, groupHost);

            // 와이파이 입력
            _wifiGroup = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Margin = Padding.Empty, BackColor = Theme.Background, Visible = false };
            var wifiTable = MakeStack();
            _txtSsid = MakeTextBox();
            _txtPass = MakeTextBox();
            _cmbSecurity = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.InputBody, Dock = DockStyle.Top, Margin = new Padding(0, 4, 0, 4), FlatStyle = FlatStyle.Flat, BackColor = Theme.InputBack, ForeColor = Theme.TextMain };
            _cmbSecurity.Items.AddRange(SecurityNames);
            _cmbSecurity.SelectedIndex = 0;
            _cmbSecurity.SelectedIndexChanged += (s, e) => { _txtPass.Enabled = _cmbSecurity.SelectedIndex != 2; Schedule(); };
            _txtSsid.TextChanged += (s, e) => Schedule();
            _txtPass.TextChanged += (s, e) => Schedule();
            wifiTable.Controls.Add(MakeLabel("와이파이 이름 (SSID)"));
            wifiTable.Controls.Add(_txtSsid);
            wifiTable.Controls.Add(MakeLabel("비밀번호"));
            wifiTable.Controls.Add(_txtPass);
            wifiTable.Controls.Add(MakeLabel("보안 방식"));
            wifiTable.Controls.Add(_cmbSecurity);
            wifiTable.Controls.Add(MakeMuted("스마트폰 카메라로 찍으면 '이 네트워크에 연결' 안내가 떠요. 이름과 비밀번호는 공유기 설정 그대로 적으세요."));
            _wifiGroup.Controls.Add(wifiTable);
            groupHost.Controls.Add(_wifiGroup);

            // 설명 글
            var captionTable = MakeStack();
            captionTable.Margin = new Padding(0, 10, 0, 0);
            _txtCaption = MakeTextBox();
            _txtCaption.TextChanged += (s, e) => Schedule();
            captionTable.Controls.Add(MakeLabel("QR 아래에 넣을 설명 글 (선택)"));
            captionTable.Controls.Add(_txtCaption);
            captionTable.Controls.Add(MakeMuted("예: 설문 참여, 학교 홈페이지  ·  비워 두면 QR만 만들어요"));
            AddRow(left, captionTable);

            // 크기
            var sizeRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0, 12, 0, 0), BackColor = Theme.Background };
            var sizeLabel = MakeLabel("크기");
            sizeLabel.Margin = new Padding(0, 6, 14, 0);
            _rbSmall = MakeRadio("작게 (256px · 화면·메신저용)", false);
            _rbMedium = MakeRadio("보통 (512px · 문서용)", true);
            _rbLarge = MakeRadio("크게 (1024px · 인쇄용)", false);
            foreach (var rb in new[] { _rbSmall, _rbMedium, _rbLarge }) rb.CheckedChanged += (s, e) => { if (((RadioButton)s).Checked) Schedule(); };
            sizeRow.Controls.Add(sizeLabel);
            sizeRow.Controls.Add(_rbSmall);
            sizeRow.Controls.Add(_rbMedium);
            sizeRow.Controls.Add(_rbLarge);
            AddRow(left, sizeRow);

            // 버튼
            var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0, 16, 0, 0), BackColor = Theme.Background };
            _btnCopy = Theme.MakeButton("이미지로 복사", true);
            _btnCopy.Click += (s, e) => CopyImage();
            _btnSave = Theme.MakeButton("PNG로 저장", false);
            _btnSave.Click += (s, e) => SaveImage();
            buttons.Controls.Add(_btnCopy);
            buttons.Controls.Add(_btnSave);
            AddRow(left, buttons);

            var copyHint = MakeMuted("복사한 뒤 한글(hwp)·PPT·카카오톡에서 Ctrl+V 하면 QR 그림이 바로 들어가요.");
            AddRow(left, copyHint);
            copyHint.Anchor |= AnchorStyles.Top;   // 마지막 줄이라 남는 공간 가운데로 밀리지 않게

            left.Resize += (s, e) => ConstrainLabels(left, left.ClientSize.Width - 4);

            // ---------- 오른쪽: 미리보기 ----------
            var right = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                BackColor = Theme.Background,
                Margin = Padding.Empty,
                Anchor = AnchorStyles.Top,
            };
            // 미리보기 틀: 둥근 카드 안에 QR을 띄운다 (QR 그림 자체는 인쇄용이라 흰 바탕 그대로)
            var frame = new CanvasPanel { Size = new Size(336, 336), BackColor = Theme.Surface, Padding = new Padding(14), Margin = new Padding(0, 4, 0, 6) };
            frame.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.Clear(Theme.Background);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var r = new RectangleF(0.5f, 0.5f, frame.Width - 1.5f, frame.Height - 1.5f);
                using (var path = Theme.RoundedRect(r, Theme.CardRadius + 2))
                using (var brush = new SolidBrush(Theme.Surface))
                using (var pen = new Pen(Theme.Border))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(pen, path);
                }
            };
            _preview = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Surface };
            frame.Controls.Add(_preview);
            right.Controls.Add(MakeLabel("미리보기"));
            right.Controls.Add(frame);
            _lblSizeInfo = MakeMuted("");
            right.Controls.Add(_lblSizeInfo);

            // 저장하지 않고 바로 보여 주기
            _btnFloat = Theme.MakeButton("화면에 띄우기", true);
            _btnFloat.Margin = new Padding(0, 10, 0, 4);
            _btnFloat.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _btnFloat.Click += (s, e) => FloatImage();
            right.Controls.Add(_btnFloat);
            right.Controls.Add(MakeMuted("끌어서 옮기기 · 휠로 크기 조절 · 더블클릭하면 사라져요"));

            // 상태(자동 확인). 왼쪽 맨 아래에 두면 창이 작을 때 잘려서 미리보기 아래에 둔다.
            _lblStatus = new SmoothLabel
            {
                AutoSize = true,
                Font = Theme.BodyBold,
                ForeColor = Theme.Success,
                BackColor = Theme.Background,
                Margin = new Padding(0, 10, 0, 0),
            };
            right.Controls.Add(_lblStatus);
            frame.SizeChanged += (s, e) => ConstrainLabels(right, frame.Width);
            ConstrainLabels(right, frame.Width);
            root.Controls.Add(right, 1, 0);
        }

        private static void AddRow(TableLayoutPanel table, Control c)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(c, 0, table.RowCount);
            table.RowCount++;
            if (!(c is FlowLayoutPanel)) c.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        }

        private static TableLayoutPanel MakeStack()
        {
            var t = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Dock = DockStyle.Top,
                BackColor = Theme.Background,
                Margin = Padding.Empty,
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            t.ControlAdded += (s, e) =>
            {
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                if (!(e.Control is FlowLayoutPanel)) e.Control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            };
            return t;
        }

        private static Label MakeLabel(string text)
        {
            return new SmoothLabel { AutoSize = true, Text = text, Font = Theme.BodyBold, ForeColor = Theme.TextMain, BackColor = Theme.Background, Margin = new Padding(0, 6, 0, 0) };
        }

        private static Label MakeMuted(string text)
        {
            return new SmoothLabel { AutoSize = true, Text = text, Font = Theme.Small, ForeColor = Theme.TextMuted, BackColor = Theme.Background, Margin = new Padding(0, 2, 0, 0) };
        }

        private static TextBox MakeTextBox()
        {
            return new TextBox { Font = Theme.InputContent, BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.InputBack, ForeColor = Theme.TextMain, Dock = DockStyle.Top, Margin = new Padding(0, 4, 0, 4) };
        }

        private static RadioButton MakeRadio(string text, bool isChecked)
        {
            return new SmoothRadioButton
            {
                Text = text,
                Checked = isChecked,
                AutoSize = true,
                Font = Theme.Body,
                ForeColor = Theme.TextMain,
                BackColor = Theme.Background,
                Margin = new Padding(0, 2, 18, 2),
                Cursor = Cursors.Hand,
            };
        }

        // ================= 동작 =================

        private bool IsWifi { get { return _rbWifi.Checked; } }

        private int SelectedSize
        {
            get { return _rbSmall.Checked ? 256 : _rbLarge.Checked ? 1024 : 512; }
        }

        private void UpdateModeVisibility()
        {
            _linkGroup.Visible = !IsWifi;
            _wifiGroup.Visible = IsWifi;
        }

        /// <summary>안쪽의 모든 안내 글(Label)이 주어진 너비 안에서 줄바꿈되게 한다.</summary>
        private static void ConstrainLabels(Control parent, int width)
        {
            foreach (Control c in parent.Controls)
            {
                var lbl = c as Label;
                if (lbl != null && lbl.AutoSize)
                {
                    var max = new Size(Math.Max(50, width - lbl.Margin.Horizontal), 0);
                    if (lbl.MaximumSize != max) lbl.MaximumSize = max;
                }
                else if (c.Controls.Count > 0 && !(c is FlowLayoutPanel))
                {
                    ConstrainLabels(c, width - c.Margin.Horizontal - c.Padding.Horizontal);
                }
            }
        }

        private void UpdateCount()
        {
            int n = _txtContent.Text.Length;
            _lblCount.Text = n == 0
                ? "예: https://forms.gle/…  ·  한글도 그대로 들어가요"
                : "글자 수: " + n.ToString("N0") + "  ·  한글 약 900자, 영문 약 2,000자까지 담을 수 있어요";
        }

        private void Schedule()
        {
            _debounce.Stop();
            _debounce.Start();
        }

        /// <summary>입력값으로 QR에 담을 내용을 만든다. 문제가 있으면 error에 안내 문구.</summary>
        private string BuildContent(out string error)
        {
            error = null;
            if (IsWifi)
            {
                var ssid = _txtSsid.Text.Trim();
                var sec = SecurityValues[Math.Max(0, _cmbSecurity.SelectedIndex)];
                var pass = _txtPass.Text;
                if (ssid.Length == 0) { error = "와이파이 이름(SSID)을 입력하면 QR이 만들어져요."; return null; }
                if (sec != QrMaker.WifiOpen && pass.Length == 0) { error = "비밀번호를 입력하세요. 비밀번호가 없는 와이파이라면 보안 방식을 '비밀번호 없음'으로 바꾸세요."; return null; }
                if (sec == QrMaker.WifiWpa && pass.Length < 8) { error = "WPA 비밀번호는 8자 이상이에요. 공유기 비밀번호를 다시 확인해 주세요."; return null; }
                return QrMaker.BuildWifi(ssid, pass, sec, false);
            }
            var text = _txtContent.Text.Trim();
            if (text.Length == 0) { error = "링크나 글자를 입력하면 QR이 만들어져요."; return null; }
            return text;
        }

        private void Regenerate()
        {
            string error;
            var content = BuildContent(out error);
            if (content == null)
            {
                ShowResult(null, null, error, false);
                return;
            }

            var result = QrMaker.Render(content, SelectedSize, _txtCaption.Text);
            if (result.Image == null)
            {
                ShowResult(null, content, result.Error, false);
                return;
            }

            bool verified = QrMaker.Verify(result.Image, content);
            ShowResult(result.Image, content, null, verified);
        }

        private void ShowResult(Bitmap image, string content, string message, bool verified)
        {
            var old = _current;
            _current = image;
            _currentContent = content;
            _preview.Image = image;
            if (old != null) old.Dispose();

            bool ok = image != null;
            _btnCopy.Enabled = ok;
            _btnSave.Enabled = ok;
            _btnFloat.Enabled = ok;

            if (!ok)
            {
                _lblStatus.ForeColor = Theme.TextMuted;
                _lblStatus.Text = message ?? string.Empty;
                _lblSizeInfo.Text = string.Empty;
                return;
            }

            _lblSizeInfo.Text = "실제 크기: " + image.Width + " × " + image.Height + " px";
            if (verified)
            {
                _lblStatus.ForeColor = Theme.Success;
                _lblStatus.Text = "✔ 정상 작동 확인\n만든 QR을 다시 읽어 보니 입력한 내용과 같아요.";
            }
            else
            {
                _lblStatus.ForeColor = Theme.WarnText;
                _lblStatus.Text = "⚠ 만든 QR을 다시 읽지 못했어요. 내용을 조금 줄이거나 크기를 키워 보세요.";
            }
        }

        private void CopyImage()
        {
            if (_current == null) return;
            try
            {
                var data = new DataObject();
                data.SetData(DataFormats.Bitmap, true, new Bitmap(_current));          // 한글·PPT 등 (DIB)
                data.SetData("PNG", false, new MemoryStream(QrMaker.ToPng(_current)));  // 카카오톡·브라우저 등 (PNG)
                Clipboard.SetDataObject(data, true, 5, 100);
                _btnCopy.Text = "복사했어요 ✓  이제 Ctrl+V";
                _feedback.Stop();
                _feedback.Start();
            }
            catch
            {
                MessageBox.Show(FindForm(), "지금은 복사할 수 없어요. 잠시 후 다시 눌러 보세요.",
                    MainForm.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        /// <summary>저장하지 않고 화면 맨 위에 바로 띄운다.</summary>
        private void FloatImage()
        {
            // 글자를 고치자마자 눌러도 옛 QR이 뜨지 않게 먼저 새로 만든다
            if (_debounce.Enabled) { _debounce.Stop(); Regenerate(); }
            if (_current == null) return;
            FloatingQr.Popup(_currentContent, _txtCaption.Text, SelectedSize, Screen.FromControl(this));
        }

        private void SaveImage()
        {
            if (_current == null) return;
            using (var dlg = new SaveFileDialog
            {
                Title = "QR 그림 저장",
                Filter = "PNG 그림 (*.png)|*.png",
                DefaultExt = "png",
                AddExtension = true,
                FileName = QrMaker.SuggestFileName(_currentContent, IsWifi, _txtSsid.Text),
            })
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    File.WriteAllBytes(dlg.FileName, QrMaker.ToPng(_current));
                    _lblStatus.ForeColor = Theme.Success;
                    _lblStatus.Text = "✔ 저장했어요: " + Path.GetFileName(dlg.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(FindForm(), "저장하지 못했어요.\n\n" + ex.Message,
                        MainForm.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_debounce != null) _debounce.Dispose();
                if (_feedback != null) _feedback.Dispose();
                if (_current != null) _current.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
