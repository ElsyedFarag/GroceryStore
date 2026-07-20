using FluentValidation;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Validators;

public class PurchaseInvoiceItemInputDtoValidator : AbstractValidator<PurchaseInvoiceItemInputDto>
{
    public PurchaseInvoiceItemInputDtoValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
    }
}

public class CreatePurchaseInvoiceDtoValidator : AbstractValidator<CreatePurchaseInvoiceDto>
{
    public CreatePurchaseInvoiceDtoValidator()
    {
        RuleFor(x => x.InvoiceNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.SupplierId).GreaterThan(0);
        RuleFor(x => x.PaidAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Items).NotEmpty().WithMessage("يجب أن تحتوي فاتورة الشراء على صنف واحد على الأقل.");
        RuleForEach(x => x.Items).SetValidator(new PurchaseInvoiceItemInputDtoValidator());
    }
}

public class CreatePurchaseReturnDtoValidator : AbstractValidator<CreatePurchaseReturnDto>
{
    public CreatePurchaseReturnDtoValidator()
    {
        RuleFor(x => x.ReturnNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.PurchaseInvoiceId).GreaterThan(0);
        RuleFor(x => x.Items).NotEmpty().WithMessage("يجب أن يحتوي المرتجع على صنف واحد على الأقل.");
        RuleForEach(x => x.Items).SetValidator(new PurchaseInvoiceItemInputDtoValidator());
    }
}
