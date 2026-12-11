using MutagenMon.Core.Mutagen;
using MutagenMon.Core.Recovery;

namespace MutagenMon.Core.Sessions;

/// <summary>One side of a session, as offered by the Delete dialog (FR-68.1). <paramref name="RefusalReason"/> is
/// null when the folder can be deleted with the session, otherwise the reason shown next to the disabled
/// checkbox (a lower-case fragment, completed by the caller: "Cannot delete: ...").</summary>
public sealed record SessionFolderChoice(string Side, SessionEndpoint Endpoint, string? RefusalReason)
{
    public bool CanDelete => RefusalReason is null;
}

/// <summary>
/// The Core half of "also delete the folders when a session is deleted" (FR-68): what the dialog offers for a
/// session, and the warnings about its synchronization state. The deletion itself is
/// <see cref="EndpointPurger.DeleteRootAsync"/>, run by the caller once the session is terminated and its line
/// removed.
/// </summary>
public static class SessionFolderDeletion
{
    /// <summary>FR-68.1/FR-68.3: the alpha and beta folders of the session whose line is
    /// <paramref name="rawCreateCommand"/>, each with the reason it cannot be deleted, if any. The folders are
    /// read from the line (the file is the source of truth, FR-1.1), so they are known even when the session is not
    /// running. A line that cannot be read refuses both sides. <paramref name="otherSessions"/> are all the other
    /// definitions (a duplicate name included): a side that is, contains or lies inside a folder of one of them is
    /// refused, because that other session would see the deletion and propagate it to its own other side.</summary>
    public static IReadOnlyList<SessionFolderChoice> Describe(string rawCreateCommand, IEnumerable<SessionDefinition> otherSessions)
    {
        SessionCommandLine line;
        try
        {
            line = SessionCommandLineParser.Parse(rawCreateCommand);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidOperationException)
        {
            return [Unreadable("Alpha"), Unreadable("Beta")];
        }

        var others = otherSessions.ToList();
        return [DescribeSide("Alpha", line.Alpha, others), DescribeSide("Beta", line.Beta, others)];
    }

    /// <summary>FR-68.2: what makes deleting a folder risky because the session was not in sync, in the words of
    /// the dialog. Empty when the session reports "Watching for changes" with no conflict and no problem. A session
    /// that Mutagen does not report (<paramref name="status"/> null) is not known to be in sync either.</summary>
    public static IReadOnlyList<string> SyncStateWarnings(ParsedSessionStatus? status)
    {
        if (status is null)
            return ["Mutagen does not report this session (it may not be running): its folders may hold changes that were never synchronized."];

        var warnings = new List<string>();
        if (status.HasConflicts)
            warnings.Add("The session has unresolved conflicts: the two folders differ.");
        if (status.HasProblems)
            warnings.Add("The session reports problems: the two folders may differ.");
        if (!status.Status.Trim().Trim('[', ']').StartsWith("Watching for changes", StringComparison.OrdinalIgnoreCase))
            warnings.Add($"The session status is '{status.Status}', not 'Watching for changes': the two folders may differ.");
        return warnings;
    }

    private static SessionFolderChoice DescribeSide(string side, string url, IReadOnlyList<SessionDefinition> others)
    {
        if (string.IsNullOrWhiteSpace(url))
            return Unreadable(side);

        var endpoint = SessionEndpoint.FromUrl(url);
        if (!EndpointPurger.CanDeleteRoot(endpoint, out var reason))
            return new SessionFolderChoice(side, endpoint, reason);

        var sharedWith = FindOverlappingSession(endpoint, others);
        return new SessionFolderChoice(side, endpoint, sharedWith is null ? null : $"it overlaps a folder of the session '{sharedWith}'");
    }

    /// <summary>The name of the first of <paramref name="sessions"/> that has a folder overlapping
    /// <paramref name="endpoint"/> (see <see cref="Overlaps"/>), or null. Used when the dialog is built and again
    /// just before a folder is deleted, on the definitions re-read from the file.</summary>
    public static string? FindOverlappingSession(SessionEndpoint endpoint, IEnumerable<SessionDefinition> sessions) =>
        sessions.SelectMany(OtherEndpoints).FirstOrDefault(o_ => Overlaps(endpoint, o_.Endpoint)).SessionName;

    /// <summary>The endpoints of another session; a line that cannot be read has none.</summary>
    private static IEnumerable<(string SessionName, SessionEndpoint Endpoint)> OtherEndpoints(SessionDefinition session)
    {
        SessionCommandLine line;
        try
        {
            line = SessionCommandLineParser.Parse(session.RawCreateCommand);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidOperationException)
        {
            yield break;
        }

        foreach (var url in new[] { line.Alpha, line.Beta })
            if (!string.IsNullOrWhiteSpace(url))
                yield return (session.Name, SessionEndpoint.FromUrl(url));
    }

    /// <summary>True when the two folders are the same, or one lies inside the other — or when that cannot be told:
    /// the check is deliberately conservative, refusing too much is acceptable, missing an overlap is not.
    /// Local folders are compared as written and as physical paths (links and junctions resolved). SSH folders are
    /// compared when their host is the same (the user name before the "@" and the case are ignored), by path
    /// segments, with "." dropped; a path with ".." cannot be compared. A path relative to the home folder
    /// (<c>sources/x</c>, <c>~/sources/x</c>) against an absolute one can only be compared without knowing the
    /// home folder, so any run of the absolute path that matches the start of the relative one counts. Folders on
    /// different transports never overlap as far as can be told.</summary>
    internal static bool Overlaps(SessionEndpoint first, SessionEndpoint second)
    {
        if (first.Transport != second.Transport)
            return false;

        return first.Transport == TransportKind.Local ? LocalOverlaps(first.Url, second.Url) : RemoteOverlaps(first, second);
    }

    private static bool LocalOverlaps(string first, string second)
    {
        try
        {
            var firstPath = Path.GetFullPath(Environment.ExpandEnvironmentVariables(first));
            var secondPath = Path.GetFullPath(Environment.ExpandEnvironmentVariables(second));
            if (IsNestedOrSame(firstPath, secondPath))
                return true;

            return IsNestedOrSame(EndpointPurger.ResolvePhysicalPath(firstPath), EndpointPurger.ResolvePhysicalPath(secondPath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return true; // cannot be compared: assume they overlap
        }
    }

    private static bool IsNestedOrSame(string first, string second) =>
        EndpointPurger.IsSameOrAncestor(first, second) || EndpointPurger.IsSameOrAncestor(second, first);

    private static bool RemoteOverlaps(SessionEndpoint first, SessionEndpoint second)
    {
        if (!string.Equals(HostOf(first.Server), HostOf(second.Server), StringComparison.OrdinalIgnoreCase))
            return false;

        var firstSegments = RemoteSegments(first.RemoteDirectory ?? "", out var firstAbsolute, out var firstUnknown);
        var secondSegments = RemoteSegments(second.RemoteDirectory ?? "", out var secondAbsolute, out var secondUnknown);
        if (firstUnknown || secondUnknown)
            return true;

        if (firstAbsolute == secondAbsolute)
            return StartsWithEachOther(firstSegments, secondSegments);

        var (absolute, relative) = firstAbsolute ? (firstSegments, secondSegments) : (secondSegments, firstSegments);
        for (var start = 0; start < absolute.Count; start++)
            if (StartsWithEachOther(absolute.Skip(start).ToList(), relative))
                return true;
        return false;
    }

    /// <summary>True when the shorter of the two lists is the start of the longer one.</summary>
    private static bool StartsWithEachOther(IReadOnlyList<string> first, IReadOnlyList<string> second)
    {
        var shorter = Math.Min(first.Count, second.Count);
        return first.Take(shorter).SequenceEqual(second.Take(shorter));
    }

    private static string HostOf(string? server) => server is null ? "" : server[(server.LastIndexOf('@') + 1)..];

    /// <summary>The segments of a remote path without "." and without the leading "~". <paramref name="unknown"/>
    /// is true for a path with "..", which cannot be compared.</summary>
    private static List<string> RemoteSegments(string path, out bool absolute, out bool unknown)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(s_ => s_ != ".").ToList();
        absolute = path.StartsWith('/');
        unknown = segments.Contains("..");
        if (!absolute && segments.Count > 0 && segments[0] == "~")
            segments.RemoveAt(0);
        return segments;
    }

    private static SessionFolderChoice Unreadable(string side) =>
        new(side, new SessionEndpoint("", TransportKind.Local, null, null), "the session line does not give this folder");
}
