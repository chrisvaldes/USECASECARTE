# TODO - Barre de progression temps réel (SignalR)

## Étapes réalisées

- [x] Analyser le code existant (ProgressHub, MagProcessingService, NouveauMagController)
- [x] Obtenir l'approbation du plan
- [x] **Étape 1 : Ajouter `ProcessingId` à `InputModel.cs` (API + Frontend)**
- [x] **Étape 2 : Ajouter `Microsoft.AspNetCore.SignalR.Client` au frontend**
- [x] **Étape 3 : Intégrer `IHubContext<ProgressHub>` dans `MagProcessingService`** - Envoi de progression temps réel
- [x] **Étape 4 : Transmettre `ProcessingId` depuis le frontend** - `NouveauMagService.cs`
- [x] **Étape 5 : Créer le code-behind `TraiterMag.razor.cs`** - Connexion SignalR, écoute `ReceiveProgress`, gestion état
- [x] **Étape 6 : Mettre à jour `TraiterMag.razor`** - Barre de progression Bootstrap avec couleurs dynamiques
- [x] **Étape 7 : Mettre à jour les tests** - Ajouter `IHubContext<ProgressHub>` mock dans `MagProcessingServiceTests`

### Fichiers modifiés :

| Fichier | Modifications |
|---------|--------------|
| `API/Domain/Entities/InputModel.cs` | + `ProcessingId` (string?) |
| `API/Application/Services/MagProcessingService.cs` | + `IHubContext<ProgressHub>` + envoi progression 0→10→25→50→75→90→100% |
| `Frontend/Models/InputModel.cs` | + `ProcessingId` (string?) |
| `Frontend/Frontend.csproj` | + `Microsoft.AspNetCore.SignalR.Client` |
| `Frontend/Services/NouveauMagService.cs` | + Transmission `ProcessingId` dans multipart form |
| `Frontend/.../TraiterMag.razor.cs` | + SignalR client, `IsProcessing`, `ProgressPercent`, `ProgressMessage`, `ProgressColor` |
| `Frontend/.../TraiterMag.razor` | + Barre de progression, désactivation formulaire pendant traitement, spinner bouton |
| `API.Tests/MagProcessingServiceTests.cs` | + `IHubContext<ProgressHub>` mock |

