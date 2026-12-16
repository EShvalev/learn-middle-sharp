using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;

namespace EventApi.Tests
{
    public class SqliteLowerFunctionInterceptor : DbConnectionInterceptor
    {
        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            if (connection is SqliteConnection sqliteConnection)
            {
                // Для корректной работы с кириллицей в SqlLite (по умолчанию их lower/uppper не меняет регистр для символов кириллицы)
                sqliteConnection.CreateFunction("lower", (string? value) => value?.ToLower());
                sqliteConnection.CreateFunction("upper", (string? value) => value?.ToUpper());
            }
        }

        public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            ConnectionOpened(connection, eventData);
            return Task.CompletedTask;
        }
    }
}
