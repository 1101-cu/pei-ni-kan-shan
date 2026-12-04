using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Kanshan
{
    internal sealed class ConnectionDialog : Form
    {
        private readonly TextBox endpoint, model, key, zhihu;
        private readonly CheckBox thoughts;
        private readonly Label testStatus;
        private readonly Button testButton, saveButton, presetButton;
        private readonly Connections previous;
        private readonly string path;
        private readonly OnlineServices online = new OnlineServices();
        private CancellationTokenSource testing;
        public Connections Result { get; private set; }

        public ConnectionDialog(Connections current, string path)
        {
            previous = current;
            this.path = path;
            Text = "连接设置";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Microsoft YaHei UI", 10);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(610, 470);
            BackColor = Palette.Paper;

            var root = Palette.Stack(10);
            root.Padding = new Padding(19, 13, 19, 13);
            for (int i = 0; i < 9; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(Palette.Label("模型与知乎", 18, true), 0, 0);

            presetButton = Palette.Button("使用 DeepSeek 默认配置", false);
            var localPreset = Palette.Button("本机 Ollama 示例", false);
            var presetRow = Palette.Row();
            presetRow.Controls.Add(presetButton);
            presetRow.Controls.Add(localPreset);
            root.Controls.Add(presetRow, 0, 1);

            endpoint = AddField(root, 2, "模型 API 地址", current.BaseUrl, false);
            model = AddField(root, 3, "模型名称", current.Model, false);
            key = AddField(root, 4, "模型 API Key", current.ModelKey, true);
            zhihu = AddField(root, 5, "知乎 Access Secret", current.ZhihuSecret, true);

            thoughts = new CheckBox { Text = "桌宠在电脑空闲时自动写内心日记", Checked = current.IdleThoughts,
                AutoSize = true, Margin = new Padding(0, 10, 0, 6) };
            root.Controls.Add(thoughts, 0, 6);

            testStatus = Palette.Label("", 9, false);
            testStatus.MaximumSize = new Size(565, 0);
            root.Controls.Add(testStatus, 0, 7);

            var note = Palette.Label("模型接收围读草稿或聊天内容；支持 HTTPS 或本机 http://localhost 地址（本机可留空 Key）。凭证由 Windows DPAPI 加密保存。", 9, false);
            note.MaximumSize = new Size(565, 0);
            root.Controls.Add(note, 0, 8);

            var buttons = Palette.Row();
            buttons.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            saveButton = Palette.Button("保存", true);
            testButton = Palette.Button("测试模型连接", false);
            var cancel = Palette.Button("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(saveButton);
            buttons.Controls.Add(testButton);
            buttons.Controls.Add(cancel);
            root.Controls.Add(buttons, 0, 9);

            Controls.Add(root);
            Palette.Apply(this);
            CancelButton = cancel;
            AcceptButton = saveButton;
            saveButton.Click += delegate { Save(); };
            testButton.Click += async delegate { await RunTest(); };
            presetButton.Click += delegate
            {
                if (!endpoint.Text.Trim().StartsWith(Connections.DeepSeekUrl + "/", StringComparison.OrdinalIgnoreCase) &&
                    !endpoint.Text.Trim().Equals(Connections.DeepSeekUrl, StringComparison.OrdinalIgnoreCase)) key.Clear();
                endpoint.Text = Connections.DeepSeekUrl;
                model.Text = Connections.DeepSeekModel;
            };
            localPreset.Click += delegate
            {
                endpoint.Text = "http://localhost:11434/v1";
                model.Text = "qwen2.5:7b";
                key.Clear();
                testStatus.ForeColor = Palette.Muted;
                testStatus.Text = "已填入本机 Ollama 地址，请将模型名称改成你本机已拉取的模型。";
            };
            FormClosed += delegate
            {
                if (testing != null)
                {
                    testing.Cancel();
                    testing.Dispose();
                    testing = null;
                }
            };
        }

        private static TextBox AddField(TableLayoutPanel parent, int row, string label, string value, bool secret)
        {
            var line = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 3, 0, 4) };
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var title = Palette.Label(label, 10, false);
            title.Anchor = AnchorStyles.Left;
            title.Margin = Padding.Empty;
            var field = new TextBox { Text = value ?? "", AccessibleName = label, Dock = DockStyle.Fill,
                UseSystemPasswordChar = secret, MaxLength = secret ? 1024 : 512 };
            line.Controls.Add(title, 0, 0);
            line.Controls.Add(field, 1, 0);
            parent.Controls.Add(line, 0, row);
            return field;
        }

        private Connections CollectAndValidate(bool allowSameKeyOnHostChange)
        {
            var result = new Connections
            {
                BaseUrl = endpoint.Text.Trim(),
                Model = model.Text.Trim(),
                ModelKey = key.Text.Trim(),
                ZhihuSecret = zhihu.Text.Trim(),
                IdleThoughts = thoughts.Checked
            };
            Uri target = Connections.ChatEndpoint(result.BaseUrl);
            if (result.Model.Length == 0) throw new ArgumentException("请填写模型名称。");
            Uri oldTarget;
            if (!allowSameKeyOnHostChange && previous.HasModel && !String.IsNullOrWhiteSpace(previous.ModelKey) &&
                previous.ModelKey == result.ModelKey &&
                Uri.TryCreate(previous.BaseUrl, UriKind.Absolute, out oldTarget) &&
                (target.Host != oldTarget.Host || target.Port != oldTarget.Port))
                throw new ArgumentException("你更改了模型服务地址。请输入新服务的 API Key，或清空原 Key。");
            if (result.ModelKey.IndexOfAny(new[] { '\r', '\n' }) >= 0 || result.ZhihuSecret.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                throw new ArgumentException("凭证必须为单行。");
            return result;
        }

        private async System.Threading.Tasks.Task RunTest()
        {
            if (testing != null) return;
            Connections candidate;
            try { candidate = CollectAndValidate(true); }
            catch (ArgumentException ex)
            {
                testStatus.ForeColor = Palette.Cinnabar;
                testStatus.Text = ex.Message;
                return;
            }
            if (!candidate.HasModel)
            {
                testStatus.ForeColor = Palette.Cinnabar;
                testStatus.Text = "请先填写模型 API Key（或使用本机 http://localhost 地址）。";
                return;
            }
            testing = new CancellationTokenSource();
            testButton.Enabled = saveButton.Enabled = presetButton.Enabled = false;
            testStatus.ForeColor = Palette.Muted;
            testStatus.Text = "正在测试模型连接…";
            try
            {
                string ok = await online.TestConnection(candidate, testing.Token);
                if (IsDisposed || Disposing) return;
                testStatus.ForeColor = Palette.Moss;
                testStatus.Text = ok;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing) return;
                testStatus.ForeColor = Palette.Cinnabar;
                testStatus.Text = MainWindow.ConnectionError(ex);
            }
            finally
            {
                if (testing != null) { testing.Dispose(); testing = null; }
                if (!IsDisposed && !Disposing) testButton.Enabled = saveButton.Enabled = presetButton.Enabled = true;
            }
        }

        private void Save()
        {
            try
            {
                var result = CollectAndValidate(false);
                result.Save(path);
                Result = result;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                if (!(ex is System.IO.IOException || ex is UnauthorizedAccessException ||
                    ex is System.Security.Cryptography.CryptographicException)) throw;
                MessageBox.Show(this, "无法加密保存设置，请检查当前 Windows 用户的数据目录。", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
