using EventApi.Application.Common;
using Microsoft.EntityFrameworkCore.Storage;

namespace EventApi.Infrastructure.Persistence
{
    public sealed class UnitOfWork : IUnitOfWork
    {
        private readonly AppDbContext _context;
        private IDbContextTransaction? _currentTransaction;

        public UnitOfWork(AppDbContext context)
        {
            _context = context;
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
            => _context.SaveChangesAsync(ct);

        public async Task BeginTransactionAsync(CancellationToken ct = default)
        {
            if (_currentTransaction is not null)
            {
                throw new InvalidOperationException("Транзакция уже запущена в текущем UnitOfWork.");
            }

            _currentTransaction = await _context.Database.BeginTransactionAsync(ct);
        }

        public async Task CommitTransactionAsync(CancellationToken ct = default)
        {
            if (_currentTransaction is null)
            {
                throw new InvalidOperationException("Нет активной транзакции для подтверждения.");
            }

            try
            {
                await _currentTransaction.CommitAsync(ct);
            }
            catch
            {
                // Всегда передаем здесь CancellationToken.None, чтобы откат в случае ошибки завершился даже при при отмене токена ct
                await RollbackTransactionAsync(CancellationToken.None);
                throw;
            }
            finally
            {
                await DisposeTransactionAsync();
            }
        }

        public async Task RollbackTransactionAsync(CancellationToken ct = default)
        {
            if (_currentTransaction is null)
                return;

            try
            {
                // Всегда передаем здесь CancellationToken.None, чтобы откат в случае ошибки завершился даже при при отмене токена ct
                await _currentTransaction.RollbackAsync(CancellationToken.None);
            }
            finally
            {
                await DisposeTransactionAsync();
            }
        }

        private ValueTask DisposeTransactionAsync()
        {
            if (_currentTransaction is null)
                return ValueTask.CompletedTask;

            var transaction = _currentTransaction;
            _currentTransaction = null;
            return transaction.DisposeAsync();
        }

        public ValueTask DisposeAsync() => DisposeTransactionAsync();

        public void Dispose()
        {
            if (_currentTransaction is not null)
            {
                _currentTransaction.Dispose();
                _currentTransaction = null;
            }
        }
    }
}
