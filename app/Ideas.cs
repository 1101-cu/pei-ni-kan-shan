using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Kanshan
{
    public sealed class IdeaCommit
    {
        public string Version { get; set; }
        public string Author { get; set; }
        public string Message { get; set; }
        public DateTime At { get; set; }
    }

    public sealed class IdeaIssue
    {
        public int Number { get; set; }
        public string Title { get; set; }
        public string Tag { get; set; }
        public string Author { get; set; }
        public string Body { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool Resolved { get; set; }
        public List<string> Replies { get; set; }

        public override string ToString()
        {
            string state = Resolved ? "[已解决]" : "[待讨论]";
            int replyCount = Replies != null ? Replies.Count : 0;
            return state + " #" + Number + " [" + (Tag ?? "讨论") + "] " + Title + "  ·  " + Author
                + (replyCount > 0 ? "（" + replyCount + " 条回复）" : "");
        }
    }

    public sealed class IdeaPullRequest
    {
        public int Number { get; set; }
        public string Title { get; set; }
        public string Author { get; set; }
        public string Summary { get; set; }
        public string ProposedAddition { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Status { get; set; }

        public override string ToString()
        {
            return "[" + (Status ?? "待合并") + "] PR #" + Number + "  " + Title + "  ·  " + Author;
        }
    }

    public sealed class IdeaRepo
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Author { get; set; }
        public List<string> Tags { get; set; }
        public string License { get; set; }
        public string Version { get; set; }
        public int Stars { get; set; }
        public bool StarredByMe { get; set; }
        public bool IsUserOwned { get; set; }
        public string ForkedFromId { get; set; }
        public string ForkedFromLabel { get; set; }
        public string Readme { get; set; }
        public List<string> Contributors { get; set; }
        public List<IdeaCommit> Commits { get; set; }
        public List<IdeaIssue> Issues { get; set; }
        public List<IdeaPullRequest> PullRequests { get; set; }
        public DateTime CreatedAt { get; set; }

        public void EnsureDefaults()
        {
            if (Tags == null) Tags = new List<string>();
            if (Contributors == null) Contributors = new List<string>();
            if (Commits == null) Commits = new List<IdeaCommit>();
            if (Issues == null) Issues = new List<IdeaIssue>();
            if (PullRequests == null) PullRequests = new List<IdeaPullRequest>();
            foreach (var issue in Issues) if (issue.Replies == null) issue.Replies = new List<string>();
            if (String.IsNullOrWhiteSpace(Version)) Version = "v1.0";
            if (String.IsNullOrWhiteSpace(License) || License.Contains("分成") || License.Contains("商用"))
                License = "CC-BY 署名开源（自由复用）";
        }

        public int OpenIssueCount()
        {
            return Issues == null ? 0 : Issues.Count(i => !i.Resolved);
        }

        public int OpenPrCount()
        {
            return PullRequests == null ? 0 : PullRequests.Count(p => p.Status == "待合并");
        }

        public string NextMinorVersion()
        {
            string v = (Version ?? "v1.0").TrimStart('v', 'V');
            string[] parts = v.Split('.');
            int major = 1, minor = 0;
            if (parts.Length >= 1) Int32.TryParse(parts[0], out major);
            if (parts.Length >= 2) Int32.TryParse(parts[1], out minor);
            return "v" + major + "." + (minor + 1);
        }

        public void AddContributor(string name)
        {
            if (String.IsNullOrWhiteSpace(name)) return;
            if (Contributors == null) Contributors = new List<string>();
            if (!Contributors.Any(c => String.Equals(c, name, StringComparison.OrdinalIgnoreCase)))
                Contributors.Add(name);
        }
    }

    internal sealed class IdeaRepoStore
    {
        private readonly string path;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        private List<IdeaRepo> repos = new List<IdeaRepo>();
        public string ReadError { get; private set; }

        public IdeaRepoStore(string folder)
        {
            path = Path.Combine(folder, "idea-repos.json");
            if (File.Exists(path))
            {
                try
                {
                    var loaded = json.Deserialize<List<IdeaRepo>>(File.ReadAllText(path));
                    if (loaded != null && loaded.Count > 0)
                    {
                        foreach (var r in loaded) if (r != null) { r.EnsureDefaults(); repos.Add(r); }
                        return;
                    }
                }
                catch (Exception e)
                {
                    if (!(e is IOException || e is UnauthorizedAccessException ||
                          e is ArgumentException || e is InvalidOperationException)) throw;
                    ReadError = "创意仓库文件无法读取，已加载内置演示仓库（原文件已保留）。";
                }
            }
            repos = CreateDefaultRepos();
            if (ReadError == null)
            {
                try { Persist(); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        public IdeaRepo[] All() { return repos.ToArray(); }

        public IdeaRepo FindById(string id)
        {
            return String.IsNullOrEmpty(id) ? null : repos.FirstOrDefault(r => r.Id == id);
        }

        public IdeaRepo[] ForksOf(string id)
        {
            return String.IsNullOrEmpty(id) ? new IdeaRepo[0] : repos.Where(r => r.ForkedFromId == id).ToArray();
        }

        public IdeaRepo CreateRepo(string title, string author, string license, string tagsText, string readme)
        {
            var repo = new IdeaRepo
            {
                Id = "idea-" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Title = title.Trim(),
                Author = NormalizeAuthor(author),
                License = license,
                Tags = ParseTags(tagsText),
                Version = "v1.0",
                Stars = 1,
                StarredByMe = true,
                IsUserOwned = true,
                Readme = readme.Trim(),
                Contributors = new List<string> { NormalizeAuthor(author) },
                Commits = new List<IdeaCommit>
                {
                    new IdeaCommit { Version = "v1.0", Author = NormalizeAuthor(author), Message = "初始化开源创意仓库", At = DateTime.Now }
                },
                Issues = new List<IdeaIssue>(),
                PullRequests = new List<IdeaPullRequest>(),
                CreatedAt = DateTime.Now
            };
            repos.Insert(0, repo);
            Persist();
            return repo;
        }

        public IdeaRepo ForkRepo(IdeaRepo source, string newTitle, string author, string license, string tagsText, string newReadme, string forkNote)
        {
            string who = NormalizeAuthor(author);
            var forked = new IdeaRepo
            {
                Id = "fork-" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Title = newTitle.Trim(),
                Author = who,
                License = license,
                Tags = ParseTags(tagsText),
                Version = "v1.0",
                Stars = 1,
                StarredByMe = true,
                IsUserOwned = true,
                ForkedFromId = source.Id,
                ForkedFromLabel = source.Author + " / " + source.Title,
                Readme = newReadme.Trim(),
                Contributors = new List<string> { source.Author + "（原作者）", who },
                Commits = new List<IdeaCommit>
                {
                    new IdeaCommit
                    {
                        Version = "v1.0",
                        Author = who,
                        Message = "从「" + source.Title + "」Fork 派生：" + (String.IsNullOrWhiteSpace(forkNote) ? "开启独立演化分支" : forkNote.Trim()),
                        At = DateTime.Now
                    }
                },
                Issues = new List<IdeaIssue>(),
                PullRequests = new List<IdeaPullRequest>(),
                CreatedAt = DateTime.Now
            };
            repos.Insert(0, forked);
            Persist();
            return forked;
        }

        public void ToggleStar(IdeaRepo repo)
        {
            if (repo.StarredByMe) { repo.StarredByMe = false; repo.Stars = Math.Max(0, repo.Stars - 1); }
            else { repo.StarredByMe = true; repo.Stars++; }
            Persist();
        }

        public void CommitReadme(IdeaRepo repo, string author, string message, string updatedReadme)
        {
            string who = NormalizeAuthor(author);
            repo.Readme = updatedReadme.Trim();
            repo.Version = repo.NextMinorVersion();
            repo.AddContributor(who);
            repo.Commits.Insert(0, new IdeaCommit
            {
                Version = repo.Version,
                Author = who,
                Message = message.Trim(),
                At = DateTime.Now
            });
            Persist();
        }

        public IdeaIssue AddIssue(IdeaRepo repo, IdeaIssue issue)
        {
            int nextNum = repo.Issues.Count == 0 ? 1 : repo.Issues.Max(i => i.Number) + 1;
            issue.Number = nextNum;
            if (issue.Replies == null) issue.Replies = new List<string>();
            if (issue.CreatedAt == default(DateTime)) issue.CreatedAt = DateTime.Now;
            repo.Issues.Insert(0, issue);
            Persist();
            return issue;
        }

        public void AddIssueReply(IdeaRepo repo, IdeaIssue issue, string author, string body)
        {
            string line = NormalizeAuthor(author) + "（" + DateTime.Now.ToString("M/d HH:mm") + "）：" + body.Trim();
            issue.Replies.Add(line);
            Persist();
        }

        public void ToggleIssueResolved(IdeaRepo repo, IdeaIssue issue)
        {
            issue.Resolved = !issue.Resolved;
            Persist();
        }

        public IdeaPullRequest AddPullRequest(IdeaRepo repo, string title, string author, string summary, string addition)
        {
            int nextNum = repo.PullRequests.Count == 0 ? 1 : repo.PullRequests.Max(p => p.Number) + 1;
            var pr = new IdeaPullRequest
            {
                Number = nextNum,
                Title = title.Trim(),
                Author = NormalizeAuthor(author),
                Summary = summary.Trim(),
                ProposedAddition = addition.Trim(),
                CreatedAt = DateTime.Now,
                Status = "待合并"
            };
            repo.PullRequests.Insert(0, pr);
            Persist();
            return pr;
        }

        public void MergePullRequest(IdeaRepo repo, IdeaPullRequest pr)
        {
            if (pr.Status != "待合并") return;
            pr.Status = "已合并";
            repo.Version = repo.NextMinorVersion();
            repo.Readme = repo.Readme.TrimEnd() + Environment.NewLine + Environment.NewLine
                + "## 共创补充：" + pr.Title + "（来自 " + pr.Author + " · PR #" + pr.Number + "）"
                + Environment.NewLine + pr.ProposedAddition;
            repo.AddContributor(pr.Author);
            repo.Commits.Insert(0, new IdeaCommit
            {
                Version = repo.Version,
                Author = pr.Author,
                Message = "合并 PR #" + pr.Number + "：" + pr.Title,
                At = DateTime.Now
            });
            Persist();
        }

        public void ClosePullRequest(IdeaRepo repo, IdeaPullRequest pr)
        {
            if (pr.Status != "待合并") return;
            pr.Status = "已关闭";
            Persist();
        }

        public void DeleteRepo(IdeaRepo repo)
        {
            repos.Remove(repo);
            Persist();
        }

        public void Persist()
        {
            if (ReadError != null) throw new IOException(ReadError);
            LocalData.Write(path, json.Serialize(repos));
        }

        private static string NormalizeAuthor(string raw)
        {
            string s = (raw ?? "").Trim();
            if (s.Length == 0) return "@我";
            return s.StartsWith("@", StringComparison.Ordinal) ? s : "@" + s;
        }

        private static List<string> ParseTags(string tagsText)
        {
            return (tagsText ?? "").Split(new[] { ' ', '、', ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim()).Where(t => t.Length > 0).Distinct().Take(5).ToList();
        }

        private static List<IdeaRepo> CreateDefaultRepos()
        {
            DateTime now = DateTime.Now;
            var repo1 = new IdeaRepo
            {
                Id = "repo-intern-preview",
                Title = "实习试映间：入职前试过一天",
                Author = "@林小满",
                Tags = new List<string> { "职场", "实习", "求职体验" },
                License = "CC-BY 署名开源（自由复用）",
                Version = "v1.1",
                Stars = 128,
                StarredByMe = false,
                IsUserOwned = false,
                Readme =
                    "## 问题与痛点\r\n" +
                    "第一次找实习的大学生往往只看公司名气，入职后才发现日常工作和想象落差极大（比如冲着用户研究去，每天却在整理表格）。\r\n\r\n" +
                    "## 核心创意\r\n" +
                    "把岗位 JD 升级为「入职前 10 分钟试映间」：由在职学长/面试官把该岗位最真实的一天拆成 3 张脱敏任务卡。候选人在接 Offer 前抽一张试做 10 分钟，再决定自己是否真的喜欢这份工作。\r\n\r\n" +
                    "## 最小验证步骤\r\n" +
                    "邀请 6 位求职同学分成两组：A 组只读岗位 JD，B 组试做 1 张任务卡，比较两组人面试时能提出多少具体的岗位日常问题。",
                Contributors = new List<string> { "@林小满", "@陈·考据" },
                Commits = new List<IdeaCommit>
                {
                    new IdeaCommit { Version = "v1.1", Author = "@林小满", Message = "合并 @陈·考据 建议，明确任务卡脱敏与 10 分钟限时", At = now.AddHours(-18) },
                    new IdeaCommit { Version = "v1.0", Author = "@林小满", Message = "发布初始开源创意仓库", At = now.AddDays(-2) }
                },
                Issues = new List<IdeaIssue>
                {
                    new IdeaIssue
                    {
                        Number = 2, Title = "面试官凭什么花时间写脱敏任务卡？", Tag = "可行性质疑", Author = "@陈·考据",
                        Body = "如果任务卡只靠招聘方自觉提供，大概率流于形式。有没有可能先由知乎上已经离职或结束实习的学长学姐来众包编写第一批？",
                        CreatedAt = now.AddHours(-12), Resolved = false,
                        Replies = new List<string>
                        {
                            "@林小满（10小时前）：好问题！第一阶段确实应该靠知乎「实习经历」高赞答主众包脱敏任务卡，做成公开攻略库。"
                        }
                    },
                    new IdeaIssue
                    {
                        Number = 1, Title = "寻找一起做首批 10 张产品/研发任务卡的队友", Tag = "寻找队友", Author = "@林小满",
                        Body = "目前已经收集了 3 份用户研究与前端实习的真实日程，欢迎做过不同岗位的朋友直接提 PR 补充样本。",
                        CreatedAt = now.AddDays(-1), Resolved = false,
                        Replies = new List<string>()
                    }
                },
                PullRequests = new List<IdeaPullRequest>
                {
                    new IdeaPullRequest
                    {
                        Number = 1, Title = "拆成「忙碌日」与「普通日」双卡片对比", Author = "@大鹏·行动",
                        Summary = "单张任务卡容易以偏概全，建议拆成两张卡让候选人对比真实峰值压力，最后把最想问面试官的问题记下来。",
                        ProposedAddition = "将试做任务卡分为「普通日常日」与「项目冲刺日」两种版本：候选人各体验 5 分钟，圈出落差最大的一环，直接生成面试反问清单贴回岗位讨论区，供下一届同学参考。",
                        CreatedAt = now.AddHours(-5), Status = "待合并"
                    }
                },
                CreatedAt = now.AddDays(-2)
            };

            var repo2 = new IdeaRepo
            {
                Id = "repo-elder-help",
                Title = "社区老人「一句话帮办」互助地图",
                Author = "@陈阿婆的邻居",
                Tags = new List<string> { "公益", "社区生活", "适老化" },
                License = "CC-BY 署名开源",
                Version = "v1.2",
                Stars = 215,
                StarredByMe = false,
                IsUserOwned = false,
                Readme =
                    "## 问题与痛点\r\n" +
                    "独居老人遇到「手机连不上医保小程序」「换个灯泡」「去医院自助机挂号」这类小事，子女不在身边，找家政又太贵太麻烦。\r\n\r\n" +
                    "## 核心创意\r\n" +
                    "以小区楼栋为单位建立低门槛「一句话帮办」卡片墙（支持语音发单），顺路的年轻邻居顺手帮办 10 分钟，换取社区公益积分或楼下商户的早餐券；所有高频求助沉淀成大字版图文互助手册。\r\n\r\n" +
                    "## 最小验证步骤\r\n" +
                    "在一个 300 户的老旧小区物业大厅放一块实体磁贴板 + 微信群试跑两周，统计真实接单率与复购求助类型。",
                Contributors = new List<string> { "@陈阿婆的邻居", "@小满·亲历", "@温·温柔" },
                Commits = new List<IdeaCommit>
                {
                    new IdeaCommit { Version = "v1.2", Author = "@小满·亲历", Message = "合并 PR #1：补充实体磁贴板过渡方案，降低老人触网门槛", At = now.AddDays(-1) },
                    new IdeaCommit { Version = "v1.1", Author = "@温·温柔", Message = "增加邻居双向实名与物业见证安全机制", At = now.AddDays(-3) },
                    new IdeaCommit { Version = "v1.0", Author = "@陈阿婆的邻居", Message = "发布开源创意", At = now.AddDays(-5) }
                },
                Issues = new List<IdeaIssue>
                {
                    new IdeaIssue
                    {
                        Number = 1, Title = "陌生人上门的安全信任问题怎么兜底？", Tag = "可行性质疑", Author = "@阿柚·傲娇",
                        Body = "……想法挺暖，但独居老人开门让陌生邻居进屋有明显安全风险。第一阶段是不是应该限定在「楼下大厅/社区驿站」等公共空间完成？",
                        CreatedAt = now.AddDays(-2), Resolved = true,
                        Replies = new List<string>
                        {
                            "@陈阿婆的邻居（2天前）：非常对，v1.1 已改为优先在物业大厅/楼栋公共区交接，入户类必须由物业管家同步在场。"
                        }
                    }
                },
                PullRequests = new List<IdeaPullRequest>
                {
                    new IdeaPullRequest
                    {
                        Number = 1, Title = "用实体磁贴板做社区冷启动", Author = "@小满·亲历",
                        Summary = "很多老人根本不会点小程序，直接在大厅放一张大字磁贴板，物业帮忙贴上去，年轻人下班顺手揭走。",
                        ProposedAddition = "在物业大厅设置大字磁贴求助板，分「手机操作 / 顺路代买 / 陪同挂号」三栏，老人只需口述由保安代贴，邻居扫码认领。",
                        CreatedAt = now.AddDays(-1), Status = "已合并"
                    }
                },
                CreatedAt = now.AddDays(-5)
            };

            var repo3 = new IdeaRepo
            {
                Id = "repo-blind-schedule",
                Title = "用「匿名工作日程盲盒」反选公司",
                Author = "@阿柚·傲娇",
                Tags = new List<string> { "职场", "反常识", "招聘创新" },
                License = "CC-BY 署名开源",
                Version = "v1.0",
                Stars = 76,
                StarredByMe = false,
                IsUserOwned = false,
                ForkedFromId = "repo-intern-preview",
                ForkedFromLabel = "@林小满 / 实习试映间：入职前试过一天",
                Readme =
                    "## 派生说明（Forked from 实习试映间）\r\n" +
                    "原创意还是先看公司名再试做。我想彻底反过来：把公司名、薪资和光环全部隐去，只展示 5 份真实的「周二全天日程表」。\r\n\r\n" +
                    "## 核心创意\r\n" +
                    "求职者先盲选自己最想过、和最不想过的一天，写下理由；随后再揭晓对应的公司和岗位，通过前后的心理落差，帮人看清自己到底想要名气还是想要每天的真实状态。\r\n\r\n" +
                    "## 最小验证步骤\r\n" +
                    "在知乎发一篇含 3 份匿名日程的投票帖，统计揭晓大厂名字前后，大家的选项反转比例。",
                Contributors = new List<string> { "@林小满（原作者）", "@阿柚·傲娇" },
                Commits = new List<IdeaCommit>
                {
                    new IdeaCommit { Version = "v1.0", Author = "@阿柚·傲娇", Message = "从「实习试映间」Fork 派生，改成先看日程再揭晓公司名", At = now.AddHours(-9) }
                },
                Issues = new List<IdeaIssue>
                {
                    new IdeaIssue
                    {
                        Number = 1, Title = "揭晓后的「选项反转率」可以做成知乎年度职场报告", Tag = "商业与落地", Author = "@陈·考据",
                        Body = "如果积累 1 万次匿名盲选样本，能直接产出一份非常有说服力的《求职者光环偏差报告》，传播度会比纯工具高得多。",
                        CreatedAt = now.AddHours(-6), Resolved = false,
                        Replies = new List<string>()
                    }
                },
                PullRequests = new List<IdeaPullRequest>(),
                CreatedAt = now.AddHours(-9)
            };

            var repo4 = new IdeaRepo
            {
                Id = "repo-five-min-card",
                Title = "深夜失眠交换「明天只做五分钟」任务卡",
                Author = "@温·温柔",
                Tags = new List<string> { "陪伴", "反拖延", "深夜互动" },
                License = "MIT 开放共创协议",
                Version = "v1.0",
                Stars = 64,
                StarredByMe = false,
                IsUserOwned = false,
                Readme =
                    "## 问题与痛点\r\n" +
                    "很多人深夜焦虑不是因为懒，而是待办清单上的任务太大（如「写完毕业论文」），越想越睡不着。\r\n\r\n" +
                    "## 核心创意\r\n" +
                    "睡前把一件让你焦虑的大事，拆成一句「明天只做五分钟」的小卡片放进交换池，同时抽走一位陌生人的卡片，给对方留一句不敷衍的提醒；第二天完成后互相点亮「已迈出第一步」。\r\n\r\n" +
                    "## 最小验证步骤\r\n" +
                    "先在深夜圆桌与桌宠里试跑：用户散桌时自动生成一张五分钟卡片，统计次日完成点击率。",
                Contributors = new List<string> { "@温·温柔" },
                Commits = new List<IdeaCommit>
                {
                    new IdeaCommit { Version = "v1.0", Author = "@温·温柔", Message = "发布初始开源创意，向所有人开放共创", At = now.AddDays(-1) }
                },
                Issues = new List<IdeaIssue>
                {
                    new IdeaIssue
                    {
                        Number = 1, Title = "欢迎开发/设计同学认领做成小程序或桌宠插件", Tag = "寻找队友", Author = "@温·温柔",
                        Body = "本创意完全开源共享，如果你觉得这个小机制有意思，欢迎 Fork 补充激励规则或直接交给模型分配师出原型。",
                        CreatedAt = now.AddHours(-20), Resolved = false,
                        Replies = new List<string>()
                    }
                },
                PullRequests = new List<IdeaPullRequest>(),
                CreatedAt = now.AddDays(-1)
            };

            return new List<IdeaRepo> { repo1, repo2, repo3, repo4 };
        }
    }

    internal sealed partial class MainWindow
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SetCueBanner(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private IdeaRepoStore ideaRepoStore;
        private int ideaIssueRoleCursor;

        private Panel BuildIdeas()
        {
            ideaRepoStore = new IdeaRepoStore(diary.DataFolder);
            var page = Page("Idea 开源社区");

            var root = Palette.Stack(2);
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // 顶部探索工具栏：搜索 + 筛选 + 从知乎热议导入 + 发布新创意
            var topBar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, RowCount = 1, Margin = new Padding(0, 0, 0, 8), BackColor = Color.Transparent };
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var searchBox = new TextBox { Dock = DockStyle.Fill, MaxLength = 80, Margin = new Padding(0, 6, 8, 2), AccessibleName = "搜索开源创意" };
            searchBox.HandleCreated += delegate { SetCueBanner(searchBox.Handle, 0x1501, IntPtr.Zero, "搜索创意仓库、标签或作者…"); };
            var filterBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 6, 8, 2), AccessibleName = "筛选创意" };
            filterBox.Items.AddRange(new object[] { "全部开源创意", "高人气 Star", "我创建与 Fork", "有待合并 PR", "正在寻找队友" });
            filterBox.SelectedIndex = 0;
            var fromZhihuBtn = Palette.Button("从知乎热议导入", false);
            fromZhihuBtn.Padding = new Padding(10, 4, 10, 4);
            var newRepoBtn = Palette.Button("+ 发布新创意", true);
            newRepoBtn.Padding = new Padding(12, 4, 12, 4);
            var repoCountLabel = Palette.Label("", 9, false);
            repoCountLabel.Margin = new Padding(6, 9, 0, 0);

            topBar.Controls.Add(searchBox, 0, 0);
            topBar.Controls.Add(filterBox, 1, 0);
            topBar.Controls.Add(fromZhihuBtn, 2, 0);
            topBar.Controls.Add(newRepoBtn, 3, 0);
            topBar.Controls.Add(repoCountLabel, 4, 0);
            root.Controls.Add(topBar, 0, 0);

            // 主分栏：左侧创意仓库列表（37%） + 右侧 GitHub 式仓库详情（63%）
            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, BackColor = Color.Transparent };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));

            var leftCard = Palette.Stack(2);
            leftCard.BackColor = Palette.Surface;
            leftCard.Padding = new Padding(10);
            leftCard.Margin = new Padding(0, 0, 12, 0);
            leftCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            leftCard.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            leftCard.Controls.Add(Palette.Label("开源创意广场（自由共享 · 拒绝垄断）", 11, true), 0, 0);

            var repoList = new ListBox
            {
                Dock = DockStyle.Fill,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 86,
                IntegralHeight = false,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Palette.White,
                ForeColor = Palette.Ink,
                AccessibleName = "创意仓库列表"
            };
            repoList.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= repoList.Items.Count) return;
                var repo = repoList.Items[e.Index] as IdeaRepo;
                if (repo == null) return;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                using (var bg = new SolidBrush(selected ? Palette.RailActive : Palette.White))
                    e.Graphics.FillRectangle(bg, e.Bounds);
                using (var line = new Pen(Palette.Line, 1f))
                    e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                if (selected)
                {
                    using (var bar = new SolidBrush(Palette.Cinnabar))
                        e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 6, 4, e.Bounds.Height - 12);
                }

                bool isForked = !String.IsNullOrEmpty(repo.ForkedFromId);
                Color badgeColor = isForked ? Palette.Violet : Palette.Moss;
                string badgeText = isForked ? "Fork" : repo.Version;
                var badgeRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 10, 52, 22);
                using (var pillPath = Palette.RoundedRect(badgeRect, 5))
                using (var pillBrush = new SolidBrush(badgeColor))
                    e.Graphics.FillPath(pillBrush, pillPath);
                using (var badgeFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold))
                    TextRenderer.DrawText(e.Graphics, badgeText, badgeFont, badgeRect,
                        Palette.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

                var titleRect = new Rectangle(e.Bounds.X + 68, e.Bounds.Y + 9, Math.Max(40, e.Bounds.Width - 76), 25);
                using (var titleFont = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold))
                    TextRenderer.DrawText(e.Graphics, repo.Title, titleFont, titleRect,
                        selected ? Palette.Bright : Palette.Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                string sub = !String.IsNullOrEmpty(repo.ForkedFromLabel)
                    ? "↳ Forked from " + repo.ForkedFromLabel
                    : repo.Author + "  ·  " + repo.License + "  ·  " + repo.Version;
                var subRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 37, Math.Max(40, e.Bounds.Width - 18), 20);
                using (var subFont = new Font("Microsoft YaHei UI", 8.5f))
                    TextRenderer.DrawText(e.Graphics, sub, subFont, subRect,
                        !String.IsNullOrEmpty(repo.ForkedFromLabel) ? Palette.Moss : Palette.Muted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                int forkCount = ideaRepoStore.ForksOf(repo.Id).Length;
                string stats = "★ " + repo.Stars + "   ⑂ " + forkCount + " Fork   ● " + repo.OpenIssueCount() + " 讨论   ⇄ " + repo.OpenPrCount() + " PR";
                var statsRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 59, Math.Max(40, e.Bounds.Width - 18), 20);
                using (var statsFont = new Font("Microsoft YaHei UI", 8.5f))
                    TextRenderer.DrawText(e.Graphics, stats, statsFont, statsRect, Palette.RailText,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
            leftCard.Controls.Add(repoList, 0, 1);

            // 右侧详情区
            var right = Palette.Stack(6);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 标题 + 版本
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Fork 溯源链接
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 作者/协议/标签
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 操作按钮行
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 公共创意评分与分级卡
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // 4 个 GitHub 风格标签页

            var repoTitle = Palette.Label("", 15, true);
            repoTitle.Margin = new Padding(0, 0, 0, 2);
            right.Controls.Add(repoTitle, 0, 0);

            var forkLink = new LinkLabel { AutoSize = true, LinkColor = Palette.Moss, Visible = false, Margin = new Padding(0, 0, 0, 4) };
            right.Controls.Add(forkLink, 0, 1);

            var repoMeta = Palette.Label("", 9, false);
            repoMeta.Margin = new Padding(0, 0, 0, 4);
            right.Controls.Add(repoMeta, 0, 2);

            var repoActions = Palette.Row();
            repoActions.WrapContents = true;
            var starBtn = Palette.Button("☆ Star", false);
            var forkBtn = Palette.Button("⑂ Fork 派生", true);
            var zhihuCheckBtn = Palette.Button("查知乎讨论", false);
            var toDispatchBtn = Palette.Button("交给模型分配", false);
            var toPetBtn = Palette.Button("桌宠跟进", false);
            var deleteRepoBtn = Palette.Button("删除", false);
            foreach (var b in new[] { starBtn, forkBtn, zhihuCheckBtn, toDispatchBtn, toPetBtn, deleteRepoBtn })
            {
                b.Padding = new Padding(7, 3, 7, 3);
                repoActions.Controls.Add(b);
            }
            right.Controls.Add(repoActions, 0, 3);

            // 开源共创概览条
            var summaryCard = Palette.Stack(2);
            summaryCard.AutoSize = true;
            summaryCard.BackColor = Palette.Surface;
            summaryCard.Padding = new Padding(10, 7, 10, 7);
            summaryCard.Margin = new Padding(0, 4, 0, 6);
            summaryCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            summaryCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            summaryCard.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(Palette.Line, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, summaryCard.Width - 1, summaryCard.Height - 1);
            };
            var summaryLine = Palette.Label("", 10, true);
            summaryLine.ForeColor = Palette.Bright;
            summaryLine.Margin = new Padding(0, 0, 0, 2);
            var summarySub = Palette.Label("", 9, false);
            summarySub.Margin = Padding.Empty;
            summaryCard.Controls.Add(summaryLine, 0, 0);
            summaryCard.Controls.Add(summarySub, 0, 1);
            right.Controls.Add(summaryCard, 0, 4);

            // 4 个 GitHub 协作标签页
            var tabs = new TabControl { Dock = DockStyle.Fill, Margin = Padding.Empty };
            var readmeTab = new TabPage("创意说明 README") { BackColor = Palette.White, Padding = new Padding(8) };
            var issuesTab = new TabPage("讨论 Issues") { BackColor = Palette.White, Padding = new Padding(8) };
            var prTab = new TabPage("共创提案 PR") { BackColor = Palette.White, Padding = new Padding(8) };
            var historyTab = new TabPage("版本与血缘") { BackColor = Palette.White, Padding = new Padding(8) };
            tabs.TabPages.AddRange(new[] { readmeTab, issuesTab, prTab, historyTab });
            right.Controls.Add(tabs, 0, 5);

            // Tab 1: README
            var readmeLayout = Palette.Stack(2);
            readmeLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            readmeLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var readmeBox = Palette.RichArea(true);
            readmeBox.BackColor = Palette.White;
            readmeBox.AccessibleName = "创意说明书正文";
            var readmeActions = Palette.Row();
            var editReadmeBtn = Palette.Button("编辑创意并提交版本 (Commit)", false);
            var copyReadmeBtn = Palette.Button("复制完整创意", false);
            var readmeStatus = Palette.Label("", 9, false);
            readmeStatus.Margin = new Padding(8, 8, 0, 0);
            editReadmeBtn.Padding = copyReadmeBtn.Padding = new Padding(10, 4, 10, 4);
            readmeActions.Controls.Add(editReadmeBtn);
            readmeActions.Controls.Add(copyReadmeBtn);
            readmeActions.Controls.Add(readmeStatus);
            readmeLayout.Controls.Add(readmeBox, 0, 0);
            readmeLayout.Controls.Add(readmeActions, 0, 1);
            readmeTab.Controls.Add(readmeLayout);

            // Tab 2: Issues（知乎式问答与挑刺）
            var issueLayout = Palette.Stack(3);
            issueLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            issueLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            issueLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            var issueActions = Palette.Row();
            issueActions.WrapContents = true;
            var newIssueBtn = Palette.Button("+ 发起讨论", true);
            var replyIssueBtn = Palette.Button("回复", false);
            var resolveIssueBtn = Palette.Button("标记已解决", false);
            var kanshanIssueBtn = Palette.Button("请看山来挑刺", false);
            foreach (var b in new[] { newIssueBtn, replyIssueBtn, resolveIssueBtn, kanshanIssueBtn })
            {
                b.Padding = new Padding(9, 3, 9, 3);
                issueActions.Controls.Add(b);
            }
            var issueList = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, AccessibleName = "讨论列表" };
            var issueDetail = Palette.RichArea(true);
            issueDetail.BackColor = Palette.Surface;
            issueLayout.Controls.Add(issueActions, 0, 0);
            issueLayout.Controls.Add(issueList, 0, 1);
            issueLayout.Controls.Add(issueDetail, 0, 2);
            issuesTab.Controls.Add(issueLayout);

            // Tab 3: PR 共创提案
            var prLayout = Palette.Stack(3);
            prLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            prLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            prLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            var prActions = Palette.Row();
            prActions.WrapContents = true;
            var newPrBtn = Palette.Button("+ 提交改进提案 (PR)", false);
            var mergePrBtn = Palette.Button("✓ 合并到主创意 (Merge)", true);
            var closePrBtn = Palette.Button("关闭提案", false);
            foreach (var b in new[] { newPrBtn, mergePrBtn, closePrBtn })
            {
                b.Padding = new Padding(9, 3, 9, 3);
                prActions.Controls.Add(b);
            }
            var prList = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, AccessibleName = "共创提案列表" };
            var prDetail = Palette.RichArea(true);
            prDetail.BackColor = Palette.Surface;
            prLayout.Controls.Add(prActions, 0, 0);
            prLayout.Controls.Add(prList, 0, 1);
            prLayout.Controls.Add(prDetail, 0, 2);
            prTab.Controls.Add(prLayout);

            // Tab 4: Commits & Fork 血缘树
            var histLayout = Palette.Stack(4);
            histLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            histLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            histLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            histLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            histLayout.Controls.Add(Palette.Label("版本提交历史（Commits）", 10, true), 0, 0);
            var commitBox = Palette.RichArea(true);
            commitBox.BackColor = Palette.Surface;
            histLayout.Controls.Add(commitBox, 0, 1);
            histLayout.Controls.Add(Palette.Label("Fork 派生血缘（双击条目可直接跳转到对应仓库）", 10, true), 0, 2);
            var lineageList = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, AccessibleName = "派生血缘列表" };
            histLayout.Controls.Add(lineageList, 0, 3);
            historyTab.Controls.Add(histLayout);

            right.SizeChanged += delegate
            {
                int w = Math.Max(180, right.ClientSize.Width - 16);
                repoTitle.MaximumSize = repoMeta.MaximumSize = new Size(w, 0);
                summaryLine.MaximumSize = summarySub.MaximumSize = new Size(Math.Max(160, w - 24), 0);
            };

            split.Controls.Add(leftCard, 0, 0);
            split.Controls.Add(right, 1, 0);
            root.Controls.Add(split, 0, 1);
            page.Controls.Add(root);

            IdeaRepo current = null;
            bool busyAi = false;
            CancellationTokenSource ideaAiCts = null;
            FormClosed += delegate { if (ideaAiCts != null) ideaAiCts.Cancel(); };

            Action renderIssueDetail = delegate
            {
                var issue = issueList.SelectedItem as IdeaIssue;
                replyIssueBtn.Enabled = resolveIssueBtn.Enabled = !busyAi && issue != null;
                if (issue == null)
                {
                    resolveIssueBtn.Text = "标记已解决";
                    issueDetail.Text = "选择一个讨论查看详情，或点击「+ 发起讨论」「请看山来挑刺」开启知乎式探讨。";
                    return;
                }
                resolveIssueBtn.Text = issue.Resolved ? "重新打开" : "标记已解决";
                var sb = new StringBuilder();
                sb.AppendLine("#" + issue.Number + "  " + issue.Title);
                sb.AppendLine("状态：" + (issue.Resolved ? "已解决" : "待讨论") + "  ·  标签：" + issue.Tag + "  ·  发起人：" + issue.Author + "  ·  " + issue.CreatedAt.ToLocalTime().ToString("M月d日 HH:mm"));
                sb.AppendLine();
                sb.AppendLine(issue.Body);
                if (issue.Replies != null && issue.Replies.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("── 讨论回复（" + issue.Replies.Count + "）──");
                    foreach (string r in issue.Replies) sb.AppendLine(r);
                }
                issueDetail.Text = sb.ToString();
            };

            Action renderPrDetail = delegate
            {
                var pr = prList.SelectedItem as IdeaPullRequest;
                bool openPr = pr != null && pr.Status == "待合并";
                mergePrBtn.Enabled = closePrBtn.Enabled = !busyAi && openPr;
                if (pr == null)
                {
                    prDetail.Text = "暂无共创提案。任何人都可以提交改进提案（PR），合并后自动写入主创意正文、递增版本号并记录贡献者署名。";
                    return;
                }
                var sb = new StringBuilder();
                sb.AppendLine("PR #" + pr.Number + "  " + pr.Title + "  [" + pr.Status + "]");
                sb.AppendLine("贡献者：" + pr.Author + "  ·  " + pr.CreatedAt.ToLocalTime().ToString("M月d日 HH:mm"));
                sb.AppendLine();
                sb.AppendLine("改动动机：");
                sb.AppendLine(pr.Summary);
                sb.AppendLine();
                sb.AppendLine("+ 建议合入主创意的内容：");
                sb.AppendLine(pr.ProposedAddition);
                prDetail.Text = sb.ToString();
            };

            Action<IdeaRepo> renderRepo = delegate(IdeaRepo repo)
            {
                current = repo;
                bool has = repo != null;
                starBtn.Enabled = forkBtn.Enabled = zhihuCheckBtn.Enabled = toDispatchBtn.Enabled = toPetBtn.Enabled =
                    editReadmeBtn.Enabled = copyReadmeBtn.Enabled = newIssueBtn.Enabled = kanshanIssueBtn.Enabled = newPrBtn.Enabled = !busyAi && has;
                deleteRepoBtn.Visible = has && repo.IsUserOwned;
                deleteRepoBtn.Enabled = !busyAi && has && repo.IsUserOwned;
                if (!has)
                {
                    repoTitle.Text = "没有匹配的创意仓库";
                    forkLink.Visible = false;
                    repoMeta.Text = "调整搜索条件，或点右上角「+ 发布新创意」创建第一个创意仓库。";
                    summaryLine.Text = "开源创意仓库 · 公开署名，自由共创";
                    summarySub.Text = "";
                    readmeBox.Clear();
                    issueList.Items.Clear();
                    prList.Items.Clear();
                    commitBox.Clear();
                    lineageList.Items.Clear();
                    renderIssueDetail();
                    renderPrDetail();
                    return;
                }

                repoTitle.Text = repo.Title + "   (" + repo.Version + ")";
                forkLink.Visible = !String.IsNullOrEmpty(repo.ForkedFromId);
                forkLink.Text = forkLink.Visible ? "↳ Forked from " + repo.ForkedFromLabel + "（点此回到源仓库）" : "";
                string tags = repo.Tags.Count > 0 ? "  ·  标签：" + String.Join(" / ", repo.Tags) : "";
                repoMeta.Text = "发起人：" + repo.Author + "  ·  协议：" + repo.License + tags;
                starBtn.Text = (repo.StarredByMe ? "★ 已 Star (" : "☆ Star (") + repo.Stars + ")";

                int forksCount = ideaRepoStore.ForksOf(repo.Id).Length;
                summaryLine.Text = "开源共享 · 不给创意设价   |   ★ " + repo.Stars + " Star · ⑂ " + forksCount + " Fork · ● "
                    + repo.OpenIssueCount() + " 讨论 · ⇄ " + repo.OpenPrCount() + " 待合并 PR";
                summarySub.Text = "共创者（" + repo.Contributors.Count + " 人）：" + String.Join("  ·  ", repo.Contributors);

                RenderReadmeRich(readmeBox, repo);
                readmeStatus.Text = "";

                issuesTab.Text = "讨论 Issues (" + repo.OpenIssueCount() + ")";
                issueList.Items.Clear();
                foreach (var issue in repo.Issues) issueList.Items.Add(issue);
                if (issueList.Items.Count > 0) issueList.SelectedIndex = 0;
                else renderIssueDetail();

                prTab.Text = "共创提案 PR (" + repo.OpenPrCount() + ")";
                prList.Items.Clear();
                foreach (var pr in repo.PullRequests) prList.Items.Add(pr);
                if (prList.Items.Count > 0) prList.SelectedIndex = 0;
                else renderPrDetail();

                var commitsText = new StringBuilder();
                foreach (var c in repo.Commits)
                    commitsText.AppendLine(c.Version + "  ·  " + c.At.ToLocalTime().ToString("yyyy/M/d HH:mm") + "  ·  " + c.Author)
                        .AppendLine("  " + c.Message).AppendLine();
                commitBox.Text = commitsText.ToString();

                lineageList.Items.Clear();
                var parent = ideaRepoStore.FindById(repo.ForkedFromId);
                if (parent != null) lineageList.Items.Add(new LineageItem("↑ 源仓库：", parent));
                lineageList.Items.Add(new LineageItem("● 当前仓库：", repo));
                foreach (var child in ideaRepoStore.ForksOf(repo.Id))
                    lineageList.Items.Add(new LineageItem("↳ 派生 Fork：", child));
            };

            Action<string> reloadList = delegate(string selectId)
            {
                string kw = searchBox.Text.Trim();
                int mode = filterBox.SelectedIndex;
                var all = ideaRepoStore.All();
                var filtered = all.Where(r =>
                {
                    if (mode == 1 && r.Stars < 100) return false;
                    if (mode == 2 && !r.IsUserOwned) return false;
                    if (mode == 3 && r.OpenPrCount() == 0) return false;
                    if (mode == 4 && !r.Issues.Any(i => !i.Resolved && i.Tag == "寻找队友")) return false;
                    if (kw.Length == 0) return true;
                    return r.Title.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.Author.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.Readme.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.Tags.Any(t => t.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0);
                }).ToArray();

                repoCountLabel.Text = filtered.Length + " 个仓库";
                repoList.BeginUpdate();
                try
                {
                    repoList.Items.Clear();
                    foreach (var r in filtered) repoList.Items.Add(r);
                }
                finally { repoList.EndUpdate(); }

                if (filtered.Length == 0)
                {
                    renderRepo(null);
                    return;
                }
                int idx = !String.IsNullOrEmpty(selectId) ? Array.FindIndex(filtered, r => r.Id == selectId) : 0;
                repoList.SelectedIndex = idx >= 0 ? idx : 0;
            };

            repoList.SelectedIndexChanged += delegate { renderRepo(repoList.SelectedItem as IdeaRepo); };
            issueList.SelectedIndexChanged += delegate { renderIssueDetail(); };
            prList.SelectedIndexChanged += delegate { renderPrDetail(); };
            searchBox.TextChanged += delegate { reloadList(current != null ? current.Id : null); };
            filterBox.SelectedIndexChanged += delegate { reloadList(current != null ? current.Id : null); };

            forkLink.LinkClicked += delegate
            {
                if (current == null || String.IsNullOrEmpty(current.ForkedFromId)) return;
                searchBox.Clear();
                filterBox.SelectedIndex = 0;
                reloadList(current.ForkedFromId);
            };

            lineageList.DoubleClick += delegate
            {
                var item = lineageList.SelectedItem as LineageItem;
                if (item == null || item.Repo == null) return;
                searchBox.Clear();
                filterBox.SelectedIndex = 0;
                reloadList(item.Repo.Id);
            };

            newRepoBtn.Click += delegate
            {
                using (var dlg = new IdeaRepoDialog(null, null, null))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    var created = ideaRepoStore.CreateRepo(dlg.RepoTitle, dlg.RepoAuthor, dlg.RepoLicense, dlg.RepoTags, dlg.RepoReadme);
                    searchBox.Clear();
                    filterBox.SelectedIndex = 0;
                    reloadList(created.Id);
                }
            };

            fromZhihuBtn.Click += delegate
            {
                using (var picker = new ZhihuHotIdeaDialog())
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    using (var dlg = new IdeaRepoDialog(null, picker.SelectedTitle, picker.SelectedReadme))
                    {
                        if (dlg.ShowDialog(this) != DialogResult.OK) return;
                        var created = ideaRepoStore.CreateRepo(dlg.RepoTitle, dlg.RepoAuthor, dlg.RepoLicense, dlg.RepoTags, dlg.RepoReadme);
                        searchBox.Clear();
                        filterBox.SelectedIndex = 0;
                        reloadList(created.Id);
                    }
                }
            };

            zhihuCheckBtn.Click += delegate
            {
                if (current == null) return;
                string url = "https://www.zhihu.com/search?type=content&q=" + Uri.EscapeDataString(current.Title);
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception) { MessageBox.Show(this, "无法打开浏览器。", "查知乎同类讨论"); }
            };

            starBtn.Click += delegate
            {
                if (current == null) return;
                ideaRepoStore.ToggleStar(current);
                repoList.Invalidate();
                renderRepo(current);
            };

            forkBtn.Click += delegate
            {
                if (current == null) return;
                using (var dlg = new IdeaRepoDialog(current, null, null))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    var forked = ideaRepoStore.ForkRepo(current, dlg.RepoTitle, dlg.RepoAuthor, dlg.RepoLicense, dlg.RepoTags, dlg.RepoReadme, dlg.ForkNote);
                    searchBox.Clear();
                    filterBox.SelectedIndex = 0;
                    reloadList(forked.Id);
                    tabs.SelectedTab = historyTab;
                }
            };

            deleteRepoBtn.Click += delegate
            {
                if (current == null || !current.IsUserOwned) return;
                if (MessageBox.Show(this, "确定删除你创建的创意仓库「" + current.Title + "」？", "删除创意仓库",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                ideaRepoStore.DeleteRepo(current);
                reloadList(null);
            };

            editReadmeBtn.Click += delegate
            {
                if (current == null) return;
                using (var dlg = new IdeaCommitDialog(current))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    ideaRepoStore.CommitReadme(current, dlg.Author, dlg.CommitMessage, dlg.Readme);
                    repoList.Invalidate();
                    renderRepo(current);
                    readmeStatus.Text = "已提交 " + current.Version;
                }
            };

            copyReadmeBtn.Click += delegate
            {
                if (current == null) return;
                string payload = "# " + current.Title + " (" + current.Version + ")\r\n"
                    + "作者：" + current.Author + " | 协议：" + current.License + "\r\n\r\n"
                    + current.Readme;
                try { Clipboard.SetText(payload); readmeStatus.Text = "已复制到剪贴板"; }
                catch (System.Runtime.InteropServices.ExternalException) { readmeStatus.Text = "剪贴板正忙"; }
            };

            newIssueBtn.Click += delegate
            {
                if (current == null) return;
                using (var dlg = new IdeaIssueDialog())
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    ideaRepoStore.AddIssue(current, new IdeaIssue
                    {
                        Title = dlg.IssueTitle,
                        Tag = dlg.IssueTag,
                        Author = dlg.IssueAuthor,
                        Body = dlg.IssueBody,
                        CreatedAt = DateTime.Now,
                        Resolved = false,
                        Replies = new List<string>()
                    });
                    repoList.Invalidate();
                    renderRepo(current);
                    tabs.SelectedTab = issuesTab;
                }
            };

            replyIssueBtn.Click += delegate
            {
                var issue = issueList.SelectedItem as IdeaIssue;
                if (current == null || issue == null) return;
                using (var dlg = new IdeaReplyDialog(issue.Title))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    ideaRepoStore.AddIssueReply(current, issue, dlg.Author, dlg.ReplyBody);
                    int keepIndex = issueList.SelectedIndex;
                    renderRepo(current);
                    if (keepIndex >= 0 && keepIndex < issueList.Items.Count) issueList.SelectedIndex = keepIndex;
                }
            };

            resolveIssueBtn.Click += delegate
            {
                var issue = issueList.SelectedItem as IdeaIssue;
                if (current == null || issue == null) return;
                ideaRepoStore.ToggleIssueResolved(current, issue);
                int keepIndex = issueList.SelectedIndex;
                repoList.Invalidate();
                renderRepo(current);
                if (keepIndex >= 0 && keepIndex < issueList.Items.Count) issueList.SelectedIndex = keepIndex;
            };

            kanshanIssueBtn.Click += async delegate
            {
                if (current == null || busyAi) return;
                var targetRepo = current;
                Role reviewer = ReadingRoom.Roles[(++ideaIssueRoleCursor) % ReadingRoom.Roles.Length];
                IdeaIssue generated;
                if (connections.HasModel)
                {
                    busyAi = true;
                    ideaAiCts = new CancellationTokenSource();
                    var token = ideaAiCts;
                    renderRepo(targetRepo);
                    issueDetail.Text = "正在邀请「" + reviewer.ToString() + "」阅读创意并提出知乎式 Issue…";
                    try
                    {
                        generated = await online.GenerateIdeaIssue(connections, reviewer, targetRepo, token.Token);
                    }
                    catch (OperationCanceledException) { return; }
                    catch (Exception)
                    {
                        generated = BuildLocalKanshanIssue(reviewer, targetRepo);
                    }
                    finally
                    {
                        if (ideaAiCts == token) ideaAiCts = null;
                        token.Dispose();
                        busyAi = false;
                    }
                }
                else
                {
                    generated = BuildLocalKanshanIssue(reviewer, targetRepo);
                }
                if (IsDisposed || Disposing) return;
                ideaRepoStore.AddIssue(targetRepo, generated);
                repoList.Invalidate();
                renderRepo(targetRepo);
                tabs.SelectedTab = issuesTab;
                if (issueList.Items.Count > 0) issueList.SelectedIndex = 0;
            };

            newPrBtn.Click += delegate
            {
                if (current == null) return;
                using (var dlg = new IdeaPrDialog(current.Title))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    ideaRepoStore.AddPullRequest(current, dlg.PrTitle, dlg.PrAuthor, dlg.PrSummary, dlg.PrAddition);
                    repoList.Invalidate();
                    renderRepo(current);
                    tabs.SelectedTab = prTab;
                }
            };

            mergePrBtn.Click += delegate
            {
                var pr = prList.SelectedItem as IdeaPullRequest;
                if (current == null || pr == null || pr.Status != "待合并") return;
                if (MessageBox.Show(this, "将 PR #" + pr.Number + "「" + pr.Title + "」合并到主创意正文？\r\n合并后版本号将升级为 " + current.NextMinorVersion() + "，并把 " + pr.Author + " 加入共创者名单。",
                    "合并共创提案 (Merge)", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                ideaRepoStore.MergePullRequest(current, pr);
                repoList.Invalidate();
                renderRepo(current);
                tabs.SelectedTab = readmeTab;
                readmeStatus.Text = "已合并 PR #" + pr.Number + "，升级至 " + current.Version;
            };

            closePrBtn.Click += delegate
            {
                var pr = prList.SelectedItem as IdeaPullRequest;
                if (current == null || pr == null || pr.Status != "待合并") return;
                ideaRepoStore.ClosePullRequest(current, pr);
                repoList.Invalidate();
                renderRepo(current);
            };

            toDispatchBtn.Click += delegate
            {
                if (current == null) return;
                string promptText = "请把以下开源创意仓库拆解为可直接演示的产品原型与落地清单（Markdown 格式）：\r\n"
                    + "创意仓库：" + current.Title + "（" + current.Version + "）\r\n"
                    + "开源协议：" + current.License + "\r\n\r\n" + current.Readme;
                if (sendToDispatch != null) sendToDispatch(promptText);
                OpenPage(4);
            };

            toPetBtn.Click += delegate
            {
                if (current == null) return;
                EditFollowUp("推进开源创意「" + Preview(current.Title, 32) + "」的下一步验证");
            };

            seedIdea = delegate(string source)
            {
                string preTitle = "来自围读的灵感：" + Preview(source, 22);
                string preReadme = "## 问题与痛点\r\n灵感来自围读草稿原句：「" + Preview(source, 160) + "」。\r\n\r\n## 核心创意\r\n围绕这个真实观察，可以做成一个怎样的开源工具、玩法或社区机制？\r\n\r\n## 最小验证步骤\r\n找 3 位目标用户做一次 10 分钟试跑，验证这个点子是否成立。";
                using (var dlg = new IdeaRepoDialog(null, preTitle, preReadme))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    var created = ideaRepoStore.CreateRepo(dlg.RepoTitle, dlg.RepoAuthor, dlg.RepoLicense, dlg.RepoTags, dlg.RepoReadme);
                    searchBox.Clear();
                    filterBox.SelectedIndex = 0;
                    reloadList(created.Id);
                }
            };

            reloadList(null);
            return page;
        }

        private static void RenderReadmeRich(RichTextBox box, IdeaRepo repo)
        {
            box.Clear();
            using (var boldFont = new Font(box.Font, FontStyle.Bold))
            {
                string[] lines = (repo.Readme ?? "").Replace("\r\n", "\n").Split('\n');
                foreach (string line in lines)
                {
                    box.SelectionStart = box.TextLength;
                    box.SelectionLength = 0;
                    if (line.StartsWith("## ", StringComparison.Ordinal))
                    {
                        box.SelectionFont = boldFont;
                        box.SelectionColor = Palette.Moss;
                        box.AppendText(line.Substring(3) + "\n");
                    }
                    else
                    {
                        box.SelectionFont = box.Font;
                        box.SelectionColor = Palette.Ink;
                        box.AppendText(line + "\n");
                    }
                }
                box.SelectionStart = box.TextLength;
                box.SelectionLength = 0;
                box.SelectionFont = boldFont;
                box.SelectionColor = Palette.Bright;
                box.AppendText("\n共创者名单（Contributors）\n");
                box.SelectionFont = box.Font;
                box.SelectionColor = Palette.Muted;
                box.AppendText(String.Join("  ·  ", repo.Contributors));
            }
            box.SelectionStart = 0;
            box.SelectionLength = 0;
        }

        private static IdeaIssue BuildLocalKanshanIssue(Role role, IdeaRepo repo)
        {
            string title, tag, body;
            if (role.Name == "陈")
            {
                title = "冷启动数据与第一批供给从哪来？";
                tag = "可行性质疑";
                body = "行。点子方向清楚，但冷启动的依据没写透：第一批 100 位真实使用者从哪个具体渠道来？没有首批样本，这个机制怎么转起来？";
            }
            else if (role.Name == "阿柚")
            {
                title = "这个流程里用户凭什么留下来？";
                tag = "商业与落地";
                body = "……别光想着第一次体验有多新鲜。用户试完一次就关掉怎么办？建议补一个让老用户愿意回来给新人留反馈的轻量回报机制。";
            }
            else if (role.Name == "小满")
            {
                title = "执行成本与维护分工还没写实";
                tag = "可行性质疑";
                body = "诶，落到手上干活的时候，谁来审核内容、出纠纷怎么兜底？建议在 README 里补清最小人力和一周的维护成本。";
            }
            else if (role.Name == "大鹏")
            {
                title = "拆一个明天就能在知乎试跑的小实验";
                tag = "场景补充";
                body = "走，别等做完整个系统。直接用一篇知乎提问帖或一张问卷测最核心的那一步，48 小时内看真实回复率就知道值不值得继续投时间。";
            }
            else
            {
                title = "第一次点进来的普通人会不会有顾虑？";
                tag = "场景补充";
                body = "嗯，如果我是第一次看到「" + Preview(repo.Title, 16) + "」的普通用户，最担心的可能是隐私或者不好意思开口。开头能不能留一个零压力的围观入口？";
            }
            return new IdeaIssue
            {
                Title = title,
                Tag = tag,
                Author = "@" + role.ToString(),
                Body = body,
                CreatedAt = DateTime.Now,
                Resolved = false,
                Replies = new List<string>()
            };
        }

        private sealed class LineageItem
        {
            public readonly string Prefix;
            public readonly IdeaRepo Repo;
            public LineageItem(string prefix, IdeaRepo repo) { Prefix = prefix; Repo = repo; }
            public override string ToString()
            {
                return Prefix + Repo.Title + "  (" + Repo.Version + " · " + Repo.Author + " · ★" + Repo.Stars + ")";
            }
        }
    }

    internal sealed class IdeaRepoDialog : Form
    {
        public string RepoTitle { get; private set; }
        public string RepoAuthor { get; private set; }
        public string RepoLicense { get; private set; }
        public string RepoTags { get; private set; }
        public string RepoReadme { get; private set; }
        public string ForkNote { get; private set; }

        public IdeaRepoDialog(IdeaRepo forkSource, string prefillTitle, string prefillReadme)
        {
            bool isFork = forkSource != null;
            Text = isFork ? "Fork 派生新创意仓库" : "发布新开源创意仓库";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(620, isFork ? 520 : 475);
            MinimumSize = new Size(520, 420);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;

            var layout = Palette.Stack(isFork ? 7 : 6);
            layout.Padding = new Padding(18);
            int row = 0;
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if (isFork) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(Palette.Label(isFork ? "基于「" + forkSource.Title + "」创建你的独立派生仓库（自动保留原作者署名）" : "像在 GitHub 建仓库一样，开源你的一个好点子", 12, true), 0, row++);

            var titleBox = new TextBox { Dock = DockStyle.Fill, MaxLength = 70, Margin = new Padding(0, 4, 0, 6),
                Text = isFork ? forkSource.Title + "（我的改良版）" : (prefillTitle ?? ""), AccessibleName = "创意仓库标题" };
            layout.Controls.Add(WrapField("创意标题", titleBox), 0, row++);

            var metaRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            metaRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            metaRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            var authorBox = new TextBox { Dock = DockStyle.Fill, Text = "@我", MaxLength = 30, Margin = new Padding(0, 2, 10, 6) };
            var licenseBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 0, 6) };
            licenseBox.Items.AddRange(new object[]
            {
                "CC-BY 署名开源（自由复用）",
                "MIT 开放共创协议",
                "CC0 公共领域开放",
                "GPL 同等开源共享"
            });
            licenseBox.SelectedIndex = 0;
            metaRow.Controls.Add(WrapField("你的署名", authorBox), 0, 0);
            metaRow.Controls.Add(WrapField("开源协议", licenseBox), 1, 0);
            layout.Controls.Add(metaRow, 0, row++);

            var tagsBox = new TextBox { Dock = DockStyle.Fill, MaxLength = 60, Margin = new Padding(0, 2, 0, 6),
                Text = isFork ? String.Join(" ", forkSource.Tags) : "生活效率 社区共创" };
            layout.Controls.Add(WrapField("标签（空格分隔）", tagsBox), 0, row++);

            TextBox forkNoteBox = null;
            if (isFork)
            {
                forkNoteBox = new TextBox { Dock = DockStyle.Fill, MaxLength = 100, Margin = new Padding(0, 2, 0, 6),
                    Text = "调整核心玩法或切入场景" };
                layout.Controls.Add(WrapField("派生说明（Commit）", forkNoteBox), 0, row++);
            }

            var readmeBox = Palette.TextArea(false);
            readmeBox.MaxLength = 4000;
            readmeBox.Text = isFork ? forkSource.Readme
                : (!String.IsNullOrWhiteSpace(prefillReadme) ? prefillReadme
                    : "## 问题与痛点\r\n普通人在什么场景下会遇到什么具体困扰？\r\n\r\n## 核心创意\r\n你的点子怎么解决这个问题？具体怎么玩？\r\n\r\n## 最小验证步骤\r\n怎么用最低成本先验证它真的有人用？");
            layout.Controls.Add(readmeBox, 0, row++);

            var actions = Palette.Row();
            var save = Palette.Button(isFork ? "确认 Fork 派生" : "发布到创意广场", true);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            actions.Controls.Add(save);
            actions.Controls.Add(cancel);
            layout.Controls.Add(actions, 0, row);

            Controls.Add(layout);
            Palette.Apply(this);
            CancelButton = cancel;
            save.Click += delegate
            {
                RepoTitle = titleBox.Text.Trim();
                RepoAuthor = authorBox.Text.Trim();
                RepoLicense = (string)licenseBox.SelectedItem;
                RepoTags = tagsBox.Text.Trim();
                RepoReadme = readmeBox.Text.Trim();
                ForkNote = forkNoteBox != null ? forkNoteBox.Text.Trim() : "";
                if (RepoTitle.Length == 0 || RepoReadme.Length == 0)
                {
                    MessageBox.Show(this, "请填写创意标题与创意说明书内容。", Text);
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
        }

        private static Control WrapField(string label, Control field)
        {
            var box = Palette.Stack(2);
            box.AutoSize = true;
            box.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            box.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var l = Palette.Label(label, 9, false);
            l.Margin = new Padding(0, 0, 0, 2);
            box.Controls.Add(l, 0, 0);
            box.Controls.Add(field, 0, 1);
            return box;
        }
    }

    internal sealed class IdeaCommitDialog : Form
    {
        public string Author { get; private set; }
        public string CommitMessage { get; private set; }
        public string Readme { get; private set; }

        public IdeaCommitDialog(IdeaRepo repo)
        {
            Text = "编辑创意并提交新版本（" + repo.Version + " → " + repo.NextMinorVersion() + "）";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(620, 450);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;

            var layout = Palette.Stack(4);
            layout.Padding = new Padding(16);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(Palette.Label("直接完善 README 正文，保存后将递增版本号并记录提交历史。", 10, false), 0, 0);
            var body = Palette.TextArea(false);
            body.MaxLength = 4000;
            body.Text = repo.Readme;
            layout.Controls.Add(body, 0, 1);

            var meta = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 4, 0, 6) };
            meta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            meta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
            var authorBox = new TextBox { Dock = DockStyle.Fill, Text = "@我", MaxLength = 30, Margin = new Padding(0, 2, 8, 2) };
            var msgBox = new TextBox { Dock = DockStyle.Fill, Text = "完善创意细节与落地步骤", MaxLength = 120, Margin = new Padding(0, 2, 0, 2) };
            meta.Controls.Add(authorBox, 0, 0);
            meta.Controls.Add(msgBox, 1, 0);
            layout.Controls.Add(meta, 0, 2);

            var actions = Palette.Row();
            var save = Palette.Button("提交版本 (Commit)", true);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            actions.Controls.Add(save);
            actions.Controls.Add(cancel);
            layout.Controls.Add(actions, 0, 3);
            Controls.Add(layout);
            Palette.Apply(this);
            CancelButton = cancel;
            save.Click += delegate
            {
                Author = authorBox.Text.Trim();
                CommitMessage = msgBox.Text.Trim();
                Readme = body.Text.Trim();
                if (Readme.Length == 0 || CommitMessage.Length == 0)
                {
                    MessageBox.Show(this, "请填写创意内容和本次提交说明。", Text);
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
        }
    }

    internal sealed class IdeaIssueDialog : Form
    {
        public string IssueTitle { get; private set; }
        public string IssueTag { get; private set; }
        public string IssueAuthor { get; private set; }
        public string IssueBody { get; private set; }

        public IdeaIssueDialog()
        {
            Text = "发起讨论 / 提问（Issue）";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(520, 340);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;

            var layout = Palette.Stack(5);
            layout.Padding = new Padding(16);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(Palette.Label("提出一个具体问题、挑刺或招募队友", 13, true), 0, 0);
            var titleBox = new TextBox { Dock = DockStyle.Fill, MaxLength = 80, Margin = new Padding(0, 4, 0, 6) };
            layout.Controls.Add(titleBox, 0, 1);

            var row = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 6) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            var tagBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 0, 8, 0) };
            tagBox.Items.AddRange(new object[] { "可行性质疑", "场景补充", "商业与落地", "寻找队友" });
            tagBox.SelectedIndex = 0;
            var authorBox = new TextBox { Dock = DockStyle.Fill, Text = "@我", MaxLength = 30 };
            row.Controls.Add(tagBox, 0, 0);
            row.Controls.Add(authorBox, 1, 0);
            layout.Controls.Add(row, 0, 2);

            var bodyBox = Palette.TextArea(false);
            bodyBox.MaxLength = 1000;
            layout.Controls.Add(bodyBox, 0, 3);

            var actions = Palette.Row();
            var save = Palette.Button("发布讨论", true);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            actions.Controls.Add(save);
            actions.Controls.Add(cancel);
            layout.Controls.Add(actions, 0, 4);
            Controls.Add(layout);
            Palette.Apply(this);
            CancelButton = cancel;
            save.Click += delegate
            {
                IssueTitle = titleBox.Text.Trim();
                IssueTag = (string)tagBox.SelectedItem;
                IssueAuthor = authorBox.Text.Trim();
                IssueBody = bodyBox.Text.Trim();
                if (IssueTitle.Length == 0 || IssueBody.Length == 0)
                {
                    MessageBox.Show(this, "请填写问题标题与具体说明。", Text);
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
        }
    }

    internal sealed class IdeaReplyDialog : Form
    {
        public string Author { get; private set; }
        public string ReplyBody { get; private set; }

        public IdeaReplyDialog(string issueTitle)
        {
            Text = "回复讨论";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(480, 250);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;

            var layout = Palette.Stack(4);
            layout.Padding = new Padding(16);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(Palette.Label("回复：「" + issueTitle + "」", 10, true), 0, 0);
            var authorBox = new TextBox { Dock = DockStyle.Fill, Text = "@我", MaxLength = 30, Margin = new Padding(0, 4, 0, 6) };
            layout.Controls.Add(authorBox, 0, 1);
            var bodyBox = Palette.TextArea(false);
            bodyBox.MaxLength = 800;
            layout.Controls.Add(bodyBox, 0, 2);

            var actions = Palette.Row();
            var save = Palette.Button("发送回复", true);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            actions.Controls.Add(save);
            actions.Controls.Add(cancel);
            layout.Controls.Add(actions, 0, 3);
            Controls.Add(layout);
            Palette.Apply(this);
            CancelButton = cancel;
            save.Click += delegate
            {
                Author = authorBox.Text.Trim();
                ReplyBody = bodyBox.Text.Trim();
                if (ReplyBody.Length == 0) { MessageBox.Show(this, "请输入回复内容。", Text); return; }
                DialogResult = DialogResult.OK;
                Close();
            };
        }
    }

    internal sealed class IdeaPrDialog : Form
    {
        public string PrTitle { get; private set; }
        public string PrAuthor { get; private set; }
        public string PrSummary { get; private set; }
        public string PrAddition { get; private set; }

        public IdeaPrDialog(string repoTitle)
        {
            Text = "提交共创改进提案（PR）";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(560, 400);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;

            var layout = Palette.Stack(6);
            layout.Padding = new Padding(16);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(Palette.Label("向「" + repoTitle + "」贡献改进内容，合并后你将自动进入共创者名单", 10, true), 0, 0);
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 4, 0, 6) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 72));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
            var titleBox = new TextBox { Dock = DockStyle.Fill, MaxLength = 70, Margin = new Padding(0, 0, 8, 0) };
            var authorBox = new TextBox { Dock = DockStyle.Fill, Text = "@我", MaxLength = 30 };
            row.Controls.Add(titleBox, 0, 0);
            row.Controls.Add(authorBox, 1, 0);
            layout.Controls.Add(row, 0, 1);

            var summaryBox = new TextBox { Dock = DockStyle.Fill, MaxLength = 160, Margin = new Padding(0, 0, 0, 6), Text = "补充更易落地的具体细节" };
            layout.Controls.Add(summaryBox, 0, 2);
            layout.Controls.Add(Palette.Label("希望合入主创意正文的具体内容：", 9, false), 0, 3);
            var addBox = Palette.TextArea(false);
            addBox.MaxLength = 1200;
            layout.Controls.Add(addBox, 0, 4);

            var actions = Palette.Row();
            var save = Palette.Button("提交 PR", true);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            actions.Controls.Add(save);
            actions.Controls.Add(cancel);
            layout.Controls.Add(actions, 0, 5);
            Controls.Add(layout);
            Palette.Apply(this);
            CancelButton = cancel;
            save.Click += delegate
            {
                PrTitle = titleBox.Text.Trim();
                PrAuthor = authorBox.Text.Trim();
                PrSummary = summaryBox.Text.Trim();
                PrAddition = addBox.Text.Trim();
                if (PrTitle.Length == 0 || PrAddition.Length == 0)
                {
                    MessageBox.Show(this, "请填写提案标题与建议合入的正文内容。", Text);
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
        }
    }

    internal sealed class ZhihuHotIdeaDialog : Form
    {
        public string SelectedTitle { get; private set; }
        public string SelectedReadme { get; private set; }

        private static readonly string[][] Topics = {
            new[]
            {
                "如何帮第一次租房的年轻人避开黑中介与隐性扣费？",
                "租房避坑地图：真实租客接力批注楼栋档案",
                "## 问题与痛点（来自知乎热议）\r\n知乎租房话题下每年有数万条「押金不退、隔断房、采光欺骗」吐槽，但信息散落在帖子评论里，下一个人签合同时还是踩同一个坑。\r\n\r\n## 核心创意\r\n按小区楼栋建开源「租房避坑卡」，退租后的真实租客上传脱敏水电费、隔音体感与房东口碑，后来者直接按小区名检索。\r\n\r\n## 最小验证步骤\r\n选一个高校周边热门租房片区，邀请 15 位毕业生众包写完首批 10 个小区的避坑卡，测试学弟学妹的查阅意愿。"
            },
            new[]
            {
                "为什么很多人买了一堆网课和书，却连第一章都看不完？",
                "共学拆书局：把一本厚书拆成 14 天「只读 10 分钟」微任务",
                "## 问题与痛点（来自知乎热议）\r\n知乎高赞常讨论「收藏即学会」困境：知识付费买了很多，但缺乏同伴节奏和反馈，三天就放弃。\r\n\r\n## 核心创意\r\n把书和长专栏开源拆解成每日 10 分钟微任务清单，每晚只需要用一句话写下「今天读到的一个反常识点」，和同读一本书的 3 个人互看。\r\n\r\n## 最小验证步骤\r\n挑一本知乎高分社科书，找 8 位读者试跑 7 天，统计完读率与有效笔记数。"
            },
            new[]
            {
                "AI 时代普通人怎么打破创意垄断，让好点子不被少数人独占？",
                "创意开源时间戳与开放共创公约（普通人版）",
                "## 问题与痛点（来自知乎热议）\r\n技术平权后，好创意可能面临被少数人垄断甚至被商品化定价的隐患；普通人在社区分享点子，既想留下原创署名，又想找志同道合的人自由共创。\r\n\r\n## 核心创意\r\n依托知乎账号体系给公开创意打上发布时间戳、公开 Fork 血缘链与 CC-BY/MIT/CC0 开源协议，不给创意设价，让好点子像开源代码一样自由流动与演化。\r\n\r\n## 最小验证步骤\r\n先在知乎黑客松与独立创作者圈层试跑 30 个开源创意仓库，观察 Fork 与 PR 协作转化率。"
            },
            new[]
            {
                "异地打工人如何低压力地帮父母防电信诈骗和保健品推销？",
                "家庭防骗「模拟来电演练卡」与每周 1 分钟语音播报",
                "## 问题与痛点（来自知乎热议）\r\n子女直接说教「这是骗子」往往适得其反，父母嘴上答应转身还是会信推销员的热情陪伴。\r\n\r\n## 核心创意\r\n把知乎反诈答主整理的最新套路改成 1 分钟方言语音小剧场 + 趣味问答题，子女每周发一张卡片给父母「考一考」，答对攒家庭买菜红包。\r\n\r\n## 最小验证步骤\r\n找 10 组家庭试发 2 周，收集长辈打开率与是否愿意转发给亲戚群。"
            }
        };

        public ZhihuHotIdeaDialog()
        {
            Text = "从知乎热议问题导入为开源创意";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(580, 380);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;

            var layout = Palette.Stack(4);
            layout.Padding = new Padding(16);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(Palette.Label("把知乎上的真实高关注痛点问题，一键转化为待共创的开源创意仓库：", 10, true), 0, 0);
            var list = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false };
            foreach (var t in Topics) list.Items.Add("知乎热议：" + t[0]);
            layout.Controls.Add(list, 0, 1);

            var preview = Palette.TextArea(true);
            layout.Controls.Add(preview, 0, 2);

            var actions = Palette.Row();
            var import = Palette.Button("转为开源创意仓库", true);
            var openZhihu = Palette.Button("去知乎看原话题", false);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            actions.Controls.Add(import);
            actions.Controls.Add(openZhihu);
            actions.Controls.Add(cancel);
            layout.Controls.Add(actions, 0, 3);

            Controls.Add(layout);
            Palette.Apply(this);
            CancelButton = cancel;

            list.SelectedIndexChanged += delegate
            {
                if (list.SelectedIndex < 0) return;
                var t = Topics[list.SelectedIndex];
                preview.Text = "建议仓库名：" + t[1] + Environment.NewLine + Environment.NewLine + t[2];
            };
            list.SelectedIndex = 0;

            openZhihu.Click += delegate
            {
                if (list.SelectedIndex < 0) return;
                string url = "https://www.zhihu.com/search?type=content&q=" + Uri.EscapeDataString(Topics[list.SelectedIndex][0]);
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception) { }
            };

            import.Click += delegate
            {
                if (list.SelectedIndex < 0) return;
                SelectedTitle = Topics[list.SelectedIndex][1];
                SelectedReadme = Topics[list.SelectedIndex][2];
                DialogResult = DialogResult.OK;
                Close();
            };
        }
    }
}
