using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Mono.Cecil;
using Mono.Cecil.Cil;
using GodhomeMaskScale;

internal sealed class GodhomeInstallation
{
    private const string GameVersion = "1.5.78.11833";
    private const string UnityVersion = "2020.2.2.426360";
    private const string LauncherVersion = "1.1.0";
    private const string Exe = "hollow_knight.exe";
    private const string Managed = @"hollow_knight_Data\Managed";
    private const string ApiUrl = "https://github.com/hk-modding/api/releases/download/1.5.78.11833-77/moddingapi.v77.windows.zip";
    private const string ApiDigest = "bc9f0db3d0916b05cd5a2420bb602fb1b239ce3ff6c289fd84bffb682fb8f1d6";
    private readonly string data;
    private readonly string cache;
    private readonly string settings;
    private string savedGame;
    private string activeCopy;

    internal GodhomeInstallation(string data, string cache)
    {
        this.data = Path.GetFullPath(data);
        string localTemp = @"D:\BaiduSyncdisk\Codex\temp";
        bool useLocalTemp = this.data.StartsWith(@"D:\BaiduSyncdisk\codex_long\Tools\", StringComparison.OrdinalIgnoreCase) && Directory.Exists(localTemp);
        this.cache = Path.GetFullPath(cache ?? Path.Combine(useLocalTemp ? localTemp : Path.GetTempPath(), "GodhomeMaskScale"));
        settings = Path.Combine(this.data, "GameFolder.txt");
        if (File.Exists(settings))
        {
            var lines = File.ReadAllLines(settings);
            if (lines.Length == 2)
            {
                savedGame = lines[0];
                Guid id;
                if (Guid.TryParseExact(lines[1], "N", out id)) activeCopy = lines[1];
            }
        }
    }

    internal string SavedGameFolder { get { return savedGame ?? ""; } }
    internal string MultiplierFile { get { return Path.Combine(data, "Saves", MultiplierProfile.FileName); } }

    internal bool HasPreparedFolder(string folder)
    {
        return activeCopy != null && string.Equals(SavedGameFolder, folder.Trim().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) &&
            File.Exists(Path.Combine(cache, activeCopy, Exe));
    }

    internal string Prepare(string selection, IProgress<string> progress)
    {
        return WithExclusiveAccess(() => PrepareCopy(selection, progress));
    }

    internal void Launch(string selection, IProgress<string> progress)
    {
        WithExclusiveAccess(() =>
        {
            if (Process.GetProcessesByName("hollow_knight").Length != 0)
                throw new InvalidOperationException("请先关闭正在运行的《空洞骑士》，再启动独立神居。" );
            string executable = PrepareCopy(selection, progress);
            var logs = Path.Combine(data, "Logs");
            Directory.CreateDirectory(logs);
            Report(progress, "正在进入神居…");
            Process.Start(new ProcessStartInfo(executable, "-logFile " + Quote(Path.Combine(logs, "Player.log"))) {
                WorkingDirectory = Path.GetDirectoryName(executable), UseShellExecute = false
            });
            return executable;
        });
    }

    private static string WithExclusiveAccess(Func<string> operation)
    {
        using (var mutex = new Mutex(false, @"Local\GodhomeMaskScaleLauncher"))
        {
            bool locked;
            try { locked = mutex.WaitOne(0); }
            catch (AbandonedMutexException) { locked = true; }
            if (!locked) throw new InvalidOperationException("另一个神居启动器正在准备游戏。" );
            try { return operation(); }
            finally { mutex.ReleaseMutex(); }
        }
    }

    private string PrepareCopy(string selection, IProgress<string> progress)
    {
        Report(progress, "正在检查游戏版本…");
        var source = Path.GetFullPath(selection.Trim().Trim('"')).TrimEnd('\\');
        var original = Path.Combine(source, Managed, "Assembly-CSharp.dll");
        var executable = Path.Combine(source, Exe);
        if (!File.Exists(executable) || !File.Exists(original) || !File.Exists(Path.Combine(source, "UnityPlayer.dll")))
            throw new InvalidOperationException("请选择包含 hollow_knight.exe 和 hollow_knight_Data 的游戏安装目录。" );
        if (IsInside(cache, source) || IsInside(source, cache) || IsInside(data, source))
            throw new InvalidOperationException("请将启动器放在原版游戏目录之外，再选择原版游戏的安装目录。" );
        if (FileVersionInfo.GetVersionInfo(executable).ProductVersion != UnityVersion)
            throw new NotSupportedException("本启动器支持 Windows《空洞骑士》 " + GameVersion + "。请选择该版本的安装目录。" );

        var files = new FileInfo(original);
        bool hasApi = ReadGameVersion(original);
        var fingerprint = string.Join("\n", source, data, LauncherVersion, files.Length.ToString(), files.LastWriteTimeUtc.Ticks.ToString());
        if (activeCopy != null)
        {
            string current = Path.Combine(cache, activeCopy);
            string stamp = Path.Combine(current, ".godhome-ready");
            if (File.Exists(stamp) && File.ReadAllText(stamp) == fingerprint &&
                File.Exists(Path.Combine(current, Exe)) && File.Exists(Path.Combine(current, Managed, "Mods", "GodhomeMaskScale", "GodhomeMaskScale.dll")) &&
                HasSaveIsolation(Path.Combine(current, Managed, "Assembly-CSharp.dll"), Path.Combine(data, "Saves")))
                return Path.Combine(current, Exe);
        }

        Directory.CreateDirectory(data);
        Directory.CreateDirectory(cache);
        string apiArchive = !hasApi || !HasApiFiles(Path.Combine(source, Managed)) ? PrepareApi(progress) : null;
        string id = Guid.NewGuid().ToString("N");
        string copy = Path.Combine(cache, id);
        try
        {
            Report(progress, "正在复制本地游戏文件…");
            CopyGame(source, copy);
            string privateManaged = Path.Combine(copy, Managed);
            if (apiArchive != null) InstallApi(privateManaged, apiArchive);
            if (!ReadGameVersion(Path.Combine(privateManaged, "Assembly-CSharp.dll")) || !HasApiFiles(privateManaged))
                throw new InvalidOperationException("Modding API 安装校验失败，游戏未启动。" );

            Report(progress, "正在安装神居 Mod 并隔离存档…");
            string privateAssembly = Path.Combine(privateManaged, "Assembly-CSharp.dll");
            File.SetAttributes(privateAssembly, File.GetAttributes(privateAssembly) & ~FileAttributes.ReadOnly);
            var saves = Path.Combine(data, "Saves");
            Isolate.PatchFile(privateAssembly, saves);
            if (!HasSaveIsolation(privateAssembly, saves)) throw new IOException("独立存档路径的校验未通过，游戏未启动。" );
            var mod = Path.Combine(privateManaged, "Mods", "GodhomeMaskScale");
            Directory.CreateDirectory(mod);
            File.WriteAllBytes(Path.Combine(mod, "GodhomeMaskScale.dll"), PortableLauncher.ReadResource("GodhomeMaskScale.dll"));
            File.WriteAllText(Path.Combine(copy, ".godhome-ready"), fingerprint);
            File.WriteAllLines(settings + ".new", new[] { source, id });
            if (File.Exists(settings)) File.Replace(settings + ".new", settings, null);
            else File.Move(settings + ".new", settings);
        }
        catch
        {
            DiscardFailedCopy(copy);
            throw;
        }
        savedGame = source;
        activeCopy = id;
        return Path.Combine(copy, Exe);
    }

    private void DiscardFailedCopy(string copy)
    {
        var folder = new DirectoryInfo(copy);
        if (!folder.Exists || !string.Equals(folder.Parent.FullName, cache.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ||
            (folder.Attributes & FileAttributes.ReparsePoint) != 0) return;
        try { folder.Delete(true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static bool HasSaveIsolation(string assembly, string saves)
    {
        if (!File.Exists(assembly)) return false;
        using (var module = ModuleDefinition.ReadModule(assembly, new ReaderParameters { InMemory = true }))
        {
            var marker = module.GetType("GodhomeMaskScale.IsolatedBuild");
            if (marker == null || !marker.Fields.Any(f => f.Name == "MultiplierFile" && (string)f.Constant == Path.Combine(saves, MultiplierProfile.FileName)))
                return false;
            var desktop = module.GetType("DesktopPlatform");
            var awake = desktop.Methods.Single(m => m.Name == "Awake");
            var online = desktop.Methods.Single(m => m.Name == "CreateOnlineSubsystem");
            return awake.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == saves) &&
                online.Body.Instructions.Count == 1 && online.Body.Instructions[0].OpCode == OpCodes.Ret;
        }
    }

    private static bool ReadGameVersion(string assembly)
    {
        using (var module = ModuleDefinition.ReadModule(assembly, new ReaderParameters { InMemory = true }))
        {
            if (module.GetType("GodhomeMaskScale.IsolatedBuild") != null)
                throw new InvalidOperationException("选中的文件夹是已安装的神居副本。请选择原版游戏的目录。" );
            var manager = module.GetType("GameManager");
            bool matches = manager != null && manager.Methods.Where(m => m.Name == "SaveGame" && m.HasBody)
                .SelectMany(m => m.Body.Instructions).Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == GameVersion);
            if (!matches) throw new NotSupportedException("游戏程序集版本与 " + GameVersion + " 不匹配。" );
            var api = module.GetType("Modding.ModHooks");
            return api != null && api.Fields.Any(f => f.Name == "_modVersion" && object.Equals(f.Constant, 77));
        }
    }

    private static bool HasApiFiles(string folder)
    {
        return new[] { "MMHOOK_Assembly-CSharp.dll", "MMHOOK_PlayMaker.dll", "Mono.Cecil.dll", "MonoMod.RuntimeDetour.dll", "MonoMod.Utils.dll" }
            .All(file => File.Exists(Path.Combine(folder, file)));
    }

    private string PrepareApi(IProgress<string> progress)
    {
        string archive = Path.Combine(cache, "moddingapi.v77.windows.zip");
        if (!GoodApiArchive(archive))
        {
            using (var bundled = PortableLauncher.OpenResource("moddingapi.v77.windows.zip"))
            {
                if (bundled == null) DownloadApi(archive + ".download", progress);
                else using (var output = File.Create(archive + ".download")) bundled.CopyTo(output);
            }
            if (!GoodApiArchive(archive + ".download")) throw new IOException("官方安装包校验失败，请重新试一次。" );
            if (File.Exists(archive)) File.Replace(archive + ".download", archive, null);
            else File.Move(archive + ".download", archive);
        }
        return archive;
    }

    private static void InstallApi(string managed, string archive)
    {
        using (var zip = ZipFile.OpenRead(archive))
        {
            foreach (var entry in zip.Entries)
            {
                if (entry.FullName != entry.Name || string.IsNullOrEmpty(entry.Name))
                    throw new IOException("官方安装包的目录结构与本版本不符。" );
                string path = Path.Combine(managed, entry.Name);
                if (File.Exists(path))
                {
                    const FileAttributes overwriteRestricted = FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System;
                    File.SetAttributes(path, File.GetAttributes(path) & ~overwriteRestricted);
                }
                entry.ExtractToFile(path, true);
            }
        }
    }

    private static void DownloadApi(string path, IProgress<string> progress)
    {
        Report(progress, "正在下载官方 Modding API v77…");
        string curl = Path.Combine(Environment.SystemDirectory, "curl.exe");
        if (!File.Exists(curl)) throw new IOException("本机缺少系统下载组件。请使用包含 Modding API 的官方仓库发行版。" );
        string command = "--fail --location --silent --show-error --proto =https --proto-redir =https " +
            "--connect-timeout 12 --max-time 60 --output " + Quote(path) + " " + Quote(ApiUrl);
        using (var download = Process.Start(new ProcessStartInfo(curl, command) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
        }))
        {
            string details = download.StandardError.ReadToEnd().Trim();
            download.WaitForExit();
            if (download.ExitCode != 0)
                throw new IOException("下载 Modding API 失败。请使用内含官方 API 的仓库发行版，或检查 GitHub 连接。\n" + details);
        }
    }

    private static bool GoodApiArchive(string file)
    {
        if (!File.Exists(file)) return false;
        using (var stream = File.OpenRead(file))
        using (var sha = SHA256.Create())
            return string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""), ApiDigest, StringComparison.OrdinalIgnoreCase);
    }

    private static void CopyGame(string source, string target)
    {
        string command = Quote(source) + " " + Quote(target) + " /E /XJ /XD Mods /XF steam_appid.txt *.log *.dmp /R:1 /W:1 /NFL /NDL /NP /NJH /NJS";
        using (var copy = Process.Start(new ProcessStartInfo("robocopy.exe", command) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
        }))
        {
            string details = copy.StandardOutput.ReadToEnd();
            copy.WaitForExit();
            if (copy.ExitCode >= 8) throw new IOException("复制游戏文件失败。请检查磁盘空间和读取权限。\n" + details.Trim());
        }
    }

    private static void Report(IProgress<string> progress, string message)
    {
        if (progress != null) progress.Report(message);
    }

    private static bool IsInside(string path, string parent)
    {
        string root = parent.TrimEnd('\\');
        return string.Equals(path.TrimEnd('\\'), root, StringComparison.OrdinalIgnoreCase) || path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase);
    }

    private static string Quote(string path) { return "\"" + path.TrimEnd('\\') + "\""; }
}
