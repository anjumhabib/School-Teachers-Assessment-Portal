namespace EduScope.Application.Interfaces;

public interface IStorageProvider
{
    string ProviderName { get; }

    Task SaveAsync(string storageKey, Stream content, CancellationToken ct = default);

    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct = default);

    Task<bool> DeleteIfExistsAsync(string storageKey, CancellationToken ct = default);

    Task<bool> ExistsAsync(string storageKey, CancellationToken ct = default);
}
