using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Kanshan
{
    internal sealed class PetWindow : Form
    {
        private static readonly Color ChromaKey = Color.FromArgb(255, 1, 2, 3);

        private readonly Diary diary;
        private readonly DeskState desk;
        private readonly PetActivity activity;
        private readonly Action changed;
        private readonly OnlineServices online;
        private readonly Func<Connections> settings;
        private readonly Action openDraft;
        private readonly Action openMain;
        private readonly Action triggerThought;

        private readonly TableLayoutPanel stack;
        private readonly Panel topBar;
        private readonly ComboBox rolePicker;
        private readonly CheckBox placement;
        private readonly Button framelessButton;
        private readonly Label mood;
        private readonly PictureBox figure;
        private readonly TableLayoutPanel chatRow;
        private readonly TextBox input;
        private readonly Button send;
        private readonly TableLayoutPanel handoff;
        private readonly Label taskLine;
        private readonly LinkLabel resume;
        private readonly ContextMenuStrip menu;
        private readonly ToolStripMenuItem menuFrameless;
        private readonly ToolStripMenuItem menuTopMost;
        private readonly ToolStripMenuItem[] menuRoleItems;

        private readonly Image wave, idle, sleepy, playful, working, thinking;
        private readonly Timer greeting = new Timer { Interval = 4000 };
        private readonly Timer bubbleTimer = new Timer { Interval = 7500 };

        private Role currentRole;
        private bool frameless;
        private bool replying;
        private bool away;
        private bool syncingUi;
        private bool dragging;
        private bool movedDuringDrag;
        private Point dragOriginScreen;
        private Point dragOriginForm;
        private int greetings;

        private static readonly string[] Greetings = {
            "收到你的招呼。今天有什么想说的吗？",
            "嗯，我在。想聊一会儿，还是一起坐会儿？",
            "见到你啦。可以说一件今天发生的小事。"
        };

        public PetWindow(Diary diary, DeskState desk, PetActivity activity, Action changed, OnlineServices online,
            Func<Connections> settings, Action openDraft, Action openMain, Action triggerThought)
        {
            this.diary = diary;
            this.desk = desk;
            this.activity = activity;
            this.changed = changed;
            this.online = online;
            this.settings = settings;
            this.openDraft = openDraft;
            this.openMain = openMain;
            this.triggerThought = triggerThought;

            currentRole = ReadingRoom.Roles[desk.PetRoleIndex];
            frameless = desk.FramelessPet;

            Text = "看山 · " + currentRole.Name;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Microsoft YaHei UI", 10);
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            TopMost = desk.Placement.TopMost ?? true;
            ShowInTaskbar = false;
            BackColor = Palette.Paper;
            ClientSize = new Size(332, 424);
            StartPosition = FormStartPosition.Manual;

            stack = Palette.Stack(5);
            stack.Padding = new Padding(12);
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));

            topBar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty, BackColor = Color.Transparent };
            ((TableLayoutPanel)topBar).ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ((TableLayoutPanel)topBar).ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ((TableLayoutPanel)topBar).ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            rolePicker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
                AccessibleName = "切换桌宠性格", Margin = new Padding(0, 3, 6, 3) };
            rolePicker.Items.AddRange(ReadingRoom.Roles);
            rolePicker.SelectedIndex = desk.PetRoleIndex;

            placement = new CheckBox { Text = "置顶", Checked = TopMost, AutoSize = true, Margin = new Padding(2, 6, 4, 2) };
            framelessButton = Palette.Button("悬浮", false);
            framelessButton.Padding = new Padding(7, 2, 7, 2);
            framelessButton.Margin = new Padding(0, 1, 0, 1);

            topBar.Controls.Add(rolePicker);
            topBar.Controls.Add(placement);
            topBar.Controls.Add(framelessButton);
            stack.Controls.Add(topBar, 0, 0);

            mood = Palette.Label(currentRole.Greeting, 10, false);
            mood.AutoSize = false;
            mood.Dock = DockStyle.Fill;
            mood.TextAlign = ContentAlignment.MiddleCenter;
            mood.BackColor = Palette.White;
            mood.ForeColor = Palette.Ink;
            mood.Padding = new Padding(8, 4, 8, 4);
            stack.Controls.Add(mood, 0, 1);

            wave = Palette.Art("wave.gif");
            idle = Palette.Art("idle.gif");
            sleepy = Palette.Art("sleepy.gif");
            playful = Palette.Art("playful.gif");
            working = Palette.Art("working.gif");
            thinking = Palette.Art("thinking.gif");

            figure = new PictureBox { Image = wave, Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom,
                Cursor = Cursors.Hand, BackColor = Color.Transparent, AccessibleName = "刘看山，左键打招呼、拖拽移动、右键打开菜单" };
            stack.Controls.Add(figure, 0, 2);

            chatRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, BackColor = Color.Transparent };
            chatRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            chatRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            input = new TextBox { Dock = DockStyle.Fill, MaxLength = 1000, Margin = new Padding(2, 6, 6, 3), AccessibleName = "跟看山说话" };
            send = Palette.Button("说", true);
            send.Padding = new Padding(12, 4, 12, 4);
            chatRow.Controls.Add(input, 0, 0);
            chatRow.Controls.Add(send, 1, 0);
            stack.Controls.Add(chatRow, 0, 3);

            handoff = Palette.Stack(2);
            handoff.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            handoff.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            handoff.BackColor = Palette.Surface;
            handoff.Padding = new Padding(8, 3, 4, 3);
            taskLine = Palette.Label("", 9, false);
            taskLine.AutoSize = false;
            taskLine.Dock = DockStyle.Fill;
            taskLine.Margin = Padding.Empty;
            handoff.Controls.Add(taskLine, 0, 0);
            resume = new LinkLabel { Text = "打开围读草稿", AutoSize = true, LinkColor = Palette.Moss, Margin = Padding.Empty };
            resume.LinkClicked += delegate { if (openDraft != null) openDraft(); };
            handoff.Controls.Add(resume, 0, 1);
            stack.Controls.Add(handoff, 0, 4);

            Controls.Add(stack);
            Palette.Apply(this);

            menu = new ContextMenuStrip();
            var roleMenu = new ToolStripMenuItem("切换看山性格");
            menuRoleItems = new ToolStripMenuItem[ReadingRoom.Roles.Length];
            for (int i = 0; i < ReadingRoom.Roles.Length; i++)
            {
                int idx = i;
                var item = new ToolStripMenuItem(ReadingRoom.Roles[i].ToString());
                item.Checked = idx == desk.PetRoleIndex;
                item.Click += delegate { SelectRole(idx); };
                menuRoleItems[i] = item;
                roleMenu.DropDownItems.Add(item);
            }
            menuFrameless = new ToolStripMenuItem("简洁透明悬浮模式") { Checked = frameless };
            menuFrameless.Click += delegate { SetFrameless(!frameless); };
            menuTopMost = new ToolStripMenuItem("窗口置顶") { Checked = TopMost };
            menuTopMost.Click += delegate { SetTopMost(!TopMost); };
            menu.Items.Add(roleMenu);
            menu.Items.Add(menuFrameless);
            menu.Items.Add(menuTopMost);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("让看山想一想", null, delegate { if (triggerThought != null) triggerThought(); });
            menu.Items.Add("打开围读草稿", null, delegate { if (openDraft != null) openDraft(); });
            menu.Items.Add("打开主窗口", null, delegate { if (openMain != null) openMain(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("隐藏桌宠", null, delegate { Close(); });
            ContextMenuStrip = menu;
            figure.ContextMenuStrip = menu;
            mood.ContextMenuStrip = menu;

            RefreshTask();
            ApplyFramelessMode(false);
            RestorePlacement();

            rolePicker.SelectedIndexChanged += delegate
            {
                if (!syncingUi && rolePicker.SelectedIndex >= 0) SelectRole(rolePicker.SelectedIndex);
            };
            placement.CheckedChanged += delegate
            {
                if (!syncingUi) SetTopMost(placement.Checked);
            };
            framelessButton.Click += delegate { SetFrameless(!frameless); };
            send.Click += async delegate { await Talk(); };
            input.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                send.PerformClick();
            };

            figure.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                dragging = true;
                movedDuringDrag = false;
                dragOriginScreen = Cursor.Position;
                dragOriginForm = Location;
            };
            figure.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (!dragging) return;
                Point now = Cursor.Position;
                int dx = now.X - dragOriginScreen.X;
                int dy = now.Y - dragOriginScreen.Y;
                if (!movedDuringDrag && Math.Abs(dx) <= 4 && Math.Abs(dy) <= 4) return;
                movedDuringDrag = true;
                Location = new Point(dragOriginForm.X + dx, dragOriginForm.Y + dy);
            };
            figure.MouseUp += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left || !dragging) return;
                dragging = false;
                if (movedDuringDrag) SavePlacement();
                else Greet();
            };
            figure.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                if (frameless)
                {
                    SetFrameless(false);
                    input.Focus();
                }
                else
                {
                    PlayGesture(playful, currentRole.Name == "大鹏" ? "走！别光戳我，挑件小事动起来。"
                        : currentRole.Name == "阿柚" ? "……戳我干嘛，有话快说。"
                        : currentRole.Name == "陈" ? "行。有新问题就写下来。"
                        : currentRole.Name == "小满" ? "诶，痒……我正认真听着呢。"
                        : "嗯，我在呢。想说什么都可以。");
                }
            };

            greeting.Tick += delegate
            {
                greeting.Stop();
                figure.Image = ResolveCalmImage();
            };
            bubbleTimer.Tick += delegate
            {
                bubbleTimer.Stop();
                if (frameless && !replying) mood.Visible = false;
            };
            Shown += delegate { RestorePlacement(); greeting.Start(); };
            FormClosed += delegate
            {
                SavePlacement();
                greeting.Dispose();
                bubbleTimer.Dispose();
                menu.Dispose();
                figure.Image = null;
                idle.Dispose();
                wave.Dispose();
                sleepy.Dispose();
                playful.Dispose();
                working.Dispose();
                thinking.Dispose();
            };
        }

        private Image ResolveCalmImage()
        {
            if (replying) return thinking;
            if (away) return sleepy;
            string recent = activity != null ? activity.RecentApp() : null;
            if (!String.IsNullOrEmpty(desk.Task) || PetActivity.IsWorkApp(recent)) return working;
            return idle;
        }

        private void SelectRole(int index)
        {
            if (index < 0 || index >= ReadingRoom.Roles.Length) return;
            currentRole = ReadingRoom.Roles[index];
            Text = "看山 · " + currentRole.Name;
            syncingUi = true;
            try
            {
                rolePicker.SelectedIndex = index;
                for (int i = 0; i < menuRoleItems.Length; i++) menuRoleItems[i].Checked = i == index;
            }
            finally { syncingUi = false; }
            try { desk.SetPetRole(index); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            PlayGesture(wave, currentRole.Greeting);
        }

        private void SetTopMost(bool value)
        {
            TopMost = value;
            syncingUi = true;
            try
            {
                placement.Checked = value;
                menuTopMost.Checked = value;
            }
            finally { syncingUi = false; }
            SavePlacement();
        }

        private void SetFrameless(bool value)
        {
            if (frameless == value) return;
            frameless = value;
            menuFrameless.Checked = value;
            try { desk.SetFrameless(value); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            ApplyFramelessMode(true);
        }

        private void ApplyFramelessMode(bool preserveBottomRight)
        {
            Point anchor = new Point(Right, Bottom);
            SuspendLayout();
            try
            {
                if (frameless)
                {
                    FormBorderStyle = FormBorderStyle.None;
                    BackColor = ChromaKey;
                    TransparencyKey = ChromaKey;
                    stack.BackColor = ChromaKey;
                    stack.Padding = new Padding(6);
                    topBar.Visible = false;
                    chatRow.Visible = false;
                    handoff.Visible = false;
                    stack.RowStyles[0] = new RowStyle(SizeType.Absolute, 0);
                    stack.RowStyles[1] = new RowStyle(SizeType.Absolute, 60);
                    stack.RowStyles[3] = new RowStyle(SizeType.Absolute, 0);
                    stack.RowStyles[4] = new RowStyle(SizeType.Absolute, 0);
                    mood.Visible = true;
                    mood.BackColor = Palette.White;
                    ClientSize = new Size(228, 286);
                    bubbleTimer.Stop();
                    bubbleTimer.Start();
                }
                else
                {
                    TransparencyKey = Color.Empty;
                    FormBorderStyle = FormBorderStyle.FixedToolWindow;
                    BackColor = Palette.Paper;
                    stack.BackColor = Color.Transparent;
                    stack.Padding = new Padding(12);
                    topBar.Visible = true;
                    chatRow.Visible = true;
                    handoff.Visible = true;
                    stack.RowStyles[0] = new RowStyle(SizeType.AutoSize);
                    stack.RowStyles[1] = new RowStyle(SizeType.Absolute, 68);
                    stack.RowStyles[3] = new RowStyle(SizeType.AutoSize);
                    stack.RowStyles[4] = new RowStyle(SizeType.Absolute, 58);
                    mood.Visible = true;
                    bubbleTimer.Stop();
                    ClientSize = new Size(332, 424);
                }
            }
            finally { ResumeLayout(true); }

            if (preserveBottomRight)
            {
                Rectangle area = Screen.FromControl(this).WorkingArea;
                int x = Math.Max(area.Left, Math.Min(anchor.X - Width, area.Right - Width));
                int y = Math.Max(area.Top, Math.Min(anchor.Y - Height, area.Bottom - Height));
                Location = new Point(x, y);
                SavePlacement();
            }
        }

        private void PlayGesture(Image animation, string message)
        {
            if (!replying && !String.IsNullOrEmpty(message)) ShowBubble(message);
            figure.Image = animation;
            greeting.Stop();
            greeting.Start();
        }

        private void ShowBubble(string text)
        {
            mood.Text = ShortText(text, 160);
            mood.Visible = true;
            if (frameless)
            {
                bubbleTimer.Stop();
                bubbleTimer.Start();
            }
        }

        protected override void WndProc(ref Message message)
        {
            const int MouseActivate = 0x0021;
            if (message.Msg == MouseActivate && activity != null && activity.ObservationEnabled)
                activity.Observe(PetActivity.IdleDuration());
            base.WndProc(ref message);
        }

        private void Greet()
        {
            string app = activity != null ? activity.RecentApp() : null;
            string line = null;
            if (!replying)
            {
                if (away) line = "你回来啦。想说说刚才在忙什么吗？";
                else if (app != null) line = "刚才的前台应用是 " + app + "。要聊聊手头这件事吗？";
                else
                {
                    line = greetings == 0 ? currentRole.Greeting : Greetings[greetings % Greetings.Length];
                    greetings = (greetings + 1) % Greetings.Length;
                }
            }
            away = false;
            PlayGesture(wave, line);
            if (!frameless) input.Focus();
        }

        internal void UpdateActivity(bool isAway)
        {
            away = isAway;
            if (!greeting.Enabled) figure.Image = ResolveCalmImage();
        }

        internal void ShowThought(string thought)
        {
            if (!replying)
            {
                ShowBubble(thought);
                if (!greeting.Enabled)
                {
                    figure.Image = thought.Contains("我想一会儿") ? thinking : ResolveCalmImage();
                }
            }
        }

        internal void RefreshTask()
        {
            bool hasTask = !String.IsNullOrEmpty(desk.Task);
            taskLine.Text = hasTask ? "还要一起做 · " + ShortText(desk.Task, 54) : "当前没有跟进事项。";
            resume.Visible = hasTask;
            if (!greeting.Enabled && !replying) figure.Image = ResolveCalmImage();
        }

        private void RestorePlacement()
        {
            DeskData placementData = desk.Placement;
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            if (placementData.X.HasValue && placementData.Y.HasValue)
            {
                var saved = new Rectangle(placementData.X.Value, placementData.Y.Value, Width, Height);
                Screen match = Screen.AllScreens.FirstOrDefault(screen => screen.WorkingArea.IntersectsWith(saved));
                if (match != null)
                {
                    area = match.WorkingArea;
                    Location = new Point(Math.Max(area.Left, Math.Min(saved.X, area.Right - Width)),
                        Math.Max(area.Top, Math.Min(saved.Y, area.Bottom - Height)));
                    return;
                }
            }
            Location = new Point(Math.Max(area.Left, area.Right - Width - 20), Math.Max(area.Top, area.Bottom - Height - 20));
        }

        private void SavePlacement()
        {
            if (WindowState != FormWindowState.Normal) return;
            try { desk.SetPlacement(Location.X, Location.Y, TopMost); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private string RecentContext()
        {
            return String.Join(Environment.NewLine, diary.Latest().Where(e => e.User != null).Take(3).Reverse().Select(e =>
                "你：" + ShortText(e.User) + Environment.NewLine + "看山：" + ShortText(e.Reply)));
        }

        private static string ShortText(string text, int length = 220)
        {
            if (String.IsNullOrEmpty(text)) return "";
            return text.Length <= length ? text : text.Substring(0, length) + "…";
        }

        private async Task Talk()
        {
            string text = input.Text.Trim();
            if (text.Length == 0 || replying) return;
            away = false;
            input.Clear();

            if (CrisisGuard.IsCrisis(text))
            {
                ShowBubble("我在，但我先退出角色扮演——请查看心理援助热线信息。");
                Save("安全提示", text, CrisisGuard.HelplineReply);
                MessageBox.Show(this, CrisisGuard.HelplineReply, "请寻求身边的专业支持", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string reply = PetReplies.Respond(text, currentRole);
            Connections config = settings();
            bool positive = text.Contains("谢谢") || text.Contains("开心") || text.Contains("棒") || text.Contains("喜欢") || text.Contains("完成");
            if (!config.HasModel)
            {
                PlayGesture(positive ? playful : wave, reply);
                Save("对话 · " + currentRole.Name, text, reply);
                return;
            }
            replying = true;
            figure.Image = thinking;
            ShowBubble("嗯……让我想想。");
            try
            {
                reply = await online.Reply(config, currentRole, RecentContext(), text);
                if (IsDisposed || Disposing) return;
                replying = false;
                PlayGesture(positive ? playful : idle, reply);
                Save("对话 · " + currentRole.Name + " · AI", text, reply);
            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing) return;
                replying = false;
                ShowBubble(reply + Environment.NewLine + "（" + MainWindow.ConnectionError(ex) + "）");
                figure.Image = ResolveCalmImage();
                Save("对话 · " + currentRole.Name + " · 本地", text, reply);
            }
            finally { replying = false; }
        }

        private void Save(string kind, string user, string reply)
        {
            try { diary.Add(kind, user, reply); changed(); }
            catch (IOException) { mood.Text += "（日记暂时无法保存）"; }
            catch (UnauthorizedAccessException) { mood.Text += "（日记暂时无法保存）"; }
        }
    }
}
