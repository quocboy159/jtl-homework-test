using FluentValidation;

namespace Shipments.Api.Shared;

public sealed class CancelShipmentRequestValidator : AbstractValidator<CancelShipmentRequest>
{
    public CancelShipmentRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(200);
    }
}
