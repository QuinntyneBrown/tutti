using System.Text;
using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Node.Hosting;

public enum TerminalOpening { Opened, NoDesktop, Refused }

/// <summary>
/// Opens Terminal (macOS) or Command Prompt (Windows) for the owner, with a fixed command typed at
/// the prompt and not run (L2-307). The scripts are constants, so nothing in a request reaches a shell. <c>open</c>
/// and Explorer start the window outside the node's process tree, so it outlives a restart of the node.
/// </summary>
public sealed class HostTerminal(IAppDataPaths paths, IProcessRunner processes, IProcessEnvironment environment, ILogger<HostTerminal> logger)
{
    /// <summary>What is typed. The owner presses Enter.</summary>
    public const string Command = "claude --dangerously-skip-permissions";

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    // 0x80017472 is TIOCSTI: it puts each character in the terminal's input, where the owner's shell finds it as typed.
    // The terminal echoes the characters at once, so that line is erased before the shell draws its prompt.
    private static string MacScript(bool update, string command) => $"""
        #!/bin/sh
        cd "$HOME{(update ? "/projects/tutti" : "")}" || exit
        clear
        if /usr/bin/perl -e 'ioctl(STDIN, 0x80017472, $_) || exit 1 for split //, shift' '{command}'; then
          printf '\r\033[K'
        else
          echo 'Type: {command}'
        fi
        exec "${"{SHELL:-/bin/zsh}"}" -l

        """;

    private static string WindowsScript(bool update, string command) => $"""
        @echo off
        title Tutti
        cd /d "{(update ? @"C:\projects\tutti" : "%USERPROFILE%")}"{(update ? " || exit /b" : "")}
        powershell -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0type.ps1" "{command}" 2>nul || echo Type: {command}
        cmd /k & exit

        """;

    // Command Prompt reads its line from the console's input, so keys written there appear as typed.
    private const string WindowsTyping = """
        param([string]$Text)
        $ErrorActionPreference = 'Stop'
        try {
          Add-Type -TypeDefinition @'
        using System;
        using System.Runtime.InteropServices;
        public static class ConsoleTyping
        {
            [StructLayout(LayoutKind.Explicit, Size = 20)]
            struct Key
            {
                [FieldOffset(0)] public ushort EventType;
                [FieldOffset(4)] public int Down;
                [FieldOffset(8)] public ushort Repeat;
                [FieldOffset(14)] public ushort Character;
            }
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);
            [DllImport("kernel32.dll", SetLastError = true)]
            static extern bool WriteConsoleInputW(IntPtr console, Key[] keys, uint length, out uint written);
            public static bool Type(string text)
            {
                var keys = new Key[text.Length * 2];
                for (var i = 0; i < keys.Length; i++)
                    keys[i] = new Key { EventType = 1, Down = i % 2 == 0 ? 1 : 0, Repeat = 1, Character = text[i / 2] };
                uint written;
                var console = CreateFileW("CONIN$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                return WriteConsoleInputW(console, keys, (uint)keys.Length, out written) && written == keys.Length;
            }
        }
        '@
          if (-not [ConsoleTyping]::Type($Text)) { exit 1 }
        } catch { exit 1 }

        """;

    public async Task<TerminalOpening> OpenAsync(CancellationToken cancellationToken, bool update = false)
    {
        if (!environment.HasDesktop || !(environment.IsWindows || environment.IsMacOS)) return TerminalOpening.NoDesktop;
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(paths.DataDirectory, "terminal")).FullName;
            var command = update ? "tutti update-check" : Command;
            var name = update ? "TuttiUpdate" : "Tutti";
            return environment.IsWindows
                ? await OpenWindowsAsync(folder, name, WindowsScript(update, command), cancellationToken)
                : await OpenMacAsync(folder, name, MacScript(update, command), cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not write the script that opens a terminal");
            return TerminalOpening.Refused;
        }
    }

    private async Task<TerminalOpening> OpenMacAsync(string folder, string name, string contents, CancellationToken cancellationToken)
    {
        var script = Path.Combine(folder, name + ".command");
        Write(script, contents.ReplaceLineEndings("\n"));
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var result = await processes.RunAsync(new ProcessSpec("/usr/bin/open", ["-a", "Terminal", script], null, Limit), null, cancellationToken);
        return Report(result, result is { Started: true, TimedOut: false, ExitCode: 0 });
    }

    private async Task<TerminalOpening> OpenWindowsAsync(string folder, string name, string contents, CancellationToken cancellationToken)
    {
        var script = Path.Combine(folder, name + ".cmd");
        Write(Path.Combine(folder, "type.ps1"), WindowsTyping.ReplaceLineEndings("\r\n"));
        Write(script, contents.ReplaceLineEndings("\r\n"));
        var explorer = Path.Combine(environment.Get("SystemRoot") ?? @"C:\Windows", "explorer.exe");
        var result = await processes.RunAsync(new ProcessSpec(explorer, [script], null, Limit), null, cancellationToken);
        // Explorer hands the script to the desktop and answers 1 also when that worked.
        return Report(result, result is { Started: true, TimedOut: false });
    }

    private TerminalOpening Report(ProcessResult result, bool opened)
    {
        if (opened) return TerminalOpening.Opened;
        logger.LogWarning("Could not open a terminal (exit code {ExitCode}, timed out {TimedOut}, {Error})", result.ExitCode, result.TimedOut, result.StartError);
        return TerminalOpening.Refused;
    }

    /// <summary>An open window may still read its script, so the same text is not written again.</summary>
    private static void Write(string path, string text)
    {
        if (File.Exists(path) && File.ReadAllText(path) == text) return;
        File.WriteAllText(path, text, Encoding.ASCII);
    }
}
