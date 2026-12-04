using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Kanshan
{
    internal sealed partial class MainWindow
    {
        private readonly FreeDispatch freeDispatch = new FreeDispatch();
        private ModelPoolStore modelPoolStore;

        private Panel BuildDispatch()
        {
            modelPoolStore = new ModelPoolStore(diary.DataFolder);
            var page = Page("模型分配师");
            var modes = new TabControl { Dock = DockStyle.Fill, AccessibleName = "模型分配模式" };
            var live = new TabPage("在线多模型协作") { BackColor = Palette.White, Padding = new Padding(10) };
            var demo = new TabPage("离线演示 · 推荐") { BackColor = Palette.White, Padding = new Padding(10) };
            var livePage = BuildFreeDispatch(modes, live);
            var demoPage = BuildDispatchSimulation();
            livePage.Dock = demoPage.Dock = DockStyle.Fill;
            live.Controls.Add(livePage);
            demo.Controls.Add(demoPage);
            modes.TabPages.AddRange(new[] { live, demo });
            modes.SelectedTab = connections.HasModel ? live : demo;
            page.Controls.Add(modes);
            return page;
        }

        private Panel BuildFreeDispatch(TabControl modeTabs, TabPage liveModeTab)
        {
            var panel = new Panel { BackColor = Palette.White };
            var columns = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2, RowCount = 1 };
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 41));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 59));

            var input = Palette.Stack(8);
            input.BackColor = Palette.Surface;
            input.Padding = new Padding(12);
            input.Margin = new Padding(0, 0, 10, 0);
            input.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            input.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            input.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int i = 3; i < 8; i++) input.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            input.Controls.Add(Palette.Label("你想完成什么？", 14, true), 0, 0);
            var hint = Palette.Label("写下任务、交付格式，由多个模型分岗位接力完成。", 9, false);
            input.Controls.Add(hint, 0, 1);
            var task = Palette.TextArea(false);
            task.AccessibleName = "任务描述";
            task.MaxLength = 2400;
            input.Controls.Add(task, 0, 2);

            var actions = Palette.Row();
            actions.WrapContents = true;
            var run = Palette.Button("提交多模型协作", true);
            var example = Palette.Button("填入示例", false);
            var cancel = Palette.Button("取消", false);
            foreach (var button in new[] { run, example, cancel })
            {
                button.Padding = new Padding(8, 4, 8, 4);
                actions.Controls.Add(button);
            }
            input.Controls.Add(actions, 0, 3);

            // 主页面直接可见的「当前多模型分工预览卡」
            var planCard = Palette.Stack(2);
            planCard.AutoSize = true;
            planCard.BackColor = Palette.White;
            planCard.Padding = new Padding(9, 7, 9, 7);
            planCard.Margin = new Padding(0, 4, 0, 4);
            planCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            planCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            planCard.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(Palette.Line, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, planCard.Width - 1, planCard.Height - 1);
            };
            var planHeader = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty, BackColor = Color.Transparent };
            planHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            planHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            planHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var planTitle = Palette.Label("当前协作分工", 9, true);
            planTitle.ForeColor = Palette.Bright;
            planTitle.Margin = new Padding(0, 4, 4, 2);
            var managePoolShortcut = Palette.Button("管理模型池", false);
            var assignRolesShortcut = Palette.Button("按岗位指定", false);
            managePoolShortcut.Padding = assignRolesShortcut.Padding = new Padding(6, 2, 6, 2);
            managePoolShortcut.Margin = assignRolesShortcut.Margin = new Padding(3, 0, 0, 2);
            planHeader.Controls.Add(planTitle, 0, 0);
            planHeader.Controls.Add(assignRolesShortcut, 1, 0);
            planHeader.Controls.Add(managePoolShortcut, 2, 0);
            var planPreview = Palette.Label("", 9, false);
            planPreview.ForeColor = Palette.Ink;
            planPreview.Margin = new Padding(0, 2, 0, 0);
            planCard.Controls.Add(planHeader, 0, 0);
            planCard.Controls.Add(planPreview, 0, 1);
            input.Controls.Add(planCard, 0, 4);

            var status = Palette.Label("", 9, true);
            var verifyAccount = new LinkLabel { Text = "打开魔搭账号设置", AutoSize = true, LinkColor = Palette.Moss, Visible = false };
            string verificationPage = FreeKeyDialog.ModelScopeAccountPage;
            verifyAccount.LinkClicked += delegate { FreeKeyDialog.OpenProviderPage(this, verificationPage); };
            var cloudNotice = Palette.Label("", 8, false);
            cloudNotice.Margin = new Padding(0, 2, 0, 0);
            input.Controls.Add(status, 0, 5);
            input.Controls.Add(verifyAccount, 0, 6);
            input.Controls.Add(cloudNotice, 0, 7);
            input.SizeChanged += delegate
            {
                var width = new Size(Math.Max(100, input.ClientSize.Width - input.Padding.Horizontal), 0);
                hint.MaximumSize = status.MaximumSize = cloudNotice.MaximumSize = width;
                planPreview.MaximumSize = new Size(Math.Max(100, width.Width - 22), 0);
            };
            columns.Controls.Add(input, 0, 0);

            var tabs = new TabControl { Dock = DockStyle.Fill, Margin = Padding.Empty };
            var resultTab = new TabPage("任务结果") { BackColor = Palette.White, Padding = new Padding(8) };
            var processTab = new TabPage("过程与用量") { BackColor = Palette.White, Padding = new Padding(8) };
            var settingsTab = new TabPage("多模型设置") { BackColor = Palette.White, Padding = new Padding(8), AutoScroll = true };
            tabs.TabPages.AddRange(new[] { resultTab, processTab, settingsTab });
            columns.Controls.Add(tabs, 1, 0);
            panel.Controls.Add(columns);

            var results = Palette.Stack(3);
            results.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            results.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            results.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var resultInfo = Palette.Label("", 9, false);
            resultInfo.ForeColor = Palette.Bright;
            resultInfo.Visible = false;
            resultInfo.AccessibleName = "结果对应的任务";
            results.Controls.Add(resultInfo, 0, 0);
            results.SizeChanged += delegate
            {
                resultInfo.MaximumSize = new Size(Math.Max(100, results.ClientSize.Width - 8), 0);
            };
            var exports = Palette.Row();
            exports.WrapContents = true;
            var copy = Palette.Button("复制结果", false);
            var save = Palette.Button("另存为 Markdown", false);
            var toReview = Palette.Button("送去围读", false);
            var toPet = Palette.Button("交给桌宠跟进", false);
            foreach (var btn in new[] { copy, save, toReview, toPet })
            {
                btn.Padding = new Padding(9, 4, 9, 4);
                exports.Controls.Add(btn);
            }
            results.Controls.Add(exports, 0, 1);
            var resultText = Palette.TextArea(true);
            resultText.AccessibleName = "任务结果正文";
            resultText.BackColor = Palette.White;
            resultText.Text = "提交任务后，多模型按岗位接力协作生成的最终成品会显示在这里。";
            results.Controls.Add(resultText, 0, 2);
            resultTab.Controls.Add(results);

            var receipt = Palette.TextArea(true);
            receipt.AccessibleName = "模型分工与用量";
            receipt.Text = "提交任务后，可以在这里查看每个岗位由哪个具体模型执行、中间产出以及实际 Token 与耗时回执。";
            processTab.Controls.Add(receipt);

            // Tab 3: 多模型设置
            var options = Palette.Stack(12);
            options.Dock = DockStyle.Top;
            options.AutoSize = true;
            for (int i = 0; i < 12; i++) options.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var providerPicker = DispatchOption(options, 0, "协作算力来源",
                new object[]
                {
                    "多模型协作池（推荐 · 同接口多模型 / 跨厂商混搭）",
                    "魔搭 ModelScope（多模型预设）",
                    "OpenRouter（自动拉取免费多模型目录）",
                    "免注册云端 · AI Horde（免费开源多模型）"
                });
            providerPicker.AccessibleName = "模型分配云服务";

            var providerActions = Palette.Row();
            providerActions.WrapContents = true;
            var setup = Palette.Button("配置 API Key", false);
            var discover = Palette.Button("刷新免费目录", false);
            var browse = Palette.Button("查看目录", false);
            providerActions.Controls.AddRange(new Control[] { setup, discover, browse });
            options.Controls.Add(providerActions, 0, 2);

            // 多模型池管理面板（仅在 Primary 模式下显示）
            var poolPanel = Palette.Stack(3);
            poolPanel.AutoSize = true;
            poolPanel.BackColor = Palette.Surface;
            poolPanel.Padding = new Padding(10);
            poolPanel.Margin = new Padding(0, 4, 0, 8);
            poolPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            poolPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
            poolPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            poolPanel.Controls.Add(Palette.Label("协作模型池（可混合不同厂商、不同 API Key 的多个模型）", 9, true), 0, 0);
            var poolList = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, AccessibleName = "协作模型池列表" };
            poolPanel.Controls.Add(poolList, 0, 1);
            var poolBtns = Palette.Row();
            poolBtns.WrapContents = true;
            var addPoolBtn = Palette.Button("+ 添加模型", true);
            var probePoolBtn = Palette.Button("探测当前接口模型", false);
            var editPoolBtn = Palette.Button("编辑", false);
            var removePoolBtn = Palette.Button("移除", false);
            foreach (var b in new[] { addPoolBtn, probePoolBtn, editPoolBtn, removePoolBtn })
            {
                b.Padding = new Padding(8, 3, 8, 3);
                poolBtns.Controls.Add(b);
            }
            poolPanel.Controls.Add(poolBtns, 0, 2);
            options.Controls.Add(poolPanel, 0, 3);

            var scenario = DispatchOption(options, 4, "岗位模板", new[] { FreeDispatch.Automatic }.Concat(DispatchDemo.Scenarios).ToArray());
            var priority = DispatchOption(options, 6, "自动分配偏好", new object[] { "少用 Token", "更快完成", "质量优先" });
            var limits = new[] { 1200, 2400, 4800 };
            var budget = DispatchOption(options, 8, "总输出 Token 上限", limits.Select(x => (object)x.ToString("N0")).ToArray());
            var manualAssignBtn = Palette.Button("按岗位手动指定模型", false);
            manualAssignBtn.Margin = new Padding(0, 4, 0, 6);
            options.Controls.Add(manualAssignBtn, 0, 10);
            settingsTab.Controls.Add(options);

            string path = null;
            string key = "";
            string deliverable = "";
            string resultSource = "";
            var provider = DispatchProvider.Primary;
            FreeModel[] catalog = new FreeModel[0];
            FreeStep[] steps = new FreeStep[0];
            var manualOverrides = new Dictionary<int, string>();
            CancellationTokenSource operation = null;

            Func<bool> hasCredentials = delegate
            {
                if (provider == DispatchProvider.Horde) return true;
                if (provider == DispatchProvider.Primary)
                {
                    return catalog.Length > 0 && catalog.All(m => m.PoolEntry != null && m.PoolEntry.Resolve(connections).HasModel);
                }
                return key.Length > 0;
            };

            Action refreshPoolListUi = delegate
            {
                modelPoolStore.EnsureSeededFromPrimary(connections);
                var all = modelPoolStore.All();
                poolList.BeginUpdate();
                try
                {
                    int keep = poolList.SelectedIndex;
                    poolList.Items.Clear();
                    foreach (var m in all) poolList.Items.Add(m);
                    if (poolList.Items.Count > 0) poolList.SelectedIndex = Math.Max(0, Math.Min(keep, poolList.Items.Count - 1));
                }
                finally { poolList.EndUpdate(); }
            };

            Action enable = delegate
            {
                bool busy = operation != null;
                setup.Enabled = discover.Enabled = scenario.Enabled = priority.Enabled = budget.Enabled = providerPicker.Enabled = !busy;
                addPoolBtn.Enabled = probePoolBtn.Enabled = !busy;
                editPoolBtn.Enabled = removePoolBtn.Enabled = !busy && poolList.SelectedItem is PoolModel;
                poolPanel.Visible = provider == DispatchProvider.Primary;
                setup.Visible = provider == DispatchProvider.ModelScope || provider == DispatchProvider.OpenRouter;
                discover.Visible = provider == DispatchProvider.OpenRouter || provider == DispatchProvider.Horde;
                browse.Visible = provider != DispatchProvider.Primary;
                setup.Text = provider == DispatchProvider.ModelScope ? "配置魔搭 Token" : "配置 API Key";
                task.ReadOnly = busy;
                example.Enabled = !busy && String.IsNullOrWhiteSpace(task.Text);
                browse.Enabled = !busy && catalog.Length > 0;
                assignRolesShortcut.Enabled = manualAssignBtn.Enabled = !busy && catalog.Length > 0;
                run.Enabled = !busy && hasCredentials() && steps.Length > 0 && !String.IsNullOrWhiteSpace(task.Text);
                cancel.Visible = busy;
                copy.Enabled = save.Enabled = toReview.Enabled = toPet.Enabled = deliverable.Length > 0;
            };

            Action refreshPlan = delegate
            {
                if (scenario.SelectedIndex < 0 || priority.SelectedIndex < 0 || budget.SelectedIndex < 0) return;
                verifyAccount.Visible = false;
                if (provider == DispatchProvider.Primary)
                {
                    refreshPoolListUi();
                    catalog = modelPoolStore.All()
                        .Where(m => m.Resolve(connections).HasModel)
                        .Select(m => new FreeModel(m.Id, m.Name, m.MaxOutput > 0 ? m.MaxOutput : 4096, m.Specialty, m))
                        .ToArray();
                }
                steps = FreeDispatch.Plan((DispatchDemo.Scenario)scenario.SelectedItem, catalog, priority.SelectedIndex,
                    limits[budget.SelectedIndex], provider, manualOverrides);

                int distinctCount = steps.Select(s => s.Model.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                planTitle.Text = steps.Length == 0
                    ? "当前协作分工（未就绪）"
                    : (distinctCount > 1 ? "当前协作分工（" + distinctCount + " 个不同模型协同）" : "当前协作分工（单模型 · 建议添加更多模型）");
                if (steps.Length == 0)
                {
                    planPreview.Text = provider == DispatchProvider.Primary
                        ? "请点「管理模型池」添加模型，或先在右上角「连接设置」填入 API Key。"
                        : "当前云端暂无可用模型，请先到「多模型设置」刷新目录。";
                }
                else
                {
                    var lines = steps.Select((step, idx) =>
                        step.Job.Role + "  →  " + step.Model.Name
                        + (String.IsNullOrWhiteSpace(step.Model.Specialty) ? "" : "（" + step.Model.Specialty + "）")
                        + (manualOverrides.ContainsKey(idx) ? " [手动]" : ""));
                    planPreview.Text = String.Join(Environment.NewLine, lines)
                        + (distinctCount == 1 && provider == DispatchProvider.Primary
                            ? Environment.NewLine + "提示：点「管理模型池」添加或探测更多模型，即可让不同模型分担不同岗位。"
                            : "");
                }

                if (provider == DispatchProvider.Primary)
                {
                    status.Text = catalog.Length == 0
                        ? "模型池为空：可在「多模型设置」添加跨厂商模型，或在右上角配置主连接。"
                        : "已就绪 · 池内 " + catalog.Length + " 个模型，本次由 " + distinctCount + " 个模型协同。";
                }
                else if (steps.Length == 0)
                {
                    status.Text = provider == DispatchProvider.Horde
                        ? "暂无在线模型，可在「多模型设置」中刷新免费目录。"
                        : "请在「多模型设置」中刷新免费目录，并配置 API Key。";
                }
                else
                {
                    status.Text = provider == DispatchProvider.ModelScope
                        ? (key.Length == 0 ? "请在「多模型设置」中配置魔搭 Token。" : "已就绪 · 魔搭 " + catalog.Length + " 个预设模型协同。")
                        : provider == DispatchProvider.Horde
                            ? "已就绪 · AI Horde " + catalog.Length + " 个在线模型（" + distinctCount + " 模型协同）。"
                            : (key.Length == 0 ? "请在「多模型设置」中配置 OpenRouter Key。" : "已就绪 · OpenRouter " + catalog.Length + " 个免费模型。");
                }
                enable();
            };
            refreshDispatchConnections = delegate { refreshPlan(); };

            Action openRoleAssign = delegate
            {
                if (steps.Length == 0 || catalog.Length == 0) return;
                using (var dlg = new RoleAssignDialog(steps, catalog, manualOverrides))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    manualOverrides.Clear();
                    foreach (var kv in dlg.ResultOverrides) manualOverrides[kv.Key] = kv.Value;
                    refreshPlan();
                }
            };
            assignRolesShortcut.Click += delegate { openRoleAssign(); };
            manualAssignBtn.Click += delegate { openRoleAssign(); };
            managePoolShortcut.Click += delegate { tabs.SelectedTab = settingsTab; };
            poolList.SelectedIndexChanged += delegate { enable(); };

            addPoolBtn.Click += delegate
            {
                using (var dlg = new PoolModelDialog(null, connections.HasModel))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    var list = modelPoolStore.All().ToList();
                    list.Add(dlg.Result);
                    try { modelPoolStore.Save(list); }
                    catch (Exception) { MessageBox.Show(this, "无法加密保存模型池。", "模型分配师"); return; }
                    refreshPlan();
                }
            };
            editPoolBtn.Click += delegate
            {
                var target = poolList.SelectedItem as PoolModel;
                if (target == null) return;
                using (var dlg = new PoolModelDialog(target, connections.HasModel))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    var list = modelPoolStore.All().ToList();
                    int idx = list.FindIndex(m => m.Id == target.Id);
                    if (idx >= 0) list[idx] = dlg.Result;
                    try { modelPoolStore.Save(list); }
                    catch (Exception) { MessageBox.Show(this, "无法加密保存模型池。", "模型分配师"); return; }
                    refreshPlan();
                }
            };
            removePoolBtn.Click += delegate
            {
                var target = poolList.SelectedItem as PoolModel;
                if (target == null) return;
                var list = modelPoolStore.All().Where(m => m.Id != target.Id).ToList();
                try { modelPoolStore.Save(list); }
                catch (Exception) { MessageBox.Show(this, "无法更新模型池。", "模型分配师"); return; }
                manualOverrides.Clear();
                refreshPlan();
            };
            probePoolBtn.Click += async delegate
            {
                if (!connections.HasModel)
                {
                    MessageBox.Show(this, "请先点右上角「连接设置」配置主模型地址和 Key，再探测该接口可用的多模型列表。", "探测模型");
                    return;
                }
                operation = new CancellationTokenSource();
                enable();
                status.Text = "正在向当前接口查询可用模型列表 (/models)…";
                try
                {
                    string[] ids = await online.ListModels(connections, operation.Token);
                    if (IsDisposed || Disposing) return;
                    var existing = new HashSet<string>(modelPoolStore.All().Select(m => m.ModelId), StringComparer.OrdinalIgnoreCase);
                    using (var dlg = new DiscoverModelsDialog(ids, existing))
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedModelIds.Length > 0)
                        {
                            var list = modelPoolStore.All().ToList();
                            foreach (string mid in dlg.SelectedModelIds)
                            {
                                if (list.Any(m => String.Equals(m.ModelId, mid, StringComparison.OrdinalIgnoreCase))) continue;
                                list.Add(new PoolModel
                                {
                                    Id = "pool-" + Guid.NewGuid().ToString("N").Substring(0, 8),
                                    Name = ModelPoolStore.PrettyName(mid),
                                    ModelId = mid,
                                    Specialty = ModelPoolStore.InferSpecialty(mid),
                                    MaxOutput = 4096,
                                    UsePrimaryConn = true
                                });
                            }
                            modelPoolStore.Save(list);
                        }
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    if (!IsDisposed && !Disposing)
                        MessageBox.Show(this, ConnectionError(ex), "探测接口模型", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                finally
                {
                    if (operation != null) { operation.Dispose(); operation = null; }
                    if (!IsDisposed && !Disposing) refreshPlan();
                }
            };

            setup.Click += delegate
            {
                using (var dialog = new FreeKeyDialog(provider, key, path))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    key = dialog.Key;
                    refreshPlan();
                }
            };
            browse.Click += delegate
            {
                string titleText = provider == DispatchProvider.ModelScope ? "魔搭云端模型预设" : "当前免费文本模型";
                using (var dialog = new Form { Text = titleText + " · " + catalog.Length + " 个",
                    StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
                    ClientSize = new Size(585, 410), Padding = new Padding(12), BackColor = Palette.Paper })
                {
                    var list = Palette.TextArea(true);
                    list.Text = String.Join(Environment.NewLine + Environment.NewLine, catalog.Select(model =>
                        model.Name + Environment.NewLine + model.Id));
                    dialog.Controls.Add(list);
                    dialog.ShowDialog(this);
                }
            };
            Action refreshCatalog = async delegate
            {
                if (provider == DispatchProvider.Primary || provider == DispatchProvider.ModelScope)
                {
                    refreshPlan();
                    return;
                }
                operation = new CancellationTokenSource();
                enable();
                status.Text = provider == DispatchProvider.Horde ? "正在读取 AI Horde 在线模型…" : "正在读取 OpenRouter 免费目录…";
                string errorText = null;
                try
                {
                    catalog = await freeDispatch.Catalog(provider, operation.Token);
                    if (catalog.Length == 0) errorText = "目录里暂时没有符合条件的免费文本模型。";
                }
                catch (OperationCanceledException) { errorText = "已取消刷新。"; }
                catch (Exception error) { errorText = ConnectionError(error); }
                finally
                {
                    operation.Dispose();
                    operation = null;
                    if (!IsDisposed && !Disposing)
                    {
                        refreshPlan();
                        if (errorText != null) status.Text = errorText;
                    }
                }
            };
            discover.Click += delegate { refreshCatalog(); };

            run.Click += async delegate
            {
                if (!hasCredentials() || steps.Length == 0 || String.IsNullOrWhiteSpace(task.Text)) return;
                var selected = steps;
                string requestText = task.Text.Trim();
                int contextLimit = priority.SelectedIndex == 0 ? 450 : 950;
                operation = new CancellationTokenSource();
                verifyAccount.Visible = false;
                var progressLog = new List<string>();
                if (deliverable.Length == 0) resultText.Text = "正在启动多模型岗位协作（共 " + selected.Length + " 个阶段）…";
                else resultInfo.Text = resultSource + " · 新任务处理中";
                tabs.SelectedTab = resultTab;
                enable();
                receipt.Text = Preview(requestText, 75) + Environment.NewLine + Environment.NewLine
                    + String.Join(Environment.NewLine, selected.Select(step => step.Job.Role + " · " + step.Model.Name
                        + (step.Model.PoolEntry != null ? " (" + step.Model.PoolEntry.ModelId + ")" : "")
                        + " · 输出上限 " + step.OutputLimit + " Token")) + Environment.NewLine + Environment.NewLine;
                var drafts = new List<string>();
                var usedModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                long knownTotal = 0;
                double totalSeconds = 0;
                int returnedSteps = 0;
                bool allTotals = true;
                try
                {
                    for (int stepIndex = 0; stepIndex < selected.Length; stepIndex++)
                    {
                        var step = selected[stepIndex];
                        operation.Token.ThrowIfCancellationRequested();
                        string stepLabel = "【" + (stepIndex + 1) + "/" + selected.Length + "】" + step.Job.Role + " → " + step.Model.Name;
                        status.Text = step.IsDelivery ? "交付编辑（" + step.Model.Name + "）正在整合最终成品…" : "处理中 · " + stepLabel;
                        if (deliverable.Length == 0)
                        {
                            resultText.Text = String.Join(Environment.NewLine, progressLog)
                                + (progressLog.Count > 0 ? Environment.NewLine : "")
                                + "▸ " + stepLabel + " 正在工作…";
                        }

                        FreeReceipt result;
                        if (provider == DispatchProvider.Primary)
                        {
                            Connections stepConn = step.Model.PoolEntry.Resolve(connections);
                            result = await online.DispatchRun(stepConn, step.Job.Role, step.Job.Assignment,
                                step.IsDelivery, requestText,
                                String.Join(Environment.NewLine + Environment.NewLine, drafts),
                                step.OutputLimit, operation.Token);
                        }
                        else
                        {
                            result = await freeDispatch.Run(provider, step, key, requestText,
                                String.Join(Environment.NewLine + Environment.NewLine, drafts), operation.Token);
                        }

                        operation.Token.ThrowIfCancellationRequested();
                        if (IsDisposed || Disposing) return;
                        returnedSteps++;
                        usedModels.Add(result.Model);
                        knownTotal += result.Total.GetValueOrDefault();
                        totalSeconds += result.Seconds;
                        allTotals &= result.Total.HasValue;
                        bool overLimit = result.Output.HasValue && result.Output.Value > step.OutputLimit;
                        receipt.AppendText(step.Job.Role + " · " + step.Model.Name + " [" + result.Model + "]" + Environment.NewLine
                            + "输入 " + Usage(result.Input) + " / 输出 " + Usage(result.Output) + " / 总计 " + Usage(result.Total)
                            + " Token · " + result.Seconds.ToString("0.0") + " 秒" + Environment.NewLine
                            + (result.Text.Length == 0 ? "此步骤未返回正文。" : WindowsLines(result.Text))
                            + (result.Truncated ? Environment.NewLine + "已达到本步骤输出上限。" : "")
                            + (overLimit ? Environment.NewLine + "（提示：服务端报告的输出 Token 高于预设上限，可能含推理过程。）" : "")
                            + Environment.NewLine + Environment.NewLine);
                        progressLog.Add("✓ " + stepLabel + "（" + result.Seconds.ToString("0.0") + " 秒"
                            + (result.Total.HasValue ? " · " + result.Total.Value.ToString("N0") + " Token" : "") + "）");
                        if (!step.IsDelivery)
                        {
                            if (result.Text.Length > 0)
                                drafts.Add("【" + step.Job.Role + " / " + step.Model.Name + "】" + Environment.NewLine
                                    + (result.Text.Length > contextLimit ? result.Text.Substring(0, contextLimit) + "…" : result.Text));
                            continue;
                        }
                        if (result.Text.Length == 0) throw new ServiceError("模型未返回最终正文，可重新提交任务。");
                        deliverable = result.Text;
                        resultText.Text = WindowsLines(deliverable);
                        resultSource = "协作完成：" + usedModels.Count + " 个模型（" + String.Join(" + ", usedModels) + "） · "
                            + totalSeconds.ToString("0.0") + " 秒"
                            + (knownTotal > 0 ? " · " + knownTotal.ToString("N0") + " Token" : "")
                            + (result.Truncated ? " · 输出可能未完" : "");
                        resultInfo.Text = resultSource;
                        resultInfo.Visible = true;
                        status.Text = result.Truncated
                            ? "结果可能未写完。可调高输出上限，或将任务拆小后再提交。"
                            : "已由 " + usedModels.Count + " 个模型协作完成，可复制、送去围读或交给桌宠跟进。";
                    }
                }
                catch (OperationCanceledException)
                {
                    if (!IsDisposed && !Disposing)
                    {
                        status.Text = "已取消等待，已发出的请求可能已消耗额度。";
                        if (deliverable.Length == 0) resultText.Text = "任务已取消。可以修改输入后重新提交。";
                        else resultInfo.Text = resultSource + " · 新任务已取消";
                    }
                }
                catch (Exception error)
                {
                    if (!IsDisposed && !Disposing)
                    {
                        status.Text = "已停止 · " + ConnectionError(error);
                        if (deliverable.Length == 0)
                            resultText.Text = "任务未生成结果。请查看左侧提示，也可在「过程与用量」中查看已经返回的内容。\r\n\r\n如果提示某个模型不可用，可切到「多模型设置」点「探测当前接口模型」勾选你当前账号实际支持的模型。";
                        else resultInfo.Text = resultSource + " · 新任务未完成";
                        bool email = error is ServiceError && error.Message == FreeDispatch.ScopeEmailRequired;
                        verifyAccount.Visible = email || (error is ServiceError && error.Message == FreeDispatch.ScopeVerificationRequired);
                        verificationPage = email ? FreeKeyDialog.ModelScopeEmailPage : FreeKeyDialog.ModelScopeAccountPage;
                        verifyAccount.Text = email ? "打开魔搭邮箱验证设置" : "打开魔搭账号设置";
                    }
                }
                finally
                {
                    operation.Dispose();
                    operation = null;
                    if (!IsDisposed && !Disposing)
                    {
                        if (returnedSteps > 0)
                            receipt.AppendText(returnedSteps == selected.Length && allTotals
                                ? "本次协作共调用 " + usedModels.Count + " 个模型 · 总用量 " + knownTotal.ToString("N0") + " Token（含输入） · 总耗时 " + totalSeconds.ToString("0.0") + " 秒"
                                : "已返回 " + returnedSteps + " / " + selected.Length + " 个阶段，已报告用量 "
                                    + knownTotal.ToString("N0") + " Token（含输入）。");
                        enable();
                    }
                }
            };

            example.Click += delegate
            {
                task.Text = "为「入职前试过一天」写一张给应届生的体验邀请卡。包含标题、一个具体的试做任务、体验时长和一道复盘问题，正文不超过 180 字。";
                task.Focus();
                task.SelectionStart = task.TextLength;
            };
            copy.Click += delegate
            {
                try { Clipboard.SetText(deliverable); resultInfo.Text = resultSource + " · 已复制"; }
                catch (System.Runtime.InteropServices.ExternalException) { resultInfo.Text = resultSource + " · 剪贴板正忙"; }
            };
            save.Click += delegate
            {
                string content = deliverable;
                string source = resultSource;
                using (var dialog = new SaveFileDialog { Filter = "Markdown 文件 (*.md)|*.md", FileName = "看山任务结果.md", RestoreDirectory = true })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    string message = " · 已保存";
                    try { File.WriteAllText(dialog.FileName, content); }
                    catch (IOException) { message = " · 保存失败，请检查文件或换一个位置"; }
                    catch (UnauthorizedAccessException) { message = " · 当前文件夹无法写入"; }
                    resultInfo.Text = resultSource + (source == resultSource ? message : " · 先前结果" + message);
                }
            };
            toReview.Click += delegate
            {
                if (deliverable.Length == 0) return;
                if (sendToReview != null) sendToReview(deliverable);
                OpenPage(0);
            };
            toPet.Click += delegate
            {
                if (deliverable.Length == 0) return;
                EditFollowUp("复核多模型协作结果：" + Preview(task.Text, 38));
            };
            cancel.Click += delegate { if (operation != null) operation.Cancel(); };
            FormClosed += delegate { if (operation != null) operation.Cancel(); };
            scenario.SelectedIndexChanged += delegate { manualOverrides.Clear(); refreshPlan(); };
            priority.SelectedIndexChanged += delegate { refreshPlan(); };
            budget.SelectedIndexChanged += delegate { refreshPlan(); };
            task.TextChanged += delegate { enable(); };
            scenario.SelectedIndex = priority.SelectedIndex = 0;
            budget.SelectedIndex = 1;

            bool autoCatalogStarted = false;
            bool autoPrimaryProbed = false;
            Action loadAnonymousCatalog = delegate
            {
                if (provider != DispatchProvider.Horde || autoCatalogStarted || operation != null ||
                    !panel.IsHandleCreated || !panel.Visible) return;
                autoCatalogStarted = true;
                refreshCatalog();
            };
            Action probePrimarySilently = async delegate
            {
                if (trayIcon == null || provider != DispatchProvider.Primary || autoPrimaryProbed || operation != null ||
                    !panel.IsHandleCreated || !panel.Visible || !connections.HasModel ||
                    modelPoolStore.LoadedFromFile || modelPoolStore.All().Length > 1) return;
                autoPrimaryProbed = true;
                try
                {
                    using (var cts = new CancellationTokenSource(8000))
                    {
                        string[] ids = await online.ListModels(connections, cts.Token);
                        if (!IsDisposed && !Disposing && modelPoolStore.ApplyDiscoveredDefaults(connections, ids))
                            refreshPlan();
                    }
                }
                catch (Exception) { }
            };
            refreshDispatchConnections = delegate
            {
                autoPrimaryProbed = false;
                refreshPlan();
                probePrimarySilently();
            };
            providerPicker.SelectedIndexChanged += delegate
            {
                provider = (DispatchProvider)providerPicker.SelectedIndex;
                manualOverrides.Clear();
                key = "";
                path = null;
                if (provider == DispatchProvider.ModelScope || provider == DispatchProvider.OpenRouter)
                {
                    path = Path.Combine(diary.DataFolder, provider == DispatchProvider.ModelScope ? "dispatch-modelscope.dat" : "dispatch-key.dat");
                    try { key = Connections.Load(path).ModelKey ?? ""; }
                    catch (Exception error)
                    {
                        if (!(error is IOException || error is UnauthorizedAccessException || error is ArgumentException ||
                              error is InvalidOperationException || error is System.Security.Cryptography.CryptographicException)) throw;
                    }
                }
                autoCatalogStarted = false;
                catalog = FreeDispatch.Presets(provider);
                cloudNotice.Text = provider == DispatchProvider.Primary
                    ? "各岗位按模型池配置分别调用对应接口（支持跨厂商混搭），凭证经 DPAPI 加密保存。"
                    : provider == DispatchProvider.ModelScope
                        ? "提交会将任务和必要摘录发送给魔搭多模型接口。"
                        : provider == DispatchProvider.Horde
                            ? "提交会将任务和必要摘录发送给 AI Horde 社区多模型算力。"
                            : "提交会将任务和必要摘录发送给 OpenRouter 免费多模型接口。";
                refreshPlan();
                loadAnonymousCatalog();
                probePrimarySilently();
            };
            panel.VisibleChanged += delegate { loadAnonymousCatalog(); probePrimarySilently(); };
            modelPoolStore.EnsureSeededFromPrimary(connections);
            providerPicker.SelectedIndex = (connections.HasModel || modelPoolStore.All().Length > 0) ? 0 : 3;

            sendToDispatch = delegate(string promptText)
            {
                modeTabs.SelectedTab = liveModeTab;
                if ((connections.HasModel || modelPoolStore.All().Length > 0) && provider != DispatchProvider.Primary)
                    providerPicker.SelectedIndex = 0;
                task.Text = promptText;
                task.Focus();
                task.SelectionStart = task.TextLength;
                enable();
            };
            return panel;
        }

        private static ComboBox DispatchOption(TableLayoutPanel layout, int row, string label, object[] choices)
        {
            layout.Controls.Add(Palette.Label(label, 10, true), 0, row);
            var picker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
                AccessibleName = label, Margin = new Padding(0, 0, 0, 5) };
            picker.Items.AddRange(choices);
            layout.Controls.Add(picker, 0, row + 1);
            return picker;
        }

        private static string Usage(int? count)
        {
            return count.HasValue ? count.Value.ToString("N0") : "未返回";
        }

        private static string WindowsLines(string value)
        {
            return value.Replace("\r\n", "\n").Replace("\n", "\r\n");
        }
    }

    internal sealed class PoolModelDialog : Form
    {
        public PoolModel Result { get; private set; }

        public PoolModelDialog(PoolModel editing, bool hasPrimary)
        {
            Text = editing == null ? "添加协作模型" : "编辑协作模型";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            ClientSize = new Size(540, 405);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;

            var layout = Palette.Stack(8);
            layout.Padding = new Padding(16);
            for (int i = 0; i < 8; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var presets = Palette.Row();
            presets.WrapContents = true;
            var pDsChat = Palette.Button("DeepSeek Chat", false);
            var pDsR1 = Palette.Button("DeepSeek Reasoner", false);
            var pQwen = Palette.Button("通义千问", false);
            var pKimi = Palette.Button("Kimi", false);
            var pOllama = Palette.Button("本机 Ollama", false);
            foreach (var b in new[] { pDsChat, pDsR1, pQwen, pKimi, pOllama })
            {
                b.Padding = new Padding(6, 2, 6, 2);
                presets.Controls.Add(b);
            }
            layout.Controls.Add(presets, 0, 0);

            var nameBox = AddRow(layout, 1, "显示名称", editing != null ? editing.Name : "", false);
            var modelBox = AddRow(layout, 2, "模型 ID", editing != null ? editing.ModelId : "", false);

            var specRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 3, 0, 4) };
            specRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            specRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var specLbl = Palette.Label("岗位特长", 10, false);
            specLbl.Anchor = AnchorStyles.Left; specLbl.Margin = Padding.Empty;
            var specBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            specBox.Items.AddRange(new object[] { "轻量快响应", "通用表达", "代码专长", "深度推理" });
            int specIdx = editing != null ? specBox.Items.IndexOf(editing.Specialty ?? "") : 1;
            specBox.SelectedIndex = specIdx >= 0 ? specIdx : 1;
            specRow.Controls.Add(specLbl, 0, 0);
            specRow.Controls.Add(specBox, 1, 0);
            layout.Controls.Add(specRow, 0, 3);

            var usePrimary = new CheckBox
            {
                Text = "复用「连接设置」中的 API 地址和 Key（同服务多模型推荐）",
                Checked = editing != null ? editing.UsePrimaryConn : hasPrimary,
                AutoSize = true,
                Margin = new Padding(0, 6, 0, 4)
            };
            layout.Controls.Add(usePrimary, 0, 4);

            var urlBox = AddRow(layout, 5, "独立 API 地址", editing != null ? editing.BaseUrl : "https://api.deepseek.com", false);
            var keyBox = AddRow(layout, 6, "独立 API Key", editing != null ? editing.ApiKey : "", true);

            Action syncPrimary = delegate { urlBox.Enabled = keyBox.Enabled = !usePrimary.Checked; };
            usePrimary.CheckedChanged += delegate { syncPrimary(); };
            syncPrimary();

            pDsChat.Click += delegate { nameBox.Text = "DeepSeek Chat"; modelBox.Text = "deepseek-chat"; specBox.SelectedIndex = 1; urlBox.Text = "https://api.deepseek.com"; };
            pDsR1.Click += delegate { nameBox.Text = "DeepSeek Reasoner"; modelBox.Text = "deepseek-reasoner"; specBox.SelectedIndex = 3; urlBox.Text = "https://api.deepseek.com"; };
            pQwen.Click += delegate { nameBox.Text = "通义千问 Plus"; modelBox.Text = "qwen-plus"; specBox.SelectedIndex = 1; usePrimary.Checked = false; urlBox.Text = "https://dashscope.aliyuncs.com/compatible-mode/v1"; };
            pKimi.Click += delegate { nameBox.Text = "Kimi Moonshot"; modelBox.Text = "moonshot-v1-8k"; specBox.SelectedIndex = 1; usePrimary.Checked = false; urlBox.Text = "https://api.moonshot.cn/v1"; };
            pOllama.Click += delegate { nameBox.Text = "本机 Ollama Qwen"; modelBox.Text = "qwen2.5:7b"; specBox.SelectedIndex = 0; usePrimary.Checked = false; urlBox.Text = "http://localhost:11434/v1"; keyBox.Clear(); };

            var buttons = Palette.Row();
            var save = Palette.Button("保存到模型池", true);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(save);
            buttons.Controls.Add(cancel);
            layout.Controls.Add(buttons, 0, 7);

            Controls.Add(layout);
            Palette.Apply(this);
            CancelButton = cancel;
            AcceptButton = save;

            save.Click += delegate
            {
                string mid = modelBox.Text.Trim();
                string nm = nameBox.Text.Trim();
                if (mid.Length == 0) { MessageBox.Show(this, "请填写模型 ID。", Text); return; }
                if (nm.Length == 0) nm = ModelPoolStore.PrettyName(mid);
                if (!usePrimary.Checked)
                {
                    try { Connections.ChatEndpoint(urlBox.Text.Trim()); }
                    catch (ArgumentException ex) { MessageBox.Show(this, ex.Message, Text); return; }
                    if (!Connections.IsLocalEndpoint(urlBox.Text.Trim()) && String.IsNullOrWhiteSpace(keyBox.Text))
                    {
                        MessageBox.Show(this, "远程服务请填写独立 API Key，或勾选复用主连接。", Text);
                        return;
                    }
                }
                Result = new PoolModel
                {
                    Id = editing != null ? editing.Id : ("pool-" + Guid.NewGuid().ToString("N").Substring(0, 8)),
                    Name = nm,
                    ModelId = mid,
                    Specialty = (string)specBox.SelectedItem,
                    MaxOutput = 4096,
                    UsePrimaryConn = usePrimary.Checked,
                    BaseUrl = usePrimary.Checked ? "" : urlBox.Text.Trim(),
                    ApiKey = usePrimary.Checked ? "" : keyBox.Text.Trim()
                };
                DialogResult = DialogResult.OK;
                Close();
            };
        }

        private static TextBox AddRow(TableLayoutPanel parent, int row, string label, string value, bool secret)
        {
            var line = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 3, 0, 4) };
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var title = Palette.Label(label, 10, false);
            title.Anchor = AnchorStyles.Left; title.Margin = Padding.Empty;
            var field = new TextBox { Text = value ?? "", Dock = DockStyle.Fill, UseSystemPasswordChar = secret, MaxLength = 512 };
            line.Controls.Add(title, 0, 0);
            line.Controls.Add(field, 1, 0);
            parent.Controls.Add(line, 0, row);
            return field;
        }
    }

    internal sealed class DiscoverModelsDialog : Form
    {
        public string[] SelectedModelIds { get; private set; }

        public DiscoverModelsDialog(string[] modelIds, HashSet<string> existing)
        {
            Text = "选择要加入协作池的模型";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(500, 410);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;

            var layout = Palette.Stack(3);
            layout.Padding = new Padding(16);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(Palette.Label("从当前接口探测到 " + modelIds.Length + " 个模型，勾选 2~4 个不同定位的模型即可自动分工：", 9, false), 0, 0);

            var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, BorderStyle = BorderStyle.FixedSingle };
            foreach (string id in modelIds)
            {
                int idx = list.Items.Add(id + "  [" + ModelPoolStore.InferSpecialty(id) + "]");
                if (existing.Contains(id)) list.SetItemChecked(idx, true);
            }
            layout.Controls.Add(list, 0, 1);

            var actions = Palette.Row();
            var ok = Palette.Button("加入多模型池", true);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            actions.Controls.Add(ok);
            actions.Controls.Add(cancel);
            layout.Controls.Add(actions, 0, 2);
            Controls.Add(layout);
            Palette.Apply(this);
            CancelButton = cancel;
            ok.Click += delegate
            {
                var chosen = new List<string>();
                for (int i = 0; i < list.Items.Count; i++)
                    if (list.GetItemChecked(i)) chosen.Add(modelIds[i]);
                SelectedModelIds = chosen.ToArray();
                DialogResult = DialogResult.OK;
                Close();
            };
        }
    }

    internal sealed class RoleAssignDialog : Form
    {
        public Dictionary<int, string> ResultOverrides { get; private set; }

        public RoleAssignDialog(FreeStep[] steps, FreeModel[] catalog, Dictionary<int, string> currentOverrides)
        {
            Text = "按岗位手动指定模型";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            ClientSize = new Size(520, 140 + steps.Length * 44);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;

            var layout = Palette.Stack(steps.Length + 2);
            layout.Padding = new Padding(16);
            for (int i = 0; i < steps.Length + 2; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(Palette.Label("为每个岗位指定固定模型，或选「看山自动分配」按特长与偏好自动调度：", 9, false), 0, 0);

            var pickers = new ComboBox[steps.Length];
            for (int i = 0; i < steps.Length; i++)
            {
                var row = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 4, 0, 4) };
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                var lbl = Palette.Label(steps[i].Job.Role, 10, true);
                lbl.Anchor = AnchorStyles.Left; lbl.Margin = Padding.Empty;
                var cb = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
                cb.Items.Add("看山自动分配");
                foreach (var m in catalog) cb.Items.Add(m);
                string curId;
                int sel = 0;
                if (currentOverrides.TryGetValue(i, out curId))
                {
                    int found = Array.FindIndex(catalog, m => String.Equals(m.Id, curId, StringComparison.OrdinalIgnoreCase));
                    if (found >= 0) sel = found + 1;
                }
                cb.SelectedIndex = sel;
                pickers[i] = cb;
                row.Controls.Add(lbl, 0, 0);
                row.Controls.Add(cb, 1, 0);
                layout.Controls.Add(row, 0, i + 1);
            }

            var actions = Palette.Row();
            var ok = Palette.Button("应用分工", true);
            var reset = Palette.Button("全部恢复自动", false);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            actions.Controls.Add(ok);
            actions.Controls.Add(reset);
            actions.Controls.Add(cancel);
            layout.Controls.Add(actions, 0, steps.Length + 1);

            Controls.Add(layout);
            Palette.Apply(this);
            CancelButton = cancel;
            reset.Click += delegate { foreach (var cb in pickers) cb.SelectedIndex = 0; };
            ok.Click += delegate
            {
                ResultOverrides = new Dictionary<int, string>();
                for (int i = 0; i < pickers.Length; i++)
                {
                    var chosen = pickers[i].SelectedItem as FreeModel;
                    if (chosen != null) ResultOverrides[i] = chosen.Id;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
        }
    }

    internal sealed class FreeKeyDialog : Form
    {
        internal const string ModelScopeAccountPage = "https://www.modelscope.cn/my/accountsettings";
        internal const string ModelScopeEmailPage = "https://modelscope.cn/my/settings/account";
        public string Key { get; private set; }

        internal static void OpenProviderPage(Form owner, string address)
        {
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { MessageBox.Show(owner, "打开浏览器失败。", owner.Text); }
        }

        public FreeKeyDialog(DispatchProvider provider, string key, string path)
        {
            bool scope = provider == DispatchProvider.ModelScope;
            Text = scope ? "魔搭访问令牌" : "OpenRouter 免费模型";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            ClientSize = new Size(470, 204);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;
            var layout = Palette.Stack(scope ? 5 : 4);
            layout.Padding = new Padding(15);
            for (int i = 0; i < layout.RowCount; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var hint = Palette.Label(scope
                ? "填入魔搭个人中心的访问令牌（SDK Token）。云端推理可能需要绑定阿里云账号并完成认证。"
                : "填入 OpenRouter API Key。凭证由 Windows 加密保存，留空保存可移除。", 10, false);
            hint.MaximumSize = new Size(430, 0);
            layout.Controls.Add(hint, 0, 0);
            var input = new TextBox { Text = key, Dock = DockStyle.Fill, UseSystemPasswordChar = true,
                AccessibleName = scope ? "魔搭访问令牌输入" : "OpenRouter API Key", MaxLength = 256, Margin = new Padding(0, 0, 0, 8) };
            layout.Controls.Add(input, 0, 1);
            var link = new LinkLabel { Text = scope ? "去魔搭个人中心获取令牌" : "去 OpenRouter 创建 Key", LinkColor = Palette.Moss, AutoSize = true,
                Margin = new Padding(0, 0, 0, 10) };
            link.LinkClicked += delegate
            {
                OpenProviderPage(this, scope ? "https://modelscope.cn/my/myaccesstoken" : "https://openrouter.ai/settings/keys");
            };
            layout.Controls.Add(link, 0, 2);
            if (scope)
            {
                var account = new LinkLabel { Text = "检查阿里云绑定与实名认证", LinkColor = Palette.Moss, AutoSize = true,
                    Margin = new Padding(0, 0, 0, 8) };
                account.LinkClicked += delegate { OpenProviderPage(this, ModelScopeAccountPage); };
                layout.Controls.Add(account, 0, 3);
            }
            var buttons = Palette.Row();
            var save = Palette.Button("保存", true);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(save);
            buttons.Controls.Add(cancel);
            layout.Controls.Add(buttons, 0, layout.RowCount - 1);
            Controls.Add(layout);
            Palette.Apply(this);
            AcceptButton = save;
            CancelButton = cancel;
            save.Click += delegate
            {
                string value = input.Text.Trim();
                if (value.Any(Char.IsWhiteSpace)) { MessageBox.Show(this, "请填写单行 API Key。", Text); return; }
                try { new Connections { ModelKey = value }.Save(path); }
                catch (Exception error)
                {
                    if (!(error is IOException || error is UnauthorizedAccessException ||
                          error is System.Security.Cryptography.CryptographicException)) throw;
                    MessageBox.Show(this, "无法加密保存 API Key。", Text);
                    return;
                }
                Key = value;
                DialogResult = DialogResult.OK;
                Close();
            };
        }
    }
}
