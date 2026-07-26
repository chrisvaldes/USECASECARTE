using API.Application.DTO;
using API.Application.Repository.IRepository;
using API.Application.Services;
using API.Application.Services.IServices;
using API.Constantes;
using API.Domain.Entities;
using API.Hubs;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using SYSGES_MAGs.Helpers;
using Xunit;

namespace API.Tests
{
    public class MagProcessingServiceTests
    {
        private readonly Mock<ILogger<MagProcessingService>> _loggerMock;
        private readonly Mock<IHttpContextAccessor> _httpContextAccessorMock;
        private readonly Mock<ITypeMagRepository> _typeMagRepositoryMock;
        private readonly Mock<IBkmvtiRepository> _bkmvtiRepositoryMock;
        private readonly Mock<IComptesOuvertRepository> _comptesOuvertRepositoryMock;
        private readonly Mock<IComptesDebiteRedevCarteRepository> _comptesDebiteRedevCarteRepositoryMock;
        private readonly Mock<IEmailService> _emailServiceMock;
        private readonly Mock<MagProcessingHelper> _helperMock;
        private readonly Mock<IHubContext<ProgressHub>> _hubContextMock;
        private readonly MagProcessingService _service;
        private readonly DbContextOptions<ApplicationDbContext> _dbContextOptions;

        public MagProcessingServiceTests()
        {
            _loggerMock = new Mock<ILogger<MagProcessingService>>();
            _httpContextAccessorMock = new Mock<IHttpContextAccessor>();
            _typeMagRepositoryMock = new Mock<ITypeMagRepository>();
            _bkmvtiRepositoryMock = new Mock<IBkmvtiRepository>();
            _comptesOuvertRepositoryMock = new Mock<IComptesOuvertRepository>();
            _comptesDebiteRedevCarteRepositoryMock = new Mock<IComptesDebiteRedevCarteRepository>();
            _emailServiceMock = new Mock<IEmailService>();
            _hubContextMock = new Mock<IHubContext<ProgressHub>>();

            // InMemory Database pour éviter la vraie base
            _dbContextOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: $"TestDB_{Guid.NewGuid()}")
                .Options;

            // Utilisation du constructeur sans paramètre de MagProcessingHelper
            // (CallBase = true pour exécuter les vraies méthodes si non mockées)
            _helperMock = new Mock<MagProcessingHelper>() { CallBase = true };

            _service = new MagProcessingService(
                _loggerMock.Object,
                _httpContextAccessorMock.Object,
                _typeMagRepositoryMock.Object,
                _bkmvtiRepositoryMock.Object,
                It.IsAny<IServiceScopeFactory>(),
                new ApplicationDbContext(_dbContextOptions),
                _emailServiceMock.Object,
                _comptesOuvertRepositoryMock.Object,
                _comptesDebiteRedevCarteRepositoryMock.Object,
                _helperMock.Object,
                _hubContextMock.Object
            );
        }

        // ============================================================
        // Tests unitaires pour les validations métier
        // ============================================================

        [Fact]
        public async Task ProcessTxtExcelFiles_EndPeriodBeforeStartPeriod_ReturnsFail()
        {
            // Arrange
            var input = new InputModel
            {
                StartPeriod = new DateTime(2025, 06, 01),
                EndPeriod = new DateTime(2025, 01, 01), // Antérieur au début
            };

            // Act
            var result = await _service.ProcessTxtExcelFiles(input);

            // Assert
            Assert.False(result.Success);
            Assert.Contains("période de début doit être inférieur", result.Message);
        }

        [Fact]
        public async Task ProcessTxtExcelFiles_EndPeriodGreaterThanToday_ReturnsFail()
        {
            // Arrange
            var input = new InputModel
            {
                StartPeriod = new DateTime(2025, 01, 01),
                EndPeriod = DateTime.Today.AddDays(1), // Dans le futur
            };

            // Act
            var result = await _service.ProcessTxtExcelFiles(input);

            // Assert
            Assert.False(result.Success);
            Assert.Contains("ne peut être supérieur à la date du jour", result.Message);
        }

        [Fact]
        public async Task ProcessTxtExcelFiles_DurationLessThanOneMonth_ReturnsFail()
        {
            // Arrange
            var input = new InputModel
            {
                StartPeriod = new DateTime(2025, 01, 01),
                EndPeriod = new DateTime(2025, 01, 15), // Moins d'un mois
            };

            // Act
            var result = await _service.ProcessTxtExcelFiles(input);

            // Assert
            Assert.False(result.Success);
            Assert.Contains("différence >= 1", result.Message);
        }

        [Fact]
        public async Task ProcessTxtExcelFiles_TypeMagAlreadyExists_ReturnsFail()
        {
            // Arrange
            _typeMagRepositoryMock
                .Setup(repo => repo.IsTypeMagExist(It.IsAny<DateTimeOffset>()))
                .ReturnsAsync(new TypeMag { Id = Guid.NewGuid() }); // existe déjà

            var input = new InputModel
            {
                StartPeriod = new DateTime(2025, 01, 01),
                EndPeriod = new DateTime(2025, 03, 01),
            };

            // Act
            var result = await _service.ProcessTxtExcelFiles(input);

            // Assert
            Assert.False(result.Success);
            Assert.Contains("déjà récupéré", result.Message);
        }

        [Fact]
        public async Task ProcessTxtExcelFiles_InvalidExcelFile_ReturnsFail()
        {
            // Arrange
            _typeMagRepositoryMock
                .Setup(repo => repo.IsTypeMagExist(It.IsAny<DateTimeOffset>()))
                .ReturnsAsync((TypeMag?)null); // pas d'existant

            var input = new InputModel
            {
                StartPeriod = new DateTime(2025, 01, 01),
                EndPeriod = new DateTime(2025, 03, 01),
                Apprint = new FormFile(new MemoryStream(), 0, 0, "apprint", "apprint.txt"),
                OpenAccount = new FormFile(new MemoryStream(), 0, 0, "open", "open.xlsx"),
                ActiveAccount = new FormFile(new MemoryStream(), 0, 0, "active", "active.xlsx"),
                DateLastSouPackEchu = new FormFile(new MemoryStream(), 0, 0, "ddsou", "ddsou.xlsx"),
                ActivePackage = new FormFile(new MemoryStream(), 0, 0, "pack", "pack.xlsx"),
                CtxAccount = new FormFile(new MemoryStream(), 0, 0, "ctx", "ctx.xlsx"),
                AccountHisDebiteByRedevCard = new FormFile(new MemoryStream(), 0, 0, "hist", "hist.xlsx"),
            };

            // Act
            var result = await _service.ProcessTxtExcelFiles(input);

            // Assert
            Assert.False(result.Success);
        }
    }
}

