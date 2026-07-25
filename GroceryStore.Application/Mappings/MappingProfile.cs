using AutoMapper;
using GroceryStore.Application.DTOs;
using GroceryStore.Domain.Entities;

namespace GroceryStore.Application.Mappings;

public class MappingProfile : Profile
{
    public MappingProfile()
    {
        CreateMap<Category, CategoryDto>()
            .ConstructUsing(c => new CategoryDto(c.Id, c.Name, c.Description, c.Products.Count));

        CreateMap<UnitOfMeasure, UnitDto>()
            .ConstructUsing(u => new UnitDto(u.Id, u.Name, u.Symbol));

        CreateMap<ProductUnit, ProductUnitDto>()
            .ConstructUsing(pu => new ProductUnitDto(
                pu.Id, pu.ProductId, pu.UnitId, pu.Unit.Name, pu.Unit.Symbol,
                pu.ConversionFactor, pu.PurchasePrice, pu.SellingPrice,
                pu.PurchasePrice ?? pu.Product.PurchasePrice * pu.ConversionFactor,
                pu.SellingPrice ?? pu.Product.SellingPrice * pu.ConversionFactor,
                pu.IsDefaultForPurchase, pu.IsDefaultForSale));

        CreateMap<Product, ProductDto>()
            .ConstructUsing((p, ctx) => new ProductDto(
                p.Id, p.Name, p.Barcode, p.Description,
                p.CategoryId, p.Category.Name,
                p.UnitId, p.Unit.Name,
                p.PurchasePrice, p.SellingPrice,
                p.CurrentStock, p.MinimumStock, p.ExpiryDate,
                p.ImagePath, p.IsActive, p.IsLowStock, p.IsExpired, p.IsNearExpiry,
                p.IsSoldByWeight, p.PreferredSupplierId, p.PreferredSupplier != null ? p.PreferredSupplier.Name : null,
                ctx.Mapper.Map<List<ProductUnitDto>>(p.ProductUnits), p.IsTaxable));

        CreateMap<Product, ProductLookupDto>()
            .ConstructUsing(p => new ProductLookupDto(p.Id, p.ImagePath, p.Name, p.Barcode, p.SellingPrice, p.CurrentStock, p.Unit.Name, p.IsSoldByWeight));

        CreateMap<Supplier, SupplierDto>()
            .ConstructUsing(s => new SupplierDto(s.Id, s.Name, s.Phone, s.Address, s.Email, s.CurrentBalance));

        CreateMap<ProductDiscount, ProductDiscountDto>()
            .ConstructUsing(d => new ProductDiscountDto(
                d.Id, d.ProductId, d.Product.Name, d.Type, d.Value, d.StartDate, d.EndDate,
                d.IsActive, d.IsCurrentlyRunning, d.Notes,
                d.Product.SellingPrice, d.Apply(d.Product.SellingPrice)));

        CreateMap<AuditLog, AuditLogDto>()
            .ConstructUsing(a => new AuditLogDto(
                a.Id, a.Timestamp, a.EntityName, a.EntityId, a.EntityDisplayName, a.Action,
                a.Changes, a.UserId, a.UserName, a.IpAddress));

        CreateMap<Customer, CustomerDto>()
            .ConstructUsing(c => new CustomerDto(c.Id, c.Name, c.Phone, c.Address, c.CurrentBalance));

        CreateMap<PurchaseInvoiceItem, PurchaseInvoiceItemDto>()
            .ConstructUsing(i => new PurchaseInvoiceItemDto(
                i.ProductId, i.Product.Name, i.Quantity, i.UnitPrice, i.Total,
                i.UnitId, i.Unit != null ? i.Unit.Name : i.Product.Unit.Name,
                i.ConversionFactor, i.BaseQuantity));

        CreateMap<PurchaseInvoice, PurchaseInvoiceDto>()
            .ConstructUsing((p, ctx) => new PurchaseInvoiceDto(
                p.Id, p.InvoiceNumber, p.SupplierId, p.Supplier.Name, p.Date, p.Notes,
                p.TotalAmount, p.PaidAmount, p.RemainingAmount, p.PaymentMethod, p.Status,
                ctx.Mapper.Map<List<PurchaseInvoiceItemDto>>(p.Items)));

        CreateMap<PurchaseReturnItem, PurchaseReturnItemDto>()
            .ConstructUsing(i => new PurchaseReturnItemDto(i.ProductId, i.Product.Name, i.Quantity, i.UnitPrice, i.Total));

        CreateMap<PurchaseReturn, PurchaseReturnDto>()
            .ConstructUsing((r, ctx) => new PurchaseReturnDto(
                r.Id, r.ReturnNumber, r.PurchaseInvoiceId, r.PurchaseInvoice.InvoiceNumber, r.Date, r.Notes,
                r.TotalAmount, ctx.Mapper.Map<List<PurchaseReturnItemDto>>(r.Items)));

        CreateMap<SalesInvoiceItem, SalesInvoiceItemDto>()
            .ConstructUsing(i => new SalesInvoiceItemDto(
                i.ProductId, i.Product.Name, i.Quantity, i.Price, i.Discount, i.Total,
                i.UnitId, i.Unit != null ? i.Unit.Name : (i.Product.Unit != null ? i.Product.Unit.Name : "-"),
                i.ConversionFactor, i.BaseQuantity));

        CreateMap<SalesInvoice, SalesInvoiceDto>()
            .ConstructUsing((s, ctx) => new SalesInvoiceDto(
                s.Id, s.InvoiceNumber, s.CustomerId, s.Customer != null ? s.Customer.Name : null,
                s.Customer != null ? s.Customer.Phone : null, s.Date,
                s.SubTotal, s.Discount, s.TotalAmount, s.PaidAmount, s.RemainingAmount,
                s.PaymentMethod, s.Status, s.CashierId, s.ShiftId,
                ctx.Mapper.Map<List<SalesInvoiceItemDto>>(s.Items), s.TaxAmount, s.EInvoiceStatus));

        CreateMap<SalesReturnItem, SalesReturnItemDto>()
            .ConstructUsing(i => new SalesReturnItemDto(i.ProductId, i.Product.Name, i.Quantity, i.Price, i.Total));

        CreateMap<SalesReturn, SalesReturnDto>()
            .ConstructUsing((r, ctx) => new SalesReturnDto(
                r.Id, r.ReturnNumber, r.SalesInvoiceId, r.SalesInvoice.InvoiceNumber, r.Date, r.Notes,
                r.TotalAmount, ctx.Mapper.Map<List<SalesReturnItemDto>>(r.Items)));

        CreateMap<InventoryTransaction, InventoryTransactionDto>()
            .ConstructUsing(t => new InventoryTransactionDto(
                t.Id, t.ProductId, t.Product.Name, t.Type, t.QuantityChange, t.StockBalanceAfter,
                t.Date, t.ReferenceType, t.ReferenceId, t.Notes));

        CreateMap<Product, StockInquiryDto>()
            .ConstructUsing(p => new StockInquiryDto(p.Id, p.Name, p.Barcode, p.Category.Name, p.CurrentStock, p.MinimumStock, p.IsLowStock));

        CreateMap<InventoryCountItem, InventoryCountItemDto>()
            .ConstructUsing(i => new InventoryCountItemDto(i.ProductId, i.Product.Name, i.SystemQuantity, i.CountedQuantity, i.Difference));

        CreateMap<InventoryCount, InventoryCountDto>()
            .ConstructUsing((c, ctx) => new InventoryCountDto(
                c.Id, c.CountNumber, c.Date, c.Notes, c.IsReconciled,
                ctx.Mapper.Map<List<InventoryCountItemDto>>(c.Items)));

        CreateMap<CashBox, CashBoxDto>()
            .ConstructUsing(c => new CashBoxDto(c.Id, c.Name, c.OpeningBalance, c.CurrentBalance, c.LastClosedAt));

        CreateMap<CashTransaction, CashTransactionDto>()
            .ConstructUsing(t => new CashTransactionDto(t.Id, t.Type, t.Source, t.Amount, t.Date, t.ReferenceType, t.ReferenceId, t.Notes));

        CreateMap<Expense, ExpenseDto>()
            .ConstructUsing(e => new ExpenseDto(e.Id, e.Category, e.Amount, e.Date, e.Notes));

        CreateMap<Notification, NotificationDto>()
            .ConstructUsing(n => new NotificationDto(n.Id, n.Type, n.Message, n.ReferenceType, n.ReferenceId, n.IsRead, n.CreatedAt));

        // CashierName is deliberately left blank here: Application has no dependency on Identity,
        // so the Web layer resolves and displays the cashier's display name from CashierId.
        CreateMap<Shift, ShiftDto>()
            .ConstructUsing(s => new ShiftDto(
                s.Id, s.CashierId, string.Empty, s.CashBoxId, s.Status, s.OpenedAt, s.ClosedAt,
                s.OpeningCash, s.ExpectedClosingCash, s.CountedClosingCash, s.Variance,
                s.OpeningNotes, s.ClosingNotes));

        CreateMap<LoyaltyAccount, LoyaltyAccountDto>();
        CreateMap<LoyaltyTransaction, LoyaltyTransactionDto>();
    }
}
