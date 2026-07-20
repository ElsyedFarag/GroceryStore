using FluentValidation;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Validators;

public class CreateProductDtoValidator : AbstractValidator<CreateProductDto>
{
    public CreateProductDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Barcode).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.CategoryId).GreaterThan(0);
        RuleFor(x => x.UnitId).GreaterThan(0);
        RuleFor(x => x.PurchasePrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SellingPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinimumStock).GreaterThanOrEqualTo(0);

        // Business rule from spec: Selling Price cannot be less than Purchase Price.
        RuleFor(x => x.SellingPrice)
            .GreaterThanOrEqualTo(x => x.PurchasePrice)
            .WithMessage("سعر البيع لا يمكن أن يقل عن سعر الشراء.");

        // Weight-sold products store a short internal item code (not a full manufacturer barcode);
        // the register bakes the actual weight into a full EAN-13 at sale time (see WeightBarcodeHelper).
        RuleFor(x => x.Barcode)
            .Matches(@"^\d{5}$")
            .When(x => x.IsSoldByWeight)
            .WithMessage("المنتجات التي تُباع بالوزن تحتاج كود صنف مكوّن من 5 أرقام كباركود.");
    }
}

public class UpdateProductDtoValidator : AbstractValidator<UpdateProductDto>
{
    public UpdateProductDtoValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Barcode).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.CategoryId).GreaterThan(0);
        RuleFor(x => x.UnitId).GreaterThan(0);
        RuleFor(x => x.PurchasePrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SellingPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinimumStock).GreaterThanOrEqualTo(0);

        RuleFor(x => x.SellingPrice)
            .GreaterThanOrEqualTo(x => x.PurchasePrice)
            .WithMessage("سعر البيع لا يمكن أن يقل عن سعر الشراء.");

        RuleFor(x => x.Barcode)
            .Matches(@"^\d{5}$")
            .When(x => x.IsSoldByWeight)
            .WithMessage("المنتجات التي تُباع بالوزن تحتاج كود صنف مكوّن من 5 أرقام كباركود.");
    }
}
