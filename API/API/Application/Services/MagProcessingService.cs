using System.Globalization;
using API.Application.DTO;
using API.Application.Repository.IRepository;
using API.Application.Services.IServices;
using API.Domain.Entities;
using API.Hubs;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;
using SYSGES_MAGs.Helpers;

namespace API.Application.Services
{
    public class MagProcessingService : IMagProcessingService
    {
        private readonly ILogger<MagProcessingService> _logger;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ITypeMagRepository _typeMagRepository;
        private readonly IBkmvtiRepository _bkmvtiRepository;
        private readonly IComptesOuvertRepository _comptesOuvertRepository;
        private readonly IComptesDebiteRedevCarteRepository _comptesDebiteRedevCarteRepository;
        private readonly ApplicationDbContext _dbContext;
        private readonly IEmailService _emailService;
        private readonly IHubContext<ProgressHub> _hubContext;

        private readonly MagProcessingHelper _magProcessingHelper;

        // Injection via constructeur
        public MagProcessingService(
            ILogger<MagProcessingService> logger,
            IHttpContextAccessor httpContextAccessor,
            ITypeMagRepository typeMagRepository,
            IBkmvtiRepository kmvtiRepository,
            IServiceScopeFactory serviceScopeFactory,
            ApplicationDbContext context,
            IEmailService emailService,
            IComptesOuvertRepository comptesOuvertRepository,
            IComptesDebiteRedevCarteRepository comptesDebiteRedevCarteRepository,
            MagProcessingHelper magProcessingHelper,
            IHubContext<ProgressHub> hubContext
        )
        {
            _logger = logger;
            _httpContextAccessor = httpContextAccessor;
            _typeMagRepository = typeMagRepository;
            _bkmvtiRepository = kmvtiRepository;
            _emailService = emailService;
            _dbContext = context;
            _comptesOuvertRepository = comptesOuvertRepository;
            _comptesDebiteRedevCarteRepository = comptesDebiteRedevCarteRepository;
            _magProcessingHelper = magProcessingHelper;
            _hubContext = hubContext;
        }

        private async Task SendProgress(string processingId, int percent, string message)
        {
            try
            {
                await _hubContext.Clients.Group(processingId).SendAsync("ReceiveProgress", new
                {
                    Percent = percent,
                    Message = message
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Erreur envoi progression SignalR");
            }
        }

        public async Task<ApiResponse<bool>> ProcessTxtExcelFiles(InputModel inputModel)
        {
            var processingId = inputModel.ProcessingId ?? Guid.NewGuid().ToString();
            Dictionary<string, ComptesActifsResponse> comptesActifs = new();
            List<ComptesOuvert> comptesOuverts = new();
            Dictionary<string, ComptesCtxResponse> comptesCtx = new();
            Dictionary<string, DateDsouPackEchuResponse> dateDersouPackEchus = new();
            Dictionary<string, List<CompteDebiteRedevCarte>> histCptDebiteRedevCartes = new();
            Dictionary<string, PackagesActifsResponse> packActifs = new();

            List<Bkmvti> bkmvtis = new();
            List<Apprint> apprints = new();
            Dictionary<string, List<Apprint>> clientPlusUneCarte = new();
            DateTimeOffset dateDebutExecution = DateTimeOffset.UtcNow;
            long ligne = 0;

            // Déclaré en dehors du bloc de lecture car réutilisé plus loin (callFuncAsync).
            // Ne PAS mettre en "using var" ici : il doit rester ouvert jusqu'à la fin du traitement.
            StreamReader? reader = null;

            try
            {
                // ÉTAPE 0 : Validation (5%)
                await SendProgress(processingId, 0, "Début du traitement MAG...");
                await SendProgress(processingId, 2, "Validation des paramètres...");

                // La période d'étude doit être au minimum 1 mois, et la période de fin d'étude doit être > au début d'étude
                var dureePeriode = _magProcessingHelper.NombreMois(
                    inputModel.StartPeriod,
                    inputModel.EndPeriod
                );

                if ((inputModel.StartPeriod > inputModel.EndPeriod) || (dureePeriode < 1))
                {
                    return ApiResponse<bool>.Fail(
                        "La période de début doit être inférieur à la période de fin, et la différence >= 1"
                    );
                }

                if (inputModel.EndPeriod > DateTime.Today)
                {
                    return ApiResponse<bool>.Fail(
                        "La date de la période de fin d'étude ne peut être supérieur à la date du jour."
                    );
                }

                // Vérifier si le manque à gagner n'a pas encore été récupéré sur la période.
                TypeMag? existTypeMag = await _typeMagRepository.IsTypeMagExist(
                    inputModel.StartPeriod
                );

                if (existTypeMag != null)
                {
                    await SendProgress(processingId, 100, "Manque à gagner déjà récupéré sur cette période.");
                    return ApiResponse<bool>.Fail("Manque à gagner déjà récupéré sur la période.");
                }

                await SendProgress(processingId, 5, "Paramètres validés ✓");

                // ÉTAPE 1 : Lecture des fichiers (5% -> 20%)
                try
                {
                    // lecture du fichier apprint — PAS de "using", reader doit survivre à ce bloc
                    reader = new StreamReader(inputModel.Apprint.OpenReadStream());

                    await SendProgress(processingId, 8, "Lecture des fichiers Excel...");

                    // lecture des différents fichiers excel : ceux-ci ne sont utilisés
                    // que dans ce bloc, donc "using var" reste correct pour eux.
                    using var compteOuvert = _magProcessingHelper.ReadFile(inputModel.OpenAccount);
                    using var compteActif = _magProcessingHelper.ReadFile(inputModel.ActiveAccount);
                    using var dateDerniereSouPackEchu = _magProcessingHelper.ReadFile(
                        inputModel.DateLastSouPackEchu
                    );
                    using var packageActif = _magProcessingHelper.ReadFile(
                        inputModel.ActivePackage
                    );
                    using var compteCtx = _magProcessingHelper.ReadFile(inputModel.CtxAccount);
                    using var histCptDebiteParRedevCarte = _magProcessingHelper.ReadFile(
                        inputModel.AccountHisDebiteByRedevCard
                    );

                    await SendProgress(processingId, 10, "Parsing des fichiers...");

                    var worksheetCompteActif = compteActif.Workbook.Worksheets[0];
                    comptesActifs = _magProcessingHelper.GetComptesActifs(worksheetCompteActif);
                    _logger.LogInformation("✓ Comptes actifs chargés: {Count}", comptesActifs.Count);

                    var worksheetCompteCtx = compteCtx.Workbook.Worksheets[0];
                    comptesCtx = _magProcessingHelper.GetComptesCtx(worksheetCompteCtx);
                    _logger.LogInformation("✓ Comptes contentieux chargés: {Count}", comptesCtx.Count);

                    var worksheetCompteOuvert = compteOuvert.Workbook.Worksheets[0];
                    comptesOuverts = _magProcessingHelper.GetComptesOuvert(worksheetCompteOuvert);
                    _logger.LogInformation("✓ Comptes ouverts chargés: {Count}", comptesOuverts.Count);

                    var worksheetDsouPackEchu = dateDerniereSouPackEchu.Workbook.Worksheets[0];
                    dateDersouPackEchus = _magProcessingHelper.GetDsouPackEchu(
                        worksheetDsouPackEchu
                    );
                    _logger.LogInformation("✓ Packages échus chargés: {Count}", dateDersouPackEchus.Count);

                    var worksheetHistCptDebiteRedev = histCptDebiteParRedevCarte
                        .Workbook
                        .Worksheets[0];
                    histCptDebiteRedevCartes = _magProcessingHelper.GetHistCptDebiteRedevCarte(
                        worksheetHistCptDebiteRedev
                    );
                    _logger.LogInformation("✓ Historique redevances chargé: {Count}", histCptDebiteRedevCartes.Count);

                    var worksheetPackActif = packageActif.Workbook.Worksheets[0];
                    packActifs = _magProcessingHelper.GetPackagesActifs(worksheetPackActif);
                    _logger.LogInformation("✓ Packages actifs chargés: {Count}", packActifs.Count);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Fichier invalide reçu lors du traitement MAG");
                    await SendProgress(processingId, 100, $"Erreur fichier invalide: {ex.Message}");
                    return ApiResponse<bool>.Fail(ex.Message);
                }

                await SendProgress(processingId, 20, "Fichiers chargés et parsés ✓");

                // Conversion des périodes d'étude
                if (
                    DateTime.TryParse(inputModel.StartPeriod.ToString(), out DateTime startPer)
                    && DateTime.TryParse(inputModel.EndPeriod.ToString(), out DateTime endPer)
                )
                {
                    using var transaction = await _dbContext.Database.BeginTransactionAsync();

                    try
                    {
                        await SendProgress(processingId, 22, "Sauvegarde du type MAG...");

                        // ÉTAPE 2 : Sauvegarde du type de manque à gagner (20% -> 25%)
                        TypeMag typeMagResult = await _typeMagRepository.SaveTypeMagAsync(
                            new TypeMag
                            {
                                Description =
                                    "cap_"
                                    + startPer.Day.ToString("D2")
                                    + "_"
                                    + startPer.ToString("MMM", new CultureInfo("fr-FR"))
                                    + "_"
                                    + startPer.Year
                                    + "_"
                                    + endPer.Day.ToString("D2")
                                    + "_"
                                    + endPer.ToString("MMM", new CultureInfo("fr-FR"))
                                    + "_"
                                    + endPer.Year,
                                TypeMags = inputModel.TypeMag,
                                Email =
                                    _httpContextAccessor.HttpContext?.User?.Identity?.Name
                                    ?? "unknown",
                                PeriodeDebut = inputModel.StartPeriod,
                                PeriodeFin = inputModel.EndPeriod,
                            }
                        );

                        // ligne d'en-tête
                        string header = await reader.ReadLineAsync() ?? string.Empty;
                        ligne++;

                        List<ComptesOuvert> comptes = new List<ComptesOuvert>();

                        foreach (var c in comptesOuverts)
                        {
                            var compte = new ComptesOuvert
                            {
                                Id = c.Id == Guid.Empty ? Guid.NewGuid() : c.Id,
                                Ncp = c.Ncp,
                                Cfe = c.Cfe,
                                Clc = c.Clc,
                                Cha = c.Cha,
                                Age = c.Age,
                                Inti = c.Inti,
                            };
                            comptes.Add(compte);
                        }

                        List<CompteDebiteRedevCarte> comptesDebite = new();

                        foreach (var item in histCptDebiteRedevCartes)
                        {
                            foreach (var cd in item.Value)
                            {
                                var compteDeb = new CompteDebiteRedevCarte
                                {
                                    Id = Guid.NewGuid(),
                                    Ncp = cd.Ncp,
                                    Mon = cd.Mon,
                                    Dco = cd.Dco,
                                };

                                comptesDebite.Add(compteDeb);
                            }
                        }

                        await SendProgress(processingId, 25, "Traitement du fichier APPRINT...");

                        // ÉTAPE 3 : Traitement APPRINT (25% -> 45%)
                        clientPlusUneCarte = await _magProcessingHelper.callFuncAsync(
                            comptes,
                            reader,
                            ligne,
                            comptesCtx,
                            comptesOuverts,
                            clientPlusUneCarte,
                            comptesDebite
                        );
                        _logger.LogInformation("✓ Clients avec >1 carte: {Count}", clientPlusUneCarte.Count);
                        await SendProgress(processingId, 45, $"APPRINT traité ✓ ({clientPlusUneCarte.Count} clients avec plusieurs cartes)");

                        // ÉTAPE 4 : Calcul du manque à gagner (45% -> 80%)
                        await SendProgress(processingId, 50, "Calcul du manque à gagner...");
                        await _magProcessingHelper.MapClientPlusUneCarte(
                            clientPlusUneCarte,
                            dateDersouPackEchus,
                            packActifs,
                            startPer,
                            endPer,
                            typeMagResult,
                            bkmvtis
                        );
                        _logger.LogInformation("✓ Lignes BKMVTI générées: {Count}", bkmvtis.Count);
                        await SendProgress(processingId, 80, $"Calcul terminé ✓ ({bkmvtis.Count} lignes générées)");

                        var comptesOuvertsEntities = comptesOuverts
                            .Select(c => new ComptesOuvert
                            {
                                Id = c.Id == Guid.Empty ? Guid.NewGuid() : c.Id,
                                Ncp = c.Ncp,
                                Cfe = c.Cfe,
                                Clc = c.Clc,
                                Cha = c.Cha,
                                Age = c.Age,
                                Inti = c.Inti,
                            })
                            .ToList();

                        var comptesDebiteEntities = histCptDebiteRedevCartes
                            .Values.SelectMany(x => x)
                            .Select(c => new CompteDebiteRedevCarte
                            {
                                Id = Guid.NewGuid(),
                                Ncp = c.Ncp,
                                Mon = c.Mon,
                                Dco = c.Dco,
                            })
                            .ToList();

                        // ÉTAPE 5 : Sauvegarde en base de données (80% -> 95%)
                        await SendProgress(processingId, 85, "Sauvegarde en base de données...");

                        try
                        {
                            await _bkmvtiRepository.SaveBkmvtiAsync(bkmvtis);
                            await transaction.CommitAsync();
                            _logger.LogInformation("✓ {Count} lignes BKMVTI sauvegardées avec succès", bkmvtis.Count);
                        }
                        catch (Exception ex)
                        {
                            await transaction.RollbackAsync();
                            _logger.LogError(ex, "Erreur sauvegarde");
                            await SendProgress(processingId, 100, $"Erreur sauvegarde: {ex.Message}");
                            throw;
                        }
                    }
                    catch (Exception ex)
                    {
                        await SendProgress(processingId, 100, $"Erreur: {ex.Message}");
                        return ApiResponse<bool>.Fail("Erreur : " + ex.Message);
                    }
                }

                // ÉTAPE 6 : Terminé (100%)
                await SendProgress(processingId, 100, "Traitement terminé avec succès ✓");

                return ApiResponse<bool>.SuccessResponse(
                    true,
                    "Manque à gagner traité avec succès!!!"
                );
            }
            catch (Exception ex)
            {
                _logger.LogInformation("message erreur de traitement. cause : " + ex.Message);
                await SendProgress(processingId, 100, $"Erreur: {ex.Message}");
                return ApiResponse<bool>.Fail(
                    "message erreur de traitement. cause : " + ex.Message
                );
            }
            finally
            {
                // reader n'était pas en "using" car réutilisé plus bas dans la méthode ;
                // on le libère explicitement ici, quel que soit le chemin de sortie.
                reader?.Dispose();
            }
        }
    }
}
