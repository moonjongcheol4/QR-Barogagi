using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QrBarogagi
{
    /// <summary>
    /// 메인 창: 큰 입력 영역(끌어다 놓기 / Ctrl+V) + 버튼 3개 + 결과 목록 + 상태 표시줄
    /// </summary>
    public class MainForm : Form
    {
        private class ImageJob
        {
            public Bitmap Image;
            public string Source;
            public string Error;
        }

        private Panel _dropZone;
        private Label _dropMain, _dropSub;
        private Button _btnFile, _btnScreen, _btnClear;
        private Label _resultsHeader, _emptyLabel, _statusLabel;
        private FlowLayoutPanel _resultsPanel;
        private readonly Queue<ImageJob> _queue = new Queue<ImageJob>();
        private bool _working;
        private bool _dragOver;
        private int _resultCount;

        private const string FailMessage = "QR 코드를 찾지 못했어요.";
        private const string FailHint = "QR이 화면에 더 크게 나오도록 캡처하거나, 더 선명한 사진으로 다시 해 보세요. "
                                        + "QR 주변에 여백이 조금 있으면 더 잘 읽혀요.";

        public MainForm()
        {
            Text = "QR 바로 가기";
            Font = Theme.Body;
            ForeColor = Theme.TextMain;
            BackColor = Color.White;
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(820, 660);
            MinimumSize = new Size(700, 640);
            KeyPreview = true;
            AllowDrop = true;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();
            HookDragDrop(this);
            UpdateEmptyState();
            SetStatus("준비됐어요. QR 사진을 끌어다 놓거나 Ctrl+V로 붙여넣으세요.");
        }

        // ================= 화면 구성 =================

        // 탭: 0 = QR 읽기, 1 = QR 만들기
        private Button _tabRead, _tabMake;
        private Panel _readerPage;
        private MakerPanel _makerPage;
        private int _activeTab;

        private void BuildUi()
        {
            // 전체 틀: [탭 머리] / [내용]
            var shell = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = Padding.Empty,
            };
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Controls.Add(shell);

            var tabBar = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(18, 12, 18, 0),
                Margin = Padding.Empty,
                BackColor = Color.White,
            };
            _tabRead = MakeTabButton("QR 읽기");
            _tabMake = MakeTabButton("QR 만들기");
            _tabRead.Click += (s, e) => SelectTab(0);
            _tabMake.Click += (s, e) => SelectTab(1);
            tabBar.Controls.Add(_tabRead);
            tabBar.Controls.Add(_tabMake);
            shell.Controls.Add(tabBar, 0, 0);

            var content = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = Padding.Empty };
            shell.Controls.Add(content, 0, 1);

            _readerPage = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            _makerPage = new MakerPanel { Dock = DockStyle.Fill, Visible = false };
            content.Controls.Add(_readerPage);
            content.Controls.Add(_makerPage);

            // ---- [QR 읽기] 페이지 (기존 화면 그대로) ----
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Padding = new Padding(18, 12, 18, 10),
                BackColor = Color.White,
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 170f));   // 입력 영역
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));         // 버튼
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));         // 결과 제목
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));    // 결과 목록
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));         // 상태 표시줄
            _readerPage.Controls.Add(root);
            UpdateTabStyles();

            // --- 입력 영역 ---
            _dropZone = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 12),
                BackColor = Color.White,
                Cursor = Cursors.Hand,
            };
            typeof(Panel).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(_dropZone, true, null);
            _dropZone.Paint += DropZone_Paint;
            _dropZone.Resize += (s, e) => CenterDropLabels();
            _dropZone.Click += (s, e) => ChooseFiles();

            _dropMain = new Label
            {
                AutoSize = true,
                Text = "여기에 QR 사진을 끌어다 놓거나  Ctrl+V 로 붙여넣으세요",
                Font = Theme.Title,
                ForeColor = Theme.Accent,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
            };
            _dropSub = new Label
            {
                AutoSize = true,
                Text = "화면 캡처: 키보드에서 Win + Shift + S 를 누른 뒤 QR 부분을 드래그하고, 이 창에서 Ctrl + V\n"
                       + "사진 파일(PNG, JPG, BMP, GIF)은 여러 장을 한꺼번에 넣어도 돼요.  클릭하면 파일을 고를 수 있어요.",
                Font = Theme.Body,
                ForeColor = Theme.TextMuted,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
            };
            _dropMain.Click += (s, e) => ChooseFiles();
            _dropSub.Click += (s, e) => ChooseFiles();
            _dropZone.Controls.Add(_dropMain);
            _dropZone.Controls.Add(_dropSub);
            root.Controls.Add(_dropZone, 0, 0);

            // --- 버튼 줄 ---
            var buttonRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                Margin = new Padding(0, 0, 0, 14),
                BackColor = Color.White,
            };
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var leftButtons = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight, WrapContents = true,
                Margin = Padding.Empty, BackColor = Color.White,
            };
            _btnFile = Theme.MakeButton("파일 선택…", true);
            _btnFile.Click += (s, e) => ChooseFiles();
            _btnScreen = Theme.MakeButton("화면에서 바로 찾기", true);
            _btnScreen.Click += async (s, e) => await CaptureScreenAsync();
            leftButtons.Controls.Add(_btnFile);
            leftButtons.Controls.Add(_btnScreen);

            _btnClear = Theme.MakeButton("목록 지우기", false);
            _btnClear.Margin = Padding.Empty;
            _btnClear.Click += (s, e) => ClearResults();

            buttonRow.Controls.Add(leftButtons, 0, 0);
            buttonRow.Controls.Add(_btnClear, 1, 0);
            root.Controls.Add(buttonRow, 0, 1);

            // --- 결과 제목 ---
            _resultsHeader = new Label
            {
                AutoSize = true,
                Text = "인식 결과",
                Font = Theme.Header,
                ForeColor = Theme.TextMain,
                Margin = new Padding(0, 0, 0, 6),
            };
            root.Controls.Add(_resultsHeader, 0, 2);

            // --- 결과 목록 ---
            _resultsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 8),
                Padding = new Padding(0, 0, 0, 0),
            };
            // ClientSizeChanged 대신 Resize를 쓴다: 스크롤바가 생겼다 사라졌다 하며 서로를 되부르는 무한 반복을 막기 위해
            _resultsPanel.Resize += (s, e) => ResizeCards();
            _emptyLabel = new Label
            {
                AutoSize = true,
                Text = "아직 인식한 QR이 없어요.\n인식한 주소는 자동으로 열리지 않아요. 주소를 확인한 뒤 [열기] 버튼을 눌러야 이동해요.",
                Font = Theme.Body,
                ForeColor = Theme.TextMuted,
                Margin = new Padding(2, 6, 0, 0),
            };
            _resultsPanel.Controls.Add(_emptyLabel);
            root.Controls.Add(_resultsPanel, 0, 3);

            // --- 상태 표시줄 ---
            var statusRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 3,
                Margin = Padding.Empty,
                BackColor = Color.White,
            };
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _statusLabel = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Height = 24,
                Font = Theme.Small,
                ForeColor = Theme.TextMain,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 4, 0, 0),
                Dock = DockStyle.Fill,
            };
            _privacyLabel = new Label
            {
                AutoSize = true,
                Text = "인터넷 없이 동작하며, 사진과 링크를 어디에도 저장·전송하지 않아요.",
                Font = Theme.Small,
                ForeColor = Theme.TextMuted,
                Margin = new Padding(12, 4, 0, 0),
                Anchor = AnchorStyles.Right,
            };
            var versionLabel = new Label
            {
                AutoSize = true,
                Text = "v" + AppVersion,
                Font = Theme.Small,
                ForeColor = Theme.TextMuted,
                Margin = new Padding(12, 4, 0, 0),
                Anchor = AnchorStyles.Right,
            };
            statusRow.Controls.Add(_statusLabel, 0, 0);
            statusRow.Controls.Add(_privacyLabel, 1, 0);
            statusRow.Controls.Add(versionLabel, 2, 0);
            root.Controls.Add(statusRow, 0, 4);
        }

        /// <summary>프로그램 버전 (csproj의 Version 값). 예: 1.1.0</summary>
        public static string AppVersion
        {
            get
            {
                try
                {
                    var v = System.Diagnostics.FileVersionInfo.GetVersionInfo(typeof(MainForm).Assembly.Location);
                    return v.FileMajorPart + "." + v.FileMinorPart + "." + v.FileBuildPart;
                }
                catch { return "?"; }
            }
        }

        private Label _privacyLabel;

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // 창이 좁을 때는 상태 문구가 잘리지 않도록 개인정보 안내를 숨긴다
            if (_privacyLabel != null) _privacyLabel.Visible = ClientSize.Width >= 800;
        }

        private static Button MakeTabButton(string text)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(22, 8, 22, 8),
                MinimumSize = new Size(170, 46),
                FlatStyle = FlatStyle.Flat,
                Font = Theme.Header,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                Margin = new Padding(0, 0, 8, 0),
                TabStop = false,
            };
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private void SelectTab(int index)
        {
            _activeTab = index;
            _readerPage.Visible = index == 0;
            _makerPage.Visible = index == 1;
            UpdateTabStyles();
            if (index == 1) _makerPage.FocusInput();
            else ActiveControl = null;
        }

        private void UpdateTabStyles()
        {
            StyleTab(_tabRead, _activeTab == 0);
            StyleTab(_tabMake, _activeTab == 1);
        }

        private static void StyleTab(Button b, bool selected)
        {
            if (selected)
            {
                b.BackColor = Theme.Accent;
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderColor = Theme.Accent;
                b.FlatAppearance.MouseOverBackColor = Theme.Accent;
                b.FlatAppearance.MouseDownBackColor = Theme.Accent;
            }
            else
            {
                b.BackColor = Color.White;
                b.ForeColor = Theme.Accent;
                b.FlatAppearance.BorderColor = Theme.AccentBorder;
                b.FlatAppearance.MouseOverBackColor = Theme.AccentLight;
                b.FlatAppearance.MouseDownBackColor = Theme.AccentHover;
            }
        }

        private void DropZone_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = _dropZone.ClientRectangle;
            r.Inflate(-2, -2);
            using (var path = RoundedRect(r, 14))
            using (var brush = new SolidBrush(_dragOver ? Theme.AccentHover : Theme.AccentLight))
            using (var pen = new Pen(_dragOver ? Theme.Accent : Theme.AccentBorder, 2f) { DashStyle = DashStyle.Dash })
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void CenterDropLabels()
        {
            if (_dropMain == null) return;
            int w = _dropZone.ClientSize.Width, h = _dropZone.ClientSize.Height;
            _dropMain.MaximumSize = new Size(w - 40, 0);
            _dropSub.MaximumSize = new Size(w - 40, 0);
            int total = _dropMain.Height + 10 + _dropSub.Height;
            int top = Math.Max(8, (h - total) / 2);
            _dropMain.Location = new Point((w - _dropMain.Width) / 2, top);
            _dropSub.Location = new Point((w - _dropSub.Width) / 2, top + _dropMain.Height + 10);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            CenterDropLabels();
            ResizeCards();
            ActiveControl = null; // 첫 버튼에 점선 테두리가 생기지 않도록
        }

        // ================= 입력: 키보드 / 끌어다 놓기 / 파일 / 화면 =================

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // [QR 읽기] 탭에서만 가로챈다. [QR 만들기] 탭에서는 입력칸에 글자를 붙여넣어야 하므로 그대로 둔다.
            if (_activeTab == 0)
            {
                if (keyData == (Keys.Control | Keys.V) || keyData == (Keys.Shift | Keys.Insert))
                {
                    PasteFromClipboard();
                    return true;
                }
                if (keyData == (Keys.Control | Keys.O))
                {
                    ChooseFiles();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void HookDragDrop(Control c)
        {
            c.AllowDrop = true;
            c.DragEnter += OnDragEnter;
            c.DragOver += OnDragEnter;
            c.DragLeave += OnDragLeave;
            c.DragDrop += OnDragDrop;
            foreach (Control child in c.Controls)
                HookDragDrop(child);
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Bitmap)
                || e.Data.GetDataPresent("PNG"))
            {
                e.Effect = DragDropEffects.Copy;
                if (!_dragOver) { _dragOver = true; _dropZone.Invalidate(); }
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void OnDragLeave(object sender, EventArgs e)
        {
            if (_dragOver) { _dragOver = false; _dropZone.Invalidate(); }
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            _dragOver = false;
            _dropZone.Invalidate();
            Activate();
            if (_activeTab != 0) SelectTab(0); // 그림을 떨어뜨리면 읽기 탭으로

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) { EnqueueFiles(files); return; }
            }
            var bmp = ExtractImage(e.Data);
            if (bmp != null) { Enqueue(new ImageJob { Image = bmp, Source = "끌어다 놓은 그림 · " + Now() }); return; }
            SetStatus("그림이나 사진 파일만 넣을 수 있어요.");
        }

        private void PasteFromClipboard()
        {
            IDataObject data;
            try { data = Clipboard.GetDataObject(); }
            catch { SetStatus("클립보드를 읽을 수 없어요. 잠시 후 다시 해 보세요."); return; }
            if (data == null) { SetStatus("붙여넣을 내용이 없어요."); return; }

            if (data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) { EnqueueFiles(files); return; }
            }
            var bmp = ExtractImage(data);
            if (bmp != null) { Enqueue(new ImageJob { Image = bmp, Source = "붙여넣기 · " + Now() }); return; }

            SetStatus("붙여넣을 사진이 없어요. 먼저 Win + Shift + S 로 화면을 캡처하거나, 사진을 복사한 뒤 Ctrl+V를 누르세요.");
        }

        /// <summary>클립보드/드래그 데이터에서 그림을 꺼낸다. 투명도가 보존되는 PNG 형식을 먼저 시도.</summary>
        private static Bitmap ExtractImage(IDataObject data)
        {
            try
            {
                if (data.GetDataPresent("PNG"))
                {
                    var ms = data.GetData("PNG") as MemoryStream;
                    if (ms != null)
                    {
                        ms.Position = 0;
                        using (var img = Image.FromStream(ms))
                            return QrDecoder.Normalize(img);
                    }
                }
            }
            catch { }
            try
            {
                if (data.GetDataPresent(DataFormats.Bitmap))
                {
                    using (var img = data.GetData(DataFormats.Bitmap) as Image)
                        if (img != null) return QrDecoder.Normalize(img);
                }
            }
            catch { }
            try
            {
                if (Clipboard.ContainsImage())
                {
                    using (var img = Clipboard.GetImage())
                        if (img != null) return QrDecoder.Normalize(img);
                }
            }
            catch { }
            return null;
        }

        private void ChooseFiles()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = "QR 사진 선택 (여러 장 가능)",
                Filter = "사진 파일 (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|모든 파일 (*.*)|*.*",
                Multiselect = true,
                CheckFileExists = true,
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    EnqueueFiles(dlg.FileNames);
            }
        }

        private void EnqueueFiles(IEnumerable<string> paths)
        {
            var jobs = new List<ImageJob>();
            foreach (var path in paths)
            {
                var name = Path.GetFileName(path);
                if (Directory.Exists(path))
                {
                    foreach (var f in Directory.GetFiles(path))
                        if (IsImageFile(f)) jobs.Add(LoadJob(f));
                    continue;
                }
                jobs.Add(LoadJob(path));
            }
            if (jobs.Count == 0) { SetStatus("사진 파일을 찾지 못했어요."); return; }
            Enqueue(jobs.ToArray());
        }

        private static bool IsImageFile(string path)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif"
                   || ext == ".tif" || ext == ".tiff";
        }

        private static ImageJob LoadJob(string path)
        {
            var job = new ImageJob { Source = "파일 · " + Path.GetFileName(path) };
            try
            {
                var bytes = File.ReadAllBytes(path);
                using (var ms = new MemoryStream(bytes))
                using (var img = Image.FromStream(ms))
                    job.Image = QrDecoder.Normalize(img);
            }
            catch
            {
                job.Error = "이 파일은 그림으로 열 수 없어요. PNG나 JPG로 저장한 뒤 다시 해 보세요.";
            }
            return job;
        }

        private async Task CaptureScreenAsync()
        {
            if (_working) return;
            // 창을 잠시 숨기고(사라지는 애니메이션이 끝날 때까지 기다린 뒤) 모든 모니터 화면을 찍는다
            var bounds = SystemInformation.VirtualScreen;
            Opacity = 0;
            Hide();
            Bitmap bmp = null;
            try
            {
                await Task.Delay(450);
                bmp = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(bmp))
                    g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            }
            catch (Exception ex)
            {
                if (bmp != null) { bmp.Dispose(); bmp = null; }
                SetStatus("화면을 찍지 못했어요: " + ex.Message);
            }
            finally
            {
                Show();
                Opacity = 1;
                Activate();
            }
            if (bmp != null)
                Enqueue(new ImageJob { Image = bmp, Source = "화면 캡처 · " + Now() });
        }

        // ================= 처리 =================

        private void Enqueue(params ImageJob[] jobs)
        {
            foreach (var j in jobs) _queue.Enqueue(j);
            if (!_working) RunQueueAsync();
        }

        private async void RunQueueAsync()
        {
            _working = true;
            UseWaitCursor = true;
            _btnScreen.Enabled = false;
            SetStatus("QR 코드를 찾는 중…");
            Log("queue start: " + _queue.Count);

            int found = 0, failed = 0, insertAt = 0;
            try
            {
                while (_queue.Count > 0)
                {
                    var job = _queue.Dequeue();
                    Log("job: " + job.Source);
                    if (job.Image == null)
                    {
                        AddCard(ResultCard.ForFailure(job.Source, job.Error ?? FailMessage, null), insertAt++);
                        failed++;
                        continue;
                    }

                    List<string> texts;
                    var image = job.Image;
                    try
                    {
                        texts = await Task.Run(() => QrDecoder.Decode(image));
                        Log("decoded: " + texts.Count);
                    }
                    catch (Exception ex)
                    {
                        Log("decode error: " + ex);
                        texts = new List<string>();
                        job.Error = "그림을 처리하는 중 문제가 생겼어요. (" + ex.Message + ")";
                    }
                    finally
                    {
                        image.Dispose();
                    }

                    if (texts.Count == 0)
                    {
                        AddCard(ResultCard.ForFailure(job.Source, job.Error ?? FailMessage,
                            job.Error == null ? FailHint : null), insertAt++);
                        failed++;
                    }
                    else
                    {
                        foreach (var text in texts)
                        {
                            AddCard(ResultCard.ForContent(QrContent.Analyze(text), job.Source), insertAt++);
                            found++;
                            _resultCount++;
                        }
                    }
                    Log("cards added: " + insertAt);
                }

                if (found > 0 && failed == 0)
                    SetStatus("QR " + found + "개를 찾았어요. 주소를 확인한 뒤 [열기]를 누르세요.");
                else if (found > 0)
                    SetStatus("QR " + found + "개를 찾았고, " + failed + "건은 찾지 못했어요.");
                else
                    SetStatus("QR 코드를 찾지 못했어요. QR이 더 크게 나오도록 캡처해 보세요.");
            }
            catch (Exception ex)
            {
                Log("queue error: " + ex);
                SetStatus("처리 중 문제가 생겼어요: " + ex.Message);
            }
            finally
            {
                _working = false;
                UseWaitCursor = false;
                _btnScreen.Enabled = true;
                UpdateEmptyState();
                Log("queue end");
            }
        }

        /// <summary>
        /// 문제를 찾을 때 쓰는 기록 기능. 환경 변수 QRB_DEBUG 에 파일 경로를 넣고 실행하면
        /// 그 파일에 진행 과정을 적는다. 평소에는 아무것도 하지 않는다.
        /// </summary>
        private static readonly string LogPath = Environment.GetEnvironmentVariable("QRB_DEBUG");

        private static void Log(string message)
        {
            if (string.IsNullOrEmpty(LogPath)) return;
            try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + message + Environment.NewLine); }
            catch { }
        }

        private void AddCard(ResultCard card, int index)
        {
            _resultsPanel.SuspendLayout();
            card.Width = CardWidth();
            _resultsPanel.Controls.Add(card);
            _resultsPanel.Controls.SetChildIndex(card, index);
            _resultsPanel.ResumeLayout();
            _resultsPanel.AutoScrollPosition = new Point(0, 0);
            UpdateEmptyState();
        }

        private int CardWidth()
        {
            // 세로 스크롤바 자리를 항상 비워 둔다 (가로 스크롤바가 생기지 않도록)
            return Math.Max(200, _resultsPanel.Width - SystemInformation.VerticalScrollBarWidth - 6);
        }

        private bool _resizingCards;

        private void ResizeCards()
        {
            if (_resultsPanel == null || _resizingCards) return;
            _resizingCards = true;
            try
            {
                int w = CardWidth();
                foreach (Control c in _resultsPanel.Controls)
                    if (c is ResultCard && c.Width != w) c.Width = w;
                // 안내 문구도 같은 폭 안에서 줄바꿈되게 (안 그러면 가로 스크롤바가 생김)
                if (_emptyLabel != null) _emptyLabel.MaximumSize = new Size(w, 0);
            }
            finally
            {
                _resizingCards = false;
            }
            // 카드가 좁아진 뒤에도 스크롤 범위가 예전 너비로 남는 WinForms 문제 → 다음 차례에 다시 계산
            if (IsHandleCreated) BeginInvoke(new Action(RefreshScrollRange));
        }

        private void RefreshScrollRange()
        {
            if (_resultsPanel == null || _resultsPanel.IsDisposed) return;
            var pos = _resultsPanel.AutoScrollPosition;
            _resultsPanel.SuspendLayout();
            _resultsPanel.AutoScroll = false;
            _resultsPanel.AutoScroll = true;
            _resultsPanel.ResumeLayout(true);
            _resultsPanel.AutoScrollPosition = new Point(-pos.X, -pos.Y);
        }

        private void ClearResults()
        {
            var toRemove = new List<Control>();
            foreach (Control c in _resultsPanel.Controls)
                if (c is ResultCard) toRemove.Add(c);
            foreach (var c in toRemove) { _resultsPanel.Controls.Remove(c); c.Dispose(); }
            _resultCount = 0;
            UpdateEmptyState();
            SetStatus("목록을 지웠어요.");
        }

        private void UpdateEmptyState()
        {
            int cards = 0;
            foreach (Control c in _resultsPanel.Controls) if (c is ResultCard) cards++;
            _emptyLabel.Visible = cards == 0;
            _resultsHeader.Text = _resultCount > 0 ? "인식 결과  (" + _resultCount + "개)" : "인식 결과";
        }

        private void SetStatus(string text)
        {
            _statusLabel.Text = text;
        }

        private static string Now()
        {
            return DateTime.Now.ToString("HH:mm:ss");
        }
    }
}
