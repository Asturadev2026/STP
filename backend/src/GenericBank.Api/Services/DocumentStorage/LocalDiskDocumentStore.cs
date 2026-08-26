namespace GenericBank.Api.Services.DocumentStorage;

/// <summary>
/// Dev/local implementation of <see cref="IDocumentStore"/> — writes to a plain folder on disk.
/// storageKey is always server-generated (see DocumentsController.Upload — a GUID plus the
/// original filename, never a bare user-supplied path), so it can be joined onto the root
/// directory directly without a path-traversal check.
///
/// NOTE: this is not durable storage in a container-based deployment (e.g. Railway) — the local
/// filesystem is wiped on every redeploy/restart there. Fine for local dev; swap in an
/// S3-compatible IDocumentStore before relying on this in production.
/// </summary>
public class LocalDiskDocumentStore : IDocumentStore
{
    private readonly string _rootPath;

    public LocalDiskDocumentStore(IConfiguration configuration)
    {
        _rootPath = configuration["Documents:LocalPath"] ?? Path.Combine(AppContext.BaseDirectory, "data", "documents");
        Directory.CreateDirectory(_rootPath);
    }

    public async Task SaveAsync(string storageKey, Stream content)
    {
        var path = ResolvePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var fileStream = File.Create(path);
        await content.CopyToAsync(fileStream);
    }

    public Task<Stream?> OpenReadAsync(string storageKey)
    {
        var path = ResolvePath(storageKey);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }
        return Task.FromResult<Stream?>(File.OpenRead(path));
    }

    private string ResolvePath(string storageKey) => Path.Combine(_rootPath, storageKey);
}
