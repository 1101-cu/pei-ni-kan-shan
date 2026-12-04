using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace Kanshan
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        private static void EnableDpiAwareness()
        {
            try
            {
                // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4
                if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return;
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
            try { SetProcessDPIAware(); }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            if (args.Length == 1 && args[0] == "--self-test") return CheckFeatures();
            EnableDpiAwareness();
            if (args.Length == 2 && args[0] == "--capture-promo") return CapturePromo(args[1]);
            bool first;
            using (var activate = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Kanshan.Native.Activate"))
            using (var mutex = new Mutex(true, @"Local\Kanshan.Native.Main", out first))
            {
                if (!first) { activate.Set(); return 0; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "KanshanNative", "diary.json");
                using (var main = new MainWindow(new Diary(data)))
                using (var timer = new Timer { Interval = 250 })
                {
                    timer.Tick += delegate
                    {
                        if (!activate.WaitOne(0)) return;
                        main.RestoreFromTray();
                    };
                    timer.Start();
                    Application.Run(main);
                }
            }
            return 0;
        }

        private static int CapturePromo(string outDir)
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Directory.CreateDirectory(outDir);
                string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "KanshanNative", "diary.json");
                using (var main = new MainWindow(new Diary(data), false))
                {
                    main.StartPosition = FormStartPosition.Manual;
                    main.ShowInTaskbar = false;
                    main.Opacity = 0;
                    main.Location = new Point(0, 0);
                    main.ClientSize = new Size(1707, 1044);
                    main.Show();
                    main.CapturePromoPages(outDir);
                }
                return 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(outDir, "capture-error.txt"), ex.ToString());
                return 2;
            }
        }

        private static int CheckFeatures()
        {
            string folder = Path.Combine(Path.GetTempPath(), "KanshanNative-SelfTest-" + Guid.NewGuid());
            string path = Path.Combine(folder, "diary.json");
            try
            {
                // 1. Local reading room review
                string result = ReadingRoom.Review(ReadingRoom.Sample);
                if (!ReadingRoom.Roles.All(role => result.Contains(role.ToString())) || !result.Contains("所有人")) return 1;

                // 2. Local pet reply + crisis safety guard
                if (!PetReplies.Respond("现在几点").Contains("现在是")) return 2;
                if (!CrisisGuard.IsCrisis("我真的不想活了") || CrisisGuard.IsCrisis("今天加班累死了")) return 21;
                if (!PetReplies.Respond("不想活了").Contains("退出角色")) return 22;

                // 3. Diary persistence
                var diary = new Diary(path);
                diary.Add("对话", "测试", "嗯。");
                diary.Add("内心", null, "雨停了。");
                var restored = new Diary(path).Latest();
                if (restored.Length != 2 || !restored.Any(entry => entry.User == "测试")) return 3;

                // 4. All 6 embedded animated GIFs
                string[] gifs = { "idle.gif", "wave.gif", "sleepy.gif", "playful.gif", "working.gif", "thinking.gif" };
                foreach (string gif in gifs)
                {
                    using (var image = Palette.Art(gif))
                        if (image.Width != 320 || !ImageAnimator.CanAnimate(image)) return 4;
                }

                // 5. Desktop task activity accumulation (10s/15s timer intervals + document title evidence)
                var taskActivity = new PetTaskActivity(true);
                DateTime t0 = DateTime.UtcNow.AddSeconds(-45);
                for (int i = 0; i < 4; i++)
                    taskActivity.Record(t0.AddSeconds(i * 15), "VS Code", "Program.cs - Visual Studio Code");
                string evidence;
                string suggestion = taskActivity.Suggest(t0.AddSeconds(45), true, out evidence);
                if (String.IsNullOrEmpty(suggestion) || !suggestion.Contains("Program.cs") ||
                    String.IsNullOrEmpty(evidence) || !evidence.Contains("Program.cs")) return 5;

                // 6. Fuzzy SourceQuote + ParseReview with metrics and punctuation drift
                string sampleJson = "{\"reviews\":[{\"name\":\"温\",\"quote\":\"「找实习时,我认为所有人都应该优先考虑名气大的公司.」\",\"comment\":\"开头语气略绝对。\"}],"
                    + "\"edits\":[{\"original\":\"找实习时,我认为所有人都应该优先考虑名气大的公司.\",\"revision\":\"找实习时，我以前会优先看公司名气。\",\"reason\":\"收窄范围\"}],"
                    + "\"query\":\"实习 公司名气\",\"focus\":\"找实习时，我认为所有人都应该优先考虑名气大的公司。\","
                    + "\"metrics\":{\"risk\":\"偏高\",\"hook\":\"清晰\",\"warmth\":\"有经验感\"}}";
                var parsedReview = OnlineServices.ParseReview(ReadingRoom.Sample, "```json\n" + sampleJson + "\n```");
                if (parsedReview.Edits.Count != 1 || parsedReview.Edits[0].Original != "找实习时，我认为所有人都应该优先考虑名气大的公司。" ||
                    parsedReview.Risk != "偏高") return 6;

                // 7. GitHub-style IdeaRepoStore: create, fork lineage, PR merge & persistence
                var store = new IdeaRepoStore(folder);
                if (store.All().Length < 4) return 7;
                var createdRepo = store.CreateRepo("校园旧书漂流柜", "@小测试", "CC-BY 署名开源（自由复用）", "校园 共享",
                    "## 问题与痛点\r\n教材每学期用完闲置。\r\n## 核心创意\r\n宿舍楼下设扫码漂流柜。\r\n## 最小验证步骤\r\n先在一栋楼放 30 本试跑一周。");
                var forkedRepo = store.ForkRepo(createdRepo, "考研资料漂流柜", "@小二", "MIT 开放共创协议", "考研 共享",
                    createdRepo.Readme + "\r\n专注真题笔记漂流。", "聚焦考研笔记场景");
                if (forkedRepo.ForkedFromId != createdRepo.Id || store.ForksOf(createdRepo.Id).Length != 1) return 71;
                var pr = store.AddPullRequest(createdRepo, "加入借阅信用分", "@热心同学", "防借不还", "超时未还暂停下一次借阅权限。");
                store.MergePullRequest(createdRepo, pr);
                if (createdRepo.Version != "v1.1" || !createdRepo.Readme.Contains("借阅信用分") ||
                    !createdRepo.Contributors.Contains("@热心同学")) return 72;
                var reloadedRepo = new IdeaRepoStore(folder).FindById(createdRepo.Id);
                if (reloadedRepo == null || reloadedRepo.Version != "v1.1") return 74;

                // 8. Local endpoint validation + FreeDispatch plan/receipt + multi-model pool
                if (Connections.ChatEndpoint("http://localhost:11434/v1").AbsoluteUri != "http://localhost:11434/v1/chat/completions") return 8;
                if (Connections.ModelsEndpoint("https://api.deepseek.com").AbsoluteUri != "https://api.deepseek.com/models") return 80;
                var plan = FreeDispatch.Plan(FreeDispatch.Automatic, FreeDispatch.Presets(DispatchProvider.ModelScope), 0, 2400, DispatchProvider.ModelScope);
                if (plan.Length != 3) return 81;
                var receipt = FreeDispatch.ParseReceipt("{\"model\":\"m1\",\"choices\":[{\"message\":{\"content\":\"ok\"},\"finish_reason\":\"stop\"}],\"usage\":{\"prompt_tokens\":10,\"completion_tokens\":5,\"total_tokens\":15,\"cost\":0}}", "m1:free", 1.2);
                if (receipt.Text != "ok" || receipt.Total != 15) return 82;

                var poolStore = new ModelPoolStore(folder);
                var dsConn = new Connections { BaseUrl = "https://api.deepseek.com", Model = "deepseek-flash", ModelKey = "sk-test" };
                if (!poolStore.EnsureSeededFromPrimary(dsConn) || poolStore.All().Length != 3) return 83;
                var poolCatalog = poolStore.All().Select(m => new FreeModel(m.Id, m.Name, m.MaxOutput, m.Specialty, m)).ToArray();
                var multiPlan = FreeDispatch.Plan(FreeDispatch.Automatic, poolCatalog, 0, 2400, DispatchProvider.Primary);
                if (multiPlan.Length != 3 || multiPlan.Select(s => s.Model.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() < 2) return 84;
                var manualMap = new System.Collections.Generic.Dictionary<int, string>();
                manualMap[0] = poolCatalog[2].Id;
                var pinnedPlan = FreeDispatch.Plan(FreeDispatch.Automatic, poolCatalog, 0, 2400, DispatchProvider.Primary, manualMap);
                if (pinnedPlan[0].Model.Id != poolCatalog[2].Id) return 85;
                poolStore.Save(poolStore.All());
                if (new ModelPoolStore(folder).All().Length != 3) return 86;
                var relayStore = new ModelPoolStore(folder + "-relay");
                var relayConn = new Connections { BaseUrl = "https://relay.example.com/v1", Model = "deepseek-flash", ModelKey = "sk-test" };
                if (!relayStore.ApplyDiscoveredDefaults(relayConn, new[] { "deepseek-flash", "deepseek-chat", "deepseek-reasoner", "qwen-coder" }) ||
                    relayStore.All().Length < 3) return 87;

                return 0;
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }

    internal static class Palette
    {
        // 东方意境 · 山水留白配色体系
        public static readonly Color Ink = Color.FromArgb(37, 43, 42);
        public static readonly Color Bright = Color.FromArgb(34, 78, 74);
        public static readonly Color Muted = Color.FromArgb(120, 133, 130);
        public static readonly Color Paper = Color.FromArgb(248, 247, 242);
        public static readonly Color White = Color.FromArgb(255, 255, 255);
        public static readonly Color Surface = Color.FromArgb(241, 246, 244);
        public static readonly Color Moss = Color.FromArgb(46, 100, 96);
        public static readonly Color MossHover = Color.FromArgb(58, 120, 115);
        public static readonly Color MossDown = Color.FromArgb(35, 79, 76);
        public static readonly Color Forest = Color.FromArgb(238, 244, 241);
        public static readonly Color RailActive = Color.FromArgb(221, 235, 231);
        public static readonly Color RailHover = Color.FromArgb(229, 240, 236);
        public static readonly Color RailText = Color.FromArgb(79, 97, 94);
        public static readonly Color Line = Color.FromArgb(215, 227, 223);
        public static readonly Color Cinnabar = Color.FromArgb(200, 90, 72);
        public static readonly Color Violet = Color.FromArgb(122, 143, 107);
        public static readonly Font NavFont = new Font("Microsoft YaHei UI", 10);
        public static readonly Font NavActiveFont = new Font("Microsoft YaHei UI", 10, FontStyle.Bold);

        public static Font Serif(float size, bool bold)
        {
            return new Font("SimSun", size, bold ? FontStyle.Bold : FontStyle.Regular);
        }

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            if (bounds.Width < d) d = Math.Max(2, bounds.Width);
            if (bounds.Height < d) d = Math.Max(2, bounds.Height);
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Image Art(string resource)
        {
            // Animated images keep their manifest stream for their full lifetime.
            return Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream(resource));
        }

        public static Label Label(string text, int size, bool bold)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = bold ? Ink : Muted, BackColor = Color.Transparent,
                Font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular), Margin = new Padding(0, 0, 0, 6) };
        }

        public static Button Button(string text, bool primary)
        {
            return new ShanshuiButton(primary) { Text = text, Padding = new Padding(14, 5, 14, 5), Margin = new Padding(0, 3, 6, 3) };
        }

        public static TextBox TextArea(bool output)
        {
            return new TextBox { Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, ReadOnly = output,
                BackColor = output ? Surface : White, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Microsoft YaHei UI", 10.5f), MaxLength = 10000, Margin = new Padding(0, 3, 0, 8) };
        }

        public static RichTextBox RichArea(bool output)
        {
            return new RichTextBox
            {
                Multiline = true, Dock = DockStyle.Fill, ScrollBars = RichTextBoxScrollBars.Vertical, ReadOnly = output,
                BackColor = output ? Surface : White, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle,
                DetectUrls = false, HideSelection = false,
                Font = new Font("Microsoft YaHei UI", 10.5f), Margin = new Padding(0, 3, 0, 8)
            };
        }

        public static void Apply(Control root)
        {
            foreach (Control control in root.Controls)
            {
                if (control is ComboBox)
                {
                    control.BackColor = White;
                    control.ForeColor = Ink;
                }
                else if (control is ListBox)
                {
                    control.BackColor = White;
                    control.ForeColor = Ink;
                }
                else if (control is TextBox && !((TextBox)control).Multiline)
                {
                    control.BackColor = White;
                    control.ForeColor = Ink;
                }
                else if (control is CheckBox)
                {
                    control.ForeColor = Ink;
                    control.BackColor = Color.Transparent;
                }
                else if (control is TabControl)
                {
                    control.BackColor = Paper;
                    control.ForeColor = Ink;
                }
                else if (control is TabPage)
                {
                    control.BackColor = Paper;
                    control.ForeColor = Ink;
                }
                else if (control is LinkLabel)
                {
                    ((LinkLabel)control).LinkColor = Moss;
                    ((LinkLabel)control).ActiveLinkColor = Cinnabar;
                    control.BackColor = Color.Transparent;
                }
                Apply(control);
            }
        }

        public static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = Padding.Empty, BackColor = Color.Transparent };
        }

        public static TableLayoutPanel Stack(int rows)
        {
            return new TableLayoutPanel { ColumnCount = 1, RowCount = rows, Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Color.Transparent,
                ColumnStyles = { new ColumnStyle(SizeType.Percent, 100) } };
        }
    }

    internal sealed class ShanshuiButton : Button
    {
        private readonly bool primary;
        private bool hovered;
        private bool pressed;

        public ShanshuiButton(bool primary)
        {
            this.primary = primary;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            ForeColor = primary ? Palette.White : Palette.Ink;
            BackColor = primary ? Palette.Moss : Palette.White;
        }

        protected override bool ShowFocusCues { get { return false; } }
        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : Palette.Paper;
            using (var clear = new SolidBrush(parentBg)) e.Graphics.FillRectangle(clear, ClientRectangle);

            var rect = new Rectangle(1, 1, Math.Max(4, Width - 3), Math.Max(4, Height - 3));
            Color fill;
            Color border;
            Color textColor;
            if (!Enabled)
            {
                fill = primary ? Color.FromArgb(174, 198, 195) : Palette.Surface;
                border = Palette.Line;
                textColor = primary ? Palette.White : Palette.Muted;
            }
            else if (primary)
            {
                fill = pressed ? Palette.MossDown : (hovered ? Palette.MossHover : Palette.Moss);
                border = fill;
                textColor = Palette.White;
            }
            else
            {
                fill = pressed ? Palette.RailActive : (hovered ? Palette.Surface : Palette.White);
                border = hovered ? Palette.Moss : Palette.Line;
                textColor = hovered ? Palette.Bright : Palette.Ink;
            }

            using (var path = Palette.RoundedRect(rect, 8))
            {
                using (var brush = new SolidBrush(fill)) e.Graphics.FillPath(brush, path);
                using (var pen = new Pen(border, 1f)) e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, rect, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class ShanshuiNavButton : Button
    {
        private bool active;
        private bool hovered;

        public bool Active
        {
            get { return active; }
            set { active = value; Font = value ? Palette.NavActiveFont : Palette.NavFont; Invalidate(); }
        }

        public ShanshuiNavButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 3, 0, 3);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override bool ShowFocusCues { get { return false; } }
        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(Palette.Forest)) e.Graphics.FillRectangle(bg, ClientRectangle);

            var rect = new Rectangle(2, 2, Math.Max(4, Width - 5), Math.Max(4, Height - 5));
            if (active || hovered)
            {
                using (var path = Palette.RoundedRect(rect, 10))
                using (var brush = new SolidBrush(active ? Palette.RailActive : Palette.RailHover))
                    e.Graphics.FillPath(brush, path);
            }

            // 左侧一枚朱砂红/淡青小圆点，呼应东方印章意境
            int dotSize = active ? 6 : 5;
            int dotY = (Height - dotSize) / 2;
            using (var dot = new SolidBrush(active ? Palette.Cinnabar : Color.FromArgb(168, 194, 188)))
                e.Graphics.FillEllipse(dot, 14, dotY, dotSize, dotSize);

            var textRect = new Rectangle(28, 0, Math.Max(10, Width - 32), Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textRect, active ? Palette.Bright : Palette.RailText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class ShanshuiPanel : Panel
    {
        public ShanshuiPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = ClientRectangle;
            if (rect.Width <= 2 || rect.Height <= 2) return;

            // 宣纸白到极淡青岚的通透渐变
            using (var grad = new LinearGradientBrush(rect, Color.FromArgb(253, 252, 249), Color.FromArgb(238, 245, 242), 90f))
                g.FillRectangle(grad, rect);

            // 底部三层极淡墨远山剪影（留白意境，不遮挡前景文字）
            int w = rect.Width, h = rect.Height;
            DrawMountain(g, w, h, 0.78f, 0.66f, 0.73f, 0.63f, Color.FromArgb(20, 96, 138, 132));
            DrawMountain(g, w, h, 0.86f, 0.76f, 0.82f, 0.75f, Color.FromArgb(18, 66, 118, 112));
            DrawMountain(g, w, h, 0.93f, 0.85f, 0.90f, 0.84f, Color.FromArgb(15, 46, 100, 96));

            // 极细青岚圆角外框
            var borderRect = new Rectangle(0, 0, w - 1, h - 1);
            using (var path = Palette.RoundedRect(borderRect, 12))
            using (var pen = new Pen(Palette.Line, 1f))
                g.DrawPath(pen, path);
        }

        private static void DrawMountain(Graphics g, int w, int h, float y0, float y1, float y2, float y3, Color color)
        {
            using (var path = new GraphicsPath())
            {
                path.AddBezier(
                    0, h * y0,
                    w * 0.25f, h * y1,
                    w * 0.45f, h * (y2 + 0.05f),
                    w * 0.62f, h * y2);
                path.AddBezier(
                    w * 0.62f, h * y2,
                    w * 0.78f, h * (y3 - 0.03f),
                    w * 0.90f, h * (y3 + 0.04f),
                    w, h * y3);
                path.AddLine(w, h, 0, h);
                path.CloseFigure();
                using (var brush = new SolidBrush(color)) g.FillPath(brush, path);
            }
        }
    }

    internal sealed partial class MainWindow : Form
    {
        private readonly Diary diary;
        private readonly DeskState desk;
        private DraftWorkspace workspace;
        private readonly OnlineServices online = new OnlineServices();
        private readonly string settingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KanshanNative", "connections.dat");
        private Connections connections;
        private bool settingsUnavailable;
        private bool taskSuggestionWriting;
        private bool exitingFromTray;
        private bool trayNotified;
        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;
        private PetWindow pet;
        private readonly PetActivity petActivity;
        private readonly PetJournal petJournal;
        private TextBox diaryText;
        private Label diaryStatus;
        private Label taskStatus;
        private Button completeTask;
        private ComboBox diaryFilter;

        public MainWindow(Diary diary, bool enableTray = true)
        {
            this.diary = diary;
            desk = new DeskState(diary.DataFolder);
            try { connections = Connections.Load(settingsPath); }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
                    e is InvalidOperationException || e is System.Security.Cryptography.CryptographicException)) throw;
                connections = new Connections();
                settingsUnavailable = true;
            }
            workspace = new DraftWorkspace(diary.DataFolder);
            petActivity = new PetActivity(desk.ObserveActivity, desk.TaskAnalysis);
            petJournal = new PetJournal(diary, online, () => connections);
            ConfigureWorkspace();
            if (enableTray) InitializeTray();
            var petTimer = new Timer { Interval = 10000 };
            petTimer.Tick += async delegate
            {
                bool hasPet = pet != null && !pet.IsDisposed;
                if (!petActivity.ObservationEnabled && !petActivity.Tasks.Enabled && !connections.IdleThoughts && !hasPet) return;
                var idle = PetActivity.IdleDuration();
                petActivity.Observe(idle, true);
                if (hasPet) pet.UpdateActivity(idle.HasValue && idle.Value >= PetActivity.AwayAfter);
                if (petJournal.IsDue(idle, DateTime.UtcNow)) await WritePetThought(false);
                if (desk.TaskAnalysis && String.IsNullOrWhiteSpace(desk.Task))
                    await AnalyzeDesktopTask(false);
            };
            Shown += delegate { petTimer.Start(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (e.Cancel || exitingFromTray || e.CloseReason != CloseReason.UserClosing) return;
                if (pet != null && !pet.IsDisposed && pet.Visible)
                {
                    e.Cancel = true;
                    Hide();
                    if (!trayNotified && trayIcon != null)
                    {
                        trayNotified = true;
                        trayIcon.ShowBalloonTip(3500, "陪你看山", "主窗口已收起到系统托盘，刘看山继续在桌面陪你。右键托盘图标可打开或退出。", ToolTipIcon.Info);
                    }
                }
            };
            FormClosed += delegate
            {
                petTimer.Dispose();
                if (pet != null && !pet.IsDisposed) pet.Close();
                if (trayIcon != null)
                {
                    trayIcon.Visible = false;
                    trayIcon.Dispose();
                }
                if (trayMenu != null) trayMenu.Dispose();
            };
        }

        private void InitializeTray()
        {
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("打开陪你看山", null, delegate { RestoreFromTray(); });
            trayMenu.Items.Add("唤出 / 隐藏桌宠", null, delegate
            {
                if (pet != null && !pet.IsDisposed && pet.Visible) pet.Close();
                else ShowPet();
            });
            trayMenu.Items.Add("让看山想一想", null, async delegate { await WritePetThought(true); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出陪你看山", null, delegate
            {
                exitingFromTray = true;
                Close();
            });
            trayIcon = new NotifyIcon
            {
                Icon = Icon,
                Text = "陪你看山",
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        internal void RestoreFromTray()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }
        private void EditConnections()
        {
            if (settingsUnavailable)
                MessageBox.Show(this, "原有连接设置无法读取，重新保存会替换连接设置。", "连接设置");
            using (var dialog = new ConnectionDialog(connections, settingsPath))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                connections = dialog.Result;
                settingsUnavailable = false;
                RefreshConnectionLabel();
            }
        }

        private Panel BuildReview()
        {
            var page = Page("围读");
            var area = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
            area.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            area.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            var left = Palette.Stack(8);
            left.Margin = new Padding(0, 0, 12, 0);
            left.Padding = new Padding(14);
            left.BackColor = Palette.Surface;
            left.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(Palette.Line, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, left.Width - 1, left.Height - 1);
            };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(Palette.Label("你的草稿", 15, true), 0, 0);
            var draftStatus = Palette.Label("", 9, false);
            left.Controls.Add(draftStatus, 0, 1);
            var draft = Palette.TextArea(false);
            draft.AccessibleName = "草稿";
            draft.HideSelection = false;
            draft.Text = workspace.Text;
            left.Controls.Add(draft, 0, 2);
            var actions = Palette.Row();
            var read = Palette.Button("送去围读", true);
            var sample = Palette.Button("填入示例", false);
            var cancelReview = Palette.Button("取消", false);
            cancelReview.Visible = false;
            actions.Controls.Add(read);
            actions.Controls.Add(sample);
            actions.Controls.Add(cancelReview);
            left.Controls.Add(actions, 0, 3);
            var editActions = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, Margin = Padding.Empty };
            editActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            editActions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            editActions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var edits = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = "改写建议", Margin = new Padding(0, 7, 4, 0) };
            var locate = Palette.Button("定位原句", false);
            var apply = Palette.Button("应用改写", false);
            editActions.Controls.Add(edits, 0, 0);
            editActions.Controls.Add(locate, 1, 0);
            editActions.Controls.Add(apply, 2, 0);
            left.Controls.Add(editActions, 0, 4);
            var editStatus = Palette.Label("", 9, false);
            editStatus.Margin = new Padding(0, 3, 0, 3);
            editStatus.AccessibleName = "改写操作提示";
            left.Controls.Add(editStatus, 0, 5);
            left.SizeChanged += delegate
            {
                editStatus.MaximumSize = new Size(Math.Max(100, left.ClientSize.Width - left.Padding.Horizontal), 0);
            };
            var revisionPreview = Palette.TextArea(true);
            revisionPreview.Font = new Font("Microsoft YaHei UI", 9);
            revisionPreview.AccessibleName = "改写预览";
            left.Controls.Add(revisionPreview, 0, 6);
            var followActions = Palette.Row();
            var undo = Palette.Button("撤销改写", false);
            var compare = Palette.Button("改写对照", false);
            var follow = Palette.Button("带走这句", false);
            follow.AccessibleName = "带着这句继续";
            foreach (var action in new[] { undo, compare, follow }) action.Padding = new Padding(8, 4, 8, 4);
            followActions.Controls.Add(undo);
            followActions.Controls.Add(compare);
            followActions.Controls.Add(follow);
            left.Controls.Add(followActions, 0, 7);
            string beforeApply = null, afterApply = null;
            string reviewedDraft = null;
            bool reviewing = false;
            var saveTimer = new Timer { Interval = 550 };
            Func<DraftChange, bool> saveDraft = delegate(DraftChange change)
            {
                try
                {
                    workspace.Save(draft.Text, change);
                    draftStatus.Text = draft.TextLength == 0 ? "粘贴草稿，或填入示例开始。"
                        : draft.TextLength + " 字 · 已保存到本机" + (reviewedDraft != null && reviewedDraft != draft.Text ? " · 有改动" : "");
                    compare.Enabled = workspace.Changes.Length > 0;
                    return true;
                }
                catch (IOException) { draftStatus.Text = workspace.ReadError ?? "草稿暂时无法保存。"; }
                catch (UnauthorizedAccessException) { draftStatus.Text = "草稿暂时无法保存。"; }
                return false;
            };
            draftStatus.Text = workspace.ReadError ?? (draft.TextLength > 0 ? draft.TextLength + " 字 · 已恢复本机草稿" : "粘贴草稿，或填入示例开始。");
            compare.Enabled = workspace.Changes.Length > 0;
            saveTimer.Tick += delegate { saveTimer.Stop(); saveDraft(null); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (draft.Text == workspace.Text || saveDraft(null) || e.CloseReason == CloseReason.WindowsShutDown) return;
                if (MessageBox.Show(this, "最新草稿还没保存。确定关闭窗口？", "草稿未保存",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true;
            };
            FormClosed += delegate { saveTimer.Dispose(); };
            Action updateEdits = delegate
            {
                var edit = edits.SelectedItem as ReviewEdit;
                string text = draft.Text;
                bool found = edit != null && text.IndexOf(edit.Original, StringComparison.Ordinal) >= 0;
                locate.Enabled = !reviewing && found;
                apply.Enabled = !reviewing && found && edit.FindIn(text, draft.SelectionStart, draft.SelectionLength) >= 0;
                if (reviewing) editStatus.Text = "正在生成改写建议…";
                else if (edit == null) editStatus.Text = reviewedDraft == null || reviewedDraft != text
                    ? "先点「送去围读」，再从下拉框选择建议。"
                    : "本轮没有可直接替换的建议，可参考右侧点评。";
                else if (!found) editStatus.Text = "草稿里找不到这句原文，可再围读更新建议。";
                else if (!apply.Enabled) editStatus.Text = "原句有多处。点「定位原句」选中要改的一处。";
                else editStatus.Text = "「定位原句」会高亮原句，「应用改写」会替换这句。";
                string preview = edit == null ? "这里预览原句和改写。" :
                    "原句：" + WindowsLines(edit.Original) + Environment.NewLine + "改为：" + WindowsLines(edit.Revision);
                if (revisionPreview.Text != preview) revisionPreview.Text = preview;
                edits.Enabled = !reviewing && edits.Items.Count > 0;
                follow.Enabled = !reviewing && (edit != null || !String.IsNullOrWhiteSpace(draft.SelectedText));
                undo.Enabled = !reviewing && afterApply != null && draft.Text == afterApply;
            };
            edits.SelectedIndexChanged += delegate { updateEdits(); };
            draft.TextChanged += delegate
            {
                draftStatus.Text = workspace.ReadError ?? draft.TextLength + " 字 · 正在保存";
                saveTimer.Stop();
                saveTimer.Start();
                read.Text = reviewedDraft == null ? "送去围读" : "再围读";
                updateEdits();
            };
            draft.MouseUp += delegate { updateEdits(); };
            draft.KeyUp += delegate { updateEdits(); };
            updateEdits();
            locate.Click += delegate
            {
                var edit = edits.SelectedItem as ReviewEdit;
                if (edit == null) return;
                string text = draft.Text;
                int index = text.IndexOf(edit.Original, StringComparison.Ordinal);
                if (index < 0) return;
                int selected = draft.SelectionStart;
                if (draft.SelectionLength == edit.Original.Length && edit.FindIn(text, selected, draft.SelectionLength) == selected)
                {
                    int next = text.IndexOf(edit.Original, selected + 1, StringComparison.Ordinal);
                    if (next >= 0) index = next;
                }
                draft.Focus();
                draft.Select(index, edit.Original.Length);
                draft.ScrollToCaret();
                updateEdits();
            };
            apply.Click += delegate
            {
                var edit = edits.SelectedItem as ReviewEdit;
                if (edit == null) return;
                int index = edit.FindIn(draft.Text, draft.SelectionStart, draft.SelectionLength);
                if (index < 0) return;
                string revision = draft.Text.Contains("\r\n") ? WindowsLines(edit.Revision) : edit.Revision.Replace("\r\n", "\n");
                var next = draft.Text.Remove(index, edit.Original.Length).Insert(index, revision);
                if (next.Length > draft.MaxLength) { MessageBox.Show(this, "改写后会超过草稿字数上限。", "围读"); return; }
                beforeApply = draft.Text;
                draft.Text = next;
                afterApply = draft.Text;
                saveTimer.Stop();
                saveDraft(new DraftChange { At = DateTime.Now, Before = beforeApply, After = afterApply,
                    Subject = Preview(edit.Original, 30) });
                draft.Focus();
                draft.Select(index, Math.Min(revision.Length, draft.TextLength - index));
                draft.ScrollToCaret();
                read.Text = "再围读";
                updateEdits();
                editStatus.Text = "已应用这条改写，可点「撤销改写」。";
            };
            undo.Click += delegate
            {
                if (afterApply == null || draft.Text != afterApply) return;
                draft.Text = beforeApply;
                beforeApply = afterApply = null;
                updateEdits();
            };
            compare.Click += delegate
            {
                using (var dialog = new DraftComparison(workspace.Changes))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK || dialog.RestoredText == draft.Text) return;
                    string previous = draft.Text;
                    draft.Text = dialog.RestoredText;
                    beforeApply = previous;
                    afterApply = draft.Text;
                    saveTimer.Stop();
                    saveDraft(new DraftChange { At = DateTime.Now, Before = previous, After = draft.Text, Subject = "恢复草稿版本" });
                    updateEdits();
                }
            };
            var handoff = new ContextMenuStrip();
            string selectedSource = null;
            follow.ContextMenuStrip = handoff;
            handoff.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                var edit = edits.SelectedItem as ReviewEdit;
                selectedSource = draft.SelectedText;
                if (String.IsNullOrWhiteSpace(selectedSource) && edit != null) selectedSource = edit.Original;
                e.Cancel = reviewing || String.IsNullOrWhiteSpace(selectedSource);
            };
            handoff.Items.Add("带到圆桌演示", null, delegate
            {
                roundtableTopic = Preview(selectedSource, 90);
                OpenPage(1);
                ShowRoundtableDemo();
            });
            handoff.Items.Add("发布为开源创意仓库", null, delegate
            {
                OpenPage(2);
                if (seedIdea != null) seedIdea(selectedSource);
            });
            handoff.Items.Add("交给桌宠跟进", null, delegate
            {
                EditFollowUp("回到草稿，继续处理「" + Preview(selectedSource, 45) + "」");
            });
            handoff.Items.Add("交给模型分配深化", null, delegate
            {
                if (sendToDispatch != null)
                    sendToDispatch("请针对以下知乎草稿片段，补充论证依据、真实案例角度，并给出三版不同风格的重写：\r\n「" + Preview(selectedSource, 200) + "」");
                OpenPage(4);
            });
            FormClosed += delegate { handoff.Dispose(); };
            follow.Click += delegate { handoff.Show(follow, new Point(0, follow.Height)); };

            var right = Palette.Stack(6);
            right.Padding = new Padding(10, 0, 0, 0);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 250));
            right.Controls.Add(Palette.Label("五座山的反馈", 15, true), 0, 0);
            var status = Palette.Label("送去围读会分析草稿，并查找相关知乎内容。", 9, false);
            status.MaximumSize = new Size(440, 0);
            right.Controls.Add(status, 0, 1);
            var metricsBar = Palette.Label("", 9, false);
            metricsBar.AccessibleName = "围读风险指标";
            metricsBar.ForeColor = Palette.Bright;
            metricsBar.Visible = false;
            right.Controls.Add(metricsBar, 0, 2);
            var feedback = Palette.RichArea(true);
            feedback.AccessibleName = "围读反馈";
            var readers = Palette.Row();
            foreach (Role role in ReadingRoom.Roles)
            {
                var reader = Palette.Button(role.Name, false);
                reader.Padding = new Padding(7, 2, 7, 2);
                reader.AccessibleName = "查看" + role.Name + "的反馈";
                feedback.TextChanged += delegate
                {
                    string marker = role.ToString() + "\n";
                    reader.Enabled = feedback.Text.IndexOf(marker, StringComparison.Ordinal) >= 0;
                };
                reader.Click += delegate
                {
                    string marker = role.ToString() + "\n";
                    int at = feedback.Text.IndexOf(marker, StringComparison.Ordinal);
                    if (at < 0) return;
                    feedback.Focus();
                    feedback.Select(at, role.ToString().Length);
                    feedback.ScrollToCaret();
                };
                readers.Controls.Add(reader);
            }
            readers.Enabled = false;
            right.Controls.Add(readers, 0, 3);
            right.Controls.Add(feedback, 0, 4);
            feedback.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                int pos = feedback.GetCharIndexFromPosition(e.Location);
                string fb = feedback.Text;
                if (pos < 0 || pos >= fb.Length) return;
                int openQ = fb.LastIndexOf('「', pos);
                int closeQ = openQ >= 0 ? fb.IndexOf('」', openQ + 1) : -1;
                if (openQ < 0 || closeQ <= openQ || pos > closeQ) return;
                string quoted = fb.Substring(openQ + 1, closeQ - openQ - 1);
                string matched = OnlineServices.SourceQuote(draft.Text, quoted);
                if (matched == null) return;
                int hit = draft.Text.IndexOf(matched, StringComparison.Ordinal);
                if (hit < 0) return;
                draft.Focus();
                draft.Select(hit, matched.Length);
                draft.ScrollToCaret();
                updateEdits();
                editStatus.Text = "已根据反馈里的引用定位到左侧原句。";
            };
            var referenceArea = Palette.Stack(4);
            referenceArea.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            referenceArea.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            referenceArea.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            referenceArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            referenceArea.Controls.Add(Palette.Label("知乎参考", 13, true), 0, 0);
            var focus = Palette.Label("围读后显示检索对应的原句。", 9, false);
            focus.AccessibleName = "知乎检索对应原句";
            focus.MaximumSize = new Size(390, 0);
            referenceArea.Controls.Add(focus, 0, 1);
            var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, RowCount = 1, ColumnCount = 2, Margin = Padding.Empty };
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var keywords = new TextBox { Dock = DockStyle.Fill, MaxLength = 100, AccessibleName = "知乎搜索词", Margin = new Padding(0, 6, 5, 2) };
            var search = Palette.Button("查找", false);
            searchRow.Controls.Add(keywords, 0, 0);
            searchRow.Controls.Add(search, 1, 0);
            referenceArea.Controls.Add(searchRow, 0, 2);
            var references = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, AutoScroll = true, Margin = Padding.Empty, AccessibleName = "知乎参考链接" };
            referenceArea.Controls.Add(references, 0, 3);
            right.Controls.Add(referenceArea, 0, 5);
            right.SizeChanged += delegate
            {
                int width = Math.Max(160, right.ClientSize.Width - right.Padding.Horizontal - 8);
                status.MaximumSize = focus.MaximumSize = metricsBar.MaximumSize = new Size(width, 0);
            };
            references.SizeChanged += delegate
            {
                var size = new Size(Math.Max(140, references.ClientSize.Width - 24), 0);
                foreach (Control item in references.Controls) item.MaximumSize = size;
            };
            ShowReferenceStatus(references, "围读后会在这里显示可打开的知乎原文。");
            CancellationTokenSource referenceSearch = null;
            CancellationTokenSource reviewCts = null;
            Action cancelReferenceSearch = delegate { if (referenceSearch != null) referenceSearch.Cancel(); };
            Func<Connections, string, Task> searchReferences = async delegate(Connections config, string query)
            {
                cancelReferenceSearch();
                var current = new CancellationTokenSource();
                referenceSearch = current;
                try { await FindReferences(config, query, references, current.Token); }
                finally
                {
                    if (referenceSearch == current) referenceSearch = null;
                    current.Dispose();
                }
            };
            FormClosed += delegate
            {
                cancelReferenceSearch();
                if (reviewCts != null) reviewCts.Cancel();
            };
            Action<string, string, string> loadDraftText = delegate(string newText, string subject, string statusMessage)
            {
                cancelReferenceSearch();
                string previous = draft.Text;
                draft.Text = newText.Length > draft.MaxLength ? newText.Substring(0, draft.MaxLength) : newText;
                if (previous.Length > 0 && previous != draft.Text)
                {
                    saveTimer.Stop();
                    saveDraft(new DraftChange { At = DateTime.Now, Before = previous, After = draft.Text, Subject = subject });
                }
                edits.Items.Clear();
                feedback.Clear();
                metricsBar.Visible = false;
                readers.Enabled = false;
                beforeApply = afterApply = null;
                reviewedDraft = null;
                read.Text = "送去围读";
                status.Text = statusMessage;
                focus.Text = "围读后显示检索对应的原句。";
                keywords.Clear();
                ShowReferenceStatus(references, "等待围读。");
                updateEdits();
                draft.Focus();
            };
            sendToReview = delegate(string incoming)
            {
                if (String.IsNullOrWhiteSpace(incoming)) return;
                if (!String.IsNullOrWhiteSpace(draft.Text) && draft.Text != ReadingRoom.Sample &&
                    MessageBox.Show(this, "将模型交付内容载入围读草稿？当前草稿会保留在「改写对照」记录中。", "送去围读",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                loadDraftText(WindowsLines(incoming), "从模型分配师载入", "已载入模型交付内容，点「送去围读」让五座山一起审阅。");
            };
            sample.Click += delegate
            {
                if (!String.IsNullOrWhiteSpace(draft.Text) && draft.Text != ReadingRoom.Sample &&
                    MessageBox.Show(this, "载入示例会替换当前草稿。原草稿会保留在改写对照里。继续？", "填入示例",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                loadDraftText(ReadingRoom.Sample, "切换到演示草稿", "示例已载入，可以送去围读。");
            };
            cancelReview.Click += delegate { if (reviewCts != null) reviewCts.Cancel(); };
            read.Click += async delegate
            {
                string original = draft.Text;
                if (String.IsNullOrWhiteSpace(original)) { feedback.Text = "先写几句话，再送去围读。"; return; }
                Connections config = connections;
                cancelReferenceSearch();
                if (reviewCts != null) reviewCts.Cancel();
                reviewCts = new CancellationTokenSource();
                var currentReview = reviewCts;
                reviewing = true;
                edits.Items.Clear();
                updateEdits();
                read.Enabled = sample.Enabled = search.Enabled = keywords.Enabled = false;
                cancelReview.Visible = true;
                draft.ReadOnly = true;
                feedback.Clear();
                metricsBar.Visible = false;
                readers.Enabled = false;
                ShowReferenceStatus(references, "等待围读提取搜索词…");
                bool cancelled = false;
                try
                {
                    ReviewResult result;
                    if (config.HasModel)
                    {
                        status.Text = config.Model + " 正在分析草稿…";
                        try
                        {
                            result = await online.Review(config, original, currentReview.Token);
                            if (IsDisposed || Disposing) return;
                            status.Text = "AI 围读 · " + config.Model + "（点击反馈中的「引用句」可直接定位原文）";
                        }
                        catch (OperationCanceledException)
                        {
                            cancelled = true;
                            if (!IsDisposed && !Disposing)
                            {
                                status.Text = "已取消本次围读。";
                                ShowReferenceStatus(references, "已取消。");
                            }
                            return;
                        }
                        catch (Exception ex)
                        {
                            if (IsDisposed || Disposing) return;
                            result = ReadingRoom.LocalReview(original);
                            status.Text = "已改用本地规则 · " + ConnectionError(ex);
                        }
                    }
                    else
                    {
                        result = ReadingRoom.LocalReview(original);
                        status.Text = "本地反馈 · 填写模型 API Key 后可使用 AI 围读（点击「引用句」可定位原文）。";
                    }
                    RenderReviewFeedback(feedback, result.Text);
                    if (!String.IsNullOrWhiteSpace(result.Risk) || !String.IsNullOrWhiteSpace(result.Hook) || !String.IsNullOrWhiteSpace(result.Warmth))
                    {
                        var parts = new System.Collections.Generic.List<string>();
                        if (!String.IsNullOrWhiteSpace(result.Risk)) parts.Add("击穿风险：" + result.Risk);
                        if (!String.IsNullOrWhiteSpace(result.Hook)) parts.Add("记忆点：" + result.Hook);
                        if (!String.IsNullOrWhiteSpace(result.Warmth)) parts.Add("表达温度：" + result.Warmth);
                        metricsBar.Text = String.Join("   |   ", parts);
                        metricsBar.Visible = true;
                    }
                    readers.Enabled = true;
                    reviewedDraft = draft.Text;
                    edits.Items.AddRange(result.Edits.Cast<object>().ToArray());
                    if (edits.Items.Count > 0)
                    {
                        int first = result.Edits.ToList().FindIndex(edit => edit.FindIn(original, 0, 0) >= 0);
                        edits.SelectedIndex = Math.Max(0, first);
                    }
                    focus.Text = String.IsNullOrWhiteSpace(result.Focus) ? "参考主题来自原稿。" : "检索对应原句 · 「" + Preview(result.Focus, 54) + "」";
                    feedback.SelectionStart = 0;
                    feedback.ScrollToCaret();
                    keywords.Text = result.Query.Length > 0 ? result.Query : SuggestQuery(result.Focus ?? original);
                }
                finally
                {
                    if (reviewCts == currentReview) reviewCts = null;
                    currentReview.Dispose();
                    if (!IsDisposed && !Disposing)
                    {
                        read.Enabled = sample.Enabled = search.Enabled = keywords.Enabled = true;
                        cancelReview.Visible = false;
                        draft.ReadOnly = false;
                        reviewing = false;
                        updateEdits();
                    }
                }
                if (!cancelled && !IsDisposed && !Disposing) await searchReferences(config, keywords.Text);
            };
            search.Click += async delegate
            {
                focus.Text = "按手动输入的搜索词查找。";
                await searchReferences(connections, OnlineServices.CleanQuery(keywords.Text));
            };
            keywords.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                search.PerformClick();
            };
            if (String.IsNullOrWhiteSpace(draft.Text))
            {
                draft.Text = ReadingRoom.Sample;
                var initialReview = ReadingRoom.LocalReview(ReadingRoom.Sample);
                RenderReviewFeedback(feedback, initialReview.Text);
                metricsBar.Text = "击穿风险：" + initialReview.Risk + "   |   记忆点：" + initialReview.Hook + "   |   表达温度：" + initialReview.Warmth;
                metricsBar.Visible = true;
                readers.Enabled = true;
                reviewedDraft = draft.Text;
                edits.Items.AddRange(initialReview.Edits.Cast<object>().ToArray());
                if (edits.Items.Count > 0) edits.SelectedIndex = 0;
                status.Text = "已自动载入示例围读 · 可直接体验「定位原句 / 应用改写」，或点「送去围读」调用 AI。";
                focus.Text = "检索对应原句 · 「" + Preview(initialReview.Focus, 54) + "」";
                keywords.Text = initialReview.Query;
                ShowZhihuFallbackLinks(references, initialReview.Query, false);
                updateEdits();
            }
            area.Controls.Add(left, 0, 0);
            area.Controls.Add(right, 1, 0);
            page.Controls.Add(area);
            return page;
        }

        private static string Preview(string value, int limit)
        {
            string line = (value ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            return line.Length <= limit ? line : line.Substring(0, limit) + "…";
        }

        private static string SuggestQuery(string draft)
        {
            var sentences = draft.Split(new[] { '。', '！', '？', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            string topic = sentences.Select(x => x.Trim()).FirstOrDefault(x => x.Length >= 6) ?? draft;
            return OnlineServices.CleanQuery(topic);
        }

        internal static string ConnectionError(Exception ex)
        {
            return ex is ServiceError ? ex.Message : "服务暂时不可用，请检查连接设置。";
        }

        private static void ShowReferenceStatus(FlowLayoutPanel list, string text)
        {
            foreach (Control old in list.Controls.Cast<Control>().ToArray()) old.Dispose();
            if (!String.IsNullOrEmpty(text))
            {
                var message = Palette.Label(text, 9, false);
                message.MaximumSize = new Size(Math.Max(180, list.ClientSize.Width - 18), 0);
                list.Controls.Add(message);
            }
        }

        private void AddReferenceLink(FlowLayoutPanel list, string title, string snippetText, string urlText)
        {
            var link = new LinkLabel
            {
                AutoSize = true,
                Text = title,
                MaximumSize = new Size(Math.Max(180, list.ClientSize.Width - 22), 0),
                LinkColor = Palette.Moss,
                Margin = new Padding(0, 2, 0, 3),
                AccessibleDescription = urlText
            };
            link.LinkClicked += delegate
            {
                try { Process.Start(new ProcessStartInfo(urlText) { UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception) { MessageBox.Show(this, "无法打开浏览器。", "知乎参考"); }
            };
            list.Controls.Add(link);
            if (!String.IsNullOrWhiteSpace(snippetText))
            {
                var snippet = Palette.Label(snippetText, 8, false);
                snippet.MaximumSize = link.MaximumSize;
                snippet.Margin = new Padding(0, 0, 0, 5);
                list.Controls.Add(snippet);
            }
        }

        private void ShowZhihuFallbackLinks(FlowLayoutPanel list, string query, bool showErrorHint)
        {
            ShowReferenceStatus(list, null);
            string q = OnlineServices.CleanQuery(query);
            if (q.Length == 0) q = "实习 岗位匹配 面试提问";
            string searchUrl = "https://www.zhihu.com/search?type=content&q=" + Uri.EscapeDataString(q);
            AddReferenceLink(list, "🔍 在知乎搜索「" + Preview(q, 28) + "」实时问答 →",
                showErrorHint ? "未配置知乎密钥，点击直达知乎站内搜索；配置后可直接抓取全文。"
                    : "知乎站内直达 · 对照高赞回答与反方观点。", searchUrl);
            if (q.Contains("实习"))
            {
                AddReferenceLink(list, "知乎热议：第一次找实习，大厂名气和岗位内容哪个更重要？ →",
                    "对照一线前辈的亲历反馈，避免文章落入绝对化结论。",
                    "https://www.zhihu.com/search?type=content&q=" + Uri.EscapeDataString("第一份实习 大厂名气 岗位内容"));
            }
        }

        private async Task FindReferences(Connections config, string query, FlowLayoutPanel list, CancellationToken token)
        {
            if (query.Length == 0) { ShowReferenceStatus(list, "请输入与文章相关的搜索词。"); return; }
            if (!online.CanSearch(config))
            {
                ShowZhihuFallbackLinks(list, query, true);
                return;
            }
            ShowReferenceStatus(list, "正在知乎查找相关内容…");
            try
            {
                var hits = await online.Search(config, query, token);
                if (token.IsCancellationRequested || IsDisposed || Disposing) return;
                ShowReferenceStatus(list, hits.Count == 0 ? "站内接口暂无直接匹配，可点击下方直达知乎搜索：" : null);
                foreach (var hit in hits)
                {
                    AddReferenceLink(list, hit.Title + (hit.Author.Length == 0 ? "" : " · " + hit.Author),
                        hit.Snippet, hit.Url.AbsoluteUri);
                }
                AddReferenceLink(list, "🔍 在知乎查看更多「" + Preview(query, 24) + "」讨论 →",
                    null, "https://www.zhihu.com/search?type=content&q=" + Uri.EscapeDataString(query));
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested && !IsDisposed && !Disposing)
                {
                    ShowZhihuFallbackLinks(list, query, false);
                    var note = Palette.Label("（在线检索提示：" + ConnectionError(ex) + "）", 8, false);
                    note.MaximumSize = new Size(Math.Max(180, list.ClientSize.Width - 22), 0);
                    list.Controls.Add(note);
                }
            }
        }

        private static void RenderReviewFeedback(RichTextBox box, string content)
        {
            box.Clear();
            if (String.IsNullOrEmpty(content)) return;
            using (var boldFont = new Font(box.Font, FontStyle.Bold))
            {
                var regularFont = box.Font;
                string[] lines = content.Replace("\r\n", "\n").Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    bool isRole = ReadingRoom.Roles.Any(r => line == r.ToString());
                    bool isSection = line == "可直接应用的改写" || line == "发布前可以改的三处";
                    bool isQuote = line.StartsWith("「", StringComparison.Ordinal) && line.EndsWith("」", StringComparison.Ordinal);

                    box.SelectionStart = box.TextLength;
                    box.SelectionLength = 0;
                    if (isRole)
                    {
                        box.SelectionFont = boldFont;
                        box.SelectionColor = Palette.Moss;
                        box.SelectionBackColor = box.BackColor;
                    }
                    else if (isSection)
                    {
                        box.SelectionFont = boldFont;
                        box.SelectionColor = Palette.Cinnabar;
                        box.SelectionBackColor = box.BackColor;
                    }
                    else if (isQuote)
                    {
                        box.SelectionFont = regularFont;
                        box.SelectionColor = Palette.Bright;
                        box.SelectionBackColor = Color.FromArgb(232, 241, 237);
                    }
                    else
                    {
                        box.SelectionFont = regularFont;
                        box.SelectionColor = Palette.Ink;
                        box.SelectionBackColor = box.BackColor;
                    }
                    box.AppendText(line + (i + 1 < lines.Length ? "\n" : ""));
                }
            }
            box.SelectionStart = 0;
            box.SelectionLength = 0;
        }

        private static void AppendRoundtableLine(RichTextBox box, string speaker, string body, Color speakerColor, bool leadingBreak)
        {
            if (leadingBreak && box.TextLength > 0)
            {
                box.SelectionStart = box.TextLength;
                box.SelectionLength = 0;
                box.SelectionColor = Palette.Ink;
                box.AppendText("\n");
            }
            box.SelectionStart = box.TextLength;
            box.SelectionLength = 0;
            using (var boldFont = new Font(box.Font, FontStyle.Bold))
            {
                box.SelectionFont = boldFont;
                box.SelectionColor = speakerColor;
                box.AppendText(speaker);
            }

            box.SelectionStart = box.TextLength;
            box.SelectionLength = 0;
            box.SelectionFont = box.Font;
            box.SelectionColor = Palette.Ink;
            box.AppendText(body + "\n");
            box.SelectionStart = box.TextLength;
            box.ScrollToCaret();
        }

        private Panel BuildRoundtable()
        {
            var page = Page("深夜圆桌");
            var stack = Palette.Stack(5);
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.Controls.Add(Palette.Label("今晚想跟谁聊？", 15, true), 0, 0);
            var controls = Palette.Row();
            var picker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, AccessibleName = "选择看山" };
            picker.Items.AddRange(ReadingRoom.Roles);
            currentHost = () => (Role)picker.SelectedItem;
            var start = Palette.Button("换一桌", false);
            var summary = Palette.Button("复制纪要", false);
            var demonstrate = Palette.Button("双人圆桌", true);
            var subtitle = Palette.Label("由所选看山主持", 9, false);
            subtitle.Margin = new Padding(0, 5, 0, 5);
            controls.Controls.Add(picker);
            controls.Controls.Add(start);
            controls.Controls.Add(summary);
            controls.Controls.Add(demonstrate);
            stack.Controls.Add(controls, 0, 1);
            stack.Controls.Add(subtitle, 0, 2);
            var transcript = Palette.RichArea(true);
            transcript.AccessibleName = "圆桌对话";
            stack.Controls.Add(transcript, 0, 3);

            var inputRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty, BackColor = Color.Transparent };
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var input = new TextBox { Dock = DockStyle.Fill, MaxLength = 2000, Margin = new Padding(3, 6, 6, 4), AccessibleName = "想说的话" };
            var send = Palette.Button("说一句", true);
            var copied = Palette.Label("", 9, false);
            copied.Margin = new Padding(6, 9, 0, 0);
            inputRow.Controls.Add(input, 0, 0);
            inputRow.Controls.Add(send, 1, 0);
            inputRow.Controls.Add(copied, 2, 0);
            stack.Controls.Add(inputRow, 0, 4);
            stack.SizeChanged += delegate
            {
                subtitle.MaximumSize = new Size(Math.Max(180, stack.ClientSize.Width - 10), 0);
            };
            page.Controls.Add(stack);
            int turns = 0;
            Action reset = delegate
            {
                var role = (Role)picker.SelectedItem;
                turns = 0;
                transcript.Clear();
                AppendRoundtableLine(transcript, role.Name + "：", role.Greeting, Palette.Moss, false);
                input.Clear();
                copied.Text = "";
                subtitle.Text = connections.HasModel ? "AI 对话 · " + connections.Model + " · " + role.ToString() : "本地对话 · " + role.ToString();
            };
            picker.SelectedIndexChanged += delegate { reset(); };
            picker.SelectedIndex = 0;
            start.Click += delegate { reset(); input.Focus(); };
            demonstrate.Click += delegate { ShowRoundtableDemo(); };
            send.Click += async delegate
            {
                string text = input.Text.Trim();
                if (text.Length == 0) return;
                var role = (Role)picker.SelectedItem;
                Connections config = connections;
                string history = transcript.Text;
                if (history.Length > 2000) history = history.Substring(history.Length - 2000);
                AppendRoundtableLine(transcript, "你：", text, Palette.Ink, true);
                input.Clear();

                if (CrisisGuard.IsCrisis(text))
                {
                    AppendRoundtableLine(transcript, "【安全提示 · 退出角色扮演】\n", CrisisGuard.HelplineReply, Palette.Cinnabar, false);
                    subtitle.Text = "已触发心理安全护栏 · 如正处于紧急状况请立即寻求专业支持";
                    return;
                }

                string reply = ReadingRoom.RoundtableReply(role, text, ++turns);
                picker.Enabled = start.Enabled = send.Enabled = false;
                try
                {
                    if (config.HasModel)
                    {
                        subtitle.Text = role.Name + "正在想…";
                        try
                        {
                            reply = await online.Reply(config, role, history, text);
                            if (IsDisposed || Disposing) return;
                            subtitle.Text = "AI 对话 · " + config.Model;
                        }
                        catch (Exception ex)
                        {
                            if (IsDisposed || Disposing) return;
                            subtitle.Text = "本地回复 · " + ConnectionError(ex);
                        }
                    }
                    else subtitle.Text = "本地对话";
                    AppendRoundtableLine(transcript, role.Name + "：", reply, Palette.Moss, false);
                }
                finally
                {
                    if (!IsDisposed && !Disposing) picker.Enabled = start.Enabled = send.Enabled = true;
                }
            };
            input.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                send.PerformClick();
            };
            summary.Click += delegate
            {
                try { Clipboard.SetText("深夜圆桌 · " + DateTime.Now.ToString("M月d日") + Environment.NewLine + WindowsLines(transcript.Text)); copied.Text = "已复制"; }
                catch (System.Runtime.InteropServices.ExternalException) { copied.Text = "剪贴板正忙，请重试"; }
            };
            return page;
        }

        private Panel BuildDiary()
        {
            var page = Page("桌宠与日记");
            var stack = Palette.Stack(10);
            for (int i = 0; i < 9; i++) stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var actions = Palette.Row();
            var open = Palette.Button("唤出桌宠", true);
            var think = Palette.Button("让看山想一想", false);
            var refresh = Palette.Button("刷新日记", false);
            actions.Controls.Add(open);
            actions.Controls.Add(think);
            actions.Controls.Add(refresh);
            stack.Controls.Add(actions, 0, 0);
            var observe = new CheckBox { Text = "允许看山观察前台应用", Checked = petActivity.ObservationEnabled,
                AutoSize = true, ForeColor = Palette.Ink, Margin = new Padding(3, 5, 0, 3) };
            stack.Controls.Add(observe, 0, 1);
            string observationHint = "开启后，点击桌宠时它会参考支持的前台应用名称。应用名称只在本机临时使用。";
            var observeHint = Palette.Label(observationHint, 9, false);
            var analyze = new CheckBox { Text = "允许看山分析桌面行为生成待办", Checked = desk.TaskAnalysis,
                AutoSize = true, ForeColor = Palette.Ink, Margin = new Padding(3, 5, 0, 3) };
            var analysisHint = Palette.Label("开启后只记录支持的应用名称、活动时长和文档标题，不读取屏幕内容。", 9, false);
            stack.Controls.Add(observeHint, 0, 2);
            stack.Controls.Add(analyze, 0, 3);
            stack.Controls.Add(analysisHint, 0, 4);
            bool updatingObservation = false;
            observe.CheckedChanged += delegate
            {
                if (updatingObservation) return;
                bool enabled = observe.Checked;
                if (!enabled) petActivity.SetObservation(false);
                try
                {
                    desk.SetObservation(enabled);
                    petActivity.SetObservation(enabled);
                    if (enabled) petActivity.Observe(PetActivity.IdleDuration());
                    observeHint.Text = observationHint;
                }
                catch (Exception error)
                {
                    if (!(error is IOException || error is UnauthorizedAccessException)) throw;
                    updatingObservation = true;
                    try { observe.Checked = false; }
                    finally { updatingObservation = false; }
                    observeHint.Text = enabled ? "观察设置保存失败，开关仍为关闭。"
                        : "本次已关闭观察。设置暂时无法保存，重新打开软件后请检查开关。";
                }
            };
            var taskBar = Palette.Row();
            taskBar.Controls.Add(Palette.Label("跟进事项", 13, true));
            var editTask = Palette.Button("编辑待办", false);
            completeTask = Palette.Button("标为完成", false);
            taskBar.Controls.Add(editTask);
            taskBar.Controls.Add(completeTask);
            stack.Controls.Add(taskBar, 0, 5);
            taskStatus = Palette.Label("", 10, false);
            stack.SizeChanged += delegate
            {
                var width = new Size(Math.Max(160, stack.ClientSize.Width - 8), 0);
                observeHint.MaximumSize = analysisHint.MaximumSize = taskStatus.MaximumSize = width;
            };
            stack.Controls.Add(taskStatus, 0, 6);
            var diaryBar = Palette.Row();
            diaryBar.Controls.Add(Palette.Label("它的日记", 15, true));
            diaryFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 97, AccessibleName = "日记筛选" };
            diaryFilter.Items.AddRange(new object[] { "全部", "对话", "内心", "待办" });
            diaryFilter.SelectedIndex = 0;
            diaryBar.Controls.Add(diaryFilter);
            stack.Controls.Add(diaryBar, 0, 7);
            diaryStatus = Palette.Label("", 9, false);
            stack.Controls.Add(diaryStatus, 0, 8);
            diaryText = Palette.TextArea(true);
            diaryText.AccessibleName = "它的日记内容";
            stack.Controls.Add(diaryText, 0, 9);
            page.Controls.Add(stack);
            open.Click += delegate { ShowPet(); };
            think.Click += async delegate { await WritePetThought(true); };
            var summarizeTask = Palette.Button("现在总结桌面待办", false);
            actions.Controls.Add(summarizeTask);
            refresh.Click += delegate { RefreshDiary(); };
            editTask.Click += delegate { EditFollowUp(desk.Task ?? ""); };
            completeTask.Click += delegate { SaveFollowUp(null); };
            bool updatingAnalysis = false;
            analyze.CheckedChanged += delegate
            {
                if (updatingAnalysis) return;
                bool enabled = analyze.Checked;
                try
                {
                    desk.SetTaskAnalysis(enabled);
                    petActivity.Tasks.SetEnabled(enabled);
                    if (enabled) petActivity.Observe(PetActivity.IdleDuration(), true);
                    analysisHint.Text = enabled
                        ? "看山会根据支持的应用、活动时长和文档标题总结下一步，不读取屏幕内容。"
                        : "桌面分析已关闭。";
                }
                catch (Exception error)
                {
                    if (!(error is IOException || error is UnauthorizedAccessException)) throw;
                    updatingAnalysis = true;
                    try { analyze.Checked = desk.TaskAnalysis; }
                    finally { updatingAnalysis = false; }
                    analysisHint.Text = "分析设置保存失败，开关仍保持原状态。";
                }
            };
            summarizeTask.Click += async delegate { await AnalyzeDesktopTask(true); };
            diaryFilter.SelectedIndexChanged += delegate { RefreshDiary(); };
            RefreshDiary();
            return page;
        }

        private PetWindow ShowPet()
        {
            if (pet == null || pet.IsDisposed)
            {
                pet = new PetWindow(diary, desk, petActivity, RefreshDiary, online, () => connections,
                    delegate
                    {
                        OpenPage(0);
                        RestoreFromTray();
                    },
                    RestoreFromTray,
                    async delegate { await WritePetThought(true); });
                pet.Show();
            }
            pet.Activate();
            return pet;
        }

        private async Task WritePetThought(bool requested)
        {
            if (petJournal.Writing) return;
            var target = requested ? ShowPet() : null;
            if (target != null) target.ShowThought("我想一会儿……");
            try
            {
                string thought = await petJournal.Write(requested);
                if (thought == null || IsDisposed || Disposing) return;
                RefreshDiary();
                if (target != null && !target.IsDisposed) target.ShowThought(thought);
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException)) throw;
                if (IsDisposed || Disposing) return;
                string message = diary.ReadError ?? "日记暂时无法保存。";
                diaryStatus.Text = message;
                if (target != null && !target.IsDisposed) target.ShowThought(message);
            }
        }

        private void RefreshDiary()
        {
            var entries = diary.Latest();
            if (diaryFilter.SelectedIndex > 0)
            {
                string filter = (string)diaryFilter.SelectedItem;
                entries = entries.Where(entry => (entry.Kind ?? "").StartsWith(filter, StringComparison.Ordinal)).ToArray();
            }
            diaryStatus.Text = diary.ReadError ?? (entries.Length == 0
                ? (diaryFilter.SelectedIndex == 0 ? "说过的话和看山的内心想法会出现在这里。" : "这个分类暂时没有记录。")
                : "本机记录 · " + entries.Length + " 条");
            diaryText.Text = String.Join(Environment.NewLine + Environment.NewLine, entries.Select(e =>
                e.At.ToLocalTime().ToString("M月d日 HH:mm") + "  ·  " + e.Kind + Environment.NewLine +
                (String.IsNullOrEmpty(e.User) ? e.Reply : "你：" + e.User + Environment.NewLine + "看山：" + e.Reply)));
            taskStatus.Text = desk.ReadError ?? (String.IsNullOrEmpty(desk.Task) ? "还没有待办。可以从围读交给看山一件事。" : desk.Task);
            completeTask.Enabled = !String.IsNullOrEmpty(desk.Task);
            if (pet != null && !pet.IsDisposed) pet.RefreshTask();
        }

        private void SaveFollowUp(string task)
        {
            try { desk.SetTask(task); RefreshDiary(); }
            catch (IOException) { MessageBox.Show(this, desk.ReadError ?? "待办暂时无法保存。", "桌宠跟进"); }
            catch (UnauthorizedAccessException) { MessageBox.Show(this, "待办暂时无法保存。", "桌宠跟进"); }
        }

        private async Task AnalyzeDesktopTask(bool requested)
        {
            if (taskSuggestionWriting) return;
            if (!petActivity.Tasks.Enabled)
            {
                if (requested) diaryStatus.Text = "请先勾选「允许看山分析桌面行为生成待办」。";
                return;
            }
            if (!String.IsNullOrWhiteSpace(desk.Task))
            {
                if (requested) diaryStatus.Text = "当前已有待办事项。先点「标为完成」，再总结新的桌面待办。";
                return;
            }
            string evidence;
            DateTime now = DateTime.UtcNow;
            string suggestion = petActivity.Tasks.Suggest(now, requested, out evidence);
            if (String.IsNullOrWhiteSpace(suggestion))
            {
                if (requested)
                {
                    int recorded = (int)Math.Round(petActivity.Tasks.RecentSeconds(now));
                    diaryStatus.Text = recorded > 0
                        ? "看山还在观察（已记录约 " + recorded + " 秒连续活动，满 30 秒后即可总结）。"
                        : "看山还在观察，请先在支持的编辑器、文档或浏览器里连续活动约 30 秒。";
                }
                return;
            }
            taskSuggestionWriting = true;
            if (requested) diaryStatus.Text = "正在根据近期桌面活动总结待办…";
            try
            {
                if (connections.HasModel)
                {
                    try
                    {
                        string onlineSuggestion = await online.SuggestTask(connections, evidence);
                        if (!String.IsNullOrWhiteSpace(onlineSuggestion)) suggestion = onlineSuggestion.Trim();
                    }
                    catch (Exception) { }
                }
                if (String.IsNullOrWhiteSpace(desk.Task))
                {
                    SaveFollowUp(suggestion);
                    diary.Add("待办 · 看山", null, "我根据刚才的桌面活动总结了一件可以继续做的事：" + suggestion);
                    RefreshDiary();
                }
            }
            finally { taskSuggestionWriting = false; }
        }

        private void EditFollowUp(string initial)
        {
            using (var dialog = new Form { Text = "交给看山跟进", ClientSize = new Size(494, 181),
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, BackColor = Palette.Paper, Font = Font })
            {
                var layout = Palette.Stack(3);
                layout.Padding = new Padding(14);
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(Palette.Label("留一件下次要继续做的事。保存会更新当前待办。", 9, false), 0, 0);
                var text = Palette.TextArea(false);
                text.MaxLength = 240;
                text.Text = initial;
                text.AccessibleName = "交给看山的待办";
                layout.Controls.Add(text, 0, 1);
                var actions = Palette.Row();
                var save = Palette.Button("保存待办", true);
                var cancel = Palette.Button("取消", false);
                save.DialogResult = DialogResult.OK;
                save.Enabled = !String.IsNullOrWhiteSpace(text.Text);
                text.TextChanged += delegate { save.Enabled = !String.IsNullOrWhiteSpace(text.Text); };
                cancel.DialogResult = DialogResult.Cancel;
                actions.Controls.Add(save);
                actions.Controls.Add(cancel);
                layout.Controls.Add(actions, 0, 2);
                dialog.Controls.Add(layout);
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(this) == DialogResult.OK) SaveFollowUp(text.Text.Trim());
            }
        }
    }
}
