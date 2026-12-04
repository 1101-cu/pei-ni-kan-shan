using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Kanshan
{
    internal sealed class RoundtableDemo : Form
    {
        private enum Stage { Invitation, Waiting, AtTable, Listening, Closed, Declined }

        private readonly Role host;
        private readonly OnlineServices online;
        private readonly Connections config;
        private readonly TextBox transcript;
        private readonly TextBox chatInput;
        private readonly Button chatSend;
        private readonly TableLayoutPanel chatBar;
        private readonly Label status;
        private readonly Label progress;
        private readonly Button next, secondary, carry;
        private readonly ComboBox topics;
        private readonly string[][] stories;
        private CancellationTokenSource busyToken;
        private Stage stage;
        private bool discussed;
        private int userTurns;
        private string customSummary;
        private string customFollowUp;
        public string FollowUp { get; private set; }

        private static readonly string[][] Stories = {
            new[] { "第一份实习不太适合我", "我投之前只看了公司名，进去才发现每天的工作和想象差很多。",
                "我也有过类似的落差。第一次面试时可以问一句：这岗位每周最常做的三件事是什么？",
                "下次面试前，各写下三个想确认的日常任务。" },
            new[] { "明明列了清单，还是迟迟没开始", "我的待办第一项写着做完报告，光看见它就想关掉。",
                "我会先写一个不用做完的动作，比如把上一次的报告打开，找一个可以复用的段落。",
                "今晚先把一项大任务改成五分钟内能做的动作。" }
        };

        public RoundtableDemo(Role host, string suggestedTopic, OnlineServices online, Connections config)
        {
            this.host = host;
            this.online = online;
            this.config = config;
            stories = String.IsNullOrWhiteSpace(suggestedTopic) ? Stories : new[] {
                new[] { suggestedTopic,
                    "我想先说说为什么我在意这个议题：我还没分清自己的经历和我想下的结论。",
                    "我愿意先听一个具体的例子，再一起看看这个判断在哪些时候成立。",
                    "每人带走一个问题，找一个具体例子，下次再对照。" }
            }.Concat(Stories).ToArray();

            Text = config != null && config.HasModel ? "双人圆桌 · AI 互动模式" : "双人圆桌 · 交互演示";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimumSize = new Size(580, 460);
            ClientSize = new Size(740, 540);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = new Font("Microsoft YaHei UI", 10);

            var layout = Palette.Stack(7);
            layout.Padding = new Padding(20);
            for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(Palette.Label("从邀请到看山退场", 18, true), 0, 0);
            topics = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Dock = DockStyle.Fill, AccessibleName = "圆桌议题" };
            topics.Items.AddRange(stories.Select(s => (object)s[0]).ToArray());
            layout.Controls.Add(topics, 0, 1);

            status = Palette.Label("", 9, false);
            layout.Controls.Add(status, 0, 2);

            progress = Palette.Label("", 10, true);
            progress.ForeColor = Palette.Moss;
            progress.Margin = new Padding(0, 1, 0, 8);
            layout.Controls.Add(progress, 0, 3);

            transcript = Palette.TextArea(true);
            transcript.AccessibleName = "圆桌记录";
            layout.Controls.Add(transcript, 0, 4);

            chatBar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 2, 0, 6) };
            chatBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            chatBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            chatInput = new TextBox { Dock = DockStyle.Fill, MaxLength = 600, Margin = new Padding(0, 6, 6, 2), AccessibleName = "作为参与者 A 发言" };
            chatSend = Palette.Button("参与发言", true);
            chatBar.Controls.Add(chatInput, 0, 0);
            chatBar.Controls.Add(chatSend, 1, 0);
            chatBar.Visible = false;
            layout.Controls.Add(chatBar, 0, 5);

            var actions = Palette.Row();
            next = Palette.Button("", true);
            secondary = Palette.Button("", false);
            carry = Palette.Button("交给桌宠跟进", false);
            carry.Click += delegate
            {
                if (stage != Stage.Closed || !discussed) return;
                FollowUp = !String.IsNullOrWhiteSpace(customFollowUp) ? customFollowUp : ActiveStory()[3];
                DialogResult = DialogResult.OK;
                Close();
            };
            actions.Controls.Add(next);
            actions.Controls.Add(secondary);
            actions.Controls.Add(carry);
            layout.Controls.Add(actions, 0, 6);

            layout.SizeChanged += delegate
            {
                status.MaximumSize = new Size(Math.Max(200, layout.ClientSize.Width - layout.Padding.Horizontal), 0);
            };
            Controls.Add(layout);
            Palette.Apply(this);

            next.Click += async delegate { await Advance(); };
            secondary.Click += async delegate { await Alternate(); };
            chatSend.Click += async delegate { await SendUserTurn(); };
            chatInput.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                chatSend.PerformClick();
            };
            topics.SelectedIndexChanged += delegate { Reset(); };
            FormClosed += delegate { if (busyToken != null) busyToken.Cancel(); };
            topics.SelectedIndex = 0;
        }

        private bool IsOnline { get { return online != null && config != null && config.HasModel; } }

        private string[] ActiveStory()
        {
            if (topics.SelectedIndex >= 0 && topics.SelectedIndex < stories.Length) return stories[topics.SelectedIndex];
            string custom = String.IsNullOrWhiteSpace(topics.Text) ? stories[0][0] : topics.Text.Trim();
            return new[]
            {
                custom,
                "我也在为「" + custom + "」这件事反复权衡，想听听别人的真实做法。",
                "我以前遇到类似处境时，最有用的是先写下最小的一步，别一开始就把全部负担扛在肩上。",
                "围绕「" + custom + "」，明天先完成一个五分钟内能验证的小动作。"
            };
        }

        private void SetBusy(bool busy)
        {
            next.Enabled = secondary.Enabled = carry.Enabled = topics.Enabled = chatSend.Enabled = !busy;
            chatInput.ReadOnly = busy;
        }

        private void SetStage(Stage value, string caption, string primary, string alternate)
        {
            stage = value;
            string modeTag = IsOnline ? "AI 互动 · 可亲自输入发言，看山与匿名同伴会实时回应" : "本地演示 · 可点推进按钮，也可在开桌后亲自试说一句";
            status.Text = modeTag + "  |  " + caption;
            var steps = new[] { "确认议题", "双方同意", "主持开场", "退到幕后", "纪要" };
            int active = value == Stage.Declined ? 0 : (int)value;
            progress.Text = String.Join("   →   ", steps.Select((step, index) => index == active ? "【" + step + "】" : step));
            next.Text = primary;
            secondary.Text = alternate ?? "";
            secondary.Visible = alternate != null;
            carry.Visible = stage == Stage.Closed && discussed;
            chatBar.Visible = stage == Stage.AtTable || stage == Stage.Listening;
            if (chatBar.Visible) chatInput.Focus();
        }

        private void Add(string text)
        {
            if (transcript.TextLength > 0) transcript.AppendText(Environment.NewLine + Environment.NewLine);
            transcript.AppendText(text);
            transcript.SelectionStart = transcript.TextLength;
            transcript.ScrollToCaret();
        }

        private void Reset()
        {
            if (busyToken != null) busyToken.Cancel();
            discussed = false;
            userTurns = 0;
            customSummary = null;
            customFollowUp = null;
            transcript.Clear();
            chatInput.Clear();
            string topic = ActiveStory()[0];
            Add(host.Name + "：我找到一位也想聊这个话题的人。你愿意只分享这个议题，邀请对方坐一会儿吗？"
                + Environment.NewLine + "公开议题：「" + topic + "」");
            SetStage(Stage.Invitation, "先确认愿意分享的话题。", "同意发送邀请", "留在一对一");
        }

        private async Task SendUserTurn()
        {
            string text = chatInput.Text.Trim();
            if (text.Length == 0 || busyToken != null) return;
            if (stage != Stage.AtTable && stage != Stage.Listening) return;
            chatInput.Clear();
            Add("你（参与者 A）：" + text);
            discussed = true;
            userTurns++;

            if (CrisisGuard.IsCrisis(text))
            {
                Add("【安全提示 · 退出角色扮演】" + Environment.NewLine + CrisisGuard.HelplineReply);
                SetStage(Stage.Listening, "已触发心理安全护栏，退出角色扮演。", "结束并看纪要", null);
                return;
            }

            if (IsOnline)
            {
                busyToken = new CancellationTokenSource();
                var current = busyToken;
                SetBusy(true);
                status.Text = "正在等待匿名同伴与 " + host.Name + " 回应…";
                try
                {
                    string context = transcript.Text;
                    if (context.Length > 2400) context = context.Substring(context.Length - 2400);
                    var turn = await online.RoundtableTurn(config, host, ActiveStory()[0], context, text,
                        userTurns, stage == Stage.Listening, current.Token);
                    if (IsDisposed || Disposing) return;
                    if (!String.IsNullOrWhiteSpace(turn.PeerReply))
                        Add("匿名同伴（参与者 B）：" + turn.PeerReply);
                    if (!String.IsNullOrWhiteSpace(turn.HostReply))
                        Add(host.Name + "：" + turn.HostReply);
                    if (stage == Stage.AtTable && (turn.ShouldStepBack || userTurns >= 2))
                    {
                        if (String.IsNullOrWhiteSpace(turn.HostReply))
                            Add(host.Name + "：你们已经聊到一起了，我先退到幕后。有需要再叫我。");
                        SetStage(Stage.Listening, "双方聊开了，看山退到幕后，你仍可继续发言。", "结束并看纪要", "请看山回来");
                    }
                    else
                    {
                        SetStage(stage, "你可以继续发言，或随时结束并生成纪要。",
                            stage == Stage.AtTable ? "看示例接话" : "结束并看纪要",
                            stage == Stage.AtTable ? "结束圆桌" : "请看山回来");
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    if (!IsDisposed && !Disposing)
                    {
                        Add("匿名同伴（本地回退）：" + ActiveStory()[2]);
                        status.Text = "在线回应暂不可用（" + MainWindow.ConnectionError(ex) + "），已使用本地回应。";
                    }
                }
                finally
                {
                    if (busyToken == current) busyToken = null;
                    current.Dispose();
                    if (!IsDisposed && !Disposing) SetBusy(false);
                }
            }
            else
            {
                Add("匿名同伴（本地演示）：" + (userTurns == 1 ? ActiveStory()[2] : "听你这么说，我也觉得把问题拆小一点会轻松很多。你最想先改哪一步？"));
                if (stage == Stage.AtTable && userTurns >= 1)
                {
                    Add(host.Name + "：你们已经聊到一起了，我坐旁边。有需要再叫我。");
                    SetStage(Stage.Listening, "双方开始交流，看山退到幕后。可继续发言或看纪要。", "结束并看纪要", "请看山回来");
                }
            }
        }

        private async Task Advance()
        {
            switch (stage)
            {
                case Stage.Invitation:
                    Add("邀请预览：对方只会看到上面的议题。两边都同意后才会开桌。");
                    SetStage(Stage.Waiting, "等待另一位参与者确认。", "模拟对方接受", "模拟对方婉拒");
                    break;
                case Stage.Waiting:
                    Add("对方已接受。" + Environment.NewLine + host.Name +
                        "：我们各选一个具体的时刻说说吧。是谁先发现这件事不对劲的？");
                    SetStage(Stage.AtTable, "双方入座，可以直接在下方输入框发言，或点按钮看示例。", "看双方怎么接话", "结束圆桌");
                    break;
                case Stage.AtTable:
                    Add("参与者 A（示例）：" + ActiveStory()[1] + Environment.NewLine + "参与者 B（示例）：" + ActiveStory()[2]);
                    Add(host.Name + "：你们已经聊到一起了，我坐旁边。有需要再叫我。");
                    discussed = true;
                    SetStage(Stage.Listening, "双方开始交流，看山退到幕后。", "结束并看纪要", "请看山回来");
                    break;
                case Stage.Listening:
                    await CloseTable();
                    break;
                case Stage.Closed:
                    CopySummary();
                    break;
                case Stage.Declined:
                    Reset();
                    break;
            }
        }

        private async Task Alternate()
        {
            switch (stage)
            {
                case Stage.Invitation:
                case Stage.Waiting:
                    Add("圆桌未开启。你可以继续一对一聊天。");
                    SetStage(Stage.Declined, "未达到双方同意，邀请结束。", "重新演示", null);
                    break;
                case Stage.AtTable:
                    await CloseTable();
                    break;
                case Stage.Listening:
                    Add(host.Name + "：我回来了。你们各自想带走哪一个五分钟内能试的小动作？");
                    SetStage(Stage.Listening, "主持人回应召回，其余时间把话留给两位参与者。", "结束并看纪要", null);
                    break;
                case Stage.Closed:
                    Reset();
                    break;
            }
        }

        private string Summary()
        {
            string topic = ActiveStory()[0];
            if (!discussed)
                return "深夜圆桌 · 纪要" + Environment.NewLine + "议题：" + topic + Environment.NewLine + "本桌提前结束，暂无交流纪要。";
            if (!String.IsNullOrWhiteSpace(customSummary))
                return "深夜圆桌 · AI 纪要" + Environment.NewLine + "议题：" + topic + Environment.NewLine
                    + "核心共鸣：" + customSummary + Environment.NewLine
                    + "下一步：" + (String.IsNullOrWhiteSpace(customFollowUp) ? ActiveStory()[3] : customFollowUp);
            return "深夜圆桌 · 纪要" + Environment.NewLine + "议题：" + topic + Environment.NewLine
                + "下一步：" + ActiveStory()[3];
        }

        private async Task CloseTable()
        {
            if (discussed && userTurns > 0 && IsOnline && busyToken == null)
            {
                busyToken = new CancellationTokenSource();
                var current = busyToken;
                SetBusy(true);
                status.Text = host.Name + " 正在整理本桌纪要与下一步…";
                try
                {
                    var result = await online.RoundtableSummary(config, host, ActiveStory()[0], transcript.Text, current.Token);
                    if (!IsDisposed && !Disposing)
                    {
                        customSummary = result.Summary;
                        customFollowUp = result.FollowUp;
                    }
                }
                catch (Exception) { }
                finally
                {
                    if (busyToken == current) busyToken = null;
                    current.Dispose();
                    if (!IsDisposed && !Disposing) SetBusy(false);
                }
            }
            if (IsDisposed || Disposing) return;
            Add(Summary());
            SetStage(Stage.Closed, "散桌。可复制纪要或将下一步交给桌宠跟进。", "复制纪要", "重新开始");
        }

        private void CopySummary()
        {
            try { Clipboard.SetText(Summary()); status.Text = "纪要已复制。"; }
            catch (System.Runtime.InteropServices.ExternalException) { status.Text = "剪贴板正忙，请重试。"; }
        }
    }
}
