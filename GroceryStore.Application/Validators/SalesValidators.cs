using FluentValidation;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Validators;

public class SalesInvoiceItemInputDtoValidator : AbstractValidator<SalesInvoiceItemInputDto>
{
    public SalesInvoiceItemInputDtoValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Discount).GreaterThanOrEqualTo(0);
    }
}

public class CreateSalesInvoiceDtoValidator : AbstractValidator<CreateSalesInvoiceDto>
{
    public CreateSalesInvoiceDtoValidator()
    {
        RuleFor(x => x.InvoiceNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Discount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.PaidAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Items).NotEmpty().WithMessage("يجب أن تحتوي عملية البيع على صنف واحد على الأقل.");
        RuleForEach(x => x.Items).SetValidator(new SalesInvoiceItemInputDtoValidator());
    }
}

public class CreateSalesReturnDtoValidator : AbstractValidator<CreateSalesReturnDto>
{
    public CreateSalesReturnDtoValidator()
    {
        RuleFor(x => x.ReturnNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.SalesInvoiceId).GreaterThan(0);
        RuleFor(x => x.Items).NotEmpty().WithMessage("يجب أن يحتوي المرتجع على صنف واحد على الأقل.");
        RuleForEach(x => x.Items).SetValidator(new SalesInvoiceItemInputDtoValidator());
    }
}
