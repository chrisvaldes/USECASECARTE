using Microsoft.AspNetCore.Components.Forms;
using System.ComponentModel.DataAnnotations;
using Use_Case_Carte.Models.Validation;

namespace Use_Case_Carte.Models;

public class InputModel
{
    [Required(ErrorMessage = "Le type de MAG est obligatoire")]
    public string TypeMag { get; set; }

    [Required(ErrorMessage = "La période début est obligatoire")]
    [DateRange("EndPeriod", ErrorMessage = "La période début doit être antérieure ou égale à la période fin")]
    public DateTime StartPeriod { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "La période fin est obligatoire")]
    public DateTime EndPeriod { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Le fichier Apprint est obligatoire")]
    public IBrowserFile Apprint { get; set; }

    [Required(ErrorMessage = "Le fichier compte ouvert est obligatoire")]
    public IBrowserFile OpenAccount { get; set; }

    [Required(ErrorMessage = "Le fichier compte actif est obligatoire")]
    public IBrowserFile ActiveAccount { get; set; }

    [Required(ErrorMessage = "Le fichier package actif est obligatoire")]
    public IBrowserFile ActivePackage { get; set; }

    [Required(ErrorMessage = "Le fichier comptes en contentieux est obligatoire")]
    public IBrowserFile CtxAccount { get; set; }

    [Required(ErrorMessage = "Le fichier date dernière souscription package échu est obligatoire")]
    public IBrowserFile DateLastSouPackEchu { get; set; }

    [Required(ErrorMessage = "Le fichier compte débité par redevance carte est obligatoire")]
    public IBrowserFile AccountHisDebiteByRedevCard { get; set; }

    public string? ProcessingId { get; set; }
}
