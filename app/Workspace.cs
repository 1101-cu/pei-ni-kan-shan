using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Kanshan
{
    internal sealed partial class MainWindow
    {
        private readonly Panel[] pages = new Panel[PageTitles.Length];
        private readonly ShanshuiNavButton[] navigation = new ShanshuiNavButton[PageTitles.Length];
        private Label pageTitle, pageDescription, connectionLabel;
        private Label workflowHint;
        private Action<string> seedIdea;
        private Action<string> sendToDispatch;
        private Action<string> sendToReview;
        private Action refreshDispatchConnections;
        private string roundtableTopic;
        private Func<Role> currentHost;

        private static readonly string[] PageTitles = { "围读", "深夜圆桌", "Idea 开源社区", "桌宠与日记", "模型分配师" };
        private static readonly string[] PageDescriptions = {
            "1 分析草稿　2 选一句　3 应用改写　4 查知乎参考",
            "确认议题、开桌、生成纪要，再把下一步交给桌宠。",
            "像 GitHub 一样开源创意：发布仓库、Fork 派生、知乎式 Issue 讨论与 PR 共创合并，打破创意垄断。",
            "交给看山一件事，偶尔写下内心想法，下次回来接着做。",
            "输入任务，查看岗位分工、模型选择、Token 用量和最终结果。"
        };

        private void ConfigureWorkspace()
        {
            Text = "陪你看山";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Microsoft YaHei UI", 10);
            BackColor = Palette.Paper;
            var work = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(1220, work.Width - 65), Math.Min(775, work.Height - 90));
            MinimumSize = new Size(900, 595);
            KeyPreview = true;

            var window = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            window.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 218));
            window.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            window.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(window);

            var rail = Palette.Stack(navigation.Length + 4);
            rail.BackColor = Palette.Forest;
            rail.Padding = new Padding(16, 20, 16, 17);
            rail.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(Palette.Line, 1f))
                    e.Graphics.DrawLine(pen, rail.Width - 1, 0, rail.Width - 1, rail.Height);
            };
            rail.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            rail.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            for (int i = 0; i < navigation.Length; i++) rail.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            rail.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            rail.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            window.Controls.Add(rail, 0, 0);

            var mascot = new PictureBox { Image = Palette.Art("avatar.png"), Width = 68, Height = 64, BackColor = Color.Transparent,
                Anchor = AnchorStyles.Left | AnchorStyles.Top, SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(6, 2, 0, 0),
                AccessibleName = "刘看山" };
            var wordmark = Palette.Stack(2);
            wordmark.AutoSize = true;
            wordmark.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            wordmark.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            wordmark.Margin = new Padding(6, 2, 0, 10);
            var brandTitle = Palette.Label("陪你看山", 15, true);
            brandTitle.ForeColor = Palette.Bright;
            brandTitle.Font = Palette.Serif(15f, true);
            brandTitle.Margin = new Padding(0, 0, 0, 2);
            var brandSub = Palette.Label("静听远山回响", 9, false);
            brandSub.ForeColor = Palette.RailText;
            brandSub.Margin = Padding.Empty;
            wordmark.Controls.Add(brandTitle, 0, 0);
            wordmark.Controls.Add(brandSub, 0, 1);
            rail.Controls.Add(mascot, 0, 0);
            rail.Controls.Add(wordmark, 0, 1);
            FormClosed += delegate { mascot.Image.Dispose(); };

            var navigationTips = new ToolTip();
            FormClosed += delegate { navigationTips.Dispose(); };
            for (int i = 0; i < navigation.Length; i++)
            {
                int index = i;
                var button = new ShanshuiNavButton { Text = PageTitles[i], AccessibleName = PageTitles[i] };
                button.Click += delegate { OpenPage(index); };
                navigationTips.SetToolTip(button, "Ctrl+" + (index + 1));
                navigation[i] = button;
                rail.Controls.Add(button, 0, i + 2);
            }

            connectionLabel = Palette.Label("", 9, false);
            connectionLabel.ForeColor = Palette.RailText;
            connectionLabel.Margin = new Padding(8, 0, 0, 4);
            connectionLabel.MaximumSize = new Size(152, 0);
            rail.Controls.Add(connectionLabel, 0, navigation.Length + 3);
            RefreshConnectionLabel();

            var content = Palette.Stack(3);
            content.BackColor = Palette.Paper;
            content.Padding = new Padding(24, 16, 24, 18);
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            window.Controls.Add(content, 1, 0);
            var header = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Color.Transparent };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var text = Palette.Stack(2);
            text.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            text.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            pageTitle = Palette.Label("", 22, true);
            pageTitle.Font = Palette.Serif(22f, true);
            pageTitle.ForeColor = Palette.Ink;
            pageTitle.Margin = new Padding(0, 1, 0, 4);
            pageDescription = Palette.Label("", 9, false);
            text.Controls.Add(pageTitle, 0, 0);
            text.Controls.Add(pageDescription, 0, 1);
            header.Controls.Add(text, 0, 0);
            var settings = Palette.Button("连接设置", false);
            settings.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            settings.Margin = new Padding(10, 8, 0, 0);
            settings.Click += delegate { EditConnections(); };
            header.Controls.Add(settings, 1, 0);
            content.Controls.Add(header, 0, 0);

            workflowHint = Palette.Label("输入任务  ·  围读理解  ·  带走一句  ·  共创或圆桌  ·  桌宠跟进  ·  模型交付", 9, false);
            workflowHint.ForeColor = Palette.Moss;
            workflowHint.Margin = new Padding(2, 0, 0, 4);
            content.Controls.Add(workflowHint, 0, 1);

            var stage = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Palette.Paper };
            pages[0] = BuildReview();
            pages[1] = BuildRoundtable();
            pages[2] = BuildIdeas();
            pages[3] = BuildDiary();
            pages[4] = BuildDispatch();
            foreach (var page in pages)
            {
                page.Dock = DockStyle.Fill;
                page.Visible = false;
                stage.Controls.Add(page);
            }
            content.Controls.Add(stage, 0, 2);
            Palette.Apply(this);
            OpenPage(0);
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (!e.Control || e.Alt || e.Shift || e.KeyCode < Keys.D1 || e.KeyCode > Keys.D5) return;
                OpenPage(e.KeyCode - Keys.D1);
                e.SuppressKeyPress = true;
            };
        }

        private static Panel Page(string name)
        {
            return new ShanshuiPanel { AccessibleName = name + "工作区", BackColor = Palette.Paper, Padding = new Padding(18), Margin = Padding.Empty };
        }

        private void RefreshConnectionLabel()
        {
            connectionLabel.Text = connections.HasModel ? "● 模型已连接\r\n" + connections.Model : "● 本地静默模式\r\n等待连接";
            connectionLabel.ForeColor = connections.HasModel ? Palette.Moss : Palette.Muted;
            if (refreshDispatchConnections != null) refreshDispatchConnections();
        }

        internal void OpenPage(int index)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                bool active = i == index;
                pages[i].Visible = active;
                navigation[i].Active = active;
            }
            pages[index].BringToFront();
            pageTitle.Text = PageTitles[index];
            pageDescription.Text = PageDescriptions[index];
            if (index == 3) RefreshDiary();
        }

        internal void CapturePromoPages(string outDir)
        {
            // 1. 围读：填入示例并填充本地围读反馈，保证画面内容饱满
            OpenPage(0);
            var reviewResult = ReadingRoom.LocalReview(ReadingRoom.Sample);
            foreach (Control c in AllControls(pages[0]))
            {
                if (c.AccessibleName == "草稿" && c is TextBox)
                {
                    var tb = (TextBox)c;
                    tb.Text = ReadingRoom.Sample;
                    tb.Select(0, ReadingRoom.Sample.IndexOf('。') + 1);
                }
                else if (c.AccessibleName == "围读反馈" && c is RichTextBox) RenderReviewFeedback((RichTextBox)c, reviewResult.Text);
                else if (c.AccessibleName == "改写建议" && c is ComboBox)
                {
                    var cb = (ComboBox)c;
                    cb.Items.Clear();
                    foreach (var edit in reviewResult.Edits) cb.Items.Add(edit);
                    if (cb.Items.Count > 0) cb.SelectedIndex = 0;
                }
                else if (c.AccessibleName == "围读风险指标" && c is Label)
                {
                    c.Text = "击穿风险：" + reviewResult.Risk + "   |   记忆点：" + reviewResult.Hook + "   |   表达温度：" + reviewResult.Warmth;
                    c.Visible = true;
                }
                else if (c.AccessibleName == "知乎检索对应原句" && c is Label)
                    c.Text = "检索对应原句 · 「" + Preview(reviewResult.Focus, 42) + "」";
                else if (c.AccessibleName == "知乎搜索词" && c is TextBox) ((TextBox)c).Text = "实习 岗位匹配 公司名气 面试";
                else if (c.AccessibleName == "知乎参考链接" && c is FlowLayoutPanel) ShowZhihuFallbackLinks((FlowLayoutPanel)c, "实习 岗位匹配 公司名气 面试", false);
                else if (c is FlowLayoutPanel && c.Controls.Count == 5 && c.Controls[0] is Button && c.Controls[0].Text == "温") c.Enabled = true;
            }
            SavePageBitmap(Path.Combine(outDir, "review.png"));

            // 2. 深夜圆桌：填入真实有温度的对话，告别空文本框
            OpenPage(1);
            foreach (Control c in AllControls(pages[1]))
            {
                if (c.AccessibleName == "圆桌对话" && c is RichTextBox)
                {
                    var rtb = (RichTextBox)c;
                    rtb.Clear();
                    AppendRoundtableLine(rtb, "温：", "嗯，我在。想从哪儿说都行。", Palette.Moss, false);
                    AppendRoundtableLine(rtb, "你：", "我第一次实习只看了大厂名气，入职后才发现每天都在整理表格，有点迷茫。", Palette.Ink, true);
                    AppendRoundtableLine(rtb, "温：", "这种落差挺消耗人的——奔着想学的方向去，结果每天在重复琐事。你当时最在意的是没学到东西，还是觉得这段经历不好写进简历？", Palette.Moss, true);
                    AppendRoundtableLine(rtb, "你：", "都有吧，更怕三个月下来除了做表，什么真正拿得出手的作品都没攒下。", Palette.Ink, true);
                    AppendRoundtableLine(rtb, "温：", "我找到一位也在聊「第一份实习与预期落差」的朋友。如果你愿意，我们可以只分享这个议题，开一桌双人圆桌；聊开了我就退到幕后，结束时帮你留一份下一步纪要。", Palette.Moss, true);
                }
            }
            SavePageBitmap(Path.Combine(outDir, "roundtable.png"));

            // 3. Idea 开源社区
            OpenPage(2);
            SavePageBitmap(Path.Combine(outDir, "ideas.png"));

            // 4. 桌宠与日记
            OpenPage(3);
            SavePageBitmap(Path.Combine(outDir, "pet.png"));

            // 5. 模型分配师（自动运行一次模拟，展示柱状对比图与完整回执）
            OpenPage(4);
            foreach (Control c in AllControls(pages[4]))
            {
                var tc = c as TabControl;
                if (tc != null && tc.AccessibleName == "模型分配模式" && tc.TabPages.Count > 1)
                    tc.SelectedIndex = 1;
            }
            foreach (Control c in AllControls(pages[4]))
            {
                if (c is Button && c.Text == "运行分工模拟") ((Button)c).PerformClick();
            }
            SavePageBitmap(Path.Combine(outDir, "dispatch.png"));
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct RichRect { public int Left, Top, Right, Bottom; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct CharRange { public int cpMin, cpMax; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct FormatRange { public IntPtr hdc, hdcTarget; public RichRect rc, rcPage; public CharRange chrg; }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref FormatRange lParam);

        private void SavePageBitmap(string path)
        {
            PerformLayout();
            Refresh();
            Application.DoEvents();
            using (var bmp = new Bitmap(ClientSize.Width, ClientSize.Height))
            {
                foreach (Control c in Controls)
                    c.DrawToBitmap(bmp, c.Bounds);
                using (var g = Graphics.FromImage(bmp))
                {
                    foreach (Control c in AllControls(this))
                    {
                        var rtb = c as RichTextBox;
                        if (rtb == null || !rtb.Visible || rtb.Width <= 4 || rtb.Height <= 4) continue;
                        Point loc = PointToClient(rtb.PointToScreen(Point.Empty));
                        var rect = new Rectangle(loc.X + 2, loc.Y + 2, rtb.ClientSize.Width - 4, rtb.ClientSize.Height - 4);
                        using (var fill = new SolidBrush(rtb.BackColor)) g.FillRectangle(fill, rect);
                        double twipsPerPxX = 1440.0 / g.DpiX;
                        double twipsPerPxY = 1440.0 / g.DpiY;
                        var rc = new RichRect
                        {
                            Left = (int)((rect.Left + 4) * twipsPerPxX),
                            Top = (int)((rect.Top + 4) * twipsPerPxY),
                            Right = (int)((rect.Right - 4) * twipsPerPxX),
                            Bottom = (int)((rect.Bottom - 4) * twipsPerPxY)
                        };
                        IntPtr hdc = g.GetHdc();
                        try
                        {
                            var fr = new FormatRange
                            {
                                hdc = hdc, hdcTarget = hdc, rc = rc, rcPage = rc,
                                chrg = new CharRange { cpMin = 0, cpMax = rtb.TextLength }
                            };
                            SendMessage(rtb.Handle, 0x0439, new IntPtr(1), ref fr);
                        }
                        finally { g.ReleaseHdc(hdc); }
                    }
                }
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        private static System.Collections.Generic.IEnumerable<Control> AllControls(Control root)
        {
            foreach (Control c in root.Controls)
            {
                yield return c;
                foreach (Control child in AllControls(c)) yield return child;
            }
        }

        private void ShowRoundtableDemo()
        {
            string topic = roundtableTopic;
            roundtableTopic = null;
            using (var demo = new RoundtableDemo(currentHost(), topic, online, connections))
                if (demo.ShowDialog(this) == DialogResult.OK && demo.FollowUp != null) EditFollowUp(demo.FollowUp);
        }
    }
}
