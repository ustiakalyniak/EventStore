using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EventStore.BLL.Services;
using EventStore.DAL.Models;
using EventStore.DAL.Repositories;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace EventStore.Tests
{
    public class EventServiceTests
    {
        private readonly Mock<IEventRepository> _mockRepo;
        private readonly Mock<ILogger<EventService>> _mockLogger;
        private readonly EventService _service;

        public EventServiceTests()
        {
            _mockRepo = new Mock<IEventRepository>();
            _mockLogger = new Mock<ILogger<EventService>>();
            _service = new EventService(_mockRepo.Object, _mockLogger.Object);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 1, 3: БАЗОВІ ОПЕРАЦІЇ З ПОДІЯМИ
        // =========================================================================

        [Fact]
        public async Task CreateEventAsync_WhenBudgetIsInvalid_ShouldReturnFailure()
        {
            var invalidEvent = new Event { Name = "Тест", Budget = -500, GuestsCount = 10 };
            var result = await _service.CreateEventAsync(invalidEvent);

            Assert.False(result.IsSuccess);
            Assert.Equal("Бюджет події не може бути від'ємним.", result.ErrorMessage);
            _mockRepo.Verify(r => r.AddAsync(It.IsAny<Event>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task CreateEventAsync_WhenDataIsValid_ShouldSaveToDatabase()
        {
            var validEvent = new Event { Name = "Корпоратив", Budget = 50000, GuestsCount = 20 };
            _mockRepo.Setup(r => r.AddAsync(validEvent, It.IsAny<CancellationToken>())).ReturnsAsync(validEvent);

            var result = await _service.CreateEventAsync(validEvent);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.AddAsync(validEvent, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task DeleteEventAsync_WhenEventExists_ShouldCallDeleteOnRepository()
        {
            int eventIdToDelete = 1;
            _mockRepo.Setup(r => r.DeleteAsync(eventIdToDelete, It.IsAny<CancellationToken>())).ReturnsAsync(true);

            var result = await _service.DeleteEventAsync(eventIdToDelete);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.DeleteAsync(eventIdToDelete, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task CreateEventAsync_WhenEventIsNull_ShouldReturnFailure()
        {
            var result = await _service.CreateEventAsync(null!);

            Assert.False(result.IsSuccess);
            Assert.Equal("Дані події відсутні.", result.ErrorMessage);
            _mockRepo.Verify(r => r.AddAsync(It.IsAny<Event>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task CreateEventAsync_WhenNameIsEmpty_ShouldReturnFailure()
        {
            var invalidEvent = new Event { Name = "   ", Budget = 10000 };
            var result = await _service.CreateEventAsync(invalidEvent);

            Assert.False(result.IsSuccess);
            Assert.Equal("Назва події не може бути порожньою.", result.ErrorMessage);
            _mockRepo.Verify(r => r.AddAsync(It.IsAny<Event>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task DeleteEventAsync_WhenIdIsInvalid_ShouldReturnFailure()
        {
            var result = await _service.DeleteEventAsync(0);

            Assert.False(result.IsSuccess);
            Assert.Equal("ID події має бути більше нуля.", result.ErrorMessage);
            _mockRepo.Verify(r => r.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task DeleteEventAsync_WhenEventNotFound_ShouldReturnFailure()
        {
            int nonExistentId = 999;
            _mockRepo.Setup(r => r.DeleteAsync(nonExistentId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
            var result = await _service.DeleteEventAsync(nonExistentId);

            Assert.False(result.IsSuccess);
            Assert.Equal("Подію не знайдено.", result.ErrorMessage);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 7: ГЕНЕРАЦІЯ ПЛАНУ (GetOrGeneratePlanAsync)
        // =========================================================================

        [Fact]
        public async Task GetOrGeneratePlanAsync_WhenPlanExists_ShouldReturnExistingItems_WithoutGenerating()
        {
            int eventId = 1;
            var existingItems = new List<PlanItem> { new PlanItem { Title = "Існуючий пункт" } };
            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(existingItems);

            var result = await _service.GetOrGeneratePlanAsync(eventId);

            Assert.True(result.IsSuccess);
            Assert.NotNull(result.Data);
            Assert.Single(result.Data!);

            _mockRepo.Verify(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GetOrGeneratePlanAsync_WhenNoPlanExists_ShouldGenerateBasedOnWishes()
        {
            int eventId = 1;
            var newEvent = new Event { Id = 1, Wishes = "Локація,Музика", Budget = 10000 };

            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new List<PlanItem>());
            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(newEvent);

            var result = await _service.GetOrGeneratePlanAsync(eventId);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.AddPlanItemsAsync(It.IsAny<List<PlanItem>>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetOrGeneratePlanAsync_WhenEventNotFound_ShouldReturnFailure()
        {
            int missingEventId = 404;
            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(missingEventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new List<PlanItem>());
            _mockRepo.Setup(r => r.GetByIdAsync(missingEventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync((Event?)null);

            var result = await _service.GetOrGeneratePlanAsync(missingEventId);

            Assert.False(result.IsSuccess);
            Assert.Equal($"Подію з ID {missingEventId} не знайдено.", result.ErrorMessage);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 8: ЗМІНА СТАТУСУ (UpdatePlanItemStatusAndRecalculateAsync)
        // =========================================================================

        [Fact]
        public async Task UpdatePlanItemStatusAndRecalculateAsync_ShouldUpdateStatus_AndTriggerRecalculation()
        {
            int eventId = 1;
            int taskId = 5;
            string newStatus = "InProgress";

            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new List<PlanItem> { new PlanItem { Id = taskId, Status = newStatus } });
            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new Event { Id = eventId });

            var result = await _service.UpdatePlanItemStatusAndRecalculateAsync(eventId, taskId, newStatus);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.UpdatePlanItemStatusAsync(taskId, newStatus, It.IsAny<CancellationToken>()), Times.Once);
            _mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Event>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 9: ДИНАМІЧНИЙ ПЕРЕРАХУНОК (RecalculateEventProgressAsync)
        // =========================================================================

        [Fact]
        public async Task RecalculateEventProgressAsync_ShouldCalculateCorrectPercentage_BasedOnStatusWeights()
        {
            int eventId = 1;
            var testEvent = new Event { Id = eventId };

            var planItems = new List<PlanItem>
            {
                new PlanItem { Status = "Completed" },
                new PlanItem { Status = "InProgress" },
                new PlanItem { Status = "NotStarted" },
                new PlanItem { Status = "NotStarted" }
            };
            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(planItems);
            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(testEvent);

            var result = await _service.RecalculateEventProgressAsync(eventId);

            Assert.True(result.IsSuccess);
            Assert.Equal(38, result.Data);
            _mockRepo.Verify(r => r.UpdateAsync(testEvent, It.IsAny<CancellationToken>()), Times.Once);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 10: КЕРУВАННЯ СПИСКОМ ГОСТЕЙ ТА RSVP (Guest List)
        // =========================================================================

        [Fact]
        public async Task AddGuestAsync_WhenGuestLimitIsReached_ShouldReturnFailure()
        {
            var eventMock = new Event { Id = 1, GuestsCount = 2 };
            var currentGuests = new List<Guest>
            {
                new Guest { Id = 1, Name = "Іван", EventId = 1 },
                new Guest { Id = 2, Name = "Марія", EventId = 1 }
            };

            _mockRepo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(eventMock);
            _mockRepo.Setup(r => r.GetGuestsByEventIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(currentGuests);

            var extraGuest = new Guest { Name = "Олег", EventId = 1 };

            var result = await _service.AddGuestAsync(1, extraGuest);

            Assert.False(result.IsSuccess);
            Assert.Contains("Перевищено ліміт", result.ErrorMessage);
            _mockRepo.Verify(r => r.AddGuestAsync(It.IsAny<Guest>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task AddGuestAsync_WhenUnderLimit_ShouldSaveToDatabase()
        {
            var eventMock = new Event { Id = 1, GuestsCount = 5 };
            var currentGuests = new List<Guest> { new Guest { Id = 1, Name = "Іван" } };

            _mockRepo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(eventMock);
            _mockRepo.Setup(r => r.GetGuestsByEventIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(currentGuests);

            var newGuest = new Guest { Name = "Марія", EventId = 1 };

            var result = await _service.AddGuestAsync(1, newGuest);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.AddGuestAsync(newGuest, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task UpdateGuestStatusAsync_ShouldCallRepository_WithCorrectData()
        {
            int guestId = 10;
            string expectedStatus = "Confirmed";

            var result = await _service.UpdateGuestStatusAsync(guestId, expectedStatus);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.UpdateGuestStatusAsync(guestId, expectedStatus, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task AddGuestAsync_WhenEventNotFound_ShouldReturnFailure()
        {
            int eventId = 99;
            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync((Event?)null);

            var guest = new Guest { Name = "Олена" };
            var result = await _service.AddGuestAsync(eventId, guest);

            Assert.False(result.IsSuccess);
            Assert.Equal("Подію не знайдено.", result.ErrorMessage);
            _mockRepo.Verify(r => r.AddGuestAsync(It.IsAny<Guest>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task DeleteGuestAsync_WhenGuestNotFound_ShouldReturnFailure()
        {
            int guestId = 999;
            _mockRepo.Setup(r => r.DeleteGuestAsync(guestId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

            var result = await _service.DeleteGuestAsync(guestId);
            Assert.False(result.IsSuccess);
            Assert.Equal("Гостя не знайдено для видалення.", result.ErrorMessage);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 11: ФІНАНСОВИЙ ОБЛІК (Expense Tracking)
        // =========================================================================

        [Fact]
        public async Task AddExpenseTransactionAsync_WhenAmountIsInvalid_ShouldReturnFailure()
        {
            var result = await _service.AddExpenseTransactionAsync(1, -500, "Тест");

            Assert.False(result.IsSuccess);
            Assert.Equal("Сума оплати має бути більшою за нуль.", result.ErrorMessage);
            _mockRepo.Verify(r => r.AddTransactionAsync(It.IsAny<ExpenseTransaction>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task AddExpenseTransactionAsync_WhenValid_ShouldSaveToDatabase()
        {
            int planItemId = 5;
            decimal amount = 1000m;
            var expectedTransaction = new ExpenseTransaction { PlanItemId = planItemId, Amount = amount };

            _mockRepo.Setup(r => r.AddTransactionAsync(It.IsAny<ExpenseTransaction>(), It.IsAny<CancellationToken>()))
                     .ReturnsAsync(expectedTransaction);

            var result = await _service.AddExpenseTransactionAsync(planItemId, amount, "Аванс");

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.AddTransactionAsync(It.IsAny<ExpenseTransaction>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetEventFinancialBalanceAsync_ShouldCalculateCorrectly()
        {
            int eventId = 1;
            var ev = new Event { Id = eventId, Budget = 10000m };
            var planItems = new List<PlanItem>
            {
                new PlanItem { Id = 1, Cost = 3000m },
                new PlanItem { Id = 2, Cost = 5000m }
            };

            var transactions = new List<ExpenseTransaction>
            {
                new ExpenseTransaction { PlanItemId = 1, Amount = 1000m },
                new ExpenseTransaction { PlanItemId = 2, Amount = 2000m }
            };

            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(ev);
            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(planItems);
            _mockRepo.Setup(r => r.GetTransactionsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(transactions);

            var result = await _service.GetEventFinancialBalanceAsync(eventId);

            Assert.True(result.IsSuccess);
            Assert.NotNull(result.Data);

            Assert.Equal(10000m, result.Data!.TotalBudget);
            Assert.Equal(8000m, result.Data!.PlannedCost);
            Assert.Equal(3000m, result.Data!.ActuallyPaid);
            Assert.Equal(5000m, result.Data!.RemainingToPay);
            Assert.Equal(2000m, result.Data!.LeftoverBudget);
        }

        [Fact]
        public async Task UpdateTransactionAsync_WhenAmountIsInvalid_ShouldReturnFailure()
        {
            var result = await _service.UpdateTransactionAsync(1, 1, -100, "Помилка");

            Assert.False(result.IsSuccess);
            Assert.Equal("Сума оплати має бути більшою за нуль.", result.ErrorMessage);
            _mockRepo.Verify(r => r.UpdateTransactionAsync(It.IsAny<ExpenseTransaction>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task UpdateTransactionAsync_WhenTransactionNotFound_ShouldReturnFailure()
        {
            int transactionId = 999;
            _mockRepo.Setup(r => r.GetTransactionByIdAsync(transactionId, It.IsAny<CancellationToken>())).ReturnsAsync((ExpenseTransaction?)null);

            var result = await _service.UpdateTransactionAsync(transactionId, 1, 500);
            Assert.False(result.IsSuccess);
            Assert.Equal("Транзакцію не знайдено.", result.ErrorMessage);
        }

        [Fact]
        public async Task DeleteTransactionAsync_WhenTransactionNotFound_ShouldReturnFailure()
        {
            int transactionId = 999;
            _mockRepo.Setup(r => r.DeleteTransactionAsync(transactionId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

            var result = await _service.DeleteTransactionAsync(transactionId);

            Assert.False(result.IsSuccess);
            Assert.Equal("Транзакцію не знайдено для видалення.", result.ErrorMessage);
        }

        [Fact]
        public async Task GetEventFinancialBalanceAsync_WhenEventNotFound_ShouldReturnFailure()
        {
            int eventId = 999;
            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync((Event?)null);

            var result = await _service.GetEventFinancialBalanceAsync(eventId);

            Assert.False(result.IsSuccess);
            Assert.Equal("Подію не знайдено.", result.ErrorMessage);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 12: БАЗА ПІДРЯДНИКІВ ТА ЇХ ПРИЗНАЧЕННЯ (Vendor Management)
        // =========================================================================

        [Fact]
        public async Task GetRecommendedVendorsAsync_ShouldFilterVendorsByPlanItemCategory()
        {
            int eventId = 1;
            int planItemId = 10;

            var eventMock = new Event { Id = eventId, Budget = 50000m, Style = "Сучасний" };
            var planItemsMock = new List<PlanItem>
            {
                new PlanItem { Id = planItemId, EventId = eventId, Category = "Локація", Cost = 10000m }
            };
            var allVendors = new List<Vendor>
            {
                new Vendor { Id = 1, Name = "Ресторан Веранда", Category = "Локація", BasePrice = 5000m },
                new Vendor { Id = 2, Name = "DJ Pulse", Category = "Музика", BasePrice = 3000m }
            };

            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(eventMock);
            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(planItemsMock);
            _mockRepo.Setup(r => r.GetAllVendorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(allVendors);

            var result = await _service.GetRecommendedVendorsAsync(eventId, planItemId);

            Assert.True(result.IsSuccess);
            Assert.NotNull(result.Data);
            Assert.Single(result.Data!);
            Assert.Equal("Ресторан Веранда", result.Data!.First().Name);
        }

        [Fact]
        public async Task AssignVendorToPlanItemAsync_WhenValid_ShouldCallRepository()
        {
            int planItemId = 10;
            int vendorId = 1;

            var result = await _service.AssignVendorToPlanItemAsync(planItemId, vendorId);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.UpdatePlanItemVendorAsync(planItemId, vendorId, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetRecommendedVendorsAsync_WhenEventOrPlanItemNotFound_ShouldReturnFailure()
        {
            int eventId = 1;
            int planItemId = 99;

            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(new Event { Id = eventId });
            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(new List<PlanItem>());

            var result = await _service.GetRecommendedVendorsAsync(eventId, planItemId);

            Assert.False(result.IsSuccess);
            Assert.Equal("Подію або завдання не знайдено.", result.ErrorMessage);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 13: КОНТРОЛЬ БЮДЖЕТУ ТА ПОПЕРЕДЖЕННЯ ПРО ПЕРЕВИЩЕННЯ
        // =========================================================================

        [Fact]
        public async Task GetEventFinancialBalanceAsync_WhenActuallyPaidExceedsBudget_ShouldReturnNegativeLeftoverWhenPlannedExceedsBudget()
        {
            int eventId = 1;
            var ev = new Event { Id = eventId, Budget = 30000m };
            var planItems = new List<PlanItem> { new PlanItem { Id = 1, Cost = 35000m } };
            var transactions = new List<ExpenseTransaction> { new ExpenseTransaction { PlanItemId = 1, Amount = 33000m } };

            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(ev);
            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(planItems);
            _mockRepo.Setup(r => r.GetTransactionsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(transactions);

            var result = await _service.GetEventFinancialBalanceAsync(eventId);

            Assert.True(result.IsSuccess);
            Assert.NotNull(result.Data);
            Assert.Equal(30000m, result.Data!.TotalBudget);
            Assert.Equal(33000m, result.Data!.ActuallyPaid);
            Assert.Equal(-5000m, result.Data!.LeftoverBudget);
        }

        [Fact]
        public async Task GetEventFinancialBalanceAsync_WhenPaidWithinBudget_ShouldComputeRemainingToPay()
        {
            int eventId = 2;
            var ev = new Event { Id = eventId, Budget = 30000m };
            var planItems = new List<PlanItem> { new PlanItem { Id = 1, Cost = 25000m } };
            var transactions = new List<ExpenseTransaction> { new ExpenseTransaction { PlanItemId = 1, Amount = 15000m } };

            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(ev);
            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(planItems);
            _mockRepo.Setup(r => r.GetTransactionsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(transactions);

            var result = await _service.GetEventFinancialBalanceAsync(eventId);

            Assert.True(result.IsSuccess);
            Assert.NotNull(result.Data);
            Assert.Equal(10000m, result.Data!.RemainingToPay);
            Assert.Equal(5000m, result.Data!.LeftoverBudget);
        }

        [Fact]
        public async Task GetEventFinancialBalanceAsync_ForBudgetCheck_WhenEventNotFound_ShouldReturnFailure()
        {
            int nonExistentEventId = 999;
            _mockRepo.Setup(r => r.GetByIdAsync(nonExistentEventId, It.IsAny<CancellationToken>())).ReturnsAsync((Event?)null);

            var result = await _service.GetEventFinancialBalanceAsync(nonExistentEventId);

            Assert.False(result.IsSuccess);
            Assert.Equal("Подію не знайдено.", result.ErrorMessage);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 14: ГЕНЕРАЦІЯ ТА ФОРМУВАННЯ ЗАПРОШЕНЬ
        // =========================================================================

        [Fact]
        public async Task GetOrCreateModelInvitationAsync_WhenInvitationExists_ShouldReturnItWithoutCreatingNew()
        {
            int eventId = 1;
            var existingInvitation = new Invitation { Id = 1, EventId = eventId, CustomText = "Важливе запрошення" };

            _mockRepo.Setup(r => r.GetInvitationByEventIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(existingInvitation);

            var result = await _service.GetOrCreateModelInvitationAsync(eventId);

            Assert.True(result.IsSuccess);
            Assert.Equal("Важливе запрошення", result.Data!.CustomText);
            _mockRepo.Verify(r => r.SaveInvitationAsync(It.IsAny<Invitation>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GetOrCreateModelInvitationAsync_WhenEventNotFound_ShouldReturnFailure()
        {
            int eventId = 99;
            _mockRepo.Setup(r => r.GetInvitationByEventIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync((Invitation?)null);
            _mockRepo.Setup(r => r.GetByIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync((Event?)null);

            var result = await _service.GetOrCreateModelInvitationAsync(eventId);

            Assert.False(result.IsSuccess);
            Assert.Equal("Подію не знайдено.", result.ErrorMessage);
        }

        [Fact]
        public async Task SaveInvitationChangesAsync_WhenInvitationIsNull_ShouldReturnFailure()
        {
            var result = await _service.SaveInvitationChangesAsync(null!);

            Assert.False(result.IsSuccess);
            Assert.Equal("Дані запрошення відсутні.", result.ErrorMessage);
        }

        [Fact]
        public async Task SaveInvitationChangesAsync_WhenTextIsEmpty_ShouldReturnFailure()
        {
            var invalidInvitation = new Invitation { Id = 1, CustomText = "   " };

            var result = await _service.SaveInvitationChangesAsync(invalidInvitation);

            Assert.False(result.IsSuccess);
            Assert.Equal("Текст запрошення не може бути порожнім.", result.ErrorMessage);
            _mockRepo.Verify(r => r.SaveInvitationAsync(It.IsAny<Invitation>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 15: КЕРУВАННЯ ПРИМІТКАМИ ГОСТЯ (Guest Notes Management)
        // =========================================================================

        [Fact]
        public async Task UpdateGuestAsync_WhenGuestDataIsValid_ShouldUpdateInDatabase()
        {
            var guestToUpdate = new Guest { Id = 5, Name = "Ірина", Notes = "Алергія на горіхи", Status = "Confirmed" };

            _mockRepo.Setup(r => r.UpdateGuestAsync(guestToUpdate, It.IsAny<CancellationToken>()))
                     .Returns(Task.CompletedTask);

            var result = await _service.UpdateGuestAsync(guestToUpdate);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.UpdateGuestAsync(guestToUpdate, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task UpdateGuestAsync_WhenGuestIsNull_ShouldReturnFailure()
        {
            Guest? guestToUpdate = null;

            var result = await _service.UpdateGuestAsync(guestToUpdate!);

            Assert.False(result.IsSuccess);
            Assert.Equal("Дані гостя відсутні.", result.ErrorMessage);
            _mockRepo.Verify(r => r.UpdateGuestAsync(It.IsAny<Guest>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 16: ВИДАЛЕННЯ ЕЛЕМЕНТІВ ТА ПІДТВЕРДЖЕННЯ (Delete & Confirmation)
        // =========================================================================

        [Fact]
        public async Task DeleteEventAsync_WhenExists_ShouldDeleteSuccessfully()
        {
            int eventId = 1;
            _mockRepo.Setup(r => r.DeleteAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

            var result = await _service.DeleteEventAsync(eventId);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.DeleteAsync(eventId, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task DeleteGuestAsync_WhenGuestNotFound_ForDeleteConfirmation_ShouldReturnFailure()
        {
            int nonExistentGuestId = 404;
            _mockRepo.Setup(r => r.DeleteGuestAsync(nonExistentGuestId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

            var result = await _service.DeleteGuestAsync(nonExistentGuestId);

            Assert.False(result.IsSuccess);
            Assert.Equal("Гостя не знайдено для видалення.", result.ErrorMessage);
            _mockRepo.Verify(r => r.DeleteGuestAsync(nonExistentGuestId, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task DeleteEventAsync_WhenIdIsInvalid_ForDeleteConfirmation_ShouldReturnFailure()
        {
            int invalidEventId = 0;

            var result = await _service.DeleteEventAsync(invalidEventId);

            Assert.False(result.IsSuccess);
            Assert.Equal("ID події має бути більше нуля.", result.ErrorMessage);
            _mockRepo.Verify(r => r.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 17: ВІЗУАЛЬНА РОЗСАДКА ГОСТЕЙ ЗА СТОЛАМИ (Seating & Guest Allocation)
        // =========================================================================

        [Fact]
        public async Task AssignGuestToTableAsync_WhenValid_ShouldSucceed()
        {
            int guestId = 1;
            int tableId = 5;
            _mockRepo.Setup(r => r.AssignGuestToTableAsync(guestId, tableId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(true);

            var result = await _service.AssignGuestToTableAsync(guestId, tableId);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.AssignGuestToTableAsync(guestId, tableId, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task AddTableAsync_WhenCapacityIsInvalid_ShouldReturnFailure()
        {
            int eventId = 1;
            string tableName = "VIP";
            int invalidCapacity = -2;

            var result = await _service.AddTableAsync(eventId, tableName, invalidCapacity);

            Assert.False(result.IsSuccess);
            Assert.Equal("Місткість столу має бути більшою за нуль.", result.ErrorMessage);
            _mockRepo.Verify(r => r.AddTableAsync(It.IsAny<SeatingTable>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task AssignGuestToTableAsync_WhenRepositoryReturnsFalse_ShouldReturnFailure()
        {
            int invalidGuestId = 999;
            int tableId = 1;
            _mockRepo.Setup(r => r.AssignGuestToTableAsync(invalidGuestId, tableId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(false);

            var result = await _service.AssignGuestToTableAsync(invalidGuestId, tableId);

            Assert.False(result.IsSuccess);
            Assert.Equal("Не вдалося оновити розсадку гостя.", result.ErrorMessage);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 18: ФІЛЬТРАЦІЯ ТА СОРТУВАННЯ ПУНКТІВ ПЛАНУ (Filter & Sort Plan Items)
        // =========================================================================

        [Fact]
        public async Task GetFilteredAndSortedPlanItemsAsync_ByCostDescending_ShouldReturnSortedByService()
        {
            int eventId = 1;
            var planItems = new List<PlanItem>
            {
                new PlanItem { Id = 1, Title = "Фотограф", Cost = 5000m, Status = "Completed", OrderIndex = 1 },
                new PlanItem { Id = 2, Title = "Локація", Cost = 25000m, Status = "NotStarted", OrderIndex = 2 },
                new PlanItem { Id = 3, Title = "Торт", Cost = 3000m, Status = "InProgress", OrderIndex = 3 }
            };
            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(planItems);

            var result = await _service.GetFilteredAndSortedPlanItemsAsync(eventId, sortBy: "cost", descending: true);

            Assert.True(result.IsSuccess);
            Assert.NotNull(result.Data);
            Assert.Equal(25000m, result.Data!.First().Cost);
            Assert.Equal(3000m, result.Data!.Last().Cost);
        }

        [Fact]
        public async Task GetFilteredAndSortedPlanItemsAsync_ByStatusNotStarted_ShouldReturnFilteredByService()
        {
            int eventId = 1;
            var planItems = new List<PlanItem>
            {
                new PlanItem { Id = 1, Title = "Фотограф", Status = "Completed", OrderIndex = 1 },
                new PlanItem { Id = 2, Title = "Локація", Status = "NotStarted", OrderIndex = 2 },
                new PlanItem { Id = 3, Title = "Торт", Status = "NotStarted", OrderIndex = 3 }
            };
            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(planItems);

            var result = await _service.GetFilteredAndSortedPlanItemsAsync(eventId, statusFilter: "NotStarted");

            Assert.True(result.IsSuccess);
            Assert.NotNull(result.Data);
            Assert.Equal(2, result.Data!.Count);
            Assert.All(result.Data!, item => Assert.Equal("NotStarted", item.Status));
        }

        [Fact]
        public async Task GetFilteredAndSortedPlanItemsAsync_WhenEventIdIsInvalid_ShouldReturnFailure()
        {
            int invalidEventId = 0;

            var result = await _service.GetFilteredAndSortedPlanItemsAsync(invalidEventId);

            Assert.False(result.IsSuccess);
            Assert.Equal("ID події має бути більше нуля.", result.ErrorMessage);
            _mockRepo.Verify(r => r.GetPlanItemsByEventIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 19: КОНТРОЛЬ МІСТКОСТІ СТОЛУ ПРИ РОЗСАДЦІ (Table Capacity Guard)
        // =========================================================================

        [Fact]
        public async Task AssignGuestWithCapacityCheckAsync_WhenTableHasFreeSeats_ShouldSucceed()
        {
            int eventId = 1;
            int guestId = 2;
            int tableId = 10;

            var tables = new List<SeatingTable> { new SeatingTable { Id = tableId, EventId = eventId, Name = "Стіл 1", Capacity = 4 } };
            var guests = new List<Guest>
            {
                new Guest { Id = 1, Name = "Олена", EventId = eventId, TableId = tableId },
                new Guest { Id = guestId, Name = "Марко", EventId = eventId, TableId = null }
            };

            _mockRepo.Setup(r => r.GetTablesByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(tables);
            _mockRepo.Setup(r => r.GetGuestsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(guests);
            _mockRepo.Setup(r => r.AssignGuestToTableAsync(guestId, tableId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

            var result = await _service.AssignGuestWithCapacityCheckAsync(eventId, guestId, tableId);

            Assert.True(result.IsSuccess);
            _mockRepo.Verify(r => r.AssignGuestToTableAsync(guestId, tableId, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task AssignGuestWithCapacityCheckAsync_WhenTableIsFull_ShouldReturnFailure()
        {
            int eventId = 1;
            int newGuestId = 3;
            int tableId = 10;

            var tables = new List<SeatingTable> { new SeatingTable { Id = tableId, EventId = eventId, Name = "VIP", Capacity = 2 } };
            var guests = new List<Guest>
            {
                new Guest { Id = 1, Name = "Гість 1", EventId = eventId, TableId = tableId },
                new Guest { Id = 2, Name = "Гість 2", EventId = eventId, TableId = tableId },
                new Guest { Id = newGuestId, Name = "Гість 3", EventId = eventId, TableId = null }
            };

            _mockRepo.Setup(r => r.GetTablesByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(tables);
            _mockRepo.Setup(r => r.GetGuestsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(guests);

            var result = await _service.AssignGuestWithCapacityCheckAsync(eventId, newGuestId, tableId);

            Assert.False(result.IsSuccess);
            Assert.Contains("вже заповнений", result.ErrorMessage);
            _mockRepo.Verify(r => r.AssignGuestToTableAsync(It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task AssignGuestWithCapacityCheckAsync_WhenTableNotFound_ShouldReturnFailure()
        {
            int eventId = 1;
            int guestId = 2;
            int missingTableId = 999;

            _mockRepo.Setup(r => r.GetTablesByEventIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new List<SeatingTable>());

            var result = await _service.AssignGuestWithCapacityCheckAsync(eventId, guestId, missingTableId);

            Assert.False(result.IsSuccess);
            Assert.Equal("Обраний стіл не знайдено.", result.ErrorMessage);
            _mockRepo.Verify(r => r.AssignGuestToTableAsync(It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 20: ОСОБЛИВІ ПРИМІТКИ ТА УМОВИ РОЗСАДКИ ГОСТЯ (Seating Notes)
        // =========================================================================

        [Fact]
        public async Task UpdateGuestSeatingNotesAsync_WhenNoteIsValid_ShouldSaveNoteToGuest()
        {
            int eventId = 1;
            int guestId = 5;
            string note = "👶 З дитиною (дитяче крісло)";
            var guests = new List<Guest> { new Guest { Id = guestId, EventId = eventId, Name = "Ірина", Notes = "" } };

            _mockRepo.Setup(r => r.GetGuestsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(guests);
            _mockRepo.Setup(r => r.UpdateGuestAsync(It.IsAny<Guest>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

            var result = await _service.UpdateGuestSeatingNotesAsync(eventId, guestId, note);

            Assert.True(result.IsSuccess);
            Assert.Equal(note, guests[0].Notes);
            _mockRepo.Verify(r => r.UpdateGuestAsync(guests[0], It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task UpdateGuestSeatingNotesAsync_WhenNoteExceeds300Chars_ShouldReturnFailure()
        {
            int eventId = 1;
            int guestId = 5;
            string tooLongNote = new string('А', 305);

            var result = await _service.UpdateGuestSeatingNotesAsync(eventId, guestId, tooLongNote);

            Assert.False(result.IsSuccess);
            Assert.Equal("Примітка розсадки не може перевищувати 300 символів.", result.ErrorMessage);
            _mockRepo.Verify(r => r.UpdateGuestAsync(It.IsAny<Guest>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task UpdateGuestSeatingNotesAsync_WhenGuestNotFound_ShouldReturnFailure()
        {
            int eventId = 1;
            int missingGuestId = 404;

            _mockRepo.Setup(r => r.GetGuestsByEventIdAsync(eventId, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new List<Guest>());

            var result = await _service.UpdateGuestSeatingNotesAsync(eventId, missingGuestId, "💑 Пара");

            Assert.False(result.IsSuccess);
            Assert.Equal("Гостя не знайдено.", result.ErrorMessage);
            _mockRepo.Verify(r => r.UpdateGuestAsync(It.IsAny<Guest>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 21: ІНДИКАЦІЯ ПЕРЕВИЩЕННЯ ВАРТОСТІ ПУНКТУ ПЛАНУ В ІСТОРІЇ ОПЛАТ
        // =========================================================================

        [Fact]
        public async Task GetTransactionsWithPlanStatusAsync_WhenPaidExceedsPlanCost_ShouldMarkOverrun()
        {
            int eventId = 1;
            var planItems = new List<PlanItem>
            {
                new PlanItem { Id = 10, EventId = eventId, Title = "Декор", Cost = 3000m }
            };
            var transactions = new List<ExpenseTransaction>
            {
                new ExpenseTransaction { Id = 1, PlanItemId = 10, Amount = 5000m, Note = "декор" }
            };

            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(planItems);
            _mockRepo.Setup(r => r.GetTransactionsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(transactions);

            var result = await _service.GetTransactionsWithPlanStatusAsync(eventId);

            Assert.True(result.IsSuccess);
            Assert.NotNull(result.Data);
            Assert.Single(result.Data!);
            Assert.True(result.Data![0].IsPlanExceeded);
            Assert.NotNull(result.Data![0].OverrunText);
            string normalizedOverrun = result.Data![0].OverrunText!.Replace('\u00A0', ' ').Replace('\u202F', ' ');
            Assert.Contains("Перевищено план", normalizedOverrun);
            Assert.Contains("+2 000 грн", normalizedOverrun);
        }

        [Fact]
        public async Task GetTransactionsWithPlanStatusAsync_WhenPaidWithinPlanCost_ShouldNotMarkOverrun()
        {
            int eventId = 1;
            var planItems = new List<PlanItem>
            {
                new PlanItem { Id = 10, EventId = eventId, Title = "Декор", Cost = 5000m }
            };
            var transactions = new List<ExpenseTransaction>
            {
                new ExpenseTransaction { Id = 1, PlanItemId = 10, Amount = 3000m, Note = "декор" }
            };

            _mockRepo.Setup(r => r.GetPlanItemsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(planItems);
            _mockRepo.Setup(r => r.GetTransactionsByEventIdAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(transactions);

            var result = await _service.GetTransactionsWithPlanStatusAsync(eventId);

            Assert.True(result.IsSuccess);
            Assert.NotNull(result.Data);
            Assert.Single(result.Data!);
            Assert.False(result.Data![0].IsPlanExceeded);
            Assert.Null(result.Data![0].OverrunText);
        }

        [Fact]
        public async Task GetTransactionsWithPlanStatusAsync_WhenEventIdIsInvalid_ShouldReturnFailure()
        {
            int invalidEventId = 0;

            var result = await _service.GetTransactionsWithPlanStatusAsync(invalidEventId);

            Assert.False(result.IsSuccess);
            Assert.Equal("ID події має бути більше нуля.", result.ErrorMessage);
            _mockRepo.Verify(r => r.GetPlanItemsByEventIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 22: ТАЙМІНГ ТА РОЗКЛАД ПОДІЇ (EventTimelineViewModel)
        // =========================================================================

        private static void ResetTimelineCache(int eventId)
        {
            string path = System.IO.Path.Combine(
                AppContext.BaseDirectory,
                "Timelines",
                $"event_{eventId}_timeline.json");
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void EventTimelineViewModel_WhenCreated_ShouldInitializeDefaultsAndTitle()
        {
            ResetTimelineCache(9301);
            var vm = new EventStore.Avalonia.ViewModels.EventTimelineViewModel(9301, "Весілля Анни");

            Assert.Equal(9301, vm.EventId);
            Assert.Equal("Весілля Анни", vm.EventTitle);
            Assert.Equal("12:00", vm.StartTimeText);
            Assert.Equal(30m, vm.DurationMinutes);
            Assert.True(vm.IsEmpty);
            Assert.Null(vm.ValidationMessage);
        }

        [Fact]
        public void AddSlotCommand_ForTimeline_WhenValid_ShouldAddSlotAndShiftStartTime()
        {
            ResetTimelineCache(9302);
            var vm = new EventStore.Avalonia.ViewModels.EventTimelineViewModel(9302, "Корпоратив")
            {
                StartTimeText = "14:00",
                Title = "Збір гостей",
                ResponsibleOrLocation = "Головний зал",
                DurationMinutes = 45m
            };

            vm.AddSlotCommand.Execute(null);

            Assert.False(vm.IsEmpty);
            Assert.Single(vm.Slots);
            Assert.Equal(new TimeSpan(14, 0, 0), vm.Slots[0].StartTime);
            Assert.Equal(new TimeSpan(14, 45, 0), vm.Slots[0].EndTime);
            Assert.Equal("14:45", vm.StartTimeText);
            Assert.Equal(string.Empty, vm.Title);
            Assert.Contains("45 хв", vm.TotalDurationText);
            Assert.Contains("14:45", vm.EstimatedEndTimeText);
        }

        [Fact]
        public void AddSlotCommand_ForTimeline_WhenTitleOrTimeInvalid_ShouldSetValidationError()
        {
            ResetTimelineCache(9303);
            ResetTimelineCache(9304);

            var vmEmptyTitle = new EventStore.Avalonia.ViewModels.EventTimelineViewModel(9303, "Подія")
            {
                Title = "   "
            };
            vmEmptyTitle.AddSlotCommand.Execute(null);
            Assert.Equal("Введіть назву етапу або активності.", vmEmptyTitle.ValidationMessage);
            Assert.True(vmEmptyTitle.IsEmpty);

            var vmBadTime = new EventStore.Avalonia.ViewModels.EventTimelineViewModel(9304, "Подія")
            {
                StartTimeText = "25:99",
                Title = "Етап"
            };
            vmBadTime.AddSlotCommand.Execute(null);
            Assert.Equal(
                "Вкажіть коректний час початку у форматі ГГ:ХХ (наприклад, 14:30).",
                vmBadTime.ValidationMessage);
            Assert.True(vmBadTime.IsEmpty);
        }

        [Fact]
        public void RemoveSlotCommand_ForTimeline_ShouldRemoveSlotAndResetSummaryWhenEmpty()
        {
            ResetTimelineCache(9305);
            var vm = new EventStore.Avalonia.ViewModels.EventTimelineViewModel(9305, "Ювілей")
            {
                StartTimeText = "15:00",
                Title = "Фуршет",
                DurationMinutes = 60m
            };
            vm.AddSlotCommand.Execute(null);

            vm.RemoveSlotCommand.Execute(vm.Slots.First());

            Assert.True(vm.IsEmpty);
            Assert.Contains("0 хв", vm.TotalDurationText);
            Assert.Contains("—", vm.EstimatedEndTimeText);
        }

        [Fact]
        public void AutoChainTimesCommand_ForTimeline_ShouldAlignSlotsSequentially()
        {
            ResetTimelineCache(9306);
            var vm = new EventStore.Avalonia.ViewModels.EventTimelineViewModel(9306, "Гала-вечір");
            vm.Slots.Clear();
            vm.Slots.Add(new EventStore.Avalonia.Models.TimelineSlotItem
            {
                StartTime = new TimeSpan(18, 0, 0),
                Title = "Реєстрація",
                ResponsibleOrLocation = "Хол",
                DurationMinutes = 60
            });
            vm.Slots.Add(new EventStore.Avalonia.Models.TimelineSlotItem
            {
                StartTime = new TimeSpan(19, 30, 0),
                Title = "Програма",
                ResponsibleOrLocation = "Сцена",
                DurationMinutes = 90
            });

            vm.AutoChainTimesCommand.Execute(null);

            Assert.Equal(new TimeSpan(19, 0, 0), vm.Slots[1].StartTime);
            Assert.Equal(new TimeSpan(20, 30, 0), vm.Slots[1].EndTime);
            Assert.Equal("20:30", vm.StartTimeText);
            Assert.Contains("2 год 30 хв", vm.TotalDurationText);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 23: ЖУРНАЛ ЗАПИТІВ НА ЗМІНИ ТА РЕВІЗІЙ (ChangeLogViewModel)
        // =========================================================================

        private static int changeLogIdSeed = 500000;

        private static int NextChangeLogEventId() =>
            System.Threading.Interlocked.Increment(ref changeLogIdSeed);

        [Fact]
        public void ChangeLogViewModel_WhenCreated_ShouldInitializeDefaultsAndEmptyState()
        {
            int eventId = NextChangeLogEventId();
            var vm = new EventStore.Avalonia.ViewModels.ChangeLogViewModel(eventId, "День народження Марії");

            Assert.Equal(eventId, vm.EventId);
            Assert.Equal("День народження Марії", vm.EventTitle);
            Assert.Equal("Бюджет", vm.SelectedCategory);
            Assert.Equal("Усі", vm.SelectedFilter);
            Assert.True(vm.IsEmpty);
            Assert.Empty(vm.VisibleItems);
            Assert.Null(vm.ValidationMessage);
            Assert.Contains("Усього змін: 0", vm.SummaryStatsText);
        }

        [Fact]
        public void AddChangeRequestCommand_ForChangeLog_WhenSummaryIsEmpty_ShouldSetValidationError()
        {
            int eventId = NextChangeLogEventId();
            var vm = new EventStore.Avalonia.ViewModels.ChangeLogViewModel(eventId, "Весілля")
            {
                Summary = "   "
            };

            vm.AddChangeRequestCommand.Execute(null);

            Assert.True(vm.IsEmpty);
            Assert.Equal("Опишіть, яка саме зміна потрібна та чому.", vm.ValidationMessage);
        }

        [Fact]
        public void AddChangeRequestCommand_ForChangeLog_WhenValid_ShouldAddEntryAndUpdateStats()
        {
            int eventId = NextChangeLogEventId();
            var vm = new EventStore.Avalonia.ViewModels.ChangeLogViewModel(eventId, "Корпоратив")
            {
                SelectedCategory = "Гості",
                RequestedBy = "Координатор",
                Summary = "Додати 5 місць за основним столом"
            };

            vm.AddChangeRequestCommand.Execute(null);

            Assert.False(vm.IsEmpty);
            Assert.Single(vm.VisibleItems);
            Assert.Null(vm.ValidationMessage);

            var entry = vm.VisibleItems.First();
            Assert.Equal("Гості", entry.Category);
            Assert.Equal("Координатор", entry.RequestedBy);
            Assert.Equal("Додати 5 місць за основним столом", entry.Summary);
            Assert.Equal("Очікує", entry.Status);

            Assert.Equal(string.Empty, vm.Summary);
            Assert.Equal(string.Empty, vm.RequestedBy);
            Assert.Contains("Усього змін: 1", vm.SummaryStatsText);
            Assert.Contains("Очікують: 1", vm.SummaryStatsText);
        }

        [Fact]
        public void ApproveAndRejectCommands_ForChangeLog_ShouldUpdateStatusAndFilterResults()
        {
            int eventId = NextChangeLogEventId();
            var vm = new EventStore.Avalonia.ViewModels.ChangeLogViewModel(eventId, "Конференція");
            vm.SelectedCategory = "Таймінг";
            vm.RequestedBy = "Клієнт";
            vm.Summary = "Пересунути каву-брейк на 15 хвилин";
            vm.AddChangeRequestCommand.Execute(null);

            vm.SelectedCategory = "Локація";
            vm.RequestedBy = "Підрядник";
            vm.Summary = "Замінити проектор у малому залі";
            vm.AddChangeRequestCommand.Execute(null);

            var secondItem = vm.VisibleItems[0];
            var firstItem = vm.VisibleItems[1];

            vm.ApproveItemCommand.Execute(firstItem);
            vm.RejectItemCommand.Execute(secondItem);

            Assert.Equal("Погоджено", firstItem.Status);
            Assert.Equal("Відхилено", secondItem.Status);
            Assert.Contains("Погоджено: 1", vm.SummaryStatsText);
            Assert.Contains("Очікують: 0", vm.SummaryStatsText);

            vm.SelectedFilter = "Погоджено";
            Assert.Single(vm.VisibleItems);
            Assert.Equal(firstItem.Id, vm.VisibleItems[0].Id);

            vm.SelectedFilter = "Відхилено";
            Assert.Single(vm.VisibleItems);
            Assert.Equal(secondItem.Id, vm.VisibleItems[0].Id);
        }

        [Fact]
        public void RemoveItemCommand_ForChangeLog_ShouldDeleteEntryAndResetEmptyState()
        {
            int eventId = NextChangeLogEventId();
            var vm = new EventStore.Avalonia.ViewModels.ChangeLogViewModel(eventId, "Ювілей")
            {
                SelectedCategory = "Бюджет",
                RequestedBy = "Організатор",
                Summary = "Уточнити аванс за декор"
            };
            vm.AddChangeRequestCommand.Execute(null);

            var itemToDelete = vm.VisibleItems.First();
            vm.RemoveItemCommand.Execute(itemToDelete);

            Assert.True(vm.IsEmpty);
            Assert.Empty(vm.VisibleItems);
            Assert.Contains("Усього змін: 0", vm.SummaryStatsText);
        }

        // =========================================================================
        // ЮЗ-КЕЙС 24: ВІШЛІСТ ПОДІЇ ТА РОЗПОДІЛ МІЖ ГОСТЯМИ (GuestGiftsViewModel)
        // =========================================================================

        private static int guestGiftIdSeed = 600000;

        private static int NextGuestGiftEventId() =>
            System.Threading.Interlocked.Increment(ref guestGiftIdSeed);

        [Fact]
        public async Task GuestGiftsViewModel_WhenLoadedWithGuests_ShouldPopulateGuestSelector()
        {
            int eventId = NextGuestGiftEventId();
            var mockRepo = new Moq.Mock<IEventRepository>();
            mockRepo.Setup(r => r.GetGuestsByEventIdAsync(eventId, default))
                .ReturnsAsync(new List<Guest>
                {
                    new Guest { Id = 1, EventId = eventId, Name = "Олена Коваль" },
                    new Guest { Id = 2, EventId = eventId, Name = "Олег Мельник" },
                });

            var vm = new EventStore.Avalonia.ViewModels.GuestGiftsViewModel(eventId, "День народження", mockRepo.Object);
            await vm.LoadEventGuestsAsync();

            Assert.False(vm.HasNoInvitedGuests);
            Assert.Contains("Олена Коваль", vm.AvailableGuests);
            Assert.Contains("Олег Мельник", vm.AvailableGuests);
            Assert.True(vm.IsEmpty);
        }

        [Fact]
        public void AddGiftCommand_ForWishList_WhenInvalidInput_ShouldSetValidationError()
        {
            int eventId = NextGuestGiftEventId();
            var vm = new EventStore.Avalonia.ViewModels.GuestGiftsViewModel(eventId, "Весілля");

            vm.GiftTitle = "   ";
            vm.AddGiftCommand.Execute(null);
            Assert.Equal("Введіть назву бажаного подарунка у вішліст.", vm.ValidationMessage);
            Assert.True(vm.IsEmpty);

            vm.GiftTitle = "Кавоварка";
            vm.EstimatedCostText = "-100";
            vm.AddGiftCommand.Execute(null);
            Assert.Equal("Вкажіть коректну орієнтовну вартість (0 або більше).", vm.ValidationMessage);
            Assert.True(vm.IsEmpty);
        }

        [Fact]
        public async Task AddAndAssignGuest_ForWishList_ShouldLinkExistingGuestAndUpdateStatus()
        {
            int eventId = NextGuestGiftEventId();
            var mockRepo = new Moq.Mock<IEventRepository>();
            mockRepo.Setup(r => r.GetGuestsByEventIdAsync(eventId, default))
                .ReturnsAsync(new List<Guest>
                {
                    new Guest { Id = 10, EventId = eventId, Name = "Ірина Савченко" },
                });

            var vm = new EventStore.Avalonia.ViewModels.GuestGiftsViewModel(eventId, "Ювілей", mockRepo.Object);
            await vm.LoadEventGuestsAsync();

            vm.GiftTitle = "Набір келихів";
            vm.EstimatedCostText = "1200";
            vm.AddGiftCommand.Execute(null);

            var item = vm.VisibleGifts.Single();
            Assert.Equal("Вільне", item.Status);
            Assert.False(item.HasAssignedGuest);

            vm.SelectedGuestOption = "Ірина Савченко";
            vm.AssignSelectedGuestCommand.Execute(item);

            Assert.Equal("Заброньовано", item.Status);
            Assert.Equal("Ірина Савченко", item.AssignedGuestName);
            Assert.Contains("Заброньовано: 1", vm.SummaryStatsText);

            vm.ReleaseGuestCommand.Execute(item);
            Assert.Equal("Вільне", item.Status);
            Assert.False(item.HasAssignedGuest);

            vm.MarkGiftedCommand.Execute(item);
            Assert.Equal("Подаровано", item.Status);
            Assert.Contains("Подаровано: 1", vm.SummaryStatsText);
        }
    }
}