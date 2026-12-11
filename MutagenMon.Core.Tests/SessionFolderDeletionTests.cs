using MutagenMon.Core.Mutagen;
using MutagenMon.Core.Sessions;
using Xunit;

namespace MutagenMon.Core.Tests;

/// <summary>FR-68.1/FR-68.2: what the Delete dialog offers for a session, and the warnings about its sync state.</summary>
public class SessionFolderDeletionTests
{
    private static ParsedSessionStatus Status(string status, bool hasProblems = false, bool hasConflicts = false) =>
        new("s", "id", status, IsDuplicate: false, hasProblems, hasConflicts, Alpha: null, Beta: null);

    [Fact]
    public void BothSidesAreDescribedFromTheSessionLine()
    {
        var local = Path.Combine(Path.GetTempPath(), $"mutagenmon-describe-{Guid.NewGuid():N}");
        Directory.CreateDirectory(local);
        try
        {
            var choices = SessionFolderDeletion.Describe($"mutagen sync create \"{local}\" robbie:sources/temp --name=alpha-beta", []);

            Assert.Equal(["Alpha", "Beta"], choices.Select(c_ => c_.Side));
            Assert.Equal(TransportKind.Local, choices[0].Endpoint.Transport);
            Assert.True(choices[0].CanDelete);
            Assert.Equal(TransportKind.Ssh, choices[1].Endpoint.Transport);
            Assert.Equal("robbie", choices[1].Endpoint.Server);
            Assert.True(choices[1].CanDelete);
        }
        finally
        {
            Directory.Delete(local);
        }
    }

    [Fact]
    public void ARefusedSideCarriesItsReason()
    {
        var choices = SessionFolderDeletion.Describe("mutagen sync create robbie:~ robbie:/data --name=x", []);

        Assert.All(choices, c_ => Assert.False(c_.CanDelete));
        Assert.All(choices, c_ => Assert.False(string.IsNullOrWhiteSpace(c_.RefusalReason)));
    }

    [Fact]
    public void ALineWithoutFoldersRefusesBothSides()
    {
        var choices = SessionFolderDeletion.Describe("mutagen sync create --name=x", []);

        Assert.Equal(2, choices.Count);
        Assert.All(choices, c_ => Assert.False(c_.CanDelete));
    }

    [Fact]
    public void AHealthySessionHasNoWarning()
    {
        Assert.Empty(SessionFolderDeletion.SyncStateWarnings(Status("Watching for changes")));
    }

    [Fact]
    public void AnUnreportedSessionHasAWarning()
    {
        Assert.Single(SessionFolderDeletion.SyncStateWarnings(null));
    }

    [Fact]
    public void ConflictsProblemsAndAnotherStatusEachHaveAWarning()
    {
        var warnings = SessionFolderDeletion.SyncStateWarnings(Status("Scanning files", hasProblems: true, hasConflicts: true));

        Assert.Equal(3, warnings.Count);
        Assert.Contains(warnings, w_ => w_.Contains("conflicts"));
        Assert.Contains(warnings, w_ => w_.Contains("problems"));
        Assert.Contains(warnings, w_ => w_.Contains("Scanning files"));
    }

    private static SessionDefinition Session(string name, string alpha, string beta) =>
        new(name, $"mutagen sync create \"{alpha}\" \"{beta}\" --name={name}");

    [Fact]
    public void ASideSharedWithAnotherSessionIsRefused()
    {
        var local = Path.Combine(Path.GetTempPath(), $"mutagenmon-shared-{Guid.NewGuid():N}");
        Directory.CreateDirectory(local);
        try
        {
            // "hub": the same local folder is also synchronized with another server by another session.
            var others = new[] { Session("hub", local, "other:data/x") };

            var choices = SessionFolderDeletion.Describe($"mutagen sync create \"{local}\" robbie:sources/temp --name=mine", others);

            Assert.False(choices[0].CanDelete);
            Assert.Contains("'hub'", choices[0].RefusalReason);
            Assert.True(choices[1].CanDelete);
        }
        finally
        {
            Directory.Delete(local);
        }
    }

    [Theory]
    [InlineData("robbie:sources/temp", "robbie:sources/temp", true)]
    [InlineData("robbie:sources/temp", "robbie:~/sources/temp", true)]
    [InlineData("robbie:sources/temp", "robbie:sources/temp/sub", true)]
    [InlineData("robbie:sources/temp/sub", "robbie:sources", true)]
    [InlineData("robbie:sources/temp", "ROBBIE:sources/temp", true)]
    [InlineData("robbie:sources/temp", "robbie:sources/temp2", false)]
    [InlineData("robbie:sources/temp", "tparent@robbie:sources/temp", true)]
    [InlineData("tparent@robbie:sources/temp", "other@robbie:sources/temp", true)]
    [InlineData("robbie:sources/temp", "robbie:./sources/temp", true)]
    [InlineData("robbie:sources/temp", "robbie:../x", true)]
    [InlineData("robbie:sources/temp", "robbie:/home/tparent/sources/temp", true)]
    [InlineData("robbie:sources/temp", "robbie:/home/tparent/sources", true)]
    [InlineData("robbie:sources/temp/sub", "robbie:/home/tparent/sources/temp", true)]
    [InlineData("robbie:sources/temp", "robbie:/srv/other", false)]
    [InlineData("robbie:/srv/a", "robbie:/srv/b", false)]
    [InlineData("robbie:sources/temp", "other:sources/temp", false)]
    public void RemoteFoldersOverlapWhenTheSameOrNested(string first, string second, bool expected)
    {
        Assert.Equal(expected, SessionFolderDeletion.Overlaps(SessionEndpoint.FromUrl(first), SessionEndpoint.FromUrl(second)));
    }

    [Fact]
    public void LocalFoldersOverlapThroughALink()
    {
        var target = Path.Combine(Path.GetTempPath(), $"mutagenmon-overlaplink-target-{Guid.NewGuid():N}");
        var link = Path.Combine(Path.GetTempPath(), $"mutagenmon-overlaplink-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(target, "sub"));
        try
        {
            try
            {
                Directory.CreateSymbolicLink(link, target);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return; // creating a symbolic link needs a privilege on Windows
            }

            // "link/sub" and "target/sub" are the same physical folder, spelled differently.
            Assert.True(SessionFolderDeletion.Overlaps(
                SessionEndpoint.FromUrl(Path.Combine(link, "sub")), SessionEndpoint.FromUrl(Path.Combine(target, "sub"))));
        }
        finally
        {
            if (Directory.Exists(link))
                Directory.Delete(link);
            Directory.Delete(target, recursive: true);
        }
    }

    [Fact]
    public void AnOverlappingSessionIsFoundByName()
    {
        var others = new[] { Session("hub", "robbie:sources/temp", "elsewhere:x") };

        Assert.Equal("hub", SessionFolderDeletion.FindOverlappingSession(SessionEndpoint.FromUrl("tparent@robbie:sources/temp"), others));
        Assert.Null(SessionFolderDeletion.FindOverlappingSession(SessionEndpoint.FromUrl("robbie:sources/other"), others));
    }

    [Fact]
    public void LocalFoldersOverlapWhenTheSameOrNested()
    {
        var root = Path.Combine(Path.GetTempPath(), "mutagenmon-overlap");

        Assert.True(SessionFolderDeletion.Overlaps(SessionEndpoint.FromUrl(root), SessionEndpoint.FromUrl(Path.Combine(root, "sub"))));
        Assert.True(SessionFolderDeletion.Overlaps(SessionEndpoint.FromUrl(Path.Combine(root, "sub")), SessionEndpoint.FromUrl(root)));
        Assert.False(SessionFolderDeletion.Overlaps(SessionEndpoint.FromUrl(root), SessionEndpoint.FromUrl(root + "2")));
        Assert.False(SessionFolderDeletion.Overlaps(SessionEndpoint.FromUrl(root), SessionEndpoint.FromUrl("robbie:" + root)));
    }
}
