using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;
using Check.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Validation;

namespace Check.Api;

public sealed class UniqueOrderNumberAttribute : AsyncValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context) =>
        throw new InvalidOperationException("Validate this attribute with IsValidAsync.");

    protected override async Task<ValidationResult?> IsValidAsync(
        object? value,
        ValidationContext context,
        CancellationToken cancellationToken)
    {
        var dbContext = context.GetRequiredService<AppDbContext>();

        if (value is string number &&
            await dbContext.Orders.AnyAsync(o => o.Number == number, cancellationToken))
        {
            return new ValidationResult($"Order {number} already exists.");
        }

        return ValidationResult.Success;
    }
}

public sealed record CreateOrderRequest(
    [Required, UniqueOrderNumber] string Number,
    [Range(1, int.MaxValue)] int CustomerId,
    [Range(0.01, 1_000_000)] decimal Amount);

public sealed class ScheduleShipmentRequest : IAsyncValidatableObject
{
    [Required]
    public string OrderNumber { get; set; } = "";

    public DateOnly PickupDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context) =>
        throw new InvalidOperationException("Validate this type with ValidateAsync.");

    public async IAsyncEnumerable<ValidationResult> ValidateAsync(
        ValidationContext context,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var dbContext = context.GetRequiredService<AppDbContext>();

        if (!await dbContext.Orders.AnyAsync(o => o.Number == OrderNumber, cancellationToken))
        {
            yield return new ValidationResult($"Order {OrderNumber} doesn't exist.", [nameof(OrderNumber)]);
        }

        if (PickupDate < DateOnly.FromDateTime(DateTime.UtcNow))
        {
            yield return new ValidationResult("Pickup date can't be in the past.", [nameof(PickupDate)]);
        }
    }
}

[ValidatableType]
public sealed class CustomerModel
{
    [Display(Name = "CustomerName")]
    [Required(ErrorMessage = "NameRequired")]
    public string? Name { get; set; }
}
