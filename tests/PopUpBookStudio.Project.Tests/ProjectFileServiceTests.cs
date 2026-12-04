using System.Text.Json.Nodes;
using PopUpBookStudio.Project;

namespace PopUpBookStudio.Project.Tests;

public class ProjectFileServiceTests
{
    private readonly ProjectFileService _service = new();

    [Fact]
    public async Task SaveAndLoadPreservesProjectData()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "book.pbstudio");
        var project = new PopUpBookProject
        {
            ProjectName = "Test Book",
            Panels =
            [
                new JsonObject
                {
                    ["id"] = "panel-1",
                    ["vertices"] = new JsonArray(
                        new JsonObject { ["x"] = 0, ["y"] = 0 },
                        new JsonObject { ["x"] = 10, ["y"] = 0 },
                        new JsonObject { ["x"] = 10, ["y"] = 10 },
                        new JsonObject { ["x"] = 0, ["y"] = 10 })
                }
            ],
            CutLines =
            [
                new JsonObject
                {
                    ["id"] = "cut-1",
                    ["start"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
                    ["end"] = new JsonObject { ["x"] = 10, ["y"] = 10 }
                }
            ],
            CreaseLines =
            [
                new JsonObject
                {
                    ["id"] = "crease-1",
                    ["start"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
                    ["end"] = new JsonObject { ["x"] = 10, ["y"] = 10 }
                }
            ]
        };

        try
        {
            await _service.SaveAsync(path, project);
            var loaded = await _service.LoadAsync(path);

            Assert.Equal("Test Book", loaded.ProjectName);
            Assert.Equal(200, loaded.Page.Width);
            Assert.Equal("panel-1", loaded.Panels[0]["id"]?.GetValue<string>());
            Assert.Equal("cut-1", loaded.CutLines[0]["id"]?.GetValue<string>());
            Assert.Equal("crease-1", loaded.CreaseLines[0]["id"]?.GetValue<string>());
            Assert.Equal(PopUpBookProject.CurrentVersion, loaded.ProjectVersion);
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
    public async Task LoadRejectsUnsupportedProjectVersion()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, """{"projectVersion":"99.0"}""");

            await Assert.ThrowsAsync<InvalidDataException>(() => _service.LoadAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task SaveRejectsInvalidPageDimensions()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pbstudio");
        var project = new PopUpBookProject { Page = new ProjectPage { Width = 0, Height = 150 } };

        await Assert.ThrowsAsync<InvalidDataException>(() => _service.SaveAsync(path, project));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task SaveRejectsSelfIntersectingPanels()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pbstudio");
        var project = new PopUpBookProject
        {
            Panels =
            [
                new JsonObject
                {
                    ["id"] = "bow-tie",
                    ["vertices"] = new JsonArray(
                        new JsonObject { ["x"] = 0, ["y"] = 0 },
                        new JsonObject { ["x"] = 2, ["y"] = 2 },
                        new JsonObject { ["x"] = 0, ["y"] = 2 },
                        new JsonObject { ["x"] = 2, ["y"] = 0 })
                }
            ]
        };

        await Assert.ThrowsAsync<InvalidDataException>(() => _service.SaveAsync(path, project));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task LoadMigratesMinimalLegacyProject()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, """{"projectName":"Legacy Book","page":{"width":210,"height":297}}""");

            var loaded = await _service.LoadAsync(path);

            Assert.Equal(PopUpBookProject.CurrentVersion, loaded.ProjectVersion);
            Assert.Equal("Legacy Book", loaded.ProjectName);
            Assert.Equal("mm", loaded.Units);
            Assert.Empty(loaded.Panels);
            Assert.Empty(loaded.CutLines);
            Assert.Empty(loaded.CreaseLines);
            Assert.Empty(loaded.Hinges);
            Assert.Empty(loaded.Mechanisms);
            Assert.Empty(loaded.Constraints);
            Assert.Empty(loaded.Artwork);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("panels", """{"id":"panel-1"}""")]
    [InlineData("cutLines", "null")]
    [InlineData("creaseLines", "42")]
    [InlineData("hinges", "{}")]
    [InlineData("mechanisms", "false")]
    [InlineData("constraints", "\"bad\"")]
    [InlineData("artwork", "{}")]
    [InlineData("page", "null")]
    [InlineData("materials", "[]")]
    public async Task LoadRejectsMalformedFieldsWithoutModifyingFile(string propertyName, string value)
    {
        var path = Path.GetTempFileName();
        var content = $$"""{"projectVersion":"1.0","{{propertyName}}":{{value}}}""";
        try
        {
            await File.WriteAllTextAsync(path, content);

            var error = await Assert.ThrowsAsync<InvalidDataException>(() => _service.LoadAsync(path));

            Assert.Contains(propertyName, error.Message);
            Assert.Equal(content, await File.ReadAllTextAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("projectVersion")]
    [InlineData("projectName")]
    [InlineData("units")]
    public async Task LoadRejectsNullMetadataInsteadOfReplacingIt(string propertyName)
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, $$"""{"{{propertyName}}":null}""");

            await Assert.ThrowsAsync<InvalidDataException>(() => _service.LoadAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task FailedSavePreservesExistingProject()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "book.pbstudio");
        try
        {
            await _service.SaveAsync(path, new PopUpBookProject { ProjectName = "Original" });
            var original = await File.ReadAllTextAsync(path);

            await Assert.ThrowsAsync<InvalidDataException>(() => _service.SaveAsync(path,
                new PopUpBookProject { Page = new ProjectPage { Width = 0, Height = 150 } }));

            Assert.Equal(original, await File.ReadAllTextAsync(path));
            Assert.Single(Directory.GetFiles(directory));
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
    public async Task CanceledSavePreservesExistingProjectAndCleansUpTemporaryFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "book.pbstudio");
        try
        {
            await _service.SaveAsync(path, new PopUpBookProject { ProjectName = "Original" });
            var original = await File.ReadAllTextAsync(path);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _service.SaveAsync(
                path, new PopUpBookProject { ProjectName = "Replacement" }, cancellation.Token));

            Assert.Equal(original, await File.ReadAllTextAsync(path));
            Assert.Single(Directory.GetFiles(directory));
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
    public async Task LoadRejectsJsonArrayAtRoot()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, "[]");

            await Assert.ThrowsAsync<InvalidDataException>(() => _service.LoadAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
