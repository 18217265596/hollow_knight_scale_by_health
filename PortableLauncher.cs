using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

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
        status = new Label { Text = "支持游戏版本 1.5.78.11833（Windows）", Location = new Point(32, 226),
            Size = new Size(597, 48), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        progress = new ProgressBar { Style = ProgressBarStyle.Marquee, Location = new Point(219, 185),
            Size = new Size(408, 12), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right, Visible = false };
        choose.Click += ChooseFolder;
        play.Click += PrepareAndLaunch;
        FormClosing += (_, e) => { if (UseWaitCursor) e.Cancel = true; };
        gameFolder.TextChanged += (_, __) => UpdatePlayLabel();
        Controls.AddRange(new Control[] { title, description, gameFolder, choose, play, status, progress });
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
        play.Enabled = choose.Enabled = gameFolder.Enabled = false;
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
            choose.Enabled = gameFolder.Enabled = true;
            UpdatePlayLabel();
        }
    }
}
