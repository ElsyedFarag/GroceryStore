using FluentValidation;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Validators;

public class StockAdjustmentDtoValidator : AbstractValidator<StockAdjustmentDto>
{
    public StockAdjustmentDtoValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.QuantityChange).NotEqual(0).WithMessage("التغيير في الكمية لا يمكن أن يكون صفراً.");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

public class CreateInventoryCountDtoValidator : AbstractValidator<CreateInventoryCountDto>
{
    public CreateInventoryCountDtoValidator()
    {
        RuleFor(x => x.CountNumber).NotEmpty().MaximumLength(50);
    }
}

public class SubmitCountedQuantitiesDtoValidator : AbstractValidator<SubmitCountedQuantitiesDto>
{
    public SubmitCountedQuantitiesDtoValidator()
    {
        RuleFor(x => x.InventoryCountId).GreaterThan(0);
        RuleFor(x => x.CountedQuantities).NotEmpty();
        RuleForEach(x => x.CountedQuantities).ChildRules(c =>
        {
            c.RuleFor(i => i.ProductId).GreaterThan(0);
            c.RuleFor(i => i.CountedQuantity).GreaterThanOrEqualTo(0);
        });
    }
}

public class CreateExpenseDtoValidator : AbstractValidator<CreateExpenseDto>
{
    public CreateExpenseDtoValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public class OpenCashBoxDtoValidator : AbstractValidator<OpenCashBoxDto>
{
    public OpenCashBoxDtoValidator()
    {
        RuleFor(x => x.OpeningBalance).GreaterThanOrEqualTo(0);
    }
}

public class RecordManualCashTransactionDtoValidator : AbstractValidator<RecordManualCashTransactionDto>
{
    public RecordManualCashTransactionDtoValidator()
    {
        RuleFor(x => x.CashBoxId).GreaterThan(0);
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public class CloseCashBoxDtoValidator : AbstractValidator<CloseCashBoxDto>
{
    public CloseCashBoxDtoValidator()
    {
        RuleFor(x => x.CashBoxId).GreaterThan(0);
        RuleFor(x => x.CountedBalance).GreaterThanOrEqualTo(0);
    }
}
