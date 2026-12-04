namespace PopUpBookStudio.Project;

public sealed class ProjectRecoveryStore
{
    private readonly string _directory;
    private readonly ProjectFileService _fileService = new();

    public ProjectRecoveryStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(_directory);
    }

    public ProjectRecoverySession CreateSession()
    {
        var path = Path.Combine(_directory, $"{Guid.NewGuid():N}.pbstudio");
        return OpenSession(path);
    }

    public IEnumerable<string> GetRecoveryFiles()
    {
        return Directory.EnumerateFiles(_directory, "*.pbstudio")
            .OrderByDescending(File.GetLastWriteTimeUtc);
    }

    public ProjectRecoverySession? TryClaim(string path, out string? failure)
    {
        try
        {
            var session = OpenSession(path);
            failure = null;
            return session;
        }
        catch (IOException exception)
        {
            failure = exception.Message;
            return null;
        }
    }

    private ProjectRecoverySession OpenSession(string path)
    {
        var lockPath = Path.ChangeExtension(path, ".lock");
        var lease = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, 1, FileOptions.DeleteOnClose);
        return new ProjectRecoverySession(path, lease, _fileService);
    }
}

public sealed class ProjectRecoverySession : IDisposable
{
    private readonly string _path;
    private readonly FileStream _lease;
    private readonly ProjectFileService _fileService;

    internal ProjectRecoverySession(string path, FileStream lease, ProjectFileService fileService)
    {
        _path = path;
        _lease = lease;
        _fileService = fileService;
    }

    public Task SaveAsync(PopUpBookProject project, CancellationToken cancellationToken = default)
    {
        return _fileService.SaveAsync(_path, project, cancellationToken);
    }

    public Task<PopUpBookProject> LoadAsync(CancellationToken cancellationToken = default)
    {
        return _fileService.LoadAsync(_path, cancellationToken);
    }

    public void Delete()
    {
        File.Delete(_path);
    }

    public void Dispose()
    {
        _lease.Dispose();
    }
}
