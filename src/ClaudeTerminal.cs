using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace TokenMonitor;

// /usage is an interactive Claude Code command. Give it an isolated hidden
// terminal, with no keystrokes, no shell and no access to the user's terminal.
static class ClaudeTerminal
{
    [StructLayout(LayoutKind.Sequential)]
    struct Startup
    {
        public int size;
        public IntPtr reserved, desktop, title;
        public int x, y, width, height, cols, rows, fill, flags;
        public short show, length;
        public IntPtr bytes, stdin, stdout, stderr, attributes;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Child { public IntPtr process, thread; public int pid, tid; }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CreatePipe(out SafeFileHandle read, out SafeFileHandle write, IntPtr attributes, int size);
    [DllImport("kernel32.dll")]
    static extern int CreatePseudoConsole(int dimensions, SafeFileHandle input, SafeFileHandle output, int flags, out IntPtr console);
    [DllImport("kernel32.dll")]
    static extern void ClosePseudoConsole(IntPtr console);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref nuint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool UpdateProcThreadAttribute(IntPtr list, int flags, nuint key, IntPtr value, nuint size, IntPtr previous, IntPtr result);
    [DllImport("kernel32.dll")]
    static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string app, StringBuilder args, IntPtr p, IntPtr t, bool inherit, int flags,
        string environment, string cwd, ref Startup startup, out Child child);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")]
    static extern bool PeekNamedPipe(SafeFileHandle handle, IntPtr data, int count, IntPtr read, out int available, IntPtr left);

    static void Check(bool success)
    {
        if (!success) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public static Usage? Run(string profile, CancellationToken token)
    {
        var start = ClaudeCli.Command(profile, false, "--strict-mcp-config", "--tools", "", "--", "/usage");
        var config = System.Text.Json.Nodes.JsonNode.Parse(start.ArgumentList[1])!;
        config["remoteControlAtStartup"] = false;
        config["disableAllHooks"] = true;
        start.ArgumentList[1] = config.ToJsonString();
        start.Environment["CLAUDE_CODE_DISABLE_TERMINAL_TITLE"] = "1";
        start.Environment["DISABLE_AUTOUPDATER"] = "1";
        start.Environment["LANG"] = "en_US.UTF-8";
        var env = string.Join('\0', start.Environment.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase)
            .Select(k => k.Key + "=" + k.Value)) + "\0\0";
        var args = new StringBuilder();
        foreach (var arg in start.ArgumentList.Prepend(start.FileName))
            args.Append('"').Append(arg.Replace("\"", "\\\"")).Append("\" ");
        Check(CreatePipe(out var input, out var writer, IntPtr.Zero, 0));
        using var keepInput = writer;
        using var childInput = input;
        Check(CreatePipe(out var output, out var send, IntPtr.Zero, 65536));
        using var childOutput = send;
        using var reader = new FileStream(output, FileAccess.Read, 1);
        Marshal.ThrowExceptionForHR(CreatePseudoConsole(160 | (55 << 16), input, send, 0, out var console));
        input.Dispose();
        send.Dispose();
        nuint size = 0;
        InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
        var list = Marshal.AllocHGlobal((int)size);
        bool initialized = false;
        try
        {
            Check(InitializeProcThreadAttributeList(list, 1, 0, ref size));
            initialized = true;
            Check(UpdateProcThreadAttribute(list, 0, 0x20016, console, (nuint)IntPtr.Size, IntPtr.Zero, IntPtr.Zero));
            var startup = new Startup { size = Marshal.SizeOf<Startup>(), attributes = list };
            Check(CreateProcess(start.FileName, args, IntPtr.Zero, IntPtr.Zero, false, 0x80400, env,
                start.WorkingDirectory, ref startup, out var child));
            CloseHandle(child.thread);
            CloseHandle(child.process);
            var buffer = new byte[16384];
            var text = new StringBuilder();
            var decoder = Encoding.UTF8.GetDecoder();
            var chars = new char[buffer.Length + 2];
            var until = Environment.TickCount64 + 12000;
            long changed = 0;
            while (Environment.TickCount64 < until && text.Length < 500000 && !token.IsCancellationRequested)
            {
                if (!PeekNamedPipe(output, IntPtr.Zero, 0, IntPtr.Zero, out var available, IntPtr.Zero)) break;
                if (available == 0)
                {
                    if (changed != 0 && Environment.TickCount64 - changed > 350)
                    {
                        if (ClaudeUsage.Parse(text.ToString()) is { } found) return found;
                        changed = 0;
                    }
                    Thread.Sleep(80);
                    continue;
                }
                int count = reader.Read(buffer, 0, Math.Min(buffer.Length, available));
                if (count == 0) break;
                text.Append(chars, 0, decoder.GetChars(buffer, 0, count, chars, 0));
                changed = Environment.TickCount64;
            }
            return token.IsCancellationRequested ? null : ClaudeUsage.Parse(text.ToString());
        }
        finally
        {
            if (initialized) DeleteProcThreadAttributeList(list);
            Marshal.FreeHGlobal(list);
            writer.Dispose();
            reader.Dispose();
            ClosePseudoConsole(console);
        }
    }
}
