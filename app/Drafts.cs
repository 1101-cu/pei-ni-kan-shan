using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Kanshan
{
    public sealed class DraftChange
    {
        public DateTime At { get; set; }
        public string Before { get; set; }
        public string After { get; set; }
        public string Subject { get; set; }

        public override string ToString()
        {
            return At.ToString("M/d HH:mm") + " · " + Subject;
        }
    }

    public sealed class DraftData
    {
        public string Text { get; set; }
        public List<DraftChange> Changes { get; set; }
    }

    internal sealed class DraftWorkspace
    {
        private readonly string path;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private DraftData data = new DraftData { Text = "", Changes = new List<DraftChange>() };
        public string ReadError { get; private set; }
        public string Text { get { return data.Text ?? ""; } }
        public DraftChange[] Changes { get { return data.Changes.ToArray(); } }

        public DraftWorkspace(string folder)
        {
            path = Path.Combine(folder, "draft.json");
            if (!File.Exists(path)) return;
            try
            {
                data = json.Deserialize<DraftData>(File.ReadAllText(path)) ?? data;
                data.Changes = (data.Changes ?? new List<DraftChange>()).Where(change =>
                    change != null && change.Before != null && change.After != null).Take(8).ToList();
            }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException ||
                      e is ArgumentException || e is InvalidOperationException)) throw;
                ReadError = "草稿文件无法读取，原文件已保留。";
            }
        }

        public void Save(string text, DraftChange change)
        {
            if (ReadError != null) throw new IOException(ReadError);
            if (change == null && text == Text) return;
            var changes = Changes.ToList();
            if (change != null) changes.Insert(0, change);
            var next = new DraftData { Text = text, Changes = changes.Take(8).ToList() };
            LocalData.Write(path, json.Serialize(next));
            data = next;
        }
    }

    internal sealed class DraftComparison : Form
    {
        private readonly RichTextBox before, after;
        public string RestoredText { get; private set; }

        public DraftComparison(DraftChange[] changes)
        {
            Text = "改写对照";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(900, 540);
            MinimumSize = new Size(610, 370);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Paper;
            Font = Palette.NavFont;
            var layout = Palette.Stack(4);
            layout.Padding = new Padding(18);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(Palette.Label("这一处改写改变了什么？", 18, true), 0, 0);
            var versions = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 440, AccessibleName = "改写版本" };
            versions.Items.AddRange(changes.Cast<object>().ToArray());
            layout.Controls.Add(versions, 0, 1);
            var columns = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            before = AddColumn(columns, 0, "应用前");
            after = AddColumn(columns, 1, "应用后");
            layout.Controls.Add(columns, 0, 2);
            var actions = Palette.Row();
            var original = Palette.Button("恢复左侧", false);
            var revised = Palette.Button("恢复右侧", false);
            original.Click += delegate { Restore(((DraftChange)versions.SelectedItem).Before); };
            revised.Click += delegate { Restore(((DraftChange)versions.SelectedItem).After); };
            original.Enabled = revised.Enabled = versions.Items.Count > 0;
            actions.Controls.Add(original);
            actions.Controls.Add(revised);
            layout.Controls.Add(actions, 0, 3);
            Controls.Add(layout);
            Palette.Apply(this);
            versions.SelectedIndexChanged += delegate { Display((DraftChange)versions.SelectedItem); };
            if (versions.Items.Count > 0) versions.SelectedIndex = 0;
        }

        private void Restore(string content)
        {
            if (MessageBox.Show(this, "将这个版本恢复到围读草稿？当前草稿也会保留到版本记录。", "恢复草稿",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            RestoredText = content;
            DialogResult = DialogResult.OK;
            Close();
        }

        private static RichTextBox AddColumn(TableLayoutPanel columns, int index, string title)
        {
            var section = Palette.Stack(2);
            section.Margin = index == 0 ? new Padding(0, 0, 8, 0) : new Padding(8, 0, 0, 0);
            section.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            section.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            section.Controls.Add(Palette.Label(title, 13, true), 0, 0);
            var view = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None,
                BackColor = Palette.White, ForeColor = Palette.Ink, AccessibleName = title + "的草稿",
                Font = new Font("Microsoft YaHei UI", 11) };
            section.Controls.Add(view, 0, 1);
            columns.Controls.Add(section, index, 0);
            return view;
        }

        private void Display(DraftChange change)
        {
            if (change == null) return;
            before.Text = change.Before;
            after.Text = change.After;
            string left = before.Text, right = after.Text;
            int start = 0;
            while (start < left.Length && start < right.Length && left[start] == right[start]) start++;
            int suffix = 0;
            while (suffix < left.Length - start && suffix < right.Length - start &&
                left[left.Length - 1 - suffix] == right[right.Length - 1 - suffix]) suffix++;
            Highlight(before, start, left.Length - start - suffix, Color.FromArgb(250, 223, 210));
            Highlight(after, start, right.Length - start - suffix, Color.FromArgb(214, 239, 221));
        }

        private static void Highlight(RichTextBox view, int start, int length, Color color)
        {
            view.Select(start, length);
            view.SelectionBackColor = color;
            view.Select(start, 0);
            view.ScrollToCaret();
        }
    }
}
