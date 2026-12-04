using PopUpBookStudio.Project;

namespace PopUpBookStudio.Project.Tests;

public class ProjectRecoveryStoreTests
{
    [Fact]
    public async Task RecoveryCopiesAreIsolatedAndActiveSessionsCannotBeClaimed()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ProjectRecoveryStore(directory);
            using var first = store.CreateSession();
            using var second = store.CreateSession();
            await first.SaveAsync(new PopUpBookProject { ProjectName = "First" });
            await second.SaveAsync(new PopUpBookProject { ProjectName = "Second" });
            var files = store.GetRecoveryFiles().ToArray();
            Assert.Equal(2, files.Length);
            Assert.All(files, file =>
            {
                Assert.Null(store.TryClaim(file, out var failure));
                Assert.False(string.IsNullOrEmpty(failure));
            });

            first.Dispose();
            var candidate = files.Select(file => store.TryClaim(file, out _)).Single(session => session is not null);
            using (candidate)
            {
                Assert.Equal("First", (await candidate!.LoadAsync()).ProjectName);
                candidate.Delete();
            }
            Assert.Single(store.GetRecoveryFiles());
            Assert.Equal("Second", (await second.LoadAsync()).ProjectName);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task FailedRecoveryWritePreservesPreviousCopy()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ProjectRecoveryStore(directory);
            using var session = store.CreateSession();
            await session.SaveAsync(new PopUpBookProject { ProjectName = "Original" });

            await Assert.ThrowsAsync<InvalidDataException>(() => session.SaveAsync(
                new PopUpBookProject { ProjectName = "" }));

            Assert.Equal("Original", (await session.LoadAsync()).ProjectName);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
