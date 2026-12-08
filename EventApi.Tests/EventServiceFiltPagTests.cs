using EventApi.Application.Events;
using Microsoft.Extensions.DependencyInjection;

namespace EventApi.Tests
{
    public class EventServiceFiltPagTests : IClassFixture<EventApiFixture>
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IEventService _eventService;
        private readonly int _VeryLongPageSize = 1000000;

        public EventServiceFiltPagTests(EventApiFixture fixture)
        {
            _serviceProvider = fixture.serviceProvider;
            _eventService = _serviceProvider.GetRequiredService<IEventService>();
        }

        [Fact]
        public async Task GetEvents_FiltredByTitle_ReturnsExpectedTitles()
        {
            // Arrange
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
            var expectedCount = expectedTitles.Length;

            // Act
            var result = await _eventService.GetEventsAsync(titleFilter, null, null, 1, pageSize);

            // Assert
            Assert.All(expectedTitles, title => Assert.Contains(result.Items, e => e.Title == title));
            Assert.DoesNotContain(notExpectedTitle, result.Items.Select(e => e.Title));
            Assert.Equal(expectedCount, result.TotalCount);
        }

        [Fact]
        public async Task GetEvents_FiltredByDates_ReturnsExpectedTitles()
        {
            // Arrange
            var pageSize = 1000000; // заведомо большой размер страницы, чтобы пагинация не применялась
            var startSince = Convert.ToDateTime("2026-10-12T00:00+03");
            var endTill = Convert.ToDateTime("2026-10-22T23:59+03");
            var expectedTitles = new[]
            {
                "Весь этот джаз",
                "Джем-сэшн",
                "Лэтин джаз",
            };
            var notExpectedTitle = "Петербургские мотивы";
            var expectedCount = expectedTitles.Length;

            // Act
            var result = await _eventService.GetEventsAsync(null, startSince, endTill, 1, pageSize);

            // Assert
            Assert.All(expectedTitles, title => Assert.Contains(result.Items, e => e.Title == title));
            Assert.DoesNotContain(notExpectedTitle, result.Items.Select(e => e.Title));
            Assert.Equal(expectedCount, result.TotalCount);
        }

        [Fact]
        public async Task GetEvents_FiltredByTitleAndDates_ReturnsExpectedTitles()
        {
            // Arrange
            var pageSize = _VeryLongPageSize; // заведомо большой размер страницы, чтобы пагинация не применялась
            var titleFilter = "джаз";
            var startSince = Convert.ToDateTime("2026-10-12T00:00+03");
            var endTill = Convert.ToDateTime("2026-10-22T23:59+03");
            var expectedTitles = new[]
            {
                "Весь этот джаз",
                "Лэтин джаз",
            };
            var notExpectedTitle = "Джем-сэшн";
            var expectedCount = expectedTitles.Length;

            // Act
            var result = await _eventService.GetEventsAsync(titleFilter, startSince, endTill, 1, pageSize);

            // Assert
            Assert.All(expectedTitles, title => Assert.Contains(result.Items, e => e.Title == title));
            Assert.DoesNotContain(notExpectedTitle, result.Items.Select(e => e.Title));
            Assert.Equal(expectedCount, result.TotalCount);
        }

        [Fact]
        public async Task GetEvents_FiltredByDatesWhenIntervalIsEmpty_ReturnsNoEvents()
        {
            // Arrange
            var pageSize = _VeryLongPageSize; // заведомо большой размер страницы, чтобы пагинация не применялась
            var startSince = Convert.ToDateTime("2026-10-22T00:00+03");
            var endTill = Convert.ToDateTime("2026-10-12T23:59+03");
            var expectedCount = 0;

            // Act
            var result = await _eventService.GetEventsAsync(null, startSince, endTill, 1, pageSize);

            // Assert
            Assert.Equal(expectedCount, result.TotalCount);
        }

        // Параметры фильтрации и пагинации (title, from, to, page, pageSize)
        // + ожидаемое количество событий на странице (expectedItemsCount)
        // + ожидаемое общеее количество событий в выборке (expectedTotalCount)
        public static TheoryData<string?, DateTime?, DateTime?, int, int, int, int> GetPaginationTestData()
        {
            var data = new TheoryData<string?, DateTime?, DateTime?, int, int, int, int>();

            data.Add("джаз", null, null, 1, 5, 5, 6);
            data.Add("джаз", null, null, 2, 5, 1, 6);
            data.Add("джаз", Convert.ToDateTime("2026-10-12T19:00:00+03"), null, 1, 100, 4, 4);
            data.Add("джаз", null, Convert.ToDateTime("2026-10-12T19:00:00+03"), 1, 100, 3, 3);
            data.Add(null, null, null, 1, 1, 1, 12);

            return data;
        }

        [Theory(DisplayName = "Тестирование граничных условий для параметров фильтрации и пагинации.")]
        [MemberData(nameof(GetPaginationTestData))]
        public async Task GetEvents_BoundaryComplexCheck_ReturnsInline(string? title, DateTime? from, DateTime? to, int page, int pageSize, int expectedItemsCount, int expectedTotalCount)
        {
            // Arrange

            // Act
            var result = await _eventService.GetEventsAsync(title, from, to, page, pageSize);

            // Assert
            Assert.Equal(expectedItemsCount, result.Items.Length);
            Assert.Equal(expectedTotalCount, result.TotalCount);
        }

        [Theory(DisplayName = "Тестирование пагинации: проверка количества событий на последней странице при разных pageSize.")]
        [InlineData(1, 12, 12)] // page, pageSize, expectedCount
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
        public async Task GetEvents_WhenUsePagination_ReturnsCorrectLastPageEventsCount(int lastPage, int pageSize, int expectedCount)
        {
            // Arrange

            // Act
            var result = await _eventService.GetEventsAsync(null, null, null, lastPage, pageSize);

            // Assert
            Assert.Equal(expectedCount, result.Items.Length);
        }
    }
}