using EventApi.Application.Events;
using Microsoft.Extensions.DependencyInjection;

namespace EventApi.IntegrationTests
{
    [Collection("GlobalCollection")]
    public class EventRepositoryFiltPagTests
    {
        private readonly EventApiFixture _fixture;
        private readonly IServiceProvider _serviceProvider;
        private readonly IEventRepository _eventRepo;
        private readonly int _VeryLongPageSize = 1000000;

        public EventRepositoryFiltPagTests(EventApiFixture fixture)
        {
            _fixture = fixture;
            _serviceProvider = fixture.serviceProvider;
            _eventRepo = _serviceProvider.GetRequiredService<IEventRepository>();
        }

        public static DateTime ToUtcDateTime(string dateTime) => EventApiFixture.ToUtcDateTime(dateTime);

        [Fact]
        public async Task GetEvents_FiltredByTitle_ReturnsExpectedTitles()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var pageSize = _VeryLongPageSize; // заведомо большой размер страницы, чтобы пагинация не применялась
            var titleFilter = "джаз";
            var expectedTitles = new[]
            {
                "Романтический джаз",
                "Джазовые портреты вокалистов",
                "Весь этот джаз",
                "Лэтин джаз",
                "Традиционный джаз и свинг",
                "Губная гармоника в джазе",
            };
            var notExpectedTitle = "Сказки Чижика";

            // Act
            var result = await _eventRepo.GetByFiltersAsync(titleFilter, null, null, 1, pageSize);

            // Assert
            Assert.All(expectedTitles, title => Assert.Contains(result.Items, e => e.Title == title));
            Assert.DoesNotContain(notExpectedTitle, result.Items.Select(e => e.Title));
        }

        [Fact]
        public async Task GetEvents_FiltredByDates_ReturnsExpectedTitles()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var pageSize = 1000000; // заведомо большой размер страницы, чтобы пагинация не применялась
            var startSince = ToUtcDateTime("2026-10-12T00:00+03");
            var endTill = ToUtcDateTime("2026-10-22T23:59+03");
            var expectedTitles = new[]
            {
                "Весь этот джаз",
                "Джем-сэшн",
                "Лэтин джаз",
            };
            var notExpectedTitle = "Петербургские мотивы";

            // Act
            var result = await _eventRepo.GetByFiltersAsync(null, startSince, endTill, 1, pageSize);

            // Assert
            Assert.All(expectedTitles, title => Assert.Contains(result.Items, e => e.Title == title));
            Assert.DoesNotContain(notExpectedTitle, result.Items.Select(e => e.Title));
        }

        [Fact]
        public async Task GetEvents_FiltredByTitleAndDates_ReturnsExpectedTitles()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var pageSize = _VeryLongPageSize; // заведомо большой размер страницы, чтобы пагинация не применялась
            var titleFilter = "джаз";
            var startSince = ToUtcDateTime("2026-10-12T00:00+03");
            var endTill = ToUtcDateTime("2026-10-22T23:59+03");
            var expectedTitles = new[]
            {
                "Весь этот джаз",
                "Лэтин джаз",
            };
            var notExpectedTitle = "Джем-сэшн";

            // Act
            var result = await _eventRepo.GetByFiltersAsync(titleFilter, startSince, endTill, 1, pageSize);

            // Assert
            Assert.All(expectedTitles, title => Assert.Contains(result.Items, e => e.Title == title));
            Assert.DoesNotContain(notExpectedTitle, result.Items.Select(e => e.Title));
        }

        [Fact]
        public async Task GetEvents_FiltredByDatesWhenIntervalIsEmpty_ReturnsNoEvents()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var pageSize = _VeryLongPageSize; // заведомо большой размер страницы, чтобы пагинация не применялась
            var startSince = ToUtcDateTime("2026-10-22T00:00+03");
            var endTill = ToUtcDateTime("2026-10-12T23:59+03");
            var expectedCount = 0;

            // Act
            var result = await _eventRepo.GetByFiltersAsync(null, startSince, endTill, 1, pageSize);

            // Assert
            Assert.Equal(expectedCount, result.Items.Length);
        }

        // Параметры фильтрации и пагинации (title, from, to, page, pageSize)
        // + ожидаемое количество событий на странице (expectedItemsCount)
        // + ожидаемое общеее количество событий в выборке (expectedTotalCount)
        public static TheoryData<string?, DateTime?, DateTime?, int, int, int, int> GetPaginationTestData()
        {
            var data = new TheoryData<string?, DateTime?, DateTime?, int, int, int, int>();

            data.Add("джаз", null, null, 1, 5, 5, 6);
            data.Add("джаз", null, null, 2, 5, 1, 6);
            data.Add("джаз", ToUtcDateTime("2026-10-12T19:00:00+03"), null, 1, 100, 4, 4);
            data.Add("джаз", null, ToUtcDateTime("2026-10-12T19:00:00+03"), 1, 100, 3, 3);
            data.Add(null, null, null, 1, 1, 1, 12);

            return data;
        }

        [Theory(DisplayName = "Тестирование граничных условий для параметров фильтрации и пагинации.")]
        [MemberData(nameof(GetPaginationTestData))]
        public async Task GetEvents_BoundaryComplexCheck_ReturnsInline(string? title, DateTime? from, DateTime? to, int page, int pageSize, int expectedItemsCount, int expectedTotalCount)
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            // Act
            var result = await _eventRepo.GetByFiltersAsync(title, from, to, page, pageSize);

            // Assert
            Assert.Equal(expectedItemsCount, result.Items.Length);
            Assert.Equal(expectedTotalCount, result.TotalCount);
        }

        [Theory(DisplayName = "Тестирование пагинации: проверка количества событий на последней странице при разных pageSize.")]
        [InlineData(1, 12, 12)] // page, pageSize, expectedItemsCount
        [InlineData(2, 11, 1)]
        [InlineData(2, 10, 2)]
        [InlineData(2, 9, 3)]
        [InlineData(2, 8, 4)]
        [InlineData(2, 7, 5)]
        [InlineData(2, 6, 6)]
        [InlineData(3, 5, 2)]
        [InlineData(3, 4, 4)]
        [InlineData(4, 3, 3)]
        [InlineData(6, 2, 2)]
        [InlineData(12, 1, 1)]
        public async Task GetEvents_WhenUsePagination_ReturnsCorrectLastPageEventsCount(int lastPage, int pageSize, int expectedItemsCount)
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            // Act
            var result = await _eventRepo.GetByFiltersAsync(null, null, null, lastPage, pageSize);

            // Assert
            Assert.Equal(expectedItemsCount, result.Items.Length);
        }
    }
}