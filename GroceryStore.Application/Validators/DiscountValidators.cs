using FluentValidation;
using GroceryStore.Application.DTOs;
using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.Validators;

public class CreateProductDiscountDtoValidator : AbstractValidator<CreateProductDiscountDto>
{
    public CreateProductDiscountDtoValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.Value).GreaterThan(0);
        RuleFor(x => x.Value).LessThanOrEqualTo(100).When(x => x.Type == DiscountType.Percentage)
            .WithMessage("الخصم بالنسبة المئوية يجب أن يكون بين 0 و100.");
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("تاريخ الانتهاء يجب أن يكون في نفس تاريخ البداية أو بعده.");
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public class UpdateProductDiscountDtoValidator : AbstractValidator<UpdateProductDiscountDto>
{
    public UpdateProductDiscountDtoValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.Value).GreaterThan(0);
        RuleFor(x => x.Value).LessThanOrEqualTo(100).When(x => x.Type == DiscountType.Percentage)
            .WithMessage("الخصم بالنسبة المئوية يجب أن يكون بين 0 و100.");
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("تاريخ الانتهاء يجب أن يكون في نفس تاريخ البداية أو بعده.");
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}
