using System.ComponentModel.DataAnnotations;

namespace Use_Case_Carte.Models.Validation;

/// <summary>
/// Validates that the property value (DateTime) is less than or equal to the value of the specified comparison property.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public class DateRangeAttribute : ValidationAttribute
{
    private readonly string _comparisonProperty;

    public DateRangeAttribute(string comparisonProperty)
    {
        _comparisonProperty = comparisonProperty;
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var startDate = value as DateTime?;
        if (startDate is null)
            return ValidationResult.Success; // Let [Required] handle null

        var endProperty = validationContext.ObjectType.GetProperty(_comparisonProperty);
        if (endProperty is null)
            return new ValidationResult($"Propriété '{_comparisonProperty}' introuvable.");

        var endValue = endProperty.GetValue(validationContext.ObjectInstance) as DateTime?;
        if (endValue is null)
            return ValidationResult.Success; // Let [Required] handle null

        if (startDate > endValue)
        {
            return new ValidationResult(
                ErrorMessage ?? "La date de début doit être antérieure ou égale à la date de fin."
            );
        }

        return ValidationResult.Success;
    }
}

