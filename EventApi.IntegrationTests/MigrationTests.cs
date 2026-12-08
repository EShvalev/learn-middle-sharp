using EventApi.Application.Bookings;
using EventApi.DataAccess;
using EventApi.Models.Bookings;
using EventApi.Models.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Data;
using System.Text;

namespace EventApi.IntegrationTests
{
    [Collection("GlobalCollection")]
    public class MigrationTests : IDisposable
    {
        private readonly EventApiFixture _fixture;
        private readonly AppDbContext _dbContext;

        public MigrationTests(EventApiFixture fixture)
        {
            _fixture = fixture;
            _dbContext = fixture.CreateContext();
        }

        public void Dispose()
        {
            _dbContext.Dispose();
        }

        private static async Task<List<string>> QueryListAsync(IDbConnection connection, string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;

            var result = new List<string>();
            using var reader = await ((System.Data.Common.DbCommand)command).ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(reader.GetString(0));
            }
            return result;
        }

        [Fact]
        public async Task Migrations_CheckApplying_ReturnsCorrectInfo()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

            // Act
            var appliedMigrations = await context.Database.GetAppliedMigrationsAsync();
            var pendingMigrations = await context.Database.GetPendingMigrationsAsync();

            // Assert
            Assert.Empty(pendingMigrations);
            Assert.Contains(appliedMigrations, m => m.Contains("InitialCreate"));
        }

        [Fact]
        public async Task Migrations_CheckEntityTablesExists_Success()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

            var connection = context.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                await connection.OpenAsync();

            // Act
            var tables = await QueryListAsync(connection, 
                @"SELECT table_name 
                  FROM information_schema.tables 
                  WHERE table_schema = 'public' 
                  AND table_name IN ('events', 'bookings');");

            // Assert
            Assert.Equal(2, tables.Count);
            Assert.Contains("events", tables);
            Assert.Contains("bookings", tables);
        }

        [Fact]
        public async Task Migrations_CheckForeignKeyExists_Success()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

            var connection = context.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                await connection.OpenAsync();

            // Act
            var foreignKeys = await QueryListAsync(connection,
                @"SELECT constraint_name 
                  FROM information_schema.table_constraints 
                  WHERE constraint_type = 'FOREIGN KEY' 
                  AND table_name = 'bookings';");

            // Assert
            Assert.NotEmpty(foreignKeys);
            Assert.Contains("fk_bookings_events_event_id", foreignKeys);
        }

        [Fact]
        public async Task Migrations_CheckForeignKeyDeleteRule_IsCascade()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

            var connection = context.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                await connection.OpenAsync();

            // Act
            var deleteRule = await QueryListAsync(connection,
                @"SELECT 
                    rc.delete_rule 
                  FROM information_schema.table_constraints AS tc 
                  JOIN information_schema.referential_constraints AS rc 
                    ON tc.constraint_name = rc.constraint_name
                  WHERE tc.constraint_type = 'FOREIGN KEY' 
                    AND tc.table_name = 'bookings';");

            // Assert
            Assert.NotEmpty(deleteRule);
            Assert.Contains("CASCADE", deleteRule);
        }
    }
}
