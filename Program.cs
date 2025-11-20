using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace GhostLogoff
{
    public sealed class Program
    {
        public static int Main(string[] args)
        {
            if (!IsRunningAsAdministrator())
            {
                Console.Error.WriteLine("This tool must be run as Administrator.");
                return 1;
            }
            
            var options = ParseOptions(args, out bool showHelp);

            using var logger = new Logger(options.LogFilePath);

            if (showHelp)
            {
                PrintUsage();
                return 0;
            }

            logger.WriteLine($"Server: {options.Server}");
            if (options.UserNames.Any())
            {
                logger.WriteLine($"Filtering by user(s): {string.Join(", ", options.UserNames)}");
            }

            var sessions = SessionHelper.GetDisconnectedSessions(options.Server, logger);

            if (sessions.Count == 0)
            {
                logger.WriteLine($"No disconnected sessions found on {options.Server}.");
                return 0;
            }

            // Filter by username if requested
            if (options.UserNames.Any())
            {
                sessions = sessions
                    .Where(s => options.UserNames.Contains(s.UserName, StringComparer.OrdinalIgnoreCase))
                    .ToList();

                if (sessions.Count == 0)
                {
                    logger.WriteLine($"No disconnected sessions found for specified user(s) on {options.Server}.");
                    return 0;
                }
            }

            logger.WriteLine($"Found {sessions.Count} disconnected session(s) on {options.Server}:");
            foreach (var s in sessions)
            {
                logger.WriteLine(
                    $"  Id={s.Id}, User={s.UserName}, SessionName={s.SessionName}, State={s.State}, Idle={s.IdleTime}, Logon={s.LogonTime}");
            }

            if (options.ListOnly)
            {
                // Just show the list, nothing else
                return 0;
            }

            if (options.WhatIf)
            {
                foreach (var s in sessions)
                {
                    logger.WriteLine(
                        $"[WhatIf] Would log off: SessionId={s.Id}, User={s.UserName}, SessionName={s.SessionName}, State={s.State}");
                }
                return 0;
            }

            // Actually log off
            foreach (var s in sessions)
            {
                var msg = $"SessionId={s.Id}, User={s.UserName}, SessionName={s.SessionName}, State={s.State}";

                if (options.ConfirmEach)
                {
                    logger.WriteLine($"Log off {msg}? (Y/N): ");
                    Console.Write("> ");
                    var answer = Console.ReadLine();
                    if (!string.Equals(answer, "Y", StringComparison.OrdinalIgnoreCase))
                    {
                        logger.WriteLine($"Skipping session {s.Id}.");
                        continue;
                    }
                }

                logger.WriteLine($"Logging off: {msg}");
                SessionHelper.LogoffSession(s.Id, options.Server, logger);
            }

            return 0;
        }

        private static void PrintUsage()
        {
            var sb = new StringBuilder();

            sb.AppendLine();
            sb.AppendLine("Usage:");
            sb.AppendLine("  GhostLogoff [options]");
            sb.AppendLine();
            sb.AppendLine("Options:");
            sb.AppendLine("  --server <name>          Target server name. Default is local machine.");
            sb.AppendLine("  --user <user>            Filter by username. Can be specified multiple times.");
            sb.AppendLine("  --confirm                Ask for confirmation before logging off each session.");
            sb.AppendLine("  --whatif                 Preview actions only, do not actually log off.");
            sb.AppendLine("  --list                   Only list disconnected sessions, no logoff.");
            sb.AppendLine("  --logfile <path>         Log to the specified file (appends).");
            sb.AppendLine("  --logfile=<path>         Same as above.");
            sb.AppendLine("  --help, -h               Show this help.");
            sb.AppendLine();
            sb.AppendLine("Examples:");
            sb.AppendLine("  # List disconnected sessions on local server");
            sb.AppendLine("  GhostLogoff --list");
            sb.AppendLine();
            sb.AppendLine("  # Preview what would be logged off");
            sb.AppendLine("  GhostLogoff --whatif");
            sb.AppendLine();
            sb.AppendLine("  # Log off all disconnected sessions on local server");
            sb.AppendLine("  GhostLogoff");
            sb.AppendLine();
            sb.AppendLine("  # Log off only specific user(s) with confirmation");
            sb.AppendLine("  GhostLogoff --user jsmith --user adoE --confirm");
            sb.AppendLine();
            sb.AppendLine("  # Remote server, log to file");
            sb.AppendLine("  GhostLogoff --server MY-WIN-SRV01 --logfile=C:\\logs\\disc-sessions.log");

            Console.WriteLine(sb.ToString());
        }

        private static Options ParseOptions(string[] args, out bool showHelp)
        {
            var options = new Options();
            showHelp = false;

            for (int i = 0; i < args.Length; i++)
            {
                var arg = args[i];

                if (arg.Equals("--help", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-h", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("/?", StringComparison.OrdinalIgnoreCase))
                {
                    showHelp = true;
                    return options;
                }

                if (arg.Equals("--server", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.Server = args[++i];
                    continue;
                }

                if (arg.StartsWith("--server=", StringComparison.OrdinalIgnoreCase))
                {
                    options.Server = arg.Substring("--server=".Length);
                    continue;
                }

                if (arg.Equals("--user", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.UserNames.Add(args[++i]);
                    continue;
                }

                if (arg.StartsWith("--user=", StringComparison.OrdinalIgnoreCase))
                {
                    var value = arg.Substring("--user=".Length);
                    foreach (var u in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        options.UserNames.Add(u);
                    }
                    continue;
                }

                if (arg.Equals("--confirm", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-c", StringComparison.OrdinalIgnoreCase))
                {
                    options.ConfirmEach = true;
                    continue;
                }

                if (arg.Equals("--whatif", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-w", StringComparison.OrdinalIgnoreCase))
                {
                    options.WhatIf = true;
                    continue;
                }

                if (arg.Equals("--list", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-l", StringComparison.OrdinalIgnoreCase))
                {
                    options.ListOnly = true;
                    continue;
                }

                if (arg.Equals("--logfile", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    options.LogFilePath = args[++i];
                    continue;
                }

                if (arg.StartsWith("--logfile=", StringComparison.OrdinalIgnoreCase))
                {
                    options.LogFilePath = arg.Substring("--logfile=".Length);
                    continue;
                }

                // Unknown arg – could either ignore or trigger help; here we just show help
                showHelp = true;
                Console.WriteLine($"Unknown argument: {arg}");
                return options;
            }

            return options;
        }

        private static bool IsRunningAsAdministrator()
        {
            if (!OperatingSystem.IsWindows())
            {
                // On non-Windows, treat as not admin (or throw, if you prefer)
                return false;
            }

            using WindowsIdentity? identity = WindowsIdentity.GetCurrent();
            if (identity is null)
            {
                return false;
            }

            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    public sealed class Options
    {
        public string Server { get; set; } = Environment.MachineName;
        public List<string> UserNames { get; } = new List<string>();
        public bool ConfirmEach { get; set; }
        public bool WhatIf { get; set; }
        public bool ListOnly { get; set; }
        public string? LogFilePath { get; set; }
    }

    public sealed class Logger : IDisposable
    {
        private readonly object _lock = new object();
        private readonly StreamWriter? _writer;

        public Logger(string? filePath)
        {
            if (!string.IsNullOrWhiteSpace(filePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
                _writer = new StreamWriter(
                    new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.Read))
                {
                    AutoFlush = true
                };
            }
        }

        public void WriteLine(string message)
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}";
            Console.WriteLine(line);

            if (_writer != null)
            {
                lock (_lock)
                {
                    _writer.WriteLine(line);
                }
            }
        }

        public void Dispose()
        {
            _writer?.Dispose();
        }
    }

    public readonly record struct SessionInfo(
        int Id,
        string UserName,
        string? SessionName,
        string State,
        string? IdleTime,
        string? LogonTime);

    public static class SessionHelper
    {
        public static List<SessionInfo> GetDisconnectedSessions(string server, Logger logger)
        {
            var sessions = new List<SessionInfo>();

            string output;
            try
            {
                output = RunProcessCaptureOutput("query",
                    $"user /server:{server}", logger);
            }
            catch (Exception ex)
            {
                logger.WriteLine($"ERROR running 'query user': {ex.Message}");
                return sessions;
            }

            if (string.IsNullOrWhiteSpace(output))
            {
                logger.WriteLine("No output from 'query user'.");
                return sessions;
            }

            var lines = output
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .ToList();

            if (lines.Count <= 1)
            {
                logger.WriteLine("No session lines found in 'query user' output.");
                return sessions;
            }

            // skip header
            foreach (var rawLine in lines.Skip(1))
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line))
                    continue;

                // current session sometimes has a leading ">"
                if (line.StartsWith(">", StringComparison.Ordinal))
                {
                    line = line.Substring(1).Trim();
                }

                // Collapse spaces
                line = Regex.Replace(line, @"\s+", " ");
                var parts = line.Split(' ');

                if (parts.Length < 4)
                    continue;

                string? userName = null;
                string? sessionName = null;
                int id = -1;
                string state;
                string? idleTime = null;
                string? logonTime = null;

                // Try pattern 1: USER SESSIONNAME ID STATE ...
                if (parts.Length >= 5 && int.TryParse(parts[2], out var tmpId1))
                {
                    userName = parts[0];
                    sessionName = parts[1];
                    id = tmpId1;
                    state = parts[3];
                    idleTime = parts[4];

                    if (parts.Length > 5)
                    {
                        logonTime = string.Join(" ", parts.Skip(5));
                    }
                }
                else
                {
                    // Pattern 2: USER ID STATE ...
                    if (parts.Length >= 4 && int.TryParse(parts[1], out var tmpId2))
                    {
                        userName = parts[0];
                        sessionName = null;
                        id = tmpId2;
                        state = parts[2];
                        idleTime = parts[3];

                        if (parts.Length > 4)
                        {
                            logonTime = string.Join(" ", parts.Skip(4));
                        }
                    }
                    else
                    {
                        // unexpected layout
                        continue;
                    }
                }

                if (userName == null || id < 0)
                    continue;

                // Only keep 'Disc*'
                if (!state.StartsWith("Disc", StringComparison.OrdinalIgnoreCase))
                    continue;

                sessions.Add(new SessionInfo(id, userName, sessionName, state, idleTime, logonTime));
            }

            return sessions;
        }

        public static void LogoffSession(int sessionId, string server, Logger logger)
        {
            try
            {
                var output = RunProcessCaptureOutput("logoff",
                    $"{sessionId} /server:{server}", logger, out int exitCode, out var errorOutput);

                if (!string.IsNullOrWhiteSpace(output))
                {
                    logger.WriteLine($"logoff stdout (session {sessionId}): {output.Trim()}");
                }

                if (!string.IsNullOrWhiteSpace(errorOutput))
                {
                    logger.WriteLine($"logoff stderr (session {sessionId}): {errorOutput.Trim()}");
                }

                if (exitCode != 0)
                {
                    logger.WriteLine($"logoff exited with code {exitCode} for session {sessionId}.");
                }
            }
            catch (Exception ex)
            {
                logger.WriteLine($"ERROR logging off session {sessionId}: {ex.Message}");
            }
        }

        private static string RunProcessCaptureOutput(
            string fileName,
            string arguments,
            Logger logger,
            out int exitCode,
            out string errorOutput)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            logger.WriteLine($"Executing: {fileName} {arguments}");

            using var process = new Process { StartInfo = psi };
            process.Start();

            var stdout = process.StandardOutput.ReadToEnd();
            errorOutput = process.StandardError.ReadToEnd();

            process.WaitForExit();
            exitCode = process.ExitCode;

            return stdout;
        }

        private static string RunProcessCaptureOutput(
            string fileName,
            string arguments,
            Logger logger)
        {
            return RunProcessCaptureOutput(fileName, arguments, logger, out _, out _);
        }
    }
}
