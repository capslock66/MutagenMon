using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MutagenMon.Core.Configuration;
using MutagenMon.Core.Mutagen;
using MutagenMon.Core.Recovery;
using Xunit;

namespace MutagenMon.Core.Tests;

/// <summary>FR-68.3/FR-68.4: deleting the folder of an endpoint itself, with the guard that goes with it.</summary>
public class EndpointPurgerDeleteRootTests
{
    private sealed class FakeSshPurger()
        : EndpointPurger(Options.Create(new MutagenMonOptions { ScriptTimeoutSeconds = 300 }), NullLogger<EndpointPurger>.Instance)
    {
        public readonly List<(string Server, string Command)> Calls = new();
        public Func<string, string> Responder = _ => "";

        protected override Task<string> RunSshAsync(string server, string remoteCommand, CancellationToken cancellationToken)
        {
            Calls.Add((server, remoteCommand));
            return Task.FromResult(Responder(remoteCommand));
        }
    }

    private static EndpointPurger NewPurger() =>
        new(Options.Create(new MutagenMonOptions { ScriptTimeoutSeconds = 300 }), NullLogger<EndpointPurger>.Instance);

    private static SessionEndpoint Ssh(string url) => SessionEndpoint.FromUrl(url);

    private static SessionEndpoint Local(string path) => new(path, TransportKind.Local, null, null);

    private static string NewTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mutagenmon-deleteroot-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    // ---------------------------------------------------------------- local folder

    [Fact]
    public async Task ALocalFolderIsDeletedWithItsContent()
    {
        var root = NewTempDirectory();
        Directory.CreateDirectory(Path.Combine(root, "sub", "deeper"));
        File.WriteAllText(Path.Combine(root, "a.txt"), "a");
        File.WriteAllText(Path.Combine(root, "sub", "deeper", "b.txt"), "b");
        var readOnly = Path.Combine(root, "sub", "readonly.txt");
        File.WriteAllText(readOnly, "r");
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);

        var result = await NewPurger().DeleteRootAsync(Local(root), CancellationToken.None);

        Assert.False(Directory.Exists(root));
        Assert.Equal(root, result.ResolvedRoot);
    }

    [Fact]
    public void ALocalFolderThatDoesNotExistIsRefused()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"mutagenmon-missing-{Guid.NewGuid():N}");

        Assert.False(EndpointPurger.CanDeleteRoot(Local(missing), out var reason));
        Assert.Contains("does not exist", reason);
    }

    [Fact]
    public void ARelativeLocalPathIsRefused()
    {
        Assert.False(EndpointPurger.CanDeleteRoot(Local("sources/temp"), out var reason));
        Assert.Contains("not an absolute path", reason);
    }

    [Fact]
    public void AFilesystemRootIsRefused()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;

        Assert.False(EndpointPurger.CanDeleteRoot(Local(root), out var reason));
        Assert.Contains("filesystem root", reason);
    }

    [Fact]
    public void TheUserFolderAndItsParentAreRefused()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.False(string.IsNullOrEmpty(profile));

        Assert.False(EndpointPurger.CanDeleteRoot(Local(profile), out _));
        Assert.False(EndpointPurger.CanDeleteRoot(Local(Path.GetDirectoryName(profile)!), out _));
    }

    [Fact]
    public void TheFolderTheApplicationRunsFromIsRefused()
    {
        Assert.False(EndpointPurger.CanDeleteRoot(Local(AppContext.BaseDirectory), out var reason));
        Assert.Contains("MutagenMon runs from", reason);
    }

    [Fact]
    public void AFolderBelowTheUserFolderIsNotProtected()
    {
        // The guard refuses the user folder and its parents, not what is inside it.
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.False(EndpointPurger.IsProtectedLocalFolder(Path.Combine(profile, "sources", "temp")));
    }

    [Fact]
    public void ALocalLinkIsRefused()
    {
        var target = NewTempDirectory();
        var link = Path.Combine(Path.GetTempPath(), $"mutagenmon-link-{Guid.NewGuid():N}");
        try
        {
            try
            {
                Directory.CreateSymbolicLink(link, target);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return; // creating a symbolic link needs a privilege on Windows: nothing to check there
            }

            Assert.False(EndpointPurger.CanDeleteRoot(Local(link), out var reason));
            Assert.Contains("symbolic link", reason);
        }
        finally
        {
            if (Directory.Exists(link))
                Directory.Delete(link);
            Directory.Delete(target, recursive: true);
        }
    }

    [Fact]
    public async Task ALinkInAParentIsResolvedBeforeTheGuardAndTheDeletion()
    {
        // lnk -> target: "lnk/inner" is the physical folder "target/inner", which is what gets deleted.
        var target = NewTempDirectory();
        var inner = Path.Combine(target, "inner");
        Directory.CreateDirectory(inner);
        File.WriteAllText(Path.Combine(inner, "a.txt"), "a");
        var link = Path.Combine(Path.GetTempPath(), $"mutagenmon-parentlink-{Guid.NewGuid():N}");
        try
        {
            if (!TryCreateLink(link, target))
                return;

            var result = await NewPurger().DeleteRootAsync(Local(Path.Combine(link, "inner")), CancellationToken.None);

            Assert.False(Directory.Exists(inner));
            Assert.Equal(Path.GetFullPath(inner), Path.GetFullPath(result.ResolvedRoot));
        }
        finally
        {
            DeleteLinkAndTarget(link, target);
        }
    }

    [Fact]
    public void ALinkInAParentCannotHideTheUserFolder()
    {
        // lnk -> parent of the profile: "lnk/<profile name>" lexically differs from the profile but is the same folder.
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var profileParent = Path.GetDirectoryName(profile)!;
        var link = Path.Combine(Path.GetTempPath(), $"mutagenmon-profilelink-{Guid.NewGuid():N}");
        try
        {
            if (!TryCreateLink(link, profileParent))
                return;

            Assert.False(EndpointPurger.CanDeleteRoot(Local(Path.Combine(link, Path.GetFileName(profile))), out var reason));
            Assert.Contains("your user folder", reason);
        }
        finally
        {
            DeleteLinkAndTarget(link, null);
        }
    }

    [Theory]
    [InlineData(@"C:\Users\TPAREN~1")]
    [InlineData(@"C:\PROGRA~1\app")]
    public void AShortNameIsRefusedOnWindowsPaths(string path)
    {
        if (!OperatingSystem.IsWindows())
            return; // a drive path is not absolute elsewhere: the refusal is then another one, tested above

        Assert.False(EndpointPurger.CanDeleteRoot(Local(path), out var reason));
        Assert.Contains("8.3", reason);
    }

    private static bool TryCreateLink(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false; // creating a symbolic link needs a privilege on Windows: nothing to check there
        }
    }

    private static void DeleteLinkAndTarget(string link, string? target)
    {
        if (Directory.Exists(link))
            Directory.Delete(link);
        if (target is not null && Directory.Exists(target))
            Directory.Delete(target, recursive: true);
    }

    [Fact]
    public void ALinkWrittenWithATrailingSeparatorIsStillRefused()
    {
        var target = NewTempDirectory();
        var link = Path.Combine(Path.GetTempPath(), $"mutagenmon-slashlink-{Guid.NewGuid():N}");
        try
        {
            if (!TryCreateLink(link, target))
                return;

            Assert.False(EndpointPurger.CanDeleteRoot(Local(link + Path.DirectorySeparatorChar), out var reason));
            Assert.Contains("symbolic link", reason);
        }
        finally
        {
            DeleteLinkAndTarget(link, target);
        }
    }

    [Fact]
    public void AChainOfLinksIsResolvedToTheFinalFolder()
    {
        var target = NewTempDirectory();
        var firstLink = Path.Combine(Path.GetTempPath(), $"mutagenmon-chain1-{Guid.NewGuid():N}");
        var secondLink = Path.Combine(Path.GetTempPath(), $"mutagenmon-chain2-{Guid.NewGuid():N}");
        try
        {
            if (!TryCreateLink(firstLink, target) || !TryCreateLink(secondLink, firstLink))
                return;

            Assert.Equal(
                Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar),
                EndpointPurger.ResolvePhysicalPath(secondLink).TrimEnd(Path.DirectorySeparatorChar));
        }
        finally
        {
            DeleteLinkAndTarget(secondLink, null);
            DeleteLinkAndTarget(firstLink, target);
        }
    }

    [Theory]
    [InlineData("robbie:sources/a\nb")]
    [InlineData("robbie:sources/a\rb")]
    public void ARemotePathWithALineBreakIsRefused(string url)
    {
        Assert.False(EndpointPurger.CanDeleteRoot(Ssh(url), out var reason));
        Assert.Contains("line break", reason);
    }

    [Theory]
    [InlineData(@"\\?\C:\Users\me\x")]
    [InlineData(@"\\localhost\C$\Users\me\x")]
    [InlineData(@"C:\Users\me\x::$INDEX_ALLOCATION")]
    public void AnUncheckableSpellingOfALocalPathIsRefused(string path)
    {
        // These spellings are only meaningful on Windows; elsewhere the path is simply not absolute or not found.
        Assert.False(EndpointPurger.CanDeleteRoot(Local(path), out _));
    }

    [Fact]
    public async Task DeletingARefusedLocalFolderThrowsAndDeletesNothing()
    {
        var root = NewTempDirectory();
        try
        {
            File.WriteAllText(Path.Combine(root, "keep.txt"), "x");

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => NewPurger().DeleteRootAsync(Local(Path.GetPathRoot(root)!), CancellationToken.None));

            Assert.True(File.Exists(Path.Combine(root, "keep.txt")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // ---------------------------------------------------------------- SSH folder (static guard)

    [Fact]
    public void ARelativeSshFolderIsAccepted()
    {
        Assert.True(EndpointPurger.CanDeleteRoot(Ssh("robbie:sources/temp"), out _));
        Assert.True(EndpointPurger.CanDeleteRoot(Ssh("user@robbie:/srv/data/temp"), out _));
    }

    [Theory]
    [InlineData("robbie:")]
    [InlineData("robbie:~")]
    [InlineData("robbie:~/")]
    [InlineData("robbie:.")]
    [InlineData("robbie:../..")]
    [InlineData("robbie:/")]
    [InlineData("robbie:/data")]
    public void AnSshPathThatIsTheHomeOrATopLevelFolderIsRefused(string url)
    {
        Assert.False(EndpointPurger.CanDeleteRoot(Ssh(url), out var reason));
        Assert.NotEmpty(reason);
    }

    [Fact]
    public void ADockerEndpointIsRefused()
    {
        var endpoint = new SessionEndpoint("docker://container/path", TransportKind.Ssh, "docker", "//container/path");

        Assert.False(EndpointPurger.CanDeleteRoot(endpoint, out var reason));
        Assert.Contains("SSH", reason);
    }

    // ---------------------------------------------------------------- SSH folder (execution)

    [Fact]
    public async Task AnSshFolderIsResolvedThenDeletedWithFind()
    {
        var purger = new FakeSshPurger { Responder = c_ => c_.StartsWith("cd -P", StringComparison.Ordinal) ? "/home/u/sources/temp\n/home/u\n" : "" };

        var result = await purger.DeleteRootAsync(Ssh("robbie:sources/temp"), CancellationToken.None);

        Assert.Equal("/home/u/sources/temp", result.ResolvedRoot);
        Assert.Equal(2, purger.Calls.Count);
        Assert.Equal("cd -P -- 'sources/temp' && pwd -P && cd -P ~ && pwd -P", purger.Calls[0].Command);
        Assert.Equal("find '/home/u/sources/temp' -xdev -delete", purger.Calls[1].Command);
        Assert.All(purger.Calls, c_ => Assert.Equal("robbie", c_.Server));
    }

    [Fact]
    public async Task ABannerAndCarriageReturnsDoNotConfuseTheResolution()
    {
        var purger = new FakeSshPurger
        {
            Responder = c_ => c_.StartsWith("cd -P", StringComparison.Ordinal) ? "Welcome to robbie\r\n/home/u/sources/temp\r\n/home/u\r\n" : "",
        };

        var result = await purger.DeleteRootAsync(Ssh("robbie:sources/temp"), CancellationToken.None);

        Assert.Equal("/home/u/sources/temp", result.ResolvedRoot);
    }

    [Fact]
    public async Task AQuoteInTheFolderNameCannotInjectACommand()
    {
        var purger = new FakeSshPurger { Responder = c_ => c_.StartsWith("cd -P", StringComparison.Ordinal) ? "/home/u/it's\n/home/u\n" : "" };

        await purger.DeleteRootAsync(Ssh("robbie:it's"), CancellationToken.None);

        Assert.Equal("cd -P -- 'it'\\''s' && pwd -P && cd -P ~ && pwd -P", purger.Calls[0].Command);
        Assert.Equal("find '/home/u/it'\\''s' -xdev -delete", purger.Calls[1].Command);
    }

    [Theory]
    [InlineData("/home/u\n/home/u\n", "home folder")] // the folder is the home itself (e.g. a symbolic link to it)
    [InlineData("/home\n/home/u\n", "top-level")] // a parent of the home
    [InlineData("/home/u2/x\n/home/u2\n/home/u2/x\n", "home folder")] // the last line is the home: here the home is below the root
    [InlineData("/\n/home/u\n", "top-level")]
    public async Task ARefusedResolvedFolderIsNeverDeleted(string output, string expectedReason)
    {
        var purger = new FakeSshPurger { Responder = _ => output };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => purger.DeleteRootAsync(Ssh("robbie:sources/temp"), CancellationToken.None));

        Assert.Contains(expectedReason, ex.Message);
        Assert.Single(purger.Calls); // only the resolution ran: no find
    }

    [Fact]
    public async Task AnUnresolvableFolderThrowsWithoutDeleting()
    {
        var purger = new FakeSshPurger { Responder = _ => "C:\\Users\\u\n" }; // a Windows server: not an absolute POSIX path

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => purger.DeleteRootAsync(Ssh("robbie:sources/temp"), CancellationToken.None));

        Assert.Single(purger.Calls);
    }

    [Fact]
    public void ARootAndHomeThatAreUnrelatedAreAccepted()
    {
        Assert.True(EndpointPurger.IsRemoteRootDeletable("/srv/data/temp", "/home/u", out _));
        Assert.True(EndpointPurger.IsRemoteRootDeletable("/home/u/sources/temp", "/home/u", out _));
        // "/home/u2" is not a parent of "/home/u": the check compares whole path segments.
        Assert.True(EndpointPurger.IsRemoteRootDeletable("/home/u2", "/home/u", out _));
    }
}
