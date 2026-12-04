using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Kanshan
{
    internal static class DispatchDemo
    {
        internal sealed class Model
        {
            public readonly string Name;
            public readonly double TokenFactor, TimeFactor;
            public readonly int[] Scores;

            public Model(string name, double tokens, double seconds, params int[] scores)
            { Name = name; TokenFactor = tokens; TimeFactor = seconds; Scores = scores; }
        }

        internal sealed class Job
        {
            public readonly string Role, Assignment, Output;
            public readonly int Category, Tokens, MinimumScore;
            public readonly double Seconds;

            public Job(string role, string assignment, int category, int tokens, double seconds, int minimumScore, string output)
            {
                Role = role; Assignment = assignment; Category = category; Tokens = tokens;
                Seconds = seconds; MinimumScore = minimumScore; Output = output;
            }
        }

        internal sealed class Scenario
        {
            public readonly string Title, Request;
            public readonly Job[] Jobs;
            public Scenario(string title, string request, params Job[] jobs) { Title = title; Request = request; Jobs = jobs; }
            public override string ToString() { return Title; }
        }

        internal sealed class Slot
        {
            public readonly Job Job;
            public readonly Model Model;
            public int Tokens { get { return (int)Math.Ceiling(Job.Tokens * Model.TokenFactor); } }
            public double Seconds { get { return Job.Seconds * Model.TimeFactor; } }
            public int Score { get { return Model.Scores[Job.Category]; } }
            public Slot(Job job, Model model) { Job = job; Model = model; }
        }

        internal sealed class Plan
        {
            public readonly Slot[] Slots;
            public int Tokens { get { return Slots.Sum(slot => slot.Tokens); } }
            public double Seconds { get { return Slots.Sum(slot => slot.Seconds); } }
            public double Score { get { return Slots.Average(slot => slot.Score); } }
            public Plan(IEnumerable<Slot> slots) { Slots = slots.ToArray(); }
        }

        private static readonly Model[] Models = {
            new Model("轻量模型 A", .69, 1.10, 81, 89, 73, 82, 81),
            new Model("快响应模型 B", 1.03, .62, 88, 84, 87, 90, 83),
            new Model("推理模型 C", 1.48, 1.50, 94, 91, 97, 93, 96)
        };

        public static readonly Scenario[] Scenarios = {
            new Scenario("把创意变成演示原型", "把「入职前试过一天」做成一个能演示的原型。",
                new Job("设计师", "确定页面和交互", 0, 720, 3.2, 84, "任务卡 → 模拟试做 → 记录想问面试官的问题。"),
                new Job("程序员", "写出页面实现方案", 2, 1180, 5.0, 88, "使用三态流程。卡片显示任务与场景，切换时保留体验者的记录。"),
                new Job("提示词工程师", "设计任务卡生成模板", 1, 590, 2.5, 84, "输入岗位与典型任务，输出任务说明、时间限制、复盘问题。")),
            new Scenario("围读一篇知乎草稿", "对一篇实习经验文章做发布前围读。",
                new Job("提纲编辑", "抽取原句与核心观点", 1, 540, 2.4, 82, "从原文抽取结论：岗位名称不足以说明日常工作。"),
                new Job("论证审阅者", "找证据缺口与反例", 2, 760, 3.8, 85, "个人经历可以支持「我遇到的情况」，推广至全部岗位还需要更多证据。"),
                new Job("改写编辑", "给出三处具体改法", 3, 800, 3.1, 86, "在经验前加上适用场景，把全称判断改为可验证的具体提醒。")),
            new Scenario("把访谈整理成行动方案", "整理访谈，交付一个可验证的下一步。",
                new Job("信息整理员", "把记录整理为事实与待确认项", 1, 600, 3.3, 84, "事实：两位体验者不清楚岗位日常。待确认：哪些问题最容易获得具体回答。"),
                new Job("策划师", "制定一次小规模验证", 0, 700, 3.0, 86, "邀请三位求职者分别用旧版和新版问题清单，比较能否问出具体日程。"),
                new Job("审阅者", "检查验收口径是否可操作", 4, 660, 4.3, 87, "记录每人问到的具体任务数量，保留回答示例供复核。"))
        };

        private static IEnumerable<Plan> Enumerate(Scenario scenario, int index, Slot[] buffer)
        {
            if (index == buffer.Length) { yield return new Plan(buffer); yield break; }
            var job = scenario.Jobs[index];
            foreach (var model in Models.Where(item => item.Scores[job.Category] >= job.MinimumScore))
            {
                buffer[index] = new Slot(job, model);
                foreach (var plan in Enumerate(scenario, index + 1, buffer)) yield return plan;
            }
        }

        public static Plan Recommend(Scenario scenario, int priority, int cap)
        {
            var valid = Enumerate(scenario, 0, new Slot[scenario.Jobs.Length]).Where(plan => cap == 0 || plan.Tokens <= cap);
            if (priority == 1) return valid.OrderBy(plan => plan.Seconds).ThenBy(plan => plan.Tokens).FirstOrDefault();
            if (priority == 2) return valid.OrderByDescending(plan => plan.Score).ThenBy(plan => plan.Tokens).FirstOrDefault();
            return valid.OrderBy(plan => plan.Tokens).ThenBy(plan => plan.Seconds).FirstOrDefault();
        }

        public static Plan Baseline(Scenario scenario)
        {
            return new Plan(scenario.Jobs.Select(job => new Slot(job, Models[Models.Length - 1])));
        }
    }

    internal sealed class DispatchBarChart : Panel
    {
        private int baseTokens, recTokens;
        private double baseSec, recSec;
        private bool hasPlan;

        public DispatchBarChart()
        {
            DoubleBuffered = true;
            Height = 106;
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 4, 0, 6);
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        public void SetData(DispatchDemo.Plan baseline, DispatchDemo.Plan recommended)
        {
            baseTokens = baseline != null ? baseline.Tokens : 0;
            baseSec = baseline != null ? baseline.Seconds : 0;
            hasPlan = recommended != null;
            recTokens = recommended != null ? recommended.Tokens : 0;
            recSec = recommended != null ? recommended.Seconds : 0;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(Palette.Surface)) g.FillRectangle(bg, ClientRectangle);
            using (var pen = new Pen(Palette.Line, 1f)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            if (!hasPlan || baseTokens <= 0 || baseSec <= 0) return;

            int labelW = 106;
            int rightW = 248;
            int barX = labelW + 10;
            int maxBarW = Math.Max(40, Width - barX - rightW - 16);

            DrawPair(g, 10, "Token 消耗", baseTokens, recTokens,
                baseTokens.ToString("N0"), recTokens.ToString("N0"),
                baseTokens > recTokens ? "省 " + ((baseTokens - recTokens) * 100 / baseTokens) + "%" : "持平",
                barX, maxBarW, rightW);

            DrawPair(g, 58, "串行耗时", baseSec, recSec,
                baseSec.ToString("0.0") + "s", recSec.ToString("0.0") + "s",
                baseSec > recSec ? "快 " + (int)Math.Round((baseSec - recSec) * 100.0 / baseSec) + "%" : "持平",
                barX, maxBarW, rightW);
        }

        private static void DrawPair(Graphics g, int y, string label, double baseline, double rec,
            string baseText, string recText, string delta, int barX, int maxBarW, int rightW)
        {
            using (var titleFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold))
            using (var smallFont = new Font("Microsoft YaHei UI", 8f))
            {
                TextRenderer.DrawText(g, label, titleFont, new Rectangle(10, y + 6, 100, 26), Palette.Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                double maxVal = Math.Max(baseline, rec);
                int wBase = Math.Max(8, (int)Math.Round(maxBarW * (baseline / maxVal)));
                int wRec = Math.Max(8, (int)Math.Round(maxBarW * (rec / maxVal)));

                using (var b1 = new SolidBrush(Color.FromArgb(196, 208, 204)))
                using (var p1 = Palette.RoundedRect(new Rectangle(barX, y + 5, wBase, 11), 4))
                    g.FillPath(b1, p1);
                using (var b2 = new SolidBrush(Palette.Moss))
                using (var p2 = Palette.RoundedRect(new Rectangle(barX, y + 22, wRec, 12), 4))
                    g.FillPath(b2, p2);

                int tx = barX + maxBarW + 12;
                TextRenderer.DrawText(g, "单模型 " + baseText, smallFont, new Rectangle(tx, y + 1, rightW, 19), Palette.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, "分配师 " + recText + "（" + delta + "）", titleFont, new Rectangle(tx, y + 19, rightW, 21), Palette.Moss, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }
        }
    }

    internal sealed partial class MainWindow
    {
        private static string PlanMetrics(DispatchDemo.Plan plan)
        {
            return plan.Tokens.ToString("N0") + " Token   ·   " + plan.Seconds.ToString("0.0") +
                " 秒   ·   样例评分 " + plan.Score.ToString("0.0") + "/100";
        }

        private Panel BuildDispatchSimulation()
        {
            var page = Page("模型分配师");
            var layout = Palette.Stack(2);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(Palette.Label("本机演示 · 直观对比单模型全包与多岗位协同分配的 Token、耗时与质量门槛。", 10, false), 0, 0);

            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63));
            var left = Palette.Stack(9);
            left.BackColor = Palette.Surface;
            left.Padding = new Padding(12);
            left.Margin = new Padding(0, 0, 12, 0);
            for (int i = 0; i < 7; i++) left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(Palette.Label("选择任务", 13, true), 0, 0);
            var scenario = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = "分配演示任务", Margin = new Padding(0, 0, 0, 6) };
            scenario.Items.AddRange(DispatchDemo.Scenarios);
            left.Controls.Add(scenario, 0, 1);
            var prompt = Palette.Label("", 9, false);
            left.Controls.Add(prompt, 0, 2);
            left.Controls.Add(Palette.Label("优先目标", 12, true), 0, 3);
            var priority = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = "模型分配优先目标", Margin = new Padding(0, 0, 0, 9) };
            priority.Items.AddRange(new object[] { "少用 Token", "更快完成", "质量优先" });
            left.Controls.Add(priority, 0, 4);
            left.Controls.Add(Palette.Label("Token 上限", 12, true), 0, 5);
            var caps = new[] { 0, 2200, 3000, 4000 };
            var budget = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = "模拟 Token 上限", Margin = new Padding(0, 0, 0, 6) };
            budget.Items.AddRange(caps.Select(cap => (object)(cap == 0 ? "不限" : cap.ToString("N0"))).ToArray());
            left.Controls.Add(budget, 0, 6);
            var run = Palette.Button("运行分工模拟", true);
            run.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            left.Controls.Add(run, 0, 8);
            left.SizeChanged += delegate { prompt.MaximumSize = new Size(Math.Max(135, left.ClientSize.Width - 28), 0); };

            var right = Palette.Stack(6);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 114));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
            right.Controls.Add(Palette.Label("看山的分工单", 15, true), 0, 0);
            var totals = Palette.Label("", 10, true);
            var baseline = Palette.Label("", 9, false);
            var chart = new DispatchBarChart();
            right.Controls.Add(totals, 0, 1);
            right.Controls.Add(baseline, 0, 2);
            right.Controls.Add(chart, 0, 3);
            var assignments = Palette.TextArea(true);
            assignments.AccessibleName = "模型推荐分工";
            right.Controls.Add(assignments, 0, 4);
            var receipt = Palette.TextArea(true);
            receipt.AccessibleName = "分工模拟回执";
            right.Controls.Add(receipt, 0, 5);
            right.SizeChanged += delegate
            {
                totals.MaximumSize = baseline.MaximumSize = new Size(Math.Max(180, right.ClientSize.Width - 8), 0);
            };

            DispatchDemo.Plan selected = null;
            Action refresh = delegate
            {
                if (scenario.SelectedIndex < 0 || priority.SelectedIndex < 0 || budget.SelectedIndex < 0) return;
                var task = (DispatchDemo.Scenario)scenario.SelectedItem;
                var single = DispatchDemo.Baseline(task);
                prompt.Text = task.Request;
                selected = DispatchDemo.Recommend(task, priority.SelectedIndex, caps[budget.SelectedIndex]);
                baseline.Text = "单模型对照 C（模拟）  " + PlanMetrics(single);
                chart.SetData(single, selected);
                run.Enabled = selected != null;
                receipt.Text = selected == null ? "调整预算后可重新比较组合。" : "点左侧「运行分工模拟」查看各岗位交付样例与完整用量回执。";
                if (selected == null)
                {
                    totals.Text = "预算内没有通过岗位验收门槛的组合。";
                    assignments.Text = "提高 Token 上限，或换一个任务查看可用组合。";
                    return;
                }

                int savedTokens = single.Tokens - selected.Tokens;
                totals.Text = "推荐组合（模拟）  " + PlanMetrics(selected) +
                    (savedTokens > 0 ? "  ·  比对照少 " + savedTokens.ToString("N0") + " Token" : "");
                var text = new StringBuilder();
                foreach (var slot in selected.Slots)
                {
                    text.AppendLine(slot.Job.Role + " · " + slot.Model.Name)
                        .AppendLine(slot.Job.Assignment + "。样例评分 " + slot.Score + "，岗位门槛 " + slot.Job.MinimumScore + "。")
                        .AppendLine();
                }
                assignments.Text = text.ToString();
            };

            scenario.SelectedIndexChanged += delegate { refresh(); };
            priority.SelectedIndexChanged += delegate { refresh(); };
            budget.SelectedIndexChanged += delegate { refresh(); };
            run.Click += delegate
            {
                if (selected == null) return;
                var text = new StringBuilder("模拟回执").AppendLine().AppendLine(PlanMetrics(selected)).AppendLine();
                foreach (var slot in selected.Slots)
                {
                    text.AppendLine(slot.Job.Role + " · " + slot.Tokens.ToString("N0") + " Token · " + slot.Seconds.ToString("0.0") + " 秒")
                        .AppendLine(slot.Job.Output).AppendLine();
                }
                receipt.Text = text.ToString();
            };
            scenario.SelectedIndex = priority.SelectedIndex = budget.SelectedIndex = 0;
            split.Controls.Add(left, 0, 0);
            split.Controls.Add(right, 1, 0);
            layout.Controls.Add(split, 0, 1);
            page.Controls.Add(layout);
            return page;
        }
    }
}
