using GroceryStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GroceryStore.Persistence.Seed;

/// <summary>
/// Call GroceryStoreCatalogSeeder.SeedAsync(app.Services) once at startup (in Program.cs, right
/// after GroceryStoreDbContextSeeder.SeedAsync) to give a fresh installation a ready-to-use
/// catalog: units of measure, categories, and a starter set of products for a typical Egyptian
/// grocery store. Each step only runs while its table is completely empty, so this never
/// touches data an operator has already created or edited from the UI.
/// </summary>
public static class GroceryStoreCatalogSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GroceryStoreDbContext>();

        await SeedUnitsAsync(db);
        await SeedCategoriesAsync(db);
        await SeedProductsAsync(db);
    }

    private static async Task SeedUnitsAsync(GroceryStoreDbContext db)
    {
        if (await db.Units.AnyAsync()) return;

        db.Units.AddRange(
            new UnitOfMeasure { Name = "قطعة", Symbol = "قطعة" },
            new UnitOfMeasure { Name = "كيلوجرام", Symbol = "كجم" },
            new UnitOfMeasure { Name = "جرام", Symbol = "جم" },
            new UnitOfMeasure { Name = "لتر", Symbol = "لتر" },
            new UnitOfMeasure { Name = "مللي لتر", Symbol = "مل" },
            new UnitOfMeasure { Name = "كرتونة", Symbol = "كرتونة" },
            new UnitOfMeasure { Name = "علبة", Symbol = "علبة" },
            new UnitOfMeasure { Name = "كيس", Symbol = "كيس" }
        );

        await db.SaveChangesAsync();
    }

    private static async Task SeedCategoriesAsync(GroceryStoreDbContext db)
    {
        if (await db.Categories.AnyAsync()) return;

        db.Categories.AddRange(
            new Category { Name = "مواد غذائية أساسية", Description = "الأرز والمكرونة والزيت والسكر والدقيق والبقوليات" },
            new Category { Name = "ألبان وأجبان", Description = "اللبن والجبن والزبادي والزبدة" },
            new Category { Name = "مشروبات", Description = "المياه والعصائر والمشروبات الغازية والشاي والقهوة" },
            new Category { Name = "مخبوزات", Description = "الخبز والمعجنات ومنتجات المخابز" },
            new Category { Name = "لحوم ودواجن", Description = "اللحوم الطازجة والدواجن والمسليات" },
            new Category { Name = "خضروات وفواكه", Description = "الخضروات والفواكه الطازجة" },
            new Category { Name = "مجمدات", Description = "الأطعمة والخضروات واللحوم المجمدة" },
            new Category { Name = "حلويات وسناكس", Description = "الشيكولاتة والبسكويت والشيبسي والمكسرات" },
            new Category { Name = "منظفات ومستلزمات منزلية", Description = "مساحيق الغسيل والمنظفات ومستلزمات التنظيف" },
            new Category { Name = "عناية شخصية", Description = "الصابون والشامبو ومعجون الأسنان ومستلزمات العناية الشخصية" }
        );

        await db.SaveChangesAsync();
    }

    private static async Task SeedProductsAsync(GroceryStoreDbContext db)
    {
        if (await db.Products.AnyAsync()) return;

        var units = await db.Units.ToDictionaryAsync(u => u.Name);
        var categories = await db.Categories.ToDictionaryAsync(c => c.Name);

        UnitOfMeasure Unit(string name) => units[name];
        Category Cat(string name) => categories[name];

        // Sequential internal barcodes built as *valid* EAN-13 codes, using the "200" prefix
        // that GS1 reserves for in-store / internal use. Real EAN-13 codes aren't known at
        // seed time, so operators can overwrite these with scanned codes later — but until
        // then these still print and scan correctly, unlike a plain incrementing number.
        var sequence = 0;
        string NextBarcode()
        {
            sequence++;
            // "200" + 9-digit sequence = 12 data digits, then a computed EAN-13 check digit.
            var data = "200" + sequence.ToString("D9");

            var sum = 0;
            for (var i = 0; i < data.Length; i++)
            {
                var digit = data[i] - '0';
                // 1-indexed from the left: odd positions weight 1, even positions weight 3.
                sum += (i % 2 == 0) ? digit : digit * 3;
            }
            var checkDigit = (10 - (sum % 10)) % 10;

            return data + checkDigit;
        }

        var products = new List<Product>
        {
            // مواد غذائية أساسية
            new() { Name = "أرز أبيض مصري 1 كجم", Barcode = NextBarcode(), Category = Cat("مواد غذائية أساسية"), Unit = Unit("كيلوجرام"), PurchasePrice = 28, SellingPrice = 34, CurrentStock = 200, MinimumStock = 30, IsTaxable = false },
            new() { Name = "مكرونة اسباجتي 400 جم", Barcode = NextBarcode(), Category = Cat("مواد غذائية أساسية"), Unit = Unit("قطعة"), PurchasePrice = 12, SellingPrice = 16, CurrentStock = 300, MinimumStock = 40, IsTaxable = false },
            new() { Name = "زيت عباد الشمس 1 لتر", Barcode = NextBarcode(), Category = Cat("مواد غذائية أساسية"), Unit = Unit("لتر"), PurchasePrice = 55, SellingPrice = 65, CurrentStock = 120, MinimumStock = 20 },
            new() { Name = "سكر أبيض 1 كجم", Barcode = NextBarcode(), Category = Cat("مواد غذائية أساسية"), Unit = Unit("كيلوجرام"), PurchasePrice = 30, SellingPrice = 36, CurrentStock = 250, MinimumStock = 40, IsTaxable = false },
            new() { Name = "دقيق فاخر 1 كجم", Barcode = NextBarcode(), Category = Cat("مواد غذائية أساسية"), Unit = Unit("كيلوجرام"), PurchasePrice = 18, SellingPrice = 23, CurrentStock = 180, MinimumStock = 25, IsTaxable = false },
            new() { Name = "عدس أصفر 1 كجم", Barcode = NextBarcode(), Category = Cat("مواد غذائية أساسية"), Unit = Unit("كيلوجرام"), PurchasePrice = 45, SellingPrice = 54, CurrentStock = 90, MinimumStock = 15, IsTaxable = false },

            // ألبان وأجبان
            new() { Name = "لبن جهينة كامل الدسم 1 لتر", Barcode = NextBarcode(), Category = Cat("ألبان وأجبان"), Unit = Unit("لتر"), PurchasePrice = 32, SellingPrice = 38, CurrentStock = 100, MinimumStock = 20, ExpiryDate = DateTime.Today.AddDays(10) },
            new() { Name = "جبنة رومي 250 جم", Barcode = NextBarcode(), Category = Cat("ألبان وأجبان"), Unit = Unit("قطعة"), PurchasePrice = 60, SellingPrice = 72, CurrentStock = 60, MinimumStock = 10, ExpiryDate = DateTime.Today.AddDays(30) },
            new() { Name = "زبادي دانون 4 عبوات", Barcode = NextBarcode(), Category = Cat("ألبان وأجبان"), Unit = Unit("علبة"), PurchasePrice = 20, SellingPrice = 26, CurrentStock = 150, MinimumStock = 20, ExpiryDate = DateTime.Today.AddDays(14) },
            new() { Name = "جبنة أبيض مثلثات", Barcode = NextBarcode(), Category = Cat("ألبان وأجبان"), Unit = Unit("علبة"), PurchasePrice = 35, SellingPrice = 42, CurrentStock = 80, MinimumStock = 15, ExpiryDate = DateTime.Today.AddDays(60) },
            new() { Name = "زبدة لورباك 200 جم", Barcode = NextBarcode(), Category = Cat("ألبان وأجبان"), Unit = Unit("قطعة"), PurchasePrice = 55, SellingPrice = 65, CurrentStock = 50, MinimumStock = 10, ExpiryDate = DateTime.Today.AddDays(90) },

            // مشروبات
            new() { Name = "مياه معدنية 1.5 لتر", Barcode = NextBarcode(), Category = Cat("مشروبات"), Unit = Unit("لتر"), PurchasePrice = 6, SellingPrice = 9, CurrentStock = 400, MinimumStock = 60 },
            new() { Name = "عصير مانجو 1 لتر", Barcode = NextBarcode(), Category = Cat("مشروبات"), Unit = Unit("لتر"), PurchasePrice = 22, SellingPrice = 28, CurrentStock = 150, MinimumStock = 25 },
            new() { Name = "مشروب غازي 2.25 لتر", Barcode = NextBarcode(), Category = Cat("مشروبات"), Unit = Unit("لتر"), PurchasePrice = 22, SellingPrice = 27, CurrentStock = 200, MinimumStock = 30 },
            new() { Name = "شاي أكياس 100 كيس", Barcode = NextBarcode(), Category = Cat("مشروبات"), Unit = Unit("كيس"), PurchasePrice = 65, SellingPrice = 78, CurrentStock = 70, MinimumStock = 10 },
            new() { Name = "قهوة سريعة الذوبان 200 جم", Barcode = NextBarcode(), Category = Cat("مشروبات"), Unit = Unit("قطعة"), PurchasePrice = 90, SellingPrice = 108, CurrentStock = 60, MinimumStock = 10 },

            // مخبوزات
            new() { Name = "خبز فينو", Barcode = NextBarcode(), Category = Cat("مخبوزات"), Unit = Unit("قطعة"), PurchasePrice = 1.5m, SellingPrice = 2, CurrentStock = 300, MinimumStock = 50, IsTaxable = false, ExpiryDate = DateTime.Today.AddDays(2) },
            new() { Name = "عيش شامي بلدي", Barcode = NextBarcode(), Category = Cat("مخبوزات"), Unit = Unit("كيس"), PurchasePrice = 3, SellingPrice = 4, CurrentStock = 250, MinimumStock = 40, IsTaxable = false, ExpiryDate = DateTime.Today.AddDays(2) },
            new() { Name = "كرواسون بالشيكولاتة", Barcode = NextBarcode(), Category = Cat("مخبوزات"), Unit = Unit("قطعة"), PurchasePrice = 8, SellingPrice = 12, CurrentStock = 100, MinimumStock = 20, ExpiryDate = DateTime.Today.AddDays(5) },
            new() { Name = "تورتة بسكويت", Barcode = NextBarcode(), Category = Cat("مخبوزات"), Unit = Unit("قطعة"), PurchasePrice = 35, SellingPrice = 45, CurrentStock = 30, MinimumStock = 5, ExpiryDate = DateTime.Today.AddDays(20) },
            new() { Name = "توست بالحليب", Barcode = NextBarcode(), Category = Cat("مخبوزات"), Unit = Unit("كيس"), PurchasePrice = 14, SellingPrice = 18, CurrentStock = 90, MinimumStock = 15, ExpiryDate = DateTime.Today.AddDays(15) },

            // لحوم ودواجن
            new() { Name = "فراخ بيضاء طازجة", Barcode = NextBarcode(), Category = Cat("لحوم ودواجن"), Unit = Unit("كيلوجرام"), PurchasePrice = 70, SellingPrice = 85, CurrentStock = 60, MinimumStock = 10, IsSoldByWeight = true, ExpiryDate = DateTime.Today.AddDays(3) },
            new() { Name = "لحم بقري مفروم", Barcode = NextBarcode(), Category = Cat("لحوم ودواجن"), Unit = Unit("كيلوجرام"), PurchasePrice = 250, SellingPrice = 290, CurrentStock = 40, MinimumStock = 8, IsSoldByWeight = true, ExpiryDate = DateTime.Today.AddDays(3) },
            new() { Name = "كبدة فراخ", Barcode = NextBarcode(), Category = Cat("لحوم ودواجن"), Unit = Unit("كيلوجرام"), PurchasePrice = 90, SellingPrice = 110, CurrentStock = 25, MinimumStock = 5, IsSoldByWeight = true, ExpiryDate = DateTime.Today.AddDays(2) },
            new() { Name = "لحم ضاني", Barcode = NextBarcode(), Category = Cat("لحوم ودواجن"), Unit = Unit("كيلوجرام"), PurchasePrice = 320, SellingPrice = 370, CurrentStock = 20, MinimumStock = 5, IsSoldByWeight = true, ExpiryDate = DateTime.Today.AddDays(3) },
            new() { Name = "سجق بلدي", Barcode = NextBarcode(), Category = Cat("لحوم ودواجن"), Unit = Unit("كيلوجرام"), PurchasePrice = 110, SellingPrice = 135, CurrentStock = 30, MinimumStock = 6, IsSoldByWeight = true, ExpiryDate = DateTime.Today.AddDays(10) },

            // خضروات وفواكه
            new() { Name = "طماطم بلدي", Barcode = NextBarcode(), Category = Cat("خضروات وفواكه"), Unit = Unit("كيلوجرام"), PurchasePrice = 8, SellingPrice = 12, CurrentStock = 80, MinimumStock = 15, IsSoldByWeight = true, IsTaxable = false, ExpiryDate = DateTime.Today.AddDays(7) },
            new() { Name = "بطاطس", Barcode = NextBarcode(), Category = Cat("خضروات وفواكه"), Unit = Unit("كيلوجرام"), PurchasePrice = 10, SellingPrice = 14, CurrentStock = 120, MinimumStock = 20, IsSoldByWeight = true, IsTaxable = false, ExpiryDate = DateTime.Today.AddDays(20) },
            new() { Name = "موز", Barcode = NextBarcode(), Category = Cat("خضروات وفواكه"), Unit = Unit("كيلوجرام"), PurchasePrice = 18, SellingPrice = 24, CurrentStock = 60, MinimumStock = 10, IsSoldByWeight = true, IsTaxable = false, ExpiryDate = DateTime.Today.AddDays(5) },
            new() { Name = "تفاح أحمر", Barcode = NextBarcode(), Category = Cat("خضروات وفواكه"), Unit = Unit("كيلوجرام"), PurchasePrice = 30, SellingPrice = 38, CurrentStock = 50, MinimumStock = 10, IsSoldByWeight = true, IsTaxable = false, ExpiryDate = DateTime.Today.AddDays(14) },
            new() { Name = "خيار", Barcode = NextBarcode(), Category = Cat("خضروات وفواكه"), Unit = Unit("كيلوجرام"), PurchasePrice = 9, SellingPrice = 13, CurrentStock = 40, MinimumStock = 8, IsSoldByWeight = true, IsTaxable = false, ExpiryDate = DateTime.Today.AddDays(6) },

            // مجمدات
            new() { Name = "بازلاء مجمدة 400 جم", Barcode = NextBarcode(), Category = Cat("مجمدات"), Unit = Unit("قطعة"), PurchasePrice = 18, SellingPrice = 24, CurrentStock = 80, MinimumStock = 15, ExpiryDate = DateTime.Today.AddDays(180) },
            new() { Name = "فراخ مجمدة كاملة", Barcode = NextBarcode(), Category = Cat("مجمدات"), Unit = Unit("كيلوجرام"), PurchasePrice = 65, SellingPrice = 78, CurrentStock = 30, MinimumStock = 5, ExpiryDate = DateTime.Today.AddDays(90) },
            new() { Name = "بطاطس مجمدة (فرايز) 1 كجم", Barcode = NextBarcode(), Category = Cat("مجمدات"), Unit = Unit("كيلوجرام"), PurchasePrice = 40, SellingPrice = 50, CurrentStock = 70, MinimumStock = 10, ExpiryDate = DateTime.Today.AddDays(150) },
            new() { Name = "كفتة مجمدة 500 جم", Barcode = NextBarcode(), Category = Cat("مجمدات"), Unit = Unit("قطعة"), PurchasePrice = 55, SellingPrice = 68, CurrentStock = 40, MinimumStock = 8, ExpiryDate = DateTime.Today.AddDays(120) },
            new() { Name = "خضار مشكل مجمد 1 كجم", Barcode = NextBarcode(), Category = Cat("مجمدات"), Unit = Unit("كيلوجرام"), PurchasePrice = 22, SellingPrice = 28, CurrentStock = 50, MinimumStock = 10, ExpiryDate = DateTime.Today.AddDays(150) },

            // حلويات وسناكس
            new() { Name = "شيكولاتة 40 جم", Barcode = NextBarcode(), Category = Cat("حلويات وسناكس"), Unit = Unit("قطعة"), PurchasePrice = 8, SellingPrice = 11, CurrentStock = 200, MinimumStock = 30 },
            new() { Name = "بسكويت محشو", Barcode = NextBarcode(), Category = Cat("حلويات وسناكس"), Unit = Unit("قطعة"), PurchasePrice = 6, SellingPrice = 9, CurrentStock = 250, MinimumStock = 40 },
            new() { Name = "شيبسي", Barcode = NextBarcode(), Category = Cat("حلويات وسناكس"), Unit = Unit("قطعة"), PurchasePrice = 7, SellingPrice = 10, CurrentStock = 300, MinimumStock = 50 },
            new() { Name = "مكسرات مشكلة 250 جم", Barcode = NextBarcode(), Category = Cat("حلويات وسناكس"), Unit = Unit("كيس"), PurchasePrice = 45, SellingPrice = 58, CurrentStock = 60, MinimumStock = 10 },
            new() { Name = "علكة", Barcode = NextBarcode(), Category = Cat("حلويات وسناكس"), Unit = Unit("قطعة"), PurchasePrice = 3, SellingPrice = 5, CurrentStock = 400, MinimumStock = 60 },

            // منظفات ومستلزمات منزلية
            new() { Name = "مسحوق غسيل 1 كجم", Barcode = NextBarcode(), Category = Cat("منظفات ومستلزمات منزلية"), Unit = Unit("كيلوجرام"), PurchasePrice = 65, SellingPrice = 78, CurrentStock = 90, MinimumStock = 15 },
            new() { Name = "سائل جلي 750 مل", Barcode = NextBarcode(), Category = Cat("منظفات ومستلزمات منزلية"), Unit = Unit("مللي لتر"), PurchasePrice = 30, SellingPrice = 38, CurrentStock = 120, MinimumStock = 20 },
            new() { Name = "مبيض 1 لتر", Barcode = NextBarcode(), Category = Cat("منظفات ومستلزمات منزلية"), Unit = Unit("لتر"), PurchasePrice = 20, SellingPrice = 26, CurrentStock = 100, MinimumStock = 15 },
            new() { Name = "أكياس قمامة كبيرة", Barcode = NextBarcode(), Category = Cat("منظفات ومستلزمات منزلية"), Unit = Unit("كيس"), PurchasePrice = 15, SellingPrice = 20, CurrentStock = 150, MinimumStock = 25 },
            new() { Name = "منظف أرضيات 1 لتر", Barcode = NextBarcode(), Category = Cat("منظفات ومستلزمات منزلية"), Unit = Unit("لتر"), PurchasePrice = 35, SellingPrice = 44, CurrentStock = 80, MinimumStock = 12 },

            // عناية شخصية
            new() { Name = "صابون استحمام", Barcode = NextBarcode(), Category = Cat("عناية شخصية"), Unit = Unit("قطعة"), PurchasePrice = 12, SellingPrice = 16, CurrentStock = 150, MinimumStock = 25 },
            new() { Name = "شامبو 400 مل", Barcode = NextBarcode(), Category = Cat("عناية شخصية"), Unit = Unit("مللي لتر"), PurchasePrice = 70, SellingPrice = 85, CurrentStock = 70, MinimumStock = 10 },
            new() { Name = "معجون أسنان", Barcode = NextBarcode(), Category = Cat("عناية شخصية"), Unit = Unit("قطعة"), PurchasePrice = 20, SellingPrice = 26, CurrentStock = 130, MinimumStock = 20 },
            new() { Name = "مناديل ورقية", Barcode = NextBarcode(), Category = Cat("عناية شخصية"), Unit = Unit("علبة"), PurchasePrice = 18, SellingPrice = 24, CurrentStock = 100, MinimumStock = 15 },
            new() { Name = "فوط صحية", Barcode = NextBarcode(), Category = Cat("عناية شخصية"), Unit = Unit("علبة"), PurchasePrice = 25, SellingPrice = 32, CurrentStock = 90, MinimumStock = 12 },
        };

        db.Products.AddRange(products);
        await db.SaveChangesAsync();
    }
}