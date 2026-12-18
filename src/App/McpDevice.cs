using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace SglStudio.Desktop;

/// <summary>Only the reviewed EA4313-S3 Helio profile is accepted. MCP cannot supply a directory, executable, target or flags.</summary>
internal static class McpDevice
{
    const string Profile = "EA4313-S3 / EA8048 / Helio";
    // SHA256 of sorted UTF-8 relative paths + NUL + SHA256(UTF-8 file with LF).
    // Covers the known platformio.ini, SGL, LCD driver, hardware config and firmware entry points.
    const string Signature = "BE24FDF81CDAC212F42F75703B189A58C06D717B77866EC5CD8A3515F13128CB";
    static readonly SemaphoreSlim Gate = new(1);
    static readonly UTF8Encoding Utf8 = new(false, true);
    static bool IsPort(string port) => Regex.IsMatch(port, @"\ACOM[1-9][0-9]{0,3}\z", RegexOptions.CultureInvariant);

    internal static async Task<object> Run(string tool, string projectPath, JsonElement args, CancellationToken token, string? generated = null)
    {
        if (tool is not ("board_status" or "board_build" or "board_flash")) throw new ArgumentException("不支持的设备操作。");
        string? port = null;
        if (args.ValueKind == JsonValueKind.Object) {
            foreach (var p in args.EnumerateObject()) {
                if (p.Name == "version") continue; // The workspace validates its revision before dispatch.
                if (tool == "board_build" || p.Name != "port" || port != null || p.Value.ValueKind != JsonValueKind.String)
                    throw new ArgumentException("设备参数无效。");
                port = p.Value.GetString()!.ToUpperInvariant();
                if (!IsPort(port)) throw new ArgumentException("需要 Windows 串口号，例如 COM11。");
            }
        } else if (args.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null)) throw new ArgumentException("设备参数应为对象。");
        if (tool == "board_flash" && port == null) throw new ArgumentException("烧录前请指定串口。");
        if (!await Gate.WaitAsync(0, token).ConfigureAwait(false)) throw new InvalidOperationException("其他设备操作还在进行。");
        try {
            var inputs = await Task.Run(() => Inspect(projectPath, token), token).ConfigureAwait(false);
            var pio = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".platformio", "penv", "Scripts", "pio.exe");
            var ports = Ports();
            if (port != null && !ports.Contains(port)) throw new IOException($"未检测到 {port}。");
            if (tool == "board_status") {
                var log = port == null ? null : await Task.Run(() => ReadSerial(port, token), token).ConfigureAwait(false);
                return new { board = Profile, environment = "helio", display = "800x480 RGB565", platformio = File.Exists(pio),
                    ports, port, baud = 115200, serial = log, received = !string.IsNullOrEmpty(log) };
            }
            if (!File.Exists(pio)) throw new FileNotFoundException("未找到当前用户 PlatformIO 虚拟环境的 pio.exe。");
            if (string.IsNullOrWhiteSpace(generated)) throw new InvalidOperationException("需要由工作区先生成最新 C 代码。");
            return await Compile(inputs, generated, pio, port, token).ConfigureAwait(false);
        } finally { Gate.Release(); }
    }

    static void CheckPath(string path, bool signedInput = false)
    {
        var attr = File.GetAttributes(path);
        if ((attr & FileAttributes.ReparsePoint) == 0) return;
        // A pinned cloud file can carry a reparse tag without being a symlink.
        // Allow it only for files whose content is verified by the signed manifest.
        if (!signedInput || (attr & FileAttributes.Directory) != 0 || ((int)attr & 0x80000) == 0 || new FileInfo(path).LinkTarget != null)
            throw new InvalidDataException("设备工程不支持符号链接或目录联接。");
    }

    static Dictionary<string,byte[]> Inspect(string projectPath, CancellationToken token)
    {
        const string unsupported = "仅支持已验证的 EA4313-S3 工程 ui/Helio/project.xml，板级代码或 PlatformIO 配置已更改时请重新审核。";
        if (!Path.IsPathFullyQualified(projectPath) || !Regex.IsMatch(projectPath, @"\A[A-Za-z]:[\\/]"))
            throw new InvalidDataException(unsupported);
        var file = new FileInfo(projectPath);
        var root = file.Directory?.Parent?.Parent;
        if (root == null || !file.Exists || !Path.GetRelativePath(root.FullName, file.FullName)
                .Equals(@"ui\Helio\project.xml", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(unsupported);
        CheckPath(root.FullName);
        CheckPath(file.Directory!.Parent!.FullName);
        CheckPath(file.Directory.FullName);
        CheckPath(file.FullName);
        var paths = new List<string> { "platformio.ini" };
        void Collect(string folder, int depth) {
            if (depth > 10) throw new InvalidDataException(unsupported);
            CheckPath(folder);
            foreach (var path in Directory.EnumerateFileSystemEntries(folder)) {
                token.ThrowIfCancellationRequested();
                if (Directory.Exists(path)) Collect(path, depth + 1);
                else if (Path.GetExtension(path).ToLowerInvariant() is ".c" or ".cpp" or ".h" or ".inc") {
                    if (paths.Count >= 205) throw new InvalidDataException(unsupported);
                    paths.Add(Path.GetRelativePath(root.FullName, path).Replace('\\','/'));
                }
            }
        }
        foreach (var dir in new[]{"src","include","vendor"}) Collect(Path.Combine(root.FullName, dir),0);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var files = new Dictionary<string,byte[]>();
        long remaining = 8 * 1024 * 1024;
        foreach (var name in paths.Order(StringComparer.Ordinal)) {
            token.ThrowIfCancellationRequested();
            var path = Path.Combine(root.FullName,name);
            CheckPath(path, signedInput:true);
            if ((remaining -= new FileInfo(path).Length) < 0) throw new InvalidDataException(unsupported);
            var bytes = Utf8.GetBytes(Utf8.GetString(File.ReadAllBytes(path)).Replace("\r\n","\n"));
            hash.AppendData(Utf8.GetBytes(name + "\0"));
            hash.AppendData(SHA256.HashData(bytes));
            files.Add(name,bytes);
        }
        if (Convert.ToHexString(hash.GetHashAndReset()) != Signature) throw new InvalidDataException(unsupported);
        return files; // Stage only these verified bytes. Never re-read project files during compilation.
    }

    static async Task<object> Compile(Dictionary<string,byte[]> inputs, string generated, string pio, string? port, CancellationToken token)
    {
        CheckPath(generated);
        foreach (var name in new[]{"ui.c","ui.h","assets.c","assets.h"}) {
            var src = Path.Combine(generated,name);
            CheckPath(src);
            inputs.Add("ui/Helio/"+name, await File.ReadAllBytesAsync(src,token).ConfigureAwait(false));
        }
        var header = Utf8.GetString(inputs["ui/Helio/ui.h"]);
        if (!Regex.IsMatch(header,@"(?m)^#define UI_WIDTH 800\r?$") || !Regex.IsMatch(header,@"(?m)^#define UI_HEIGHT 480\r?$"))
            throw new InvalidDataException("Helio 仅支持 800 × 480 屏幕。");
        var parent = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(parent) || !parent.All(char.IsAscii))
            throw new IOException("PlatformIO 暂存目录需要纯 ASCII 本地用户路径。");
        var stage = Path.Combine(parent, "SglHelio-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try {
            foreach (var (name,bytes) in inputs) {
                token.ThrowIfCancellationRequested();
                string dest = Path.Combine(stage,name);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.WriteAllBytes(dest,bytes);
            }
            var start = new ProcessStartInfo(pio) {
                WorkingDirectory=stage, UseShellExecute=false, CreateNoWindow=true,
                RedirectStandardOutput=true, RedirectStandardError=true, RedirectStandardInput=true,
                StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8
            };
            foreach (var key in start.Environment.Keys.ToArray())
                if (key.StartsWith("PLATFORMIO_",StringComparison.OrdinalIgnoreCase) ||
                    key.StartsWith("PYTHON",StringComparison.OrdinalIgnoreCase)) start.Environment.Remove(key);
            start.Environment["PYTHONUTF8"]="1";
            start.Environment["PYTHONNOUSERSITE"]="1";
            foreach (var arg in new[]{"run","-e","helio","-j","8"}) start.ArgumentList.Add(arg);
            if (port != null) {
                if (!Ports().Contains(port)) throw new IOException("确认的串口已断开。");
                foreach (var arg in new[]{"-t","upload","--upload-port",port}) start.ArgumentList.Add(arg);
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(10));
            token.ThrowIfCancellationRequested();
            using var p = Process.Start(start) ?? throw new IOException("无法启动 PlatformIO。");
            p.StandardInput.Close();
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            try { await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) {
                if (!p.HasExited) p.Kill(true);
                await p.WaitForExitAsync().ConfigureAwait(false);
                if (!token.IsCancellationRequested) throw new TimeoutException("PlatformIO 操作超过十分钟。");
                throw;
            }
            var text = ((await stdout.ConfigureAwait(false))+"\n"+(await stderr.ConfigureAwait(false))).Trim()
                .Replace(stage,"<build>",StringComparison.OrdinalIgnoreCase);
            var log = text.Length>6000 ? text[^6000..] : text;
            var bin = new FileInfo(Path.Combine(stage,".pio","build","helio","firmware.bin"));
            if (p.ExitCode!=0 || !bin.Exists) throw new IOException($"PlatformIO 未完成（{p.ExitCode}）。\n{log}");
            using var image = bin.OpenRead();
            return new { board=Profile, environment="helio", port, flashed=port!=null,
                firmwareBytes=bin.Length, sha256=Convert.ToHexString(SHA256.HashData(image)), log };
        } finally {
            // The staging directory is newly created, local and never supplied by the caller.
            try { Directory.Delete(stage,recursive:true); } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
    }

    static string[] Ports()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");
        if (key==null) return [];
        return key.GetValueNames().Select(n=>key.GetValue(n) as string).OfType<string>()
            .Select(p=>p.ToUpperInvariant()).Where(IsPort).Distinct().Order().ToArray();
    }

    // Win32 serial API avoids another runtime package. No bytes are sent to the device.
    [StructLayout(LayoutKind.Sequential)]
    struct Dcb {
        internal uint Length,Baud,Flags;
        internal ushort Reserved,InLimit,OutLimit;
        internal byte Bits,Parity,Stop,Xon,Xoff,Error,Eof,Event;
        internal ushort Reserved1;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Timeouts { internal uint Interval,Multiplier,Constant,WriteMultiplier,WriteConstant; }
    [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetCommState(SafeFileHandle h,ref Dcb config);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetCommState(SafeFileHandle h,ref Dcb config);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetCommTimeouts(SafeFileHandle h,ref Timeouts config);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool ReadFile(SafeFileHandle h,[Out] byte[] data,int length,out int read,IntPtr overlap);

    static async Task<string> ReadSerial(string port,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var h=CreateFile(@"\\.\"+port,0xC0000000,0,IntPtr.Zero,3,0,IntPtr.Zero);
        if(h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        var dcb=new Dcb{Length=(uint)Marshal.SizeOf<Dcb>()};
        if(!GetCommState(h,ref dcb)) throw new Win32Exception(Marshal.GetLastWin32Error());
        dcb.Baud=115200; dcb.Bits=8; dcb.Stop=0; dcb.Parity=0; dcb.Flags=1; // Binary, no flow control, RTS and DTR inactive.
        var timeouts=new Timeouts{Interval=uint.MaxValue};
        if(!SetCommState(h,ref dcb)||!SetCommTimeouts(h,ref timeouts)) throw new Win32Exception(Marshal.GetLastWin32Error());
        var bytes=new byte[4096];
        var text=new StringBuilder();
        var clock=Stopwatch.StartNew();
        while(clock.ElapsedMilliseconds<4000){
            token.ThrowIfCancellationRequested();
            if(!ReadFile(h,bytes,bytes.Length,out int count,IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error());
            if(count>0) text.Append(Encoding.UTF8.GetString(bytes,0,count));
            if(text.Length>8192) text.Remove(0,text.Length-8192);
            await Task.Delay(40,token).ConfigureAwait(false);
        }
        return Regex.Replace(text.ToString(),@"[\x00-\x08\x0B\x0C\x0E-\x1F\x7F]","").Trim();
    }
}
