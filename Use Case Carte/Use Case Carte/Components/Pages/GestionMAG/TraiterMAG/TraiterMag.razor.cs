using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.JSInterop;
using System.Text.Json;
using Use_Case_Carte.Components.Route;
using Use_Case_Carte.Components.Shared;
using Use_Case_Carte.Models;
using Use_Case_Carte.Services;

namespace Use_Case_Carte.Components.Pages.GestionMAG.TraiterMAG;

public partial class TraiterMag : ProtectedPageBase
{
    protected override string[] RequiredPermissions => new[] { "TYPEMAG", "BKMVTI" };

    [Inject]
    NavigationService NavigationService { get; set; } = default!;

    [Inject]
    NouveauMagService NouveauMagService { get; set; } = default!;

    private readonly ILogger<TraiterMag> _logger;

    protected InputModel InputModel { get; set; } = new();

    [Inject]
    public ToastService ToastService { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    // État de progression
    protected bool IsProcessing { get; set; } = false;
    protected int ProgressPercent { get; set; } = 0;
    protected string ProgressMessage { get; set; } = "";
    protected string ProgressColor { get; set; } = "bg-primary";

    private HubConnection? _hubConnection;
    private string _processingId = "";

    public TraiterMag(ILogger<TraiterMag> logger)
    {
        _logger = logger;
    }

    private async Task InitializeSignalR()
    {
        _processingId = Guid.NewGuid().ToString();
        InputModel.ProcessingId = _processingId;

        try
        {
            _hubConnection = new HubConnectionBuilder()
                .WithUrl(Navigation.ToAbsoluteUri("/progressHub"))
                .WithAutomaticReconnect()
                .Build();

            _hubConnection.On<JsonElement>("ReceiveProgress", async (data) =>
            {
                try
                {
                    var percent = data.GetProperty("Percent").GetInt32();
                    var message = data.GetProperty("Message").GetString() ?? "";

                    ProgressPercent = percent;
                    ProgressMessage = message;

                    // Couleur selon progression
                    ProgressColor = percent switch
                    {
                        < 25 => "bg-danger",
                        < 50 => "bg-warning",
                        < 75 => "bg-info",
                        < 100 => "bg-primary",
                        _ => "bg-success"
                    };

                    await InvokeAsync(StateHasChanged);

                    if (percent >= 100)
                    {
                        await Task.Delay(1500);
                        IsProcessing = false;
                        await InvokeAsync(StateHasChanged);
                    }

                    Console.WriteLine($"SignalR Progression: {percent}% - {message}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Erreur parsing progression: {ex.Message}");
                }
            });

            await _hubConnection.StartAsync();
            Console.WriteLine($"SignalR connecté avec ProcessingId: {_processingId}");

            // Rejoindre le groupe de progression
            await _hubConnection.InvokeAsync("JoinProcessingGroup", _processingId);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Erreur connexion SignalR: {ex.Message}");
            // Le traitement continue même sans SignalR
        }
    }

    public async Task OnCancel()
    {
        if (IsProcessing)
        {
            // Confirmer avant d'annuler ?
            IsProcessing = false;
            await DisconnectSignalR();
        }
        NavigationService.GoGestionMAG();
    }

    public async Task Traiter()
    {
        Console.WriteLine($"data : {InputModel.TypeMag}");
        try
        {
            // Initialiser la connexion SignalR et l'ID de traitement
            IsProcessing = true;
            ProgressPercent = 0;
            ProgressMessage = "Initialisation...";
            StateHasChanged();

            await InitializeSignalR();

            var resultRequest = await NouveauMagService.NouveauMag(InputModel);

            if (resultRequest == null)
            {
                ToastService.ShowError("Aucune réponse du serveur");
                IsProcessing = false;
                await DisconnectSignalR();
                return;
            }

            if (!resultRequest.Success)
            {
                ProgressPercent = 100;
                ProgressColor = "bg-danger";
                ProgressMessage = $"Échec: {resultRequest.Message}";
                StateHasChanged();

                ToastService.ShowError(resultRequest.Message);
                await Task.Delay(3000);
                IsProcessing = false;
                await DisconnectSignalR();
                return;
            }

            // Succès - le pourcentage final sera envoyé via SignalR
            ProgressPercent = 100;
            ProgressColor = "bg-success";
            ProgressMessage = "Traitement terminé avec succès ✓";
            StateHasChanged();

            ToastService.ShowSuccess(resultRequest.Message ?? "Traitement lancé avec succès");

            await Task.Delay(3000);

            IsProcessing = false;
            await DisconnectSignalR();

            NavigationService.GoGestionMAG();
        }
        catch (Exception ex)
        {
            Console.WriteLine("Erreur inattendue : " + ex.Message);
            ToastService.ShowError("Erreur inattendue : " + ex.Message);

            ProgressPercent = 100;
            ProgressColor = "bg-danger";
            ProgressMessage = $"Erreur: {ex.Message}";
            StateHasChanged();

            await Task.Delay(3000);
            IsProcessing = false;
            await DisconnectSignalR();
        }
    }

    private async Task DisconnectSignalR()
    {
        try
        {
            if (_hubConnection != null)
            {
                if (!string.IsNullOrWhiteSpace(_processingId))
                {
                    await _hubConnection.InvokeAsync("LeaveProcessingGroup", _processingId);
                }
                await _hubConnection.DisposeAsync();
                _hubConnection = null;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Erreur déconnexion SignalR: {ex.Message}");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectSignalR();
    }

    private async Task OnFileSelected(InputFileChangeEventArgs e, string propertyName)
    {
        var file = e.File;

        switch (propertyName)
        {
            case nameof(InputModel.Apprint):
                InputModel.Apprint = file;
                break;

            case nameof(InputModel.OpenAccount):
                InputModel.OpenAccount = file;
                break;

            case nameof(InputModel.ActiveAccount):
                InputModel.ActiveAccount = file;
                break;

            case nameof(InputModel.ActivePackage):
                InputModel.ActivePackage = file;
                break;

            case nameof(InputModel.CtxAccount):
                InputModel.CtxAccount = file;
                break;

            case nameof(InputModel.DateLastSouPackEchu):
                InputModel.DateLastSouPackEchu = file;
                break;

            case nameof(InputModel.AccountHisDebiteByRedevCard):
                InputModel.AccountHisDebiteByRedevCard = file;
                break;
        }
    }
}
