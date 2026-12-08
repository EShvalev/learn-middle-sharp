namespace EventApi.DataAccess
{
    public interface IUnitOfWork : IAsyncDisposable, IDisposable
    {
        AppDbContext GetContext();
        Task<int> SaveChangesAsync(CancellationToken ct = default);
        Task BeginTransactionAsync(CancellationToken ct = default);
        Task CommitTransactionAsync(CancellationToken ct = default);
        Task RollbackTransactionAsync(CancellationToken ct = default);
    }
}
