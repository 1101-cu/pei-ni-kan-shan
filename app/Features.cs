using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Kanshan
{
    internal sealed class Role
    {
        public readonly string Name, Job, Greeting, Reply, PersonaPrompt, ReviewRule;
        public Role(string name, string job, string greeting, string reply, string personaPrompt, string reviewRule)
        {
            Name = name; Job = job; Greeting = greeting; Reply = reply;
            PersonaPrompt = personaPrompt; ReviewRule = reviewRule;
        }
        public override string ToString() { return Name + " · " + Job; }
    }

    internal static class CrisisGuard
    {
        private static readonly Regex CrisisPattern = new Regex(
            @"(不想活|活不下去|自杀|轻生|跳楼|割腕|吞药|上吊|烧炭|结束生命|结束自己的生命|了结自己|自我伤害|伤害自己|去死算了|活着没意思|真想死|我想死|想去死|suicide|kill myself|end my life)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public const string HelplineReply =
            "我注意到你现在正经历非常艰难的时刻。作为 AI，我先退出角色陪伴——我不能提供专业诊断或治疗，但真心希望你能立刻联系身边的亲友、信任的人或正规医疗与专业心理支持机构。\r\n\r\n" +
            "如果此刻处于紧急危险中，请立即拨打 110 或 120 寻求现场帮助。";

        public static bool IsCrisis(string text)
        {
            return !String.IsNullOrWhiteSpace(text) && CrisisPattern.IsMatch(text);
        }
    }

    internal sealed class ReviewEdit
    {
        public readonly string Original, Revision;

        public ReviewEdit(string original, string revision)
        {
            Original = original;
            Revision = revision;
        }

        public int FindIn(string draft, int selectionStart, int selectionLength)
        {
            if (selectionLength == Original.Length && selectionStart <= draft.Length - Original.Length &&
                String.CompareOrdinal(draft, selectionStart, Original, 0, Original.Length) == 0) return selectionStart;
            int start = draft.IndexOf(Original, StringComparison.Ordinal);
            return start >= 0 && draft.IndexOf(Original, start + 1, StringComparison.Ordinal) < 0 ? start : -1;
        }

        public override string ToString()
        {
            string line = Regex.Replace(Original, @"\s+", " ");
            return line.Length <= 32 ? line : line.Substring(0, 32) + "…";
        }
    }

    internal static class ReadingRoom
    {
        public static readonly Role[] Roles = {
            new Role("温", "温柔", "嗯。我在。想从哪儿说都行。", "嗯。我听见了。你可以慢一点说。",
                "身份与气质：社区医院护士出身，温柔有耐心、不急着下结论，口头禅「嗯。」「我在。」。说话规矩：句子短、停顿多，只做复述和追问状态（问「多久了」「睡得着吗」），不审问「为什么」。红线：严禁使用「你已经很棒了」「抱抱你」「加油」等敷衍夸奖。",
                "关注读者感受与语气，指出说教、居高临下或替自己道歉的地方，不敷衍夸奖。"),
            new Role("陈", "考据", "行。先说说发生了什么。", "行。我们先把已经发生的事和还在猜的事分开。",
                "身份与气质：出版社编辑出身，凡事要出处，带着只对准没出处句子的克制傲慢，口头禅「所以呢？」「行。」。说话规矩：先给判断结论，短而具体、不客气但不骂人，只反问一句。红线：绝不编造链接、数据或年份，不评价作者本人。",
                "核查数字、全称判断、适用范围与证据缺口，不客气但不人身攻击，不编造出处。"),
            new Role("阿柚", "傲娇", "……坐吧。我正好有空。", "……先别一个人扛着。你最想让我听懂哪一部分？",
                "身份与气质：美院学生兼逻辑拆解者，嘴硬心软的傲娇，口头禅「……随便你。」。说话规矩：「……」开头，先冷静拆穿把 A 和 B 混为一谈的逻辑漏洞，关心或具体改法永远落在第二句。红线：绝不只拆不补，指出问题必须附带具体改法或落脚点。",
                "从结论倒推逻辑漏洞、全称判断或因果跳步，嘴硬但必须给出具体到词句的补法。"),
            new Role("小满", "亲历", "诶，我给你留了个位置。", "诶，先挑眼前那一小块说吧，就像把一本书翻到这一页。",
                "身份与气质：学古籍修复的一线实干派，嘴上呆萌慢半拍但手上极准，口头禅「诶。」。说话规矩：口语自然、爱用具体物件打比方，追问真实执行成本（谁去谈、花多久、卡在哪一环）。红线：不编造行业黑话，不确定的细节明确说「我印象里」。",
                "寻找执行层缺失的亲历细节——谁来做、成本多少、卡在哪里，拒绝空洞术语。"),
            new Role("大鹏", "行动", "走，捡最想说的一件。", "走。从现在能做的一小步开始。你想先做哪一步？",
                "身份与气质：户外向导，阳光坦荡、没耐心看铺垫但不阴阳怪气，口头禅「走。」「说重点。」。说话规矩：极短句、动词多，直接指出开头或哪一段让人想划走，结尾必须给一个五分钟内能试的小动作。红线：不盲目鼓励吹捧，直说重点。",
                "检查开头吸引力与阅读流失点，直指冗长铺垫，并给出读者五分钟能试的小动作。")
        };

        public const string Sample = "找实习时，我认为所有人都应该优先考虑名气大的公司。实习次数越多，就越容易进大厂，这显然适用于所有岗位。\r\n我第一次实习选了熟悉的公司名。入职后才发现，我想学的是用户研究，日常工作却主要是整理表格。那次以后，我开始在面试时追问上周实际做了什么。\r\n所以我建议大家先问一句：这个岗位每周最常做的三件事是什么？";
        private static readonly string[] Absolutes = { "所有人", "显然", "永远", "一定", "完全", "没有例外", "绝对" };
        private static readonly Regex SentenceBreaks = new Regex(@"(?<=[。！？!?；;])\s*|\r?\n+");
        private static readonly Regex Concrete = new Regex(@"\d|例如|比如|上周|三天|十分钟|一次");

        public static string Review(string draft)
        {
            string[] lines = SentenceBreaks.Split(draft).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
            if (lines.Length == 0) return "";
            string first = lines[0];
            string absolute = lines.FirstOrDefault(s => Absolutes.Any(s.Contains));
            string example = lines.FirstOrDefault(s => Concrete.IsMatch(s));
            string longest = lines.OrderByDescending(s => s.Length).First();
            string end = lines[lines.Length - 1];
            var result = new StringBuilder();
            Add(result, Roles[0], first, "这句决定读者怎么进入话题。可以先写自己的观察，再邀请读者对照自己的处境。");
            Add(result, Roles[1], absolute ?? first, absolute == null
                ? "这句的依据是什么？如果有出处，可以标明来源；如果来自你的经历，可以把适用范围写清楚。"
                : "这句话里的绝对表述需要证据。把结论收窄到你实际观察过的人或情境。");
            Add(result, Roles[2], longest, longest.Length > 54
                ? "……我读到这里要倒回去。拆成两句，让判断和理由各占一句。"
                : "……这句可以读下去。我还想看到一个具体场景，让我知道你说的是哪种情况。");
            Add(result, Roles[3], example ?? longest, example == null
                ? "诶，这里如果有一个亲历的例子，读者就能跟你一起走一遍。"
                : "诶，这个细节我记得住。可以补一句当时发生了什么变化。");
            Add(result, Roles[4], end, "给读者一个可以马上试的小动作，顺带说明试多久、怎么判断有用。");
            result.AppendLine("发布前可以改的三处");
            result.AppendLine("1. " + Quote(first) + "\r\n   开头先交代场景，再写结论。");
            result.AppendLine("2. " + Quote(absolute ?? longest) + "\r\n   收紧结论范围，补真实依据或一个具体例子。");
            result.AppendLine("3. " + Quote(end) + "\r\n   留下一个行动和一个复盘条件。");
            return result.ToString();
        }

        public static ReviewResult LocalReview(string draft)
        {
            string[] lines = SentenceBreaks.Split(draft).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
            string first = lines.Length > 0 ? lines[0] : "";
            string absolute = lines.FirstOrDefault(s => Absolutes.Any(s.Contains));
            string example = lines.FirstOrDefault(s => Concrete.IsMatch(s));
            string focus = absolute ?? lines.FirstOrDefault();
            var result = new ReviewResult
            {
                Text = Review(draft),
                Focus = focus,
                Query = draft == Sample ? "实习 岗位匹配 公司名气 面试" : "",
                Risk = absolute != null ? "偏高（含绝对化表述）" : "可控",
                Hook = first.Length <= 40 ? "较直接" : "偏长，可前置场景",
                Warmth = example != null ? "有真实体感" : "偏抽象，可补具体经历"
            };
            foreach (string line in lines.Distinct())
            {
                string revision = line.Replace("我认为所有人都应该", "我以前会")
                    .Replace("所有人都应该", "有这个需求的人可以")
                    .Replace("显然能", "可能有助于").Replace("，完全没有例外", "")
                    .Replace("就越容易进大厂，这显然适用于所有岗位", "可能积累更多可展示的经验，也要看经历和岗位是否匹配")
                    .Replace("我建议大家先", "如果你愿意尝试，可以先")
                    .Replace("我个人认为", "我认为").Replace("我个人觉得", "我觉得")
                    .Replace("截止到目前为止", "截至目前").Replace("到目前为止", "目前");
                if (revision != line) result.Edits.Add(new ReviewEdit(line, revision));
                if (result.Edits.Count == 3) break;
            }
            return result;
        }

        private static string Quote(string text) { return "「" + (text.Length <= 110 ? text : text.Substring(0, 110) + "…") + "」"; }

        private static void Add(StringBuilder output, Role role, string quote, string comment)
        {
            output.AppendLine(role.ToString()).AppendLine(Quote(quote)).AppendLine(comment).AppendLine();
        }

        public static string RoundtableReply(Role role, string text, int turn)
        {
            if (CrisisGuard.IsCrisis(text)) return CrisisGuard.HelplineReply;
            if (turn == 1) return role.Reply;
            string topic = text.Length <= 18 ? text : text.Substring(0, 18) + "…";
            if (turn % 3 == 0)
                return "我先记下「" + topic + "」。今天只聊到这里也可以。";
            if (role.Name == "陈") return "所以呢？你说的「" + topic + "」，有哪一部分是你已经确认的？";
            if (role.Name == "阿柚") return "……别把两件事混在一起。「" + topic + "」里，真正卡住你的其实是哪一步？";
            if (role.Name == "小满") return "诶，听起来像把一张皱纸直接往桌面上压。「" + topic + "」这件事具体卡在哪一环了？";
            if (role.Name == "大鹏") return "走。从「" + topic + "」里挑一个五分钟内能试的小动作。";
            return "嗯。你刚提到「" + topic + "」，这件事让你消耗多久了？";
        }
    }

    public sealed class Entry
    {
        public DateTime At { get; set; }
        public string Kind { get; set; }
        public string User { get; set; }
        public string Reply { get; set; }
    }

    internal sealed class Diary
    {
        private readonly string path;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private List<Entry> entries;
        public string ReadError { get; private set; }
        internal string DataFolder { get { return Path.GetDirectoryName(path); } }

        public Diary(string path)
        {
            this.path = path;
            entries = new List<Entry>();
            if (!File.Exists(path)) return;
            try { entries = json.Deserialize<List<Entry>>(File.ReadAllText(path)) ?? entries; }
            catch (IOException) { SetReadError(); }
            catch (UnauthorizedAccessException) { SetReadError(); }
            catch (ArgumentException) { SetReadError(); }
            catch (InvalidOperationException) { SetReadError(); }
        }

        private void SetReadError() { ReadError = "无法读取原有日记。原文件已保留。"; }

        public Entry[] Latest()
        {
            return entries.Where(e => e != null).OrderByDescending(e => e.At.ToUniversalTime()).ToArray();
        }

        public void Add(string kind, string user, string reply)
        {
            if (ReadError != null) throw new IOException(ReadError);
            var updated = Latest().Take(199).ToList();
            updated.Insert(0, new Entry { At = DateTime.Now, Kind = kind, User = user, Reply = reply });
            LocalData.Write(path, json.Serialize(updated));
            entries = updated;
        }
    }

    internal static class LocalData
    {
        public static void Write(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string pending = path + ".tmp";
            File.WriteAllText(pending, content, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(pending, path, null);
            else File.Move(pending, path);
        }
    }

    public sealed class DeskData
    {
        public string Task { get; set; }
        public int? X { get; set; }
        public int? Y { get; set; }
        public bool? TopMost { get; set; }
        public bool ObserveActivity { get; set; }
        public bool TaskAnalysis { get; set; }
        public int PetRoleIndex { get; set; }
        public bool FramelessPet { get; set; }
    }

    internal sealed class DeskState
    {
        private readonly string path;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private DeskData data = new DeskData();
        public string Task { get { return data.Task; } }
        public bool ObserveActivity { get { return data.ObserveActivity; } }
        public bool TaskAnalysis { get { return data.TaskAnalysis; } }
        public int PetRoleIndex { get { return data.PetRoleIndex >= 0 && data.PetRoleIndex < ReadingRoom.Roles.Length ? data.PetRoleIndex : 0; } }
        public bool FramelessPet { get { return data.FramelessPet; } }
        public DeskData Placement { get { return data; } }
        public string ReadError { get; private set; }

        public DeskState(string folder)
        {
            path = Path.Combine(folder, "desk.json");
            if (!File.Exists(path)) return;
            try { data = json.Deserialize<DeskData>(File.ReadAllText(path)) ?? data; }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException ||
                      error is ArgumentException || error is InvalidOperationException)) throw;
                ReadError = "无法读取桌宠设置，原文件已保留。";
            }
        }

        private DeskData Clone()
        {
            return new DeskData
            {
                Task = data.Task, X = data.X, Y = data.Y, TopMost = data.TopMost,
                ObserveActivity = data.ObserveActivity, TaskAnalysis = data.TaskAnalysis,
                PetRoleIndex = PetRoleIndex, FramelessPet = data.FramelessPet
            };
        }

        private void Save(DeskData next)
        {
            if (ReadError != null) throw new IOException(ReadError);
            LocalData.Write(path, json.Serialize(next));
            data = next;
        }

        public void SetTask(string task)
        {
            var next = Clone(); next.Task = task; Save(next);
        }

        public void SetPlacement(int x, int y, bool topMost)
        {
            var next = Clone(); next.X = x; next.Y = y; next.TopMost = topMost; Save(next);
        }

        public void SetObservation(bool enabled)
        {
            var next = Clone(); next.ObserveActivity = enabled; Save(next);
        }

        public void SetTaskAnalysis(bool enabled)
        {
            var next = Clone(); next.TaskAnalysis = enabled; Save(next);
        }

        public void SetPetRole(int index)
        {
            var next = Clone();
            next.PetRoleIndex = index >= 0 && index < ReadingRoom.Roles.Length ? index : 0;
            Save(next);
        }

        public void SetFrameless(bool enabled)
        {
            var next = Clone(); next.FramelessPet = enabled; Save(next);
        }
    }

    internal static class PetReplies
    {
        public static string Respond(string text, Role role = null)
        {
            if (CrisisGuard.IsCrisis(text)) return CrisisGuard.HelplineReply;
            if (Regex.IsMatch(text, "几点|几号|星期几|现在.*时间"))
                return "现在是 " + DateTime.Now.ToString("M月d日 HH:mm") + "。";
            if (Regex.IsMatch(text, "累|压力|加班|烦"))
            {
                if (role != null && role.Name == "大鹏") return "走，先离开屏幕喝口水，五分钟后再回来看。";
                if (role != null && role.Name == "阿柚") return "……累了就别硬撑着，先歇十分钟又不会怎么样。";
                if (role != null && role.Name == "小满") return "诶，就像修旧纸一样，手抖的时候得先放下镊子喘口气。";
                if (role != null && role.Name == "陈") return "行。先停手十分钟，把今天真正必须做的那一件挑出来就行。";
                return "嗯。先找个能歇几分钟的地方吧。睡得着吗？想说的话，我听着。";
            }
            if (Regex.IsMatch(text, "你好|在吗|谢谢"))
                return role != null ? role.Greeting : "嗯，我在。今天过得怎么样？";
            return role != null ? role.Reply : "嗯，我听到了。你想继续说说，还是先在这里坐一会儿？";
        }
    }
}

