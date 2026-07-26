using API.Application.Repository.IRepository;
using API.Application.Services;
using API.Application.Services.IServices;
using API.Domain.Entities;
using Microsoft.Extensions.Logging;
using Moq;
using SYSGES_MAGs.Helpers;
using Xunit;

namespace API.Tests
{
    public class MagProcessingHelperTests
    {
        // Arrange
        private readonly MagProcessingHelper _helper;
        private readonly Mock<ILogger<MagProcessingService>> _helperLoggerMock;

        public MagProcessingHelperTests()
        {
            _helperLoggerMock = new Mock<ILogger<MagProcessingService>>();

            // Injection du logger mocké via le constructeur complet
            // Les autres dépendances (repository, service) ne sont pas utilisées dans ces tests
            var dummyRepo = new Mock<IComptesDebiteRedevCarteRepository>().Object;
            var dummyTypeMagRepo = new Mock<ITypeMagRepository>().Object;
            var dummyCompteService = new Mock<IComptesOuvertService>().Object;

            _helper = new MagProcessingHelper(
                _helperLoggerMock.Object,
                dummyRepo,
                dummyTypeMagRepo,
                dummyCompteService
            );
        }

        // ============================================================
        // Tests pour GetDateCreationCarte
        // ============================================================

        [Theory]
        [InlineData("260210", "2026-02-10")]
        [InlineData("250101", "2025-01-01")]
        [InlineData("231231", "2023-12-31")]
        public void GetDateCreationCarte_ValidFormat_ReturnsExpectedDate(string input, string expected)
        {
            // Act
            var result = _helper.GetDateCreationCarte(input);

            // Assert
            Assert.Equal(DateTimeOffset.Parse(expected), result);
        }

        [Fact]
        public void GetDateCreationCarte_InvalidFormat_ThrowsException()
        {
            Assert.Throws<Exception>(() => _helper.GetDateCreationCarte("invalid"));
        }

        // ============================================================
        // Tests pour GetDateValiditeCarte
        // ============================================================

        [Fact]
        public void GetDateValiditeCarte_ValidApprint_ReturnsLastDayOfMonth()
        {
            // Arrange
            var apprint = new Apprint
            {
                DateValiditeAgenceCodeDeviseNumeroCompte = "260210123456789012345678"
            };

            // Act
            var result = _helper.GetDateValiditeCarte(apprint);

            // Assert : MM=02, YY=26 => 28/02/2026 (pas bissextile)
            Assert.Equal(new DateTimeOffset(2026, 2, 28, 23, 59, 59, TimeSpan.Zero), result);
        }

        [Fact]
        public void GetDateValiditeCarte_InvalidString_ThrowsException()
        {
            var apprint = new Apprint
            {
                DateValiditeAgenceCodeDeviseNumeroCompte = null
            };

            Assert.Throws<Exception>(() => _helper.GetDateValiditeCarte(apprint));
        }

        // ============================================================
        // Tests pour GetNextSequence
        // ============================================================

        [Fact]
        public void GetNextSequence_IncrementsSequence()
        {
            // Appels séquentiels
            var first = _helper.GetNextSequence();
            var second = _helper.GetNextSequence();

            Assert.NotEqual(first, second);
            Assert.Equal(6, first.Length); // "000001" format
        }

        // ============================================================
        // Tests pour PrixUnitaireCarte
        // ============================================================

        [Theory]
        [InlineData("011", 14906)]
        [InlineData("016", 29813)]
        [InlineData("006", 8705)]
        [InlineData("012", 2504)]
        public void PrixUnitaireCarte_ValidCode_ReturnsPrice(string codeCarte, long expectedPrice)
        {
            var result = _helper.PrixUnitaireCarte(codeCarte);
            Assert.Equal(expectedPrice, result);
        }

        // ============================================================
        // Tests pour DesignationCartes
        // ============================================================

        [Theory]
        [InlineData("CL011", "VISA PLATINUM")]
        [InlineData("IN011", "Nom inconnu")]
        [InlineData("CL016", "VISA INFINITE")]
        [InlineData("CL006", "VISA PREMIER")]
        public void DesignationCartes_KnownCode_ReturnsDesignation(string code, string expected)
        {
            var result = _helper.DesignationCartes(code);
            Assert.Equal(expected, result);
        }

        [Fact]
        public void DesignationCartes_UnknownCode_ReturnsDefault()
        {
            var result = _helper.DesignationCartes("ZZ999");
            Assert.Equal("Nom inconnu", result);
        }

        // ============================================================
        // Tests pour MinPeriode
        // ============================================================

        [Fact]
        public void MinPeriode_P2IncludedInP1_ReturnsP2()
        {
            var p1 = new Periode(new DateTime(2025, 1, 1), new DateTime(2025, 12, 31));
            var p2 = new Periode(new DateTime(2025, 6, 1), new DateTime(2025, 6, 30));

            var min = _helper.MinPeriode(p1, p2);

            Assert.Equal(p2.Debut, min.Debut);
            Assert.Equal(p2.Fin, min.Fin);
        }

        [Fact]
        public void MinPeriode_P1StartsLater_ReturnsP1()
        {
            var p1 = new Periode(new DateTime(2025, 6, 1), new DateTime(2025, 12, 31));
            var p2 = new Periode(new DateTime(2025, 1, 1), new DateTime(2025, 6, 30));

            var min = _helper.MinPeriode(p1, p2);

            Assert.Equal(p1.Debut, min.Debut);
            Assert.Equal(p1.Fin, min.Fin);
        }

        // ============================================================
        // Tests pour NombreMois
        // ============================================================

        [Theory]
        [InlineData("2025-01-01", "2025-03-01", 2)]
        [InlineData("2025-01-01", "2025-01-31", 0)]
        [InlineData("2025-06-01", "2025-12-01", 6)]
        [InlineData("2025-12-01", "2025-01-01", 0)] // fin < debut
        public void NombreMois_ReturnsCorrectCount(string debut, string fin, int expected)
        {
            var result = _helper.NombreMois(
                DateTimeOffset.Parse(debut),
                DateTimeOffset.Parse(fin)
            );
            Assert.Equal(expected, result);
        }

        // ============================================================
        // Tests pour GetIntersectionPeriode
        // ============================================================

        [Fact]
        public void GetIntersectionPeriode_OverlappingPeriodes_ReturnsIntersection()
        {
            var p1 = new Periode(new DateTime(2025, 1, 1), new DateTime(2025, 6, 30));
            var p2 = new Periode(new DateTime(2025, 3, 1), new DateTime(2025, 9, 30));

            var result = _helper.GetIntersectionPeriode(p1, p2);

            Assert.NotNull(result);
            Assert.Equal(new DateTime(2025, 3, 1), result!.Debut);
            Assert.Equal(new DateTime(2025, 6, 30), result.Fin);
        }

        [Fact]
        public void GetIntersectionPeriode_NoOverlap_ReturnsNull()
        {
            var p1 = new Periode(new DateTime(2025, 1, 1), new DateTime(2025, 3, 31));
            var p2 = new Periode(new DateTime(2025, 4, 1), new DateTime(2025, 6, 30));

            var result = _helper.GetIntersectionPeriode(p1, p2);

            Assert.Null(result);
        }

        [Fact]
        public void GetIntersectionPeriode_NullInput_ReturnsNull()
        {
            var result = _helper.GetIntersectionPeriode();
            Assert.Null(result);
        }

        // ============================================================
        // Tests pour GetDureeMois
        // ============================================================

        [Fact]
        public void GetDureeMois_SixMonths_Returns6()
        {
            var p = new Periode(new DateTime(2025, 1, 1), new DateTime(2025, 7, 1));
            var result = _helper.GetDureeMois(p);
            Assert.Equal(6, result);
        }

        // ============================================================
        // Tests pour RemoveAccents
        // ============================================================

        [Theory]
        [InlineData("décembre", "decembre")]
        [InlineData("février", "fevrier")]
        [InlineData("août", "aout")]
        [InlineData("janvier", "janvier")] // déjà sans accent
        [InlineData("", "")]
        [InlineData(null, null)]
        public void RemoveAccents_ReturnsStringWithoutAccents(string input, string expected)
        {
            var result = MagProcessingHelper.RemoveAccents(input);
            Assert.Equal(expected, result);
        }

        // ============================================================
        // Tests pour BuildCodeTarifComplet
        // ============================================================

        [Fact]
        public void BuildCodeTarifComplet_ValidInputs_ReturnsConcatenatedString()
        {
            // estActifCodeTarifNumeroCompte : le 1er caractère (index 0) est le flag actif,
            // les caractères 1-2 sont le code tarifaire (ex: "CL")
            // Donc "ACL12345678901234567890" → Substring(1,2) = "CL" → "CL" + "011" = "CL011"
            var result = _helper.BuildCodeTarifComplet("ACL12345678901234567890", "011");
            Assert.Equal("CL011", result);
        }

        [Fact]
        public void BuildCodeTarifComplet_NullInput_ReturnsEmpty()
        {
            var result = _helper.BuildCodeTarifComplet(null, "011");
            Assert.Equal(string.Empty, result);
        }

        // ============================================================
        // Tests pour BuildCartePackageActifList / BuildCartePackageEchuList
        // ============================================================

        [Fact]
        public void BuildCartePackageActifList_WithMatchingPackage_ReturnsList()
        {
            var cartes = new List<Apprint>
            {
                new() { CodeCarte = "011" },
                new() { CodeCarte = "016" }
            };
            var packActifs = new Dictionary<string, PackagesActifsResponse>
            {
                { "12345", new PackagesActifsResponse { Cpack = "300001" } }
            };

            var result = _helper.BuildCartePackageActifList(cartes, packActifs, "12345");

            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.Equal("300001", r.CodePackage));
        }

        [Fact]
        public void BuildCartePackageActifList_WithoutMatchingPackage_ReturnsEmpty()
        {
            var cartes = new List<Apprint> { new() { CodeCarte = "011" } };
            var packActifs = new Dictionary<string, PackagesActifsResponse>();

            var result = _helper.BuildCartePackageActifList(cartes, packActifs, "99999");
            Assert.Empty(result);
        }

        // ============================================================
        // Tests pour CalculPeriodeFacturation
        // ============================================================

        [Fact]
        public void CalculPeriodeFacturation_CarteCreeAvantDebut_ReturnsCorrectPeriod()
        {
            // Carte créée le 05/01/2025, période du 01/02/2025 au 30/04/2025
            var dateCarte = new DateTimeOffset(2025, 1, 5, 0, 0, 0, TimeSpan.Zero);
            var start = new DateTime(2025, 2, 1);
            var end = new DateTime(2025, 4, 30);

            var result = _helper.CalculPeriodeFacturation(dateCarte, start, end);

            Assert.Equal(3, result.NombreMois);
            Assert.Equal(new DateTime(2025, 2, 10), result.Debut);
            Assert.Equal(new DateTime(2025, 4, 30), result.Fin);
        }

        // ============================================================
        // Tests pour NombreMoisFacturation
        // ============================================================

        [Theory]
        [InlineData("2025-01-01", "2025-03-31", "2024-12-15", 3)]
        [InlineData("2025-01-01", "2025-01-09", "2024-12-15", 0)] // fin avant pivot
        [InlineData("2025-03-01", "2025-06-30", "2025-03-15", 3)] // carte créée après pivot
        public void NombreMoisFacturation_VariousScenarios_ReturnsExpected(
            string debut, string fin, string dateCreation, int expected)
        {
            var result = _helper.NombreMoisFacturation(
                DateTimeOffset.Parse(debut),
                DateTimeOffset.Parse(fin),
                DateTimeOffset.Parse(dateCreation)
            );
            Assert.Equal(expected, result);
        }
    }
}

