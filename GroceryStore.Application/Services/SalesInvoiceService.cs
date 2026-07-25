using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class SalesInvoiceService : ISalesInvoiceService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly ILoyaltyService _loyaltyService;
    private readonly IAppSettingsService _settingsService;

    public SalesInvoiceService(IUnitOfWork uow, IMapper mapper, ILoyaltyService loyaltyService, IAppSettingsService settingsService)
    {
        _uow = uow;
        _mapper = mapper;
        _loyaltyService = loyaltyService;
        _settingsService = settingsService;
    }

    public async Task<Result<SalesInvoiceDto>> CheckoutAsync(CreateSalesInvoiceDto dto, CancellationToken ct = default)
    {
        var numberTaken = await _uow.SalesInvoices.ExistsAsync(s => s.InvoiceNumber == dto.InvoiceNumber, ct);
        if (numberTaken)
            return Result<SalesInvoiceDto>.Failure("توجد فاتورة بنفس هذا الرقم بالفعل.");

        if (dto.CustomerId.HasValue)
        {
            var customerExists = await _uow.Customers.ExistsAsync(c => c.Id == dto.CustomerId.Value, ct);
            if (!customerExists)
                return Result<SalesInvoiceDto>.Failure("العميل غير موجود.");
        }

        // Preview (no side effects yet) so the discount can be folded into `total` below; the
        // actual deduction happens further down, inside the sale's own DB transaction, so it
        // rolls back together with everything else if the sale fails for any other reason.
        decimal loyaltyDiscountAmount = 0m;
        if (dto.LoyaltyPointsRedeemed > 0)
        {
            if (!dto.CustomerId.HasValue)
                return Result<SalesInvoiceDto>.Failure("يجب اختيار عميل لاستخدام نقاط الولاء.");

            var redemptionPreview = await _loyaltyService.PreviewRedemptionAsync(dto.CustomerId.Value, dto.LoyaltyPointsRedeemed, ct);
            if (!redemptionPreview.Succeeded)
                return Result<SalesInvoiceDto>.Failure(string.Join(" ", redemptionPreview.Errors));

            loyaltyDiscountAmount = redemptionPreview.Data;
        }

        var cashBox = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
        if (cashBox is null)
            return Result<SalesInvoiceDto>.Failure("لا يوجد درج مفتوح. افتح الدرج قبل إتمام عمليات البيع.");

        Shift? shift = null;
        if (!string.IsNullOrWhiteSpace(dto.CashierId))
        {
            shift = await _uow.Shifts.Query()
                .FirstOrDefaultAsync(s => s.CashierId == dto.CashierId && s.Status == ShiftStatus.Open, ct);
            if (shift is null)
                return Result<SalesInvoiceDto>.Failure("يجب فتح وردية قبل إتمام عمليات البيع.");
        }

        // Load all products up front, both to price the sale server-side (never trust client-sent prices)
        // and to validate stock availability before committing to anything.
        var productIds = dto.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _uow.Products.Query()
            .Include(p => p.ProductUnits)
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        if (products.Count != productIds.Count)
            return Result<SalesInvoiceDto>.Failure("واحد أو أكثر من المنتجات في السلة غير موجود.");

        // Resolve the unit each line was sold in (null/base UnitId → base unit, factor 1, base
        // SellingPrice; otherwise one of the product's extra units, e.g. "Carton") and validate
        // stock against the equivalent base-unit quantity, since CurrentStock is always tracked
        // in the base unit.
        var lines = new List<(SalesInvoiceItemInputDto Input, Product Product, int? UnitId, decimal Factor, decimal UnitPrice, decimal BaseQuantity)>();
        foreach (var line in dto.Items)
        {
            var product = products[line.ProductId];

            if (line.Quantity <= 0)
                return Result<SalesInvoiceDto>.Failure($"يجب أن تكون كمية '{product.Name}' أكبر من صفر.");

            if (!product.IsActive)
                return Result<SalesInvoiceDto>.Failure($"المنتج '{product.Name}' غير مُفعّل ولا يمكن بيعه.");

            var factor = 1m;
            var unitPrice = product.SellingPrice;
            int? unitId = null;

            if (line.UnitId.HasValue && line.UnitId != product.UnitId)
            {
                var productUnit = product.ProductUnits.FirstOrDefault(pu => pu.UnitId == line.UnitId);
                if (productUnit is null)
                    return Result<SalesInvoiceDto>.Failure($"الوحدة المختارة غير معرّفة لهذا المنتج: '{product.Name}'.");

                factor = productUnit.ConversionFactor;
                unitPrice = productUnit.SellingPrice ?? product.SellingPrice * factor;
                unitId = line.UnitId;
            }

            var baseQuantity = line.Quantity * factor;
            if (product.CurrentStock < baseQuantity)
                return Result<SalesInvoiceDto>.Failure($"الكمية غير كافية للمنتج '{product.Name}'. المتوفر: {product.CurrentStock}، المطلوب: {baseQuantity}.");

            lines.Add((line, product, unitId, factor, unitPrice, baseQuantity));
        }

        var subTotal = lines.Sum(l => l.UnitPrice * l.Input.Quantity);

        // Scheduled offers (ProductDiscount) apply automatically — no manual re-entry at the register.
        var today = DateTime.Today;
        var activeDiscounts = (await _uow.ProductDiscounts.Query()
                .Where(d => productIds.Contains(d.ProductId) && d.IsActive && d.StartDate.Date <= today && d.EndDate.Date >= today)
                .ToListAsync(ct))
            .GroupBy(d => d.ProductId)
            // Pick whichever offer actually yields the lower price — Value alone isn't comparable
            // across discount types (a 20% offer isn't necessarily bigger than a flat 15 EGP off).
            .ToDictionary(g => g.Key, g => g.OrderBy(d => d.Apply(products[g.Key].SellingPrice)).First());

        // Scheduled discounts are defined against the base-unit SellingPrice, so they only
        // auto-apply to lines sold in the base unit; a carton/box sale keeps its own pricing.
        decimal ScheduledDiscountFor(int productId, decimal quantity, int? unitId)
        {
            if (unitId is not null) return 0m;
            if (!activeDiscounts.TryGetValue(productId, out var discount)) return 0m;
            var unitPrice = products[productId].SellingPrice;
            return (unitPrice - discount.Apply(unitPrice)) * quantity;
        }

        var scheduledDiscountsTotal = lines.Sum(l => ScheduledDiscountFor(l.Product.Id, l.Input.Quantity, l.UnitId));
        var itemDiscounts = dto.Items.Sum(i => i.Discount) + scheduledDiscountsTotal;
        var total = subTotal - itemDiscounts - dto.Discount - loyaltyDiscountAmount;

        // ---- VAT ----
        // Selling prices are treated as VAT-inclusive (what the customer pays doesn't change),
        // so TaxAmount here is just the tax portion of `total` extracted for the invoice's legal
        // breakdown - not an extra charge. Only lines for taxable products count; the invoice-level
        // discount/loyalty redemption (which isn't tied to a specific line) is spread proportionally
        // across the taxable vs. non-taxable share of the sale.
        var settings = await _settingsService.GetAsync(ct);
        decimal taxAmount = 0m;
        if (settings.VatEnabled && settings.VatRate > 0)
        {
            decimal LineNet(int index) =>
                (lines[index].UnitPrice * lines[index].Input.Quantity)
                - lines[index].Input.Discount
                - ScheduledDiscountFor(lines[index].Product.Id, lines[index].Input.Quantity, lines[index].UnitId);

            var taxableNet = Enumerable.Range(0, lines.Count).Where(i => lines[i].Product.IsTaxable).Sum(LineNet);
            var totalNetAfterItemDiscounts = Enumerable.Range(0, lines.Count).Sum(LineNet);

            var invoiceLevelDiscount = dto.Discount + loyaltyDiscountAmount;
            var taxableProportion = totalNetAfterItemDiscounts > 0 ? taxableNet / totalNetAfterItemDiscounts : 0m;
            var taxableNetFinal = Math.Max(0m, taxableNet - invoiceLevelDiscount * taxableProportion);

            var vatFraction = settings.VatRate / 100m;
            taxAmount = Math.Round(taxableNetFinal - taxableNetFinal / (1 + vatFraction), 2);
        }

        if (total < 0)
            return Result<SalesInvoiceDto>.Failure("إجمالي الخصم لا يمكن أن يتجاوز المجموع الفرعي.");

        if (dto.PaidAmount < 0)
            return Result<SalesInvoiceDto>.Failure("المبلغ المدفوع لا يمكن أن يكون سالباً.");

        if (dto.PaidAmount > total)
            return Result<SalesInvoiceDto>.Failure("المبلغ المدفوع لا يمكن أن يتجاوز إجمالي الفاتورة.");

        if (!dto.CustomerId.HasValue && dto.PaidAmount < total)
            return Result<SalesInvoiceDto>.Failure("البيع النقدي (بدون عميل) يجب سداده بالكامل؛ اختر عميلاً للسماح بالدفع الآجل أو الجزئي.");

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var invoice = new SalesInvoice
            {
                InvoiceNumber = dto.InvoiceNumber,
                CustomerId = dto.CustomerId,
                Date = DateTime.UtcNow,
                SubTotal = subTotal,
                Discount = itemDiscounts + dto.Discount + loyaltyDiscountAmount,
                TaxAmount = taxAmount,
                TotalAmount = total,
                PaidAmount = dto.PaidAmount,
                PaymentMethod = dto.PaymentMethod,
                Status = InvoiceStatus.Approved, // sales complete immediately, unlike purchases
                CashierId = dto.CashierId,
                ShiftId = shift?.Id,
                Items = lines.Select(l => new SalesInvoiceItem
                {
                    ProductId = l.Input.ProductId,
                    UnitId = l.UnitId,
                    ConversionFactor = l.Factor,
                    Quantity = l.Input.Quantity,
                    Price = l.UnitPrice,
                    Discount = l.Input.Discount + ScheduledDiscountFor(l.Product.Id, l.Input.Quantity, l.UnitId)
                }).ToList()
            };

            await _uow.SalesInvoices.AddAsync(invoice, ct);
            await _uow.SaveChangesAsync(ct); // flush so invoice.Id is available for ledger references

            // Award loyalty points if customer enrolled
            if (invoice.CustomerId.HasValue)
            {
                await _loyaltyService.EarnPointsAsync(invoice.CustomerId.Value, invoice.TotalAmount, invoice.Id, ct);
            }

            // Actually deduct the points previewed above, now that the sale is going through.
            // Same transaction as the invoice — if anything below fails, this rolls back too.
            if (dto.LoyaltyPointsRedeemed > 0 && dto.CustomerId.HasValue)
            {
                await _loyaltyService.RedeemPointsAsync(dto.CustomerId.Value, dto.LoyaltyPointsRedeemed, invoice.Id, ct);
            }

            // Decrease stock (always in the base unit) + write an InventoryTransaction per line.
            foreach (var l in lines)
            {
                var product = l.Product;
                product.CurrentStock -= l.BaseQuantity;
                _uow.Products.Update(product);

                await _uow.InventoryTransactions.AddAsync(new InventoryTransaction
                {
                    ProductId = product.Id,
                    Type = InventoryTransactionType.Sale,
                    QuantityChange = -l.BaseQuantity,
                    StockBalanceAfter = product.CurrentStock,
                    ReferenceType = nameof(SalesInvoice),
                    ReferenceId = invoice.Id,
                    CreatedBy = dto.CashierId
                }, ct);
            }

            // Update customer balance by whatever remains unpaid.
            if (dto.CustomerId.HasValue && invoice.RemainingAmount > 0)
            {
                var customer = await _uow.Customers.GetByIdAsync(dto.CustomerId.Value, ct);
                customer!.CurrentBalance += invoice.RemainingAmount;
                _uow.Customers.Update(customer);
            }

            // Update the cash box with whatever was actually paid now.
            if (dto.PaidAmount > 0)
            {
                cashBox.CurrentBalance += dto.PaidAmount;
                _uow.CashBoxes.Update(cashBox);

                await _uow.CashTransactions.AddAsync(new CashTransaction
                {
                    CashBoxId = cashBox.Id,
                    Type = CashTransactionType.Income,
                    Source = CashTransactionSource.Sale,
                    Amount = dto.PaidAmount,
                    ReferenceType = nameof(SalesInvoice),
                    ReferenceId = invoice.Id,
                    CreatedBy = dto.CashierId
                }, ct);
            }

            await _uow.CommitTransactionAsync(ct);

            return Result<SalesInvoiceDto>.Success(await LoadDtoAsync(invoice.Id, ct));
        }
        catch (DbUpdateConcurrencyException)
        {
            await _uow.RollbackTransactionAsync(ct);
            return Result<SalesInvoiceDto>.Failure("تم تعديل كمية أحد المنتجات في نفس اللحظة من عملية بيع أخرى. الرجاء إعادة المحاولة.");
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }
    }

    public async Task<SalesInvoiceDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var invoice = await _uow.SalesInvoices.Query()
            .IgnoreQueryFilters() // show the real historical Product/Unit/Customer even if later soft-deleted
            .Include(s => s.Customer)
            .Include(s => s.Items).ThenInclude(i => i.Product).ThenInclude(pr => pr.Unit)
            .Include(s => s.Items).ThenInclude(i => i.Unit)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

        return invoice is null ? null : _mapper.Map<SalesInvoiceDto>(invoice);
    }

    public async Task<PagedResult<SalesInvoiceDto>> SearchAsync(PagedRequest request, int? customerId = null, CancellationToken ct = default)
    {
        var query = _uow.SalesInvoices.Query()
            .IgnoreQueryFilters() // same reasoning as GetByIdAsync above
            .Include(s => s.Customer)
            .Include(s => s.Items).ThenInclude(i => i.Product).ThenInclude(pr => pr.Unit)
            .Include(s => s.Items).ThenInclude(i => i.Unit)
            .AsQueryable();

        if (customerId.HasValue)
            query = query.Where(s => s.CustomerId == customerId.Value);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            query = query.Where(s => s.InvoiceNumber.Contains(request.SearchTerm));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.Date)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<SalesInvoiceDto>
        {
            Items = _mapper.Map<List<SalesInvoiceDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    private async Task<SalesInvoiceDto> LoadDtoAsync(int id, CancellationToken ct)
    {
        var invoice = await _uow.SalesInvoices.Query()
            .IgnoreQueryFilters()
            .Include(s => s.Customer)
            .Include(s => s.Items).ThenInclude(i => i.Product).ThenInclude(pr => pr.Unit)
            .Include(s => s.Items).ThenInclude(i => i.Unit)
            .FirstAsync(s => s.Id == id, ct);

        return _mapper.Map<SalesInvoiceDto>(invoice);
    }
}
