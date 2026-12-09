using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using GodhomeMaskScale;

internal static class PortableLauncher
{
    [STAThread]
    private static int Main(string[] arguments)
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbeddedLibrary;
        if (arguments.Length == 5 && arguments[0] == "--prepare")
            return PrepareCommand(arguments);

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var install = new GodhomeInstallation(AppDomain.CurrentDomain.BaseDirectory, null);
        Application.Run(new LauncherWindow(install));
        return 0;
    }

    private static int PrepareCommand(string[] arguments)
    {
        try
        {
            var install = new GodhomeInstallation(arguments[2], arguments[3]);
            var executable = install.Prepare(arguments[1], null);
            File.WriteAllText(arguments[4], executable);
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(arguments[4], error.ToString());
            return 1;
        }
    }

    private static Assembly ResolveEmbeddedLibrary(object sender, ResolveEventArgs args)
    {
        if (new AssemblyName(args.Name).Name != "Mono.Cecil") return null;
        return Assembly.Load(ReadResource("Mono.Cecil.dll"));
    }

    internal static byte[] ReadResource(string name)
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            if (stream == null) throw new InvalidOperationException("启动器缺少组件 " + name);
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                return buffer.ToArray();
            }
        }
    }

    internal static Stream OpenResource(string name)
    {
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
    }
}

internal sealed class LauncherWindow : Form
{
    private readonly GodhomeInstallation installation;
    private readonly TextBox gameFolder;
    private readonly Button choose;
    private readonly Button play;
    private readonly Label status;
    private readonly ProgressBar progress;
    private readonly Button multipliers;

    internal LauncherWindow(GodhomeInstallation installation)
    {
        this.installation = installation;
        Text = "空洞骑士 · 神居血量倍率";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(660, 285);
        MinimumSize = new Size(610, 312);
        MaximizeBox = false;
        Font = new Font("Microsoft YaHei UI", 10f);
        BackColor = Color.FromArgb(25, 28, 38);
        ForeColor = Color.FromArgb(232, 234, 243);

        var title = new Label { Text = "神居血量倍率", Font = new Font(Font.FontFamily, 23f, FontStyle.Bold),
            AutoSize = true, Location = new Point(28, 20) };
        var description = new Label { Text = "选择包含 hollow_knight.exe 的文件夹。进度保存在启动器旁的 Saves。",
            ForeColor = Color.FromArgb(178, 187, 209), AutoSize = true, Location = new Point(31, 78) };
        gameFolder = new TextBox { Text = installation.SavedGameFolder, Location = new Point(32, 119), Width = 470,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        choose = new Button { Text = "选择目录…", Location = new Point(515, 117), Size = new Size(113, 30),
            Anchor = AnchorStyles.Top | AnchorStyles.Right, BackColor = Color.FromArgb(56, 62, 81), FlatStyle = FlatStyle.Flat };
        play = new Button { Text = "安装并启动神居", Location = new Point(32, 170), Size = new Size(168, 43),
            BackColor = Color.FromArgb(229, 194, 123), ForeColor = Color.FromArgb(36, 29, 26), FlatStyle = FlatStyle.Flat };
        multipliers = new Button { Text = "倍率设置…", Location = new Point(216, 170), Size = new Size(138, 43),
            BackColor = Color.FromArgb(56, 62, 81), FlatStyle = FlatStyle.Flat };
        status = new Label { Text = "支持游戏版本 1.5.78.11833（Windows）", Location = new Point(32, 226),
            Size = new Size(597, 48), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        progress = new ProgressBar { Style = ProgressBarStyle.Marquee, Location = new Point(373, 185),
            Size = new Size(254, 12), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right, Visible = false };
        choose.Click += ChooseFolder;
        play.Click += PrepareAndLaunch;
        multipliers.Click += (_, __) =>
        {
            try { using (var editor = new MultiplierEditor(installation.MultiplierFile)) editor.ShowDialog(this); }
            catch (Exception error) { MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        FormClosing += (_, e) => { if (UseWaitCursor) e.Cancel = true; };
        gameFolder.TextChanged += (_, __) => UpdatePlayLabel();
        Controls.AddRange(new Control[] { title, description, gameFolder, choose, play, multipliers, status, progress });
        AcceptButton = play;
        UpdatePlayLabel();
    }

    private void UpdatePlayLabel()
    {
        play.Text = installation.HasPreparedFolder(gameFolder.Text) ? "启动神居" : "安装并启动神居";
        play.Enabled = !string.IsNullOrWhiteSpace(gameFolder.Text);
    }

    private void ChooseFolder(object sender, EventArgs e)
    {
        using (var dialog = new FolderBrowserDialog { Description = "选择包含 hollow_knight.exe 的空洞骑士游戏目录", ShowNewFolderButton = false })
        {
            if (Directory.Exists(gameFolder.Text)) dialog.SelectedPath = gameFolder.Text;
            if (dialog.ShowDialog(this) == DialogResult.OK) gameFolder.Text = dialog.SelectedPath;
        }
    }

    private async void PrepareAndLaunch(object sender, EventArgs e)
    {
        play.Enabled = choose.Enabled = gameFolder.Enabled = multipliers.Enabled = false;
        progress.Visible = true;
        UseWaitCursor = true;
        var selection = gameFolder.Text;
        var activity = new Progress<string>(message => status.Text = message);
        try
        {
            await Task.Run(() => installation.Launch(selection, activity));
            status.Text = "神居已启动。可在关闭游戏后再次从这里进入。";
        }
        catch (Exception error)
        {
            status.Text = error.Message;
            MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            progress.Visible = false;
            UseWaitCursor = false;
            choose.Enabled = gameFolder.Enabled = multipliers.Enabled = true;
            UpdatePlayLabel();
        }
    }
}

internal sealed class MultiplierEditor : Form
{
    private static readonly string[] Labels = { "体型与战斗", "移动与冲刺", "跳跃高度" };
    private readonly DataGridView grid;
    private readonly string path;

    internal MultiplierEditor(string path)
    {
        this.path = path;
        Text = "神居倍率设置";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(600, 463);
        MinimumSize = new Size(535, 500);
        Font = new Font("Microsoft YaHei UI", 10f);
        var help = new Label { Text = "输入整数百分比，100 为原版。保存后下次进入神居时生效。", AutoSize = true, Location = new Point(24, 23) };
        grid = new DataGridView
        {
            Location = new Point(24, 63), Size = new Size(552, 327),
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White, SelectionMode = DataGridViewSelectionMode.CellSelect
        };
        grid.RowTemplate.Height = 30;
        grid.Columns.Add("Masks", "当前白血");
        grid.Columns[0].ReadOnly = true;
        grid.Columns[0].DefaultCellStyle.BackColor = Color.FromArgb(235, 238, 246);
        foreach (var label in Labels) grid.Columns.Add(label, label + " (%)");
        Fill(MultiplierProfile.Load(path));
        var restore = new Button { Text = "恢复默认", Location = new Point(24, 411), Width = 106, Height = 34, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
        restore.Click += (_, __) => Fill(new MultiplierProfile());
        var save = new Button { Text = "保存", Location = new Point(386, 411), Width = 90, Height = 34, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
        save.Click += Save;
        var cancel = new Button { Text = "取消", Location = new Point(486, 411), Width = 90, Height = 34, Anchor = AnchorStyles.Bottom | AnchorStyles.Right, DialogResult = DialogResult.Cancel };
        Controls.AddRange(new Control[] { help, grid, restore, save, cancel });
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void Fill(MultiplierProfile profile)
    {
        grid.Rows.Clear();
        for (int idx = 0; idx < MultiplierProfile.Tiers; idx++)
            grid.Rows.Add(idx == 8 ? "9+" : (idx + 1).ToString(), profile.Combat[idx], profile.Movement[idx], profile.JumpHeight[idx]);
    }

    private void Save(object sender, EventArgs e)
    {
        grid.EndEdit();
        var profile = new MultiplierProfile();
        for (int tier = 0; tier < MultiplierProfile.Tiers; tier++)
        {
            for (int category = 0; category < Labels.Length; category++)
            {
                var cell = grid.Rows[tier].Cells[category + 1];
                int value;
                if (!int.TryParse(Convert.ToString(cell.Value), out value) || !MultiplierProfile.Valid(category, value))
                {
                    grid.CurrentCell = cell;
                    MessageBox.Show(this, Labels[category] + "应输入 1 到 " + MultiplierProfile.Maxima[category] + " 之间的整数。", Text);
                    return;
                }
                profile.Row(category)[tier] = value;
            }
        }
        try { profile.Save(path); DialogResult = DialogResult.OK; }
        catch (Exception error) { MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
