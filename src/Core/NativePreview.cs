using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace SglStudio;

/// <summary>Builds the exported C files against the pinned SGL checkout and runs them in a child process.</summary>
public sealed class NativePreview : IDisposable
{
    readonly Process process;
    readonly string folder;
    readonly object gate = new();
    bool disposed;

    public static string Root()
    {
        foreach (string start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
            for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "native", "CMakeLists.txt"))) return d.FullName;
        throw new FileNotFoundException("未找到 native/CMakeLists.txt，请从完整发行目录启动。");
    }

    static ProcessStartInfo Info(string exe, params string[] args)
    {
        var info = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardInput = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        return info;
    }

    // Serialize builds across CLI and WPF processes without locking a running preview executable.
    static async Task<FileStream> AcquireAsync(string path)
    {
        var wait = Stopwatch.StartNew();
        while (true)
        {
            try { return File.Open(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None); }
            catch (IOException) when (wait.Elapsed < TimeSpan.FromMinutes(4))
            {
                await Task.Delay(150).ConfigureAwait(false);
            }
        }
    }

    static async Task BuildAsync(string root, string generatedDir, string folder, bool profile32)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(root)))[..16];
        var profile = Path.Combine(generatedDir, "hardware.json");
        int depth = 16;
        bool enhanced=false;
        if (File.Exists(profile))
        {
            using var config = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(profile));
            enhanced = config.RootElement.TryGetProperty("engine",out var engine) && engine.GetString()=="studio";
            depth = config.RootElement.GetProperty("colorDepth").GetInt32();
        }
        var native = Path.Combine(root, "native");
        var kit = Path.Combine(native, enhanced ? "studio-kit.zip" : "preview-kit.zip");
        if(enhanced)key+="-studio";
        var compiler = Path.Combine(native, profile32 ? "i386-win32-tcc.exe" : "tcc.exe");
        if (profile32 && !File.Exists(compiler))
            throw new FileNotFoundException("未安装 32 位堆分析器，请使用完整发行包。");
        if (File.Exists(kit) || File.Exists(compiler))
        {
            if (!File.Exists(kit) || !File.Exists(compiler) || !File.Exists(Path.Combine(native, "libtcc.dll")))
                throw new FileNotFoundException("内置仿真工具不完整，请重新解压完整发行包。");
            if (depth is not (8 or 16 or 24 or 32)) throw new InvalidDataException("不支持的仿真色深。");
            // Use only relative inputs so the compiler never has to decode the install or project path.
            System.IO.Compression.ZipFile.ExtractToDirectory(kit, folder);
            var args = new List<string> { "-B./tcc", "-I.", $"-I{depth}", "-Isgl/source", "-Isgl/source/include",
                "-DSGL_STUDIO_SIMD=0", "-D__MINGW32__", "-DSGL_STUDIO_PREVIEW=1",
                "-DCONFIG_SGL_FOCUSED_WIDTH=2", "-DCONFIG_SGL_FOCUSED_COLOR=sgl_rgb(72,228,193)",
                "preview.c", "ui.c" };
            foreach (var name in new[] { "ui.c", "ui.h", "assets.c", "assets.h" })
            {
                var from = Path.Combine(generatedDir, name);
                if (!File.Exists(from) && name.StartsWith("assets.")) continue;
                File.Copy(from, Path.Combine(folder, name));
                if (name == "assets.c") args.Add(name);
            }
            if (profile32)
            {
                File.Copy(Path.Combine(native, (enhanced?"studio-":"")+$"profile-{depth}.o"), Path.Combine(folder, "profile.o"));
                args.InsertRange(0, ["-DSTUDIO_HEAP_PROBE=1", "-DLWMEM_CFG_ENABLE_STATS=1"]);
            }
            args.AddRange([profile32 ? "profile.o" : $"{depth}/engine.o", "-o", "sgl_preview.exe"]);
            await RunBuildAsync(folder, Info(compiler, args.ToArray())).ConfigureAwait(false);
            return;
        }

        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Select(dir => dir.Trim('"')).Where(Path.IsPathFullyQualified).ToArray();
        string? Find(string name) => dirs.Select(dir => Path.Combine(dir, name)).FirstOrDefault(File.Exists);
        var cmake = Find("cmake.exe");
        var gcc = Find("gcc.exe");
        var ninja = Find("ninja.exe");
        var make = ninja ?? Find("mingw32-make.exe");
        var missing = new List<string>();
        if (cmake == null) missing.Add("CMake 3.18+");
        if (gcc == null) missing.Add("MinGW-w64 GCC");
        if (make == null) missing.Add("Ninja 或 mingw32-make");
        if (missing.Count != 0)
            throw new FileNotFoundException($"原生仿真缺少 {string.Join("、", missing)}。请安装并将工具所在目录加入 PATH，重启工作台后重试。");

        var cache = Path.Combine(Path.GetTempPath(), "sglpreview", "build-" + key + "-" + depth + (ninja != null ? "-ninja" : "-make"));
        var source = Directory.CreateDirectory(Path.Combine(cache, "source")).FullName;
        using var cacheLock = await AcquireAsync(Path.Combine(cache, "build.lock")).ConfigureAwait(false);
        // Stable ASCII paths avoid passing user project names through MinGW and Ninja.
        foreach (var name in new[] { "ui.c", "ui.h", "assets.c", "assets.h", "hardware.json" })
        {
            var from = Path.Combine(generatedDir, name);
            var to = Path.Combine(source, name);
            if (!File.Exists(from))
            {
                if (name.StartsWith("ui.")) throw new FileNotFoundException("缺少生成文件", from);
                File.Delete(to);
                continue;
            }
            byte[] bytes = File.ReadAllBytes(from);
            if (!File.Exists(to) || !bytes.AsSpan().SequenceEqual(File.ReadAllBytes(to)))
                File.WriteAllBytes(to, bytes);
        }
        // Keep generated paths as individual arguments, without a shell or script host.
        var generator = ninja != null ? "Ninja" : "MinGW Makefiles";
        await RunBuildAsync(cache, Info(cmake!, "-S", Path.Combine(root, "native"), "-B", cache,
            "-G", generator, $"-DSGL_ROOT:PATH={Path.Combine(root,enhanced?"engine":"third_party/sgl")}", $"-DGENERATED:PATH={source}", $"-DCMAKE_C_COMPILER:FILEPATH={gcc}",
            $"-DCMAKE_MAKE_PROGRAM:FILEPATH={make}", "-DCMAKE_BUILD_TYPE=Release")).ConfigureAwait(false);
        await RunBuildAsync(cache, Info(cmake!, "--build", cache, "--parallel", "6")).ConfigureAwait(false);
        File.Copy(Path.Combine(cache, "sgl_preview.exe"), Path.Combine(folder, "sgl_preview.exe"));
    }

    static async Task RunBuildAsync(string cache, ProcessStartInfo info)
    {
        info.RedirectStandardError = true;
        info.WorkingDirectory = cache;
        using var build = Process.Start(info)!;
        var errors = build.StandardError.ReadToEndAsync();
        var log = build.StandardOutput.ReadToEndAsync();
        try { await build.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(3)).ConfigureAwait(false); }
        catch (TimeoutException)
        {
            if (!build.HasExited) build.Kill(entireProcessTree: true);
            throw new TimeoutException("SGL 原生预览构建超时，请检查仿真工具及临时目录。");
        }
        if (build.ExitCode != 0) throw new IOException((await errors) + (await log));
    }

    public static async Task<NativePreview> StartAsync(string generatedDir, bool profile32 = false, bool syncOnStart = false)
    {
        var folder = Path.Combine(Path.GetTempPath(), "sglpreview", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var source = Path.GetFullPath(generatedDir);
            return await Task.Run(async () =>
            {
                await BuildAsync(Root(), source, folder, profile32).ConfigureAwait(false);
                return new NativePreview(folder, syncOnStart);
            }).ConfigureAwait(false);
        }
        catch { Cleanup(folder); throw; }
    }

    NativePreview(string folder, bool syncOnStart)
    {
        this.folder = folder;
        var info = Info(Path.Combine(folder, "sgl_preview.exe"));
        info.WorkingDirectory = folder;
        if (syncOnStart) info.Environment["SGL_STUDIO_SYNC"] = "1";
        process = Process.Start(info)!;
        try { if (Read() != "READY") throw new IOException("预览启动失败"); }
        catch { Dispose(); throw; }
    }

    string Read() => process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10))
        .GetAwaiter().GetResult() ?? throw new IOException("原生仿真进程已结束");

    public string Command(string command)
    {
        if (command.IndexOfAny(['\n', '\r', '\0']) >= 0 || Encoding.UTF8.GetByteCount(command) > 4094)
            throw new ArgumentException("非法命令");
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            process.StandardInput.WriteLine(command);
            var result = Read();
            if (!result.StartsWith("OK")) throw new IOException("原生仿真指令失败 " + command);
            return result;
        }
    }

    public byte[] Frame()
    {
        lock (gate)
        {
            Command("frame frame.bmp");
            return File.ReadAllBytes(Path.Combine(folder, "frame.bmp"));
        }
    }

    static void Cleanup(string path)
    {
        try { Directory.Delete(path, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            try
            {
                if (!process.HasExited)
                {
                    try { process.StandardInput.WriteLine("quit"); }
                    catch (IOException) { }
                    if (!process.WaitForExit(1000)) process.Kill();
                }
            }
            finally
            {
                process.Dispose();
                Cleanup(folder);
            }
        }
    }
}
