using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Kanshan
{
    internal sealed class PetActivity
    {
        internal static readonly TimeSpan AwayAfter = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan ObservationLifetime = TimeSpan.FromSeconds(30);
        private static readonly Dictionary<string, string> Apps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "chrome", "Chrome" }, { "msedge", "Edge" }, { "firefox", "Firefox" }, { "brave", "Brave" },
            { "code", "VS Code" }, { "cursor", "Cursor" }, { "devenv", "Visual Studio" }, { "codex", "Codex" },
            { "idea64", "IntelliJ IDEA" }, { "pycharm64", "PyCharm" },
            { "winword", "Word" }, { "excel", "Excel" }, { "powerpnt", "PowerPoint" }, { "wps", "WPS" },
            { "wechat", "微信" }, { "weixin", "微信" }, { "feishu", "飞书" }, { "dingtalk", "钉钉" },
            { "notepad", "记事本" }, { "obsidian", "Obsidian" }, { "notion", "Notion" }
        };

        private readonly uint ownProcess;
        private string lastApp;
        private DateTime observedAt;

        public bool ObservationEnabled { get; private set; }
        public PetTaskActivity Tasks { get; private set; }

        public PetActivity(bool observationEnabled, bool taskAnalysisEnabled)
        {
            ObservationEnabled = observationEnabled;
            Tasks = new PetTaskActivity(taskAnalysisEnabled);
            using (var process = Process.GetCurrentProcess()) ownProcess = (uint)process.Id;
        }

        public static TimeSpan? IdleDuration()
        {
            var input = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
            if (!GetLastInputInfo(ref input)) return null;
            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - input.Tick));
        }

        public void Observe(TimeSpan? idle, bool sampleTask = false)
        {
            string app = ObserveForeground(idle);
            if (!sampleTask || !Tasks.Enabled) return;
            bool active = idle.HasValue && idle.Value < TimeSpan.FromSeconds(30);
            string title = active && PetTaskActivity.SupportsTitle(app) ? ForegroundTitle() : null;
            Tasks.Record(DateTime.UtcNow, active ? app : null, title);
        }

        private string ObserveForeground(TimeSpan? idle)
        {
            if ((!ObservationEnabled && !Tasks.Enabled) || !idle.HasValue || idle.Value >= AwayAfter)
            {
                Clear();
                return null;
            }

            uint processId;
            var window = GetForegroundWindow();
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out processId) == 0 || processId == 0)
            {
                Clear();
                return null;
            }
            if (processId == ownProcess) return null;
            Clear();
            try
            {
                using (var process = Process.GetProcessById((int)processId))
                {
                    string app;
                    if (!Apps.TryGetValue(process.ProcessName, out app)) return null;
                    if (ObservationEnabled)
                    {
                        lastApp = app;
                        observedAt = DateTime.UtcNow;
                    }
                    return app;
                }
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        private static string ForegroundTitle()
        {
            IntPtr window = GetForegroundWindow();
            var title = new StringBuilder(256);
            return GetWindowText(window, title, title.Capacity) > 0 ? title.ToString() : null;
        }

        public string RecentApp()
        {
            return ObservationEnabled && DateTime.UtcNow - observedAt <= ObservationLifetime ? lastApp : null;
        }

        public static bool IsWorkApp(string app)
        {
            return app == "VS Code" || app == "Cursor" || app == "Visual Studio" || app == "Codex" ||
                app == "IntelliJ IDEA" || app == "PyCharm" || app == "Word" || app == "Excel" ||
                app == "PowerPoint" || app == "WPS" || app == "Obsidian" || app == "Notion";
        }

        public void SetObservation(bool enabled)
        {
            ObservationEnabled = enabled;
            Clear();
        }

        private void Clear()
        {
            lastApp = null;
            observedAt = DateTime.MinValue;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LastInput
        {
            public uint Size;
            public uint Tick;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LastInput input);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr window, StringBuilder text, int maximum);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    }

    internal sealed class PetTaskActivity
    {
        private static readonly TimeSpan Retention = TimeSpan.FromMinutes(30);
        private static readonly Dictionary<string, string> DocumentApps = new Dictionary<string, string>
        {
            { "VS Code", "Visual Studio Code" }, { "Cursor", "Cursor" }, { "Visual Studio", "Microsoft Visual Studio" },
            { "Word", "Word" }, { "Excel", "Excel" }, { "PowerPoint", "PowerPoint" },
            { "WPS", "WPS Office" }, { "记事本", "记事本" }, { "Obsidian", "Obsidian" }
        };

        private sealed class Sample
        {
            public DateTime At;
            public string App, Document;
            public double Seconds;
        }

        private readonly List<Sample> samples = new List<Sample>();
        private DateTime previousAt;
        private string previousApp, previousDocument;
        public bool Enabled { get; private set; }

        public PetTaskActivity(bool enabled) { Enabled = enabled; }

        public void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            Reset();
        }

        public void Reset()
        {
            samples.Clear();
            previousAt = DateTime.MinValue;
            previousApp = previousDocument = null;
        }

        public static bool SupportsTitle(string app) { return app != null && DocumentApps.ContainsKey(app); }

        private static string DocumentName(string app, string title)
        {
            if (!SupportsTitle(app) || String.IsNullOrWhiteSpace(title)) return null;
            string suffix = " - " + DocumentApps[app];
            if (!title.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) return null;
            string document = title.Substring(0, title.Length - suffix.Length).Split(
                new[] { " - " }, StringSplitOptions.None)[0].Trim(' ', '*', '●');
            if (document.Length == 0 || document.Equals("Untitled", StringComparison.OrdinalIgnoreCase) ||
                document.StartsWith("无标题", StringComparison.Ordinal)) return null;
            return document.Length <= 42 ? document : document.Substring(0, 42) + "…";
        }

        public void Record(DateTime now, string app, string title)
        {
            if (!Enabled) return;
            samples.RemoveAll(sample => sample.At < now - Retention || sample.At > now);
            string document = DocumentName(app, title);
            double elapsed = (now - previousAt).TotalSeconds;
            if (app != null && app == previousApp && elapsed > 0 && elapsed <= 25)
                samples.Add(new Sample { At = now, App = app, Document = document ?? previousDocument, Seconds = Math.Min(elapsed, 20) });
            previousAt = now;
            previousApp = app;
            previousDocument = document;
        }

        public double RecentSeconds(DateTime now)
        {
            return samples.Where(sample => sample.At >= now - Retention && sample.At <= now).Sum(sample => sample.Seconds);
        }

        public string Suggest(DateTime now, bool requested, out string evidence)
        {
            evidence = null;
            if (!Enabled) return null;
            var recent = samples.Where(sample => sample.At >= now - Retention && sample.At <= now).ToArray();
            if (recent.Sum(sample => sample.Seconds) < (requested ? 30 : 300)) return null;
            var ranked = recent.GroupBy(sample => sample.App)
                .Select(group => new { App = group.Key, Seconds = group.Sum(sample => sample.Seconds), Samples = group })
                .OrderByDescending(group => group.Seconds).ToArray();
            var main = ranked[0];
            var document = main.Samples.Where(sample => sample.Document != null).GroupBy(sample => sample.Document)
                .Select(group => new { Title = group.Key, Seconds = group.Sum(sample => sample.Seconds) })
                .OrderByDescending(group => group.Seconds).FirstOrDefault();
            evidence = "最近活动 · " + String.Join("、", ranked.Take(2).Select(group =>
                group.App + " 约 " + Math.Max(1, (int)Math.Round(group.Seconds / 60)).ToString() + " 分钟"));
            if (document != null && document.Seconds >= 20)
                evidence += "；主要文档：「" + document.Title + "」";
            string target = document != null && document.Seconds >= 20 ? "「" + document.Title + "」" : main.App;
            switch (main.App)
            {
                case "VS Code":
                case "Cursor":
                case "Visual Studio":
                case "IntelliJ IDEA":
                case "PyCharm":
                case "Codex":
                    return "回到" + target + "，确认上次停在哪一步，挑一项改动继续并验证。";
                case "Excel":
                    return "打开" + target + "，核对目前缺失的数据，先补齐一项。";
                case "Word":
                case "PowerPoint":
                case "WPS":
                case "记事本":
                case "Obsidian":
                case "Notion":
                    return "回到" + target + "，重读刚才编辑的部分，标出下次要补的一处。";
                case "微信":
                case "飞书":
                case "钉钉":
                    return "回到" + target + "，检查最近是否有一条需要回复或跟进的消息。";
                default:
                    return "回到" + target + "，整理刚才浏览的内容，留下一条值得继续查的线索。";
            }
        }
    }

    internal sealed class PetJournal
    {
        private static readonly string[] LocalThoughts = {
            "有些想法需要在安静里待一会儿，才会长出一句话。",
            "我在想，如果把今天折成一页纸，哪一句应该留在最上面。",
            "等会儿可以问一个小问题，有没有哪件原以为很难的事，其实已经开始了。",
            "我想给下一次聊天留个空位，等一个我猜不到的话题。",
            "如果一个问题暂时没有答案，也可以先记下第一次想到它的样子。",
            "今天想攒下几个不用急着做决定的念头。",
            "我还是好奇，同一件小事被两个人记住时，会不会变成两个不同的故事。",
            "我愿意把这段安静留在日记里，写到这里就好。"
        };
        private static readonly string[] Themes = { "安静", "一件小事", "还没说完的话", "好奇心", "下次见面", "留白" };

        private readonly Diary diary;
        private readonly OnlineServices online;
        private readonly Func<Connections> settings;
        private readonly Random random = new Random();
        private DateTime nextAutomatic;
        public bool Writing { get; private set; }

        public PetJournal(Diary diary, OnlineServices online, Func<Connections> settings)
        {
            this.diary = diary;
            this.online = online;
            this.settings = settings;
            var previous = RecentThoughts().FirstOrDefault();
            if (previous != null)
            {
                var previousTime = previous.At.ToUniversalTime();
                var now = DateTime.UtcNow;
                nextAutomatic = (previousTime > now ? now : previousTime).AddMinutes(35);
            }
        }

        public bool IsDue(TimeSpan? idle, DateTime now)
        {
            return !Writing && settings().IdleThoughts && idle.HasValue && idle.Value >= PetActivity.AwayAfter && now >= nextAutomatic;
        }

        public async Task<string> Write(bool requested)
        {
            var config = settings();
            if (Writing || (!requested && !config.IdleThoughts)) return null;
            Writing = true;
            nextAutomatic = DateTime.UtcNow.AddMinutes(random.Next(35, 56));
            try
            {
                string thought = null;
                if (config.HasModel)
                {
                    try { thought = await online.Think(config, requested, Themes[random.Next(Themes.Length)]); }
                    catch (Exception) { }
                }
                if (!requested && !settings().IdleThoughts) return null;
                bool generated = !String.IsNullOrWhiteSpace(thought);
                if (!generated)
                {
                    var recent = RecentThoughts().Take(3).ToArray();
                    var options = LocalThoughts.Where(line => !recent.Any(entry => entry.Reply == line)).ToArray();
                    thought = options[random.Next(options.Length)];
                }
                diary.Add(generated ? "内心 · AI" : "内心 · 本地", null, thought);
                return thought;
            }
            finally { Writing = false; }
        }

        private IEnumerable<Entry> RecentThoughts()
        {
            return diary.Latest().Where(entry => (entry.Kind ?? "").StartsWith("内心", StringComparison.Ordinal));
        }
    }
}
