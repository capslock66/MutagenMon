using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MutagenMon.Core.Configuration;
using MutagenMon.Core.Mutagen;
using MutagenMon.Core.Ssh;

namespace MutagenMon.Core.Recovery;

/// <summary>What <see cref="EndpointPurger.PurgeAsync"/> emptied: the absolute root whose content was deleted.</summary>
public sealed record PurgeResult(string ResolvedRoot);

/// <summary>
/// Steps 1 to 3 of the recovery sequence (FR-59): resolves the root of an
/// endpoint, refuses a filesystem root, then deletes everything *inside* it —
/// never the root itself. Works on a local folder or on a POSIX SSH server;
/// anything else is not supported (FR-59.1).
///
/// Deliberately not sealed, with <see cref="RunSshAsync"/> virtual, so tests
/// substitute the ssh call with a subclass (NFR-11). The local half is
/// exercised on real temporary folders.
/// </summary>
public partial class EndpointPurger
{
    private readonly string _sshPath;
    private readonly TimeSpan _timeout;
    private readonly ILogger<EndpointPurger> _logger;

    public EndpointPurger(IOptions<MutagenMonOptions> options, ILogger<EndpointPurger> logger)
    {
        _sshPath = options.Value.SshPath;
        _timeout = TimeSpan.FromSeconds(options.Value.ScriptTimeoutSeconds);
        _logger = logger;
    }

    /// <summary>FR-59.1: a local folder, or an SSH endpoint of the form
    /// <c>[user@]host:path</c>. The poll parser classifies every "x:y" URL as
    /// SSH, including Mutagen's other transports (<c>docker://container/path</c>),
    /// which are refused here.</summary>
    public static bool IsSupported(SessionEndpoint endpoint, out string reason)
    {
        reason = "";
        if (endpoint.Transport == TransportKind.Local)
            return true;

        if (endpoint.Url.Contains("://", StringComparison.Ordinal))
        {
            reason = $"'{endpoint.Url}' does not use the SSH transport";
            return false;
        }

        if (string.IsNullOrWhiteSpace(endpoint.Server))
        {
            reason = $"'{endpoint.Url}' has no SSH host";
            return false;
        }

        return true;
    }

    /// <summary>Resolves <paramref name="endpoint"/>'s root, applies the path
    /// guard and deletes the content of the root (FR-59 steps 1 to 3). Bounded
    /// by <c>ScriptTimeoutSeconds</c> (a value of 0 or less means no timeout,
    /// like for the scripts). Throws when the endpoint is not supported, the
    /// root is refused, or any step fails.</summary>
    public virtual async Task<PurgeResult> PurgeAsync(SessionEndpoint endpoint, CancellationToken cancellationToken)
    {
        if (!IsSupported(endpoint, out var reason))
            throw new NotSupportedException($"Cannot purge: {reason}.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (_timeout > TimeSpan.Zero)
            timeout.CancelAfter(_timeout);
        try
        {
            // The local deletion runs on a pool thread: called from the manual action it must not freeze the UI thread.
            return endpoint.Transport == TransportKind.Local
                ? await Task.Run(() => PurgeLocal(endpoint.Url, timeout.Token), timeout.Token)
                : await PurgeSshAsync(endpoint, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"The purge of '{endpoint.Url}' did not finish within {_timeout.TotalSeconds:0} seconds.");
        }
    }

    /// <summary>FR-68.3: the checks of the "delete the folder with the session" action that need no server call:
    /// the transport is supported (<see cref="IsSupported"/>), the path names a folder that is neither a filesystem
    /// root, nor the user's home (or one of its parents), nor a system folder, nor the folder MutagenMon runs from.
    /// For a local endpoint the folder must also exist and not be a link. Returns false with the reason shown next
    /// to the disabled checkbox. The remote half of the guard (the real, absolute path and the home folder of the SSH
    /// account) can only be run against the server: see <see cref="DeleteRootAsync"/>.</summary>
    public static bool CanDeleteRoot(SessionEndpoint endpoint, out string reason)
    {
        if (!IsSupported(endpoint, out reason))
            return false;

        if (endpoint.Transport != TransportKind.Local)
            return CheckRemotePath(endpoint.RemoteDirectory ?? "", out reason);

        try
        {
            return CheckLocalRoot(endpoint.Url, out _, out reason);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // A folder that cannot be inspected is not one to delete.
            reason = $"'{endpoint.Url}' could not be checked ({ex.Message})";
            return false;
        }
    }

    /// <summary>FR-68.4: deletes the folder of <paramref name="endpoint"/> itself, with all its content (unlike
    /// <see cref="PurgeAsync"/>, which keeps the root). The guard of <see cref="CanDeleteRoot"/> is applied first; on
    /// an SSH server the physical path and the home folder are resolved in the same call and checked again before
    /// anything is deleted. Same timeout and same SSH invocation as the purge. Throws when the endpoint is not
    /// supported, the folder is refused, or any step fails.</summary>
    public virtual async Task<PurgeResult> DeleteRootAsync(SessionEndpoint endpoint, CancellationToken cancellationToken)
    {
        if (!CanDeleteRoot(endpoint, out var reason))
            throw new InvalidOperationException($"Refused: {reason}.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (_timeout > TimeSpan.Zero)
            timeout.CancelAfter(_timeout);
        try
        {
            return endpoint.Transport == TransportKind.Local
                ? await Task.Run(() => DeleteLocalRoot(endpoint.Url, timeout.Token), timeout.Token)
                : await DeleteSshRootAsync(endpoint, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"The deletion of '{endpoint.Url}' did not finish within {_timeout.TotalSeconds:0} seconds.");
        }
    }

    private PurgeResult PurgeLocal(string url, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException("Refused: the local root path is empty.");

        // The guard looks at the real folder: a junction or symbolic link that points at a filesystem root must not pass.
        var root = ResolveLocalRoot(Path.GetFullPath(url));
        if (IsFileSystemRoot(root))
            throw new InvalidOperationException($"Refused: '{url}' is a filesystem root.");
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException($"The local folder '{root}' does not exist.");

        var removed = 0;
        foreach (var entry in Directory.EnumerateFileSystemEntries(root).ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();
            DeleteEntry(entry, cancellationToken);
            removed++;
        }

        _logger.LogInformation("Purged local folder '{Root}': {Removed} entr(y/ies) removed", root, removed);
        return new PurgeResult(root);
    }

    private async Task<PurgeResult> PurgeSshAsync(SessionEndpoint endpoint, CancellationToken cancellationToken)
    {
        var path = endpoint.RemoteDirectory ?? "";
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException($"Refused: the remote root of '{endpoint.Url}' is empty.");

        var server = endpoint.Server!;

        // Step 1: the absolute, symlink-free path on the server (a relative path is relative to the SSH home).
        var resolvedOutput = await RunSshAsync(server, $"cd -P -- {RemotePathArgument(path)} && pwd -P", cancellationToken);
        // Only the "\r" that the forced terminal adds (-tt) is removed: spaces and tabs at the end of a line belong to a
        // folder name ("sync " is not "sync"), and deleting inside the wrong folder is not an option.
        var root = resolvedOutput.Split('\n').Select(l_ => l_.TrimEnd('\r')).LastOrDefault(l_ => !string.IsNullOrWhiteSpace(l_)) ?? "";
        if (!root.StartsWith('/'))
            throw new InvalidOperationException(
                $"'{endpoint.Url}' did not resolve to an absolute POSIX path (got '{root}'): is it a POSIX server?");

        // Step 2: the path guard.
        if (root == "/")
            throw new InvalidOperationException($"Refused: '{endpoint.Url}' resolves to the filesystem root.");

        // Step 3: delete what is inside the root, never the root itself. -xdev: do not cross into other filesystems.
        // Note: a mount point below the root makes find fail on it (exit code != 0): the purge is then partial and the
        // reset is not run — safe for the data, but the session stays halted until the mount point is dealt with.
        await RunSshAsync(server, $"find {ShellQuoting.Quote(root)} -mindepth 1 -xdev -delete", cancellationToken);
        _logger.LogInformation("Purged '{Server}:{Root}' over SSH", server, root);
        return new PurgeResult(root);
    }

    private PurgeResult DeleteLocalRoot(string url, CancellationToken cancellationToken)
    {
        if (!CheckLocalRoot(url, out var root, out var reason))
            throw new InvalidOperationException($"Refused: {reason}.");

        DeleteEntry(root, cancellationToken);
        _logger.LogInformation("Deleted local folder '{Root}' with its content", root);
        return new PurgeResult(root);
    }

    private async Task<PurgeResult> DeleteSshRootAsync(SessionEndpoint endpoint, CancellationToken cancellationToken)
    {
        var server = endpoint.Server!;

        // One call resolves both the physical path of the folder and the physical home folder of the account: the
        // guard needs both. They are the last two non-blank lines (a login script may print before them); the "\r"
        // of the forced terminal is removed, spaces belong to a folder name (see PurgeSshAsync).
        var output = await RunSshAsync(
            server, $"cd -P -- {RemotePathArgument(endpoint.RemoteDirectory ?? "")} && pwd -P && cd -P ~ && pwd -P", cancellationToken);
        var lines = output.Split('\n').Select(l_ => l_.TrimEnd('\r')).Where(l_ => !string.IsNullOrWhiteSpace(l_)).ToList();
        if (lines.Count < 2)
            throw new InvalidOperationException($"Refused: '{endpoint.Url}' could not be resolved on the server.");

        var root = lines[^2];
        var home = lines[^1];
        if (!root.StartsWith('/') || !home.StartsWith('/'))
            throw new InvalidOperationException(
                $"Refused: '{endpoint.Url}' did not resolve to an absolute POSIX path (got '{root}'): is it a POSIX server?");
        if (!IsRemoteRootDeletable(root, home, out var reason))
            throw new InvalidOperationException($"Refused: {reason}.");

        // find -delete removes the root itself last. -xdev: do not cross into other filesystems (see PurgeSshAsync).
        await RunSshAsync(server, $"find {ShellQuoting.Quote(root)} -xdev -delete", cancellationToken);
        _logger.LogInformation("Deleted '{Server}:{Root}' over SSH", server, root);
        return new PurgeResult(root);
    }

    /// <summary>The checks on a local folder; <paramref name="root"/> is its absolute path. The folder must exist,
    /// must not be a link (deleting a link's target would leave the link dangling), and must not contain what the
    /// application or the user cannot lose: see <see cref="IsProtectedLocalFolder"/>.</summary>
    private static bool CheckLocalRoot(string url, out string root, out string reason)
    {
        root = "";
        reason = "";
        var expanded = Environment.ExpandEnvironmentVariables(url).Trim();
        if (expanded.Length == 0)
        {
            reason = "the local folder path is empty";
            return false;
        }

        if (expanded.Contains('%', StringComparison.Ordinal))
        {
            reason = $"'{url}' contains an environment variable that is not defined";
            return false;
        }

        if (!Path.IsPathFullyQualified(expanded))
        {
            reason = $"'{url}' is not an absolute path";
            return false;
        }

        // Spellings of a local path that the name comparison of the guard cannot tell from the usual one: device
        // paths (\\?\C:\...), an alternate data stream suffix (C:\Users\me::$INDEX_ALLOCATION), and a UNC path to
        // this very machine (\\localhost\C$\Users\me). A UNC path to another machine is accepted.
        if (expanded.StartsWith(@"\\?\", StringComparison.Ordinal) || expanded.StartsWith(@"\\.\", StringComparison.Ordinal)
            || (expanded.Length > 2 && expanded.IndexOf(':', 2) >= 0) || IsUncPathToThisMachine(expanded))
        {
            reason = $"'{url}' is written in a form that cannot be checked safely (device path, stream or local UNC path)";
            return false;
        }

        // The trailing separator is removed: "lnk/" would otherwise be read as the folder the link points at.
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(expanded));
        if (IsFileSystemRoot(fullPath))
        {
            reason = $"'{url}' is a filesystem root";
            return false;
        }

        // 8.3 short names (PROGRA~1) are not expanded by GetFullPath: the guard compares names, so it could not tell
        // that "C:\Users\TPAREN~1" is the user folder.
        if (ShortNameSegmentRegex().IsMatch(fullPath))
        {
            reason = $"'{url}' uses a short (8.3) folder name: write the full name";
            return false;
        }

        if (!Directory.Exists(fullPath))
        {
            reason = $"the folder '{fullPath}' does not exist";
            return false;
        }

        if (new DirectoryInfo(fullPath).Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            reason = $"'{fullPath}' is a symbolic link or a junction";
            return false;
        }

        // The guard looks at the real folder: a link or junction in a parent ("C:\lnk\Users" with C:\lnk pointing at
        // C:\) must not hide a protected folder, and the physical path is also the one that gets deleted.
        root = Path.Combine(ResolvePhysicalPath(Path.GetDirectoryName(fullPath)!), Path.GetFileName(fullPath));
        if (IsFileSystemRoot(root))
        {
            reason = $"'{url}' is a filesystem root";
            return false;
        }

        // A junction whose target is stored with a short name leads to a physical path that has one as well.
        if (ShortNameSegmentRegex().IsMatch(root))
        {
            reason = $"'{root}' (the real path of '{url}') uses a short (8.3) folder name";
            return false;
        }

        if (IsProtectedLocalFolder(root))
        {
            reason = $"'{root}' is, or contains, your user folder, a system folder or the folder MutagenMon runs from";
            return false;
        }

        return true;
    }

    /// <summary>True when deleting <paramref name="folder"/> would delete the user profile, the Windows or Program
    /// Files folders, or the folder the application runs from (which holds the sessions file): the folder is one of
    /// them, or one of their parents.</summary>
    internal static bool IsProtectedLocalFolder(string folder)
    {
        string?[] protectedFolders =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppContext.BaseDirectory,
        ];
        return protectedFolders.Any(p_ => !string.IsNullOrWhiteSpace(p_)
            && (IsSameOrAncestor(folder, p_) || IsSameOrAncestor(folder, ResolvePhysicalPath(p_))));
    }

    // Matches a Windows 8.3 short name segment, e.g. "PROGRA~1" or "TPAREN~1.TXT": up to 6 characters, "~", digits, and
    // an optional extension of up to 3 characters. The whole segment is matched, between two directory separators or at
    // the end of the path. No capture groups are used.
    [GeneratedRegex(@"(^|[\\/])[^\\/.]{1,6}~\d+(\.[^\\/.]{0,3})?($|[\\/])")]
    private static partial Regex ShortNameSegmentRegex();

    /// <summary>True for <c>\\host\share\...</c> where host is this machine (its name, localhost, a loopback
    /// address or ".").</summary>
    private static bool IsUncPathToThisMachine(string path)
    {
        if (!path.StartsWith(@"\\", StringComparison.Ordinal))
            return false;

        var host = path[2..].Split('\\', '/')[0];
        return host is "." or "localhost" or "::1" or "[::1]" || host.StartsWith("127.", StringComparison.Ordinal)
            || string.Equals(host, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
    }

    private const int MaxLinkDepth = 40;

    /// <summary>The path with every link or junction on the way replaced by its final target, component by
    /// component, the target itself being resolved the same way (a chain of links, or a link in the parent of a
    /// target). Two spellings of the same physical folder then compare equal. Throws <see cref="IOException"/>
    /// beyond <see cref="MaxLinkDepth"/> nested links (a loop). A drive created with <c>subst</c> is not
    /// resolved.</summary>
    internal static string ResolvePhysicalPath(string path, int depth = 0)
    {
        if (depth > MaxLinkDepth)
            throw new IOException($"Too many nested links while resolving '{path}'.");

        var fullPath = Path.GetFullPath(path);
        var current = Path.GetPathRoot(fullPath) ?? "";
        foreach (var segment in fullPath[current.Length..].Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (segment.Length == 0)
                continue;
            current = Path.Combine(current, segment);
            try
            {
                if (new DirectoryInfo(current).ResolveLinkTarget(returnFinalTarget: true) is { } target)
                    current = ResolvePhysicalPath(target.FullName, depth + 1);
            }
            catch (DirectoryNotFoundException)
            {
                // A component that does not exist is not a link: the name is kept as it is.
            }
        }

        return current;
    }

    /// <summary>True when <paramref name="descendant"/> is <paramref name="ancestor"/> or lies below it.</summary>
    internal static bool IsSameOrAncestor(string ancestor, string descendant)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var ancestorPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ancestor));
        var descendantPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(descendant));
        return descendantPath.Equals(ancestorPath, comparison)
            || descendantPath.StartsWith(ancestorPath + Path.DirectorySeparatorChar, comparison);
    }

    /// <summary>The checks on a remote path as written on the session, before any server call: it must name a
    /// folder, not the account's home (<c>~</c>, <c>.</c>, an empty path) or a parent folder (<c>..</c>).</summary>
    private static bool CheckRemotePath(string path, out string reason)
    {
        reason = "";
        // The resolved path comes back as lines of text: a name with a line break could shift them.
        if (path.Contains('\n') || path.Contains('\r'))
        {
            reason = "the remote path contains a line break";
            return false;
        }

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.All(s_ => s_ is "~" or "." or ".."))
        {
            reason = $"'{path}' is the home folder of the SSH account or one of its parents";
            return false;
        }

        if (path.StartsWith('/') && segments.Length < 2)
        {
            reason = $"'{path}' is a top-level folder of the server";
            return false;
        }

        return true;
    }

    /// <summary>The checks on the physical path of a remote folder, once the server resolved it: not the
    /// filesystem root, not a top-level folder, and neither the home folder of the SSH account nor one of its
    /// parents.</summary>
    internal static bool IsRemoteRootDeletable(string root, string home, out string reason)
    {
        reason = "";
        var segments = root.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
        {
            reason = $"'{root}' is the filesystem root or a top-level folder of the server";
            return false;
        }

        var homePath = home.TrimEnd('/');
        var rootPath = root.TrimEnd('/');
        if (homePath == rootPath || homePath.StartsWith(rootPath + "/", StringComparison.Ordinal))
        {
            reason = $"'{root}' is the home folder of the SSH account or one of its parents";
            return false;
        }

        return true;
    }

    /// <summary>The final target when <paramref name="fullPath"/> is a symbolic
    /// link or a junction, otherwise the path itself.</summary>
    private static string ResolveLocalRoot(string fullPath)
    {
        try
        {
            return new DirectoryInfo(fullPath).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? fullPath;
        }
        catch (IOException)
        {
            return fullPath; // not a link, or a path that does not exist (reported later)
        }
    }

    /// <summary>True for an empty path or a root such as <c>/</c>, <c>C:\</c>
    /// or a UNC share root.</summary>
    internal static bool IsFileSystemRoot(string fullPath)
    {
        var root = Path.GetPathRoot(fullPath);
        return string.IsNullOrEmpty(root)
            || string.Equals(
                Path.TrimEndingDirectorySeparator(fullPath), Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The remote path as one shell word. A leading <c>~</c> stays
    /// unquoted so the remote shell still expands it; everything else is
    /// quoted (<see cref="ShellQuoting.Quote"/>).</summary>
    internal static string RemotePathArgument(string path)
    {
        if (path == "~")
            return "~";
        return path.StartsWith("~/", StringComparison.Ordinal) ? "~/" + ShellQuoting.Quote(path[2..]) : ShellQuoting.Quote(path);
    }

    private static void DeleteEntry(string path, CancellationToken cancellationToken)
    {
        var attributes = File.GetAttributes(path);
        if (attributes.HasFlag(FileAttributes.Directory))
        {
            if (attributes.HasFlag(FileAttributes.ReparsePoint))
                Directory.Delete(path); // a directory symlink or junction: removed as a link, never followed
            else
                DeleteDirectoryTree(path, attributes, cancellationToken);
            return;
        }

        if (attributes.HasFlag(FileAttributes.ReadOnly))
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        File.Delete(path);
    }

    /// <summary>Deletes a real directory entry by entry (not with a recursive
    /// <c>Directory.Delete</c>), so the cancellation is honoured inside a big
    /// sub-folder, links are never followed and read-only files or folders
    /// do not block it.</summary>
    private static void DeleteDirectoryTree(string path, FileAttributes attributes, CancellationToken cancellationToken)
    {
        foreach (var child in Directory.EnumerateFileSystemEntries(path).ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();
            DeleteEntry(child, cancellationToken);
        }

        if (attributes.HasFlag(FileAttributes.ReadOnly))
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        Directory.Delete(path);
    }

    /// <summary>Runs one remote command through ssh and returns its standard
    /// output; throws when ssh exits with a non-zero code. The same
    /// invocation as the conflict file operations: <c>--</c> ends option
    /// parsing, so a host value cannot be read as an ssh option. A terminal is
    /// forced (<c>-tt</c>) on purpose: without one, killing the local ssh
    /// process only closes the channel, and a remote <c>find -delete</c> — which
    /// writes nothing — would never notice and would go on deleting; with
    /// one, the disconnection hangs the remote process up (SIGHUP). When the
    /// call is cancelled (timeout included) the ssh process is killed.</summary>
    protected virtual async Task<string> RunSshAsync(string server, string remoteCommand, CancellationToken cancellationToken)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _sshPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-tt");
        psi.ArgumentList.Add("--");
        psi.ArgumentList.Add(server);
        psi.ArgumentList.Add(remoteCommand);

        _logger.LogDebug("Invoking '{SshPath} {Server} {Command}'", _sshPath, server, remoteCommand);

        using var process = new Process { StartInfo = psi };
        process.Start();
        try
        {
            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            var stdout = await stdoutTask;
            var stderr = await stderrTask;

            if (process.ExitCode != 0)
                throw new InvalidOperationException($"'{_sshPath} {server} {remoteCommand}' exited with code {process.ExitCode}: {stdout}{stderr}");

            return stdout;
        }
        catch (OperationCanceledException)
        {
            KillQuietly(process);
            throw;
        }
    }

    private static void KillQuietly(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // Already gone: nothing left to stop.
        }
    }
}
