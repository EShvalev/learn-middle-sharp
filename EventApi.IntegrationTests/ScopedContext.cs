using EventApi.DataAccess.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace EventApi.IntegrationTests
{
    public readonly record struct ScopedContext(AsyncServiceScope Scope, AppDbContext Context) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Scope.DisposeAsync();
    }
}
