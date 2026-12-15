using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace QrBarogagi
{
    /// <summary>
    /// 결과 목록에 들어가는 카드 하나.
    /// [종류 · 출처]  /  내용(도메인 굵게)  /  경고  /  [열기] [복사]
    /// </summary>
    public class ResultCard : Panel
    {
        private readonly TableLayoutPanel _layout;
        private RichTextBox _contentBox;
        private Label _warningLabel;
        private Button _btnCopy;
        private Timer _copyTimer;
        private string _copyText;

        private ResultCard()
        {
            BackColor = Theme.Surface;
            Padding = new Padding(18, 14, 18, 14);
            Margin = new Padding(0, 0, 0, 10);
            DoubleBuffered = true;
            ResizeRedraw = true;

            _layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
            };
            _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _layout.SizeChanged += (s, e) => UpdateHeight();
            Controls.Add(_layout);
            Resize += (s, e) => ApplyWidthConstraints();
        }

        public static ResultCard ForContent(QrContent content, string source)
        {
            var card = new ResultCard();
            card.BuildContent(content, source);
            return card;
        }

        public static ResultCard ForFailure(string source, string message, string hint)
        {
            var card = new ResultCard();
            card.BackColor = Theme.CardMuted;
            card.BuildFailure(source, message, hint);
            return card;
        }

        // ---------- 내용 카드 ----------

        private void BuildContent(QrContent content, string source)
        {
            _copyText = content.CopyText;

            AddRow(MakeMutedLabel(content.KindLabel + "  ·  " + source));

            _contentBox = new RichTextBox
            {
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.TextMain,
                Font = Theme.InputContent,
                DetectUrls = false,      // 자동 링크 금지: 반드시 [열기] 버튼으로만 이동
                ScrollBars = RichTextBoxScrollBars.None,
                WordWrap = true,
                Multiline = true,
                TabStop = false,
                Cursor = Cursors.IBeam,
                Margin = new Padding(0, 6, 0, 0),
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Height = 30,
            };
            _contentBox.ContentsResized += (s, e) =>
            {
                int h = e.NewRectangle.Height + 4;
                if (_contentBox.Height != h) _contentBox.Height = h;
            };
            _contentBox.Text = content.DisplayText;
            if (content.HighlightStart >= 0 && content.HighlightLength > 0
                && content.HighlightStart + content.HighlightLength <= _contentBox.TextLength)
            {
                _contentBox.Select(content.HighlightStart, content.HighlightLength);
                _contentBox.SelectionFont = Theme.InputContentBold;
                _contentBox.SelectionColor = Theme.AccentText;
                _contentBox.Select(0, 0);
            }
            AddRow(_contentBox);

            if (content.Kind == ContentKind.Url && !string.IsNullOrEmpty(content.DisplayHost))
            {
                AddRow(MakeMutedLabel("이동할 사이트: " + content.DisplayHost));
            }

            if (content.Warnings.Count > 0)
            {
                _warningLabel = new SmoothLabel
                {
                    AutoSize = true,
                    Text = "⚠ 주의 · " + string.Join("\n⚠ 주의 · ", content.Warnings),
                    Font = Theme.Body,
                    ForeColor = Theme.WarnText,
                    BackColor = Theme.WarnBack,
                    Padding = new Padding(10, 8, 10, 8),
                    Margin = new Padding(0, 8, 0, 0),
                    Anchor = AnchorStyles.Left | AnchorStyles.Right,
                };
                AddRow(_warningLabel);
            }

            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 10, 0, 0),
                BackColor = Color.Transparent,
            };
            if (content.CanOpen)
            {
                var btnOpen = Theme.MakeButton("열기", true);
                btnOpen.Click += (s, e) => OpenInBrowser(content.Uri);
                buttons.Controls.Add(btnOpen);
            }
            _btnCopy = Theme.MakeButton("복사", false);
            _btnCopy.Click += (s, e) => CopyToClipboard();
            buttons.Controls.Add(_btnCopy);
            AddRow(buttons);

            ApplyWidthConstraints();
        }

        // ---------- 실패 카드 ----------

        private void BuildFailure(string source, string message, string hint)
        {
            AddRow(MakeMutedLabel(source));
            var title = new SmoothLabel
            {
                AutoSize = true,
                Text = message,
                Font = Theme.ContentBold,
                ForeColor = Theme.TextMain,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 6, 0, 0),
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
            };
            AddRow(title);
            if (!string.IsNullOrEmpty(hint))
            {
                _warningLabel = new SmoothLabel
                {
                    AutoSize = true,
                    Text = hint,
                    Font = Theme.Body,
                    ForeColor = Theme.TextMuted,
                    BackColor = Color.Transparent,
                    Margin = new Padding(0, 4, 0, 0),
                    Anchor = AnchorStyles.Left | AnchorStyles.Right,
                };
                AddRow(_warningLabel);
            }
            ApplyWidthConstraints();
        }

        // ---------- 공통 ----------

        private Label MakeMutedLabel(string text)
        {
            return new SmoothLabel
            {
                AutoSize = true,
                Text = text,
                Font = Theme.Small,
                ForeColor = Theme.TextMuted,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 0),
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
            };
        }

        private void AddRow(Control c)
        {
            _layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _layout.Controls.Add(c, 0, _layout.RowCount);
            _layout.RowCount++;
        }

        private bool _applyingWidth;

        // 너비가 바뀌면 글자 줄바꿈 폭을 다시 정한다. (값이 실제로 바뀔 때만 건드려서 되부름 반복을 막는다)
        private void ApplyWidthConstraints()
        {
            if (_applyingWidth) return;
            int w = ClientSize.Width - Padding.Horizontal;
            if (w < 50) return;
            _applyingWidth = true;
            try
            {
                foreach (Control c in _layout.Controls)
                {
                    var lbl = c as Label;
                    if (lbl == null) continue;
                    var max = new Size(w - lbl.Margin.Horizontal, 0);
                    if (lbl.MaximumSize != max) lbl.MaximumSize = max;
                }
                if (_contentBox != null)
                {
                    int cw = w - _contentBox.Margin.Horizontal;
                    if (_contentBox.Width != cw) _contentBox.Width = cw;
                }
            }
            finally
            {
                _applyingWidth = false;
            }
        }

        private void UpdateHeight()
        {
            int h = _layout.Height + Padding.Vertical;
            if (Height != h) Height = h;
        }

        // 모서리가 둥근 카드: 바깥은 창 바탕색, 안쪽은 카드색으로 칠하고 얇은 테두리를 두른다
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Background);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.RoundedRect(r, Theme.CardRadius))
            using (var brush = new SolidBrush(BackColor))
            using (var pen = new Pen(Theme.Border))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
        }

        private void OpenInBrowser(Uri uri)
        {
            if (uri == null) return;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return;
            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), "브라우저를 열지 못했어요.\n\n" + ex.Message,
                    MainForm.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CopyToClipboard()
        {
            try
            {
                Clipboard.SetDataObject(_copyText ?? string.Empty, true, 5, 100);
                _btnCopy.Text = "복사했어요 ✓";
                if (_copyTimer == null)
                {
                    _copyTimer = new Timer { Interval = 1500 };
                    _copyTimer.Tick += (s, e) => { _copyTimer.Stop(); _btnCopy.Text = "복사"; };
                }
                _copyTimer.Stop();
                _copyTimer.Start();
            }
            catch
            {
                MessageBox.Show(FindForm(), "지금은 복사할 수 없어요. 잠시 후 다시 눌러 보세요.",
                    MainForm.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _copyTimer != null) _copyTimer.Dispose();
            base.Dispose(disposing);
        }
    }
}
